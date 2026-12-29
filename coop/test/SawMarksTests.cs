// Offline tests of what a splitsaw leaves on somebody: how long a cut glows, on which ends, and how the sparks are made fewer.
using System;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("sawmarks")]
        static void SawMarksTests()
        {
            Test("a cut glows for as long as the game says, and along its curve", CutCools);
            Test("a glow stays with its end, whatever is cut, filled or patched later", GlowStays);
            Test("both ends of a cut say where they are, and still do after the next one", GlowPlaced);
            Test("sparks are on for their share of the time, from the first frame on", SparksThinned);
        }

        static void CutCools()
        {
            Func<float, float> curve = t => t < 0.05f ? 0.8f + 4 * t : 1 - (t - 0.05f) / 0.95f; const float lasts = 10;
            Near(CutHeat.Left(0, lasts, curve), 0.8, 1e-5, "at once"); Near(CutHeat.Left(0.5f, lasts, curve), 1, 1e-5, "the brightest"); Near(CutHeat.Left(5.25f, lasts, curve), 0.5, 1e-5, "half way"); Near(CutHeat.Left(10, lasts, curve), 0, 1e-5, "the end");
            Func<float, float> on = t => 1; Check(CutHeat.Left(10, lasts, on) == 1 && CutHeat.Left(10.01f, lasts, on) == 0, "over at the game's time, whatever the curve says there"); Check(CutHeat.Left(-0.01f, lasts, on) == 0, "not before it is made");
            Check(CutHeat.Left(100 - ShapePart.Cold, lasts, on) == 0 && CutHeat.Left(float.NaN, lasts, on) == 0, "what was never hot"); Check(CutHeat.Left(0, 0, on) == 0, "no time was found"); Check(CutHeat.Left(1, lasts, t => 1.5f) == 1 && CutHeat.Left(1, lasts, t => -1) == 0 && CutHeat.Left(1, lasts, t => float.NaN) == 0, "never more than all of it, and never less than none");
        }

        static void GlowStays()
        {
            var body = Person(); var suit = Handed(); Check(suit.Parts.All(p => p.Since == ShapePart.Cold), "a whole suit is cold"); int arm = Bones.RightElbow, leg = Bones.LeftKnee;
            Func<BodyShape, int, Wounded[]> off = (s, bone) => { var way = body.SkinAt[bone + 1] - body.SkinAt[bone]; return Wound.Off(body, s, bone, body.SkinTurned[bone].Back * way.Unit, way.Length * 0.5f); };
            var one = off(suit, arm)[1].Shape; var hot = one.Parts.Length - 1; Check(one.Parts[hot].Since == ShapePart.Cold, "a cut is cold until somebody says what made it"); one.Parts[hot].Since = 12;
            Func<BodyShape, bool> only = s => s.Parts[hot].Since == 12 && s.Parts.Where((p, i) => i != hot).All(p => p.Since == ShapePart.Cold);
            Check(only(Section.Fill(one, Inside())), "it gets its bones"); foreach (var half in off(one, leg)) Check(only(half.Shape), "another limb goes"); foreach (var half in Wound.InTwo(body, one, body.Standing, P3.Up, body.SkinAt[Bones.Spine1].Y)) Check(only(half.Shape), "in two");
            var hole = Wound.Hole(body, one, Bones.Spine2, new P3(0, 0.05f, 0.5f), -P3.Ahead, 0.025f); Check(hole != null && only(hole.Shape), "a hole"); foreach (var piece in Wound.Torn(body, one, new[] { Bones.LeftShoulder, Bones.RightKnee })) Check(only(piece.Shape), "torn");
            var kit = SuitPatch.Make(body, one, new[] { new Opening { Number = ShapePart.Never, Bone = arm, At = body.SkinTurned[arm].Back * ((body.SkinAt[arm + 1] - body.SkinAt[arm]) * 0.5f), Way = body.SkinTurned[arm].Back * (body.SkinAt[arm + 1] - body.SkinAt[arm]).Unit } }); Check(kit != null && only(kit.Shape), "a kit's cap goes over it");
        }

        static void GlowPlaced()
        {
            var body = Person(); var suit = Handed(); int arm = Bones.RightElbow, leg = Bones.LeftKnee; Func<ShapePart, P3> place = end => body.SkinAt[end.Bone] + body.SkinTurned[end.Bone] * end.Middle;
            Func<BodyShape, int, Wounded[]> off = (s, bone) => { var way = body.SkinAt[bone + 1] - body.SkinAt[bone]; return Wound.Off(body, s, bone, body.SkinTurned[bone].Back * way.Unit, way.Length * 0.5f); }; Func<int, P3> half = bone => (body.SkinAt[bone] + body.SkinAt[bone + 1]) * 0.5f;
            var one = off(suit, arm); var hot = suit.Parts.Length; CutHeat.Light(body, one, hot, 12); foreach (var piece in one) { var end = piece.Shape.Parts[hot]; Check(end.Since == 12 && end.Bone == arm && (place(end) - half(arm)).Length < 0.03f, "each end is where the arm was cut, on its bone"); }
            // The next one leaves the first where it is, and lights only its own.
            var rest = one[1].Shape; var two = off(rest, leg); CutHeat.Light(body, two, rest.Parts.Length, 15); foreach (var piece in two) { var end = piece.Shape.Parts.Last(); Check(end.Since == 15 && end.Bone == leg && (place(end) - half(leg)).Length < 0.03f, "the leg's ends"); }
            Check(two.Any(p => p.Shape.Parts[hot].Count > 0), "the arm's end is still on one of them"); foreach (var s in two.Select(p => p.Shape).Concat(two.Select(p => Section.Fill(p.Shape, Inside())))) { var end = s.Parts[hot]; Check(end.Since == 12 && end.Bone == arm && (place(end) - half(arm)).Length < 0.03f, "the arm's end stays, also with its bones"); }
            var height = body.SkinAt[Bones.Spine1].Y + 0.05f; var halves = Wound.InTwo(body, suit, body.Standing, P3.Up, height); CutHeat.Light(body, halves, hot, 3); foreach (var piece in halves) { var at = place(piece.Shape.Parts[hot]); Check(Math.Abs(at.Y - height) < 0.03f && Math.Abs(at.X) < 0.05f, "in the middle of a waist: " + at.X + " " + at.Y); }
            // Through the waist and the one arm that hangs beside it: the place is in the trunk, and not on the way to where that arm is on the resting suit.
            var pose = Hanging(); var stands = new Joints(body); stands.Set(pose); var armed = off(suit, Bones.RightShoulder)[1].Shape; var both = Wound.InTwo(body, armed, pose, P3.Up, stands.At(Bones.Spine1).Y); Check(both != null, "in two, with an arm"); CutHeat.Light(body, both, armed.Parts.Length, 4); var reach = 0f;
            foreach (var piece in both) { var s = piece.Shape; var end = s.Parts.Last(); for (var t = end.First; t < end.First + end.Count; t++) reach = Math.Max(reach, Math.Abs(s.At[s.Tri[t]].X)); Check(Limbs.Of[end.Bone] <= Limbs.Head && Math.Abs(place(end).X) < 0.05f, "in the trunk: " + Bones.Names[end.Bone] + ", " + place(end).X); }
            Check(reach > 0.25f, "no arm was in that cut, so this proves nothing: " + reach);
            var cold = off(suit, arm); CutHeat.Light(body, cold, hot, ShapePart.Cold); Check(cold.All(p => p.Shape.Parts[hot].Since == ShapePart.Cold && p.Shape.Parts[hot].Bone < 0), "one that nothing hot has made says nothing");
        }

        static void SparksThinned()
        {
            var random = new Random(3); var thin = new Thinned();
            foreach (var share in new[] { 0.1f, 0.25f, 0.4f, 0.75f, 1 }) for (var n = 0; n < 50; n++)
            {
                float all = 0, on = 0, longest = 0; thin.Begin();   // the same one again, as the next swing has it
                for (var i = 0; i < 200; i++)
                {
                    var frame = 0.004f + 0.03f * (float)random.NextDouble(); longest = Math.Max(longest, frame); var now = thin.Next(share, frame); all += frame; if (now) on += frame; Check(i > 0 || now, "the first frame has them, at " + share);
                    Check(on >= share * all - longest - 1e-4f && on <= share * all + longest + 1e-4f, "after " + all + " s they were on for " + on + " s, at " + share);
                }
            }
            thin.Begin(); for (var i = 0; i < 20; i++) Check(!thin.Next(0, 0.01f), "none at 0");
        }
    }
}
