// The furnace and the processor, as they are for the dead: how they pull a limb in, how long a piece lasts in there, and how much of whom is gone. The half that needs the game is
// Damage\Machines.cs. No game code here.
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public static class Machine
    {
        public static readonly float Whole = Limbs.Mass.Sum();   // kg

        // What the game's volumes in front of a machine do to a part, as ForceVolume.ApplyForce has it. way: where to, and as long as the speed that they bring a part to. strength: m/s². On each axis
        // of the world they stop as soon as the part goes that fast, and what is left of the way gets all of the strength. They slow nothing down.
        public static P3 Pull(P3 way, float strength, P3 speed) => new P3(Left(way.X, speed.X), Left(way.Y, speed.Y), Left(way.Z, speed.Z)).Unit * strength;
        static float Left(float way, float speed) => way > 0 ? (speed < way ? way : 0) : speed > way ? way : 0;

        // How much a moment in a machine's mouth counts, in seconds. What flies in is gone sooner, or it would come out behind: at any speed that is before it has gone as many metres as it may last seconds.
        public static float Counts(float seconds, float speed) => seconds * (1 + speed);
    }

    // How much of one life has gone into each machine: of the body, and of whatever came off it before its player died.
    public sealed class Remains
    {
        public const float Half = 0.5f;
        readonly float[] mGone = new float[2]; readonly bool[] mTold = new bool[2];

        static int At(CutKind machine) => machine == CutKind.Furnace ? 0 : 1;
        public float Gone(CutKind machine) => mGone[At(machine)];

        // share: of a whole body, by weight. True once: when more than half of it is gone.
        public bool Takes(CutKind machine, float share)
        {
            var at = At(machine); if (share > 0) mGone[at] += share; if (mTold[at] || !(mGone[at] > Half)) return false;
            return mTold[at] = true;
        }

        // It goes with the body wherever that is kept (KeptBody.cs), or whoever dragged the first half in would pay for the second one again.
        public void Write(BinaryWriter w) { for (var i = 0; i < mGone.Length; i++) { w.Write(mGone[i]); w.Write(mTold[i]); } }
        public static Remains Read(BinaryReader r)
        {
            var it = new Remains();
            for (var i = 0; i < it.mGone.Length; i++) { it.mGone[i] = r.ReadSingle(); it.mTold[i] = r.ReadBoolean(); if (!(it.mGone[i] >= 0 && it.mGone[i] < 10)) throw new InvalidDataException("Bad share of a body"); }
            return it;
        }
    }
}
