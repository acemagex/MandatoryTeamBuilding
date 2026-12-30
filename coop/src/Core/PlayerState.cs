// How a player is who lives, as the others see it: on fire, live, frozen, short of air, pulled by it, and what is left of the helmet. Their PC says it with every
// position, in two bytes (Pose.State), and Damage\Suffering.cs shows it. It carries what is true and not what changed, so nothing is ever missed.
using System;

namespace ShipCoop
{
    public enum HelmetState : byte { Whole, Cracked, Shattered, Gone }   // all of the suit's strength, some, the last bit of it, none

    public struct PlayerState
    {
        public Element Element;         // None, Fire, Cold or Current
        public bool Irradiated, Leaking, Choking, Dead;
        public bool Fog;                // on the inside of the visor
        public bool Pulled;             // by air that rushes out: which way is in Pose.Pull
        public HelmetState Visor;

        const int IrradiatedBit = 4, LeakingBit = 8, ChokingBit = 16, DeadBit = 32, VisorAt = 6, FogBit = 256, PulledBit = 512;

        public ushort Packed => (ushort)((Element > Element.Current ? 0 : (int)Element) | (Irradiated ? IrradiatedBit : 0) | (Leaking ? LeakingBit : 0) | (Choking ? ChokingBit : 0) | (Dead ? DeadBit : 0) | ((int)Visor & 3) << VisorAt | (Fog ? FogBit : 0) | (Pulled ? PulledBit : 0));

        // A bit that this version doesn't know is left out: these are only looks.
        public static PlayerState From(ushort bits) => new PlayerState
        {
            Element = (Element)(bits & 3), Irradiated = (bits & IrradiatedBit) != 0, Leaking = (bits & LeakingBit) != 0, Choking = (bits & ChokingBit) != 0, Dead = (bits & DeadBit) != 0, Visor = (HelmetState)(bits >> VisorAt & 3), Fog = (bits & FogBit) != 0, Pulled = (bits & PulledBit) != 0
        };

        // What the body's clips show of it.
        public BodyState Lasts => Dead ? BodyState.Nothing : (Choking ? BodyState.Choking : 0) | (Element == Element.Fire ? BodyState.Burning : 0) | (Pulled ? BodyState.Pulled : 0);

        public override string ToString() => Dead ? "dead" : (Element + (Irradiated ? ", irradiated" : "") + (Leaking ? ", leaking" : "") + (Choking ? ", choking" : "") + (Visor == HelmetState.Whole ? "" : ", visor " + Visor) + (Fog ? ", fog" : "") + (Pulled ? ", pulled" : "")).ToLowerInvariant();
    }

    // What the game knows of its own player.
    public struct Vitals
    {
        const float Foggy = 30;         // health

        public bool Lives, Burns, Live, Frozen, Irradiated, Pulled;
        public bool Pressure;           // there is air around them
        public float Health, Air;
        public int Pips, Most;
        public int Glass;               // the pips that the visor looks like: a hole in the arm takes some from the suit and none from it (OwnVisor.cs)
        public bool Torn;               // by a hole or a lost limb: their air shoots out there (Gusts.cs), and none at the collar

        public PlayerState State => !Lives ? new PlayerState { Dead = true } : new PlayerState
        {
            Element = Burns ? Element.Fire : Live ? Element.Current : Frozen ? Element.Cold : Element.None,
            Irradiated = Irradiated, Fog = Irradiated && Health < Foggy, Pulled = Pulled,
            // Not the game's own mark for a leak: that one is also there with air around and with none left, where nothing gets out.
            Leaking = !Torn && !Pressure && Air > 0 && Pips == 1 && Most > 1, Choking = !Pressure && Air <= 0,
            Visor = Glass >= Most ? HelmetState.Whole : Glass <= 0 ? HelmetState.Gone : Glass == 1 ? HelmetState.Shattered : HelmetState.Cracked
        };
    }

    // One player's states as they come in: what begins and ends with them, and what happens only once.
    public sealed class StateSeen
    {
        const double CoughFirst = 1, CoughAfter = 4, CoughMore = 5;   // seconds

        readonly Random mRandom;
        bool mKnown; double mCough;

        public PlayerState Now { get; private set; }
        public bool Breaks { get; private set; }    // the glass of the helmet, in this step
        public bool Coughs { get; private set; }    // in this step
        public bool Sprays { get; private set; }    // the suit began to leak in this step

        public StateSeen(int seed) { mRandom = new Random(seed); }

