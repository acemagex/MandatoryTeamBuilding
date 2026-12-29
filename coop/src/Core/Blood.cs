// What flies off a body: blood as globules, stains and mist, and bits of suit and glass. Only looks: each PC makes its own from the
// seed of what happened, and nothing of it is sent or can be touched (docs\design\damage-and-death.md, "Blood"). No game code: the
// half that draws it is src\OurBlood.cs, and it also says what a globule meets on its way.
//
// In air a globule slows down, drifts and sticks where it lands. Without air it swells for a moment, freezes to a small dull lump
// and bounces off. There are limits for everything, as each costs time in every frame.
//
// The globules of one wound hang together at first, by strands and films (Spurts.cs). How they fly comes from one of a few plans that
// every PC has, and the seed picks it and turns it round. So the shape of each could be made long before anybody is hit.
using System;
using Set = ShipCoop.Dials.Blood;

namespace ShipCoop
{
    public enum Spill : byte
    {
        Saw, Head, Limb, Crushed, Impact, Hole, Stump,   // blood, at the moment when it happens
        Drip, Beat,                                      // and what follows from an open hole and stump: Blood.Bleed
        Shreds, Glass, Embers,                           // bits of suit, of a helmet, and burning ones in a cloud of soot
        Processed, Vanish,                               // only a cloud: red, and grey
        Torn                                             // bits of suit that a blow tears off: as many as it was hard
    }

    public enum Mist : byte { Red, Grey, Soot }
    public enum Bit : byte { Cloth, Glass, Ember }

    // One thing that flies.
    public struct Grain
    {
        public Vec At, Way, Drift, From;   // metres and metres per second. Drift: what is left of its speed in air. From: up to where it met nothing
        public Vec Turn, Spin;             // degrees, and degrees per second. Of a globule: its long side lies along the way it left
        public float Size, Age, Life;      // as it was made, in metres and seconds. Life 0: there is none here
        public float Long;                 // globules only: how much longer than wide it was torn off. See Longer
        public bool Air;
        public Bit Is;                     // bits only
        public byte Suit;                  // bits only: whose colours
        public uint Event;
        public long Number;                // the lower, the older
        public byte Spurt, Nth;            // globules only: which spurt it left with, 0 for none, and which drop of it this is. See Blood.Held
        public byte Look;                  // which of several shapes it has
        public bool Flake;                 // crumbs only: of a film, and not of a strand

        public bool There => Life > 0;
        public bool Frozen => !Air && Age > Blood.Swells;   // globules only
    }

    // Drops that still hang together. Whoever draws them has one shape for all of it, which they pull along.
    public sealed class Spurt
    {
        public Plan Of;                      // null: there is none here
        public bool Air;
        public float Age;
        public Vec At, X, Y, Z;              // the wound, which goes on as the body did, and the axes of the plan
        public int Many;                     // how many of the plan's drops there are, the first ones of it
        public readonly Vec[] Drops = new Vec[Plan.Most], Ways = new Vec[Plan.Most];
        public readonly float[] Gone = new float[Plan.Most];   // seconds since that drop landed, or 0
        internal readonly int[] Seen = new int[Plan.Most];
        internal Vec Way, Drift;
        internal long First;
        internal uint Seed;

        public bool There => Of != null;

        // Where the drops pull a shape that was made with them at places: for the wound and each drop how large what hangs on it is now, and by how much it is moved, in the axes of the plan.
        public void Pull(P3[] places, P3[] by, float[] size)
        {
            by[0] = new P3(); size[0] = 1;
            for (var i = 0; i < Of.Many; i++)
            {
                var on = i; while (on >= Many) on = Of.From[on];   // one that this spurt doesn't have shrinks into the one that it would hang on
                size[i + 1] = on == i ? Math.Max(0, 1 - Gone[i] / 0.25f) : 0;
                by[i + 1] = (on < 0 ? new P3() : In(Drops[on])) - places[i + 1] * size[i + 1];
            }
        }

        public Vec Out(P3 way) => new Vec(X.X * way.X + Y.X * way.Y + Z.X * way.Z, X.Y * way.X + Y.Y * way.Y + Z.Y * way.Z, X.Z * way.X + Y.Z * way.Y + Z.Z * way.Z);   // from its axes to the world's
        public P3 In(Vec from) { float x = from.X - At.X, y = from.Y - At.Y, z = from.Z - At.Z; return new P3(X.X * x + X.Y * y + X.Z * z, Y.X * x + Y.Y * y + Y.Z * z, Z.X * x + Z.Y * y + Z.Z * z); }   // a place of the world, from the wound and in its axes
    }

    // What a drop or a crumb looks like now.
    public enum BloodForm : byte { Tail, Lump, Small, Ice, Hail, Stick, Flake }

    public struct Puff { public Vec At, Way; public float Size, Turn, Alpha; }

