// The sounds of another player's stinger, splitsaw, grapple, tethers, scanner and jets. They are the game's own, played from a source
// of their own per tool, so stopping one never touches the sounds of this player's tools. How far they carry is set here:
// the game made these sounds for the player's own hands, without any fading by distance or direction.
//
// Never post these for another player, as they act on the whole game and not only on their source (read in its sound banks):
//   sfx_mech_thruster_stop, sfx_mech_tether_first, _second and _stop   stop a part of this player's own jets or tether
//   sfx_mech_scanner_enter and _exit                                   turn everything else down or up, as if this player had the scanner on
using System;
using System.Collections.Generic;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed class ToolSounds
    {
        public static float Volume = 1;  // the player's setting: 0 is off
        public static int Started;
        static readonly Fuse sFuse = new Fuse(FeatureId.ToolSounds);

        // How loud each is next to your own, and how far it carries: Dials.Sounds. The author's choice, 2026-12-22.
        readonly Voice mStinger = new Voice("stinger", Dials.Sounds.Stinger, Dials.Sounds.StingerReach, "Durability_Cutter");
        readonly Voice mSaw = new Voice("splitsaw", Dials.Sounds.Saw, Dials.Sounds.SawReach, "Durability_Cutter");
        readonly Voice mGrapple = new Voice("grapple", Dials.Sounds.Grapple, Dials.Sounds.GrappleReach, "Durability_Grapple");
        readonly Voice mTether = new Voice("tether", Dials.Sounds.Tether, Dials.Sounds.TetherReach, "Durability_Grapple");
        readonly Voice mScanner = new Voice("scanner", Dials.Sounds.Scanner, Dials.Sounds.ScannerReach, "Durability_Scanner");
        readonly Voice mJets = new Voice("jets", Dials.Sounds.Jets, Dials.Sounds.JetsReach, "Durability_Thruster");
        Beam mBeam;
        Rope mRope;
        bool mSeen;   // false: just come into view, so what they are holding wasn't launched now
        CutFlash mShot;
        float mChanged, mPushed, mInView;
        bool mScans;
        int mTethers = -1;   // -1: not known yet

        public void Shot(CutFlash flash) { mShot = flash; }

        // from: where their tool ends. pack: where their jets are. tethers: how many of theirs hang in the ship, or -1 while nobody has said.
        public void Update(Vector3 from, Beam beam, Rope rope, Vector3 pack, Push push, bool scans, int tethers)
        {
            if (sFuse.Blown) { Silence(); return; }   // it stops for everyone, also what was still playing
            try
            {
                if (!mSeen) { mInView = Time.time; mScans = scans; mTethers = tethers; }   // what they had before they came into view isn't heard now
                Tethers(from, tethers); Scan(from, scans); Fly(pack, push); Sting(from, beam); Saw(from); Grapple(from, rope);
            }
            catch (Exception e)
            {
                Coop.Instance.Blew(sFuse, e);
                try { Silence(); } catch (Exception) { }
            }
        }

        public void Silence()
        {
            mStinger.End(100); mSaw.End(100); mGrapple.End(100); mTether.End(100); mScanner.End(100); mJets.End(100);
            mBeam = Beam.None; mRope = Rope.None; mShot = null; mSeen = false;
        }

        // For tests: how many sounds the game says are still playing.
        public int Playing { get { return mStinger.Playing + mSaw.Playing + mGrapple.Playing + mTether.Playing + mScanner.Playing + mJets.Playing; } }

        void Sting(Vector3 from, Beam beam)
        {
            if (!mStinger.Place(from)) beam = Beam.None;
            if (beam == mBeam) return;
            if (beam == Beam.None)
            {
                if (mStinger.Near) { mStinger.Post("sfx_mech_scalpel_cut_stop"); mStinger.EndIn(Dials.Sounds.Tail); }
                else mStinger.End(200);
            }
            else if (mBeam == Beam.None)
            {
                mStinger.End(100);
                Aim(beam);
                mStinger.Post("sfx_mech_scalpel_cut_start", true);
                Started++;
            }
            else
            {
                if (Time.time - mChanged < 0.1f) return;   // along an edge it goes back and forth
                Aim(beam);
                mStinger.Post("sfx_mech_scalpel_cut_target_changed");
            }
            mBeam = beam;
            mChanged = Time.time;
        }

        void Aim(Beam beam) { mStinger.Set("Scalpel_TargetType", beam == Beam.Melting ? 1 : beam == Beam.Hard ? 2 : 0); }

        void Saw(Vector3 from)
        {
            var near = mSaw.Place(from);
            var shot = mShot;
            mShot = null;
            if (shot == null || !near) return;
            mSaw.End(100);
            mSaw.Post(Hits(from, shot) ? "sfx_mech_splitsaw_cut" : "sfx_mech_splitsaw_miss", true);
            mSaw.EndIn(shot.Seconds + Dials.Sounds.Tail);
            Started++;
        }

        // The message doesn't say whether the shot hit anything, so look along it as this PC shows it.
        static bool Hits(Vector3 from, CutFlash shot)
        {
            LineRenderer like;
            int hits;
            var looks = OwnCutter.SawLooks(out like, out hits);
            if (looks == null) return true;
            foreach (var to in new[] { shot.FromA, shot.ToA, shot.ToB }) if (Physics.Raycast(from, new Vector3(to.X, to.Y, to.Z) - from, looks.Range, hits)) return true;
            return false;
        }

        // From the launch until they let go. The game has no sound for hooking on: its event for that is empty. Its release sound
        // isn't used, as it also stops the reeling in of this player's own grapple.
        void Grapple(Vector3 from, Rope rope)
        {
            var near = mGrapple.Place(from);
            if (!near) mGrapple.End(200);
            else if (rope == Rope.None) { if (mRope != Rope.None) mGrapple.End(150); }
            else if (mRope == Rope.None && mSeen) { mGrapple.End(100); mGrapple.Post("sfx_mech_grapple_launch", true); Started++; }
            mRope = rope;
            mSeen = true;
        }

        // The shot when they place one, and the click when theirs come back. Their list comes every 2 seconds and when it changes, and not at all while they have none.
        void Tethers(Vector3 from, int count)
        {
            var near = mTether.Place(from);
            if (count < 0) { if (Time.time - mInView < 3) return; count = 0; }
            if (near && mTethers >= 0 && count != mTethers) { mTether.End(100); mTether.Post(count > mTethers ? "sfx_mech_tether_launch" : "sfx_mech_tether_retract", true); mTether.EndIn(1); Started++; }
            mTethers = count;
        }

        // The click of the switch, when they take the scanner up and when they put it away.
        void Scan(Vector3 from, bool scans)
        {
            if (mScanner.Place(from) && scans != mScans) { mScanner.End(100); mScanner.Post("sfx_mech_scanner_toggle"); mScanner.EndIn(2); Started++; }
            mScans = scans;
        }

        const Push Turns = Push.RollLeft | Push.RollRight | Push.LookUp | Push.LookDown | Push.LookLeft | Push.LookRight;

        // The hiss for as long as gas comes out. Softer when they only turn, as less comes out then.
        void Fly(Vector3 pack, Push push)
        {
            var strong = (push & ~Turns) != 0; if (push != Push.None) mPushed = Time.time;
            if (!mJets.Place(pack, strong || (push == Push.None && !mTurned) ? 1 : 0.4f)) { if (mJets.On) mJets.End(200); return; }
            if (push != Push.None)
            {
                mTurned = !strong; if (mJets.On) return;
                mJets.Set("ThrustZAxis", 1); mJets.Set("ThrustXAxis", 1);   // which way they push is heard from where they are. At 0 it would only be quieter
                mJets.Set("Player_Fuel", 1);                                // theirs, not this player's: that one could be empty
                mJets.Post("sfx_mech_thruster_start"); Started++;
            }
            else if (mJets.On && Time.time - mPushed > Linger) mJets.End(250);
        }

        const float Linger = 0.12f;   // seconds: short gaps don't make it stutter, as in LookSound
        bool mTurned;                 // the last push was only a turn

        // One place that sounds come from.
        sealed class Voice
        {
            readonly string mName, mWear;
            readonly Dial mLevel, mReach;
            readonly List<uint> mIds = new List<uint>();
            GameObject mSource;
            float mLoud = -1, mEnd;

            public bool Near { get; private set; }
            public bool On { get { return mIds.Count > 0; } }

            public Voice(string name, Dial level, Dial reach, string wear) { mName = name; mLevel = level; mReach = reach; mWear = wear; }

            // Whether it can be heard from there. part: how loud next to what it can be.
            public bool Place(Vector3 at, float part = 1)
            {
                var ears = LynxCameraController.MainCameraTransform;
                var away = ears == null ? float.MaxValue : Vector3.Distance(ears.position, at);
                Near = Volume > 0 && away < mReach;
                if (mEnd > 0 && Time.time > mEnd) End(600);
                if (!Near && !On) return false;
                if (mSource == null)
                {
                    mSource = new GameObject("ShipCoop " + mName + " sound") { hideFlags = HideFlags.DontSave };
                    UnityEngine.Object.DontDestroyOnLoad(mSource);
                    mSource.transform.position = at;
                    mSource.AddComponent<AkGameObj>();
                    Set(mWear, 100);   // like new: without it the game takes the tool for worn out
                    mLoud = -1;
                }
                mSource.transform.position = at;
                var loud = part * Volume * mLevel / 100 * Mathf.Clamp01((mReach - away) / (mReach - (float)Dials.Sounds.Full));
                if (Mathf.Abs(loud - mLoud) > 0.004f || (loud <= 0 && mLoud > 0)) { mLoud = loud; LookSound.Loud(mSource, loud); }
                return Near;
            }

            public void Set(string name, float value) { AkSoundEngine.SetRTPCValue(Listening.Id(name).ObjectID, value, mSource); }

            // hand: this sound also tells the game that this player's right hand is busy. It isn't: put that back.
            public void Post(string name, bool hand = false)
            {
                var group = Listening.Id("Right_Hand_State").ObjectID;
                uint was = 0;
                var known = hand && AkSoundEngine.GetState(group, out was) == AKRESULT.AK_Success;
                AkSoundEngine.SetObjectPosition(mSource, mSource.transform);
                var id = AkSoundEngine.PostEvent(Listening.Id(name).ObjectID, mSource);
                if (known) AkSoundEngine.SetState(group, was);
                if (id == 0) throw new Exception("the game wouldn't play " + name);
                mIds.Add(id);
                mEnd = 0;
            }

            public void EndIn(float seconds) { mEnd = Time.time + seconds; }

            public void End(int milliseconds)
            {
                foreach (var id in mIds) AkSoundEngine.StopPlayingID(id, milliseconds);
                mIds.Clear();
                mEnd = 0;
            }

            public int Playing
            {
                get
                {
                    if (mSource == null) return 0;
                    var ids = new uint[32];
                    var count = (uint)ids.Length;
                    return AkSoundEngine.GetPlayingIDsFromGameObject(mSource, ref count, ids) == AKRESULT.AK_Success ? (int)count : -1;
                }
            }
        }
    }
}
