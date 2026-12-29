// Offline tests of what blood looks like: the shapes that are made ahead of time, how the drops pull them along, and the stains.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("bloodlook")]
        static void BloodLookGroup()
        {
            Test("a spurt's shape is the same every time, faces outwards and hangs on drops that it has", BloodLookTests.Shapes);
            Test("without air a crust grows on it, and in air never", BloodLookTests.Freezes);
            Test("a thread is closed, faces outwards and ends in points", BloodLookTests.Threads);
            Test("each plan has ropes, threads, loose drops and spray", BloodLookTests.Mixed);
            Test("one wound after another gets another plan, and all of them come about as often", BloodLookTests.ByTurns);
            Test("the same stain looks the same on every PC, whatever bled there before", BloodLookTests.SameStains);
            Test("drops where the shape was made for them don't move it", BloodLookTests.Pulls);
            Test("a shape that its drops pull along gets longer, and nothing of it is torn out", BloodLookTests.Whole);
            Test("the drops fly the same whether or not there is a shape", BloodLookTests.SameFlight);
            Test("a spurt comes apart into drops and crumbs, and those go", BloodLookTests.ComesApart);
            Test("the oldest spurt makes room, and a limit is no trouble", BloodLookTests.TooMany);
            Test("a step with spurts makes no garbage", BloodLookTests.NoGarbage);
            Test("single drops have shapes that face outwards, few enough points, and never none", BloodLookTests.Drops);
            Test("each stain gets a picture within its cell, by how it came in", BloodLookTests.Pieces);
            Test("the stains' picture has blood in every cell, none on its edge, and as much of it from far away", BloodLookTests.Picture);
            Test("a stain ends at the edge of what it is on", BloodLookTests.Lies);
        }
    }

    static class BloodLookTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static readonly Vec sHere = new Vec(0, 0, 0), sUp = new Vec(0, 1, 0);
        static Blood New(bool made = true) { Dials.List.Reset(); return new Blood { Level = Gore.Full, Made = p => made }; }
        static void Go(Blood b, float seconds, Meets meets = null) { for (float t = 0; t < seconds; t += 0.016f) b.Step(0.016f, meets); }
        static bool Sane(P3 p) => Vec.Sane(p.X) && Vec.Sane(p.Y) && Vec.Sane(p.Z);

        // How much is inside of it. More than nothing: its faces look outwards.
        static float Inside(Shell s) { var sum = 0f; foreach (var tri in new[] { s.Wet, s.Dull }) for (var i = 0; i < tri.Length; i += 3) sum += P3.Dot(s.At[tri[i]], P3.Cross(s.At[tri[i + 1]], s.At[tri[i + 2]])) / 6; return sum; }

        static void Sound(Shell s, string what, int drops)
        {
            Check(s.At.Length > 0 && s.At.Length < 65536 && s.Out.Length == s.At.Length && s.Thick.Length == s.At.Length, what + ": " + s.At.Length + " points");
            Check(s.At.All(Sane) && s.Out.All(Sane) && s.Thick.All(t => t >= 0 && t <= 1), what + ": broken numbers"); Check(s.Wet.Concat(s.Dull).All(i => i >= 0 && i < s.At.Length) && s.Wet.Length % 3 == 0 && s.Dull.Length % 3 == 0, what + ": a face without its points");
            Check(Inside(s) > 0, what + " is inside out"); if (drops == 0) return;
            Check(s.On.Length == s.At.Length * 4 && s.Much.Length == s.On.Length && s.On.All(on => on <= drops), what + " hangs on a drop that there isn't");
            for (var i = 0; i < s.At.Length; i++) { var sum = s.Much[i * 4] + s.Much[i * 4 + 1] + s.Much[i * 4 + 2] + s.Much[i * 4 + 3]; Check(Math.Abs(sum - 1) < 1e-3f, what + ": a point is held " + sum + " times"); }
        }

        // Coarser than in the game: this is about the rules, and all of them in full take many seconds.
        const float Fine = 0.6f;

        public static void Shapes()
        {
            foreach (var flow in new[] { Flow.Jet, Flow.Fan, Flow.Beat }) for (var look = 0; look < Plan.Looks(flow); look++)
            {
                var plan = Plan.Of(flow, look); Check(plan.Many == Plan.Count(flow) && plan.Look == look && plan.Is == flow && plan.From.Select((f, i) => f < plan.Many && f != i).All(ok => ok), flow + " " + look);
                for (var i = 0; i < plan.Many; i++) { var on = i; var steps = 0; while (on >= 0 && steps++ <= plan.Many) on = plan.From[on]; Check(on < 0, "drops that hang on each other in a ring"); }
                foreach (var m in look == 0 ? Enumerable.Range(0, Spurts.Moments).ToArray() : new[] { 1 }) Sound(Spurts.Make(plan, m, Fine), flow + " " + look + " at " + m, plan.Many);
            }
            Shell a = Spurts.Make(Plan.Of(Flow.Beat, 1), 2, Fine), b = Spurts.Make(Plan.Of(Flow.Beat, 1), 2, Fine);
            Check(a.At.SequenceEqual(b.At) && a.Wet.SequenceEqual(b.Wet) && a.Much.SequenceEqual(b.Much), "made twice, it is two things");
            for (float age = 0; age < 2; age += 0.01f) foreach (var air in new[] { true, false }) { var m = Spurts.Moment(age, air); Check(m >= 0 && m < Spurts.Moments && m >= Spurts.Moment(age - 0.01f, air), "at " + age + " s, " + air + ": " + m); }
        }

        public static void Freezes()
        {
            var plan = Plan.Of(Flow.Jet, 0); Shell wet = Spurts.Make(plan, 3, Fine), crust = Spurts.Make(plan, Spurts.Crust, Fine);
            Check(wet.Dull.Length == 0 && wet.Wet.Length > 0, "it is frozen from the start"); var part = crust.Dull.Length / (float)(crust.Dull.Length + crust.Wet.Length); Check(part > 0.25f && part < 0.85f, "the crust covers " + part.ToString("P0"));
            var seen = new HashSet<int>(); var last = 0;
            for (float age = 0; age < Spurts.ApartFrozen; age += 0.005f) { var frost = Spurts.Frost(age, false); Check(frost >= last && (frost == 0 || Spurts.Moment(age, false) == Spurts.Crust), "at " + age + " s it is frozen by " + frost + ", with the shape of moment " + Spurts.Moment(age, false)); seen.Add(last = frost); Check(Spurts.Frost(age, true) == 0, "frozen in air"); }
            Check(seen.Count == 3, "steps of freezing: " + string.Join(", ", seen));
        }

        // The faces of a rope that gets thicker, thinner and turns a corner.
        public static void Threads()
        {
            var f = new Liquid(0.004f) { Warp = 0 }; var hold = new Hold(1, 0.25f, 2, 0.75f); f.Thread(6); const int many = 9;
            for (var i = 0; i < many; i++) { var a = i * 0.35f; f.Through(new P3((float)Math.Sin(a), 1 - (float)Math.Cos(a), i * 0.1f) * 0.1f, i == 0 || i == many - 1 ? 0 : 0.004f + 0.002f * (i % 2), hold); }
            var s = f.Surface(2); Sound(s, "a thread", 2); Check(s.At.Length == 2 + 6 * (many - 2) && s.Wet.Length == 3 * (2 * 6 + 2 * 6 * (many - 3)), s.At.Length + " points and " + s.Wet.Length / 3 + " faces");
            for (var i = 0; i < s.Wet.Length; i += 3) { P3 a = s.At[s.Wet[i]], n = P3.Cross(s.At[s.Wet[i + 1]] - a, s.At[s.Wet[i + 2]] - a); Check(P3.Dot(n, s.Out[s.Wet[i]] + s.Out[s.Wet[i + 1]] + s.Out[s.Wet[i + 2]]) > 0, "face " + i / 3 + " looks inwards"); }
            var edges = new Dictionary<(int, int), int>(); for (var i = 0; i < s.Wet.Length; i++) { int a = s.Wet[i], b = s.Wet[i % 3 == 2 ? i - 2 : i + 1]; edges.TryGetValue((a, b), out var n); edges[(a, b)] = n + 1; } Check(edges.All(e => e.Value == 1 && edges.ContainsKey((e.Key.Item2, e.Key.Item1))), "it has a hole");
            var bent = new Liquid(0.004f) { Warp = 0 }.Bent(new P3(0.1f, 0.2f, 0.3f)); Check((bent - new P3(0.1f, 0.2f, 0.3f)).Length < 1e-6f, "bent by nothing it is at " + bent);
        }

        // What the owner chose from the pictures (26 December 2026). All strands alike looked like twigs.
        public static void Mixed()
        {
            foreach (var flow in new[] { Flow.Jet, Flow.Fan, Flow.Beat }) for (var look = 0; look < Plan.Looks(flow); look++)
            {
                var p = Plan.Of(flow, look); var loose = p.Lasts.Count(l => l < 0.15f); var ropes = p.Girth.Count(g => g >= 0.75f); var threads = p.Girth.Where((g, i) => g < 0.56f && p.Lasts[i] > 0.3f).Count();
                Check(loose >= p.Many / 5 && ropes >= p.Many / 4 && threads >= p.Many / 6, flow + " " + look + ": " + loose + " loose, " + ropes + " ropes, " + threads + " threads"); Check(p.Spray.Length >= p.Many && p.Spray.All(c => c.On.A <= p.Many && c.On.B <= p.Many && c.On.C <= p.Many && Math.Abs(c.On.Ha + c.On.Hb + c.On.Hc - 1) < 1e-4f && c.Wide > 0.002f && c.Wide < 0.008f), flow + " " + look + ": spray");
                Check(p.Beaded.Length <= 130 && p.Broken.Length <= 170, flow + " " + look + ": " + p.Beaded.Length + " and " + p.Broken.Length + " crumbs");
            }
        }

        // With the seeds that wounds really have. They count in steps of 8, and a made-up seed such as 77 doesn't.
        public static void ByTurns()
        {
            var looks = Plan.Looks(Flow.Jet); var all = new int[looks]; int same = 0, many = 0; const int wounds = 40;
            for (var player = 0; player < 4; player++)
            {
                var last = -1;
                for (var n = 1; n <= wounds; n++) { var look = Plan.Of(Flow.Jet, new OpenWound { Player = player, Number = n }.Seed).Look; all[look]++; if (last >= 0) { many++; if (look == last) same++; } last = look; }
            }
            Check(same <= many / 10, same + " of " + many + " wounds look like the one before"); Check(all.Min() >= 4 * wounds / looks * 3 / 4, "how often each plan comes: " + string.Join(", ", all));
        }

        public static void SameStains()
        {
            Meets floor = (Vec from, Vec to, out Contact what) => { what = new Contact { At = new Vec(to.X, 0.3f, to.Z), Normal = new Vec(0, -1, 0), On = sFloor }; return to.Y > 0.3f; };
            Blood one = New(), other = New(); other.Make(Spill.Drip, new Vec(0, -9, 0), new Vec(0, -1, 0), 1, true, 3); foreach (var b in new[] { one, other }) { b.Make(Spill.Limb, sHere, sUp, 1, true, new OpenWound { Player = 1, Number = 2 }.Seed); Go(b, 0.5f, floor); }
            // Their sizes differ by less than a hundredth: slow drops look for a wall by turns, and whose turn it is goes by their place in the list (Blood.Fly).
            Stain[] Seen(Blood b) => b.Stains.Where(s => s.There).OrderBy(s => s.At.X).ToArray(); Stain[] here = Seen(one), there = Seen(other); Check(here.Length > 3 && here.Length == there.Length, here.Length + " stains here, and there " + there.Length);
            for (var i = 0; i < here.Length; i++) Check(here[i].Look == there[i].Look && Math.Abs(here[i].Size / there[i].Size - 1) < 0.02f, "stain " + i + ": picture " + here[i].Look + ", " + here[i].Size + " m, and there " + there[i].Look + ", " + there[i].Size + " m");
        }

        public static void Pulls()
        {
            var plan = Plan.Of(Flow.Jet, 1); var s = new Spurt { Of = plan, Many = plan.Many, X = new Vec(0, 0, -1), Y = new Vec(0, 1, 0), Z = new Vec(1, 0, 0), At = new Vec(3, -2, 5) }; P3[] places = Spurts.Places(plan, 4), by = new P3[Plan.Most + 1]; var size = new float[Plan.Most + 1];
            void Set() { for (var i = 0; i < plan.Many; i++) { var o = s.Out(places[i + 1]); s.Drops[i] = new Vec(s.At.X + o.X, s.At.Y + o.Y, s.At.Z + o.Z); } }
            Set(); s.Pull(places, by, size); Check(by.All(p => p.Length < 1e-5f) && size.Take(plan.Many + 1).All(v => v == 1), "it moves by " + by.Max(p => p.Length));
            var old = s.Drops[4]; s.Drops[4] = new Vec(old.X, old.Y + 0.1f, old.Z); s.Pull(places, by, size); Check((by[5] - new P3(0, 0.1f, 0)).Length < 1e-5f && by.Where((p, i) => i != 5).All(p => p.Length < 1e-5f), "one drop moves " + by[5]);
            // One that has landed shrinks into its place, and those that there are none of into the one that they would hang on.
            Set(); s.Gone[4] = 1; s.Pull(places, by, size); Check(size[5] == 0 && (by[5] - places[5]).Length < 1e-5f, "a drop that has landed"); s.Gone[4] = 0;
            s.Many = 3; s.Pull(places, by, size); for (var i = 3; i < plan.Many; i++) { var on = i; while (on >= 3) on = plan.From[on]; Check(size[i + 1] == 0 && (by[i + 1] - (on < 0 ? new P3() : places[on + 1])).Length < 1e-5f, "a part of a plan, drop " + i); }
        }

        // Neighbours on the surface have to hang on nearly the same. A point that hangs on something else makes a strip from here to there.
        public static void Whole()
        {
            P3[] by = new P3[Plan.Most + 1]; var size = new float[Plan.Most + 1];
            foreach (var (what, air, age) in new[] { (Spill.Limb, false, 0.12f), (Spill.Hole, true, 0.12f), (Spill.Saw, true, 0.12f), (Spill.Crushed, false, 0.28f), (Spill.Head, true, 0.28f), (Spill.Limb, true, 0.40f) })
            {
                var b = New(); b.Make(what, sHere, sUp, 1, air, 77); Go(b, age);
                foreach (var one in b.Spurts.Where(s => s.There).Take(2))
                {
                    var moment = Spurts.Moment(one.Age, one.Air); var s = Spurts.Make(one.Of, moment); one.Pull(Spurts.Places(one.Of, moment), by, size); var at = new P3[s.At.Length]; float made = 0, most = 0;
                    for (var i = 0; i < at.Length; i++) for (var e = i * 4; e < i * 4 + 4; e++) at[i] += (s.At[i] * size[s.On[e]] + by[s.On[e]]) * s.Much[e];
                    for (var t = 0; t < s.Wet.Length; t++) { int i = s.Wet[t], j = s.Wet[t % 3 == 2 ? t - 2 : t + 1]; made = Math.Max(made, (s.At[i] - s.At[j]).Length); most = Math.Max(most, (at[i] - at[j]).Length); }
                    Check(made < 0.028f && most < 0.035f, what + " after " + age + " s, " + one.Of.Is + " " + one.Of.Look + ": two neighbours are " + most + " m apart, and were made with " + made);
                }
            }
        }

        public static void SameFlight()
        {
            foreach (var what in new[] { Spill.Saw, Spill.Head, Spill.Limb, Spill.Crushed, Spill.Hole, Spill.Stump, Spill.Beat }) foreach (var air in new[] { true, false })
            {
                Blood with = New(), without = New(false); foreach (var b in new[] { with, without }) { b.Make(what, sHere, sUp, 1, air, 77, new Vec(1, 0, 0)); Go(b, 0.3f); }
                Check(with.Spurts.Any(s => s.There) && !without.Spurts.Any(s => s.There), what + ": spurts"); Check(with.Globules.Where(g => g.There).All(g => with.Held(g)) && !without.Globules.Any(g => g.There && without.Held(g)), what + ": which drops hang together");
                Check(with.Spurts.Where(s => s.There).All(s => s.Way.X == 1), what + ": the wound's end stays behind the body");
                Go(with, 1.7f); Go(without, 1.7f);
                for (var i = 0; i < with.Globules.Length; i++) { Grain a = with.Globules[i], b = without.Globules[i]; Check(a.At.X == b.At.X && a.At.Y == b.At.Y && a.At.Z == b.At.Z && a.Size == b.Size && a.Life == b.Life, what + ": drop " + i + " flies elsewhere"); }
            }
        }

        public static void ComesApart()
        {
            foreach (var air in new[] { true, false })
            {
                var b = New(); b.Make(Spill.Limb, sHere, sUp, 1, air, 5); Go(b, (air ? Spurts.Apart : Spurts.ApartFrozen) - 0.04f); Check(b.Spurts.Count(s => s.There) == 1 && !b.Crumbs.Any(g => g.There), "too soon");
                Go(b, 0.06f); var crumbs = b.Crumbs.Where(g => g.There).ToArray(); Check(!b.Spurts.Any(s => s.There) && b.Flying == 25 && !b.Globules.Any(g => g.There && b.Held(g)) && crumbs.Length > 5, crumbs.Length + " crumbs " + (air ? "in air" : "without"));
                Check(crumbs.All(g => g.Size > 0 && g.Size < 0.06f && g.Long >= -0.95f && Math.Abs(g.At.X) < 2 && Math.Abs(g.At.Y) < 2), "a crumb of " + crumbs.Max(g => g.Size) + " m");
                foreach (var g in crumbs) { var form = Blood.ShapeOf(g, out var size, out _); Check(size.X > 0 && size.Y > 0 && size.Z > 0 && (form == BloodForm.Small) == air, form + " of " + size.X + ", " + size.Y + ", " + size.Z); }
                Go(b, 2.6f); Check(!b.Crumbs.Any(g => g.There), "crumbs that never go");
            }
            // What lands leaves the others.
            var wall = New(); Meets floor = (Vec from, Vec to, out Contact what) => { what = new Contact { At = new Vec(to.X, 0.15f, to.Z), Normal = new Vec(0, -1, 0), On = sFloor }; return to.Y > 0.15f; };
            wall.Make(Spill.Limb, sHere, sUp, 1, true, 5); Go(wall, 0.4f, floor); var one = wall.Spurts.First(s => s.There); Check(one.Gone.Count(g => g > 0) > 3, "nothing landed");
            for (var i = 0; i < one.Many; i++) Check(one.Gone[i] > 0 ? one.Drops[i].Y == 0.15f : one.Drops[i].Y < 0.15f + 0.05f, "drop " + i + (one.Gone[i] > 0 ? " landed at " : " is at ") + one.Drops[i].Y);   // slow ones look only in every fourth step
        }
        static readonly object sFloor = new object();

        public static void TooMany()
        {
            // Three bodies cut in two at once are 18 spurts of 10 drops, all of the same age. The last 12 stay.
            var once = New(); for (uint i = 0; i < 3; i++) once.Make(Spill.Saw, sHere, sUp, 1, true, i); var from = once.Spurts.Where(s => s.There).Select(s => s.First).OrderBy(n => n).ToArray(); Check(from.Length == Blood.RoomForSpurts && from[0] == 61 && from[from.Length - 1] == 171, "of 18 spurts at once these stay: " + string.Join(", ", from));
            var b = New(); foreach (var dial in new[] { Dials.Blood.Most, Dials.Blood.Much }) Dials.List.Turn(dial, dial.Most);
            for (uint i = 0; i < 12; i++) { b.Make(Spill.Saw, sHere, sUp, 1, i % 2 == 0, i); Go(b, 0.1f); Check(b.Flying <= 600 && b.Spurts.Count(s => s.There) <= Blood.RoomForSpurts, "too many"); }
            foreach (var g in b.Globules.Where(g => g.There && b.Held(g))) { var s = b.Spurts[g.Spurt - 1]; Check(s.Drops[g.Nth].X == g.At.X && s.Drops[g.Nth].Y == g.At.Y, "a spurt has the drops of another one"); }
            Dials.List.Turn(Dials.Blood.Most, 30); Go(b, 0.2f); Check(b.Flying == 30, b.Flying + " drops"); Go(b, 4); Check(!b.Spurts.Any(s => s.There) && !b.Crumbs.Any(g => g.There), "something stays");
            b.Make(Spill.Limb, sHere, sUp, 1, true, 5); b.Step(0.1f, null); b.Level = Gore.Reduced; Check(!b.Spurts.Any(s => s.There), "a spurt at Reduced"); Dials.List.Reset();
        }

        public static void NoGarbage()
        {
            var b = New(); for (uint i = 0; i < 2; i++) b.Make(Spill.Saw, sHere, sUp, 1, i == 0, i); P3[] by = new P3[Plan.Most + 1]; var size = new float[Plan.Most + 1]; var places = b.Spurts.Select(s => s.There ? Spurts.Places(s.Of, 1) : null).ToArray();
            b.Step(0.001f, null); var before = GC.CollectionCount(0);
            for (var i = 0; i < 20000; i++) { b.Step(0.00001f, null); for (var n = 0; n < places.Length; n++) if (b.Spurts[n].There) b.Spurts[n].Pull(places[n], by, size); for (var n = 0; n < b.Globules.Length; n++) if (b.Globules[n].There) Blood.Shape(b.Globules[n], out _, out _); }
            Check(GC.CollectionCount(0) - before <= 1 && b.Spurts.Any(s => s.There), GC.CollectionCount(0) - before + " clean-ups in 20000 steps");
        }

        public static void Drops()
        {
            foreach (BloodForm form in Enum.GetValues(typeof(BloodForm)))
            {
                var all = BloodShapes.Of(form); Check(all.Length > 0 && all.Length <= BloodShapes.Each, form + ": " + all.Length); var n = 0;
                foreach (var s in all) { Sound(s, form + " " + n++, 0); var wide = s.At.Max(p => p.Length); Check(wide > 0.3f && wide < 2.4f && s.At.Length <= (form == BloodForm.Ice ? 360 : 120), form + " is " + wide + " wide and has " + s.At.Length + " points"); }
            }
            foreach (var air in new[] { true, false })
            {
                var b = New(false); b.Make(Spill.Impact, sHere, sUp, 1, air, 5); var seen = new HashSet<BloodForm>();
                for (var t = 0; t < 1400; t++) { b.Step(0.016f, null); foreach (var g in b.Globules) if (g.There) { var form = Blood.Shape(g, out var size, out _); seen.Add(form); var most = g.Size * 3.5f; Check((g.Age >= g.Life || size.X > 0 && size.Y > 0 && size.Z > 0) && size.X < most && size.Y < most && size.Z < most, form + " of " + size.X + ", " + size.Y + ", " + size.Z + " from " + g.Size); } }
                Check(seen.Contains(air ? BloodForm.Lump : BloodForm.Ice) && seen.Contains(BloodForm.Tail) && seen.Contains(BloodForm.Small) && seen.Contains(BloodForm.Hail) == !air, string.Join(", ", seen));
            }
        }

        public static void Pieces()
        {
            var seen = new HashSet<string>();
            foreach (var size in new[] { 0.02f, 0.1f, 0.2f, 0.5f }) foreach (var stretch in new[] { 1, 1.5f, 2.5f }) for (var look = 0; look < 256; look++)
            {
                var p = Splats.Of(size, stretch, look); Check(p.U >= 0 && p.V >= 0 && p.U + p.Size <= 1 && p.V + p.Size * 2 <= 1 && p.Half > size * 0.5f && p.Half < 0.8f && (p.Turn == 0 || stretch < 1.3f), "a picture at " + p.U + ", " + p.V); seen.Add(p.U + " " + p.V + " " + p.Size);
            }
            Check(seen.Count == 5 + 12, seen.Count + " pictures are used"); Check(Splats.Dry(0) == 0 && Splats.Dry(1e6f) == Splats.Steps - 1 && Splats.Dry(-1) == 0, "how dry it is");
        }

        public static void Picture()
        {
            var plain = Splats.Paint(); var used = new HashSet<string>();
            foreach (var size in new[] { 0.1f, 0.2f }) foreach (var stretch in new[] { 1, 1.5f, 2.5f }) for (var look = 0; look < 32; look++)
            {
                var p = Splats.Of(size, stretch, look); if (!used.Add(p.U + " " + p.V)) continue; int i0 = (int)(p.U * Splats.Wide), j0 = (int)(p.V * Splats.High), wide = (int)(p.Size * Splats.Wide), all = 0, edge = 0;
                for (var j = 0; j < wide; j++) for (var i = 0; i < wide; i++) { if (plain.Color[((j0 + j) * Splats.Wide + i0 + i) * 4 + 3] < 128) continue; all++; if (i == 0 || j == 0 || i == wide - 1 || j == wide - 1) edge++; }
                var part = all / (float)(wide * wide); Check(part > 0.03f && part < 0.45f && edge == 0, "size " + size + ", stretched " + stretch + ", " + look + ": " + part.ToString("P1") + " of it is blood, and " + edge + " points on its edge");
            }
            var packed = Splats.Packed(); var blocks = 0; for (int w = Splats.Wide, h = Splats.High; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2)) { blocks += Math.Max(1, w / 4) * Math.Max(1, h / 4); if (w == 1 && h == 1) break; } Check(packed.Color.Length == blocks * 16 && packed.Bumps.Length == blocks * 16, packed.Color.Length + " bytes for " + blocks + " blocks");
            // Unpacked again: how much of it is blood in the first and in the fourth copy, and how far the reds are off.
            var share = new float[5]; var from = 0; long off = 0; var reds = 0;
            for (var copy = 0; copy < share.Length; copy++)
            {
                int w = Splats.Wide >> copy, h = Splats.High >> copy, there = 0;
                for (var j = 0; j < h; j += 4) for (var i = 0; i < w; i += 4, from += 16) for (var n = 0; n < 16; n++)
                {
                    Unpack(packed.Color, from, n, out var red, out var much); if (much < 128) continue; there++; if (copy == 0) { off += Math.Abs(red - plain.Color[((j + n / 4) * w + i + n % 4) * 4]); reds++; }
                }
                share[copy] = there / (float)(w * h);
            }
            Check(off / (float)reds < 6, "the reds are off by " + off / (float)reds); for (var c = 1; c < 5; c++) Check(Math.Abs(share[c] / share[0] - 1) < 0.12f, "blood in the copies: " + string.Join(", ", share.Select(s => s.ToString("P1"))));
        }

        static void Unpack(byte[] all, int at, int n, out int red, out int much)
        {
            ulong bits = 0; for (var k = 0; k < 6; k++) bits |= (ulong)all[at + 2 + k] << (8 * k); int a = all[at], b = all[at + 1], w = (int)(bits >> (3 * n) & 7); much = w == 0 ? a : w == 1 ? b : a > b ? ((8 - w) * a + (w - 1) * b) / 7 : w == 6 ? 0 : w == 7 ? 255 : ((6 - w) * a + (w - 1) * b) / 5;
            int c = all[at + 8] | all[at + 9] << 8, d = all[at + 10] | all[at + 11] << 8, r = (c >> 11) * 255 / 31, s = (d >> 11) * 255 / 31, v = all[at + 12 + n / 4] >> (2 * (n % 4)) & 3; red = v == 0 ? r : v == 1 ? s : v == 2 ? (2 * r + s) / 3 : (r + 2 * s) / 3;
        }

        public static void Lies()
        {
            var sheet = new StainSheet(); int looks = 0;
            StainSheet.Touch flat = (float x, float z, out float high, out P3 outward) => { high = 0; outward = P3.Up; looks++; return true; }, edge = (float x, float z, out float high, out P3 outward) => { high = 0; outward = P3.Up; looks++; return x < 0.05f; },
                pipe = (float x, float z, out float high, out P3 outward) => { high = 0; outward = P3.Up; if (Math.Abs(x) >= 0.1f) return false; high = (float)Math.Sqrt(0.01f - x * x) - 0.1f; outward = new P3(x * 10, (high + 0.1f) * 10, 0); return true; }, none = (float x, float z, out float high, out P3 outward) => { high = 0; outward = P3.Up; return false; };
            float Area() { var sum = 0f; for (var i = 0; i < sheet.Corners; i += 3) { P3 a = sheet.At[sheet.Tri[i]], n = P3.Cross(sheet.At[sheet.Tri[i + 1]] - a, sheet.At[sheet.Tri[i + 2]] - a); Check(n.Y > 0, "a face looks into the wall"); sum += n.Length / 2; } return sum; }
            void Fits(float half) { for (var i = 0; i < sheet.Points; i++) Check(Math.Abs(sheet.U[i] - 0.5f - sheet.At[i].X / half / 2) < 1e-4f && Math.Abs(sheet.V[i] - 0.5f - sheet.At[i].Z / half / 2) < 1e-4f, "the picture is bent"); }
            foreach (var half in new[] { 0.03f, 0.2f }) { looks = 0; sheet.Lay(half, flat); Check(Math.Abs(Area() - 4 * half * half) < 1e-5f && looks == sheet.Points, "on a wall: " + Area() + " with " + looks + " looks"); Fits(half); }
            looks = 0; sheet.Lay(0.2f, edge); var width = sheet.At.Take(sheet.Points).Max(p => p.X); Check(width < 0.05f && width > 0.035f && Math.Abs(Area() - 0.4f * (0.2f + width)) < 0.002f && looks < 90, "beside an edge: up to " + width + " m, " + Area() + " with " + looks + " looks"); Fits(0.2f);
            sheet.Lay(0.2f, pipe); Check(sheet.At.Take(sheet.Points).All(p => Math.Abs(p.X) < 0.1f && Math.Abs(p.X * p.X + (p.Y + 0.1f) * (p.Y + 0.1f) - 0.01f) < 1e-5f), "it isn't on the pipe"); Area(); Fits(0.2f);
            sheet.Lay(0.2f, none); Check(sheet.Corners == 0, "a stain on nothing");
        }
    }
}
