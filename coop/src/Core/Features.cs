// What the mod can do without, and what happens when it breaks (docs\goals.md): off for this ship, the player is told, and it
// tries again at the next one. After a second error it stays off until the game restarts. No game code, so the tests can check it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // Their numbers are for the other PCs too: only ever add at the end of each part.
    public enum FeatureId : byte
    {
        Sharing = 1, Pay, Grappling, Harm, Alerts, Pings, Chat, Bumping, Stickers, LookSound, LevelMe, ReadyUp, TeamScreen, SkipDialog,
        OurSounds, OurBlood, Bleeding, Bodies, HotSpots, ShipBoard, RedAim,
        Cries, DyingScreen, Grasping, CrewScreens, SkipHint, SawMarks, CoopMenu, SiteLead, LimbShop, Story, StoryAsk,
        // Small parts with nothing but a Fuse.
        OwnBeams = 100, Beams, OwnLines, Lines, Tool, ToolSounds, Preview, Comms, Nudges, Suffering
    }

    // As a player reads them, after "because of an error: ". Also on a PC where that part works.
    public static class FeatureNames
    {
        static readonly Dictionary<FeatureId, string> sNames = new Dictionary<FeatureId, string>
        {
            { FeatureId.Sharing, "sharing cuts and moved parts" }, { FeatureId.Pay, "splitting the pay and sharing the shift" },
            { FeatureId.Grappling, "grappling and tethering players" }, { FeatureId.Harm, "cutters hurting players" },
            { FeatureId.Alerts, "sharing alerts and dialog" }, { FeatureId.Pings, "pings" }, { FeatureId.Chat, "chat" },
            { FeatureId.Bumping, "bumping into players" }, { FeatureId.Stickers, "showing your stickers to the others" },
            { FeatureId.LookSound, "the sound of looking around" }, { FeatureId.LevelMe, "level me" },
            { FeatureId.ReadyUp, "ready-up in the Hab" }, { FeatureId.ShipBoard, "the host's ships on the job board" }, { FeatureId.TeamScreen, "the team in the shift breakdown" }, { FeatureId.SkipDialog, "skipping dialog" }, { FeatureId.SkipHint, "the key for skipping in the comms box" },
            { FeatureId.OurSounds, "the sounds of injuries" }, { FeatureId.OurBlood, "blood and debris" }, { FeatureId.Bleeding, "seeing and hearing wounds" }, { FeatureId.Bodies, "sharing the bodies of the dead" }, { FeatureId.HotSpots, "the glow and the warning where a stinger burns somebody" }, { FeatureId.RedAim, "the reticle that turns red on players" },
            { FeatureId.Cries, "cries of pain" }, { FeatureId.DyingScreen, "the screen that shows that you are dying" }, { FeatureId.Grasping, "holding on to players by hand" },
            { FeatureId.CrewScreens, "the crew on the game's own screens in the Hab" }, { FeatureId.SawMarks, "the sparks and the glow where a splitsaw cuts somebody" }, { FeatureId.CoopMenu, "co-op in the game's own menus" }, { FeatureId.SiteLead, "the question before the host ends the shift" }, { FeatureId.LimbShop, "new limbs at the kiosk" }, { FeatureId.Story, "keeping your own story for later" }, { FeatureId.StoryAsk, "the questions about your own story" },
            { FeatureId.OwnBeams, "showing your cutter's beams to the others" }, { FeatureId.Beams, "seeing the others' cutter beams" },
            { FeatureId.OwnLines, "showing your grapple line and tethers to the others" }, { FeatureId.Lines, "seeing the others' lines" },
            { FeatureId.Tool, "showing your tool and jets to the others" }, { FeatureId.ToolSounds, "hearing the others' tools" },
            { FeatureId.Preview, "seeing your cuts at once" }, { FeatureId.Comms, "chat in the comms box" }, { FeatureId.Nudges, "feeling parts that others move" },
            { FeatureId.Suffering, "seeing the others burn, freeze and choke" }
        };
        public static bool Has(FeatureId id) => sNames.ContainsKey(id);
        public static string Of(FeatureId id) => sNames.TryGetValue(id, out var name) ? name : id.ToString();
    }

    public enum When
    {
        Always,     // from the start of the game, also in the menu and alone
        InShip,     // in a ship that can be shared, alone or not
        Together,   // the same, with someone else in the session
        Told        // begun and ended by whoever loads the ship
    }

    // For one thing that can break.
    public sealed class Fuse
    {
        public static int Visit;   // the shared ship this PC is in, 0 for none. Set in every frame
        public static int Ships;   // how many ships this PC has loaded, also ones that aren't shared: those all have the number 0

        public readonly FeatureId Is;
        int mTimes, mVisit, mShips;

        public Fuse(FeatureId id) { Is = id; }

        public string Name => FeatureNames.Of(Is);
        public bool Blown => BlownIn(Visit);
        public bool ForGood => mTimes > 1;

        // In the menu it stays off: the next ship is the next try.
        public bool BlownIn(int visit) => mTimes > 1 || (mTimes == 1 && (visit == 0 ? Ships == mShips : visit == mVisit));

        // False when it was off already.
        public bool Blow()
        {
            if (Blown) return false;
            mTimes++; mVisit = Visit; mShips = Ships;
            return true;
        }
    }

    // One part of the mod that has a beginning and an end. The half of it that needs the game is in App\Feature.cs.
    public abstract partial class Feature
    {
        public abstract FeatureId Is { get; }
        public string Name => FeatureNames.Of(Is);
        public abstract When Runs { get; }
        public virtual bool Wanted => true;                 // the player's setting and the host's rule. Asked in every frame

        public virtual void Receive(Inbox on) { }           // once, at the start
        public virtual void Begin(int visit) { }
        public virtual void Update() { }
        public virtual void Late() { }                      // after the other players were moved
        public virtual void FixedUpdate() { }
        public virtual void Joined(int player, bool another) { }   // another: somebody else had this number before
        public virtual void Left(int player, bool onPurpose) { }
        public virtual void End() { }                       // always comes after Begin, also when that one failed halfway

        internal Action<Exception> Broken = e => { };
        protected void Broke(Exception e) { Broken(e); }    // for what the game calls: a patch, a collision
    }

    public sealed class Features
    {
        sealed class One
        {
            public readonly Feature Feature;
            public readonly Fuse Fuse;
            public bool On, Without;
            public int Visit, Rests;   // Rests: the ship in which it is off because of another one's error
            int mOdd; double mOddSince;
            public One(Feature feature) { Feature = feature; Fuse = new Fuse(feature.Is); }

            // Messages that ended in an error, without one between them that went well.
            public bool Odd(double now) { if (mOdd++ == 0) mOddSince = now; return mOdd >= OddOnes && now - mOddSince >= OddFor; }
            public void Fine() { mOdd = 0; }
        }

        // One odd message only costs that message. This many in a row, over at least this many seconds, mean that it is broken.
        public const int OddOnes = 5;
        public const double OddFor = 2;

        readonly List<One> mAll = new List<One>();
        readonly Inbox mInbox;
        readonly Action<string, Exception> mLog;
        readonly Action<FeatureId, bool> mTell;

        public bool Guest;           // another PC decides about the ship, so what can't be read in a frame came from there
        public FeatureId TestFail;   // for tests: this one fails in the next frame

        public Action<string, Exception> Dropped = (what, e) => { };   // a message that was left out, or an error in what is off already. Can come many times a second
        public Func<double> Now = () => Session.Now;

        public Features(Inbox inbox, Action<string, Exception> log, Action<FeatureId, bool> tell) { mInbox = inbox; mLog = log; mTell = tell; }

        // They get their turn in the order in which they are added.
        public void Add(Feature feature)
        {
            if (Find(feature.Is) != null) throw new InvalidOperationException(feature.Is + " is there twice");
            var one = new One(feature);
            feature.Broken = e => Fail(one, e);
            mAll.Add(one);
            mInbox.Owner = one;
            try { feature.Receive(mInbox); } finally { mInbox.Owner = null; }
        }

        One Find(FeatureId id) { foreach (var one in mAll) if (one.Feature.Is == id) return one; return null; }
        public Feature this[FeatureId id] => Find(id).Feature;
        public IEnumerable<FeatureId> All => mAll.Select(o => o.Feature.Is);   // for tests

        static bool May(One one, int visit) => one != null && !one.Without && !one.Fuse.BlownIn(visit) && !RestsIn(one, visit);
        static bool RestsIn(One one, int visit) => visit != 0 && one.Rests == visit;
        public bool May(FeatureId id, int visit) => May(Find(id), visit);                                              // in that ship
        public bool MayNext(FeatureId id) { var one = Find(id); return one != null && !one.Without && !one.Fuse.ForGood; }   // in one that hasn't come yet
        public bool IsOn(FeatureId id) { var one = Find(id); return one != null && one.On; }

        // What is off now, and whether for good: for someone who has just come.
        public IEnumerable<KeyValuePair<FeatureId, bool>> Off => mAll.Where(o => o.Without || o.Fuse.Blown || RestsIn(o, Fuse.Visit)).Select(o => new KeyValuePair<FeatureId, bool>(o.Feature.Is, o.Without || o.Fuse.ForGood));

        // Its patches don't fit this game, or a test does without.
        public void Without(FeatureId id) { var one = Find(id); one.Without = true; End(one); }

        // Off in this ship, as another one's error leaves it no sense there. It is no error of its own, so it doesn't count as one.
        public void Rest(FeatureId id, int visit)
        {
            var one = Find(id);
            if (!May(one, visit)) return;
            one.Rests = visit;
            End(one);
            mTell(id, false);
        }

        // Every frame: ends what shouldn't run now, begins what should, and gives each its turn.
        public void Update(int visit, bool inShip, bool together)
        {
            Fuse.Visit = visit;
            foreach (var one in mAll)
            {
                var runs = one.Feature.Runs;
                if (runs != When.Told)
                {
                    var now = runs == When.Always || (visit != 0 && inShip && (together || runs == When.InShip));
                    var on = now && May(one, visit) && Wants(one);
                    if (one.On && (!on || (runs != When.Always && one.Visit != visit))) End(one);
                    if (on && !one.On && May(one, visit)) Begin(one, visit);
                }
                if (one.On && TestFail == one.Feature.Is) { TestFail = 0; Fail(one, new InvalidOperationException("a test asked for this")); }
                if (one.On) Try(one, f => f.Update());
            }
        }

        // The same step for each that is on. A step that uses nothing from outside costs no memory.
        public void Each(Action<Feature> step) { foreach (var one in mAll) if (one.On) Try(one, step); }

        // For one that is Told. False when it is off for this ship, or fails right here.
        public bool Begin(FeatureId id, int visit)
        {
            Fuse.Visit = visit;
            var one = Find(id);
            End(one);
            if (May(one, visit)) Begin(one, visit);
            return one.On;
        }

        public void End(FeatureId id) { End(Find(id)); }
        public void Do(FeatureId id, Action<Feature> step) { var one = Find(id); if (one.On) Try(one, step); }

        public void Deliver(Frame frame, int visit)
        {
            var one = mInbox.OwnerOf(frame.Type) as One;
            if (one == null) { mInbox.Deliver(frame, visit); return; }
            if (!one.On && one.Feature.Runs != When.Told) return;   // one that is Told also hears what is for a ship that isn't there yet
            try { mInbox.Deliver(frame, visit); one.Fine(); }
            catch (InvalidDataException) { throw; }                 // the sender is at fault: Coop.TakeMessages deals with them
            catch (Exception e) { if (one.On && one.Odd(Now())) Fail(one, e); else Dropped("a message, " + frame.Type, e); }   // the next ones may be fine
        }

        void Begin(One one, int visit)
        {
            one.On = true; one.Visit = visit;   // first, so that End comes after it. After bad data from the host only once the connection has ended
            one.Fine();
            Try(one, f => f.Begin(visit));
        }

        bool Wants(One one)
        {
            try { return one.Feature.Wanted; }
            catch (Exception e) { Fail(one, e); return false; }
        }

        void Try(One one, Action<Feature> step)
        {
            try { step(one.Feature); }
            catch (Exception e)
            {
                if (Guest && e is InvalidDataException) throw;   // from the host, worked off now. That ends the connection, not the feature
                Fail(one, e);
            }
        }

        void Fail(One one, Exception e)
        {
            if (!one.Fuse.Blow()) { Dropped("what is off already, " + one.Feature.Name, e); return; }   // something of it was still under way
            mLog("Off " + (one.Fuse.ForGood ? "until the game restarts" : "until the next ship") + ": " + one.Feature.Name, e);
            End(one);
            mTell(one.Feature.Is, one.Fuse.ForGood);
        }

        void End(One one)
        {
            if (!one.On) return;
            one.On = false;   // first: whatever End does, it isn't on any more
            try { one.Feature.End(); }
            catch (Exception e) { mLog("Couldn't end cleanly: " + one.Feature.Name, e); }
        }
    }
}
