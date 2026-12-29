// Which limbs a player has lost, which stumps no patch kit has closed yet, and which hand holds one of them.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class Stumps
    {
        const int LeftLeg = 1, RightLeg = 2, LeftArm = 3, RightArm = 4, Limbs = 5;   // as Bones.Limb counts them
        readonly bool[] mLost = new bool[Limbs]; readonly Stump[] mEnd = new Stump[Limbs]; readonly int[] mNumber = new int[Limbs]; readonly bool[] mCapped = new bool[Limbs];
        int mPatched;                           // wounds up to this number are closed

        // Off, and nobody knows where it was cut: there is no stump to hold, and the hand goes on as before.
        public void Lose(int bone) { if (Limb(bone) > 0) mLost[Limb(bone)] = true; }

        // from: the stump's middle, as Wound.Stump gives it; normal: the cut's; number: the wound's. The same limb can be cut again further up.
        public void Lose(int bone, P3 from, P3 normal, int number)
        {
            var limb = Limb(bone); if (limb == 0) return;
            Lose(bone); mEnd[limb] = new Stump { Bone = bone, At = from, Normal = normal }; mNumber[limb] = number; mCapped[limb] = false;
        }

        public bool Lost(int bone) { return mLost[Limb(bone)]; }
        public void Patch(int last) { mPatched = Math.Max(mPatched, last); }
        public int Patched => mPatched;

        // 0 for the trunk, the head, and what is no bone.
        static int Limb(int bone) { var limb = bone >= 0 && bone < Bones.All ? Bones.Limb(bone) : 0; return limb < Limbs ? limb : 0; }
        // Those that a kit closes which closes all wounds up to this number, each of them once. The kit can be known here before the wound is: a limb that is lost then gets its cap when it is shown.
        public void Opened(int last, List<Opening> into)
        {
            for (var limb = 1; limb < Limbs; limb++)
            {
                if (mEnd[limb].Bone <= 0 || mCapped[limb] || mNumber[limb] > last) continue;
                mCapped[limb] = true; into.Add(new Opening { Number = mNumber[limb], Bone = mEnd[limb].Bone, At = mEnd[limb].At, Way = mEnd[limb].Normal });
            }
        }
        bool Open(int limb) { return mEnd[limb].Bone > 0 && mNumber[limb] > mPatched; }

        // For the clips.
        public BodyState Is => (Open(RightArm) ? BodyState.RightArmOff : 0) | (Open(LeftArm) ? BodyState.LeftArmOff : 0) | (Open(RightLeg) ? BodyState.RightLegOff : 0) | (Open(LeftLeg) ? BodyState.LeftLegOff : 0) |
            (mLost[RightArm] ? BodyState.NoToolArm : 0);

        // The stump to lead a hand to, while the clip plays that brings it within reach. A leg always gets the left hand, as the right one nearly always holds a tool.
        public Stump For(BodyState lasts)
        {
            var limb = lasts == BodyState.RightArmOff ? RightArm : lasts == BodyState.LeftArmOff ? LeftArm : lasts == BodyState.RightLegOff ? RightLeg : lasts == BodyState.LeftLegOff ? LeftLeg : 0;
            var right = limb == LeftArm; if (limb == 0 || !Open(limb) || mLost[right ? RightArm : LeftArm]) return new Stump();
            var s = mEnd[limb]; s.Right = right; return s;
        }
    }
}