    public sealed class Haze
    {
        public const int Puffs = 12;
        public readonly Puff[] All = new Puff[Puffs];
        public Mist Is;
        public float Age, Life, Thick;
        public bool There => Life > 0;
    }

    // Something solid that a globule met.
    public struct Contact { public Vec At, Normal; public object On; }
    public delegate bool Meets(Vec from, Vec to, out Contact what);

    public sealed class Stain
    {
        public Vec At, Normal, Along;        // in the world. Whoever draws it moves them along with the thing that it is on
        public float Size, Stretch;          // metres across, and how much longer it is along its way
        public float Age, Fades;             // Fades: seconds since it began to go, or -1
        public int Look;                     // 0 to 255: which of the pictures it gets, and how that is turned
        public bool Flew;                    // a globule made it, and not a body that was pressed against it: that one lands with a sound
        public object On;                    // null: there is none here
        public uint Event;
        public long Number;

        public bool There => On != null;
        // How large it is now: it spreads fast, and shrinks away.
        public float Now => Size * (Age < Blood.Spreads ? 0.4f + 0.6f * Age / Blood.Spreads : 1) * (Fades < 0 ? 1 : Math.Max(0, 1 - Fades / Blood.Goes));
    }

    public sealed class Blood
    {
        public const int RoomFor = 600, RoomForStains = 100, RoomForClouds = 20, RoomForBits = 200;   // the most that the dials can say: Dials.Blood.cs
        public const int RoomForSpurts = 12, RoomForCrumbs = 360;
        public const float Swells = 0.5f, Freezes = 0.4f;                   // seconds, without air: until a drop is frozen, and until it has shrunk after that
        const float Swollen = 1.3f, Shrunk = 0.7f;                          // how large it is then, next to its size
        const float Rounds = 1.5f, Uneven = 0.15f;                          // seconds until a thread has pulled itself together, and what is left of it: never a ball
        public const float Goes = 1, Spreads = 0.12f;                       // seconds: until it has shrunk away, or a stain has spread
        public const float Slows = 1.4f;                                    // how fast it loses its speed in air
        const float BitsLiveFor = 30, Glows = 6, Together = 0.4f, LargestStain = 0.5f;

        const float Trunk = 0.2f;   // metres from its middle to the outside of the suit
        struct Kind { public int Least, Usual; public float Cone, Slowest, Fastest, Haze; public Flow Flow; }   // how many, half the angle, m/s, how thick a cloud, and whether they hang together at first
        static Kind K(int least, int usual, float cone, float slowest, float fastest, float cloud, Flow flow = Flow.None) => new Kind { Least = least, Usual = usual, Cone = cone, Slowest = slowest, Fastest = fastest, Haze = cloud, Flow = flow };
        static Kind Of(Spill what)
        {
            switch (what)
            {
                case Spill.Saw: return K(60, 60, 35, 0.4f, 3, 1, Flow.Fan);          // out of the gap: see Aim
                case Spill.Head: return K(40, 40, 60, 0.4f, 2.5f, 0.8f, Flow.Fan);
                case Spill.Limb: return K(25, 25, 30, 0.4f, 2.2f, 0.5f, Flow.Jet);
                case Spill.Crushed: return K(60, 60, 15, 0.8f, 4, 1, Flow.Fan);      // to the sides: see Aim
                case Spill.Impact: return K(3, 45, 70, 0.4f, 4, 0);           // from all along the body, so nothing hangs together
                case Spill.Hole: return K(20, 20, 14, 0.4f, 1.8f, 0.3f, Flow.Jet);
                case Spill.Stump: return K(25, 25, 22, 0.5f, 2.4f, 0.4f, Flow.Jet);
                case Spill.Drip: return K(1, 1, 30, 0.05f, 0.2f, 0);
                case Spill.Beat: return K(6, 6, 16, 0.6f, 1.8f, 0, Flow.Beat);
                case Spill.Shreds: return K(6, 12, 75, 0.3f, 2.5f, 0);
                case Spill.Glass: return K(12, 12, 80, 0.2f, 1.8f, 0);
                case Spill.Embers: return K(6, 6, 180, 1, 4, 1);
                case Spill.Processed: return K(0, 0, 180, 0, 0, 1);
                case Spill.Vanish: return K(0, 0, 180, 0, 0, 0.6f);
                case Spill.Torn: return K(0, 36, 80, 0.4f, 5, 0);
                default: throw new ArgumentOutOfRangeException(nameof(what), what, "nobody has said how much that is");
            }
        }

        // ---- What there is

        public readonly Grain[] Globules = new Grain[RoomFor], Bits = new Grain[RoomForBits], Crumbs = new Grain[RoomForCrumbs];   // Crumbs: what is left of strands and films
        public readonly Spurt[] Spurts = new Spurt[RoomForSpurts];
        public readonly Haze[] Clouds = new Haze[RoomForClouds];
        public readonly Stain[] Stains = new Stain[RoomForStains];
        public Action<Stain> Landed = s => { };   // a new stain
        public Func<Plan, bool> Made = p => false;   // whether there is a shape of that plan yet. Without one its drops fly the same way, each by itself
        long mNumber;
        uint mEvents;
        int mTurn;
        Gore mLevel = Gore.Off;

