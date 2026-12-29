// Whose bill each clone goes on: the one who died pays for theirs, unless another player is named for the death
// (docs\design\damage-and-death.md, section 9). No game code here, so it can be tested on its own. CloneBill tells it what happens.
//
// Every death has a number of its own, so it counts once, however often it is said. A second word on the same death corrects the first.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class Clones
    {
        const int Nobody = Hurt.Nobody;
        const int Later = 100;       // a host counts its shifts one by one, and whoever goes on without them starts somewhere at random
        const int AtOnce = 5; const double Each = 15;   // coming back after a death takes longer. More than that from one player is nonsense, and nobody pays for it

        sealed class Mine { public int By; public bool Named; }                     // Named: the others were told of somebody, now or before
        sealed class Theirs { public int Victim, Life, Shift; }
        readonly Dictionary<int, Mine> mMine = new Dictionary<int, Mine>();         // by the number of the life
        readonly List<Theirs> mTheirs = new List<Theirs>();                         // that this player is named for
        readonly Dictionary<int, double> mSince = new Dictionary<int, double>();    // by victim: when they were first heard of

        readonly HashSet<int> mNumbers = new HashSet<int>();                        // that the shift this player is in has had
        HashSet<int> mThere;                                                        // the others who were there at its end. Null until then

        // The host's number of the shift this player is in, or -1 when it isn't known yet.
        public int Shift { get; private set; } = -1;

        // This player is in the shift with this number. Another one without Clear can be the same shift: the host has left, and somebody goes
        // on with it under a number of their own. But a later one of the same host means that the shift before ended while this player's
        // connection was away. The others have settled it without them, so everyone pays their own. Returns the lives that this player pays
        // for after all.
        public int[] In(int shift)
        {
            var back = new int[0];
            if (shift < 0 || shift == Shift) return back;
            if (!mNumbers.Contains(shift) && mNumbers.Any(n => shift > n && shift - n <= Later))
            {
                mTheirs.RemoveAll(t => Here(t.Shift));
                back = Without(by => true);
                mNumbers.Clear();
            }
            mNumbers.Add(shift); Shift = shift;
            return back;
        }

        public int Excused => mMine.Values.Count(m => m.By >= 0);                   // own deaths that others pay for
        public int Owed => mTheirs.Count(t => Here(t.Shift));                       // deaths of others that this player pays for

        bool Here(int shift) => Shift < 0 || shift < 0 || mNumbers.Contains(shift);  // one that isn't known counts

        // Whoever is named for a death, or nobody when the shift is over and they weren't there at its end.
        public int Named(int by) => by >= 0 && (mThere == null || mThere.Contains(by)) ? by : Nobody;

        // This player died, or it turned out later whose doing it was.
        public void Died(int life, int by)
        {
            if (!mMine.TryGetValue(life, out var mine)) mMine[life] = mine = new Mine();
            mine.By = by; mine.Named |= by >= 0;
        }

        // What to say again to somebody who may have missed it, by the number of the life. Also one that nobody is named for any more.
        public KeyValuePair<int, int>[] Again() => mMine.Where(m => m.Value.Named).Select(m => new KeyValuePair<int, int>(m.Key, m.Value.By)).ToArray();

        // Somebody else says who their death was by. 1: it is on this player's bill now. -1: not any more. 0: nothing changed.
        public int Hear(int victim, int life, int shift, bool me, double now)
        {
            if (!mSince.ContainsKey(victim)) mSince[victim] = now;
            var known = mTheirs.FindIndex(t => t.Victim == victim && t.Life == life);
            if (!me) { if (known < 0) return 0; var counted = Here(mTheirs[known].Shift); mTheirs.RemoveAt(known); return counted ? -1 : 0; }
            if (known >= 0 || (mThere != null && !mThere.Contains(victim))) return 0;   // said again, or they pay for it themselves
            if (mTheirs.Count(t => t.Victim == victim) >= AtOnce + (now - mSince[victim]) / Each) return 0;
            mTheirs.Add(new Theirs { Victim = victim, Life = life, Shift = shift });
            return Here(shift) ? 1 : 0;   // one with another number is of a shift that is over, or this one's under a number that comes later
        }

        // The shift ends. A clone is on the other one's bill only if both are there for it: whoever has left pays for nothing in this shift,
        // so everyone pays their own then. there: the other players, and nobody when this player wasn't there. It has to be the same for all
        // (ShiftNews.With), else a clone is paid twice or by nobody. Returns the lives that this player pays for after all.
        public int[] End(IEnumerable<int> there)
        {
            if (mThere != null) return new int[0];
            mThere = new HashSet<int>(there);
            mTheirs.RemoveAll(t => !mThere.Contains(t.Victim) || !Here(t.Shift));
            return Without(by => !mThere.Contains(by));
        }

        // Their number belongs to somebody else now. After the end the bill stays as it is, as the others have closed theirs too.
        public int[] Forget(int player)
        {
            mSince.Remove(player);
            if (mThere != null) { mThere.Remove(player); return new int[0]; }
            mTheirs.RemoveAll(t => t.Victim == player);
            return Without(by => by == player);
        }

        int[] Without(Func<int, bool> gone)
        {
            var back = mMine.Where(m => m.Value.By >= 0 && gone(m.Value.By)).Select(m => m.Key).ToArray();
            foreach (var life in back) mMine[life].By = Nobody;
            return back;
        }

        // The game counts from nothing again, in a shift whose number comes later. It can be the same one, with the ship loaded again: then the
        // others say again what they said before, all at once.
        public void Clear() { mMine.Clear(); mTheirs.Clear(); mNumbers.Clear(); mThere = null; Shift = -1; }
    }
}
