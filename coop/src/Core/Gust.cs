// The air that leaves a suit through its wounds (docs\design\damage-and-death.md, "The air that shoots out"). A suit has one air for all its wounds: as long as there is some, each of them blows, all get weaker
// together, and then nothing comes any more until a kit has closed them. A jet pushes the other way, like a small thruster, for exactly as long as it is there. Gusts.cs draws and pushes. No game code here.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // Of one suit: a living player's, or that of a dead body with all its pieces.
    public sealed class SuitAir
    {
        double mLeft = 1;

        public float Left => (float)mLeft;               // how much of the time is left, from 1 to 0
        public float Now { get; private set; } = 1;      // from 1 to 0: how strongly it blows

        // Only for the time in which a wound is outside: a hole that was made in a room with air blows once its player leaves that. lasts: seconds until a full suit is empty. When that is changed on the way it counts for what is left,
        // and an empty suit stays empty: whoever wears it is choking by then.
        public void Step(float seconds, float lasts)
        {
            mLeft = lasts > 0 ? Math.Max(0, mLeft - (double)seconds / lasts) : 0;
            Now = (float)Math.Pow(mLeft, 4.0 / 3);   // the first second is the strongest, and together it is 3/7 of what it would be if it never fell: 0.7 m/s² for 15 s come to 4.5 m/s
        }
    }

    public sealed class WornSuit { public SuitAir Air = new SuitAir(); public int Frame = -1; }   // Frame: the one in which its air was counted last

    // Which suit a wound is in. The living go by their number, the dead by that of their body, which is below 0 (Bleeding.Suit).
    public sealed class WornSuits
    {
        public const float Forgets = 0.5f;               // seconds without a word about the wounds of somebody alive, until their suit is whole again: that was a kit, or a new life

        sealed class Kept { public WornSuit Is; public float At; }
        readonly Dictionary<int, Kept> mAll = new Dictionary<int, Kept>(); readonly List<int> mOff = new List<int>();

        // For a new wound. Whoever dies takes along what is left of their air.
        public WornSuit Of(int suit, int player, bool alive, float now)
        {
            if (mAll.TryGetValue(suit, out var worn) && Still(suit, worn, now)) return worn.Is;
            var its = !alive && mAll.TryGetValue(player, out var living) && Still(player, living, now) ? living.Is : new WornSuit();
            mAll[suit] = new Kept { Is = its, At = now }; return its;
        }

        // In every frame, for every wound that is still open. Its player may have died since it was made: it is their body's from then on.
        public void Keep(int suit, WornSuit its, float now)
        {
            if (!mAll.TryGetValue(suit, out var worn)) mAll.Add(suit, worn = new Kept { Is = its });
            if (worn.Is == its) worn.At = now;
        }

        public void Forget(float now)
        {
            mOff.Clear(); foreach (var one in mAll) if (!Still(one.Key, one.Value, now)) mOff.Add(one.Key);
            foreach (var suit in mOff) mAll.Remove(suit);
        }

        public void Clear() { mAll.Clear(); }

        // Nobody mends the suit of the dead: it stays as empty as it is, also long after its wounds have dried up, when somebody cuts the body again.
        static bool Still(int suit, Kept worn, float now) => suit < 0 || now - worn.At < Forgets;
    }

    // One jet, of one wound.
    public sealed class Gust
    {
        public const float Behind = 0.4f;                // where a beam came out again: weaker than where it went in, so that the two don't cancel each other out
        const float Puffs = 60;                          // in a second, for the strongest
        const int MostAtOnce = 6;                        // in one frame, however long that was

        public float Now { get; private set; }           // from 0 to 1, in this frame
        float mLeft;

        // In every frame. around: there is air around the wound. part: of the strongest jet.
        public void Step(SuitAir suit, bool around, float part = 1) { Now = around ? 0 : suit.Now * part; }

        // How many puffs come out in this frame. What is left of one counts for the next frame, so that it is as thick at any frame rate.
        public int Out(float seconds)
        {
            mLeft += Now * Puffs * seconds; var many = (int)mLeft; mLeft -= many;
            return Math.Min(many, MostAtOnce);
        }

        // A strong one shoots out far, and a thin one only shows where the hole is.
        public float Speed => 1.5f + 4.5f * Now;         // m/s
        public float Lasts => 0.35f + 0.2f * Now;        // seconds
        public float Wide => 0.15f + 0.4f * Now;         // metres, at its end
        public float Thick => 0.12f + 0.25f * Now;       // how much of what is behind it is hidden, at most

        // ---- What it pushes with, in m/s²

        public const float Fastest = 20;                 // m/s: the game lets no player go faster (RigidbodyController.MaxVelocity), and we push no body any further

        // way: of the jet, out of the body. A hole's is what is left of the two that blow against each other, away from whoever shot. now: of the suit's air.
        public static P3 Push(P3 way, bool stump, float now) => way.Unit * -(now * (stump ? Dials.Wounds.AirStump : Dials.Wounds.AirHole));

        // All wounds of one body, and the strongest push among them: that one is never held back, or turning it up would change nothing. As usual it is less than the thrust of a suit, 1.75, so that one can steer against it.
        public static P3 Together(P3 all, float strongest) => all.AtMost(Math.Max(Dials.Wounds.AirMost, strongest));
    }
}