        public Blood()
        {
            for (var i = 0; i < Clouds.Length; i++) Clouds[i] = new Haze();
            for (var i = 0; i < Stains.Length; i++) Stains[i] = new Stain();
            for (var i = 0; i < Spurts.Length; i++) Spurts[i] = new Spurt();
        }

        // This player's own setting. Blood that is there goes at once when they don't want to see it any more.
        public Gore Level
        {
            get => mLevel;
            set
            {
                if (value != Gore.Full && mLevel == Gore.Full)
                {
                    Array.Clear(Globules, 0, Globules.Length); Array.Clear(Crumbs, 0, Crumbs.Length);
                    foreach (var s in Spurts) s.Of = null;
                    foreach (var s in Stains) s.On = null;
                    foreach (var c in Clouds) if (c.Is == Mist.Red) c.Life = 0;
                }
                mLevel = value;
            }
        }

        public void Clear()
        {
            Array.Clear(Globules, 0, Globules.Length);
            Array.Clear(Bits, 0, Bits.Length);
            Array.Clear(Crumbs, 0, Crumbs.Length);
            foreach (var s in Spurts) s.Of = null;
            foreach (var c in Clouds) c.Life = 0;
            foreach (var s in Stains) s.On = null;
        }

        static int Count(Grain[] all) { var n = 0; foreach (var g in all) if (g.There) n++; return n; }
        public int Flying => Count(Globules);
        public int FlyingBits => Count(Bits);
        public int Clouded { get { var n = 0; foreach (var c in Clouds) if (c.There) n++; return n; } }
        public int Stained { get { var n = 0; foreach (var s in Stains) if (s.There && s.Fades < 0) n++; return n; } }

        // ---- The rules of what bleeds

        // Meeting something hard (D10, D13). pushed: after a blast, or thrown by somebody. Then it takes less. By speed and not only by health, as in Free Play nothing takes any.
        public static bool TearsSuit(float speed, float health, bool pushed) => health > 0 || speed >= (pushed ? 3 : 6);
        public static bool DrawsBlood(float speed, float health, bool pushed) => health >= 12 || speed >= (pushed ? 5 : 10);
        public static float Hard(float speed) => Thud.Much(BodyFeel.Now, speed);   // 0 to 1: how much flies goes by the same strength as how far the body bends

        // How many leave an open wound while it grows older from before to now. Always the same for the same times, however long the frames are.
        public int Bleed(Spill from, float before, float now)
        {
            if (!(now > before) || now <= 0) return 0;
            before = Math.Max(0, Math.Max(before, now - 1));   // nobody was looking for a while: they don't all come at once
            return from == Spill.Hole ? (int)Dripped(now) - (int)Dripped(before) : from == Spill.Stump ? (int)(now * Set.Beat) - (int)(before * Set.Beat) : 0;
        }

        float Dripped(float age) => Math.Min(age, Set.DropsAfter) * Set.Drops + Math.Max(0, age - Set.DropsAfter) * Set.DropsLate;

        // ---- Something happens

