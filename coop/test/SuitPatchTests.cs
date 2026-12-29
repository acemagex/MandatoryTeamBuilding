// Tests the grey patches that a patch kit leaves on a suit, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("patches")]
        static void SuitPatchTests()
        {
            Test("a patch lies over both ends of a hole, and no opening is left to see", PatchBothEnds);
            Test("it stays over it in every pose", PatchBends);
            Test("a notch in the side of a limb is closed all along", PatchNotch);
            Test("one's own view leaves out the plate, and sees a patch on the cloth under it", PatchUnderPlate);
            Test("a hole that leaves the pack below it is closed there, and in the back", PatchPack);
            Test("a stump gets a cap that goes around its end", PatchStump);
            Test("only what is open gets one", PatchNothing);
            Test("a suit with a patch is cut like any other, and a new hole in a patch gets a new one", PatchCutAgain);
        }

        // What one sees first from a place, looking that way: the kind of that part, or null. far: how far away it is.
        static SuitPart? Sees(BodyShape s, P3 from, P3 way, out float far)
        {
            SuitPart? kind = null; far = float.MaxValue;
            foreach (var p in s.Parts) for (var t = p.First; t < p.First + p.Count; t += 3)
                if (SuitAim.Crosses(from, way.Unit, s.At[s.Tri[t]], s.At[s.Tri[t + 1]], s.At[s.Tri[t + 2]], false, out var here, out _, out _) && here >= 0 && here < far && !s.Hidden(t, null)) { far = here; kind = p.Kind; }
            return kind;
        }

        // Around a line: the places this far beside it.
        static IEnumerable<P3> Beside(P3 way, float far, int many = 8)
        {
            P3 u = P3.Cross(way, Math.Abs(way.X) < 0.9f ? P3.Right : P3.Up).Unit, v = P3.Cross(way, u); return Enumerable.Range(0, many).Select(k => 2 * Math.PI * (k + 0.3) / many).Select(a => (u * (float)Math.Cos(a) + v * (float)Math.Sin(a)) * far);
        }

        // A hole through a place on the resting suit, and what a kit has to know of it.
        static BodyShape Holed(BodyShape suit, int bone, P3 at, P3 way, int number, out Opening open)
        {
            var body = Person(); var back = body.SkinTurned[bone].Back; open = new Opening { Number = number, Bone = bone, At = back * (at - body.SkinAt[bone]), Way = back * way.Unit, Wide = 0.025f };
            var made = Wound.Hole(body, suit, bone, open.At - open.Way * 0.5f, open.Way, open.Wide); Check(made != null, "a hole in " + Bones.Names[bone]); made.Shape.Parts.Last().Wound = number; return made.Shape;
        }

        static BodyShape Kitted(BodyShape suit, params Opening[] closes)
        {
            var made = SuitPatch.Make(Person(), suit, closes); Check(made != null, "a patch"); Check(made.Same.Length == suit.Parts.Length && made.Same.All(same => same), "all of the suit's own parts keep their meshes"); var s = made.Shape;
            Check(s.Parts.Length == suit.Parts.Length + 1 && s.Parts.Last().Kind == SuitPart.Patch && s.Parts.Last().Material == ShapePart.Grey, "one new part, a grey one"); AddsUp(s.Skin, "weights");
            foreach (var p in s.At) Check(!float.IsNaN(p.X + p.Y + p.Z), "sound points"); foreach (var o in s.Out.Skip(suit.At.Length)) Near(o.Length, 1, 1e-3, "each of them faces somewhere"); foreach (var i in s.Tri) Check(i >= 0 && i < s.At.Length, "triangles of points that there are"); return s;
        }

        // The middle of a bone in the resting suit, the way along it, and one across.
        static P3 Halfway(int bone, out P3 along) { var at = Person().SkinAt; along = (at[bone + 1] - at[bone]).Unit; return P3.Mix(at[bone], at[bone + 1], 0.5f); }

        static void PatchBothEnds()
        {
            var thigh = Halfway(Bones.RightHip, out var down); var shin = Halfway(Bones.LeftKnee, out _); var chest = Person().SkinAt[Bones.Spine2] + new P3(0.03f, 0.05f, 0);
            foreach (var (bone, at, way) in new[] { (Bones.Spine2, chest, new P3(0, 0, -1)), (Bones.Spine2, chest, new P3(0.3f, -0.4f, -1)), (Bones.LeftKnee, shin, P3.Right), (Bones.RightHip, thigh, P3.Ahead), (Bones.RightHip, thigh, P3.Ahead + down) })
            {
                var what = Bones.Names[bone] + " along " + way; var along = way.Unit; var hole = Holed(Doll(), bone, at, along, 4, out var open); Check(Sees(hole, at - along * 0.25f, along, out _) != SuitPart.Patch, what + ": open before"); var s = Kitted(hole, open);
                foreach (var side in new[] { along, along * -1 })
                {
                    foreach (var off in new[] { new P3() }.Concat(Beside(along, 0.0125f)).Concat(Beside(along, 0.0235f)).Concat(Beside(along, 0.027f))) Check(Sees(s, at - side * 0.25f + off, side, out _) == SuitPart.Patch, what + ": straight on, " + off.Length + " m beside the middle");
                    Sees(s, at - side * 0.25f, side, out var far); var middle = at - side * (0.25f - far);
                    foreach (var off in Beside(along, 0.05f)) { var from = middle - side * 0.1f + off; Check(Sees(s, from, middle - from, out _) == SuitPart.Patch, what + ": from the side"); }
                    // It lies on the suit: a few millimetres nearer than that, and not further out.
                    foreach (var off in Beside(along, 0.031f)) { Sees(hole, at - side * 0.25f + off, side, out var was); Sees(s, at - side * 0.25f + off, side, out var now); Check(was - now > 0.0005f && was - now < 0.009f, what + ": it lies " + (was - now) + " m over the suit"); }
                }
                foreach (var off in Beside(along, 0.075f)) Check(Sees(s, at - along * 0.25f + off, along, out _) != SuitPart.Patch, what + ": and it isn't larger than it has to be");
            }
        }

        static void PatchBends()
        {
            var body = Person(); var j = new Joints(body); j.Set(Bending());
            foreach (var bone in new[] { Bones.RightKnee, Bones.RightElbow, Bones.Spine2 })
            {
                var at = Halfway(bone, out var down); var way = P3.Cross(down, bone == Bones.Spine2 ? P3.Right : P3.Up + P3.Ahead).Unit; var s = Kitted(Holed(Doll(), bone, at, way, 1, out var open), open); new Bend(j).Skin(s, out var there, out _); var bent = new BodyShape { At = there, Tri = s.Tri, Parts = s.Parts, Under = s.Under };
                P3 middle = j.At(bone) + j.Turned(bone) * open.At, along = (j.Turned(bone) * open.Way).Unit;
                foreach (var side in new[] { along, along * -1 }) foreach (var off in new[] { new P3() }.Concat(Beside(along, 0.0125f)).Concat(Beside(along, 0.0235f)).Concat(Beside(along, 0.031f))) { var seen = Sees(bent, middle - side * 0.2f + off, side, out _); Check(seen == SuitPart.Patch, Bones.Names[bone] + " bent, " + off.Length + " m beside the middle: " + seen); }
            }
        }

        static void PatchNotch()
        {
            var middle = Halfway(Bones.RightElbow, out var down); var way = P3.Cross(down, Math.Abs(down.Z) < 0.8f ? P3.Ahead : P3.Up).Unit; var side = P3.Cross(way, down).Unit; var hole = Holed(Doll(), Bones.RightElbow, middle + side * 0.04f, way, 2, out var open);
            Check(Sees(hole, middle + side * 0.15f, side * -1, out _) == SuitPart.Flesh, "open to the side before"); var s = Kitted(hole, open);
            for (var a = -3; a <= 3; a++) for (var b = -1; b <= 1; b++) { var seen = Sees(s, middle + side * 0.15f + way * (a * 0.01f) + down * (b * 0.01f), side * -1, out _); Check(seen == SuitPart.Patch, "from the side, " + a + " and " + b + " cm off the middle: " + seen); }
        }

        static void PatchUnderPlate()
        {
            var cloth = Sheet(SuitPart.Cloth, new P3(-0.15f, 1, 0.1f), P3.Right * 0.3f, P3.Up * 0.4f, 15, 20); var back = Sheet(SuitPart.Cloth, new P3(-0.15f, 1, -0.1f), P3.Up * 0.4f, P3.Right * 0.3f, 20, 15); var plate = Sheet(SuitPart.Plate, new P3(-0.12f, 1.05f, 0.12f), P3.Right * 0.24f, P3.Up * 0.3f, 4, 5);
            var suit = BodyShape.Join(new[] { cloth, back, plate }); for (var i = 0; i < suit.At.Length; i++) if (suit.Piece[i] == 0 && Math.Abs(suit.At[i].X) < 0.11f && Math.Abs(suit.At[i].Y - 1.2f) < 0.14f) suit.Under[i] = 2;
            var s = Kitted(Holed(suit, Bones.Spine2, new P3(0.01f, 1.21f, 0.12f), P3.Ahead * -1, 5, out var open), open); Func<IEnumerable<PartMesh>, float[]> front = parts => parts.Where(p => p.Kind == SuitPart.Patch).SelectMany(p => p.At).Where(p => p.Z > 0).Select(p => p.Z).ToArray();
            var again = Kitted(Holed(s, Bones.Spine2, new P3(0.01f, 1.21f, 0.12f), P3.Ahead * -1, 6, out var next), next); OwnView.Take(again, new P3(0, 1.72f, 0.05f), out var later, out _);
            Check(later.Where(p => p.Kind == SuitPart.Patch).SelectMany(p => p.At).Any(p => Math.Abs(p.X - 0.01f) < 0.005f && Math.Abs(p.Y - 1.21f) < 0.005f && p.Z > 0.098f && p.Z < 0.107f), "a new hole in the patch on the plate: its player sees the next one on the cloth, too");
            var others = front(s.Whole()); Check(others.Length > 20 && others.All(z => z > 0.118f && z < 0.125f), "the others see it on the plate: " + others.Length + " points");
            OwnView.Take(s, new P3(0, 1.72f, 0.05f), out var seen, out var cast); var own = front(seen); Check(own.Length > 20 && own.All(z => z > 0.098f && z < 0.105f), "its player on the cloth: " + own.Length + " points"); Check(front(cast).Any(z => z > 0.118f) && !seen.Any(p => p.Kind == SuitPart.Plate), "and the plate with its patch only throws a shadow");
        }

        // A beam from behind and above: through a pack of four pieces behind each other, out of its underside, and into the back below it.
        static void PatchPack()
        {
            P3 at = new P3(0.01f, 1.4f, -0.35f), way = new P3(0, -1, 1), below = new P3(0.01f, 1.25f, -0.2f), back = new P3(0.01f, 1.15f, -0.1f); var parts = new List<BodyShape> { Sheet(SuitPart.Cloth, new P3(-0.15f, 0.8f, 0.1f), P3.Right * 0.3f, P3.Up * 0.8f, 15, 40), Sheet(SuitPart.Cloth, new P3(-0.15f, 0.8f, -0.1f), P3.Up * 0.8f, P3.Right * 0.3f, 40, 15) };
            foreach (var z in new[] { -0.35f, -0.31f, -0.27f, -0.23f }) parts.Add(Sheet(SuitPart.Pack, new P3(-0.12f, 1.25f, z), P3.Up * 0.25f, P3.Right * 0.24f, 12, 12));
            parts.Add(Sheet(SuitPart.Pack, new P3(-0.12f, 1.25f, -0.35f), P3.Right * 0.24f, P3.Ahead * 0.23f, 12, 12));
            var hole = Holed(BodyShape.Join(parts.ToArray()), Bones.Spine2, at, way, 5, out var open); var s = Kitted(hole, open);
            foreach (var (what, from, to) in new[] { ("where it went in", at - way * 0.1f, at), ("the pack's underside", below - P3.Up * 0.2f, below), ("the back below the pack", new P3(0.01f, 1, -0.4f), back) })
            {
                var seen = Sees(hole, from, to - from, out _); Check(seen != SuitPart.Patch, what + ": open before"); seen = Sees(s, from, to - from, out var far); Check(seen == SuitPart.Patch && Math.Abs(far - (to - from).Length) < 0.01f, what + ": " + seen + " at " + far + " m");
            }
        }

        static void PatchStump()
        {
            var body = Person();
            foreach (var (first, along, wide) in new[] { (Bones.RightKnee, 0.2f, 0.07f), (Bones.LeftElbow, 0.1f, 0.05f), (Bones.LeftHip, 0.25f, 0.07f) })
            {
                var what = Bones.Names[first]; var bone = first; var normal = (body.SkinTurned[bone].Back * (body.SkinAt[bone + 1] - body.SkinAt[bone])).Unit; var reached = normal * along; Check(Wound.Across(body, Doll(), ref bone, reached, ref normal, out var away), what + " comes off"); Check(Wound.Stump(body, bone, normal, away, out var at), what + " leaves a stump");
                var rest = Wound.Off(body, Doll(), bone, normal, away)[1].Shape; rest.Parts.Last().Wound = 7; var s = Kitted(rest, new Opening { Number = 7, Bone = bone, At = at, Way = normal });
                P3 middle = body.SkinAt[bone] + body.SkinTurned[bone] * at, way = (body.SkinTurned[bone] * normal).Unit;
                foreach (var off in new[] { new P3() }.Concat(Beside(way, wide * 0.5f)).Concat(Beside(way, wide * 0.85f))) { Check(Sees(rest, middle + way * 0.15f + off, way * -1, out _) == SuitPart.Flesh, what + ": open before"); Check(Sees(s, middle + way * 0.15f + off, way * -1, out _) == SuitPart.Patch, what + ": its end, " + off.Length + " m beside the middle"); }
                foreach (var side in Beside(way, 0.12f)) { foreach (var up in new[] { 0.005f, 0.015f, 0.025f }) { var seen = Sees(s, middle + side - way * up, side * -1, out var far); Check(seen == SuitPart.Patch && Math.Abs(0.12f - far - wide) < 0.008f, what + ": around it, " + up + " m up: " + seen + " at " + (0.12f - far)); } Check(Sees(s, middle + side - way * 0.045f, side * -1, out _) != SuitPart.Patch, what + ": and not further up"); }
            }
        }

        static void PatchNothing()
        {
            var body = Person(); var at = Halfway(Bones.LeftKnee, out _); var hole = Holed(Doll(), Bones.LeftKnee, at, P3.Right, 3, out var open); var other = open; other.Number = 2;
            Check(SuitPatch.Make(body, hole, new[] { other }) == null, "a wound that this suit doesn't show"); Check(SuitPatch.Make(body, Doll(), new[] { open }) == null, "a suit without a hole, as with gore off"); Check(SuitPatch.Make(body, hole, new Opening[0]) == null, "no wound");
            var rest = Straight(hole, Bones.LeftHip, 0.25f)[1].Shape; Check(SuitPatch.Make(body, rest, new[] { open }) == null, "a hole that went with its leg");
            var stumps = new Stumps(); var said = new List<Opening>(); stumps.Lose(Bones.LeftElbow, new P3(0, -0.1f, 0), P3.Up * -1, 3); stumps.Opened(2, said); Check(said.Count == 0, "a stump that came after the kit stays open");
            stumps.Opened(3, said); Check(said.Count == 1 && said[0].Number == 3 && said[0].Bone == Bones.LeftElbow && said[0].Wide == 0, "one from before it is closed"); stumps.Patch(3); stumps.Opened(9, said); Check(said.Count == 1, "and only once");
            stumps.Lose(Bones.RightKnee, new P3(0, -0.1f, 0), P3.Up * -1, 2); stumps.Opened(2, said); Check(said.Count == 2 && said[1].Bone == Bones.RightKnee, "one that is shown after its kit is closed, too"); stumps.Lose(Bones.LeftShoulder, new P3(0, -0.1f, 0), P3.Up * -1, 4); stumps.Opened(3, said); Check(said.Count == 2, "a later cut of the same limb is open again");
        }

        static void PatchCutAgain()
        {
            var body = Person(); var at = Halfway(Bones.LeftKnee, out _); var s = Kitted(Holed(Doll(), Bones.LeftKnee, at, P3.Right, 1, out var open), open);
            var two = Straight(s, Bones.LeftKnee, (body.SkinAt[Bones.LeftFoot] - body.SkinAt[Bones.LeftKnee]).Length / 2); Check(two != null && two.All(t => t.Shape.Parts.Single(p => p.Kind == SuitPart.Patch).Count > 0), "cut through the middle of it, each piece has its share"); foreach (var one in two) AddsUp(one.Shape.Skin, "weights of a piece");
            var again = Holed(s, Bones.LeftKnee, at, P3.Right, 2, out var next); Check(Sees(again, at - P3.Right * 0.2f, P3.Right, out _) != SuitPart.Patch, "a new hole at the same place goes through it");
            var closed = Kitted(again, next); foreach (var side in new[] { P3.Right, P3.Right * -1 }) foreach (var off in new[] { new P3() }.Concat(Beside(P3.Right, 0.02f))) Check(Sees(closed, at - side * 0.12f + off, side, out _) == SuitPart.Patch, "and the next kit closes that too");
        }
    }
}
