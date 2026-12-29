// What a limp body becomes after some deaths (src\Core\Body\Pressed.cs, FrostPaint.cs and Limbs.Bend.Broken): the part of it that needs no game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("become")]
        static void BecomeTests()
        {
            Test("a broken joint bends further than a joint can", BecomeBroken);
            Test("flat: one limb with all the weight and every bone, as thin as it may be", BecomeOneLimb);
            Test("flat: whatever was touched lies in its box", BecomeBoxes);
            Test("flat: a beam from above meets it", BecomeMet);
            Test("flat only where it was hit: the trunk is thin, and head, hands and feet are as before", BecomeDent);
            Test("flat: the suit goes where its points are pressed, and is lit like that", BecomeSuit);
            Test("the frost goes on over the edges of its picture", BecomeFrost);
        }

        static void BecomeBroken()
        {
            for (var i = 1; i < Limbs.Count; i++)
            {
                Limbs.Bend was = Limbs.Bends[i], now = was.Broken; var more = (was.High - was.Low) / 2;
                Near(now.High, Math.Min(177, was.High + more), 1e-3, "limb " + i + ", one way"); Near(now.Low, Math.Max(-177, was.Low - more), 1e-3, "limb " + i + ", the other way");
                Check(now.Side >= was.Side * 1.5f && now.Twist >= was.Twist * 1.5f && now.Side <= 177 && now.Twist <= 177 && now.Stiff == was.Stiff, "limb " + i + ": to the side " + now.Side + ", about itself " + now.Twist);
            }
            Check(Limbs.Bends[Limbs.LeftForearm].Broken.High > 60, "an elbow bends " + Limbs.Bends[Limbs.LeftForearm].Broken.High + " degrees the wrong way");
        }

        // Whole and in pieces, in some poses, pressed from some sides.
        static IEnumerable<(Pressed Flat, BodyPiece Piece, Fate Fate, string What)> BecomeCases()
        {
            var body = Person(); var arm = new BodyPiece(body).Off(Bones.LeftElbow, body.SkinTurned[Bones.LeftElbow].Back * Wound.Axis(body, Bones.LeftElbow, out var length), length / 2);
            foreach (var (piece, name) in new[] { (new BodyPiece(body), "whole"), (arm[0], "half a forearm"), (arm[1], "the rest") })
                foreach (var (pose, stands) in new[] { (body.Standing, "standing"), (Hanging(), "hanging"), (Bending(), "bent") })
                    foreach (var way in new[] { P3.Ahead, P3.Right, P3.Up * -1, new P3(0.4f, -0.3f, 0.8f) })
                        foreach (var share in new[] { 0.33f, 0.02f, 1 }) { var fate = new Fate(flat: share, press: way); yield return (new Pressed(body, piece, pose, fate, 0), piece, fate, name + ", " + stands + ", along " + way + " to " + share); }
            // Flat only around the middle of the trunk.
            foreach (var (piece, name) in new[] { (new BodyPiece(body), "whole"), (arm[0], "half a forearm") })
                foreach (var (pose, stands) in new[] { (body.Standing, "standing"), (Bending(), "bent") })
                    foreach (var way in new[] { P3.Ahead, new P3(0.4f, -0.3f, 0.8f) }) { var fate = new Fate(flat: 0.33f, press: way); yield return (new Pressed(body, piece, pose, fate, 0.25f), piece, fate, name + ", " + stands + ", dented along " + way); }
        }

        static void BecomeDent()
        {
            var body = Person(); var fate = new Fate(flat: 0.33f, press: P3.Ahead); Pressed all = new Pressed(body, new BodyPiece(body), body.Standing, fate, 0), dent = new Pressed(body, new BodyPiece(body), body.Standing, fate, 0.25f);
            foreach (var bone in new[] { Bones.Head, Bones.LeftHand, Bones.RightHand, Bones.LeftFoot, Bones.RightFoot }) foreach (var side in new[] { 0.05f, -0.05f }) { var at = dent.Stood.At(bone) + P3.Ahead * side; Close(dent.At(at), at, 1e-4, Bones.Names[bone] + " has moved"); }
            var trunk = dent.Stood.At(Bones.Spine1); foreach (var up in new[] { 0, 0.1f }) { P3 a = trunk + new P3(0, up, 0.1f), b = trunk + new P3(0, up, -0.1f); Near((dent.At(a) - dent.At(b)).Length, 0.2 * dent.Share, 1e-4, "the trunk"); Near((all.At(a) - all.At(b)).Length, 0.2 * all.Share, 1e-4, "all of it: the trunk"); }
            // From the middle outwards it only gets thicker, and nowhere in a step.
            var was = 0f; for (var off = 0f; off < 0.6f; off += 0.005f) { var thick = (dent.At(trunk + new P3(off, 0, 0.1f)) - dent.At(trunk + new P3(off, 0, -0.1f))).Length; Check(off == 0 || thick >= was - 1e-5f && thick - was < 0.01f, off + " m out it is " + thick + " thick after " + was); was = thick; }
            Near(was, 0.2, 1e-4, "far out"); int boxes = dent.Whole.Hulls.Count(h => dent.Box(h).IsBox), hulls = dent.Whole.Hulls.Count; Check(boxes >= 3 && boxes < hulls, boxes + " of " + hulls + " shapes are flat");
        }

        static void BecomeOneLimb()
        {
            var body = Person();
            foreach (var (flat, piece, fate, what) in BecomeCases())
            {
                var plan = new LimpPlan(body, piece, flat); Check(plan.Has == 1 << flat.Limb && plan.Joined == 0 && plan.Tied.All(t => t < 0), what + ": it has limbs " + plan.Has);
                for (var b = 0; b < Bones.All; b++) Check(plan.Limb[b] == (piece.Has(b) ? flat.Limb : -1), what + ": " + Bones.Names[b]);
                Near(plan.Mass.Sum(), flat.Whole.Mass.Sum(), 1e-2, what + ": the weight"); Check(plan.Hulls.Count == flat.Whole.Hulls.Count && (flat.Dent > 0 || plan.Hulls.All(h => h.IsBox)) && plan.Lines.All(h => !h.IsBox), what + ": the shapes");
                var whole = flat.Thick / flat.Share; Near(flat.Thick, Math.Min(whole, Math.Max(whole * fate.Flat, Fate.Thinnest)), 1e-3, what + ": so thick, of " + whole);
                // The middle of the weight lies between the two sides.
                var way = flat.Along(flat.Way); Func<LimpHull, float> at = h => P3.Dot(P3.Mix(h.From, h.To, 0.5f), way); var off = P3.Dot(plan.Middle[flat.Limb], way);
                Check(off >= plan.Hulls.Min(h => at(h) - Math.Max(h.Radius, h.Half.Y)) && off <= plan.Hulls.Max(h => at(h) + Math.Max(h.Radius, h.Half.Y)), what + ": the middle of its weight is at " + off);
            }
        }

        static void BecomeBoxes()
        {
            var random = new Random(11); Func<float> any = () => (float)random.NextDouble() * 2 - 1; var middle = float.MaxValue;
            foreach (var (flat, piece, fate, what) in BecomeCases())
            {
                float low = float.MaxValue, high = float.MinValue;
                foreach (var h in flat.Whole.Hulls)
                {
                    var box = flat.Box(h); if (!box.IsBox) { Check(flat.Dent > 0 && box.Radius == h.Radius, what + ": round"); Close(box.From, flat.Seen(flat.Stands(h, h.From)), 1e-4, what + ": what it doesn't reach"); Close(box.To, flat.Seen(flat.Stands(h, h.To)), 1e-4, what + ": what it doesn't reach"); continue; }
                    var rests = P3.Mix(box.From, box.To, 0.5f); Near(Math.Abs(P3.Dot(box.Turn * P3.Up, flat.Along(flat.Way))), 1, 1e-3, what + ": the box of " + Bones.Names[h.Bone] + " doesn't lie flat");
                    P3 a = flat.Stands(h, h.From), b = flat.Stands(h, h.To);
                    for (var k = 0; k < 40; k++)
                    {
                        var at = flat.At(P3.Mix(a, b, (any() + 1) / 2) + new P3(any(), any(), any()).Unit * h.Radius); var there = box.Turn.Back * (flat.Seen(at) - rests);
                        Check(Math.Abs(there.X) <= box.Half.X + 1e-3f && Math.Abs(there.Y) <= box.Half.Y + 1e-3f && Math.Abs(there.Z) <= box.Half.Z + 1e-3f, what + ": a place on " + Bones.Names[h.Bone] + " is at " + there + ", outside " + box.Half);
                        var off = P3.Dot(at, flat.Way); low = Math.Min(low, off); high = Math.Max(high, off);
                    }
                    middle = Math.Min(middle, box.Half.Y);
                }
                Check(flat.Dent > 0 || high - low <= flat.Thick + 1e-3f, what + ": " + (high - low) + " m thick instead of " + flat.Thick);
            }
            Check(middle > 0.0099f, "a box is only " + middle + " m thick to each side");
        }

        static void BecomeMet()
        {
            var random = new Random(12); Func<float> any = () => (float)random.NextDouble() * 2 - 1; int most = 0, asked = 0, met = 0;
            foreach (var (flat, piece, fate, what) in BecomeCases())
            {
                var plan = new LimpPlan(Person(), piece, flat); most = Math.Max(most, plan.Lines.Count); var way = flat.Along(flat.Way);
                foreach (var box in plan.Hulls.Where(h => h.IsBox))
                {
                    // Not at its very edge, as the lines are round there.
                    var at = P3.Mix(box.From, box.To, 0.5f) + box.Turn * new P3(any() * 0.8f * Math.Max(0, box.Half.X - box.Half.Y), 0, any() * (box.Half.Z - box.Half.X)); asked++;
                    if (plan.Lines.Any(l => Struck.Touches(at - way * 2, way, l.From, l.To, l.Radius, out _))) met++; else Check(false, what + ": a beam goes through at " + at);
                }
            }
            Check(asked > 1000 && met == asked, "only " + met + " of " + asked); Check(most < 700, most + " lines to look at for one beam");
        }

        static void BecomeSuit()
        {
            var body = Person(); var suit = Doll(); var was = (P3[])suit.At.Clone();
            foreach (var (flat, piece, fate, what) in BecomeCases().Where(c => c.What.StartsWith("whole")))
            {
                var made = flat.Suit(suit); var now = made.Shape; new Bend(flat.Stood).Skin(suit, out var at, out var outward);
                Check(made.Same.Length == suit.Parts.Length && !made.Same.Contains(true) && now.Parts.Length == suit.Parts.Length && now.Parts.All(p => p.Plane == null), what + ": its parts"); Check(now.Side.Length == now.At.Length * 4 && !now.Side.Any(float.IsNaN), what + ": its relief");
                for (var i = 0; i < at.Length; i += 7)
                {
                    // As Unity shows it: by the one bone that carries all of it.
                    Check(now.Skin.Bone[i * 4] == flat.On && now.Skin.Weight[i * 4] == 1, what + ": a point goes with another bone"); var shown = flat.Bone(flat.On) + flat.Turned(flat.On) * (body.SkinTurned[flat.On].Back * (now.At[i] - body.SkinAt[flat.On]));
                    Close(shown, flat.At(at[i]), 1e-3, what + ": point " + i); Check((shown - at[i]).Across(flat.Way).Length < 1e-3f, what + ": it was pushed to a side");
                    // What lay along the skin before lies along it now.
                    var faces = flat.Turned(flat.On) * (body.SkinTurned[flat.On].Back * now.Out[i]); if (outward[i].Length < 0.5f) continue;
                    var along = P3.Cross(outward[i], Math.Abs(outward[i].Y) < 0.9f ? P3.Up : P3.Right).Unit; var step = along * (flat.Dent > 0 ? 2e-4f : 1); Near(P3.Dot(faces, (flat.At(at[i] + step) - flat.At(at[i] - step)).Unit), 0, 2e-3, what + ": it is lit from the wrong side at " + i); Check(P3.Dot(faces, outward[i]) > 0, what + ": inside out at " + i);
                }
            }
            Check(suit.At.SequenceEqual(was), "the suit that others may wear has changed");
        }

        static void BecomeFrost()
        {
            var all = FrostPaint.Paint(); const int wide = FrostPaint.Wide; Check(all.Length == wide * wide * 3 && all.SequenceEqual(FrostPaint.Paint()), "another one each time"); Func<int, int, int> at = (x, y) => all[(y * wide + x) * 3];
            int inside = 0, over = 0; for (var i = 0; i < wide; i++) { for (var k = 1; k < wide; k += 9) inside = Math.Max(inside, Math.Max(Math.Abs(at(k, i) - at(k - 1, i)), Math.Abs(at(i, k) - at(i, k - 1)))); over = Math.Max(over, Math.Max(Math.Abs(at(0, i) - at(wide - 1, i)), Math.Abs(at(i, 0) - at(i, wide - 1)))); }
            Check(over <= inside + 4, "a seam: " + over + " over the edge, and " + inside + " inside"); Check(all.Min() > 100 && all.Max() - all.Min() > 60, "from " + all.Min() + " to " + all.Max());
        }
    }
}
