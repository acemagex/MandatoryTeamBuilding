// Clones of players killed in a shift that is over, which the Hab hasn't charged yet: the host's start can take a guest past the
// Hab. They go on the next bill of the same career. No game code here, so it can be tested on its own. CloneBill tells it what happens.
namespace ShipCoop
{
    public sealed class LateClones
    {
        string mCareer;               // whose shift ended last
        bool mEnded, mCharged;

        public int Count { get; private set; }

        // career: null in Free Play, where nothing is charged.
        public void Ended(string career) { mCareer = career; mEnded = true; mCharged = false; }
        public void Charged() { mCharged = true; }

        // The counting starts again. For another ship that happens twice: when the game loads it, and when the work starts.
        // owed: killed since the last time. Only what comes from a shift that has ended, as an unfinished one costs no clones.
        // Returns how many of those are new on the next bill.
        public int Next(string career, int owed)
        {
            var more = mEnded ? owed : 0;
            if (mCharged || career == null || career != mCareer) more = Count = 0;
            Count += more;
            mEnded = mCharged = false;
            return more;
        }
    }
}
