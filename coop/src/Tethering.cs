// Tethering other players, with the game's own tether: press on a player and let go over a part (or the other way round,
// or player to player). The player tethered is pulled toward the other end, as a part would be. They break free the way
// they break off a grapple, by tapping thrust up, but nobody is shocked. The game's recall lets them go, as does tethering
// the same player again. Each one uses up a tether, as the game's own do.
//
// As with the grapple, the one who placed it only says where it is; the tethered player's own game does the pulling.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using Act = BBI.Unity.Game.GameplayActions.GameplayActionSet;

namespace ShipCoop
{
    public sealed class Tethering
    {
        const float Again = 2, Forget = 7;                 // seconds: sent again this often while it holds, and dropped when not heard for this long

        sealed class Line
        {
            public int Owner, Victim, Other = -1;          // Other: the far end is this player instead of a point
            public RopeEnd Anchor;
            public float Heard;
            public ushort Number;                          // Leash.Number
            public RopeLine Rope;
        }

        static Tethering sNow;
        readonly Coop mCoop;
        readonly Catching mCatch;
        readonly Action<Msg, byte[]> mSend;
        readonly Dictionary<int, Line> mLines = new Dictionary<int, Line>();   // by owner * 16 + victim
        readonly Dictionary<int, ushort> mOver = new Dictionary<int, ushort>();   // the same: the last one that is over
        static ushort sNumber;                             // of this player's own, and it goes on when this feature begins again
        float mNextSend;
        int mStart = -1;                                   // placing one that starts on this player
        RopeLine mPreview;
        TetherController mTool;                            // it comes by in every frame, once this player has tethers

        public int Placed, Tethered, Broken, LetGoes;      // for tests
        public static Func<bool> TestRecall;                // for tests: as the recall button

