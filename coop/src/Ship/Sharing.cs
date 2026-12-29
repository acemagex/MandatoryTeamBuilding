// Keeps the ship the same for everyone while it is taken apart.
//
// The host's game decides. It notes every split, broken joint and lost part, and tells how the groups of parts move. A
// joining player's game makes the same changes, and steers its parts to where the host has them. Cuts, broken joints and
// burning by a joining player are sent to the host, which makes them. Whoever holds something steers it: while a joining
// player grabs or grapples a group, the host and the others follow them.
//
// This file has the beginning and the end, the messages and what is done in each frame. The rest is beside it:
// Cuts.cs, Groups.cs, Movement.cs, Holding.cs, Nudges.cs, Burning.cs, Explosions.cs, Reactors.cs and Salvage.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;
using static ShipCoop.Vectors;

namespace ShipCoop
{
    public sealed partial class Sharing : Movement.IShip
    {
        const float LostEvery = 0.25f;

        static Sharing sNow;                               // the ship being shared, for the patches below
        public static Sharing Current { get { return sNow; } }
        public bool CaughtUp { get { return !mWaiting.Behind && mExpected.Count == 0; } }   // some may still wait for their moment
        public bool SalvageWaits => mWaiting.Any(f => f.Type == Msg.Salvage);   // and what these are worth isn't counted here yet

        readonly Action<Msg, byte[]> mSend;                // to the host, or to everyone
        public Action<int, Msg, byte[], Happened?> Answer;   // host: to one player only, in turn with everything else. With the moment, if it has one
        public Action<Msg, byte[]> Loosely;                // the same, for movement: it may get lost, and nothing waits for it
        public Action<int> Missed;                         // joining: a change to the ship is missing, from this one on. -1: and asking for it didn't help (Row.cs)
        public Action<int, Msg, byte[], bool> Except;      // host: what one player says about what they move, to all others; whether loosely
        public Action<List<Vec>> Eyes;                     // host: puts in where the others are
        public Action<List<Someone>> Dead;                 // puts in the pieces of the dead

        readonly Journal mLog;
        public readonly ShipLog Log;
        public bool Follows { get; private set; }          // joining player: the host decides
        public bool Changed { get; private set; }          // changed by this PC's own game, so following another host needs a fresh copy
        readonly int[] mCuts = new int[2], mPulls = new int[2], mBurns = new int[2], mCarried = new int[2];   // messages from joining players: sent or received, and ignored

        readonly Agenda<Frame> mWaiting = new Agenda<Frame>();   // joining: the host's changes, in its order, until their moment
        public Happened? When { get; private set; }        // hosting: the moment that belongs to what is said right now, if a guest's question is why. Else it is now
        int mPause, mCountPause;
        readonly Progress mProgress = new Progress();      // joining
        Row mRow;                                          // joining: which change is next
        float mNextLost;
        public int Me;                                     // our player number
        public readonly Movement Moving;
        public readonly Switches Switches;
        public readonly Air Air;
        public readonly Fires Fires;
        public readonly Cold Cold;

        public Sharing(int visit, bool follows, Part[] hosts, Action<Msg, byte[]> send, Journal log)
        {
            mSend = send; mLog = log; Follows = follows;
            Log = new ShipLog(visit); mRow = new Row(visit); Moving = new Movement(this); Hold = new Holding(this); Impacts = new Impacts(Hold, this);
            try
            {
                Cutting.Forget();
                Cutting.Problem = text => mLog.LogWarning("Sharing: " + text);
                Cutting.Done = OnSplits;
                Switches = new Switches(visit, follows, send, log) { Changes = () => Log.Steps };
                Air = new Air(visit, send, log);
                Fires = new Fires(visit, follows, send, log);
                Cold = new Cold(visit, follows, send, log);
                Switches.Settling = Air.Settling;
                var objects = Resources.FindObjectsOfTypeAll<StructurePart>().Where(p => p.gameObject.scene.IsValid() && p.EntityBlueprintComponent != null && p.EntityBlueprintComponent.LastKnownShipMemberID.IsValid()).ToArray();
                var parts = objects.Select(o =>
                {
                    var p = o.transform.position;
                    return new Part { Id = o.EntityBlueprintComponent.LastKnownShipMemberID.Value.Value, X = p.x, Y = p.y, Z = p.z };
                }).ToArray();
                var names = hosts == null ? PartNames.Host(parts) : PartNames.Join(hosts, parts);
                for (var i = 0; i < objects.Length; i++) if (names[i] != 0) Cutting.Name(objects[i], names[i]);
                Cutting.OnlyOurs = follows;
                if (follows) GoQuiet();
                sNow = this; Hold.Begin(); Impacts.Begin();
                FindGroups();
                Moving.Start();
                mLog.LogInfo("Sharing changes to the ship: " + names.Count(n => n != 0) + " parts in " + mGroups.Count + " groups, " + (follows ? "following the host" : "deciding"));
            }
            catch (Exception) { Stop(); throw; }   // nobody else has it yet
        }

