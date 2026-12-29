// The broken suit of somebody whom two things have crushed (src\Core\Body\Crush.cs, and Fates.Crushed).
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
            Test("a plate cracks into pieces that sit crooked, and nothing else goes", CrushPlate);
            Test("cloth is torn open, with lining behind it", CrushCloth);
            Test("the same place breaks the same way on every PC", CrushSame);
            Test("a fate that is said again is the same to the last byte, and what follows it stays", CrushAgain);
            Test("a limb that is gone doesn't break, and the rest does", CrushGone);
            Test("a broken suit can be cut in two", CrushCut);
            Test("somebody between two things: both places, and the limb that was met", CrushFate);
        }

        // The doll, with a plate in front of its chest and hidden cloth under that.
        static BodyShape sArmored;
        static BodyShape Armored()
        {
            if (sArmored != null) return sArmored; var middle = Person().SkinAt[Bones.Spine2];
            var plate = Sheet(SuitPart.Plate, middle + new P3(-0.1f, -0.12f, 0.15f), P3.Right * 0.2f, P3.Up * 0.24f, 2, 2); plate.Skin = Skin.Stiff(plate.At.Length, Bones.Spine2);
            var suit = BodyShape.Join(new[] { Doll(), plate }); var pad = suit.Piece[suit.At.Length - 1]; var least = plate.At[0]; var most = plate.At[plate.At.Length - 1];
            for (var i = 0; i < suit.At.Length - plate.At.Length; i++) { var p = suit.At[i]; if (p.Z > 0.05f && p.X > least.X + 0.03f && p.X < most.X - 0.03f && p.Y > least.Y + 0.03f && p.Y < most.Y - 0.03f && Bones.Limb(suit.Skin.Bone[i * 4]) == 0) suit.Under[i] = pad; }
            return sArmored = suit;
        }
        static Met CrushAt(int bone, P3 place, P3 way) { var body = Person(); var back = body.SkinTurned[bone].Back; return new Met { Bone = bone, At = back * (place - body.SkinAt[bone]), Way = back * way }; }
        static Met CrushChest() => CrushAt(Bones.Spine2, Person().SkinAt[Bones.Spine2] + new P3(0.01f, 0, 0.15f), P3.Ahead * -1);

        static void CrushWhole(BodyShape was, Wounded made, string what)
        {
            var s = made.Shape; AddsUp(s.Skin, what); Check(s.Tri.All(i => i >= 0 && i < s.At.Length) && s.Tri.Length % 3 == 0 && s.Parts.Skip(was.Parts.Length).All(p => p.Kind == SuitPart.Broken && p.Count > 0) && s.Parts.Length > was.Parts.Length && made.Same.Length == was.Parts.Length, what + ": its parts");
            Check(s.At.All(p => p.Length < 9) && s.Tri.All(i => Math.Abs(s.Out[i].Length - 1) < 0.01f) && s.Piece.All(p => p >= 0 && p < s.Pieces), what + ": numbers that make no sense");
            for (var p = 0; p < was.Parts.Length; p++) if (made.Same[p]) { P3[] Of(BodyShape x) => Enumerable.Range(x.Parts[p].First, x.Parts[p].Count).Select(t => x.At[x.Tri[t]]).ToArray(); Check(Of(was).SequenceEqual(Of(s)), what + ": part " + p + " is said to be the same"); }
            Check(s.Parts.Any(p => p.Material == ShapePart.Torn) || s.Parts.Any(p => p.Material == ShapePart.Edge), what + ": what is behind it");
        }

        static void CrushWhere()
        {
            foreach (var pose in new[] { FateStand().Pose, Bending() }) foreach (var bone in new[] { Bones.Spine2, Bones.LeftKnee, Bones.RightElbow, Bones.Head })
            {
                var stands = new Joints(Person()); stands.Set(pose); var from = stands.At(bone) + P3.Ahead * 0.6f; var met = Crush.Where(Doll(), stands, from, P3.Ahead * -1); Check(met != null, "nothing at " + Bones.Names[bone]);
                var at = stands.At(met.Value.Bone) + stands.Turned(met.Value.Bone) * met.Value.At; new Bend(stands).Skin(Doll(), out var all, out _); Near((at - from).Length, all.Min(p => (p - from).Length), 1e-4, "not the nearest at " + Bones.Names[bone]); Close(stands.Turned(met.Value.Bone) * met.Value.Way, P3.Ahead * -1, 1e-4, "which way it pressed");
            }
        }

        static void CrushPlate()
        {
            var suit = Armored(); var plate = suit.Parts.Length - 1; var clock = Stopwatch.StartNew(); var made = Crush.Break(Person(), suit, new[] { CrushChest() }, 0.25f); clock.Stop(); Check(made != null, "nothing broke"); CrushWhole(suit, made, "a plate"); var s = made.Shape;
            var p = s.Parts[plate]; var pieces = Enumerable.Range(p.First, p.Count).Select(t => s.Piece[s.Tri[t]]).Distinct().Count(); Check(pieces == 2 || pieces == 3, "the plate is in " + pieces + " pieces"); Check(!made.Same[plate], "it is said to be the same");
            float Whole(BodyShape x, int part) { var sum = 0f; for (var t = x.Parts[part].First; t < x.Parts[part].First + x.Parts[part].Count; t += 3) sum += Area(x.At, x.Tri, t).Length; return sum; }
            Near(Whole(s, plate), Whole(suit, plate), Whole(suit, plate) * 0.002, "nothing of the plate is lost"); var off = Enumerable.Range(p.First, p.Count).Select(t => s.At[s.Tri[t]].Z - 0.15f - Person().SkinAt[Bones.Spine2].Z).ToArray(); Check(off.Max() > 0.005f && off.Max() < 0.055f && off.Min() > -0.012f, "crooked from " + off.Min() + " to " + off.Max() + " m");
            // Where it broke it is pale, and that has to be seen from straight ahead: the strip along the front, not only the sides of the pieces.
            var edge = s.Parts.First(x => x.Material == ShapePart.Edge); var pale = 0f; for (var t = edge.First; t < edge.First + edge.Count; t += 3) { var area = Area(s.At, s.Tri, t); if (area.Unit.Z > 0.8f) pale += area.Length; } Check(pale > 0.0008f, "a crack that nobody sees from the front: " + pale + " m2");
            Check(Enumerable.Range(0, suit.At.Length).All(i => s.Under[i] == -1), "the cloth under it is still hidden"); for (var limb = 1; limb < plate; limb++) Check(made.Same[limb], "part " + limb + " has changed");
            Check(clock.ElapsedMilliseconds < 1500, clock.ElapsedMilliseconds + " ms");   // on another thread
        }

        static void CrushCloth()
        {
            var body = Person();
            foreach (var (bone, kind) in new[] { (Bones.Spine2, SuitPart.Cloth), (Bones.LeftElbow, SuitPart.Gloves) })
            {
                var from = body.SkinAt[bone] + (bone == Bones.Spine2 ? P3.Ahead : P3.Ahead * -1) * 0.5f; var way = (body.SkinAt[bone] - from).Unit; Check(Sees(Doll(), from, way, out var far) == kind, "what is there before"); var place = from + way * far;
                var made = Crush.Break(body, Doll(), new[] { CrushAt(bone, place, way) }, 0.25f); Check(made != null, "nothing broke at " + Bones.Names[bone]); CrushWhole(Doll(), made, "cloth at " + Bones.Names[bone]);
                Check(Sees(made.Shape, from, way, out var deep) == SuitPart.Broken && deep > far + 0.005f && deep < far + 0.03f, "it isn't open at " + Bones.Names[bone] + ": " + Sees(made.Shape, from, way, out _) + " after " + (deep - far) + " m"); var seen = 0; var open = 0;
                // Nobody can look through it anywhere, neither at the edges nor where the pieces of the cloth meet. A line that runs less than 2 cm through an arm is within 1 mm of its outline, and there the tear is a notch in that.
                for (var a = -12; a <= 12; a++) for (var b = -12; b <= 12; b++) { var at = from + P3.Up * (a * 0.011f + 0.0003f) + P3.Right * (b * (bone == Bones.Spine2 ? 0.009f : 0.003f) + 0.0007f); if (Sees(Doll(), at, way, out var enters) != kind) continue; Sees(Doll(), at + way, way * -1, out var leaves); if (1 - leaves - enters < 0.02f) continue; seen++; var now = Sees(made.Shape, at, way, out var how); Check(now == kind || now == SuitPart.Broken, "a hole at " + a + ", " + b + ": " + now); if (now == SuitPart.Broken) open++; Check(how < 0.7f, "one sees the far side at " + a + ", " + b); }
                Check(open > 5 && open < seen / 2, open + " of " + seen + " places are open");
            }
            Check(Crush.Break(body, Doll(), new[] { CrushChest() }, 0) == null, "turned off");
        }

        static void CrushSame()
        {
            var met = Wire.Parse(Wire.Write(CrushChest().Write), Met.Read); BodyShape Once() => Crush.Break(Person(), Armored(), new[] { met }, 0.25f).Shape; BodyShape one = Once(), two = Once(); Check(one.At.SequenceEqual(two.At) && one.Tri.SequenceEqual(two.Tri), "twice the same place");
            var other = met; other.At += new P3(0.004f, 0, 0); Check(!Crush.Break(Person(), Armored(), new[] { other }, 0.25f).Shape.At.SequenceEqual(one.At), "another place breaks in another way");
        }

        static void CrushGone()
        {
            var body = Person(); var knee = CrushAt(Bones.LeftKnee, body.SkinAt[Bones.LeftFoot] + new P3(0, 0.05f, 0.07f), P3.Ahead * -1); var one = Wound.Torn(body, Doll(), new[] { Bones.LeftKnee })[0].Shape; Check(!one.Has(Bones.LeftKnee), "the shin is gone");
            Check(Crush.Break(body, one, new[] { knee }, 0.25f) == null, "a shin that isn't there"); Check(Crush.Break(body, one, new[] { knee, CrushChest() }, 0.25f) != null, "the chest is");
        }

        static void CrushCut()
        {
            var made = Crush.Break(Person(), Armored(), new[] { CrushChest() }, 0.25f); var two = Wound.InTwo(Person(), made.Shape, Bending(), P3.Up, Person().SkinAt[Bones.Spine2].Y + 0.05f); Check(two != null && two.Length == 2, "cut in two");
            foreach (var half in two) { AddsUp(half.Shape.Skin, "a half"); Check(half.Shape.At.All(p => p.Length < 9), "its points"); }
            // And the other way round, as with a body that is made again: all its cuts come first.
            var halves = Wound.InTwo(Person(), Armored(), Bending(), P3.Up, Person().SkinAt[Bones.Spine1].Y); foreach (var half in halves) { var it = Crush.Break(Person(), half.Shape, new[] { CrushChest() }, 0.25f); if (half.Shape.Has(Bones.Spine3)) CrushWhole(half.Shape, it, "a half that breaks"); }
        }

        // The bytes of a place throw the dice for its cracks. The dead are said again to whoever comes later, and written beside the save.
        static void CrushAgain()
        {
            var dice = new Random(5); float Any(float most) => (float)(dice.NextDouble() * 2 - 1) * most; P3 Turn(float most) => new P3(Any(most), Any(most), Any(most));
            for (var n = 0; n < 2000; n++)
            {
                var gives = new P3[Limbs.Count]; for (var i = 1; i < gives.Length; i++) gives[i] = Turn(100); Met Place() => new Met { Bone = dice.Next(Bones.Count), At = Turn(0.4f), Way = Turn(1).Unit };
                var fate = new Fate(broken: dice.Next(2) == 0 ? 0 : (1 + dice.Next(999)) * 2 & Fates.AllJoints, gives: gives, crushed: new[] { Place(), Place() }); var once = FateBack(FateBytes(fate));
                var both = Wire.Write(w => { once.Write(w); w.Write(1234567); }); Check(both.Take(both.Length - 4).SequenceEqual(FateBytes(fate)), "said again it is another one: " + BitConverter.ToString(FateBytes(fate)) + " and " + BitConverter.ToString(both));
                Check(Wire.Parse(both, r => { var it = Fate.Read(r); return r.ReadInt32() == 1234567 && it.ToString() == fate.ToString(); }), "it took more or less than its own bytes: " + fate);
            }
        }
        static void CrushFate()
        {
            var stand = FateStand(); var knee = stand.At(Bones.LeftKnee); var fate = Fates.Crushed(Fate.Whole, Doll(), stand, knee + P3.Ahead * 0.5f, stand.At(Bones.Spine2) - P3.Ahead * 0.6f, P3.Ahead * -1, 5);
            Check(fate.Any && fate.Crushed.Length == 2 && Bones.Limb(fate.Crushed[0].Bone) == 1 && Bones.Limb(fate.Crushed[1].Bone) == 0, fate.ToString()); Check(Limbs.Has(fate.Broken, Limbs.LeftShin) && fate.Gives(Limbs.LeftShin).X < -20, "the knee gives way: " + fate.Gives(Limbs.LeftShin));
            var bytes = FateBytes(fate); var back = FateBack(bytes); Check(back.ToString() == fate.ToString() && back.Crushed.Length == 2, "there and back: " + back); for (var i = 0; i < 2; i++) { Close(back.Crushed[i].At, fate.Crushed[i].At, 0.001, "its place"); Close(back.Crushed[i].Way, fate.Crushed[i].Way, 0.02, "its way"); }
            var ice = Fates.Crushed(new Fate(Coat.Frosted, true), Doll(), stand, knee + P3.Ahead * 0.5f, knee - P3.Ahead * 0.5f, P3.Ahead * -1, 5); Check(ice.Stiff && ice.Broken == 0 && ice.Crushed.Length == 2, "a frozen one bends nowhere: " + ice);
            Check(Fates.Crushed(new Fate(gone: true), Doll(), stand, knee, knee, P3.Ahead, 5).Crushed == null && !Fates.Crushed(Fate.Whole, Doll(), stand, knee, knee, new P3(), 5).Any, "nobody knows from where");
            foreach (var bad in new[] { new byte[] { 64 }, new byte[] { 64, 0 }, new byte[] { 64, 3 }, new byte[] { 64, 1, 99, 0, 0, 0, 0, 0, 0, 100, 0, 0 }, new byte[] { 64, 1, 5, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, new byte[] { 64, 1, 5, 0, 0, 0, 0 } }) { var refused = false; try { Wire.Parse(bad, Fate.Read); } catch (System.IO.InvalidDataException) { refused = true; } Check(refused, "taken: " + BitConverter.ToString(bad)); }
        }
    }
}