        // at, way: where it leaves the body and in which direction. strength: 0 to 1. moving: how the body itself moves, and wind: where the
        // air goes to, both in m/s. seed: the same on every PC. of: more from the same wound, so that it counts as one event. Not 0.
        // down: for a blow, from the place that was struck to the feet: what flies off comes from all along that side of the body, and not out of the helmet.
        // Of what burns beside a reactor, strength 0 is the bits without the soot.
        // Returns how many globules or bits there are more.
        public int Make(Spill what, Vec at, Vec way, float strength, bool air, uint seed, Vec moving = default, Vec wind = default, byte suit = 0, uint of = 0, Meets meets = null, Vec down = default)
        {
            var kind = Of(what);
            var bits = what == Spill.Shreds || what == Spill.Glass || what == Spill.Embers || what == Spill.Torn;
            var mist = what == Spill.Vanish ? Mist.Grey : what == Spill.Embers ? Mist.Soot : Mist.Red;
            if (!bits && mist == Mist.Red && mLevel != Gore.Full) return 0;
            if (!Sane(at)) return 0;
            if (!Sane(moving)) moving = default;
            if (!Sane(wind)) wind = default;
            if (!Sane(down)) down = default;
            strength = Clamp01(strength);
            var dice = new Dice(seed);
            var out_ = Unit(way, dice.In(-1, 1), dice.In(-1, 1), dice.In(-1, 1));
            var event_ = of != 0 ? of | 0x80000000 : ++mEvents & 0x7FFFFFFF;

            var many = kind.Least + (int)Math.Round((kind.Usual - kind.Least) * strength);
            if (what == Spill.Beat) many = Set.BeatMuch.Whole;
            if (what == Spill.Shreds || what == Spill.Glass) many = (int)Math.Round(many * Set.BitsEach / 12);   // the numbers above are for the usual 12
            if (what == Spill.Torn) many = Math.Max(Set.BitsBlow.Whole > 0 ? 1 : 0, (int)Math.Round(Set.BitsBlow * strength));
            many = Math.Max(0, bits ? Math.Min(many, Set.Bits.Whole) : Math.Min((int)Math.Round(many * Set.Much / 100), Set.Most.Whole));
            var speeds = what == Spill.Torn ? 0.3f + 0.7f * strength : 0.55f + 0.45f * strength;
            var along = what == Spill.Torn ? 1 : what == Spill.Impact ? 0.5f : 0; var aside = Unit(Cross(down, out_), 1, 0, 0);
            var each = kind.Flow == Flow.None ? many : Plan.Count(kind.Flow); var roll = kind.Flow == Flow.None ? 0 : dice.In(0, 360); Plan plan = null; Spurt spurt = null; var aim = new Aimed(); var start = at;
            for (var i = 0; i < many; i++)
            {
                Vec to; float small, quick; var nth = i % each;
                if (kind.Flow == Flow.None) { to = Cone(out_, kind.Cone, ref dice); small = dice.Next(); quick = dice.Next(); }
                else
                {
                    if (nth == 0)
                    {
                        var n = i / each; plan = Plan.Of(kind.Flow, seed + (uint)n * 7919); aim = Aim(what, out_, kind.Cone, roll, n, (many + each - 1) / each);
                        if (what == Spill.Saw) start = Plus(at, aim.Z, 0.9f * Trunk);   // out of the suit, and not from the middle of the body
                        spurt = Open(plan, Math.Min(each, many - i), start, aim, air, moving, wind, seed + (uint)n);
                    }
                    to = Unit(Plus(Plus(aim.Z, aim.X, plan.X[nth] * aim.Wide), aim.Y, plan.Y[nth] * aim.High), 0, 1, 0); small = plan.Small[nth]; quick = plan.Quick[nth];
                }
                var speed = Plan.Speed(kind.Slowest, kind.Fastest, quick, small) * speeds;
                var g = new Grain
                {
                    At = Plus(start, to, 0.02f), Way = Plus(moving, to, speed), Air = air, Event = event_, Suit = suit, Number = ++mNumber,
                    Drift = Plus(wind, new Vec(dice.In(-1, 1), dice.In(-1, 1), dice.In(-1, 1)), 0.04f),
                    Turn = new Vec(dice.In(0, 360), dice.In(0, 360), dice.In(0, 360)),
                    Size = Plan.Size(small), Life = Set.Life * dice.In(0.8f, 1.2f)
                };
                if (!bits) { g.Turn = Along(to); g.Long = plan != null ? plan.Long[nth] : dice.In(0.3f, 1.2f); g.Look = (byte)(dice.Next() * 256); }
                if (what == Spill.Drip) g.Size = dice.In(0.008f, 0.022f);
                if (bits)
                {
                    g.Is = what == Spill.Glass ? Bit.Glass : what == Spill.Embers ? Bit.Ember : Bit.Cloth;
                    g.Size = what == Spill.Glass ? dice.In(0.01f, 0.05f) : dice.In(0.02f, 0.09f);
                    g.Spin = new Vec(dice.In(-300, 300), dice.In(-300, 300), dice.In(-300, 300));
                    g.Life = BitsLiveFor * dice.In(0.8f, 1.2f);
                }
                g.From = at;
                if (along > 0 && Dot(down, down) > 0) { var from = Plus(Plus(at, down, along * dice.Next()), aside, dice.In(-0.18f, 0.18f)); g.At = Plus(g.At, Minus(from, at), 1); g.From = from; }
                if (spurt != null) { g.Spurt = (byte)(Array.IndexOf(Spurts, spurt) + 1); g.Nth = (byte)nth; Follow(g); }
                if (bits) Add(Bits, g, Set.Bits.Whole); else Add(Globules, g, Set.Most.Whole);
            }

            if (kind.Haze > 0 && (mist != Mist.Soot || strength > 0)) Puff_(mist, at, out_, kind.Haze * (0.4f + 0.6f * strength), air, moving, wind, what == Spill.Processed ? (float)Set.Mist : 0, ref dice);
            if (mLevel == Gore.Full && meets != null && (what == Spill.Impact || what == Spill.Crushed))
            {
                // What the body was pressed against. Without air as well: this blood never flew.
                Press(at, out_, -0.7f, event_, strength, meets, ref dice);
                if (what == Spill.Crushed) Press(at, out_, 0.7f, event_, strength, meets, ref dice);
            }
            return many;
        }

        struct Aimed { public Vec X, Y, Z; public float Wide, High; }   // how far aside the drops of a plan fly along X and along Y