        // Also when the constructor failed halfway: then some of these aren't there yet.
        public void Stop()
        {
            Hold?.End(); Impacts?.End(); Moving?.Stop();   // first: an error in what comes next must not leave the game's hands with us, or a body held
            // What this PC held back while it followed the host is the game's again: fires wear parts down, leaks run dry, and what drifts
            // off is gone. First, as the parts still have their names.
            if (Follows)
            {
                try { Fires?.Forget(); } catch (Exception e) { mLog.LogWarning("Fires: couldn't let go: " + e.GetBaseException()); }
                Cold?.Forget();   // catches its own
            }
            Switches?.Stop(); Fires?.Stop(); Cold?.Stop();
            if (sNow == this || sNow == null) LetGo();
        }

        static void LetGo()
        {
            sNow = null;
            Cutting.OnlyOurs = false; Cutting.Done = null;   // first: with OnlyOurs left on, the game's own cuts do nothing
            try { CutPreview.Clear(); } finally { Cutting.Forget(); }
        }

        // The host has gone, or this player starts hosting: from here on this PC decides for itself.
        public void Decide()
        {
            if (!Follows) return;
            Follows = Switches.Follows = Fires.Follows = Cold.Follows = false;
            Air.Forget(); Fires.Forget(); Cold.Forget();
            mQuiet = false; mSafe.Clear(); mCooled.Clear(); mMeltsSince.Clear();
            Cutting.OnlyOurs = false;
            CutPreview.Clear(); mMending.Clear();
            var left = mWaiting.All(); mWaiting.Clear();
            mFinishing.Clear(); mFinishing.UnionWith(mExpected.Keys);
            Hold.Clear(); Moving.Decide(); mExpected.Clear(); mApart.Clear(); mJoined.Clear(); mMelting.Clear(); mStray.Clear(); mStraySince.Clear();
            foreach (var frame in left) try { Finish(frame); } catch (Exception e) { mLog.LogWarning("Sharing: couldn't finish " + frame.Type + ": " + e.GetBaseException()); }
        }

        // The host had done this, and it only waited for its moment here. Now it is done as this PC's own, with numbers of its own. What says how
        // everything is, of rooms, fires and cold, is this PC's to say from now on.
        void Finish(Frame frame)
        {
            switch (frame.Type)
            {
                case Msg.Cuts: var cuts = CutsDone.From(frame.Body); if (cuts.Visit == Log.Visit) foreach (var split in cuts.Splits) { split.Pieces = new Piece[0]; split.When = Coop.Moment; Cutting.Ask(split); } break;
                case Msg.Joints: var joints = JointsBroken.From(frame.Body); if (joints.Visit == Log.Visit) Break(joints); break;
                case Msg.Gone: var gone = PartsGone.From(frame.Body); if (gone.Visit == Log.Visit) foreach (var part in gone.Parts.Select(Cutting.Find).Where(p => p != null)) DestroyObjectsSystem.TryMarkObjectForDestruction(part.gameObject, 0); break;
                case Msg.Salvage: var salvaged = Salvaged.From(frame.Body); if (salvaged.Visit == Log.Visit) Campaign.Mirror(salvaged); break;
                case Msg.Burn: var burn = Burning.From(frame.Body); if (burn.Visit == Log.Visit) Burn(burn); break;
            }
        }

        public bool Follow()
        {
            if (Changed) return false;
            Follows = Switches.Follows = Fires.Follows = Cold.Follows = Cutting.OnlyOurs = true;
            Air.Forget(); Fires.Forget(); Cold.Forget();
            mFinishing.Clear();
            GoQuiet(); Hold.Clear(); Moving.Follow(); mProgress.Restart(Log.Steps); mRow = new Row(Log.Visit, Log.Steps); mShaken.Clear(); mNamed.Clear();
            return true;
        }

