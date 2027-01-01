// The broken suit of somebody whom two things have crushed (src\Core\Body\Crush.cs). How hard it was, and Fates.Crushed: MightTests.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("crush")]
        static void CrushTests()
        {
            Test("the place that a thing met is the one nearest to it, in any pose", CrushWhere);
            Test("two flat faces stop at one level on either side, in any pose, and further in the harder it was", CrushMeets);
            Test("everything hard on a side ends at that level, in pieces, and the cloth and the limbs stay as they are", CrushPlates);
            Test("the visor goes in with its frame, cracked and whole, and a hard one has bits missing at the rim", CrushPane);
            Test("from any side, at any strength", CrushAround);
            Test("the dark behind a crack lies behind the plate, also where that has a dip", CrushDark);
            Test("the bare edges stay at their cracks when the second face presses the same plate again", CrushEdges);
            Test("the same places break the same way on every PC", CrushSame);
            Test("a piece of a body with none of the places on it doesn't break, and the rest does", CrushGone);
            Test("a crushed suit can be cut in two, and half of one crushed", CrushCut);
        }

        // The doll, with a chest plate, a pack and a helmet that has a round visor in it
        static BodyShape sArmored;
        static BodyShape Armored()
        {
            if (sArmored != null) return sArmored; var at = Person().SkinAt; P3 chest = at[Bones.Spine3], head = at[Bones.Head] + P3.Up * 0.08f;
            BodyShape Box(SuitPart kind, int bone, P3 middle, P3 size)
            {
                var sides = new List<BodyShape>(); foreach (var out_ in new[] { P3.Ahead, P3.Ahead * -1, P3.Right, P3.Right * -1, P3.Up, P3.Up * -1 }) { P3 v = Math.Abs(out_.Y) > 0.5f ? P3.Ahead : P3.Up, u = P3.Cross(v, out_); P3 Of(P3 w) => new P3(w.X * size.X, w.Y * size.Y, w.Z * size.Z); sides.Add(Sheet(kind, middle + Of(out_ - u - v) * 0.5f, Of(u), Of(v), 6, 6)); }
                var box = BodyShape.Join(sides); for (var i = 0; i < box.Piece.Length; i++) box.Piece[i] = 0; box.Pieces = 1; box.Skin = Skin.Stiff(box.At.Length, bone); box.Parts = new[] { new ShapePart { Name = kind.ToString(), Kind = kind, First = 0, Count = box.Tri.Length } };
                for (var t = 0; t < box.Tri.Length; t += 3) if (P3.Dot(Area(box.At, box.Tri, t), box.At[box.Tri[t]] - middle) < 0) { var one = box.Tri[t]; box.Tri[t] = box.Tri[t + 1]; box.Tri[t + 1] = one; }
                for (var i = 0; i < box.At.Length; i++) box.Out[i] = new P3(); for (var t = 0; t < box.Tri.Length; t++) box.Out[box.Tri[t]] += Area(box.At, box.Tri, t / 3 * 3); for (var i = 0; i < box.At.Length; i++) box.Out[i] = box.Out[i].Unit; return box;
            }
            var frame = Box(SuitPart.Helmet, Bones.Head, head, new P3(0.3f, 0.3f, 0.34f)); var pane = Sheet(SuitPart.Helmet, head + new P3(-0.11f, -0.11f, 0.17f), P3.Right * 0.22f, P3.Up * 0.22f, 10, 10); pane.Skin = Skin.Stiff(pane.At.Length, Bones.Head);
            for (var i = 0; i < pane.At.Length; i++) { var p = pane.At[i] - head; var far = (p.X * p.X + p.Y * p.Y) / 0.0242f; pane.At[i] += P3.Ahead * (0.035f * (1 - far) + 0.002f); pane.Out[i] = new P3(p.X * 2.9f, p.Y * 2.9f, 1).Unit; }
            return sArmored = BodyShape.Join(new[] { Doll(), Box(SuitPart.Plate, Bones.Spine3, chest + P3.Ahead * 0.11f, new P3(0.3f, 0.32f, 0.15f)), Box(SuitPart.Pack, Bones.Spine3, chest + new P3(0, 0.02f, -0.24f), new P3(0.36f, 0.42f, 0.24f)), frame, pane });
        }
        static Met CrushAt(int bone, P3 place, P3 way) { var body = Person(); var back = body.SkinTurned[bone].Back; return new Met { Bone = bone, At = back * (place - body.SkinAt[bone]), Way = back * way }; }
        static Joints CrushRests() { var pose = new Joints(Person()); pose.Set(Hanging()); return pose; }
        static Met[] CrushFaces(P3 way, float might, BodyShape suit = null) => Crush.Meets(Person(), suit ?? Armored(), CrushRests(), way, might);

        static void CrushWhole(BodyShape was, Wounded made, string what)
        {
            var s = made.Shape; AddsUp(s.Skin, what); Check(s.Tri.All(i => i >= 0 && i < s.At.Length) && s.Tri.Length % 3 == 0 && s.Parts.Skip(was.Parts.Length).All(p => p.Kind == SuitPart.Broken && p.Count > 0) && made.Same.Length == was.Parts.Length, what + ": its parts");
            Check(s.At.All(p => p.Length < 9) && s.Tri.All(i => Math.Abs(s.Out[i].Length - 1) < 0.01f) && s.Piece.All(p => p >= 0 && p < s.Pieces), what + ": numbers that make no sense");
            for (var p = 0; p < was.Parts.Length; p++) if (made.Same[p]) { P3[] Of(BodyShape x) => Enumerable.Range(x.Parts[p].First, x.Parts[p].Count).Select(t => x.At[x.Tri[t]]).ToArray(); Check(Of(was).SequenceEqual(Of(s)), what + ": part " + p + " is said to be the same"); }
        }

        static void CrushWhere()
        {
            foreach (var pose in new[] { FateStand().Pose, Bending() }) foreach (var bone in new[] { Bones.Spine2, Bones.LeftKnee, Bones.RightElbow, Bones.Head })
            {
                var stands = new Joints(Person()); stands.Set(pose); var from = stands.At(bone) + P3.Ahead * 0.6f; var met = Crush.Where(Doll(), stands, from, P3.Ahead * -1); Check(met != null, "nothing at " + Bones.Names[bone]);
                var at = stands.At(met.Value.Bone) + stands.Turned(met.Value.Bone) * met.Value.At; new Bend(stands).Skin(Doll(), out var all, out _); Near((at - from).Length, all.Min(p => (p - from).Length), 1e-4, "not the nearest at " + Bones.Names[bone]); Close(stands.Turned(met.Value.Bone) * met.Value.Way, P3.Ahead * -1, 1e-4, "which way it pressed");
            }
        }

        static void CrushMeets()
        {
            var body = Person(); var suit = Armored();
            foreach (var pose in new[] { FateStand().Pose, Bending() }) foreach (var way in new[] { P3.Ahead, P3.Up, P3.Right, new P3(1, -0.4f, 0.7f).Unit })
            {
                var stands = new Joints(body); stands.Set(pose); var were = new float[2]; new Bend(stands).Skin(suit, out var at, out _); foreach (var might in new[] { 0, 0.5f, 1 })
                {
                    var its = Crush.Meets(body, suit, stands, way, might); Check(its.Length >= 2 && its.Length <= Crush.Most && its.All(m => m.Bone == Bones.Spine3 || m.Bone == Bones.Head), its.Length + " places"); Check(its.All(m => m.Equals(m.Said)), "it isn't what the others get");
                    P3 On(Met m) => stands.At(m.Bone) + stands.Turned(m.Bone) * m.At; P3 Out(Met m) => (stands.Turned(m.Bone) * m.Way).Unit * -1; Check(P3.Dot(Out(its[0]), way) < -0.99f && P3.Dot(Out(its[1]), way) > 0.99f, "the two sides come first");
                    foreach (var side in new[] { 0, 1 }) foreach (var other in its.Skip(2)) if (P3.Dot(Out(other), Out(its[side])) > 0) Near(P3.Dot(On(other) - On(its[side]), Out(its[side])), 0, 0.012, "the chest and the head don't meet the same face");
                    // How far in, as seen on the suit in this pose
                    for (var side = 0; side < 2; side++) { var o = Out(its[side]); var most = suit.Parts.Where(p => p.Kind == SuitPart.Plate || p.Kind == SuitPart.Pack || p.Kind == SuitPart.Helmet).Max(p => Enumerable.Range(p.First, p.Count).Max(t => P3.Dot(at[suit.Tri[t]] - On(its[side]), o))); Check(most > 0.03f && most < 0.16f && most > were[side] + (might > 0 ? 0.005f : 0), most + " m in at " + might); were[side] = most; }
                }
            }
            Check(Crush.Meets(body, Doll(), CrushRests(), new P3(), 1).Length == 0, "nobody knows from where"); var soft = BodyShape.Join(new[] { Sheet(SuitPart.Cloth, new P3(), P3.Right, P3.Up, 2, 2) }); Check(Crush.Meets(body, soft, CrushRests(), P3.Ahead, 1).Length == 0, "nothing hard on it");
        }

        static void CrushPlates()
        {
            var suit = Armored(); var body = Person(); int Part(SuitPart kind) => Array.FindIndex(suit.Parts, p => p.Kind == kind);
            foreach (var might in new[] { 0, 0.5f, 1 })
            {
                var its = CrushFaces(P3.Ahead, might); var made = Crush.Between(body, suit, its, might); var took = double.MaxValue; Check(made != null, "nothing broke");
                // The calculation's own time and not the clock's, and the best of three: other tests run beside it, and a PC that is busy with them says nothing about this one.
                for (var go = 0; go < 3 && took >= 1500; go++) { var from = Process.GetCurrentProcess().TotalProcessorTime; Crush.Between(body, suit, its, might); took = Math.Min(took, (Process.GetCurrentProcess().TotalProcessorTime - from).TotalMilliseconds); }
                CrushWhole(suit, made, "strength " + might); var s = made.Shape;
                foreach (var met in its)
                {
                    var outward = (body.SkinTurned[met.Bone] * met.Way).Unit * -1; var level = P3.Dot(body.SkinAt[met.Bone] + body.SkinTurned[met.Bone] * met.At, outward);
                    foreach (var p in s.Parts) if (p.Kind == SuitPart.Helmet == (met.Bone == Bones.Head) && (p.Kind == SuitPart.Helmet || p.Kind == SuitPart.Plate || p.Kind == SuitPart.Pack) && p.Name != "neck") { var most = Enumerable.Range(p.First, p.Count).Max(t => P3.Dot(s.At[s.Tri[t]], outward)) - level; Check(most < 0.002f, p.Kind + " stands out " + most + " m over the face at " + might); }
                }
                foreach (var kind in new[] { SuitPart.Plate, SuitPart.Pack }) { var p = s.Parts[Part(kind)]; var pieces = Enumerable.Range(p.First, p.Count).Select(t => s.Piece[s.Tri[t]]).Distinct().Count(); Check(pieces >= 2 && pieces <= 4, kind + " in " + pieces + " pieces at " + might); Check(!made.Same[Part(kind)], "it is said to be the same"); }
                // Where it broke it is pale, and that has to be seen from straight ahead: the strip along the front, not only the sides of the pieces.
                var edge = s.Parts.First(x => x.Material == ShapePart.Edge); var pale = 0f; for (var t = edge.First; t < edge.First + edge.Count; t += 3) { var area = Area(s.At, s.Tri, t); if (area.Unit.Z > 0.6f) pale += area.Length; } Check(pale > 0.0006f, "a crack that nobody sees from the front: " + pale + " m2"); Check(s.Parts.Any(x => x.Material == ShapePart.Torn), "nothing dark behind it");
                for (var p = 0; p < suit.Parts.Length; p++) if (suit.Parts[p].Kind == SuitPart.Pads) Check(made.Same[p], "part " + p + " has changed");
                Check(took < 1500, took.ToString("F0") + " ms");   // on another thread
            }
        }

        static void CrushPane()
        {
            var suit = Armored(); var body = Person(); var pane = VisorGlass.Pane(suit); var glass = Enumerable.Range(0, suit.At.Length).Where(i => suit.Piece[i] == pane).ToArray(); var part = suit.Parts.Length - 1; Check(suit.Parts[part].Kind == SuitPart.Helmet && suit.Tri[suit.Parts[part].First] == glass[0], "that isn't the visor");
            foreach (var way in new[] { P3.Ahead, P3.Up }) foreach (var might in new[] { 0, 0.5f, 1 })
            {
                var what = "pressed along " + way + " at " + might; var its = CrushFaces(way, might); Check(its.Any(m => m.Bone == Bones.Head), "the helmet isn't met"); var made = Crush.Between(body, suit, its, might); CrushWhole(suit, made, what); var s = made.Shape; var top = its.Where(m => m.Bone == Bones.Head).Max(m => (body.SkinAt[m.Bone] + body.SkinTurned[m.Bone] * m.At).Y) - 0.02f; var p = s.Parts[part]; var pieces = Enumerable.Range(p.First, p.Count).Select(t => s.Piece[s.Tri[t]]).Distinct().Count(); Check(pieces >= 3 && pieces <= 14, what + ": glass in " + pieces + " pieces");
                // Straight ahead at every place of it there is glass, or the pale edge of a crack, or at a hard one the dark right behind it: never the inside of an empty helmet
                int all = 0, dark = 0; var from = P3.Dot(suit.At[glass[0]], P3.Ahead) + 0.5f; for (var a = -9; a <= 9; a++) for (var b = -9; b <= 9; b++)
                {
                    var middle = body.SkinAt[Bones.Head] + P3.Up * 0.08f; var at = new P3(middle.X + a * 0.0113f + 0.0003f, middle.Y + b * 0.0113f + 0.0002f, from); if ((way.Y > 0.5f && at.Y > top) || Sees(suit, at, P3.Ahead * -1, out var far) != SuitPart.Helmet || Sees(s, at, P3.Ahead * -1, out var now) == null) continue;
                    all++; var kind = CrushSees(s, at, P3.Ahead * -1); if (kind == ShapePart.Hollow) dark++; Check(now < far + 0.2f, what + ": one looks through it at " + a + ", " + b);
                }
                foreach (var slant in new[] { new P3(-1, 0, -0.6f).Unit, new P3(1, 0.2f, -0.7f).Unit, new P3(0.1f, -1, -0.8f).Unit }) for (var a = -9; a <= 9; a += 2) for (var b = -9; b <= 5; b += 2)
                {
                    var on = body.SkinAt[Bones.Head] + new P3(a * 0.0113f + 0.0003f, 0.08f + b * 0.0113f + 0.0002f, 0); if (way.Y > 0.5f && on.Y > top) continue; if (Sees(s, new P3(on.X, on.Y, from), P3.Ahead * -1, out var deep) == null) continue; var at = new P3(on.X, on.Y, from - deep); var kind = CrushSees(s, at - slant * 0.5f, slant); Check(kind != int.MinValue, what + ": one looks out again at " + a + ", " + b);
                }
                Check(all > 200 && dark < all * (might < 1 ? 0.03f : 0.2f), what + ": " + dark + " of " + all + " places are open");
            }
        }
        // The dark behind the cracks lies behind them, and never in or before the front: there it would be a black patch on a whole plate, as on the pack in run 260 of 2026-12-30. A front with a dip in it, which the thing just doesn't reach, had one.
        static void CrushDark()
        {
            var suit = Dented(); var body = Person(); var stands = CrushRests(); var dice = new Random(5); var seen = 0; for (var n = 0; n < 40; n++)
            {
                P3 way = new P3((float)dice.NextDouble() * 0.5f - 0.25f, (float)dice.NextDouble() * 0.5f - 0.25f, n % 2 == 0 ? 1 : -1).Unit; var might = n % 5 / 4f; var made = Crush.Between(body, suit, Crush.Meets(body, suit, stands, way, might), might);
                foreach (var side in Darkness.Round(way, true)) { var (before, dark, _, _) = Darkness.Of(made.Shape, side); seen += dark; Check(before * Darkness.Square < Darkness.Most, before * Darkness.Square + " cm2 of dark before the front, along " + way + " at " + might + ", seen from " + side); }
            }
            Check(seen > 100, "no crack was looked into: " + seen);
        }
        // Pressed from the sides, both faces meet the pack. The edges that the first one broke stayed where they were, as wires in the air beside it.
        static void CrushEdges()
        {
            foreach (var might in new[] { 0, 0.5f, 1 })
            {
                var s = Crush.Between(Person(), Armored(), CrushFaces(P3.Right, might), might).Shape; var hard = s.Parts.Where(p => p.Kind == SuitPart.Plate || p.Kind == SuitPart.Pack || p.Kind == SuitPart.Helmet).SelectMany(p => s.Tri.Skip(p.First).Take(p.Count)).Distinct().Select(i => s.At[i]).ToArray(); var all = 0;
                foreach (var p in s.Parts) if (p.Material == ShapePart.Edge || p.Material == ShapePart.Crease) foreach (var i in s.Tri.Skip(p.First).Take(p.Count).Distinct()) { all++; var at = s.At[i]; var near = 9f; foreach (var h in hard) { var off = h - at; near = Math.Min(near, P3.Dot(off, off)); } Check(near < 0.012f * 0.012f, "an edge " + Math.Sqrt(near) * 100 + " cm from any plate at " + might); }
                Check(all > 100, "no edges at " + might);
            }
        }
        static BodyShape sDented;
        static BodyShape Dented()
        {
            if (sDented != null) return sDented; var suit = Armored(); var at = (P3[])suit.At.Clone(); foreach (var part in suit.Parts) if (part.Kind == SuitPart.Plate || part.Kind == SuitPart.Pack)
            {
                var its = Enumerable.Range(part.First, part.Count).Select(t => suit.Tri[t]).Distinct().ToArray(); var out_ = part.Kind == SuitPart.Plate ? 1 : -1; float front = its.Max(i => suit.At[i].Z * out_), low = its.Min(i => suit.At[i].Y), high = its.Max(i => suit.At[i].Y);
                foreach (var i in its) { var up = (suit.At[i].Y - low) / (high - low); if (suit.At[i].Z * out_ > front - 0.001f && up > 0.3f && up < 0.7f) at[i] += P3.Ahead * (out_ * -(part.Kind == SuitPart.Plate ? 0.05f : 0.06f)); }
            }
            return sDented = new BodyShape { At = at, Out = suit.Out, Side = suit.Side, Uv = suit.Uv, Skin = suit.Skin, Tri = suit.Tri, Parts = suit.Parts, Piece = suit.Piece, Under = suit.Under, Pieces = suit.Pieces, Lump = suit.Lump };
        }
        // The material of what one sees
        static int CrushSees(BodyShape s, P3 from, P3 way)
        {
            var far = float.MaxValue; var its = int.MinValue; foreach (var p in s.Parts) for (var t = p.First; t < p.First + p.Count; t += 3) if (SuitAim.Crosses(from, way, s.At[s.Tri[t]], s.At[s.Tri[t + 1]], s.At[s.Tri[t + 2]], false, out var here, out _, out _) && here >= 0 && here < far) { far = here; its = p.Material; } return its;
        }

        static void CrushAround()
        {
            var dice = new Random(3); P3 Turn() => new P3((float)dice.NextDouble() * 2 - 1, (float)dice.NextDouble() * 2 - 1, (float)dice.NextDouble() * 2 - 1).Unit; var stands = new Joints(Person()); stands.Set(Bending());
            int glass = 0, whole = 0; for (var n = 0; n < 24; n++) { var way = Turn(); var might = (float)dice.NextDouble(); var its = Crush.Meets(Person(), Armored(), stands, way, might); Check(its.Length >= 2 && its.Length <= Crush.Most, "places along " + way); var made = Crush.Between(Person(), Armored(), its, might); Check(made != null, "nothing broke along " + way); CrushWhole(Armored(), made, "along " + way); if (made.Shape.Parts.Any(p => p.Material == ShapePart.Crease)) { glass++; Check(its.Any(m => Crush.Glass(Person(), m)), "its visor broke along " + way + ", and nobody says so"); } else whole++; }
            Check(glass > 4 && whole > 0, "the visor broke " + glass + " times and stayed whole " + whole);
            Check(!CrushFaces(P3.Ahead, 1).Where(m => (Person().SkinTurned[m.Bone] * m.Way).Z > 0.5f).Any(m => Crush.Glass(Person(), m)), "it was the back of the helmet");
        }

        static void CrushSame()
        {
            var its = CrushFaces(P3.Ahead, 1).Select(m => Wire.Parse(Wire.Write(m.Write), Met.Read)).ToArray(); BodyShape Once(Met[] of) => Crush.Between(Person(), Armored(), of, 1).Shape; BodyShape one = Once(its), two = Once(its); Check(one.At.SequenceEqual(two.At) && one.Tri.SequenceEqual(two.Tri), "twice the same places");
            var other = its.ToArray(); other[0].At += new P3(0.004f, 0, 0); Check(!Once(other).At.SequenceEqual(one.At), "another place breaks in another way");
        }

        static void CrushGone()
        {
            var body = Person(); var its = CrushFaces(P3.Ahead, 1); var all = Wound.Torn(body, Armored(), new[] { Bones.LeftKnee }); Check(all.Count == 2, all.Count + " pieces");
            foreach (var one in all) { var made = Crush.Between(body, one.Shape, its, 1); if (one.Shape.Has(Bones.Spine3)) CrushWhole(one.Shape, made, "without a shin"); else Check(made == null, "a shin has no plates"); }
            Check(Crush.Between(body, Armored(), new Met[0], 1) == null, "no places"); Check(Crush.Between(body, Armored(), new[] { CrushAt(Bones.LeftKnee, body.SkinAt[Bones.LeftKnee], P3.Ahead) }, 1) == null, "nothing hard is there");
        }

        static void CrushCut()
        {
            var its = CrushFaces(P3.Ahead, 0.5f); var made = Crush.Between(Person(), Armored(), its, 0.5f); var two = Wound.InTwo(Person(), made.Shape, Bending(), P3.Up, Person().SkinAt[Bones.Spine2].Y + 0.05f); Check(two != null && two.Length == 2, "cut in two");
            foreach (var half in two) { AddsUp(half.Shape.Skin, "a half"); Check(half.Shape.At.All(p => p.Length < 9), "its points"); }
            // And the other way round, as with a body that is made again: all its cuts come first.
            var halves = Wound.InTwo(Person(), Armored(), Bending(), P3.Up, Person().SkinAt[Bones.Spine1].Y); foreach (var half in halves) { var it = Crush.Between(Person(), half.Shape, its, 0.5f); if (half.Shape.Has(Bones.Spine3)) CrushWhole(half.Shape, it, "a half that breaks"); }
        }
    }
}