        // Where the drops of the plan with this number go, of so many that one spill has.
        static Aimed Aim(Spill what, Vec way, float cone, float roll, int n, int of)
        {
            const double rad = Math.PI / 180; float Tan(double degrees) => (float)Math.Tan(degrees * rad);
            var round = what == Spill.Saw || what == Spill.Crushed || what == Spill.Head; var turn = (roll + (round ? 360f / of : 137.5f) * n) * rad; Vec a = Side(way), r = Plus(Times(a, (float)Math.Cos(turn)), Cross(way, a), (float)Math.Sin(turn));
            if (what == Spill.Saw || what == Spill.Crushed)
            {
                // To all sides. Between two halves that are only just coming apart also a little towards one of them, by turns: straight along the body all of it would stay inside.
                var lean = what == Spill.Saw ? (n % 2 == 0 ? 19 : -19) * rad : 0; var z = Plus(Times(r, (float)Math.Cos(lean)), way, (float)Math.Sin(lean)); var y = Unit(Plus(way, z, -Dot(way, z)), 0, 1, 0);
                return new Aimed { X = Cross(y, z), Y = y, Z = z, Wide = Tan(Math.Min(60, 270 / of)), High = Tan(what == Spill.Saw ? cone - 19 : cone) };
            }
            var ahead = round && of > 1 ? Plus(Times(way, (float)Math.Cos(cone / 2 * rad)), r, (float)Math.Sin(cone / 2 * rad)) : way; var x = Unit(Plus(r, ahead, -Dot(r, ahead)), 1, 0, 0);
            return new Aimed { X = x, Y = Cross(ahead, x), Z = ahead, Wide = Tan(round && of > 1 ? cone / 2 : cone), High = Tan(round && of > 1 ? cone / 2 : cone) };
        }

        // ---- Drops that hang together

        Spurt Open(Plan plan, int many, Vec at, in Aimed aim, bool air, Vec moving, Vec wind, uint seed)
        {
            if (!Made(plan)) return null;
            Spurt free = null; foreach (var s in Spurts) { if (!s.There) { free = s; break; } if (free == null || s.First < free.First) free = s; }   // the drops of the oldest go on by themselves. Not by its age: many can begin in the same frame
            free.Of = plan; free.Many = many; free.At = at; free.X = aim.X; free.Y = aim.Y; free.Z = aim.Z; free.Air = air; free.Way = moving; free.Drift = wind; free.Age = 0; free.First = mNumber + 1; free.Seed = seed;
            Array.Clear(free.Gone, 0, free.Gone.Length); return free;
        }

        // Whether this globule is still a part of a spurt, which is drawn as one.
        public bool Held(in Grain g) => g.Spurt != 0 && Spurts[g.Spurt - 1].There && Spurts[g.Spurt - 1].First + g.Nth == g.Number;

        void Follow(in Grain g) { if (!Held(g)) return; var s = Spurts[g.Spurt - 1]; s.Drops[g.Nth] = g.At; s.Ways[g.Nth] = g.Way; s.Seen[g.Nth] = mTurn; }

        void Go(Spurt s, float seconds)
        {
            s.Age += seconds;
            s.At = Plus(s.At, s.Way, seconds);   // the wound's end goes on with the body, and isn't slowed down by the air as the drops are
            for (var i = 0; i < s.Many; i++) if (s.Seen[i] != mTurn) s.Gone[i] += seconds;
            if (s.Age < (s.Air ? ShipCoop.Spurts.Apart : ShipCoop.Spurts.ApartFrozen)) return;
            var dice = new Dice(s.Seed ^ 0x5EED); var from = 0;
            foreach (var c in s.Air ? s.Of.Beaded : s.Of.Broken)
            {
                var g = new Grain { Air = s.Air, Life = s.Air ? dice.In(0.1f, 0.5f) : dice.In(0.4f, 1.4f), Size = c.Wide, Long = c.Long / c.Wide - 1, Flake = c.Flake, Look = (byte)(dice.Next() * 256), Drift = Plus(s.Drift, new Vec(dice.In(-1, 1), dice.In(-1, 1), dice.In(-1, 1)), 0.04f), Number = 1 };
                if (!Hangs(s, c.On.A, c.On.Ha, ref g) || !Hangs(s, c.On.B, c.On.Hb, ref g) || !Hangs(s, c.On.C, c.On.Hc, ref g)) continue;
                g.Turn = Along(c.Along.Length > 0 ? s.Out(c.Along) : Unit(Minus(g.At, s.At), 0, 1, 0));   // spray lies along its way
                if (!s.Air) { g.Spin = new Vec(dice.In(-160, 160), dice.In(-160, 160), dice.In(-160, 160)); g.Turn = Plus(g.Turn, new Vec(dice.In(-25, 25), dice.In(-25, 25), dice.In(0, 360)), 1); }   // each lies a little its own way
                g.At = Plus(g.At, s.Out(c.Off), 1); g.Way = Plus(g.Way, new Vec(dice.In(-1, 1), dice.In(-1, 1), dice.In(-1, 1)), 0.05f);
                while (from < Crumbs.Length && Crumbs[from].There) from++;
                if (from == Crumbs.Length) break;
                Crumbs[from] = g;
            }
            s.Of = null;
        }