        public string Summary()
        {
            return "Shared changes: " + Log.Steps + " steps" + (Follows ? ", " + Made + " cuts made, " + Different + " different, " + Missing + " without a part, " + mWaiting.Count + " waiting, " + mWaiting.Report() + " (longest " + mQueued.ToString("F1") + " s, " + mQueuedWhat + "), " + Moving.MovesIn + " moves received, " + Moving.Jumps + " put in place, " + LostHere + " lost here first (the host agreed on " + mAgreed + ", at most " + mLongest.ToString("F1") + " s later, " + mLostAt.Count + " not yet), " + Defused + " explosions left to the host, " + PutOut + " fires left to the host, " + Blasts + " shown, " + Pushed + " pushed this player, " + Loosened + " taken loose, " + (TestStuck ? mStuck + " joints left whole for the test, " : "") + mSeparated + " groups separated, " + mMelted + " melted here (" + mMeltWaits + " frames waited for the host, " + mMeltsBack + " came back), " + mJoined.Count + " still joined, " + mStrays + " strays asked about, " + mStray.Count + " now, " + Rejoined + " joined again, " + mKeepMissing + " joints to parts that aren't here, " + CutPreview.Summary() : ", " + Moving.MovesOut + " moves sent, " + Refused + " requests refused, " + Cutting.Late + " second cuts made in the pieces") + ", " + mGroups.Count + " groups. " + (Follows ? "Sent" : "Received") + ": " + Count("cuts", mCuts) + ", " + Count("pulls", mPulls) + ", " + Count("burns", mBurns) + ", " + Count("carried", mCarried) + ". " + Switches.Summary() + (Follows ? ", " + Air.Fixed + " rooms put right, " + Fires.Summary() : "");
        }

        static string Count(string what, int[] n) { return n[0] + " " + what + (n[1] == 0 ? "" : " (" + n[1] + " for another ship)"); }

        bool Ours(int visit, int[] count) { count[0]++; if (visit == Log.Visit) return true; count[1]++; return false; }

        // ---- Messages

        public void Receive(Frame frame)
        {
            // Everything else is made in turn, and a cut can take a while. What moves meanwhile doesn't wait for that.
            if (frame.Type == Msg.Moves) { var moves = Travel.From(frame.Body); if (Follows || Ours(moves.Visit, mCarried)) Moving.Hear(moves, frame); return; }
            if (Follows && frame.Type == Msg.Owners) { Hold.Receive(Owners.From(frame.Body)); return; }   // about who may move a part from now on. Nothing of it is seen
            if (Follows) { Wait(frame); return; }
            At(Messages.Of(frame.Type).InTime ? frame.When : (Happened?)null, () => Asked(frame));   // what comes of it belongs to their moment
        }

        void At(Happened? when, Action what) { var was = When; When = when; try { what(); } finally { When = was; } }

        // Joining: until its moment.
        void Wait(Frame frame)
        {
            var due = Due.InTurn;                          // an answer, which has no moment
            if (Messages.Of(frame.Type).InTime)
            {
                // What this player used or melted comes back from the host like everything else. It is done here already, and as their own it would hurry
                // along whatever others did before it, twenty times a second. The end of melting is kept: that is the host's yes.
                if (frame.When.By == Me && frame.Type == Msg.Use) return;
                if (frame.When.By == Me && frame.Type == Msg.Burn) { var burn = Burning.From(frame.Body); if (burn.Amount < burn.Max) return; }
                due = frame.When.By == Happened.Past || frame.When.By == Me || TakesMine(frame) ? Due.Now : Due.InTime;
            }
            mWaiting.Add(frame, frame.When, due, Coop.Moment.Time);
        }

        // Something is cut or taken off what this player holds. That doesn't wait: their hand is at now.
        bool TakesMine(Frame frame)
        {
            var names = frame.Type == Msg.Cuts ? CutsDone.From(frame.Body).Splits.Select(s => s.Part) : frame.Type == Msg.Joints ? new[] { JointsBroken.From(frame.Body).Part } : frame.Type == Msg.Gone ? PartsGone.From(frame.Body).Parts : null;
            return names != null && names.Any(name => { var group = GroupOf(name); return group != null && Hold.Mine(group.Name); });
        }

