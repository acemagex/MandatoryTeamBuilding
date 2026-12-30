// Tests what a human has where a cut goes through, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("inside")]
        static void SectionTests()
        {
            Test("each tissue has its own tile, and each tile looks like its tissue", TissueTiles);
            Test("one bone in the upper arm and the thigh, two in the forearm and the shin, left as right", LimbBones);
            Test("the chest has ribs, a spine and lungs, the head a brain in its skull", TrunkInside);
            Test("without organs only bones are left, and hollows where the large ones were", OnlyBones);
            Test("a divided end covers what it did before, without a crack, at any slant", DividedWhole);
            Test("the bones move with the pose", SectionPosed);
            Test("a cut suit gets the true look, and can be cut again", SectionOnSuit);
            Test("an end is plain at once and gets its inside once, also when the body is cut again before", FilledLater);
            Test("an end that has its inside is closed by a kit and cut again like a plain one", FilledFirst);
            Test("arms without a body around them have only their own bones", OneLimb);
            Test("sides between neighbours don't share a place in a table", SpreadKeys);
            Test("the second half takes over every end of the first one, also when there are many", ManyEnds);
        }

        static Anatomy sInside;
        static Anatomy Inside() { return sInside ?? (sInside = new Anatomy(Person())); }
        static Section AtRest(bool organs = true) { return new Section(Inside(), Person().SkinAt, Person().SkinTurned, organs); }

        // A round end around a place.
        static void Disc(P3 middle, P3 normal, float radius, out List<P3> lid, out List<int> tri)
        {
            P3 u = P3.Cross(Math.Abs(normal.Y) < 0.9f ? P3.Up : P3.Right, normal).Unit, v = P3.Cross(normal, u); lid = new List<P3>(); tri = new List<int>();
            for (var i = 0; i < 60; i++) { var turn = i * Math.PI / 30; lid.Add(middle + u * (radius * (float)Math.Cos(turn)) + v * (radius * (float)Math.Sin(turn))); if (i > 1) tri.AddRange(new[] { 0, i - 1, i }); }
        }
        static Divided Disc(Section by, P3 middle, P3 normal, float radius) { Disc(middle, normal, radius, out var lid, out var tri); return by.End(lid, tri, normal); }

        static bool IsBone(Tissue what) { return what == Tissue.Bone || what == Tissue.Marrow || what == Tissue.Spongy; }

        // The square centimetres of each separate field of what is asked for, the largest first. Crumbs don't count.
        static List<double> Fields(Divided d, Func<Tissue, bool> what)
        {
            var up = Enumerable.Range(0, d.At.Count).ToArray(); Func<int, int> root = null; root = i => up[i] == i ? i : up[i] = root(up[i]); var area = new Dictionary<int, double>();
            for (var t = 0; t < d.Is.Count; t++) if (what(d.Is[t])) { int a = root(d.Point[d.Tri[t * 3]]); for (var k = 1; k < 3; k++) up[root(d.Point[d.Tri[t * 3 + k]])] = a; }
            for (var t = 0; t < d.Is.Count; t++) if (what(d.Is[t])) { var r = root(d.Point[d.Tri[t * 3]]); area.TryGetValue(r, out var was); area[r] = was + Size(d, t) * 1e4; }
            return area.Values.Where(a => a > 0.1).OrderByDescending(a => a).ToList();
        }
        static double Size(Divided d, int t) { P3 a = d.At[d.Point[d.Tri[t * 3]]], b = d.At[d.Point[d.Tri[t * 3 + 1]]], c = d.At[d.Point[d.Tri[t * 3 + 2]]]; return P3.Cross(b - a, c - a).Length / 2; }
        static string Said(List<double> fields) { return fields.Count + " (" + string.Join(" ", fields.Select(f => f.ToString("F1"))) + " cm2)"; }

        static void TissueTiles()
        {
            var all = Enum.GetValues(typeof(Tissue)).Cast<Tissue>().ToArray(); var painted = Tissues.Paint(); Check(painted.Color.Length == Tissues.Wide * Tissues.High * 3 && painted.Bumps.Length == painted.Wet.Length, "its size");
            var mean = new Dictionary<Tissue, double[]>();
            foreach (var what in all)
            {
                Check(Tissues.Size(what) > 0.02f, what + " has a size"); foreach (var x in new[] { 0f, 0.5f, 1f }) foreach (var y in new[] { 0f, 0.5f, 1f }) { Tissues.Place(what, x, y, out var u, out var v); Check(Tissues.At(u, v) == what, what + " at " + x + " " + y + " is " + Tissues.At(u, v)); }
                var sum = new double[3]; var n = 0; for (var x = 0.02f; x < 1; x += 0.04f) for (var y = 0.02f; y < 1; y += 0.04f) { Tissues.Place(what, x, y, out var u, out var v); var at = ((int)(v * Tissues.High) * Tissues.Wide + (int)(u * Tissues.Wide)) * 3; for (var k = 0; k < 3; k++) sum[k] += painted.Color[at + k]; n++; }
                mean[what] = sum.Select(s => s / n).ToArray();
            }
            foreach (var x in new[] { 0.01f, 0.5f, 0.99f }) foreach (var y in new[] { 0.01f, 0.5f, 0.99f }) { Tissues.Plain(x, y, out var u, out var v); Check(Tissues.At(u, v) == null, "the plain end has a place of its own"); }
            Func<Tissue, double> light = w => mean[w].Sum(); Check(light(Tissue.Bone) > 3 * light(Tissue.Muscle), "bone is far lighter than muscle"); Check(light(Tissue.Hollow) < 30, "nothing is dark"); Check(light(Tissue.Lining) < 130, "the lining is dark");
            foreach (var w in new[] { Tissue.Muscle, Tissue.Blood, Tissue.Heart }) Check(mean[w][0] > 2.5 * mean[w][1] && mean[w][0] > 2.5 * mean[w][2], w + " is red: " + string.Join(" ", mean[w].Select(c => c.ToString("F0"))));
            for (var i = 0; i < painted.Bumps.Length; i += 4 * 37) { double x = painted.Bumps[i] / 127.5 - 1, y = painted.Bumps[i + 1] / 127.5 - 1, z = painted.Bumps[i + 2] / 127.5 - 1; Near(x * x + y * y + z * z, 1, 0.03, "a direction"); }
        }

        static void LimbBones()
        {
            var body = Person(); var by = AtRest();
            foreach (var (what, left, right, bones, wide) in new[] { ("upper arm", Bones.LeftShoulder, Bones.RightShoulder, 1, 0.09f), ("forearm", Bones.LeftElbow, Bones.RightElbow, 2, 0.08f), ("thigh", Bones.LeftHip, Bones.RightHip, 1, 0.11f), ("shin", Bones.LeftKnee, Bones.RightKnee, 2, 0.09f) })
            {
                foreach (var part in new[] { 0.35f, 0.5f, 0.65f })
                {
                    var area = new double[2];
                    foreach (var side in new[] { 0, 1 })
                    {
                        var b = side == 0 ? left : right; P3 a = body.SkinAt[b], way = body.SkinAt[b + 1] - a; var d = Disc(by, a + way * part, way.Unit, wide); var fields = Fields(d, IsBone);
                        Check(fields.Count == bones, what + " at " + part + ", side " + side + ": " + Said(fields)); area[side] = fields.Sum(); Check(Fields(d, w => w == Tissue.Marrow).Count == bones, what + ": marrow in each");
                    }
                    Near(area[0], area[1], area[0] * 0.03, what + " at " + part + ", left and right");
                }
            }
        }

        static void TrunkInside()
        {
            var body = Person(); var by = AtRest(); var chest = Disc(by, body.SkinAt[Bones.Spine2] + new P3(0, 0.06f, 0.05f), P3.Up, 0.17f); var bones = Fields(chest, IsBone);
            Check(bones.Count >= 8, "ribs, spine and breastbone in the chest: " + Said(bones)); Check(Fields(chest, w => w == Tissue.Lung).Count(a => a > 20) == 2, "two lungs"); Check(Fields(chest, w => w == Tissue.Heart).Count > 0, "a heart"); Check(Fields(chest, w => w == Tissue.Nerve).Count >= 1, "a cord in the spine");
            var belly = Disc(by, body.SkinAt[Bones.Spine1] + new P3(0, 0.01f, 0.05f), P3.Up, 0.17f); Check(Fields(belly, IsBone).Count <= 4 && Fields(belly, w => w == Tissue.Gut).Count >= 1, "no ribs in the belly, but a gut: " + Said(Fields(belly, IsBone)));
            var head = Disc(by, body.SkinAt[Bones.Head] + new P3(0, 0.045f, -0.043f), P3.Up, 0.13f); var brain = Fields(head, w => w == Tissue.Brain); Check(brain.Count == 1 && brain[0] > 90, "a brain: " + Said(brain)); var skull = Fields(head, IsBone); Check(skull.Count == 1 && skull[0] > 20, "one ring of skull around it: " + Said(skull));
            // Right around the brain is bone, all the way.
            var beside = new HashSet<int>(); for (var t = 0; t < head.Is.Count; t++) if (head.Is[t] == Tissue.Brain) for (var k = 0; k < 3; k++) beside.Add(head.Point[head.Tri[t * 3 + k]]);
            for (var t = 0; t < head.Is.Count; t++) if (head.Is[t] != Tissue.Brain && Enumerable.Range(0, 3).Any(k => beside.Contains(head.Point[head.Tri[t * 3 + k]]))) Check(IsBone(head.Is[t]), "beside the brain is " + head.Is[t]);
            Check(Fields(head, w => w == Tissue.Lining || w == Tissue.Hollow).Sum() > 100, "beyond the head the helmet is empty");
        }

        static void OnlyBones()
        {
            var body = Person(); var by = AtRest(false); var chest = Disc(by, body.SkinAt[Bones.Spine2] + new P3(0, 0.06f, 0.05f), P3.Up, 0.17f); Tissue[] none = { Tissue.Lung, Tissue.Heart, Tissue.Brain, Tissue.Gut, Tissue.Organ };
            Check(!chest.Is.Any(none.Contains) && Fields(chest, IsBone).Count >= 8 && Fields(chest, w => w == Tissue.Hollow).Sum() > 40, "ribs around a hollow"); var head = Disc(by, body.SkinAt[Bones.Head] + new P3(0, 0.045f, -0.043f), P3.Up, 0.13f); Check(!head.Is.Any(none.Contains) && Fields(head, w => w == Tissue.Hollow).Any(a => a > 90), "an empty skull");
        }

        static void DividedWhole()
        {
            var body = Person(); var random = new Random(12); var by = AtRest(); var most = 0;
            foreach (var bone in new[] { Bones.Spine1, Bones.Spine2, Bones.Neck1, Bones.Head, Bones.LeftHip, Bones.RightKnee, Bones.LeftElbow, Bones.RightHand, Bones.LeftFoot, Bones.RightShoulder, Bones.Pelvis })
            {
                for (var n = 0; n < 4; n++)
                {
                    var normal = Any(random).Unit; var wide = 0.05f + 0.13f * (float)random.NextDouble(); Disc(body.SkinAt[bone] + Any(random) * 0.05f, normal, wide, out var lid, out var tri); var d = by.End(lid, tri, normal); var what = Bones.Names[bone] + " " + n;
                    var was = 0.0; for (var t = 0; t < tri.Count; t += 3) was += P3.Cross(lid[tri[t + 1]] - lid[tri[t]], lid[tri[t + 2]] - lid[tri[t]]).Length / 2; Near(Enumerable.Range(0, d.Is.Count).Sum(t => Size(d, t)), was, was * 1e-3, what + ": its size");
                    var sides = new Dictionary<long, int>();
                    for (var t = 0; t < d.Is.Count; t++)
                    {
                        int a = d.Point[d.Tri[t * 3]], b = d.Point[d.Tri[t * 3 + 1]], c = d.Point[d.Tri[t * 3 + 2]]; Check(P3.Dot(P3.Cross(d.At[b] - d.At[a], d.At[c] - d.At[a]), normal) > -1e-9, what + ": a triangle faces the other way");
                        foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) }) { var key = p < q ? (long)p << 32 | (uint)q : (long)q << 32 | (uint)p; sides.TryGetValue(key, out var times); sides[key] = times + 1; }
                        for (var k = 0; k < 3; k++) { var i = d.Tri[t * 3 + k]; Check(Tissues.At(d.Uv[i * 2], d.Uv[i * 2 + 1]) == d.Is[t], what + ": a corner of " + d.Is[t] + " lies on the tile of " + Tissues.At(d.Uv[i * 2], d.Uv[i * 2 + 1])); }
                    }
                    // A side that only one triangle has is at the rim. Anywhere else it is a crack.
                    foreach (var s in sides) { Check(s.Value <= 2, what + ": a side with " + s.Value + " triangles"); if (s.Value == 1) foreach (var i in new[] { (int)(s.Key >> 32), (int)(uint)s.Key }) Check(Enumerable.Range(0, lid.Count).Any(k => Beside(d.At[i], lid[k], lid[(k + 1) % lid.Count]) < 1e-4), what + ": a crack at " + d.At[i]); }
                    for (var i = 0; i < d.At.Count; i++) { Check(d.From[i] <= i && d.To[i] <= i && (i < lid.Count || (d.From[i] < i && d.To[i] < i)), what + ": a point comes after those it lies between"); Check((P3.Mix(d.At[d.From[i]], d.At[d.To[i]], d.Part[i]) - d.At[i]).Length < 1e-5, what + ": and lies between them"); }
                    most = Math.Max(most, d.Point.Count);
                }
            }
            Check(most < 12000, "an end of at most " + most + " points");
        }
        static double Beside(P3 p, P3 a, P3 b) { P3 d = p - a, w = b - a; return (d - w * Math.Max(0, Math.Min(1, P3.Dot(d, w) / P3.Dot(w, w)))).Length; }

        static void SectionPosed()
        {
            // An arm that is held up has the same bones in it as one that hangs.
            var body = Person(); var pose = new Joints(body); pose.Set(body.Standing); pose.Turn(Bones.RightShoulder, Q4.About(P3.Ahead, 100)); pose.All(out var at, out var turned); var up = new Section(Inside(), at, turned); var rest = AtRest(); var b = Bones.RightElbow;
            P3 normal = turned[b] * new P3(1, 0.3f, 0).Unit, still = body.SkinTurned[b] * new P3(1, 0.3f, 0).Unit, place = turned[b] * new P3(0.1f, 0, 0), lies = body.SkinTurned[b] * new P3(0.1f, 0, 0); Check((at[b] - body.SkinAt[b]).Length > 0.3f, "it is somewhere else");
            List<double> one = Fields(Disc(up, at[b] + place, normal, 0.075f), IsBone), two = Fields(Disc(rest, body.SkinAt[b] + lies, still, 0.075f), IsBone); Check(one.Count == 2 && two.Count == 2, "two bones each: " + Said(one) + " and " + Said(two)); for (var i = 0; i < 2; i++) Near(one[i], two[i], 0.15, "just as large");
        }

        static void SectionOnSuit()
        {
            var body = Person(); var suit = Handed(); var by = AtRest(); var bone = Bones.RightElbow; P3 a = body.SkinAt[bone], way = body.SkinAt[bone + 1] - a; var normal = way.Unit; var middle = a + way * 0.5f; var own = body.SkinTurned[bone].Back;
            var two = Wound.Off(body, suit, bone, own * normal, P3.Dot(middle - a, normal)); Check(two != null, "an arm off");
            foreach (var one in two) LooksTrue(one.Shape, by, normal, P3.Dot(middle, normal), null, "the forearm");
            // The second half takes over what was worked out for the first one. It has to be the same as worked out anew.
            var shape = two[1].Shape; int part = shape.Parts.Length - 1, over = by.Into(shape, part, normal, P3.Dot(middle, normal), null).Parts[part].Count, anew = AtRest().Into(shape, part, normal, P3.Dot(middle, normal), null).Parts[part].Count; Near(over, anew, anew * 0.1, "taken over from the other half");
            var pose = Bending(); var joints = new Joints(body); joints.Set(pose); joints.All(out var at, out var turned); var away = at[Bones.Spine1].Y + 0.08f; var halves = Wound.InTwo(body, suit, pose, P3.Up, away); Check(halves != null, "in two");
            foreach (var one in halves) { var s = LooksTrue(one.Shape, new Section(Inside(), at, turned), P3.Up, away, new Bend(joints), "the waist"); Check(Wound.InTwo(body, s, pose, P3.Right, 0.01f) != null, "and cut again"); }
        }

        static int[] Open(BodyShape s) { return Enumerable.Range(0, s.Parts.Length).Where(p => s.Parts[p].Plane != null).ToArray(); }
        static bool Shows(BodyShape s, int part, Tissue what) { return Enumerable.Range(s.Parts[part].First, s.Parts[part].Count).Any(t => Tissues.At(s.Uv[s.Tri[t] * 2], s.Uv[s.Tri[t] * 2 + 1]) == what); }

        static void FilledLater()
        {
            var body = Person(); var suit = Handed(); Check(Open(suit).Length == 0 && Section.Fill(suit, Inside()) == suit, "a whole suit has nothing open"); int arm = Bones.RightElbow, leg = Bones.LeftKnee;
            Func<BodyShape, int, Wounded[]> off = (s, bone) => { var way = body.SkinAt[bone + 1] - body.SkinAt[bone]; return Wound.Off(body, s, bone, body.SkinTurned[bone].Back * way.Unit, way.Length * 0.5f); };
            var one = off(suit, arm); foreach (var half in one) { var s = half.Shape; var last = s.Parts.Length - 1; Check(Open(s).SequenceEqual(new[] { last }), "the new end is open"); Check(!Shows(s, last, Tissue.Bone), "and plain"); var f = Section.Fill(s, Inside()); Check(Open(f).Length == 0 && Shows(f, last, Tissue.Bone) && Shows(f, last, Tissue.Marrow), "then it has its bones"); Check(Section.Fill(f, Inside()) == f, "and that was it"); Check(Open(s).Length == 1, "the plain one stays as it was, for a cut that is under way"); }

            // Another limb goes before the first one's inside is ready: both ends are open then, and both get it.
            var stays = one[1].Shape; int first = stays.Parts.Length - 1; var two = off(stays, leg)[1]; Check(two.Same[first] && Open(two.Shape).SequenceEqual(new[] { first, first + 1 }), "both are open"); var both = Section.Fill(two.Shape, Inside()); Check(Shows(both, first, Tissue.Bone) && Shows(both, first + 1, Tissue.Bone) && Open(both).Length == 0, "both get their bones");
            Near(both.Parts[first].Count, Section.Fill(stays, Inside()).Parts[first].Count, both.Parts[first].Count * 0.1, "the first one as without the second");
            var hole = Wound.Hole(body, stays, Bones.Spine2, new P3(0, 0.05f, 0.5f), -P3.Ahead, 0.025f); Check(hole != null && Open(hole.Shape).SequenceEqual(new[] { first }), "a hole has no inside of its own, and leaves the end open");
            // Cut through the end itself: that one stays plain, and only the new one is open.
            var higher = Wound.InTwo(body, stays, body.Standing, P3.Up, body.SkinAt[arm].Y); if (higher != null) foreach (var half in higher) Check(Open(half.Shape).All(p => p > first || half.Same[p]), "an end that has changed is no longer open");
            var bone2 = Bones.RightShoulder; var up = off(stays, bone2)[0]; Check(Open(up.Shape).Contains(up.Shape.Parts.Length - 1), "the piece has a new end");

            var pose = Bending(); var stands = new Joints(body); stands.Set(pose); var halves = Wound.InTwo(body, suit, pose, P3.Up, stands.At(Bones.Spine1).Y + 0.08f); Check(halves != null, "in two"); foreach (var half in halves) { var last = half.Shape.Parts.Length - 1; Check(Open(half.Shape).SequenceEqual(new[] { last }) && Shows(Section.Fill(half.Shape, Inside()), last, Tissue.Muscle), "in two, each half has an open end"); }
            var torn = Wound.Torn(body, suit, new[] { Bones.LeftShoulder, Bones.RightKnee }); Check(torn.Count == 3 && torn.Sum(t => Open(t.Shape).Length) == 4, "torn off: four open ends"); foreach (var t in torn) Check(Open(Section.Fill(t.Shape, Inside())).Length == 0, "and all are filled");
            var kit = SuitPatch.Make(body, two.Shape, new[] { new Opening { Number = ShapePart.Never, Bone = leg, At = body.SkinTurned[leg].Back * ((body.SkinAt[leg + 1] - body.SkinAt[leg]) * 0.5f), Way = body.SkinTurned[leg].Back * (body.SkinAt[leg + 1] - body.SkinAt[leg]).Unit } }); Check(kit != null && Open(kit.Shape).Length == 2, "a kit's cap takes nothing away");
        }

        // The usual case in the game: its inside is there long before the kit, or the next cut.
        static void FilledFirst()
        {
            var body = Person(); var suit = Handed(); var leg = Bones.LeftKnee; P3 way = body.SkinAt[leg + 1] - body.SkinAt[leg], middle = body.SkinAt[leg] + way * 0.5f; var own = body.SkinTurned[leg].Back; way = way.Unit;
            var plain = Wound.Off(body, suit, leg, own * way, P3.Dot(middle - body.SkinAt[leg], way))[1].Shape; var filled = Section.Fill(plain, Inside()); var last = plain.Parts.Length - 1; Check(Shows(filled, last, Tissue.Bone), "a shin off, with its bones");
            var open = new[] { new Opening { Number = ShapePart.Never, Bone = leg, At = own * (middle - body.SkinAt[leg]), Way = own * way } }; Wounded one = SuitPatch.Make(body, plain, open), two = SuitPatch.Make(body, filled, open); Check(one != null && two != null, "a kit closes both");
            Check(Sees(filled, middle + way * 0.15f, way * -1, out _) == SuitPart.Flesh, "open before the kit"); foreach (var off in new[] { new P3() }.Concat(Beside(way, 0.02f)).Concat(Beside(way, 0.04f))) Check(Sees(two.Shape, middle + way * 0.15f + off, way * -1, out _) == SuitPart.Patch, "and closed after it");
            BodyShape a = one.Shape, b = two.Shape; ShapePart p = a.Parts.Last(), q = b.Parts.Last(); Check(p.Count == q.Count, "the same cap"); for (var t = 0; t < p.Count; t++) Check((a.At[a.Tri[p.First + t]] - b.At[b.Tri[q.First + t]]).Length < 1e-4f, "in the same place"); Check(two.Same.All(same => same), "and nothing else has changed");

            // Lengthwise through an end that has its bones: that keeps them on both sides, and the new end gets its own.
            var pose = Bending(); var stands = new Joints(body); stands.Set(pose);
            foreach (var half in Wound.InTwo(body, suit, pose, P3.Up, stands.At(Bones.Spine1).Y + 0.08f))
            {
                var whole = Section.Fill(half.Shape, Inside()); var end = whole.Parts.Length - 1; var again = Wound.InTwo(body, whole, pose, P3.Right, 0.01f); Check(again != null, "cut again");
                foreach (var piece in again) { var s = piece.Shape; Check(Open(s).SequenceEqual(new[] { s.Parts.Length - 1 }) && Shows(s, end, Tissue.Muscle) && Shows(s, end, Tissue.Lining), "the old end is as it was, and only the new one is open"); var f = Section.Fill(s, Inside()); AddsUp(f.Skin, "cut twice"); Check(Open(f).Length == 0 && Shows(f, end, Tissue.Lining) && Shows(f, f.Parts.Length - 1, Tissue.Muscle), "then both have their inside"); }
                Check(again.Any(piece => Shows(piece.Shape, end, Tissue.Bone)), "the old end keeps its bone");
            }
        }

        static void OneLimb()
        {
            var body = Person(); var bone = Bones.RightElbow; var limb = Bones.Limb(bone); var arm = new Section(Inside(), body.SkinAt, body.SkinTurned, true, limb); P3 a = body.SkinAt[bone], way = body.SkinAt[bone + 1] - a;
            List<double> one = Fields(Disc(arm, a + way * 0.5f, way.Unit, 0.075f), IsBone), all = Fields(Disc(AtRest(), a + way * 0.5f, way.Unit, 0.075f), IsBone); Check(one.Count == 2 && all.Count == 2, "two bones in the forearm: " + Said(one)); for (var i = 0; i < 2; i++) Near(one[i], all[i], all[i] * 0.02, "the same as with a body");
            var chest = Disc(arm, body.SkinAt[Bones.Spine2] + new P3(0, 0.06f, 0.05f), P3.Up, 0.10f); Check(!chest.Is.Any(IsBone) && !chest.Is.Contains(Tissue.Lung), "and nothing of the chest");
            // Both halves of a cut ask the same plane, and get what the section gives.
            var own = body.SkinTurned[bone].Back; var normal = way.Unit; var middle = a + way * 0.5f; var two = Wound.Off(body, Handed(), bone, own * normal, P3.Dot(way * 0.5f, normal)); var plane = new CutPlane(normal, P3.Dot(middle, normal), body.SkinAt, body.SkinTurned, null);
            foreach (var half in two) { var s = half.Shape; var part = s.Parts.Length - 1; var anew = AtRest().Into(s, part, normal, P3.Dot(middle, normal), null).Parts[part].Count; Near(plane.Into(Inside(), s, part).Parts[part].Count, anew, anew * 0.1, "as many corners as from the section"); }
        }

        // Two points that share a side mostly have nearly the same number. As plain keys that made a cut lengthwise take five times as long, and nothing but the time showed it.
        static void SpreadKeys()
        {
            Func<Func<long, long>, double> apart = of => { var hashes = new HashSet<int>(); var n = 0; for (var i = 0; i < 20000; i++) for (var d = 1; d < 5; d++, n++) hashes.Add(of((long)i << 32 | (uint)(i + d)).GetHashCode()); return hashes.Count / (double)n; };
            Check(apart(k => k) < 0.5, "plain keys do share theirs, so this test can fail: " + apart(k => k).ToString("P0")); Check(apart(Section.Spread) > 0.95, "sides: " + apart(Section.Spread).ToString("P0"));
            var squares = new HashSet<int>(); for (var i = -20; i < 20; i++) for (var j = -20; j < 20; j++) squares.Add(Section.Spread((long)i << 32 | (uint)j).GetHashCode()); Check(squares.Count > 1500, "squares: " + squares.Count + " of 1600");
        }

        // A cut lengthwise goes through many pieces of a suit that don't hang together. Here twenty tubes stand around the waist.
        static void ManyEnds()
        {
            var body = Person(); var waist = body.SkinAt[Bones.Spine1] + P3.Up * 0.08f; var parts = new List<BodyShape> { Handed() };
            for (var i = 0; i < 20; i++) { var at = waist + Q4.About(P3.Up, i * 18) * P3.Ahead * 0.6f; parts.Add(Tube(SuitPart.Cloth, new[] { at - P3.Up * 0.05f, at + P3.Up * 0.05f }, 0.02f, (p, k, n) => { k.Bone[n * 4] = p.Y < waist.Y ? Bones.Pelvis : Bones.Spine2; k.Weight[n * 4] = 1; })); }
            var halves = Wound.InTwo(body, BodyShape.Join(parts), body.Standing, P3.Up, waist.Y); Check(halves != null, "in two"); var joints = new Joints(body); joints.Set(body.Standing); joints.All(out var stands, out var turned); var by = new Section(Inside(), stands, turned); var bend = new Bend(joints); var made = new int[2];
            for (var h = 0; h < 2; h++) { var s = halves[h].Shape; LooksTrue(s, by, P3.Up, waist.Y, bend, "half " + h); made[h] = by.Anew; }
            Check(made[0] > 20, "the first half has " + made[0] + " ends"); Check(made[1] == made[0], "the second one divided " + (made[1] - made[0]) + " of them anew");
        }

        static BodyShape LooksTrue(BodyShape s, Section by, P3 normal, float away, Bend bend, string what)
        {
            var part = s.Parts.Length - 1; var made = by.Into(s, part, normal, away, bend); AddsUp(made.Skin, what); Check(made.Parts.Length == s.Parts.Length, what + ": its parts"); Check(made.Tri.All(i => i >= 0 && i < made.At.Length), what + ": sound triangles");
            for (var p = 0; p < part; p++) { Check(made.Parts[p].Count == s.Parts[p].Count && Enumerable.Range(0, s.Parts[p].Count).All(t => made.Tri[made.Parts[p].First + t] == s.Tri[s.Parts[p].First + t]), what + ": part " + p + " is as it was"); }
            Func<BodyShape, P3[]> stood = shape => { if (bend == null) return shape.At; bend.Skin(shape, out var at, out _); return at; }; P3[] before = stood(s), after = stood(made); Func<BodyShape, P3[], double> size = (shape, at) => Enumerable.Range(0, shape.Parts[part].Count / 3).Sum(t => { var i = shape.Parts[part].First + t * 3; return (double)P3.Cross(at[shape.Tri[i + 1]] - at[shape.Tri[i]], at[shape.Tri[i + 2]] - at[shape.Tri[i]]).Length / 2; });
            Near(size(made, after), size(s, before), size(s, before) * 0.004, what + ": its size"); var tissues = new HashSet<Tissue>(); for (var t = made.Parts[part].First; t < made.Parts[part].First + made.Parts[part].Count; t++) { var i = made.Tri[t]; if (i < s.At.Length) continue; Near(P3.Dot(after[i], normal), away, 0.0015, what + ": it lies in the cut"); tissues.Add(Tissues.At(made.Uv[i * 2], made.Uv[i * 2 + 1]) ?? Tissue.Hollow); }
            foreach (var w in new[] { Tissue.Muscle, Tissue.Bone, Tissue.Lining }) Check(tissues.Contains(w), what + " shows " + w); Check(made.Parts[part].Count > s.Parts[part].Count, what + ": it was divided"); return made;
        }
    }
}