        public void Step(PlayerState now, double time)
        {
            if (now.Dead) now = new PlayerState { Dead = true };
            // Somebody who was like that already when they came into view didn't break anything now.
            Breaks = mKnown && !now.Dead && now.Visor == HelmetState.Gone && Now.Visor != HelmetState.Gone;
            Sprays = !now.Dead && now.Leaking && !Now.Leaking;
            Coughs = false;
            if (!now.Irradiated || now.Choking) mCough = 0;
            else if (mCough == 0) mCough = time + CoughFirst;
            else if (time >= mCough) { Coughs = true; mCough = time + CoughAfter + CoughMore * mRandom.NextDouble(); }
            Now = now; mKnown = true;
        }

        public void Forget() { mKnown = false; mCough = 0; Now = new PlayerState(); Breaks = Coughs = Sprays = false; }
    }

    // Burning has two moves, and the owner feels out in the game which is the better one (28 December 2026). This says which of them a fire gets: once for each, so it doesn't change while somebody burns.
    // No message carries it. It comes from the ship, the player and how many fires they had in that ship, so all who saw the same fires show the same move.
    public sealed class FireMoves
    {
        const double Same = 2;   // seconds: one that is back so soon is still the same fire

        int mShip, mFires; bool mBurns; double mOut = double.MinValue;

        public bool Second { get; private set; }

        // wanted: 0 by chance, 1 always the first, 2 always the second. It counts from the next fire on.
        public void Step(bool burns, int ship, int player, int wanted, double time)
        {
            if (ship != mShip) { mShip = ship; mFires = 0; }
            if (burns && !mBurns && time - mOut >= Same) { mFires++; Second = wanted == 0 ? Chance(ship, player, mFires) : wanted == 2; }
            if (burns) mOut = time;
            mBurns = burns;
        }

        // Half of them, in no order that anybody sees.
        static bool Chance(int ship, int player, int fire)
        {
            unchecked { var n = (uint)ship * 2654435761u ^ (uint)(player + 1) * 668265263u ^ (uint)fire * 374761393u; n = (n ^ n >> 15) * 2246822519u; n = (n ^ n >> 13) * 3266489917u; return ((n ^ n >> 16) & 1) != 0; }
        }
    }

    // Points all over a body, for flames and sparks to start from. Each stays at its place on its bone, so they move along with the limbs.
    public sealed class BodyDots
    {
        public readonly int[] Bone;
        public readonly P3[] At;        // as that bone sees it

        public int Count => At.Length;

        public BodyDots(LimpPlan plan, int many, int seed) : this(plan.Hulls.ToArray(), h => plan.Bone[h.Limb], many, seed) { }

        // A suit that doesn't bend, seen from the eyes.
        public static BodyDots Stiff(int many, int seed) => new BodyDots(new[] { new LimpHull { From = new P3(0, -0.04f, -0.08f), To = new P3(0, -1.45f, -0.08f), Radius = 0.22f } }, h => -1, many, seed);

        BodyDots(LimpHull[] hulls, Func<LimpHull, int> bone, int many, int seed)
        {
            Bone = new int[many]; At = new P3[many];
            var random = new Random(seed); var sum = 0f;
            foreach (var h in hulls) sum += Area(h);
            for (var i = 0; i < many; i++)
            {
                var pick = (float)random.NextDouble() * sum; var n = 0;
                while (n < hulls.Length - 1 && pick >= Area(hulls[n])) pick -= Area(hulls[n++]);
                Bone[i] = bone(hulls[n]); At[i] = On(hulls[n], random);
            }
        }

        // Its skin: a tube, and half a ball at either end.
        static float Area(LimpHull h) => h.Radius * ((h.To - h.From).Length + 2 * h.Radius);

        static P3 On(LimpHull h, Random random)
        {
            var line = h.To - h.From; var along = line.Length < 1e-6f ? P3.Up : line.Unit; var side = P3.Cross(along, Math.Abs(along.X) < 0.7f ? P3.Right : P3.Up).Unit; var other = P3.Cross(along, side);
            var turn = random.NextDouble() * Math.PI * 2; var around = side * (float)Math.Cos(turn) + other * (float)Math.Sin(turn);
            // Archimedes: around a ball as much skin lies between two heights as on the tube around it. So the ends count as so much more tube.
            var far = (float)random.NextDouble() * (line.Length + 2 * h.Radius) - h.Radius;
            if (far >= 0 && far <= line.Length) return h.From + along * far + around * h.Radius;
            var over = far < 0 ? far : far - line.Length;
            return (far < 0 ? h.From : h.To) + along * over + around * (float)Math.Sqrt(Math.Max(0, h.Radius * h.Radius - over * over));
        }
    }
}