        // Hosting: what a guest asks for.
        void Asked(Frame frame)
        {
            switch (frame.Type)
            {
                case Msg.Use: Switches.Receive(Use.From(frame.Body), frame.From); break;
                case Msg.Cut:
                    var cut = CutRequest.From(frame.Body); cut.Split.When = frame.When;
                    if (cut.Visit == Log.Visit) Touch(cut.Split.Part, frame.From);
                    if (Ours(cut.Visit, mCuts) && !Cutting.Ask(cut.Split)) Refused++;
                    break;
                case Msg.Joints:
                    var joints = JointsBroken.From(frame.Body);
                    if (joints.Visit == Log.Visit) Touch(joints.Part, frame.From);
                    if (Ours(joints.Visit, mPulls) && !Break(joints)) Refused++;
                    break;
                case Msg.Burn:
                    var burn = Burning.From(frame.Body);
                    if (!Ours(burn.Visit, mBurns)) break;
                    TouchGroup(burn.Part, frame.From);
                    if (Burn(burn)) mSend(Msg.Burn, frame.Body);   // so that everyone sees it glow, and go
                    break;
                case Msg.Where:
                    var where = PartsGone.From(frame.Body);
                    if (where.Visit == Log.Visit) foreach (var name in where.Parts.Take(MostStrays)) Moving.Want(name);
                    break;
                case Msg.Together:
                    var ask = Together.From(frame.Body);
                    var whole = ask.Visit == Log.Visit ? GroupOf(ask.Part) : null;   // if it's gone, they will hear that anyway
                    if (whole != null) Answer(frame.From, Msg.Together, new Together { Visit = Log.Visit, Part = ask.Part, Parts = whole.Parts.ToArray() }.ToBytes(), null);
                    break;
                case Msg.Gripped: Hold.Receive(frame.From, Gripped.From(frame.Body)); break;
                case Msg.Pulled: Hold.Receive(frame.From, Pulled.From(frame.Body)); break;
                case Msg.Shove: Hold.Receive(frame.From, Shove.From(frame.Body)); break;
                case Msg.Knock: Impacts.Receive(frame.From, Knock.From(frame.Body)); break;
            }
        }

        // For someone who has just joined: everything that has changed, then where everything is now.
        public IEnumerable<KeyValuePair<Msg, byte[]>> Story()
        {
            var made = 0;
            foreach (var press in Switches.Story(0)) yield return press;
            foreach (var change in Log.All()) { yield return change; foreach (var press in Switches.Story(++made)) yield return press; }
            foreach (var change in Switches.Story()) yield return change;
            foreach (var change in Air.Story()) yield return change;
            foreach (var change in Fires.Story()) yield return change;
            foreach (var change in Cold.Story()) yield return change;
            FindGroups();
            foreach (var moves in Moving.Story()) yield return new KeyValuePair<Msg, byte[]>(Msg.Moves, moves);
            foreach (var owners in Hold.Story()) yield return new KeyValuePair<Msg, byte[]>(Msg.Owners, owners.ToBytes());   // after where everything is: that is the host's word, also about what others move
            yield return new KeyValuePair<Msg, byte[]>(Msg.Safe, new PartsGone { Visit = Log.Visit, Parts = FindSafe() }.ToBytes());   // last: from here on they are up to date
        }

        public static bool TestStuck;
        int mStuck;
        float mQueued; Msg mQueuedWhat;   // the longest that something from the host waited here
        public int TimesAsked => mRow.Asked;               // the same: how often a change was missing
        public bool Misses => mRow.Missing;
        public int Carried { get { return mCarried[0]; } }   // for tests

