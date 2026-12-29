// Industrial Action on a guest's PC. It isn't one scene but a whole shift: its talks throw switches, for the timer, the suits, the salvage sites and
// the way home, and with each of the ship's five goals the next talk starts. The guest's own game plays all of that by itself, from its own scene,
// as soon as what it counts is counted somewhere. That is in memory (StoryHeard.cs), as none of it belongs in a guest's career.
// Here is what their game can't know: which goals are over, as those are the host's. And what is missing for somebody who came later, or whose host is gone.
// No game code here, so it can be tested on its own. The time comes from outside, in seconds.
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class Strike
    {
        const string Of = StoryBook.StrikeCounter;
        public const string Begun = Of + "Triggered", Over = Of + "SceneComplete", Passed = Of + "Goal_Passed", Failed = StoryBook.GoalsFailed, Cycle = Of + "SuitCycle_Start", TalkOver = Of + "IndustrialActionVO_Complete",
            RailGate = "PAT_Railgate_Controller", Awards = "PAT_Ach_IA_";
        public const double Soon = 10,   // after so long at work the first talk doesn't start by itself any more
            Apart = 2;                   // between two goals: the game looks a second after each how many there are, and starts the talk for that number
        const int Suits = 3;             // from this goal to the last one the suits go off and on by themselves

        // What somebody needs who comes in the middle: the others' bars, the way home closed and no timer.
        static readonly string[] sStart = { Of + "NPCSalvInd_On", Begun, Of + "ShiftTimer_Off" };

        // What is switched off for a while, and what brings it back. While the suits go off and on, nobody knows how they are just now.
        static readonly string[][] sMends =
        {
            new[] { Cycle, Of + "SuitCycle_Stop", Of + "Suit_On" }, new[] { Of + "Suit_Off", Of + "Suit_On" }, new[] { Of + "SalvageSite_Off", Of + "SalvageSite_On" }, new[] { Of + "SalvageSiteBlockers_On", Of + "SalvageSiteBlockers_Off" }
        };

        readonly StoryHeard mHeard;
        readonly HashSet<string> mOff = new HashSet<string>();
        double mSince = -1, mNext;
        bool mTalks;             // this player's own game has started the first talk
        int mPassed, mFailed;    // the host's goals that have been counted here

        public Strike(StoryHeard heard) { mHeard = heard; }

        public bool On { get; private set; }      // this shift is Industrial Action, for this player too
        public bool Alone { get; private set; }   // but the host is gone, so it is an ordinary one from here on
        public void Forget() { mOff.Clear(); mSince = -1; mNext = 0; mTalks = On = Alone = false; mPassed = mFailed = 0; }

        // The game's own first talk begins here, perhaps before the host has said that theirs does.
        public void Talks(HostStory host) { mTalks = true; if (!On && host != null) Begin(host); }

        // Goals from an earlier try stay counted in the host's career, and the next one is counted on top of them.
        void Begin(HostStory host)
        {
            On = true; mPassed = Times(host, Passed); mFailed = Times(host, Failed);
            foreach (var one in host.Counts) if (StoryBook.IsStrike(one.Key) && one.Key != Begun) mHeard.Put(one.Key, one.Value);
        }

        static int Times(HostStory host, string counter) => host.Counts.TryGetValue(counter, out var times) ? times : 0;
        static bool Runs(HostStory host) => host.Work && Times(host, Begun) > 0 && Times(host, StoryBook.StrikeSeen) == 0;

        // Called again and again while this player is at work in the host's ship. host: their story, or null when they aren't in that ship any more.
        // What has to be counted here now, in this order, as nothing in this player's own game does it.
        public string[] Next(HostStory host, double now)
        {
            if (mSince < 0) mSince = now;
            if (host == null)
            {
                if (!On || Alone) return StoryBook.Nothing;
                Alone = true;
                return sMends.Where(m => mOff.Contains(m[0])).SelectMany(m => m.Skip(1)).Distinct().ToArray();
            }
            if (Alone) { On = Alone = mTalks = false; mOff.Clear(); mHeard.Forget(); }   // the host is back: as if this player came in the middle
            if (!On) { if (!Runs(host)) return StoryBook.Nothing; Begin(host); }
            if (now < mNext) return StoryBook.Nothing;
            if (!mTalks && !mHeard.Has(TalkOver, out _) && Times(host, TalkOver) > 0) mHeard.Put(TalkOver, 1);   // the small talk waits for it
            if (!mHeard.Has(Begun, out _))
            {
                if (!Runs(host) || now - mSince < (mTalks ? SharedStory.Late : Soon)) return StoryBook.Nothing;
                mNext = now + Apart; mHeard.Put(Begun, 1);   // only once, also when the game doesn't have that counter here
                var goals = mPassed + mFailed;
                return goals >= Suits && goals < StoryBook.Goals ? sStart.Concat(new[] { Cycle }).ToArray() : sStart;
            }
            if (Times(host, Passed) > mPassed) { mPassed++; mNext = now + Apart; return new[] { Passed }; }
            if (Times(host, Failed) > mFailed) { mFailed++; mNext = now + Apart; return new[] { Failed }; }
            return StoryBook.Nothing;
        }

        // Whether something is counted here. rung: Next has asked for it, and not this player's game. Their bars pass the same marks as the host's, and the
        // end comes with the end of the host's shift.
        public bool Takes(string counter, bool rung) => On && (rung || (!Alone && counter != Passed && counter != Failed && counter != Over));

        // Whether a counter that the usual words ask for has to say that this shift is on. When the host is gone, those words come again.
        public bool Hushes(string counter) => On && !Alone && counter == StoryBook.StrikeOn;

        // It is counted, so it does what it does.
        public void Counted(string counter)
        {
            foreach (var mends in sMends) if (counter == mends[0]) mOff.Add(counter); else if (counter == mends[1]) mOff.Remove(mends[0]);
        }

        // What it counts besides its own: the rail gate would stay closed in this player's career, and the two awards for its goals are for a strike of their own.
        public bool KeepsOut(string counter) => On && (counter == RailGate || counter.StartsWith(Awards, System.StringComparison.Ordinal));
    }
}