        static bool Hangs(Spurt s, int on, float much, ref Grain g)
        {
            if (much <= 0) return true;
            if (on > 0 && (on > s.Many || s.Gone[on - 1] > 0)) return false;
            g.At = Plus(g.At, on == 0 ? s.At : s.Drops[on - 1], much); g.Way = Plus(g.Way, on == 0 ? s.Way : s.Ways[on - 1], much); return true;
        }

        void Press(Vec at, Vec way, float far, uint event_, float strength, Meets meets, ref Dice dice)
        {
            if (meets(Plus(at, way, -0.3f * Math.Sign(far)), Plus(at, way, far), out var wall)) Soak(wall, way, 0.15f + 0.25f * strength, 1, event_, false, ref dice);
        }

        static void Add(Grain[] all, Grain g, int most)
        {
            if (most <= 0) return;
            if (Count(all) >= Math.Min(most, all.Length)) { all[Oldest(all)] = g; return; }
            for (var i = 0; i < all.Length; i++) if (!all[i].There) { all[i] = g; return; }
        }

        static int Oldest(Grain[] all)
        {
            var oldest = -1;
            for (var i = 0; i < all.Length; i++) if (all[i].There && (oldest < 0 || all[i].Number < all[oldest].Number)) oldest = i;
            return oldest;
        }

        void Puff_(Mist is_, Vec at, Vec way, float thick, bool air, Vec moving, Vec wind, float seconds, ref Dice dice)
        {
            Haze c = null;
            if (Clouded < Set.Clouds.Whole) { foreach (var one in Clouds) if (!one.There) { c = one; break; } }
            else if (is_ != Mist.Red) foreach (var one in Clouds) if (one.There && one.Is == Mist.Red && (c == null || one.Age > c.Age)) c = one;   // the soot and the puff show what has happened, and red mist only adds to it
            if (c == null) return;
            c.Is = is_; c.Age = 0;
            // Without air blood boils: there is much more of it, and it is gone sooner. In air it hardly shows.
            // Soot is what is left of somebody: it has to be there still when the reactor's white light is gone, after about 2.7 s, and near the place. So it hardly spreads, and only drifts after the body.
            var soot = is_ == Mist.Soot;
            c.Thick = thick * (soot ? 0.9f : is_ != Mist.Red ? 0.5f : air ? 0.12f : 0.5f);
            c.Life = seconds > 0 ? seconds : soot ? 7 : air ? 3 : 1.8f;
            for (var i = 0; i < c.All.Length; i++)
            {
                var to = Cone(way, is_ == Mist.Red && seconds <= 0 ? 60 : 180, ref dice);
                c.All[i] = new Puff { At = Plus(at, to, dice.In(0, 0.08f)), Way = Plus(air ? wind : soot ? Times(moving, 0.1f) : moving, to, dice.In(0.1f, air || soot ? 0.4f : 1.2f)), Size = dice.In(0.12f, 0.3f), Turn = dice.In(0, 360) };
            }
        }

        // ---- And goes on

        public void Step(float seconds, Meets meets)
        {
            if (!(seconds > 0)) return;
            seconds = Math.Min(seconds, 0.1f);   // after a long frame nothing jumps
            mTurn++;
            for (var i = 0; i < Globules.Length; i++) if (Globules[i].There) { Fly(ref Globules[i], i, seconds, meets, true); Follow(Globules[i]); }   // one that has just landed too: what hangs on it ends on the wall
            for (var i = 0; i < Bits.Length; i++) if (Bits[i].There) Fly(ref Bits[i], i, seconds, meets, false);
            for (var i = 0; i < Crumbs.Length; i++) if (Crumbs[i].There) Fly(ref Crumbs[i], i, seconds, null, false);
            foreach (var s in Spurts) if (s.There) Go(s, seconds);
            foreach (var c in Clouds)
            {
                if (!c.There) continue;
                c.Age += seconds;
                if (c.Age >= c.Life) { c.Life = 0; continue; }
                var part = c.Age / c.Life;
                for (var i = 0; i < c.All.Length; i++)
                {
                    c.All[i].At = Plus(c.All[i].At, c.All[i].Way, seconds);
                    c.All[i].Size += seconds * 0.35f;
                    c.All[i].Alpha = c.Thick * Math.Min(1, c.Is == Mist.Soot ? c.Age / 0.15f : part * 12) * (1 - part) * (1 - part);
                }
            }
            foreach (var s in Stains)
            {
                if (!s.There) continue;
                s.Age += seconds;
                if (s.Fades >= 0 && (s.Fades += seconds) >= Goes) s.On = null;
            }
            // A dial was turned down
            while (Stained > Set.Stains.Whole) FadeOldest();
            while (Count(Globules) > Set.Most.Whole) Globules[Oldest(Globules)].Life = 0;
            while (Count(Bits) > Set.Bits.Whole) Bits[Oldest(Bits)].Life = 0;
        }