        void Work()
        {
            if (mExpected.Count > 0 && (Cutting.AllMade || Time.realtimeSinceStartup >= mExpectedUntil))   // what still stands here then never comes, and everything after it waits
            {
                mLog.LogWarning("Sharing: " + mExpected.Count + " cuts did nothing here, known after " + (Time.realtimeSinceStartup - mExpectedUntil + 2).ToString("F1") + " s: " + string.Join(" ", mExpected.Keys.Take(20).Select(n => n.ToString("x")).ToArray()));
                Missing += mExpected.Count;
                mExpected.Clear();
            }
            // One step at a time, as a step can cut what an earlier one made.
            Frame frame;
            while (mWaiting.Peek(out frame))
            {
                if (mExpected.Count > 0) return;
                if (mCountPause > 0 && frame.Type == Msg.Gone) { mCountPause--; return; }   // let the game count what was salvaged first
                if (mPause > 0 && (frame.Type == Msg.Cuts || frame.Type == Msg.Salvage)) { mPause--; return; }   // let the game work out what is still joined first
                if (!mWaiting.Next(Coop.ShownOf, Coop.Moment.Time, out frame)) return;
                var waited = (float)(Session.Now - frame.At);
                if (waited > mQueued) { mQueued = waited; mQueuedWhat = frame.Type; }
                switch (frame.Type)
                {
                    case Msg.Safe:
                        var safe = PartsGone.From(frame.Body);
                        if (safe.Visit == Log.Visit) { mSafe = new HashSet<ulong>(safe.Parts); mToldSafe = true; mNextSafe = 0; }
                        break;
                    case Msg.Use: if (frame.When.By == Happened.Past) Switches.CatchUp(Use.From(frame.Body)); else Switches.Receive(Use.From(frame.Body), 0); break;
                    case Msg.Switched: Switches.Receive(Switched.From(frame.Body)); break;
                    case Msg.Shove: Hold.Receive(0, Shove.From(frame.Body)); break;
                    case Msg.Rooms: Air.Receive(RoomsNow.From(frame.Body)); break;
                    case Msg.Hazards: Fires.Receive(HazardsNow.From(frame.Body)); break;
                    case Msg.Cold: Cold.Receive(ColdNow.From(frame.Body)); break;
                    case Msg.Salvage:
                        var salvaged = Salvaged.From(frame.Body);
                        if (salvaged.Visit != Log.Visit) break;
                        try { Campaign.Mirror(salvaged); } catch (Exception e) { mLog.LogWarning("Campaign: couldn't count salvage along: " + e); }
                        mCountPause = 3;
                        break;
                    case Msg.Burn:
                        var burn = Burning.From(frame.Body);
                        Melting melting;
                        if (burn.Visit == Log.Visit && burn.Amount >= burn.Max && mMelting.TryGetValue(burn.Part, out melting)) melting.Agreed = true;
                        if (burn.Visit == Log.Visit && (burn.Part != mBurning || Time.time - mBurnedAt > 1 || burn.Amount >= burn.Max)) Burn(burn);   // not our own coming back, until the host says it is done
                        break;
                    case Msg.Cuts:
                        var cuts = CutsDone.From(frame.Body);
                        if (!Take(cuts.Visit, cuts.Step)) break;
                        Log.Keep(frame.Type, frame.Body);
                        foreach (var split in cuts.Splits) if (Cutting.Make(split)) mExpected[split.Part] = split; else Missing++;
                        mExpectedUntil = Time.realtimeSinceStartup + 2;
                        mPause = 2;
                        return;
                    case Msg.Joints:
                        var joints = JointsBroken.From(frame.Body);
                        if (!Take(joints.Visit, joints.Step)) break;
                        Log.Keep(frame.Type, frame.Body);
                        if (TestStuck && joints.Keep.Length > 0) { mStuck++; break; }
                        Break(joints);   // the part may have burned away here already
                        mPause = 2;
                        break;
                    case Msg.Together:   // in its turn, so after every change the host had made when it answered
                        var it = Together.From(frame.Body);
                        Doubt doubt;
                        if (it.Visit == Log.Visit && mMending.TryGetValue(it.Part, out doubt) && doubt.Waiting) { doubt.Waiting = false; if (Join(it)) mPause = 2; break; }
                        if (it.Visit != Log.Visit || it.Parts.Length == 0 || !mJoined.TryGetValue(it.Part, out doubt) || !doubt.Waiting) break;   // late, or no longer needed
                        doubt.Waiting = false;
                        if (Separate(it)) mPause = 2;
                        // Nothing to take loose: the host has the two together as well. After a part was joined again the host has named its group twice.
                        else { var same = GroupOf(it.Part); if (same != null && same.Parts.All(new HashSet<ulong>(it.Parts).Contains)) { doubt.Asked = 0; doubt.Next = Time.time + 15; } }
                        break;
                    case Msg.Gone:
                        var gone = PartsGone.From(frame.Body);
                        if (!Take(gone.Visit, gone.Step)) break;
                        Log.Keep(frame.Type, frame.Body);
                        foreach (var name in gone.Parts)
                        {
                            float lostAt;
                            if (mLostAt.TryGetValue(name, out lostAt)) { mLostAt.Remove(name); mAgreed++; mLongest = Mathf.Max(mLongest, Time.realtimeSinceStartup - lostAt); }
                            var part = Cutting.Find(name);
                            if (part != null) DestroyObjectsSystem.TryMarkObjectForDestruction(part.gameObject, 0);
                            Cutting.Lose(name);
                        }
                        break;
                }
            }
        }

        bool Take(int visit, int step)
        {
            if (!mRow.Take(visit, step)) return false;
            mProgress.Start(step, Time.frameCount);
            return true;
        }

        // What the last changes led to can be seen now, so what was said about it can be followed.
        void CatchUp()
        {
            if (!mProgress.Look(Time.frameCount, mExpected.Count > 0)) return;
            mNextGroups = 0;
            Moving.CatchUp();
        }