        public Tethering(Coop coop, Catching catching, Action<Msg, byte[]> send) { mCoop = coop; mCatch = catching; mSend = send; sNow = this; }

        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<TetherController, ITethersData> Data = new Private<TetherController, ITethersData>("mData");
            public static readonly Private<TetherController, bool> Started = new Private<TetherController, bool>("mStartAnchorPlaced");
            public static readonly Private<TetherController, TetherController.CandidateHookPoint> Start = new Private<TetherController, TetherController.CandidateHookPoint>("mCandidateStartAnchor");
            public static readonly Private<TetherController, LineRenderer> Preview = new Private<TetherController, LineRenderer>("m_TetherPreview");
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(TetherController), "HandleReady", before: "BeforeReady");
            patches.Add(typeof(TetherController), "HandlePlacing", before: "BeforePlacing");
        }

        bool Allowed { get { return mCoop.Session != null && mCoop.Level != null && Dials.Tether.Allowed.On; } }
        int Me { get { return mCoop.Session.Me; } }
        static int Key(int owner, int victim) { return owner * 16 + victim; }

        // Players tethered to this one: who did it, for the warning.
        public int[] OnMe { get { return mCoop.Session == null ? new int[0] : mLines.Values.Where(l => l.Victim == Me || l.Other == Me).Select(l => l.Owner == Me ? (l.Victim == Me ? l.Other : l.Victim) : l.Owner).Distinct().ToArray(); } }

        // ---- Placing one

        static bool BeforeReady(TetherController __instance)
        {
            try { return sNow == null || sNow.Ready(__instance); }
            catch (Exception e) { Coop.Instance.Log.LogError("Tethering players: " + e); if (sNow != null) sNow.mStart = -1; return true; }
        }

        static bool BeforePlacing(TetherController __instance)
        {
            try { return sNow == null || sNow.Placing(__instance); }
            catch (Exception e) { Coop.Instance.Log.LogError("Tethering players: " + e); return true; }
        }

        static bool Pressed(Act act) { return LynxControlExtensions.GetInputWasPressed(LynxControls.Instance, act); }
        static bool Released(Act act) { return LynxControlExtensions.GetInputWasReleased(LynxControls.Instance, act); }

        // False when this PC takes the press, because it is about a player.
        bool Ready(TetherController tool)
        {
            mTool = tool;
            // With a player on the grapple this button places nothing: it is the one that reels them in as well. The game does the same while it holds a part, but it knows nothing of players.
            if (mCatch.Victim >= 0) { if (mStart >= 0) Cancel(); return !Pressed(Act.PlaceTether); }
            if (!Allowed) { mStart = -1; return true; }
            if (mStart >= 0)   // holding the button, from a player
            {
                var eyes = LynxCameraController.MainCameraTransform;
                if (Pressed(Act.CancelTether) || Pressed(Act.GrappleCancel) || eyes == null || !Enumerable.Contains(mCoop.Visible(), mStart)) { Cancel(); return false; }
                if (!Released(Act.PlaceTether)) { Preview(mCatch.Chest(mStart), eyes.position + eyes.forward * 6); return false; }
                var start = mStart; Cancel();
                var other = Aim(tool);
                if (other >= 0 && other != start) { Place(tool, start, other, new RopeEnd()); return false; }
                RaycastHit hit;
                if (HitPart(tool, out hit)) { Place(tool, start, -1, OwnRopes.Place(hit.rigidbody, hit.point, hit.normal)); return false; }
                Sound(tool, false);
                return false;
            }
            if (!Pressed(Act.PlaceTether) || Doing.Tool() != Tool.Grapple) return true;
            var who = Aim(tool);
            if (who < 0) return true;
            if (mLines.ContainsKey(Key(Me, who))) { LetGo(Key(Me, who), "tethered again"); return false; }
            if (mCatch.SafeNow(who)) { mCoop.Tell(mCoop.NameOf(who) + " just broke free. Give them a moment.", 3); return false; }
            if (!CanSpend(tool)) return true;   // the game says there are none left
            mStart = who;
            Invoke(tool, "SpawnFireFX");
            return false;
        }

        // Started on a part, as the game does. Let go over a player: this PC makes it.
        bool Placing(TetherController tool)
        {
            mTool = tool;
            if (!Allowed || !Released(Act.PlaceTether) || !Its.Started.Of(tool)) return true;
            var who = Aim(tool);
            if (who < 0) return true;
            var start = Its.Start.Of(tool);
            var body = start.HookedBody;
            if (body == null) return true;
            var point = body.transform.TransformPoint(start.LocalAttachPoint);
            var normal = body.transform.TransformDirection(start.LocalNormal);
            Invoke(tool, "ClearTetherState");
            var preview = Its.Preview.Of(tool); if (preview != null) preview.positionCount = 0;
            if (mCatch.SafeNow(who)) { mCoop.Tell(mCoop.NameOf(who) + " just broke free. Give them a moment.", 3); return false; }
            Place(tool, who, -1, OwnRopes.Place(body, point, normal));
            return false;
        }

        void Place(TetherController tool, int victim, int other, RopeEnd anchor)
        {
            if (!Spend(tool)) { Sound(tool, false); return; }
            var key = Key(Me, victim);
            if (mLines.ContainsKey(key)) LetGo(key, "replaced");
            mLines[key] = new Line { Owner = Me, Victim = victim, Other = other, Anchor = anchor, Number = ++sNumber, Heard = Time.realtimeSinceStartup };
            Placed++;
            Send(mLines[key], true, false);
            Sound(tool, true);
            mCoop.Tell("You tethered " + mCoop.NameOf(victim) + (other >= 0 ? " to " + mCoop.NameOf(other) : "") + ". Recall your tethers to let go.", 3);
            mCoop.Log.LogInfo("Tethered " + mCoop.NameOf(victim) + (other >= 0 ? " to " + mCoop.NameOf(other) : " to a part"));
        }

        // For tests: as if this player tethered the other to a point in the world.
        public void TestTether(int victim, Vector3 at)
        {
            var key = Key(Me, victim);
            mLines[key] = new Line { Owner = Me, Victim = victim, Anchor = OwnRopes.Place(null, at, Vector3.up), Number = ++sNumber, Heard = Time.realtimeSinceStartup };
            Placed++;
            Send(mLines[key], true, false);
        }

        internal void Cancel() { mStart = -1; if (mPreview != null) { mPreview.Remove(); mPreview = null; } }

        void Preview(Vector3 from, Vector3 to)
        {
            if (mPreview == null) { var looks = OwnRopes.TetherLooks(); if (looks == null) return; mPreview = new RopeLine(null, looks); }
            mPreview.Show(from, Vector3.zero, to, Vector3.zero, false);
        }

        // The player the tether points at, within its reach and in plain sight; -1 for none.
        int Aim(TetherController tool, out int spot) { return Aiming.At(mCoop, Data(tool) != null ? Data(tool).LaunchRange : 30, Dials.Tether.Aim / 100, out spot); }
        int Aim(TetherController tool) { int spot; return Aim(tool, out spot); }

        // Whether one is being placed: the button went down on a player or a part, and is still held.
        internal bool Places { get { return mStart >= 0 || (mTool != null && mTool.State == TetherController.TetherState.Placing); } }

        // Whom the button would take now, or -1: by its press, or while one is being placed by letting go. spot: the place in SpotsOf(them) that is
        // closest to the aim. May be asked in every frame.
        internal int Aims(out int spot)
        {
            spot = -1;
            if (mTool == null || !Allowed || mCatch.Stunned || mCatch.Victim >= 0 || Doing.Tool() != Tool.Grapple) return -1;   // with somebody on the grapple, the button isn't for tethers
            var who = Aim(mTool, out spot);
            if (who >= 0 && Takes(who)) return who;
            spot = -1; return -1;
        }

        // What Ready and Placing do with them.
        bool Takes(int who)
        {
            if (mStart >= 0) return who != mStart;
            if (Places) { if (!Its.Started.Of(mTool)) return false; }
            else if (mLines.ContainsKey(Key(Me, who))) return true;   // it lets them go
            return !mCatch.SafeNow(who) && CanSpend(mTool);
        }

        static readonly MethodInfo sPoint = AccessTools.Method(typeof(TetherController), "TryGetTetherPoint");
        static bool HitPart(TetherController tool, out RaycastHit hit)
        {
            var args = new object[] { new RaycastHit() };
            var ok = (bool)sPoint.Invoke(tool, args);
            hit = (RaycastHit)args[0];
            return ok && hit.rigidbody != null;
        }

        static void Invoke(TetherController tool, string method) { AccessTools.Method(typeof(TetherController), method).Invoke(tool, null); }
        static ITethersData Data(TetherController tool) { return Its.Data.Of(tool); }

        static bool CanSpend(TetherController tool) { return tool.UnlimitedTethers || tool.NumAvailableTethers > 0; }
        static bool Spend(TetherController tool)
        {
            if (tool.UnlimitedTethers) return true;
            if (tool.NumAvailableTethers <= 0) return false;
            AccessTools.PropertySetter(typeof(TetherController), "NumAvailableTethers").Invoke(tool, new object[] { tool.NumAvailableTethers - 1 });
            return true;
        }

        static void Sound(TetherController tool, bool good)
        {
            var data = Data(tool);
            if (data != null) Main.EventSystem.Post(MasterSFXEvent.GetEvent(good ? data.TetherPlacedGoodAudioEvent : data.TetherPlacedBadAudioEvent));
        }

        // ---- Keeping them

        IEnumerable<int> Mine() { return mLines.Where(p => p.Value.Owner == Me).Select(p => p.Key).ToArray(); }

        void Send(Line line, bool on, bool broke)
        {
            mSend(Msg.Leash, new Leash { Visit = mCoop.Visit, Owner = (byte)line.Owner, Victim = (byte)line.Victim, OtherPlayer = line.Other < 0 ? Leash.NoPlayer : (byte)line.Other, Anchor = line.Anchor, On = on, Broke = broke, Number = line.Number }.ToBytes());
        }

        public void Receive(int from, Leash leash)
        {
            if (leash.Visit != mCoop.Visit) return;
            var key = Key(leash.Owner, leash.Victim);
            if (leash.Broke)   // from the one tethered
            {
                if (from != leash.Victim && from != leash.OtherPlayer) return;
                Line gone;
                if (mLines.TryGetValue(key, out gone) && !Leash.Newer(gone.Number, leash.Number)) { Snap(gone); mLines.Remove(key); }
                Over(key, leash.Number);
                mCatch.MarkSafe(from);
                if (leash.Owner == Me) mCoop.Tell(mCoop.NameOf(from) + " broke free of your tether.", 3);
                return;
            }
            if (from != leash.Owner || leash.Owner == Me) return;
            Line line;
            if (!leash.On) { if (mLines.TryGetValue(key, out line)) { Remove(line); mLines.Remove(key); } Over(key, leash.Number); return; }
            ushort over;
            if (!Allowed || (mOver.TryGetValue(key, out over) && !Leash.Newer(leash.Number, over))) return;   // on its way when somebody broke free of it
            if (!mLines.TryGetValue(key, out line))
            {
                line = mLines[key] = new Line { Owner = leash.Owner, Victim = leash.Victim };
                if (leash.Victim == Me || leash.OtherPlayer == Me) { Tethered++; mCoop.Log.LogInfo("Tethered by " + mCoop.NameOf(from)); }
            }
            line.Other = leash.OtherPlayer == Leash.NoPlayer ? -1 : leash.OtherPlayer;
            line.Anchor = leash.Anchor; line.Number = leash.Number;
            line.Heard = Time.realtimeSinceStartup;
        }

        void Over(int key, ushort number) { ushort had; if (!mOver.TryGetValue(key, out had) || Leash.Newer(number, had)) mOver[key] = number; }

        void LetGo(int key, string why)
        {
            Line line;
            if (!mLines.TryGetValue(key, out line)) return;
            if (line.Owner == Me) { Send(line, false, false); LetGoes++; }
            Remove(line);
            mLines.Remove(key);
            mCoop.Log.LogInfo("A player tether let go: " + why);
        }

        void LetGoAll(string why) { foreach (var key in Mine()) LetGo(key, why); }

        // Their owner has left: the lines go now, and not only once nothing was heard of them for a while.
        public void Gone(int player)
        {
            foreach (var line in mLines.Where(p => p.Value.Owner == player).ToArray()) { Remove(line.Value); mLines.Remove(line.Key); }
            foreach (var key in mOver.Keys.Where(k => k / 16 == player).ToArray()) mOver.Remove(key);   // whoever comes back begins to count again
        }

        static void Remove(Line line) { if (line.Rope != null) { line.Rope.Remove(); line.Rope = null; } }
        void Snap(Line line) { if (line.Rope != null && line.Rope.Path != null) mCatch.AddSnap(new RopeSnap(line.Rope)); Remove(line); }

        // Where each end is now; false when one is gone.
        bool Ends(Line line, out Vector3 near, out Vector3 far, out Vector3 farWay)
        {
            near = far = farWay = Vector3.zero;
            if (!Here(line.Victim)) return false;
            near = Chest(line.Victim);
            if (line.Other >= 0) { if (!Here(line.Other)) return false; far = Chest(line.Other); farWay = (near - far).normalized; return true; }
            var p = line.Anchor.Point; var n = line.Anchor.Normal;
            if (line.Anchor.Part == 0) { far = new Vector3(p.X, p.Y, p.Z); farWay = new Vector3(n.X, n.Y, n.Z); return true; }
            var part = Cutting.Find(line.Anchor.Part);
            if (part == null) return false;
            far = part.transform.TransformPoint(new Vector3(p.X, p.Y, p.Z)); farWay = part.transform.TransformDirection(new Vector3(n.X, n.Y, n.Z));
            return true;
        }

        bool Here(int player) { return player == Me ? Doing.MyBody() != null : Enumerable.Contains(mCoop.Visible(), player); }
        Vector3 Chest(int player) { if (player != Me) return mCatch.Chest(player); var body = Doing.MyBody(); return body.position; }

        // Every frame.
        public void Update(bool playing)
        {
            var now = Time.realtimeSinceStartup;
            if (!Allowed) { if (mLines.Count > 0) { LetGoAll("tethering players is off"); foreach (var l in mLines.Values) Remove(l); mLines.Clear(); } Cancel(); return; }
            // The game's recall, wherever the grapple is: the game only looks for it at some moments, and only for its own tethers.
            if (Mine().Any() && (TestRecall != null ? TestRecall() : playing && Doing.Tool() == Tool.Grapple && Pressed(Act.RecallTethers))) LetGoAll("recalled");
            var send = now >= mNextSend;
            if (send) mNextSend = now + Again;
            foreach (var pair in mLines.ToArray())
            {
                var line = pair.Value;
                if (line.Owner != Me && now - line.Heard > Forget) { Remove(line); mLines.Remove(pair.Key); continue; }
                Vector3 near, far, way;
                var ends = Ends(line, out near, out far, out way);
                if (line.Owner == Me)
                {
                    if (!ends && (line.Anchor.Part != 0 && Cutting.Find(line.Anchor.Part) == null || !Enumerable.Contains(mCoop.OtherIds(), line.Victim))) { LetGo(pair.Key, "an end is gone"); continue; }
                    if (ends && Vector3.Distance(near, far) > Dials.Tether.Longest) { LetGo(pair.Key, "too far apart"); continue; }
                    if (send) Send(line, true, false);
                }
                if (!ends) { if (line.Rope != null) line.Rope.Hide(); continue; }
                if (line.Rope == null) { var looks = OwnRopes.TetherLooks(); if (looks == null) continue; line.Rope = new RopeLine(null, looks); }
                line.Rope.Show(far, way, near, (far - near).normalized, true);
            }
        }

        // With the game's physics: this player is pulled toward the far end of each tether on them.
        public void Drag(bool free)
        {
            if (!free || mCoop.Level == null) return;
            var body = Doing.MyBody();
            if (body == null || body.isKinematic) return;
            foreach (var line in mLines.Values)
            {
                if (line.Victim != Me && line.Other != Me) continue;
                Vector3 near, far, way;
                if (!Ends(line, out near, out far, out way)) continue;
                if (line.Other == Me) { var swap = near; near = far; far = swap; }   // player to player: each is pulled to the other
                if (line.Other >= 0) far = mCoop.ByNow(line.Other == Me ? line.Victim : line.Other, far);
                var to = far - body.position;
                var distance = to.magnitude;
                if (distance < 0.01f) continue;
                var dir = to / distance;
                var pull = Leash.PullAt(distance, Vector3.Dot(body.velocity, dir), Dials.Tether.Strength / 100, Time.fixedDeltaTime);   // as strong as the host has it now
                if (pull <= 0) continue;
                body.AddForce(dir * pull, ForceMode.Acceleration);
                View.Did(Cause.Tether, 0);
            }
        }

        // This player broke free of every tether on them.
        public void BreakFree()
        {
            foreach (var pair in mLines.ToArray())
            {
                var line = pair.Value;
                if (line.Victim != Me && line.Other != Me) continue;
                Send(line, false, true);
                Snap(line);
                mLines.Remove(pair.Key); Over(pair.Key, line.Number);
                Broken++;
            }
        }

        public void Stop()
        {
            if (sNow == this) sNow = null;
            // After a click on Disconnect there is nobody to tell, and no number to know this player's own by. The ropes go all the same.
            try { if (mCoop.Session != null) foreach (var key in Mine()) { Line line; if (mLines.TryGetValue(key, out line)) Send(line, false, false); } }
            finally { foreach (var line in mLines.Values) Remove(line); mLines.Clear(); Cancel(); }
        }
    }
}
