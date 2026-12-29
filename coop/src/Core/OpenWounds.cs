// This player's own wounds, from the hit until a kit or the next life: how fast stumps bleed, when a kit has closed or stopped them, and which hands are
// left (docs\design\damage-and-death.md, D3, D20 and section 7). What they look like is WoundBook's part. No game code here, so it can be tested on its own.
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class OpenWounds
    {
        public const float Choking = 2.5f;   // health per second: what the game takes without air

        public static readonly int ToolArm = Bones.Limb(Bones.RightHand), OtherArm = Bones.Limb(Bones.LeftHand);

        sealed class One { public int Number, Limb, In; public bool Dry; }   // Limb: as Bones.Limb counts them, 0 for a hole. In: the limb that has it, 0 for the trunk. Dry: a stump that a med kit has stopped from bleeding
        readonly List<One> mOpen = new List<One>();              // the oldest first
        readonly HashSet<int> mKnown = new HashSet<int>();
        readonly Dictionary<int, int> mLost = new Dictionary<int, int>();   // the limbs that are gone, and by which wound
        double mFirst = double.MaxValue;                         // when the first limb came off

        public bool Open => mOpen.Count > 0;
        public int Stumps => mOpen.Count(w => w.Limb > 0);
        public int Holes => mOpen.Count(w => w.Limb == 0);
        public int Last { get; private set; }                    // the number of the newest one: a kit closes up to here
        public bool Lost(int limb) => mLost.ContainsKey(limb);
        public float Bleeds => mOpen.Count(w => w.Limb > 0 && !w.Dry) * Dials.Wounds.Bleed;   // health per second, on top of what choking takes

        // False when it is known already. hole: the limb that a hole is in.
        public bool Add(int number, int limb, double now, int hole = 0)
        {
            if (!mKnown.Add(number)) return false;
            if (number > Last) Last = number;
            if (limb > 0 && !mLost.ContainsKey(limb)) { mLost[limb] = number; if (mFirst == double.MaxValue) mFirst = now; }
            mOpen.Add(new One { Number = number, Limb = limb, In = limb > 0 ? limb : hole });
            return true;
        }

        // A new one from the kiosk, with its sleeve: all wounds of the old one up to that number are gone, and no others. False when it isn't missing, or came off later than that: a sale can be said twice.
        public bool NewLimb(int limb, int last)
        {
            if (!mLost.TryGetValue(limb, out var by) || by > last) return false;
            mLost.Remove(limb); mOpen.RemoveAll(w => w.In == limb && w.Number <= last); if (mLost.Count == 0) mFirst = double.MaxValue;
            return true;
        }

        // A patch kit, or whatever else has filled the suit (TornSuit.cs).
        public void Close() { mOpen.Clear(); }

        // A med kit: the stumps of now bleed no more, and a later one does. The suit stays open, so its air goes on leaving. True when something was bleeding.
        public bool Stop() { var some = false; foreach (var w in mOpen) if (w.Limb > 0 && !w.Dry) some = w.Dry = true; return some; }

        // In Free Play the game takes neither health nor air, so a clock decides. It keeps when it began, so that a turn of the dial counts at once.
        public bool BledOut(double now) => now - mFirst >= Dials.FreePlay.Limb;
        public double Since(double now) => mFirst == double.MaxValue ? -1 : now - mFirst;   // seconds since then, below 0 when no limb came off

        public void NewLife() { mOpen.Clear(); mKnown.Clear(); mLost.Clear(); mFirst = double.MaxValue; Last = 0; }
    }
}