        // For tests: what had to be put in place most often, and what is furthest off now.
        public string Trouble()
        {
            var off = mGroups.Values.Where(g => g.Goal != null && g.Body != null && Cutting.Find(g.Goal.Name) != null).Select(g => new { g, d = Off(g.Goal, Cutting.Find(g.Goal.Name).transform.position) }).OrderByDescending(x => x.d).Take(5);
            Func<ulong, string> what = n => { var p = Cutting.Find(n); var g = GroupOf(n); return n.ToString("x") + " " + (p == null ? "gone" : p.name.Replace("(Clone)", "")) + (g == null ? "" : ", " + g.Parts.Count + " here" + (g.Goal == null ? ", no goal" : ", " + g.Goal.Move.Parts + " there, speed " + V(g.Goal.Move.Speed).magnitude.ToString("F2"))); };
            return "Put in place most: " + string.Join("; ", Moving.Jumped.OrderByDescending(j => j.Value).Take(8).Select(j => j.Value + "x " + what(j.Key)).ToArray()) + ". Furthest off: " + string.Join("; ", off.Select(x => x.d.ToString("F2") + " m " + what(x.g.Name)).ToArray())
                + ". Loose only here: " + string.Join("; ", mStray.Take(20).Select(what).ToArray())
                + ". Lost here, not agreed: " + string.Join(" ", mLostAt.Keys.Take(60).Select(n => n.ToString("x")).ToArray())
                + ". Waiting: " + string.Join(" ", mWaiting.All().Take(10).Select(f => f.Type.ToString()).ToArray());
        }

        // ---- Every frame

        public void Update(bool connected)
        {
            var start = Timing.Start();
            Air.Look(); Fires.Look();   // before anything changes
            if (Time.realtimeSinceStartup > mNextLost) { mNextLost = Time.realtimeSinceStartup + LostEvery; FindLost(); Timing.Stop("mod: looking for lost parts", start); start = Timing.Start(); }
            if (Follows)
            {
                Work();
                if (connected && mRow.Ask(Time.realtimeSinceStartup, out var from)) { Missed?.Invoke(from); if (!Follows) return; }   // not any more: the ship is loaded again
                CatchUp(); KeepSafe(); HoldMelting(); CutPreview.Update(mWaiting.Behind || mExpected.Count > 0);
            }
            else { if (mFinishing.Count > 0 && Cutting.AllMade) mFinishing.Clear(); Cutting.RunLater(); Calm(); }
            Timing.Stop("mod: making changes", start);
            if (!connected) { Hold.Alone(); Impacts.Alone(true); return; }   // playing alone only keeps the list of changes
            start = Timing.Start();
            if (!Follows && Time.realtimeSinceStartup > mNextTouch) { mNextTouch = Time.realtimeSinceStartup + 0.3f; foreach (var group in Hold.Pulling()) TouchGroup(group, 0); }
            if (Time.realtimeSinceStartup > mNextGroups) { FindGroups(); Timing.Stop("mod: finding groups", start); start = Timing.Start(); }
            FeelParts();
            if (mGained.Count > 200) mGained.Clear();
            LookAtHands();
            if (Follows) AskWhere(); else SendSafe();
            if (Coop.TellNow) { Moving.Tell(); Hold.Over(); }
            Timing.Stop("mod: sending moves", start);
            start = Timing.Start();
            Switches.Me = Me;
            Switches.Update();
            Timing.Stop("mod: switches", start);
            start = Timing.Start();
            if (!Follows) { Air.Tell(); Fires.Tell(); Cold.Tell(); } else if (CaughtUp) { Air.Follow(); Fires.Follow(); Cold.Follow(); }
            Timing.Stop("mod: air and fires", start);
        }

        public string Report() { return Moving.Report() + ". Owners: " + Hold.Report() + ", " + Impacts.Report() + (Follows ? ". Changes: " + mWaiting.Report() : ""); }   // every half minute

        public void FixedUpdate() { Hold.FixedUpdate(); var me = Doing.MyBody(); Moving.Step(me == null ? (Vector3?)null : me.position, me == null ? 0 : me.velocity.magnitude); }

        // ---- What movement needs to know

