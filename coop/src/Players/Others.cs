// The other players: what is known of each, and how they are shown, once per frame.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        sealed class Other
        {
            public readonly int Id;
            public readonly string Name;
            public readonly ShownPlayer Shown;
            public double SeenAt;                // by the game's time, when they were last shown
            public ShipResult Result;            // hosting: how their ship compares with ours
            public float NextResult;             // before that, another one isn't said: a guest can send as many as they like
            public double LastPose, LongestGap;
            public readonly Spread Lateness = new Spread(0.002, 500);   // seconds that positions were on their way, for the log
            public Dictionary<string, string> Worn;   // the stickers on their tools
            public Other(int id, string name) { Id = id; Name = name; Shown = new ShownPlayer(id); }
        }

        public int VisibleCount;         // other players shown right now
        public int StickersShown(Tool tool) { return mAvatars.Where(a => a != null && a.Root.activeSelf && a.Holding == tool).Sum(a => a.Stickers); }
        public IEnumerable<int> OtherIds() { return mOthers.Keys; }
        // The others who are working in this ship: their positions came in the last few seconds.
        public IEnumerable<KeyValuePair<int, string>> InShip(double seconds) { return mOthers.Values.Where(o => o.LastPose > 0 && Session.Now - o.LastPose < seconds).Select(o => new KeyValuePair<int, string>(o.Id, o.Name)); }
        // Whoever has died isn't shown until they are back: their body lies there instead (Bodies.cs).
        readonly bool[] mHidden = new bool[Session.MaxPlayers];
        internal bool Hidden(int player) { return player >= 0 && player < mHidden.Length && mHidden[player]; }
        internal void Hide(int player, bool yes) { if (player >= 0 && player < mHidden.Length) mHidden[player] = yes; }
        // The figure of another player as it stands, for their dead body. Null when they aren't shown, or when their suit can't bend.
        internal PlayerBody TakeFigure(int player) { return player >= 0 && player < mAvatars.Length && mAvatars[player] != null && mAvatars[player].Root.activeSelf ? mAvatars[player].Release() : null; }

        // Everybody whom this player's cutter can go through: the others as they are shown, and the dead in all their pieces.
        internal IEnumerable<PlayerBody> InReach()
        {
            for (var i = 0; i < mAvatars.Length; i++) if (mAvatars[i] != null && mAvatars[i].Root.activeSelf && mAvatars[i].Body != null) yield return mAvatars[i].Body;
            if (!Dead.Watching) foreach (var piece in Dead.Pieces) yield return piece.Figure;
        }

        readonly SortedDictionary<int, Other> mOthers = new SortedDictionary<int, Other>();
        readonly Avatar[] mAvatars = new Avatar[Session.MaxPlayers];
        readonly RopeView[] mRopes = new RopeView[Session.MaxPlayers];
        readonly List<int> mHeldBy = new List<int>();

        // Where another player's beams come out, as this PC shows them; null when they aren't shown.
        public Vector3? MuzzleOf(int player) { return player >= 0 && player < mAvatars.Length && mAvatars[player] != null && mAvatars[player].Root.activeSelf ? mAvatars[player].Muzzle : (Vector3?)null; }
        public string NameOf(int player) { Other other; return mOthers.TryGetValue(player, out other) ? other.Name : "A player"; }
        public PlayerBody FigureOf(int player) { return Own.Body != null && player == Own.Player ? Own.Body : mAvatars[player] == null ? null : mAvatars[player].Body; }   // the one that bends, or null
        // How fast a player goes, as this PC shows them. Nothing for one who isn't there.
        public Vector3 SpeedOf(int player)
        {
            if (player == MyNumber) { var me = Doing.MyBody(); return me == null ? Vector3.zero : me.velocity; }
            return mOthers.TryGetValue(player, out var other) ? new Vector3(other.Shown.Speed.X, other.Shown.Speed.Y, other.Shown.Speed.Z) : Vector3.zero;
        }
        public Transform BodyOf(int player) { return mAvatars[player].Root.transform; }   // their eyes, and which way they look
        public bool WasSeen(int player) { return mAvatars[player] != null; }               // BodyOf then says where they are, or were last: also of the dead, whose figure is put away
        public Vector3 ChestOf(int player) { return mAvatars[player].Chest; }               // where a line to them ends
        public Vector3[] SpotsOf(int player) { return mAvatars[player].Spots(); }           // to aim at
        public int[] Visible() { return Enumerable.Range(0, mAvatars.Length).Where(i => mAvatars[i] != null && mAvatars[i].Root.activeSelf && mOthers.ContainsKey(i)).ToArray(); }
        internal void ForgetPositions() { foreach (var other in mOthers.Values) { other.Shown.Clear(); other.Result = null; other.LastPose = 0; } }

        // For tests: another player whose cutter is on right now.
        public int OthersTethers { get { return mRopes.Sum(r => r == null ? 0 : r.Tethers); } }
        public GameObject Shining(out string kind, out Vector3 tip)
        {
            tip = Vector3.zero;
            kind = null;
            var id = Array.FindIndex(mAvatars, a => a != null && a.Root.activeSelf && (a.Beams.Showing != null || mRopes[a.Player].Grapple));
            var one = id < 0 ? null : mAvatars[id];
            if (one != null) { kind = one.Beams.Showing ?? "grapple"; tip = one.Muzzle; }
            return one == null ? null : one.Root;
        }

        // ---- Showing the other players

        // Both are made at the start of the game, but the kit only gets to work once the suit is loaded.
        public BodyKit Kit;              // makes a suit that bends of the game's stiff one
        public ClipStore Moves;          // our own animations

        void Dress(Avatar avatar)
        {
            if (avatar.Body != null) return;
            try { avatar.Dress(Suits, Kit, Moves); }
            catch (Exception e) { Log.LogWarning("Couldn't put a suit on, using the plain figure: " + e.Message); }
        }

        readonly float[] mStrains = new float[Session.MaxPlayers];
        // How close a player held by a grapple is to breaking free, 0 to 1.
        public float StrainOf(int player) { return Session != null && player == Session.Me ? (Catch != null && Catch.Held ? (float)Catch.Progress : 0) : player >= 0 && player < mStrains.Length ? mStrains[player] : 0; }
        public bool ReelsMe(int player) { return mPosed[player].Reels && Session != null && mPosed[player].Victim == Session.Me + 1; }   // whether their line pulls this player in now
        public RopeLine LineOf(int player) { return player >= 0 && player < mRopes.Length && mRopes[player] != null ? mRopes[player].GrappleLine : null; }

        // What another player has in their hands, as far as this PC knows. Asked ten times a second, as it goes through everything that is loose.
        GameObject PartOf(int player)
        {
            if (Time.time < mNextParts[player]) return mParts[player];
            mNextParts[player] = Time.time + 0.1f;
            try { var part = Share == null ? null : Share.HeldBy(player); return mParts[player] = part == null ? null : part.gameObject; }
            catch (Exception e)
            {
                mNextParts[player] = float.MaxValue; Log.LogWarning("The hands of player " + player + " don't go to what they hold any more: " + e);
                return mParts[player] = null;
            }
        }
        readonly GameObject[] mParts = new GameObject[Session.MaxPlayers];
        readonly float[] mNextParts = new float[Session.MaxPlayers];

        // What a body's feet come up for: the same layers that stop the cutter's beam. 0 until this PC's own cutter is there.
        int Walls()
        {
            if (mWalls == 0 && Time.time >= mNextWalls) { mNextWalls = Time.time + 1; OwnCutter.SawLooks(out _, out mWalls); }
            return mWalls;
        }
        int mWalls;
        float mNextWalls;
        readonly Pose[] mPosed = new Pose[Session.MaxPlayers];   // each as they are shown in this frame, or none

        void ShowOthers()
        {
            Suits.Update();
            if (Suits.Prefab != null && Session != null) Gear.Update(Suits.Prefab);   // alone, the suit is there for the own body, which needs no tools
            Kit.Update(Suits.Prefab);
            var time = Frames.At(Time.time);
            VisibleCount = 0;
            mHeldBy.Clear();
            for (var id = 0; id < mAvatars.Length; id++)
            {
                Other other;
                var pose = mPosed[id] = new Pose();
                var here = Session != null && ShipReady && !Game.Loading && !Campaign.InHab && mOthers.TryGetValue(id, out other);
                if (mRopes[id] != null) { if (here) mRopes[id].ShowTethers(Visit); else mRopes[id].Clear(); }
                if (!here) mHidden[id] = false;
                var visible = here && Seen(mOthers[id], out pose) && !mHidden[id];
                if (id < mStrains.Length) mStrains[id] = visible ? pose.Strain / 100f : 0;
                if (!visible) { if (mRopes[id] != null) mRopes[id].HideGrapple(); if (mAvatars[id] != null) { mAvatars[id].Hide(); Suffering.Hide(id); } continue; }
                if (mRopes[id] == null) mRopes[id] = new RopeView();
                VisibleCount++;
                if (mAvatars[id] == null) mAvatars[id] = new Avatar(id);
                Dress(mAvatars[id]);
                mAvatars[id].Root.SetActive(true);
                mAvatars[id].Root.transform.SetPositionAndRotation(new Vector3(pose.X, pose.Y, pose.Z), new Quaternion(pose.Qx, pose.Qy, pose.Qz, pose.Qw));
                var bodies = Timing.Start();
                mAvatars[id].Move(pose, time, PartOf(id), Walls());
                Timing.Stop("mod: posing bodies", bodies);
                Suffering.Show(mAvatars[id], pose.State);
                mAvatars[id].Wear(mOthers[id].Worn);
                mAvatars[id].Act(Gear, pose.Tool, pose.Push, pose.Saw, pose.SawTurn);
                var muzzle = mAvatars[id].Muzzle;
                mPosed[id] = pose;
                var heard = pose.Victim != 0 && Catch != null && Catch.SafeNow(pose.Victim - 1) ? Rope.None : pose.Rope;
                mAvatars[id].Sounds.Update(muzzle, pose.Beam, heard, mAvatars[id].Root.transform.position, pose.Push, pose.Tool == Tool.Scanner, mRopes[id].Placed(Visit));
                // The line ends where this PC shows them, not where the one who holds it did.
                if (pose.Victim != 0)
                {
                    var held = pose.Victim - 1; var eyes = LynxCameraController.MainCameraTransform;
                    if (Catch != null && Catch.SafeNow(held)) pose.Rope = Rope.None;   // just broken; their news of it is still on its way
                    if (held == Session.Me) { mHeldBy.Add(id); if (Catch == null || !Catch.Held) pose.Rope = Rope.None; else if (eyes != null) { var p = Avatar.ChestBelow(eyes); pose.Hook = new RopeEnd { Point = new Vec(p.x, p.y, p.z) }; } }
                    else if (mAvatars[held] != null && mAvatars[held].Root.activeSelf) { var c = ChestOf(held); pose.Hook = new RopeEnd { Point = new Vec(c.x, c.y, c.z) }; }
                }
                mRopes[id].ShowGrapple(mAvatars[id].Muzzle, mAvatars[id].Root.transform.forward, pose.Rope, pose.Hook, pose.Victim == 0 ? 0 : StrainOf(pose.Victim - 1));
            }
            // Once everybody stands where they are now, as a beam can end on one of them.
            for (var id = 0; id < mAvatars.Length; id++)
            {
                if (id != MyNumber) Burns.Theirs(id, ref mPosed[id]);
                if (mAvatars[id] != null && mAvatars[id].Root.activeSelf) mAvatars[id].Beams.Update(mAvatars[id].Muzzle, mPosed[id].Beam, mPosed[id].Hit);
            }
        }
    }
}
