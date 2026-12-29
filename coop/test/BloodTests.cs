// Offline tests of what flies off a body: docs\design\damage-and-death.md, "Blood", D10 and D13.
using System;
using System.Collections.Generic;
using System.Linq;
using Set = ShipCoop.Dials.Blood;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("blood")]
        static void BloodGroup()
        {
            Test("no blood at Reduced and at Off, but bits of suit at every level", BloodTests.Levels);
            Test("blood that is there goes at once when the player turns it off", BloodTests.TurnedOff);
            Test("ten events in a second stay within every limit, and the newest is seen", BloodTests.Limits);
            Test("soot and a grey puff take the place of the oldest red cloud", BloodTests.Clouds);
            Test("a limit that is turned down counts for what is there", BloodTests.TurnedDown);
            Test("in air a globule slows down, drifts, and leaves a stain", BloodTests.InAir);
            Test("without air it swells, freezes and bounces off", BloodTests.WithoutAir);
            Test("one event makes eight stains, and then they grow", BloodTests.Pools);
            Test("the oldest stain fades for a new one", BloodTests.OldestFades);
            Test("what a body is pressed against gets a stain, without air too", BloodTests.Pressed);
            Test("a wall throws off debris from 3 m/s and blood from 5 after a blast or a push, and later otherwise", BloodTests.Impacts);
            Test("twice as hard throws off about twice as much, and faster", BloodTests.Harder);
            Test("what a blow throws off comes from all along the body", BloodTests.AllAlong);
            Test("a wound bleeds the same however long the frames are", BloodTests.Bleeds);
            Test("the same seed gives the same on every PC", BloodTests.Seeds);
            Test("it leaves in the right direction, and with the body", BloodTests.Directions);
            Test("globules are mostly small, and stretched along their way at first", BloodTests.Drops);
            Test("everything is gone in the end", BloodTests.Ends);
            Test("broken numbers do no harm", BloodTests.Broken);
            Test("a step makes no garbage", BloodTests.NoGarbage);
        }
    }

    static class BloodTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static float Length(Vec a) => (float)Math.Sqrt(a.X * a.X + a.Y * a.Y + a.Z * a.Z);
        static Vec Less(Vec a, Vec b) => new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        static readonly Vec sHere = new Vec(0, 0, 0), sUp = new Vec(0, 1, 0), sAhead = new Vec(0, 0, 1);
        static readonly Spill[] sBlood = { Spill.Saw, Spill.Head, Spill.Limb, Spill.Crushed, Spill.Impact, Spill.Hole, Spill.Stump, Spill.Drip, Spill.Beat };
        static readonly Spill[] sBits = { Spill.Shreds, Spill.Glass, Spill.Embers, Spill.Torn };
        static readonly object sWall = new object();

        static Blood New(Gore level = Gore.Full) { Dials.List.Reset(); return new Blood { Level = level }; }
        static void Turn(Dial dial, float to) { var wrong = Dials.List.Turn(dial, to); if (wrong != null) throw new Exception(wrong); }
        static Grain[] In(Grain[] all) => all.Where(g => g.There).ToArray();
        static void Go(Blood b, float seconds, Meets meets = null, float frame = 0.016f) { for (float t = 0; t < seconds; t += frame) b.Step(frame, meets); }

        // A room of so many metres to each side.
        static Meets Room(float half) => (Vec from, Vec to, out Contact what) =>
        {
            what = default;
            float[] a = { from.X, from.Y, from.Z }, b = { to.X, to.Y, to.Z };
            for (var i = 0; i < 3; i++)
            {
                if (Math.Abs(b[i]) < half) continue;
                var side = Math.Sign(b[i]);
                var part = b[i] == a[i] ? 0 : Math.Max(0, Math.Min(1, (side * half - a[i]) / (b[i] - a[i])));
                float[] at = { a[0] + (b[0] - a[0]) * part, a[1] + (b[1] - a[1]) * part, a[2] + (b[2] - a[2]) * part }, n = { 0, 0, 0 };
                at[i] = side * half; n[i] = -side;
                what = new Contact { At = new Vec(at[0], at[1], at[2]), Normal = new Vec(n[0], n[1], n[2]), On = sWall };
                return true;
            }
            return false;
        };

        public static void Levels()
        {
            foreach (var level in new[] { Gore.Reduced, Gore.Off })
                foreach (var air in new[] { true, false })
                {
                    var b = New(level);
                    foreach (var what in sBlood.Concat(new[] { Spill.Processed })) Check(b.Make(what, sHere, sUp, 1, air, 1, meets: Room(0.1f)) == 0, what + " at " + level);
                    Go(b, 0.1f, Room(0.1f));
                    Check(b.Flying == 0 && b.Clouded == 0 && b.Stained == 0, "something red at " + level);
                    foreach (var what in sBits) Check(b.Make(what, sHere, sUp, 1, air, 1) > 0, what + " doesn't show at " + level);
                    b.Make(Spill.Vanish, sHere, sUp, 1, air, 1);
                    Check(b.FlyingBits > 0 && b.Clouds.Where(c => c.There).All(c => c.Is != Mist.Red) && b.Clouded == 2, "the soot and the puff at " + level + ": " + b.Clouded);
                }
            Check(new Blood().Level == Gore.Off, "before the setting has been read, blood shows");
            foreach (Spill what in Enum.GetValues(typeof(Spill))) New().Make(what, sHere, sUp, 1, true, 1);   // each has its numbers
        }

        public static void TurnedOff()
        {
            var b = New();
            foreach (var what in sBlood.Concat(sBits)) b.Make(what, sHere, sUp, 1, true, 3, meets: Room(0.5f));
            Go(b, 1, Room(0.5f));
            Check(b.Flying > 0 && b.Stained > 0 && b.FlyingBits > 0, "nothing to see");
            var bits = b.FlyingBits;
            b.Level = Gore.Reduced;
            Check(b.Flying == 0 && b.Stained == 0 && !b.Clouds.Any(c => c.There && c.Is == Mist.Red) && b.FlyingBits == bits, "blood is left, or the bits went too");
        }

        public static void Limits()
        {
            foreach (var air in new[] { true, false })
            {
                var b = New();
                var room = Room(0.6f);   // so close that they land before the next events take their place, and that the crushed are pressed against it
                uint seed = 0;
                int most = 0, stains = 0;
                for (var frame = 0; frame < 600; frame++)   // ten seconds
                {
                    if (frame % 6 == 0)
                    {
                        var before = In(b.Globules).Select(g => g.Number).DefaultIfEmpty(0).Max();
                        var what = seed % 2 == 0 ? Spill.Saw : Spill.Crushed;
                        var many = b.Make(what, sHere, sUp, 1, air, ++seed, meets: room);
                        Check(In(b.Globules).Count(g => g.Number > before) == many && many == 60, "the newest event isn't whole: " + many);
                        b.Make(Spill.Shreds, sHere, sUp, 1, air, seed);
                    }
                    b.Step(1 / 60f, room);
                    Check(b.Flying <= 240 && b.Stained <= 40 && b.Clouded <= 6 && b.FlyingBits <= 60, b.Flying + " globules, " + b.Stained + " stains, " + b.Clouded + " clouds, " + b.FlyingBits + " bits");
                    foreach (var one in b.Stains.Where(s => s.There && s.Fades < 0).GroupBy(s => s.Event)) Check(one.Count() <= 8, one.Count() + " stains of one event");
                    most = Math.Max(most, b.Flying); stains = Math.Max(stains, b.Stained);
                }
                Check(most > 200 && stains == 40, "the limits were never reached " + (air ? "in air: " : "without air: ") + most + " globules, " + stains + " stains");
            }
        }

        public static void Clouds()
        {
            var b = New();
            for (uint i = 0; i < 8; i++) { b.Make(Spill.Saw, sHere, sUp, 1, true, i); b.Step(0.05f, null); }
            Check(b.Clouded == 6, b.Clouded + " clouds");
            var oldest = b.Clouds.Where(c => c.There).OrderByDescending(c => c.Age).First();
            b.Make(Spill.Vanish, sHere, sUp, 1, true, 9);
            Check(b.Clouded == 6 && oldest.Is == Mist.Grey && oldest.Age == 0, "somebody vanishes, and it isn't seen");
            for (uint i = 0; i < 9; i++) b.Make(Spill.Vanish, sHere, sUp, 1, true, i);
            Check(b.Clouded == 6 && b.Clouds.Where(c => c.There).All(c => c.Is == Mist.Grey), "a puff takes the place of a puff");

            // Beside a reactor the light is white for 2.7 s. After that the soot has to be there still, thick enough to be seen, and near the place though the body flew at 8 m/s.
            b = New(); b.Make(Spill.Embers, sHere, sUp, 1, false, 5, new Vec(8, 0, 0)); for (var i = 0; i < 12; i++) b.Step(1 / 60f, null);
            var soot = b.Clouds.Single(c => c.There); Check(soot.Is == Mist.Soot && soot.All.All(p => p.Alpha > 0.8f), "the soot is there at once, or the body only blinks out");
            for (var i = 0; i < 150; i++) b.Step(1 / 60f, null);
            Check(soot.There && soot.All.All(p => p.Alpha > 0.25f && Math.Abs(p.At.X) < 3.5f && Math.Abs(p.At.Y) < 1.3f), "the soot after the white light"); Check(b.Bits.Count(g => g.There && Blood.Glow(g) > 0) == 6, "the bits still glow then");
            for (var i = 0; i < 270; i++) b.Step(1 / 60f, null);
            Check(b.Clouded == 0 && b.Bits.Count(g => g.There) == 6 && b.Bits.All(g => Blood.Glow(g) == 0), "after 7 s the soot is gone and the bits are out");
            b = New(); Check(b.Make(Spill.Embers, sHere, sUp, 0, false, 5) == 6 && b.Clouded == 0, "no soot for whoever looks out of it");
        }

        public static void TurnedDown()
        {
            var b = New();
            for (uint i = 0; i < 5; i++) { b.Make(Spill.Saw, sHere, sUp, 1, false, i); b.Make(Spill.Shreds, sHere, sUp, 1, false, i); }
            var newest = In(b.Globules).Max(g => g.Number);
            Turn(Set.Most, 30); Turn(Set.Bits, 10);
            b.Step(0.01f, null);
            Check(b.Flying == 30 && b.FlyingBits == 10 && In(b.Globules).Any(g => g.Number == newest), b.Flying + " and " + b.FlyingBits);
            foreach (var dial in new[] { Set.Most, Set.Bits, Set.Clouds, Set.Stains }) Turn(dial, dial.Least);
            foreach (var what in sBlood.Concat(sBits)) b.Make(what, sHere, sUp, 1, true, 3, meets: Room(0.5f));
            Go(b, 2, Room(0.5f));
            Check(b.Flying == 0 && b.FlyingBits == 0 && b.Stained == 0, "0 isn't none");
            foreach (var dial in new[] { Set.Most, Set.Bits, Set.Clouds, Set.Stains, Set.Much, Set.BitsEach, Set.BitsBlow }) Turn(dial, dial.Most);   // there has to be room for it
            for (uint i = 0; i < 30; i++) { b.Make(Spill.Saw, sHere, sUp, 1, true, i, meets: Room(0.5f)); b.Make(Spill.Shreds, sHere, sUp, 1, false, i); }
            Check(b.Flying == 600 && b.FlyingBits == 200 && b.Clouded == 20, "at the most: " + b.Flying + ", " + b.FlyingBits + ", " + b.Clouded);
            for (uint i = 0; i < 20; i++) { b.Make(Spill.Saw, sHere, sUp, 1, true, i); Go(b, 1, Room(0.5f)); }
            Check(b.Stained == 100, "at the most: " + b.Stained + " stains");
        }

        public static void InAir()
        {
            var b = New();
            b.Make(Spill.Limb, sHere, sUp, 1, true, 5);
            var first = In(b.Globules).Average(g => Length(g.Way));
            Go(b, 5);
            var then = In(b.Globules);
            Check(first > 0.5f && then.Length == 25 && then.All(g => Length(g.Way) < 0.1f && Length(g.Way) > 0.001f), "they don't slow down to a drift");
            Check(then.All(g => !g.Frozen && Math.Abs(Blood.Now(g) - g.Size) < 1e-6f), "they change their size");

            var with = New();
            with.Make(Spill.Limb, sHere, sUp, 1, true, 5, wind: new Vec(4, 0, 0));
            Go(with, 5);
            Check(In(with.Globules).All(g => Math.Abs(g.Way.X - 4) < 0.1f), "they don't go with the air");

            b = New();
            var landed = 0; b.Landed = s => landed++;
            b.Make(Spill.Limb, sHere, sUp, 1, true, 5);
            Go(b, 3, Room(0.3f));
            Check(b.Stained == 8 && landed == 8 && b.Flying < 5, b.Stained + " stains, " + landed + " told, " + b.Flying + " still fly");
            foreach (var s in b.Stains.Where(s => s.There))
            {
                Check(s.On == sWall && Math.Abs(Length(s.Normal) - 1) < 1e-4f && Math.Abs(Length(s.Along) - 1) < 1e-3f, "a stain without a wall");
                Check(Math.Abs(s.Normal.X * s.Along.X + s.Normal.Y * s.Along.Y + s.Normal.Z * s.Along.Z) < 1e-3f, "its long side isn't in the wall");
                Check(s.Size >= 0.02f && s.Size <= 0.5f && s.Stretch >= 1 && s.Stretch <= 2.5f && s.Look >= 0 && s.Look < 256, "size " + s.Size + ", stretched " + s.Stretch);
            }
        }

        public static void WithoutAir()
        {
            var b = New();
            b.Make(Spill.Limb, sHere, sUp, 1, false, 5);
            var before = In(b.Globules).ToDictionary(g => g.Number, g => Length(g.Way));
            Go(b, 0.48f);
            Check(In(b.Globules).All(g => !g.Frozen && Blood.Now(g) > g.Size * 1.2f), "they don't swell");
            Go(b, 1);
            Check(In(b.Globules).All(g => g.Frozen && Math.Abs(Blood.Now(g) - g.Size * 0.7f) < 1e-5f), "they don't freeze");
            Check(In(b.Globules).All(g => Math.Abs(Length(g.Way) - before[g.Number]) < 1e-4f), "nothing slows them down");
            Go(b, 4, Room(1));
            Check(b.Flying == 25 && b.Stained == 0, b.Flying + " left, and " + b.Stained + " stains");
            Check(In(b.Globules).All(g => Math.Abs(g.At.X) < 1.05f && Math.Abs(g.At.Y) < 1.3f && Math.Abs(g.At.Z) < 1.05f), "they fly through the wall");

            Blood air = New(), none = New();
            air.Make(Spill.Saw, sHere, sUp, 1, true, 1); none.Make(Spill.Saw, sHere, sUp, 1, false, 1);
            Go(air, 0.3f); Go(none, 0.3f);
            Check(none.Clouds.Max(c => c.All.Max(p => p.Alpha)) > 3 * air.Clouds.Max(c => c.All.Max(p => p.Alpha)), "the mist isn't stronger without air");
        }

        public static void Pools()
        {
            var b = New();
            var floor = Room(0.2f);
            for (var i = 0; i < 300; i++) { b.Make(Spill.Drip, sHere, sUp, 1, true, (uint)i, of: 77); Go(b, 0.2f, floor); }
            Go(b, 5, floor);
            var pools = b.Stains.Where(s => s.There).ToArray();
            Check(pools.Length == 8, pools.Length + " stains from one wound");
            Check(pools.Max(s => s.Size) > 0.12f && pools.All(s => s.Size <= 0.5f), "they don't grow: " + pools.Max(s => s.Size));
            b.Make(Spill.Limb, sHere, sUp, 1, true, 1); Go(b, 3, floor);
            Check(b.Stained == 16, "another event has its own: " + b.Stained);
        }

        public static void OldestFades()
        {
            var b = New();
            for (uint i = 0; i < 5; i++) { b.Make(Spill.Limb, sHere, sUp, 1, true, i); Go(b, 3, Room(0.3f)); }
            Check(b.Stained == 40, "five events: " + b.Stained);
            var oldest = b.Stains.Where(s => s.There).OrderBy(s => s.Number).First();
            b.Make(Spill.Impact, new Vec(0, 0.2f, 0), new Vec(0, -1, 0), 1, true, 9, meets: Room(0.3f));
            Check(b.Stained == 40 && oldest.There && oldest.Fades == 0, "the oldest doesn't fade");
            var now = oldest.Now; Go(b, 0.5f); Check(oldest.There && oldest.Now < now * 0.7f, "it doesn't shrink");
            Go(b, 0.7f); Check(!oldest.There, "it is still there");
        }

        public static void Pressed()
        {
            foreach (var air in new[] { true, false })
            {
                var b = New();
                b.Make(Spill.Impact, new Vec(0, -0.9f, 0), sUp, 1, air, 1, meets: Room(1));
                Check(b.Stained == 1 && b.Stains.Single(s => s.There).Normal.Y == 1 && b.Stains.Single(s => s.There).Size > 0.3f, "a hit on the floor, " + b.Stained + " stains");
                b = New();
                b.Make(Spill.Crushed, sHere, sUp, 1, air, 1, meets: Room(0.2f));
                Check(b.Stains.Where(s => s.There).Select(s => s.Normal.Y).OrderBy(y => y).SequenceEqual(new[] { -1f, 1f }), "between two parts, " + b.Stained + " stains");
                b = New();
                b.Make(Spill.Impact, sHere, sUp, 1, air, 1, meets: Room(5));
                Check(b.Stained == 0, "a stain on nothing");
            }
        }

        public static void Impacts()
        {
            // By the game, 8.5 m/s costs 7 health, 10 costs 12 and 15 costs 30 (D13). In Free Play nothing costs any
            Check(!Blood.TearsSuit(5.9f, 0, false) && !Blood.DrawsBlood(5.9f, 0, false), "a touch");
            Check(Blood.TearsSuit(6, 0, false) && !Blood.DrawsBlood(9.9f, 0, false) && Blood.TearsSuit(8.5f, 7, false) && !Blood.DrawsBlood(8.5f, 7, false), "bits only");
            Check(Blood.TearsSuit(10, 12, false) && Blood.DrawsBlood(10, 12, false) && Blood.DrawsBlood(10, 0, false), "both, and in Free Play too");
            Check(!Blood.TearsSuit(2.9f, 0, true) && Blood.TearsSuit(3, 0, true) && !Blood.DrawsBlood(4.9f, 0, true) && Blood.DrawsBlood(5, 0, true), "after a blast");
            Dials.List.Reset(); Check(Blood.Hard(2) == 0 && Blood.Hard(20) == 1 && Blood.Hard(60) == 1 && Blood.Hard(float.NaN) == 0, "how hard");
            Check(New().Make(Spill.Impact, sHere, sUp, 0, true, 1) == 3 && New().Make(Spill.Impact, sHere, sUp, 1, true, 1) == 45, "3 to 45 globules");
            Check(New().Make(Spill.Shreds, sHere, sUp, 0, true, 1) == 6 && New().Make(Spill.Shreds, sHere, sUp, 1, true, 1) == 12, "6 to 12 bits");
            var much = New(); Turn(Set.Much, 50); Check(much.Make(Spill.Saw, sHere, sUp, 1, true, 1) == 30, "half of all amounts");
            var few = New(); Turn(Set.BitsEach, 4); Turn(Set.BeatMuch, 3);
            Check(few.Make(Spill.Shreds, sHere, sUp, 0, true, 1) == 2 && few.Make(Spill.Shreds, sHere, sUp, 1, true, 1) == 4 && few.Make(Spill.Embers, sHere, sUp, 1, true, 1) == 6 && few.Make(Spill.Beat, sHere, sUp, 1, true, 1) == 3, "the dials for bits and beats");
        }

        public static void Harder()
        {
            var speeds = new[] { 5f, 10, 15, 20 }; New(); var hard = speeds.Select(Blood.Hard).ToArray();
            var bits = hard.Select(h => New().Make(Spill.Torn, sHere, sUp, h, true, 1)).ToArray(); Check(bits.SequenceEqual(new[] { 6, 16, 26, 36 }), "bits: " + string.Join(", ", bits));
            var drops = hard.Select(h => New().Make(Spill.Impact, sHere, sUp, h, true, 1)).ToArray(); Check(drops.SequenceEqual(new[] { 10, 22, 33, 45 }), "globules: " + string.Join(", ", drops));
            var fast = hard.Select(h => Enumerable.Range(1, 20).Average(i => { var b = New(); b.Make(Spill.Torn, sHere, sUp, h, true, (uint)i); return In(b.Bits).Average(g => Length(g.Way)); })).ToArray();
            for (var i = 1; i < 4; i++) Check(fast[i] > fast[i - 1] * 1.1f, "m/s: " + string.Join(", ", fast));
            Check(New().Make(Spill.Torn, sHere, sUp, 0, true, 1) == 1, "the softest one that tears it"); New(); Turn(Set.BitsBlow, 0); Check(new Blood { Level = Gore.Full }.Make(Spill.Torn, sHere, sUp, 1, true, 1) == 0, "0 isn't none");
            // One after another they stay within what can fly at one time.
            var many = New(); for (uint i = 0; i < 10; i++) many.Make(Spill.Torn, sHere, sUp, 1, true, i); Check(many.FlyingBits == 60, many.FlyingBits + " bits at one time");
        }

        public static void AllAlong()
        {
            Vec at = new Vec(0, 1.6f, 0.2f), down = new Vec(0, -1.2f, 0);
            foreach (var what in new[] { Spill.Torn, Spill.Impact })
            {
                var b = New(); b.Make(what, at, sAhead, 1, true, 4, down: down); var all = In(what == Spill.Torn ? b.Bits : b.Globules); float low = all.Min(g => g.From.Y), high = all.Max(g => g.From.Y), lowest = what == Spill.Torn ? 0.4f : 1;
                Check(high > 1.45f && high <= 1.6f && low < lowest + 0.2f && low >= lowest - 1e-4f, what + " from " + low + " to " + high + " m"); Check(all.All(g => Math.Abs(g.From.X) <= 0.181f && Math.Abs(g.From.Z - 0.2f) < 1e-4f && Length(Less(g.At, g.From)) < 0.03f), what + " doesn't come from the body");
                b = New(); b.Make(what, at, sAhead, 1, true, 4); Check(In(what == Spill.Torn ? b.Bits : b.Globules).All(g => Length(Less(g.From, at)) < 1e-4f), what + " from a place without a body");
            }
        }

        public static void Bleeds()
        {
            var b = New();
            foreach (var frame in new[] { 0.007f, 0.016f, 0.05f, 0.3f })
            {
                int drops = 0, late = 0, beats = 0; float t = 0;
                while (t < 60) { var n = b.Bleed(Spill.Hole, t, t + frame); if (t + frame <= 20) drops += n; else late += n; beats += b.Bleed(Spill.Stump, t, t + frame); t += frame; }
                Check(Math.Abs(drops - 40) <= 1 && Math.Abs(late - 20) <= 1 && Math.Abs(beats - 60) <= 1, "frames of " + frame + " s: " + drops + ", then " + late + " drops, " + beats + " beats");
            }
            Check(b.Bleed(Spill.Hole, 0, 15) <= 2 && b.Bleed(Spill.Stump, 0, 50) <= 1, "all of a long time at once");
            Check(b.Bleed(Spill.Hole, 5, 5) == 0 && b.Bleed(Spill.Hole, 5, 4) == 0 && b.Bleed(Spill.Hole, float.NaN, float.NaN) == 0 && b.Bleed(Spill.Hole, -5, -1) == 0, "no time has passed");
        }

        public static void Seeds()
        {
            Blood a = New(), b = New(), c = New();
            a.Make(Spill.Drip, sHere, sUp, 1, true, 99);   // what was there before changes nothing
            a.Clear();
            foreach (var one in new[] { a, b }) one.Make(Spill.Saw, sHere, sUp, 1, true, 12345);
            c.Make(Spill.Saw, sHere, sUp, 1, true, 12346);
            Func<Blood, string> all = x => string.Join(" ", In(x.Globules).OrderBy(g => g.Number).Select(g => g.Way.X.ToString("R") + "/" + g.Size.ToString("R")));
            Check(all(a) == all(b), "two PCs see something else"); Check(all(a) != all(c), "every wound looks the same");
            var sizes = In(b.Globules).Select(g => g.Size).ToArray();
            Check(sizes.Max() > 3 * sizes.Min() && sizes.Max() < 0.06f && sizes.Min() >= 0.005f, "sizes from " + sizes.Min() + " to " + sizes.Max());
        }

        public static void Drops()
        {
            var all = new List<Grain>();
            for (uint i = 0; i < 20; i++) { var one = New(); one.Make(Spill.Saw, sHere, sUp, 1, true, i); all.AddRange(In(one.Globules)); }
            float small = all.Count(g => g.Size < 0.015f) / (float)all.Count, large = all.Count(g => g.Size > 0.03f) / (float)all.Count;
            Check(small > 0.6f && small < 0.85f && large > 0.05f && large < 0.2f, small.ToString("P0") + " are small and " + large.ToString("P0") + " large");
            foreach (var g in all)
            {
                double up = g.Turn.X * Math.PI / 180, round = g.Turn.Y * Math.PI / 180, x = Math.Cos(up) * Math.Sin(round), y = -Math.Sin(up), z = Math.Cos(up) * Math.Cos(round);
                Check((x * g.Way.X + y * g.Way.Y + z * g.Way.Z) / Length(g.Way) > 0.999, "it doesn't lie along its way");
                Check(Blood.Longer(g) >= 1.3f && Blood.Longer(g) <= 2.2f, "it leaves " + Blood.Longer(g) + " times as long as wide");
            }
            Blood air = New(), none = New(); air.Make(Spill.Hole, sHere, sUp, 1, true, 1); none.Make(Spill.Hole, sHere, sUp, 1, false, 1); Go(air, 3); Go(none, 3);
            Check(In(air.Globules).All(g => Blood.Longer(g) > 1 && Blood.Longer(g) < 1.2f), "in air it stays a thread"); Check(In(none.Globules).All(g => Blood.Longer(g) > 1.1f), "without air it doesn't freeze as it is");
        }

        public static void Directions()
        {
            var b = New();
            var moving = new Vec(0, 0, 7);
            b.Make(Spill.Limb, sHere, sUp, 1, false, 3, moving);
            foreach (var g in In(b.Globules)) { var way = Less(g.Way, moving); Check(way.Y / Length(way) > Math.Cos(31 * Math.PI / 180), "a limb's isn't ahead"); }
            b = New();
            b.Make(Spill.Crushed, sHere, sAhead, 1, true, 3);
            var to = In(b.Globules).Select(g => g.Way).ToArray();
            Check(to.All(w => Math.Abs(w.Z) / Length(w) < 0.27f) && to.Any(w => w.X > 0.3f) && to.Any(w => w.X < -0.3f) && to.Any(w => w.Y > 0.3f) && to.Any(w => w.Y < -0.3f), "it doesn't go to all sides");
            b = New(); b.Make(Spill.Saw, sHere, sUp, 1, true, 3); var both = In(b.Globules);
            Check(both.Count(g => g.Way.Y > 0) == 30 && both.Count(g => g.Way.Y < 0) == 30, "a cut bleeds on one side");
            Check(both.All(g => Math.Abs(g.Way.Y) / Length(g.Way) < 0.6f && Math.Abs(Length(Less(g.At, sHere)) - 0.2f) < 0.01f), "a cut's blood stays inside the body");
            b = New(); b.Make(Spill.Impact, sHere, sHere, 1, true, 3); Check(In(b.Globules).All(g => Length(g.Way) > 0.1f), "without a direction it needs one of its own");
        }

        public static void Ends()
        {
            var b = New();
            foreach (var what in sBlood.Concat(sBits)) { b.Make(what, sHere, sUp, 1, true, 3); b.Make(what, sHere, sUp, 1, false, 3); }
            Go(b, 14); Check(b.Flying > 50, "they go too soon");
            Go(b, 12); Check(b.Flying == 0 && b.Clouded == 0, b.Flying + " after 26 s");
            Go(b, 14); Check(b.FlyingBits == 0, b.FlyingBits + " bits after 40 s");
            b.Make(Spill.Limb, sHere, sUp, 1, true, 5); b.Make(Spill.Shreds, sHere, sUp, 1, true, 5); Go(b, 1, Room(0.3f)); b.Clear();
            Check(b.Flying == 0 && b.FlyingBits == 0 && b.Stained == 0 && b.Clouded == 0, "the end of a ship");
        }

        public static void Broken()
        {
            var b = New();
            float no = float.NaN, far = float.PositiveInfinity;
            Check(b.Make(Spill.Saw, new Vec(no, 0, 0), sUp, 1, true, 1) == 0 && b.Make(Spill.Saw, new Vec(far, 0, 0), sUp, 1, true, 1) == 0, "it happens nowhere");
            b.Make(Spill.Saw, sHere, new Vec(no, no, no), no, false, 0, new Vec(no, 0, far), new Vec(0, no, 0));
            Go(b, 1, Room(1)); b.Step(no, Room(1)); b.Step(-1, null); b.Step(0, null); b.Step(50, null);
            foreach (var g in In(b.Globules)) Check(Vec.Sane(g.At.X) && Vec.Sane(g.At.Y) && Vec.Sane(g.At.Z), "it is nowhere now");
        }

        public static void NoGarbage()
        {
            var b = New();
            var room = Room(1);
            for (uint i = 0; i < 6; i++) { b.Make(Spill.Saw, sHere, sUp, 1, i % 2 == 0, i); b.Make(Spill.Shreds, sHere, sUp, 1, true, i); }
            Meets nothing = (Vec from, Vec to, out Contact what) => { what = default; return false; };
            b.Step(0.016f, nothing);
            var before = GC.CollectionCount(0);
            for (var i = 0; i < 20000; i++) b.Step(0.0001f, nothing);
            Check(GC.CollectionCount(0) - before <= 1, GC.CollectionCount(0) - before + " clean-ups in 20000 steps");
        }
    }
}