        void Fly(ref Grain g, int index, float seconds, Meets meets, bool blood)
        {
            g.Age += seconds;
            if (g.Age >= g.Life + Goes) { g.Life = 0; return; }
            if (g.Air) { var left = (float)Math.Exp(-Slows * seconds); g.Way = Plus(g.Drift, Minus(g.Way, g.Drift), left); }
            g.At = Plus(g.At, g.Way, seconds);
            g.Turn = Plus(g.Turn, g.Spin, seconds);
            // Looking what is in the way costs the most here. The slow ones take turns.
            if (meets == null || (Dot(g.Way, g.Way) < 1 && (index + mTurn) % 4 != 0)) return;
            if (!meets(g.From, g.At, out var what)) { g.From = g.At; return; }
            if (blood && g.Air) { Stick(g, what); g.Life = 0; g.At = what.At; return; }
            var into = Dot(g.Way, what.Normal);
            if (into < 0) g.Way = Times(Plus(g.Way, what.Normal, -1.35f * into), 0.8f);
            g.Spin = Times(g.Spin, 0.5f);
            g.At = g.From = Plus(what.At, what.Normal, 0.5f * Math.Max(g.Size, 0.01f));
        }

        // ---- Stains

        void Stick(Grain g, Contact what)
        {
            var dice = new Dice(g.Look * 7919u);   // not by its number: that counts anew on each PC, and the same stain would look different there
            var speed = (float)Math.Sqrt(Dot(g.Way, g.Way));
            var into = speed < 0.01f ? 1 : Clamp01(-Dot(g.Way, what.Normal) / speed);
            Soak(what, g.Way, Math.Max(0.02f, g.Size * (3.5f + 0.9f * Math.Min(speed, 3))), Math.Min(2.5f, 1 / Math.Max(into, 0.1f)), g.Event, true, ref dice);
        }

        void Soak(Contact what, Vec way, float size, float stretch, uint event_, bool flew, ref Dice dice)
        {
            var most = Set.Stains.Whole;
            if (what.On == null || most <= 0) return;
            // Enough from this event: one that is close by gets larger, so that a wound that goes on dripping makes one pool.
            int from = 0; Stain near = null; var nearest = Together * Together;
            foreach (var s in Stains)
            {
                if (!s.There || s.Event != event_ || s.Fades >= 0) continue;
                from++;
                var apart = Minus(s.At, what.At); var far = Dot(apart, apart);
                if (s.On == what.On && far < nearest) { near = s; nearest = far; }
            }
            if (from >= Set.StainsEach.Whole) { if (near != null) near.Size = Math.Min(LargestStain, (float)Math.Sqrt(near.Size * near.Size + size * size * 0.5f)); return; }

            while (Stained >= most) FadeOldest();
            Stain free = null;
            foreach (var s in Stains) { if (!s.There) { free = s; break; } if (s.Fades >= 0 && (free == null || s.Fades > free.Fades)) free = s; }
            var along = Minus(way, Times(what.Normal, Dot(way, what.Normal)));
            free.At = what.At; free.Normal = what.Normal; free.On = what.On; free.Event = event_; free.Flew = flew; free.Number = ++mNumber;
            free.Along = Unit(along, what.Normal.Y, what.Normal.Z, what.Normal.X);
            free.Size = Math.Min(LargestStain, size); free.Stretch = stretch; free.Look = (int)(dice.Next() * 256); free.Age = 0; free.Fades = -1;
            Landed(free);
        }

        void FadeOldest()
        {
            Stain oldest = null;
            foreach (var s in Stains) if (s.There && s.Fades < 0 && (oldest == null || s.Number < oldest.Number)) oldest = s;
            if (oldest != null) oldest.Fades = 0;
        }

        // ---- How large and how warm it looks now

        public static float Now(in Grain globule)
        {
            var g = globule;
            var size = g.Size * (g.Age < g.Life ? 1 : Math.Max(0, 1 - (g.Age - g.Life) / Goes));
            if (g.Air) return size;
            if (g.Age < Swells) return size * (1 + (Swollen - 1) * g.Age / Swells);
            return size * Math.Max(Shrunk, Swollen - (g.Age - Swells) / Freezes);
        }

        // How much longer than wide it is now. Without air it freezes as it is by then.
        public static float Longer(in Grain globule) => 1 + globule.Long * Math.Max(Uneven, 1 - (globule.Air ? globule.Age : Math.Min(globule.Age, Swells)) / Rounds);

