// Tests what a cutter's beam goes through, without the game: straight beams, and the splitsaw's swing.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("struck")]
        static void StruckTests()
        {
            Test("a beam through a limb's middle counts, one along its edge doesn't", StruckBeam);
            Test("a swing meets everything in its way, and at the right moment", StruckSwing);
            Test("a swing misses what is behind, beside, too far or only grazed", StruckMiss);
            Test("where a beam first touches a shape, also when it only grazes it", StruckTouches);
            Test("nobody has a place where a beam goes through without a trace", StruckEverywhere);
            Test("where a beam goes in is on that side of the body, and about as far out as the suit", StruckEnters);
            Test("across the knees two legs come off, across the belly the body is in two", StruckBody);
            Test("a swing that kills somebody cuts them once, also when another body lies there and whenever theirs comes", StruckOnce);
            Test("a swing goes through each body once, and through the piece that it gets to first", StruckFirst);
        }

        static P3 Any(Random random) { return new P3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f); }

        static void StruckBeam()
        {
            P3 from = new P3(0, 0, 0), to = new P3(0, 0, 5), a = new P3(-0.2f, 0, 2), b = new P3(0.2f, 0, 2);
            Check(Struck.Beam(from, to, a, b, 0.1f, out var far), "through the middle"); Near(far, 0.4, 1e-4, "how far along");
            Check(Struck.Beam(from, to, a + P3.Up * 0.059f, b + P3.Up * 0.059f, 0.1f, out _) && !Struck.Beam(from, to, a + P3.Up * 0.061f, b + P3.Up * 0.061f, 0.1f, out _), "up to 60% of the way to its skin");
            Check(!Struck.Beam(from, new P3(0, 0, 1.9f), a, b, 0.1f, out _), "stopped before it"); Check(!Struck.Beam(from, to, new P3(0.3f, 0, 2), new P3(0.7f, 0, 2), 0.1f, out _), "past its end");
            Check(Struck.Beam(from, to, new P3(0.01f, 0, 1), new P3(0.01f, 0, 3), 0.1f, out _), "along it"); Check(Struck.Beam(from, to, new P3(0, 0.02f, 3), new P3(0, 0.02f, 3), 0.1f, out far), "a ball"); Near(far, 0.6, 1e-4, "how far to the ball");
            Check(Struck.Beam(from, from, new P3(0, 0.01f, 0), new P3(0, 0.02f, 0), 0.1f, out _), "a beam without a length, right in it");
            var random = new Random(5);
            for (var n = 0; n < 500; n++)
            {
                P3 p = Any(random) * 4, q = Any(random) * 4, c = Any(random) * 4, d = Any(random) * 4; var least = float.MaxValue; for (var i = 0; i <= 200; i++) for (var k = 0; k <= 200; k++) least = Math.Min(least, (P3.Mix(p, q, i / 200f) - P3.Mix(c, d, k / 200f)).Length);
                Check(Struck.Beam(p, q, c, d, (least + 1e-3f) / Struck.Middle, out _) && !Struck.Beam(p, q, c, d, Math.Max(0, least - 0.05f) / Struck.Middle, out _), "any two lines, " + least + " m apart, number " + n);
            }
        }

        static void StruckTouches()
        {
            P3 from = new P3(), way = P3.Ahead, a = new P3(-0.2f, 0, 2), b = new P3(0.2f, 0, 2); Func<P3, P3, float, float> far = (p, q, r) => Struck.Touches(from, way, p, q, r, out var there) ? there : -1;
            Near(far(a, b, 0.1f), 1.9, 1e-4, "across its middle, where its skin is"); Check(far(a + P3.Up * 0.099f, b + P3.Up * 0.099f, 0.1f) > 1.95f && far(a + P3.Up * 0.101f, b + P3.Up * 0.101f, 0.1f) < 0, "a graze counts, and beside it nothing does");
            Near(far(new P3(0, 0, 2), new P3(0, 0, 3), 0.1f), 1.9, 1e-4, "lengthways"); Near(far(new P3(0, 0, 3), new P3(0, 0, 2), 0.1f), 1.9, 1e-4, "and from the other end"); Near(far(new P3(0, 0, 2), new P3(0, 0, 2), 0.1f), 1.9, 1e-4, "a ball");
            Near(far(new P3(0, 0, -0.05f), new P3(0, 0, -1), 0.1f), 0, 0, "a beam that begins inside"); Check(far(new P3(0, 0, -0.2f), new P3(0, 0, -1), 0.1f) < 0 && far(new P3(-0.2f, 0, -2), new P3(0.2f, 0, -2), 0.1f) < 0, "what is behind it");
            // Any beam and any shape: at that place it is on the skin, and nowhere before that.
            var random = new Random(11); int hits = 0, inside = 0, misses = 0;
            for (var n = 0; n < 3000; n++)
            {
                P3 p = Any(random) * 4, q = p + Any(random) * (n % 10 == 0 ? 0 : 1), start = Any(random) * 6; var goes = Any(random).Unit; var thick = 0.05f + 0.3f * (float)random.NextDouble(); var ball = (q - p).Length == 0;
                if (n % 3 > 0) goes = (P3.Mix(p, q, (float)random.NextDouble()) - start + Any(random)).Unit;   // roughly at it: of beams that go anywhere, one in 300 meets it
                if (n % 7 == 0) goes = (ball ? P3.Up : q - p).Unit; if (n % 13 == 0) start = p + Any(random) * thick;   // along it, and from inside
                Func<float, double> off = t => (ball ? (start + goes * t - p).Length : Beside(start + goes * t, p, q)) - thick; var least = Enumerable.Range(0, 801).Min(i => off(i * 0.01f));
                if (!Struck.Touches(start, goes, p, q, thick, out var there)) { misses++; Check(least > -1e-3, "it goes through and isn't seen, number " + n + ": " + least); continue; }
                if (there == 0) { inside++; Check(off(0) <= 1e-4, "it doesn't begin inside, number " + n); continue; }
                hits++; Near(off(there), 0, 2e-3, "on the skin, number " + n); for (var i = 0; i < 100; i++) Check(off(there * i / 100) > -2e-3, "it was in there before, number " + n);
            }
            Check(hits > 100 && inside > 100 && misses > 100, hits + " hits, " + inside + " from inside and " + misses + " misses");
        }

        static void StruckSwing()
        {
            var random = new Random(6);
            for (var n = 0; n < 2000; n++)
            {
                P3 from = Any(random) * 6, one = Any(random).Unit * 10, other = (one.Unit + Any(random) * 1.2f).Unit * (6 + 4 * (float)random.NextDouble()); var sweep = new Sweep(from, from + one, from + other); if (P3.Cross(one.Unit, other.Unit).Length < 0.1f) continue;
                Near(P3.Dot(sweep.Normal, one), 0, 1e-4, "the cut lies along the beam"); Near(P3.Dot(sweep.Normal, other), 0, 1e-4, "at the end too");
                // Something thin across the cut, where the beam is at this moment.
                var part = 0.05f + 0.9f * (float)random.NextDouble(); var there = from + P3.Mix(one, other, part).Unit * (1 + 4 * (float)random.NextDouble()); var line = (sweep.Normal * (random.Next(2) * 2 - 1) + Any(random) * 0.6f).Unit;
                Check(sweep.Through(there - line * 0.07f, there + line * 0.21f, 0.055f, 10, out var when, out var at), "an arm across the cut, number " + n); Near(P3.Dot(at - from, sweep.Normal), 0, 1e-3, "on the cut");
                Check((at - there).Length < 0.08f && when <= part + 1e-3f, "where and when, number " + n + ": " + when + " instead of " + part); var beam = P3.Mix(one, other, when).Unit; Check((at - from).Across(beam).Length < 1e-2f, "the beam points there then, number " + n);
            }
        }

        static void StruckMiss()
        {
            var sweep = new Sweep(new P3(), new P3(-3, 0, 5), new P3(3, 0, 5)); P3 up = P3.Up * 0.2f, ahead = new P3(0, 0, 3);
            Check(sweep.Through(ahead - up, ahead + up, 0.1f, 10, out var when, out _), "straight ahead"); Near(when, 0.5, 1e-3, "half way");
            Check(!sweep.Through(-ahead - up, -ahead + up, 0.1f, 10, out _, out _), "behind"); Check(!sweep.Through(new P3(4, -0.2f, 3), new P3(4, 0.2f, 3), 0.1f, 10, out _, out _), "beside"); Check(!sweep.Through(ahead - up, ahead + up, 0.1f, 2.9f, out _, out _), "too far");
            Check(!sweep.Through(ahead + P3.Up * 0.07f, ahead + P3.Up * 0.3f, 0.1f, 10, out _, out _) && sweep.Through(ahead + P3.Up * 0.05f, ahead + P3.Up * 0.3f, 0.1f, 10, out _, out _), "grazed");
            Check(sweep.Through(new P3(-0.3f, 0.02f, 3), new P3(0.3f, 0.02f, 3), 0.1f, 10, out when, out _) && when < 0.45f, "lengthways, from its first end on: " + when); Check(sweep.Through(new P3(-9, 0, 3), new P3(-1, 0, 3), 0.1f, 10, out _, out _), "lengthways, and only partly in the way");
            var still = new Sweep(new P3(), new P3(0, 0, 5), new P3(0, 0, 5)); Check(!still.Through(ahead - up, ahead + up, 0.1f, 10, out _, out _), "a beam that doesn't swing cuts nothing");
        }

        // The whole way from a swing to the pieces, as Wounds.cs goes it, on a body that just stands there.
        static void StruckBody()
        {
            var body = Person(); var piece = new BodyPiece(body); var plan = new LimpPlan(body, piece); Func<LimpHull, P3, P3> world = (h, p) => body.SkinAt[plan.Bone[h.Limb]] + body.SkinTurned[plan.Bone[h.Limb]] * p;
            Func<float, LimpHull[]> across = height => { var from = new P3(0, height, 4); var sweep = new Sweep(from, new P3(-3, height, -2), new P3(3, height, -2)); return plan.Lines.Where(h => sweep.Through(world(h, h.From), world(h, h.To), h.Radius, 12, out _, out _)).ToArray(); };
            foreach (var h in plan.Lines) Check(Limbs.Of[h.Bone] == h.Limb, "the shape of " + Bones.Names[h.Bone] + " is on limb " + h.Limb);
            var knees = (body.SkinAt[Bones.LeftKnee].Y + body.SkinAt[Bones.LeftFoot].Y) / 2; var low = across(knees).GroupBy(h => h.Bone).Select(g => g.First()).ToArray(); Check(low.Length == 2 && low.All(h => h.Bone == Bones.LeftKnee || h.Bone == Bones.RightKnee), "both shins and nothing else: " + string.Join(", ", low.Select(h => Bones.Names[h.Bone])));
            foreach (var h in low)
            {
                int bone = h.Bone; var normal = body.SkinTurned[bone].Back * P3.Up; var reached = body.SkinTurned[bone].Back * (new P3(body.SkinAt[bone].X, knees, body.SkinAt[bone].Z) - body.SkinAt[bone]);
                Check(Wound.Across(body, Handed(), ref bone, reached, ref normal, out var away), "a limb"); var two = piece.Off(bone, normal, away); Check(two != null, "it comes off");
                var off = new LimpPlan(body, two[0]); var rest = new LimpPlan(body, two[1]); Near(off.Mass.Sum() + rest.Mass.Sum(), plan.Mass.Sum(), 0.6, "nothing is lost"); Check(off.Has == 1 << h.Limb && Limbs.Has(rest.Has, h.Limb), "a piece of the shin on either side");
                // What is still the same shape can stay in a hand.
                Check(plan.Hulls.Count(was => rest.Hulls.Any(now => now.Same(was))) >= plan.Hulls.Count - 2, "all other shapes are as they were");
            }
            var belly = across((body.SkinAt[Bones.Pelvis].Y + body.SkinAt[Bones.Spine2].Y) / 2); Check(belly.Any(h => h.Limb <= Limbs.Head), "the trunk");
        }

        // One swing from the eyes of somebody who stands 1.2 m in front of a player: up and down, from their belly on. It kills them at once, as Hitting.cs sees it, and their body comes a moment later, a little
        // beside where they stood, as they drift. An older body lies behind them. As in Wounds.cs, in frames of any length. The first of these bodies was cut twice, and a thin slice of it came off.
        static void StruckOnce()
        {
            var body = Person(); var plan = new LimpPlan(body, new BodyPiece(body)); var belly = (body.SkinAt[Bones.Pelvis].Y + body.SkinAt[Bones.Spine2].Y) / 2; var from = new P3(0, belly, 1.2f); var ahead = from - P3.Ahead * 10;
            var two = new[] { new Sweep(from, ahead, ahead + P3.Up * 6), new Sweep(from, ahead, ahead - P3.Up * 6) };
            Func<P3, float[]> whens = off => plan.Lines.SelectMany(h => two.Select(s => s.Through(Stands(body, plan, h, h.From) + off, Stands(body, plan, h, h.To) + off, h.Radius, 12, out var when, out _) ? when : 2)).Where(w => w <= 1).ToArray();
            string older = "the body that lay there", killed = "the one who was killed", limb = "a limb that came off"; var places = new Dictionary<string, P3> { { older, new P3(0.05f, 0.4f, -3) }, { killed, new P3(0.03f, 0, 0) }, { limb, new P3(-0.03f, 0, 0) } };
            var stood = whens(new P3()); Check(stood.Length > 3 && stood.Min() < 0.03f && stood.Max() > 0.5f, "the beam is on them at once, and for more than half of its way"); var twice = 0;
            foreach (var frames in new[] { 1, 3, 20, 90 }) foreach (var comes in new[] { 0.01f, 0.1f, 0.3f, 0.5f, 0.8f, 1, 2 })
            {
                var there = new List<string> { older }; var swing = new Swath<string>(there); var cuts = places.Keys.ToDictionary(k => k, k => 0); var news = new List<string>(); var what = frames + " frames, and the body comes after " + comes + " of the swing: ";
                for (var n = 1; n <= frames; n++)
                {
                    var part = (float)n / frames; if (part >= comes && there.Count == 1) { there.Add(killed); there.Add(limb); twice += whens(places[killed]).Count(w => w > swing.Done && w <= 1); }
                    foreach (var one in there) { var left = swing.Left(one, out var came); if (came) news.Add(one); if (left && swing.Meets(one, whens(places[one]), part) >= 0) cuts[one]++; }
                    Check(swing.Over(part) == (n == frames), what + "it is over at its end, and not before");
                }
                Check(cuts[older] == 1, what + older + " is cut " + cuts[older] + " times"); foreach (var one in new[] { killed, limb }) Check(cuts[one] == 0, what + one + " is cut once more"); Check(news.Count == there.Count - 1 && !news.Contains(older), what + "who came is said once each");
                // The next swing is another cut.
                if (there.Count == 1) continue; var next = new Swath<string>(there); foreach (var one in there) Check(next.Left(one, out var came) && !came && next.Meets(one, whens(places[one]), 1) >= 0, what + "the next swing cuts " + one);
            }
            Check(twice > 0, "the rest of the swing doesn't meet the new body at all, so this proves nothing");
        }

        static P3 Stands(Skeleton body, LimpPlan plan, LimpHull h, P3 p) { return body.SkinAt[plan.Bone[h.Limb]] + body.SkinTurned[plan.Bone[h.Limb]] * p; }

        static void StruckFirst()
        {
            string one = "in three pieces", other = "never there"; var swing = new Swath<string>(new[] { one }); var whens = new[] { 0.5f, 0.3f, 0.4f };
            Check(swing.Meets(one, whens, 0.2f) < 0 && !swing.Over(0.2f), "not yet"); Check(swing.Meets(one, new float[0], 1) < 0, "beside it"); Check(swing.Meets(other, whens, 1) < 0 && swing.Left(one, out _), "one that wasn't there");
            Check(swing.Meets(one, whens, 0.6f) == 1, "the first of those that it got to since then"); Check(!swing.Left(one, out _) && swing.Meets(one, whens, 1) < 0, "after that it is done with it, also with its other pieces");
            // Whatever the length of a frame, no shape falls between two of them.
            var random = new Random(9);
            for (var n = 0; n < 500; n++)
            {
                var when = n < 20 ? 0 : (float)random.NextDouble(); var still = new Swath<string>(new[] { one }); var met = 0; var part = 0f;
                do { part = Math.Min(1, part + 0.3f * (float)random.NextDouble()); if (still.Meets(one, new[] { when }, part) == 0) { met++; Check(when <= part, "not before the beam is there"); } } while (!still.Over(part));
                Check(met == 1, "a shape at " + when + " is met " + met + " times");
            }
        }

        // The shapes were made for touching, and there the thick ones cover the joint between them. Within 60% of a shape's radius they don't: a saw across the belly did nothing.
        static void StruckEverywhere()
        {
            var body = Person(); var plan = new LimpPlan(body, new BodyPiece(body)); var at = body.SkinAt; Func<LimpHull, P3, P3> world = (h, p) => at[plan.Bone[h.Limb]] + body.SkinTurned[plan.Bone[h.Limb]] * p;
            Func<Sweep, bool> cut = s => plan.Lines.Any(h => s.Through(world(h, h.From), world(h, h.To), h.Radius, 12, out _, out _));
            for (var y = at[Bones.LeftFoot].Y; y < at[Bones.Head].Y + 0.15f; y += 0.01f) { var from = new P3(0, y, 4); Check(cut(new Sweep(from, new P3(-3, y, -2), new P3(3, y, -2))), "a swing across at " + y.ToString("F2") + " m does nothing"); }
            for (var x = at[Bones.LeftHand].X; x < at[Bones.RightHand].X; x += 0.01f) { var from = new P3(x, 1, 4); Check(cut(new Sweep(from, new P3(x, -2, -2), new P3(x, 4, -2))), "a swing downwards at " + x.ToString("F2") + " m does nothing"); }
            // The stinger, at every place of every bone, from straight ahead.
            for (var b = 1; b < Bones.Count; b++)
            {
                if (Bones.IsFinger(b) || b == Bones.LeftToe || b == Bones.RightToe || b == Bones.LeftHip || b == Bones.RightHip || b == Bones.LeftCollar || b == Bones.RightCollar) continue;
                for (var t = 0f; t <= 1; t += 0.05f) { var p = P3.Mix(at[Bones.Up[b]], at[b], t); Check(plan.Lines.Any(h => Struck.Beam(p + P3.Ahead * 4, p - P3.Ahead * 4, world(h, h.From), world(h, h.To), h.Radius, out _)), "the stinger goes through " + t.ToString("F2") + " of the way to " + Bones.Names[b]); }
            }
        }

        static void StruckEnters()
        {
            var body = Person(); var plan = new LimpPlan(body, new BodyPiece(body)); var random = new Random(4); Func<float> any = () => (float)random.NextDouble() * 2 - 1; var sum = 0f; var count = 0;
            for (var b = 0; b < Bones.Count; b++)
            {
                if (Bones.IsFinger(b) || b == Bones.LeftToe || b == Bones.RightToe || b == Bones.LeftCollar || b == Bones.RightCollar) continue;
                for (var n = 0; n < 40; n++)
                {
                    var way = new P3(any(), any(), any()).Unit; if (way.Length < 0.5f) continue;
                    var at = Struck.Enters(body, plan, b, way * -3, way * 2); var before = -P3.Dot(at, way);
                    Check((at + way * before).Length < 0.01f, Bones.Names[b] + ": it isn't on the beam"); Check(before > 0.03f && before < 1, Bones.Names[b] + ": " + before.ToString("F2") + " m before the bone"); sum += before; count++;   // along a leg it is the whole leg
                }
            }
            Check(sum / count < 0.25f, "on average " + (sum / count).ToString("F2") + " m before the bone");
            var beside = Struck.Enters(body, plan, Bones.Head, new P3(3, 0, -3), P3.Ahead); Check((beside - new P3(3, 0, 0)).Length < 0.01f, "one beside all of it: where it is nearest, and not " + beside);
        }
    }
}
