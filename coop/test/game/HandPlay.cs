// The version to test: a person plays by hand (test\game-run.ps1 -Play). This presses nothing, ends nothing and has no time limit. It only keeps
// their saves out of it, as in a career test, and gives them keys for what the game doesn't let them try yet.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    public sealed class HandPlay : MonoBehaviour
    {
        const string Alone = "Version to test. F10: a limp body floats 3 m in front of you, as often as you like. F8: the menu, with the gore level under Settings.";

        // With a stand-in player, who can be hurt and hurts them when they say so in the chat (test\Dummy.cs).
        const string Crew = "Version to test, with a stand-in. Chat (Enter): arm, tool arm, leg, shoot, head or kill, and it does that to you. patch, die, come or stop, and it does that itself. F10: a limp body.";

        Coop mCoop;
        bool mWith;             // the stand-in
        double mHosts, mTells;
        int mVisit; readonly HashSet<int> mKnow = new HashSet<int>();   // who has heard in this ship how the bones lie
        int mBodies;
        float mAsked = -1;      // when a body was asked for that isn't there yet: its suit is painted first
        bool mTold;

        public void Begin(Coop coop, string folder, string[] plan)
        {
            mCoop = coop;
            File.Delete(Path.Combine(folder, TestRun.PlanFile));   // one plan, one launch
            Func<string, string> get = name => plan.Where(l => l.StartsWith(name + "=")).Select(l => l.Substring(name.Length + 1)).FirstOrDefault() ?? "";
            mWith = get("with") == "crew";
            if (mWith) { coop.Code.ConfigFile.SaveOnConfigSet = false; coop.Port.Value = int.Parse(get("port")); coop.Code.Value = get("code"); }
            // Unlike a test: what they set in F8 counts and is kept. The script puts their own file back afterwards.
            coop.Code.ConfigFile.SaveOnConfigSet = true;
            coop.KeepValues(folder);
        }

        // The stand-in comes over this PC's own line. It joins as soon as this one hosts, and again after each time that a session has ended.
        void Host()
        {
            if (mCoop.Session != null || !Game.AtMainMenu || Session.Now < mHosts) return;
            mHosts = Session.Now + 10; mCoop.Connect(true, "127.0.0.1");
        }

        static readonly int[] sHit = { Bones.LeftElbow, Bones.RightElbow, Bones.LeftKnee, Bones.Spine2, Bones.LeftShoulder, Bones.Head };   // those of Dummy.Words

        // It can't know how the bones lie, as that is in the game's own skeleton: order 19 of FakePeer.cs, for each place that it hits.
        void Tell()
        {
            if (Session.Now < mTells || !mCoop.Kit.Ready) return;
            mTells = Session.Now + 1; if (mVisit != mCoop.Visit) { mVisit = mCoop.Visit; mKnow.Clear(); }
            var there = mCoop.InShip(2).Select(o => o.Key).ToArray(); mKnow.IntersectWith(there); if (there.All(mKnow.Contains)) return;
            mKnow.UnionWith(there); foreach (var bone in sHit) Lies(mCoop, bone);
        }

        // Which way is ahead, as that bone sees it.
        internal static P3 Ahead(Coop coop, int bone) { var body = coop.Kit.Body; var ahead = body.SkinAt[Bones.LeftToe] - body.SkinAt[Bones.LeftFoot]; ahead.Y = 0; return body.SkinTurned[bone].Back * ahead.Unit; }
        internal static void Lies(Coop coop, int bone)
        {
            var body = coop.Kit.Body; var along = bone == Bones.Head || bone == Bones.Spine2 ? P3.Up : Wound.Axis(body, bone, out _);
            Lies(coop, bone, body.SkinTurned[bone].Back * (along * 0.1f), 0); Lies(coop, bone, Ahead(coop, bone), 1);
        }
        static void Lies(Coop coop, int bone, P3 way, int ahead) { coop.Session.Send(Msg.Mark, new Mark { Visit = coop.Visit, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(way.X, way.Y, way.Z), Normal = new Vec(19, bone, ahead) } }.ToBytes()); }

        public int Made => mBodies;     // for its test
        public void Press() { mAsked = Time.realtimeSinceStartup; }

        void Update()
        {
            if (mWith) Host();
            if (!mCoop.ShipReady || Game.Loading) { mTold = false; return; }
            if (!mTold) { mTold = true; mCoop.Tell(mWith ? Crew : Alone, 20); }
            if (mWith && mCoop.Session != null) Tell();
            if (Input.GetKeyDown(KeyCode.F10) && !Talk.Typing && !mCoop.PanelOpen) Press();
            if (mAsked < 0) return;
            try
            {
                if (LimpTest.Float(mCoop, mBodies) != null) { mBodies++; mAsked = -1; }
                else if (Time.realtimeSinceStartup > mAsked + 10) { mAsked = -1; mCoop.Tell("No body: the suits can't be made on this PC, or not yet."); }
            }
            catch (Exception e) { mAsked = -1; mCoop.Log.LogError("The limp body: " + e); mCoop.Tell("That didn't work: " + e.Message); }
        }
    }
}