        // What a globule that flies by itself looks like now: which shape, as wide, high and long as this, and how it is turned.
        public static BloodForm Shape(in Grain globule, out Vec size, out Vec turn)
        {
            float now = Now(globule), longer = Longer(globule), thin = now * (float)Math.Pow(longer, -1 / 3f); var n = globule.Look; turn = globule.Turn;
            if (globule.Frozen) { turn = Plus(turn, new Vec(n * 47 % 200 - 100, n * 83 % 200 - 100, n * 29 % 200 - 100), 1 + 0.6f * (globule.Age - Swells)); size = Times(new Vec(1, 1, 1), now * 1.35f); return globule.Size < 0.0125f ? BloodForm.Hail : BloodForm.Ice; }   // it tumbles
            // It wobbles: wider and shorter, then longer and thinner, and less with time.
            var beat = 0.2f * (float)Math.Exp(-globule.Age * 0.9f) * (float)Math.Sin(globule.Age * 14 + n * 1.7f); turn.Z += n * 67;
            if (globule.Size >= 0.0125f) { longer = 1 + (longer - 1) * 0.35f; thin = now * 1.08f / (float)Math.Sqrt(longer); }
            size = new Vec(thin * (1 + beat), thin * (1 - 0.6f * beat), thin * (globule.Size < 0.0125f ? longer : (float)Math.Pow(longer, 1.5)) * (1 - 0.4f * beat));
            return globule.Size < 0.0125f ? BloodForm.Small : globule.Age < 0.75f ? BloodForm.Tail : BloodForm.Lump;
        }

        public static BloodForm ShapeOf(in Grain crumb, out Vec size, out Vec turn)
        {
            var left = (float)Math.Sqrt(Math.Max(0, 1 - crumb.Age / (crumb.Life + Goes))); var wide = crumb.Size * left; turn = crumb.Turn;
            if (crumb.Air) { var round = Math.Min(1, crumb.Age / 0.35f); wide *= 0.7f + 0.3f * round; size = new Vec(wide, wide, wide * (1 + crumb.Long * (1 - round))); return BloodForm.Small; }   // it pulls itself together
            size = new Vec(wide, crumb.Flake ? wide * 0.34f : wide, wide * (1 + crumb.Long)); return crumb.Flake ? BloodForm.Flake : crumb.Long > 1.6f ? BloodForm.Stick : crumb.Size > 0.02f ? BloodForm.Ice : BloodForm.Hail;
        }

        public static float SizeOf(in Grain bit) => bit.Size * (bit.Age < bit.Life ? 1 : Math.Max(0, 1 - (bit.Age - bit.Life) / Goes));
        public static float Glow(in Grain bit) => bit.Is == Bit.Ember ? Math.Max(0, 1 - bit.Age / Glows) : 0;

        // ---- Numbers

        static float Clamp01(float x) => x > 0 ? x < 1 ? x : 1 : 0;   // 0 for NaN
        static bool Sane(Vec a) => Vec.Sane(a.X) && Vec.Sane(a.Y) && Vec.Sane(a.Z);
        static float Dot(Vec a, Vec b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        static Vec Minus(Vec a, Vec b) => new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        static Vec Plus(Vec a, Vec b, float times) => new Vec(a.X + b.X * times, a.Y + b.Y * times, a.Z + b.Z * times);
        static Vec Times(Vec a, float by) => new Vec(a.X * by, a.Y * by, a.Z * by);
        static Vec Cross(Vec a, Vec b) => new Vec(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        // Without a direction of its own it takes the other one.
        static Vec Unit(Vec a, float x, float y, float z)
        {
            var long_ = (float)Math.Sqrt(Dot(a, a));
            if (long_ > 1e-4f && long_ < 1e6f) return Times(a, 1 / long_);
            var b = new Vec(x, y, z); long_ = (float)Math.Sqrt(Dot(b, b));
            return long_ > 1e-4f ? Times(b, 1 / long_) : new Vec(0, 1, 0);
        }

        static Vec Side(Vec way) => Unit(Cross(way, Math.Abs(way.Y) < 0.9f ? new Vec(0, 1, 0) : new Vec(1, 0, 0)), 1, 0, 0);

        // The turn, in degrees, that lays the third axis of a thing along way.
        static Vec Along(Vec way) => new Vec((float)(-Math.Asin(Math.Max(-1, Math.Min(1, way.Y))) * 180 / Math.PI), (float)(Math.Atan2(way.X, way.Z) * 180 / Math.PI), 0);

        static Vec Cone(Vec way, float half, ref Dice dice)
        {
            var cos = 1 - dice.Next() * (1 - (float)Math.Cos(half * Math.PI / 180));
            return Around(way, cos, ref dice);
        }

        static Vec Around(Vec way, float cos, ref Dice dice)
        {
            Vec a = Side(way), b = Cross(way, a);
            var sin = (float)Math.Sqrt(Math.Max(0, 1 - cos * cos)); var turn = dice.In(0, 2 * (float)Math.PI);
            return Plus(Plus(Times(way, cos), a, sin * (float)Math.Cos(turn)), b, sin * (float)Math.Sin(turn));
        }
    }
}
