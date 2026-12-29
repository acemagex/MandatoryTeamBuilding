// The stinger on a person (docs\design\damage-and-death.md, D3): like a joint of the ship, a spot heats up for as long as the beam is on it and cools as fast when it isn't. When it is
// hot enough the beam burns through, once. The shooter's PC works this out, and says with its beam where that is and how hot. No game code here.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // A hole in somebody, as that bone sees it: where the beam went in, and where it came out. Number: of the wound, as a patch kit closes them. Way: the beam's, and Wide the radius that was burnt.
    public struct BodyHole { public int Number, Bone; public P3 In, Out, Way; public float Wide; }

    // On whom a beam is, and how hot it is there, from 0 to 1: Pose.On when Pose.Beam is Beam.Body. Pose.OnAt is the place on the suit, as that bone sees it.
    public struct BodySpot
    {
        public int Player, Number, Bone; public bool Dead; public float Share;   // Number: of the dead body, as SharedBodies has it

        public ulong Packed => (uint)Number | (ulong)(byte)Player << 32 | (ulong)(byte)Bone << 40 | (Dead ? 1ul : 0) << 47 | (ulong)Math.Round(Math.Max(0, Math.Min(1, Share)) * 255) << 48;
        public static BodySpot From(ulong on) => new BodySpot { Number = (int)(uint)on, Player = (int)(on >> 32 & 255), Bone = (int)(on >> 40 & 127), Dead = (on >> 47 & 1) == 1, Share = (on >> 48 & 255) / 255f };
        // Whether another PC may say so: a player there can be, a bone that carries something, and a place near it.
        public static bool Good(ulong on, Vec at)
        {
            var spot = From(on); return on >> 56 == 0 && spot.Player < Session.MaxPlayers && spot.Bone < Bones.Count && Bones.Worked(spot.Bone) == spot.Bone && (spot.Dead || spot.Number == 0) && HitRules.Near(at);
        }

        // Between two moments, when it is the same bone of the same body.
        public static bool Same(ulong a, ulong b) => (a ^ b) << 16 == 0;
        // A spot that has just burnt through says 0. Until that pose is due it stays as hot as it was: otherwise it would seem to cool just before the hole.
        public static ulong Mix(ulong a, ulong b, double part) { BodySpot one = From(a), two = From(b); if (two.Share <= 0) return a; one.Share += (float)((two.Share - one.Share) * part); return one.Packed; }
    }

    // One player's stinger, and all the spots that are still hot from it.
    public sealed class Heating
    {
        public const int Most = 8;       // spots at a time. After that the coldest goes
        const double Step = 0.1;         // seconds: a longer frame counts as this, so nobody is burnt through by a stutter

        public sealed class Spot
        {
            static int sLast; public readonly int Id = ++sLast;
            public int On, Bone; public P3 At; public double Heat; public bool Lit;   // On: whose, by the caller's own numbers. At: as that bone sees it. Heat: seconds. Lit: the beam is on it
            internal P3 Rest;
            public float Share => (float)Math.Min(1, Heat / Dials.Cutters.Burn);
        }

        struct Done { public int On, Bone; public P3 Rest; public double Until; }

        readonly List<Spot> mAll = new List<Spot>(); readonly List<Done> mDone = new List<Done>(); readonly Action<int, List<BodyHole>> mAsk; readonly List<BodyHole> mHoles = new List<BodyHole>(); double mLast;
        public IList<Spot> All => mAll;

        // holes: adds those that this body has by now. Beside one nothing heats.
        public Heating(Action<int, List<BodyHole>> holes) { mAsk = holes; }
        public void Clear() { mAll.Clear(); mDone.Clear(); }

        // This player's own beam, once in every frame. on: whose body it heats, or 0. bone, at: where it goes in.
        // Gives the spot when that is burnt through, here and now. That is once: the hole comes with the host's answer, and until then the place is done with.
        public Spot Look(Skeleton body, double now, int on, int bone, P3 at)
        {
            var step = Next(body, now); mDone.RemoveAll(d => now >= d.Until); var lit = on == 0 ? null : Near(body, on, bone, at, true); Cool(lit, step); if (lit == null) return null;
            Warm(body, lit, bone, at, lit.Heat + (lit.Lit ? step : 0)); lit.Lit = true;
            if (lit.Heat < Dials.Cutters.Burn) return null;
            mAll.Remove(lit); mDone.Add(new Done { On = on, Bone = lit.Bone, Rest = lit.Rest, Until = now + Dials.Wounds.Claim });
            return lit;
        }

        // Another player's beam, as they say it. share 0: it heats nothing there. What it has left cools here by itself.
        public void Told(Skeleton body, double now, int on, int bone, P3 at, float share)
        {
            var step = Next(body, now); var lit = on == 0 || share <= 0 ? null : Near(body, on, bone, at, false); Cool(lit, step); if (lit == null) return;
            Warm(body, lit, bone, at, share * Dials.Cutters.Burn); lit.Lit = true;
        }

        // How long it is since the last look. Spots where a hole is by now are gone.
        double Next(Skeleton body, double now)
        {
            var step = Math.Max(0, Math.Min(Step, now - mLast)); mLast = now;
            for (var i = mAll.Count - 1; i >= 0; i--) if (Open(body, mAll[i].On, mAll[i].Bone, mAll[i].Rest)) mAll.RemoveAt(i);
            return step;
        }

        void Cool(Spot but, double step) { for (var i = mAll.Count - 1; i >= 0; i--) { var s = mAll[i]; if (s == but) continue; s.Lit = false; if ((s.Heat -= step) <= 0) mAll.RemoveAt(i); } }

        // The place is where the beam has been on the whole: whoever moves is hit a little here and a little there, and it still is one spot. A beam that slides along leaves it behind.
        static void Warm(Skeleton body, Spot spot, int bone, P3 at, double heat)
        {
            var more = heat - spot.Heat; if (more > 0) spot.Rest = P3.Mix(spot.Rest, Rest(body, bone, at), (float)(more / heat));
            spot.Heat = heat; spot.At = body.SkinTurned[spot.Bone].Back * (spot.Rest - body.SkinAt[spot.Bone]);
        }

        // The spot that a beam there heats: the nearest one of this limb, or a new one. Null beside a hole.
        Spot Near(Skeleton body, int on, int bone, P3 at, bool own)
        {
            bone = Bones.Worked(bone); var rest = Rest(body, bone, at); if (Open(body, on, bone, rest) || (own && Burnt(on, bone, rest))) return null;
            Spot best = null; var nearest = Dials.Cutters.Near / 100;
            foreach (var s in mAll) { var far = (s.Rest - rest).Length; if (s.On == on && Bones.Limb(s.Bone) == Bones.Limb(bone) && far < nearest) { best = s; nearest = far; } }
            if (best != null) return best;
            if (mAll.Count == Most) { var cold = mAll[0]; foreach (var s in mAll) if (s.Heat < cold.Heat) cold = s; mAll.Remove(cold); }
            mAll.Add(best = new Spot { On = on, Bone = bone, At = at, Rest = rest }); return best;
        }

        // Where that is on somebody who stands as the suit was made: so a bent elbow doesn't come between two places, nor the border between two bones.
        static P3 Rest(Skeleton body, int bone, P3 at) { bone = Bones.Worked(bone); return body.SkinAt[bone] + body.SkinTurned[bone] * at; }

        bool Burnt(int on, int bone, P3 rest)
        {
            foreach (var d in mDone) if (d.On == on && Bones.Limb(d.Bone) == Bones.Limb(bone) && (d.Rest - rest).Length < Dials.Cutters.Near / 100) return true;
            return false;
        }

        bool Open(Skeleton body, int on, int bone, P3 rest)
        {
            mHoles.Clear(); mAsk(on, mHoles);
            foreach (var h in mHoles)
            {
                if (Bones.Limb(h.Bone) != Bones.Limb(bone)) continue;
                P3 a = Rest(body, h.Bone, h.In), line = Rest(body, h.Bone, h.Out) - a; var ll = P3.Dot(line, line); var part = ll < 1e-9f ? 0 : Math.Max(0, Math.Min(1, P3.Dot(rest - a, line) / ll));
                if ((a + line * part - rest).Length < Dials.Cutters.Near / 100) return true;
            }
            return false;
        }
    }
}