        int Movement.IShip.Visit { get { return Log.Visit; } }
        int Movement.IShip.Me { get { return Me; } }
        int Movement.IShip.Made { get { return mProgress.Made; } }
        Dictionary<Rigidbody, Group>.ValueCollection Movement.IShip.Groups { get { return mGroups.Values; } }
        Group Movement.IShip.GroupOf(ulong part) { return GroupOf(part); }
        bool Movement.IShip.Shaking(Group group) { return Shaking(group); }
        void Movement.IShip.Told() { mShaken.Told(); }
        void Movement.IShip.Eyes(List<Vec> into) { Eyes?.Invoke(into); }
        void Movement.IShip.Send(Msg type, byte[] body, bool loose) { if (Follows) mCarried[0]++; (loose ? Loosely ?? mSend : mSend)(type, body); }
        void Movement.IShip.SendExcept(int player, Msg type, byte[] body, bool loose) { Except?.Invoke(player, type, body, loose); }
        void Movement.IShip.Dead(List<Someone> into) { Dead?.Invoke(into); }
        void Movement.IShip.Say(string text) { mLog.LogInfo(text); }


        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<ExplosionSystem, EntityQuery> Exploded = new Private<ExplosionSystem, EntityQuery>("mExplodedQuery"), ExplodedReactors = new Private<ExplosionSystem, EntityQuery>("mExplodedReactorQuery");
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Has(typeof(Burns));
            patches.Has(typeof(Blazes));
            patches.Add(typeof(ExplosionSystem), "MarkExplosiveForDestruction", before: "BeforeExploded");
            patches.Add(typeof(BurningTimerSystem), "OnBurnComplete", before: "BeforeBurnt");
            patches.Add(typeof(ExplosionSystem), "SpawnPendingFX", before: "BeforeEffects");
            Cutting.Patch(patches.Of(typeof(Cutting)));
            Cutting.AskHost = split => { sNow.mCuts[0]++; sNow.mSend(Msg.Cut, new CutRequest { Visit = sNow.Log.Visit, Split = split }.ToBytes()); };
            patches.Add(typeof(CuttingTargetable), "Split", before: "BeforeCut", always: "AfterCut");
            patches.Add(typeof(HierarchyProcessor), "OnRemoveHierarchyJoints", before: "BeforeJoints");
            patches.Add(typeof(BreakableJointComponent), "BreakJoints", before: "BeforeBreak", always: "AfterBreak");
            patches.Add(typeof(SalvageAcceptorVolumeBase), "OnTriggerEnter", before: "BeforeSalvage");
            patches.Add(typeof(ScalpelController), "HandleCuttingState", after: "AfterStinger");
            patches.Add(typeof(ExplosionSystem), "OnUpdate", before: "BeforeExplosions", takes: new Type[0]);
            patches.Add(typeof(SalvageNotificationUIController), "AllowSalvageNotification", before: "BeforeNotice");
            patches.Add(typeof(ReactorUIController), "Update", before: "BeforeReactorBox");
            Holding.Patch(patches.Of(typeof(Holding)));
            Impacts.Patch(patches.Of(typeof(Impacts)));
        }
    }

    // Begun and ended by whoever loads the ship (Coop.StartSharing), as it needs the host's list of parts.
    sealed class SharingFeature : Feature
    {
        readonly Coop mCoop;
        public Part[] Hosts;                    // of the host whose ship this is, or null when this PC decides
        public SharingFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Sharing;
        public override When Runs => When.Told;
        public override string WithoutPatches => "Cuts and moved parts won't be shared";
        public override void Patch(PatchSet patches) { Sharing.Patch(patches.Of(typeof(Sharing))); }

        public override void Receive(Inbox on)
        {
            foreach (var change in Messages.All.Where(m => m.About == About.Changes)) on.Receive(change, mCoop.Flow.Change);
            on.Receive(Messages.Again, (frame, again) => TellAgain(frame.From, again.From));
            on.Receive(Messages.Blast, frame =>
            {
                if (mCoop.Share == null || !mCoop.Share.Follows) return; var blast = Messages.Blast.Read(frame.Body);
                mCoop.Share.Show(blast); if (blast.Visit == mCoop.Share.Log.Visit) mCoop.Dead?.Hears(V(blast.At), blast.Push, blast.Reach, blast.Hurt);
            });
        }

        public override void Begin(int visit)
        {
            var share = mCoop.Share = new Sharing(visit, Hosts != null, Hosts, Send, mCoop.Log);
            share.Missed = Missed;
            share.Answer = (to, type, body, when) => { if (mCoop.Session != null && mCoop.Session.IsHost) mCoop.Session.SendTo(to, type, body, when); };
            share.Eyes = into =>
            {
                foreach (var player in mCoop.Visible()) into.Add(V(mCoop.BodyOf(player).position));
                foreach (var player in mCoop.OtherIds())   // the dead look on out of what is left of them. An explosion that kills somebody is right beside them
                {
                    if (!mCoop.Hidden(player)) continue;
                    var all = into.Count; var body = mCoop.Dead == null ? null : mCoop.Dead.All.LastOrDefault(d => d.Player == player && !d.Limb && !d.Old);
                    if (body != null) foreach (var piece in body.Pieces) if (!piece.Figure.Gone) into.Add(V(piece.Middle()));
                    if (into.Count == all && mCoop.WasSeen(player)) into.Add(V(mCoop.BodyOf(player).position));
                }
            };
            share.Loosely = (type, body) => { if (Tells) mCoop.Session.SendLoose(type, body); };
            share.Except = (player, type, body, loose) => { if (Tells && mCoop.Session.IsHost) mCoop.Session.SendExcept(player, type, body, loose); };
            share.Dead = into =>
            {
                if (mCoop.Dead == null) return;
                foreach (var dead in mCoop.Dead.All) foreach (var piece in dead.Pieces)
                {
                    if (piece.Figure.Gone) continue; var fast = 0f; for (var i = 0; i < Limbs.Count; i++) { var limb = piece.Limb(i); if (limb != null) fast = Mathf.Max(fast, limb.velocity.magnitude); }
                    into.Add(new Someone { At = V(piece.Middle()), Reach = Someone.Person, Speed = fast });
                }
            };
            Take();
        }

        // The same ship and the same host as before a break in the connection.
        public void Again()
        {
            mCoop.Share.Follow();
            mCoop.Log.LogInfo("Following the host's changes again, from step " + mCoop.Share.Log.Steps);
            Take();
        }

        bool Tells { get { return mCoop.Session != null && (mCoop.Session.IsHost || (mCoop.Share != null && mCoop.Share.Follows)); } }
        void Send(Msg type, byte[] body) { if (Tells) mCoop.Session.Send(type, body, mCoop.Share?.When); }

        void Take()
        {
            mCoop.Share.Shared = mCoop.PullsToo;
            if (mCoop.Session != null) mCoop.Share.Me = mCoop.Session.Me;   // before the first change: some are this player's own
            foreach (var frame in mCoop.Flow.TakeEarly()) mCoop.Share.Receive(frame);
        }

        // Hosting: all that has happened to the ship, for someone who has just come.
        public void Tell(int player) { foreach (var change in mCoop.Share.Story().ToArray()) mCoop.Session.SendTo(player, change.Key, change.Value); }

        // Joining. from: the change that is missing here, or -1 when asking for it didn't bring it.
        void Missed(int from)
        {
            mCoop.Log.LogWarning(from < 0 ? "The changes that were missing didn't come" : "Change " + from + " to the ship is missing here. Asking the host for it");
            var again = new Again { Visit = mCoop.Share.Log.Visit, From = from };
            if (from < 0 && !mCoop.Flow.LoadAgain()) throw new InvalidOperationException("the host's changes don't get here");   // then nothing is shared any more
            Send(Msg.Again, again.ToBytes());
            if (from < 0) mCoop.Share.Decide();         // this copy is on its own until it goes. What the host says from now on is for the next one
        }

        // Hosting: a guest has missed something. from: all changes from that one on. -1: they load the ship again, so it is told as to somebody who has just come.
        void TellAgain(int player, int from)
        {
            if (mCoop.Share == null || mCoop.Share.Follows) return;
            if (from < 0)
            {
                // Their new copy knows nothing of what they had in their hands or on a tether, and never says that it is over. It would stay
                // theirs, and nobody would move it.
                mCoop.Share.Left(player);
                mCoop.Flow.Welcome(player);
                return;
            }
            foreach (var change in mCoop.Share.Log.All(from)) mCoop.Session.SendTo(player, change.Key, change.Value);
        }

        // In the Hab time stands still, so the news waits until the shift starts. And nothing is told while we wait to follow the host.
        public override void Update() { if (mCoop.InShipNow) mCoop.Share.Update(mCoop.WithOthers && Tells); }

        public override void FixedUpdate()
        {
            if (!mCoop.ShipReady || Game.Loading || !mCoop.Connected) return;
            mCoop.Share.Me = mCoop.Session.Me;
            mCoop.Share.FixedUpdate();
        }

        public override void Joined(int player, bool another) { if (another) mCoop.Share.Untouch(player); }   // the credit for those parts was somebody else's
        public override void Left(int player, bool onPurpose) { if (player == 0) mCoop.Share.Decide(); else mCoop.Share.Left(player); }   // 0: the host has gone

        public override void End()
        {
            var share = mCoop.Share;
            mCoop.Share = null;
            if (share == null) return;                  // its constructor failed, and took back what it had set
            try { share.Stop(); } finally { mCoop.Log.LogInfo(share.Summary()); }
        }
    }
}
