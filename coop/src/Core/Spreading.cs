// Fire and current that pass from one player to the next, by touch or almost (docs\design\damage-and-death.md, D4 and D5). Each PC decides it for its
// own player, from where it shows the others. No game code here, so it can be tested on its own.
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class Spreading
    {
        public const float FireReach = 0.2f, CurrentReach = 1;      // metres between two suits
        public const double FireAfter = 0.1, CurrentAfter = 1.5;    // seconds in reach
        public const double Rest = 3;                               // seconds without it, on them and on whoever is in reach. Counted from their own end alone, two who hold on to each other would light each other again without end

        public struct Near { public int Player; public Element Has; public float Gap; }     // Gap: metres between the two suits

        sealed class Since { public Element Has; public double At; public bool Seen; }
        readonly Dictionary<int, Since> mReach = new Dictionary<int, Since>(); readonly List<int> mGone = new List<int>();
        double mBurned = double.MinValue, mLive = double.MinValue;     // when this player last was, or was still next to somebody who is

        // In every frame. The one from whom this player catches something now, or Hurt.Nobody. what: Fire or Current.
        public int Step(bool burns, bool live, List<Near> others, double now, out Element what)
        {
            if (burns) mBurned = now;
            if (live) mLive = now;
            what = Element.None; var from = Hurt.Nobody;
            foreach (var one in others)
            {
                var fire = one.Has == Element.Fire; if ((!fire && one.Has != Element.Current) || !(one.Gap <= (fire ? FireReach : CurrentReach))) continue;
                if (!mReach.TryGetValue(one.Player, out var since) || since.Has != one.Has) mReach[one.Player] = since = new Since { Has = one.Has, At = now };
                since.Seen = true;
                if (now - (fire ? mBurned : mLive) < Rest) { if (fire) mBurned = now; else mLive = now; continue; }
                if (from != Hurt.Nobody || now - since.At < (fire ? FireAfter : CurrentAfter)) continue;
                from = one.Player; what = one.Has;
            }
            mGone.Clear();
            foreach (var one in mReach) if (one.Value.Seen) one.Value.Seen = false; else mGone.Add(one.Key);
            foreach (var player in mGone) mReach.Remove(player);
            if (from != Hurt.Nobody) if (what == Element.Fire) mBurned = now; else mLive = now;   // said once, also if the game then doesn't light them
            return from;
        }

        public void Forget() { mReach.Clear(); mBurned = mLive = double.MinValue; }
    }
}
