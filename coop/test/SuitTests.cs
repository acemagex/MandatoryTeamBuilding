// Tests how a suit gets its weights, what is left out of it, and what players see of themselves. On made-up cloth, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("suit")]
        static void SuitTests()
        {
            Test("a suit follows the body that stands in it", SuitFollows);
            Test("a suit that doesn't fit is refused", SuitRefused);
            Test("points at one place stay together", SeamsStay);
            Test("plates and buckles don't bend", PlatesStiff);
            Test("sleeves are told from ribs", SleevesTold);
            Test("the game's helper bones give their weight away", HelperBones);
            Test("the suit's parts get their weights by their kind", PartsWeighed);
            Test("a strap on the shoulder doesn't follow the head", StrapsWorn);
            Test("the cloth under a shoulder pad follows the pad", () => { ShoulderFollowed(true); ShoulderFollowed(false); });
            Test("torn at the waist, a buckle on the belt goes with the hips and not with a leg", BeltTorn);
            Test("what lies on the cloth moves with it, a buckle on a strap with the strap", LiesOnCloth);
            Test("each arm goes into its own sleeve", ArmsLowered);
            Test("each finger of the glove follows its own three bones", FingersApart);
            Test("the web between two fingers belongs to both", WebShared);
            Test("each finger is where its name says", FingersInOrder);
            Test("the left glove follows the left hand as the right one the right", LeftAsRight);
            Test("a glove without seams, and the plate on it doesn't bend", GloveWhole);
            Test("cloth under a pad goes in, and out where it is deep", ClothTucked);
            Test("the own view leaves out what is in the way", OwnViewClear);
            Test("parts join and come apart again", ShapesJoin);
            Test("tangents point along the picture", TangentsFound);
        }

        // ---- Made-up cloth

        // A flat piece: nx by ny squares from a corner, u and v along its sides. It faces along Cross(u, v).
        static BodyShape Sheet(SuitPart kind, P3 corner, P3 u, P3 v, int nx, int ny, string name = null)
        {
            var n = (nx + 1) * (ny + 1); var s = new BodyShape { At = new P3[n], Out = new P3[n], Side = new float[n * 4], Uv = new float[n * 2], Skin = Skin.Stiff(n, Bones.Spine2), Piece = new int[n], Pieces = 1 }; var tri = new List<int>(); var facing = P3.Cross(u, v).Unit;
            for (var y = 0; y <= ny; y++) for (var x = 0; x <= nx; x++)
            {
                var i = y * (nx + 1) + x; s.At[i] = corner + u * (x / (float)nx) + v * (y / (float)ny); s.Out[i] = facing; s.Uv[i * 2] = x / (float)nx; s.Uv[i * 2 + 1] = y / (float)ny; s.Side[i * 4] = u.Unit.X; s.Side[i * 4 + 1] = u.Unit.Y; s.Side[i * 4 + 2] = u.Unit.Z; s.Side[i * 4 + 3] = 1;
                if (x < nx && y < ny) tri.AddRange(new[] { i, i + 1, i + nx + 2, i, i + nx + 2, i + nx + 1 });
            }
            s.Tri = tri.ToArray(); s.Parts = new[] { new ShapePart { Name = name ?? kind.ToString(), Kind = kind, First = 0, Count = s.Tri.Length } };
            return s;
        }

        // A closed tube through these places, a ring every 2 cm or so, facing out. weigh: what the points of a ring follow.
        static BodyShape Tube(SuitPart kind, P3[] through, float radius, Action<P3, Skin, int> weigh, int corners = 16)
        {
            var rings = new List<P3>(); for (var k = 0; k + 1 < through.Length; k++) { var steps = Math.Max(1, (int)((through[k + 1] - through[k]).Length / 0.02f)); for (var i = 0; i < steps; i++) rings.Add(P3.Mix(through[k], through[k + 1], i / (float)steps)); } rings.Add(through[through.Length - 1]);
            P3 u = P3.Cross(Math.Abs((through[1] - through[0]).Unit.X) < 0.8f ? P3.Right : P3.Ahead, through[1] - through[0]).Unit; var n = rings.Count * corners + 2; var tri = new List<int>();
            var s = new BodyShape { At = new P3[n], Out = new P3[n], Side = new float[n * 4], Uv = new float[n * 2], Skin = new Skin(n), Piece = new int[n], Pieces = 1 };
            for (var r = 0; r < rings.Count; r++)
            {
                var along = (rings[Math.Min(r + 1, rings.Count - 1)] - rings[Math.Max(0, r - 1)]).Unit; var a = u.Across(along).Unit; var b = P3.Cross(along, a);
                for (var c = 0; c < corners; c++)
                {
                    var angle = c * 2 * Math.PI / corners; var o = a * (float)Math.Cos(angle) + b * (float)Math.Sin(angle); var i = r * corners + c; s.At[i] = rings[r] + o * radius; s.Out[i] = o; s.Uv[i * 2] = c / (float)corners; s.Uv[i * 2 + 1] = r * 0.1f; weigh(rings[r], s.Skin, i);
                    if (r + 1 == rings.Count) continue;
                    int next = r * corners + (c + 1) % corners; tri.AddRange(new[] { i, next, next + corners, i, next + corners, i + corners });
                }
            }
            for (var end = 0; end < 2; end++)
            {
                int middle = n - 2 + end, first = end == 0 ? 0 : (rings.Count - 1) * corners; s.At[middle] = rings[end == 0 ? 0 : rings.Count - 1]; s.Out[middle] = (rings[1] - rings[0]).Unit * (end == 0 ? -1 : 1); weigh(s.At[middle], s.Skin, middle);
                for (var c = 0; c < corners; c++) { int i = first + c, k = first + (c + 1) % corners; tri.AddRange(end == 0 ? new[] { middle, k, i } : new[] { middle, i, k }); }
            }
            s.Tri = tri.ToArray(); s.Parts = new[] { new ShapePart { Name = kind.ToString(), Kind = kind, First = 0, Count = s.Tri.Length } }; Relief.Find(s.At, s.Out, s.Uv, s.Tri, s.Side);
            return s;
        }

        // Follows a row of bones: the nearest stretch between two joints, mixed over 6 cm around each joint.
        static Action<P3, Skin, int> Along(P3[] at, params int[] bones)
        {
            return (p, skin, i) =>
            {
                var best = 0; var least = float.MaxValue; var where = 0f;
                for (var k = 0; k < bones.Length; k++)
                {
                    P3 a = at[bones[k]], d = k + 1 < bones.Length ? at[bones[k + 1]] - a : new P3(); var t = d.Length < 1e-4f ? 0 : Math.Max(0, Math.Min(1, P3.Dot(p - a, d) / P3.Dot(d, d))); var far = (p - a - d * t).Length;
                    if (far < least - 1e-5f) { least = far; best = k; where = t * d.Length; }
                }
                var other = best > 0 && where < 0.03f ? best - 1 : best + 1; var left = other < best ? where : best + 1 < bones.Length ? (at[bones[best + 1]] - at[bones[best]]).Length - where : 1;
                var mix = left < 0.03f ? 0.5f - left / 0.06f : 0; skin.Bone[i * 4] = bones[best]; skin.Weight[i * 4] = 1 - mix; if (mix > 0) { skin.Bone[i * 4 + 1] = bones[other]; skin.Weight[i * 4 + 1] = mix; }
            };
        }

        static float Follows(Skin s, int point, int bone) { var w = 0f; for (var k = point * 4; k < point * 4 + 4; k++) if (s.Weight[k] > 0 && s.Bone[k] == bone) w += s.Weight[k]; return w; }
        static void AddsUp(Skin s, string what) { for (var i = 0; i < s.Weight.Length; i += 4) Near(s.Weight[i] + s.Weight[i + 1] + s.Weight[i + 2] + s.Weight[i + 3], 1, 1e-4, what + ", point " + i / 4); }

        static P3[] Legs2() { var r = Person().Rest; return new[] { r[Bones.RightHip], r[Bones.RightKnee], r[Bones.RightFoot] }; }

        // ---- Weights

        static void SuitFollows()
        {
            var at = Person().Rest; var way = Along(at, Bones.RightHip, Bones.RightKnee, Bones.RightFoot); BodyShape inner = Tube(SuitPart.Cloth, Legs2(), 0.06f, way), outer = Tube(SuitPart.Cloth, Legs2(), 0.085f, (p, s, i) => { }); var source = new SkinSource(inner.At, inner.Out, inner.Skin);
            var skin = SkinFit.Make(new Fabric(outer.At, outer.Tri), outer.Out, i => source, 0, 3); AddsUp(skin, "weights");
            for (var i = 0; i < outer.At.Length; i++)
            {
                var y = outer.At[i].Y; if (y > 0.6f) Check(Follows(skin, i, Bones.RightHip) > 0.95f, "the thigh at " + outer.At[i]); else if (y > 0.2f && y < 0.35f) Check(Follows(skin, i, Bones.RightKnee) > 0.95f, "the shin at " + outer.At[i]);
                else if (Math.Abs(y - 0.45f) < 0.01f) Check(Follows(skin, i, Bones.RightHip) > 0.15f && Follows(skin, i, Bones.RightKnee) > 0.15f, "both at the knee");
            }
        }

        static void SuitRefused()
        {
            var inner = Tube(SuitPart.Cloth, Legs2(), 0.06f, (p, s, i) => { s.Bone[i * 4] = 1; s.Weight[i * 4] = 1; }); var source = new SkinSource(inner.At, inner.Out, inner.Skin); var far = Sheet(SuitPart.Cloth, new P3(2, 1, 0), P3.Right * 0.1f, P3.Up * 0.1f, 2, 2); var why = "";
            try { SkinFit.Make(new Fabric(far.At, far.Tri), far.Out, i => source, 0, 1); } catch (InvalidOperationException e) { why = e.Message; } Check(why.Contains("doesn't fit"), "cloth two metres away: " + why);
        }

        static void SeamsStay()
        {
            // Two sheets that meet along a line, with points of their own there, as at a seam in the picture.
            BodyShape a = Sheet(SuitPart.Cloth, new P3(0, 0.5f, 0.1f), P3.Right * 0.1f, P3.Up * 0.1f, 5, 5), b = Sheet(SuitPart.Cloth, new P3(0.1f, 0.5f, 0.1f), P3.Right * 0.1f, P3.Up * 0.1f, 5, 5); var both = BodyShape.Join(new[] { a, b }); var f = new Fabric(both.At, both.Tri);
            Check(f.Count == 72 - 6 && both.At.Length == 72, "six points are one: " + f.Count); Check(f.Pieces().Distinct().Count() == 1, "one piece"); var at = new[] { new P3(0, 0.55f, 0.08f), new P3(0.2f, 0.55f, 0.08f) }; var from = new Skin(2); from.Bone[0] = 1; from.Bone[4] = 2; from.Weight[0] = from.Weight[4] = 1; var source = new SkinSource(at, new[] { P3.Ahead, P3.Ahead }, from);
            var skin = SkinFit.Make(f, both.Out, i => source, 0, 2); for (var i = 0; i < 36; i++) for (var k = 36; k < 72; k++) if (f.Id[i] == f.Id[k]) for (var j = 0; j < 4; j++) Check(skin.Bone[i * 4 + j] == skin.Bone[k * 4 + j] && skin.Weight[i * 4 + j] == skin.Weight[k * 4 + j], "the seam stays shut");
            Check(Follows(skin, 0, 1) > Follows(skin, 0, 2) && Follows(skin, 71, 2) > Follows(skin, 71, 1), "each end follows what is near");
        }

        static void PlatesStiff()
        {
            var at = new[] { new P3(0, 0.55f, 0.08f), new P3(0.1f, 0.55f, 0.08f) }; var from = new Skin(2); from.Bone[0] = 1; from.Bone[4] = 2; from.Weight[0] = from.Weight[4] = 1; var source = new SkinSource(at, new[] { P3.Ahead, P3.Ahead }, from); var plate = Sheet(SuitPart.Pads, new P3(0, 0.5f, 0.1f), P3.Right * 0.1f, P3.Up * 0.1f, 5, 5); var f = new Fabric(plate.At, plate.Tri);
            var stiff = SkinFit.Make(f, plate.Out, i => source, 0.45f, 0); for (var i = 1; i < 36; i++) Near(Follows(stiff, i, 1), Follows(stiff, 0, 1), 1e-5, "all of it alike"); Near(Follows(stiff, 0, 1), 0.5, 0.05, "half and half");
            var soft = SkinFit.Make(f, plate.Out, i => source, 0.1f, 0); Check(Follows(soft, 0, 1) > 0.7f && Follows(soft, 5, 2) > 0.7f, "a larger piece bends");
        }

        static void SleevesTold()
        {
            Action<P3, Skin, int> any = (p, s, i) => { s.Weight[i * 4] = 1; }; var trunk = Tube(SuitPart.Cloth, new[] { new P3(0, 0.9f, 0), new P3(0, 1.4f, 0) }, 0.2f, any); var sleeve = Tube(SuitPart.Cloth, new[] { new P3(0.38f, 0.9f, 0), new P3(0.22f, 1.4f, 0) }, 0.06f, any); var both = BodyShape.Join(new[] { trunk, sleeve }); var f = new Fabric(both.At, both.Tri); var reach = f.Reach(1.27f);
            for (var i = 0; i < both.At.Length; i++) if (both.At[i].Y < 1.25f) Check(reach[i] > 0.35f == i >= trunk.At.Length, "a point at " + both.At[i] + " belongs to something that reaches " + reach[i]);
        }

        static void HelperBones()
        {
            var names = new[] { "root", "rig_pelvis", "rig_right_collarbone", "rig_right_shoulder", "rig_right_collar_shoulder_track", "rig_right_elbow", "rig_right_elbow_stretchtracker", "rig_right_hand", "rig_right_hand_index_base", "rig_right_hand_index1" }; var up = new[] { -1, 0, 1, 2, 2, 3, 3, 5, 7, 8 };
            var map = SuitFit.Map(names, up); Check(map[4].SequenceEqual(new[] { Bones.RightShoulder, Bones.RightCollar }) && map[6].SequenceEqual(new[] { Bones.RightElbow, Bones.RightShoulder }), "the bones between two others"); Check(map[8].SequenceEqual(new[] { Bones.RightHand }) && map[9].SequenceEqual(new[] { Bones.Of("rig_right_hand_index1") }) && map[0].SequenceEqual(new[] { 0 }), "one we don't know goes to the bone it hangs on");
            var skin = new Skin(1); skin.Bone[0] = 6; skin.Weight[0] = 0.6f; skin.Bone[1] = 7; skin.Weight[1] = 0.4f; var made = SuitFit.Fixed(skin, map); Near(Follows(made, 0, Bones.RightElbow), 0.3, 1e-5, "half of it"); Near(Follows(made, 0, Bones.RightShoulder), 0.3, 1e-5, "the other half"); Near(Follows(made, 0, Bones.RightHand), 0.4, 1e-5, "the hand's own");
        }

        // A rough body in two meshes and a suit around it.
        static void PartsWeighed()
        {
            var stands = new Joints(Person()); stands.Set(Person().Standing); stands.All(out var at, out _); var arms = new List<BodyShape>(); var trunk = new List<BodyShape>();
            foreach (var first in new[] { Bones.LeftShoulder, Bones.RightShoulder }) arms.Add(Tube(SuitPart.Cloth, new[] { at[first], at[first + 1], at[first + 2] }, 0.05f, Along(at, first, first + 1, first + 2)));
            var spine = new[] { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.Neck1 }; trunk.Add(Tube(SuitPart.Cloth, spine.Select(b => at[b]).ToArray(), 0.15f, Along(at, spine)));
            foreach (var first in new[] { Bones.LeftHip, Bones.RightHip }) trunk.Add(Tube(SuitPart.Cloth, new[] { at[first], at[first + 1], at[first + 2] }, 0.06f, Along(at, first, first + 1, first + 2)));
            BodyShape arm = BodyShape.Join(arms), rest = BodyShape.Join(trunk); var game = new[] { new GameBody { Arms = true, At = arm.At, Out = arm.Out, Skin = arm.Skin }, new GameBody { At = rest.At, Out = rest.Out, Skin = rest.Skin } };
            // Wide enough to come near the arms that hang beside it: there the nearest skin is an arm's.
            var strap = Sheet(SuitPart.Pads, new P3(0.1f, 1.38f, 0.06f), P3.Right * 0.06f, P3.Up * 0.08f, 3, 3, "strap"); var shoulder = Sheet(SuitPart.Pads, new P3(0.24f, 1.25f, 0.03f), P3.Right * 0.14f, P3.Up * 0.15f, 4, 4, "shoulder");
            var cloth = Tube(SuitPart.Cloth, spine.Select(b => at[b]).ToArray(), 0.23f, (p, s, i) => { }); var glove = Tube(SuitPart.Gloves, new[] { P3.Mix(at[Bones.RightElbow], at[Bones.RightHand], 0.7f), at[Bones.RightHand] }, 0.06f, (p, s, i) => { }); var plate = Sheet(SuitPart.Plate, new P3(-0.1f, 1.2f, 0.14f), P3.Right * 0.2f, P3.Up * 0.2f, 8, 8); var helmet = Sheet(SuitPart.Helmet, new P3(-0.1f, 1.65f, 0.1f), P3.Right * 0.2f, P3.Up * 0.2f, 4, 4); var pack = Sheet(SuitPart.Pack, new P3(-0.1f, 1.2f, -0.3f), P3.Right * 0.2f, P3.Up * 0.2f, 4, 4);
            SuitFit.Weigh(new[] { cloth, glove, plate, helmet, pack, strap, shoulder }, game, Person()); foreach (var s in new[] { cloth, glove, plate, helmet, pack, strap, shoulder }) { AddsUp(s.Skin, s.Parts[0].Name); Check(s.Pieces == 1 && s.Piece.All(p => p == 0), "each is one piece"); }
            for (var i = 0; i < cloth.At.Length; i++) if (cloth.At[i].Y < 1.2f) for (var b = 0; b < Bones.All; b++) if (Bones.IsArm(b)) Check(Follows(cloth.Skin, i, b) <= (cloth.At[i].Y < 1 ? 0 : 0.05f), "ribs don't follow an arm that hangs beside them, at " + cloth.At[i]);
            for (var i = 0; i < glove.At.Length; i++) Check(Follows(glove.Skin, i, Bones.RightElbow) + Follows(glove.Skin, i, Bones.RightHand) > 0.99f, "a glove follows the arm");
            // The game's arm ends at the wrist here, and its last skin follows the forearm as well. What is left for the hand goes to the finger's own bones.
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand })
            {
                var h = hand; var line = new[] { at[h] }.Concat(new[] { 1, 2, 3 }.Select(k => at[h] + Person().SkinTurned[h] * Glove.At(h + k))).ToArray(); var finger = Tube(SuitPart.Gloves, line, 0.012f, (p, s, i) => { }); SuitFit.Weigh(new[] { finger }, game, Person()); AddsUp(finger.Skin, "a finger"); var last = 0;
                for (var i = 0; i < finger.At.Length; i++) if ((finger.At[i] - line[3]).Length < 0.013f) { last++; var held = 1 - Follows(finger.Skin, i, hand - 1); Check(held > 0.3f && Follows(finger.Skin, i, hand + 2) + Follows(finger.Skin, i, hand + 3) > 0.95f * held, "the end of a finger bends with it, at " + finger.At[i]); } Check(last >= 16, "its end was looked at: " + last);
            }
            for (var i = 1; i < plate.At.Length; i++) for (var k = 0; k < 4; k++) { Near(plate.Skin.Weight[i * 4 + k], plate.Skin.Weight[k], 1e-5, "the plate is stiff"); Check(plate.Skin.Bone[i * 4 + k] == plate.Skin.Bone[k], "and all of it on the same bones"); }
            Func<Skin, int, float> share = (s, i) => Enumerable.Range(0, Bones.All).Where(Bones.IsArm).Sum(b => Follows(s, i, b)); for (var i = 0; i < strap.At.Length; i++) Check(share(strap.Skin, i) == 0, "a strap doesn't follow the arm at all"); for (var i = 0; i < shoulder.At.Length; i++) Check(share(shoulder.Skin, i) > 0.3f, "a shoulder pad does: " + share(shoulder.Skin, i));
            Check(Follows(helmet.Skin, 3, Bones.Head) == 1 && Follows(pack.Skin, 3, Bones.Spine3) == 1, "helmet and pack each follow one bone"); Check(SuitFit.Kind("SM_Bodysuit_Mesh_Accesories") == SuitPart.Pads && SuitFit.Kind("SM_Bodysuit_Mesh_Bodysuit") == SuitPart.Cloth && SuitFit.Kind("SM_Bodysuit_Mesh_Chestplate") == SuitPart.Plate, "the names of the parts");
        }

        // Two bones for a point.
        static void Two(Skin s, int i, int one, float much, int other) { s.Bone[i * 4] = one; s.Weight[i * 4] = much; s.Bone[i * 4 + 1] = other; s.Weight[i * 4 + 1] = 1 - much; }

        // The same on the other side of the body.
        static BodyShape Mirrored(BodyShape s)
        {
            for (var i = 0; i < s.At.Length; i++) { s.At[i] = new P3(-s.At[i].X, s.At[i].Y, s.At[i].Z); s.Out[i] = new P3(-s.Out[i].X, s.Out[i].Y, s.Out[i].Z); s.Side[i * 4] *= -1; s.Side[i * 4 + 3] *= -1; }
            for (var t = 0; t < s.Tri.Length; t += 3) { var other = s.Tri[t + 1]; s.Tri[t + 1] = s.Tri[t + 2]; s.Tri[t + 2] = other; }
            return s;
        }

        // A flat body that faces ahead. arms: which of the game's two meshes it is.
        static GameBody Skinned(bool arms, BodyShape s, Action<P3, Skin, int> weigh) { var skin = new Skin(s.At.Length); for (var i = 0; i < s.At.Length; i++) weigh(s.At[i], skin, i); return new GameBody { Arms = arms, At = s.At, Out = s.Out, Skin = skin }; }

        // The game's skin turns with the head beside the neck, and with the pelvis up to the chest. A strap must do neither: the head would pull it off the shoulder, and with the pelvis it has more bones than fit.
        static void StrapsWorn()
        {
            var game = new[] { Skinned(false, Sheet(SuitPart.Cloth, new P3(-0.1f, 0.8f, 0), P3.Right * 0.3f, P3.Up * 0.78f, 12, 32), (p, s, i) => Two(s, i, p.Y > 1.45f ? Bones.Head : Bones.Pelvis, p.Y > 1.5f ? 0.7f : p.Y > 1.45f ? 0.8f : 0.5f, p.Y > 1.5f ? Bones.Neck1 : p.Y > 1.45f ? Bones.Spine3 : Bones.Spine1)), Skinned(true, Sheet(SuitPart.Cloth, new P3(0.3f, 1.2f, 0), P3.Right * 0.1f, P3.Up * 0.3f, 4, 12), (p, s, i) => Two(s, i, Bones.RightShoulder, 1, 0)) };
            BodyShape strap = Sheet(SuitPart.Pads, new P3(0.02f, 0.82f, 0.03f), P3.Right * 0.06f, P3.Up * 0.74f, 3, 37), cloth = Sheet(SuitPart.Cloth, new P3(-0.1f, 0.82f, 0.015f), P3.Right * 0.3f, P3.Up * 0.74f, 12, 37); BodyShape buckle = Sheet(SuitPart.Pads, new P3(0.12f, 1.545f, 0.03f), P3.Right * 0.01f, P3.Up * 0.01f, 1, 1); SuitFit.Weigh(new[] { cloth, strap, buckle }, game, Person()); AddsUp(strap.Skin, "the strap"); AddsUp(buckle.Skin, "a buckle where all skin belongs to the head"); int high = 0, low = 0;
            for (var i = 0; i < strap.At.Length; i++)
            {
                var y = strap.At[i].Y; Check(Follows(strap.Skin, i, Bones.Head) + Follows(strap.Skin, i, Bones.Neck1) + Follows(strap.Skin, i, Bones.Neck2) == 0, "a strap doesn't turn with the head, at " + strap.At[i]);
                if (y > 1.25f) { high++; Check(Follows(strap.Skin, i, Bones.Pelvis) == 0, "nor on the chest with the pelvis, at " + strap.At[i]); } if (y < 0.87f) { low++; Check(Follows(strap.Skin, i, Bones.Pelvis) > 0.4f, "but at the belt it does"); }
            }
            Check(high > 9 && low > 5, "both ends were seen"); var pad = Sheet(SuitPart.Pads, new P3(0.02f, 1.4f, 0.03f), P3.Right * 0.4f, P3.Up * 0.16f, 10, 8); SuitFit.Weigh(new[] { pad }, game, Person()); AddsUp(pad.Skin, "a shoulder pad");
            for (var i = 0; i < pad.At.Length; i++) Check(Follows(pad.Skin, i, Bones.Head) + Follows(pad.Skin, i, Bones.Neck1) == 0, "nor does a shoulder pad, at " + pad.At[i]);
            Check(Enumerable.Range(0, cloth.At.Length).Where(i => cloth.At[i].Y > 1.54f).All(i => Follows(cloth.Skin, i, Bones.Head) > 0.6f), "the cloth at the neck still follows the head");
        }

        // Chest and arm meet at x 0.16. Pad and cloth even that out over different ways, so each by itself they would slide through each other.
        static void ShoulderFollowed(bool right)
        {
            var side = right ? 1 : -1; var shoulder = right ? Bones.RightShoulder : Bones.LeftShoulder; Func<SuitPart, P3, P3, P3, int, int, BodyShape> flat = (kind, corner, u, v, nx, ny) => { var s = Sheet(kind, corner, u, v, nx, ny); return right ? s : Mirrored(s); };
            const float Gap = 0.015f; var game = new[] { Skinned(false, flat(SuitPart.Cloth, new P3(-0.22f, 1.2f, 0), P3.Right * 0.37f, P3.Up * 0.38f, 37, 38), (p, s, i) => Two(s, i, Bones.Spine3, 1, 0)), Skinned(true, flat(SuitPart.Cloth, new P3(0.17f, 1.2f, 0), P3.Right * 0.37f, P3.Up * 0.38f, 37, 38), (p, s, i) => Two(s, i, shoulder, 1, 0)) };
            Func<BodyShape> made = () => BodyShape.Join(new[] { flat(SuitPart.Cloth, new P3(-0.2f, 1.28f, 0.02f), P3.Right * 0.36f, P3.Up * 0.3f, 18, 15), flat(SuitPart.Cloth, new P3(0.16f, 1.28f, 0.02f), P3.Right * 0.36f, P3.Up * 0.3f, 18, 15) }); BodyShape alone = made(), cloth = made();
            // Two straps, which only follow the chest: one far from the pad, where the cloth stays as it is, and one on top of it.
            BodyShape pad = flat(SuitPart.Pads, new P3(0.04f, 1.36f, 0.02f + Gap), P3.Right * 0.36f, P3.Up * 0.16f, 9, 4), both = BodyShape.Join(new[] { pad, flat(SuitPart.Pads, new P3(-0.18f, 1.3f, 0.02f + Gap), P3.Right * 0.05f, P3.Up * 0.26f, 2, 10), flat(SuitPart.Pads, new P3(0.24f, 1.3f, 0.03f + Gap), P3.Right * 0.05f, P3.Up * 0.26f, 2, 10) });
            SuitFit.Weigh(new[] { alone }, game, Person()); SuitFit.Weigh(new[] { both, cloth }, game, Person()); AddsUp(cloth.Skin, "the cloth"); int under = 0, beside = 0, far = 0, fading = 0; var apart = 0f; Func<BodyShape, int, float> arm = (s, i) => Follows(s.Skin, i, shoulder);
            Func<P3, float> above = p => { float x = Math.Max(0, Math.Min(9, (p.X * side - 0.04f) / 0.04f)), y = Math.Max(0, Math.Min(4, (p.Y - 1.36f) / 0.04f)); int a = Math.Min(8, (int)x), b = Math.Min(3, (int)y); x -= a; y -= b; Func<int, int, float> at = (u, v) => arm(both, v * 10 + u); return (at(a, b) * (1 - x) + at(a + 1, b) * x) * (1 - y) + (at(a, b + 1) * (1 - x) + at(a + 1, b + 1) * x) * y; };
            for (var i = 0; i < cloth.At.Length; i++)
            {
                var p = cloth.At[i]; var beyond = Math.Max(Math.Max(0.04f - p.X * side, p.X * side - 0.4f), Math.Max(1.36f - p.Y, p.Y - 1.52f)); float now = arm(cloth, i), was = arm(alone, i), pads = above(p);
                if (beyond < -0.001f) { under++; apart = Math.Max(apart, Math.Abs(was - pads)); Near(now, pads, 0.05, "under the pad the cloth follows it, at " + p); }
                else if (beyond > 0.075f) { far++; Near(now, was, 1e-5, "far from the pad nothing changes, at " + p); }
                else if (beyond > 0.001f) { beside++; Check(now > Math.Min(was, pads) - 0.05f && now < Math.Max(was, pads) + 0.05f, "beside it is something in between, at " + p); if (beyond > 0.035f && Math.Abs(pads - was) > 0.15f) { fading++; Check(Math.Abs(now - was) < Math.Abs(pads - was) * 0.3f, "4 cm away it is nearly itself again, at " + p + ": " + now); } }
            }
            Check(under > 50 && beside > 50 && far > 50 && fading > 2, "all of them were seen: " + under + ", " + beside + ", " + far + ", " + fading); Check(apart > 0.12f, "without that they would come apart here: " + apart);
            for (var i = 0; i < cloth.At.Length; i++) for (var j = i + 1; j < cloth.At.Length; j++) if ((cloth.At[i] - cloth.At[j]).Length < 1e-5f) Near(arm(cloth, i), arm(cloth, j), 1e-6, "a seam stays closed");
        }

        // Above the belt what is worn follows the spine, and a little of a thigh. Once the lower half has no spine, that little must not be all that a buckle follows.
        static void BeltTorn()
        {
            var game = new[] { Skinned(false, Sheet(SuitPart.Cloth, new P3(-0.2f, 0.7f, 0.12f), P3.Right * 0.4f, P3.Up * 0.7f, 20, 35), (p, s, i) => { Two(s, i, Bones.Pelvis, 0.5f, Bones.Spine1); s.Weight[i * 4 + 1] = 0.4f; s.Bone[i * 4 + 2] = Bones.RightHip; s.Weight[i * 4 + 2] = 0.1f; }), Skinned(true, Sheet(SuitPart.Cloth, new P3(0.3f, 1.2f, 0), P3.Right * 0.1f, P3.Up * 0.3f, 4, 12), (p, s, i) => Two(s, i, Bones.RightShoulder, 1, 0)) };
            BodyShape cloth = Sheet(SuitPart.Cloth, new P3(-0.2f, 0.72f, 0.13f), P3.Right * 0.4f, P3.Up * 0.66f, 20, 33), buckle = Sheet(SuitPart.Pads, new P3(0.04f, 1.085f, 0.15f), P3.Right * 0.06f, P3.Up * 0.05f, 3, 5); SuitFit.Weigh(new[] { cloth, buckle }, game, Person());
            for (var i = 0; i < buckle.At.Length; i++) { Near(Follows(buckle.Skin, i, Bones.RightHip), 0.1, 0.01, "whole, it follows the thigh a little"); Check(Follows(buckle.Skin, i, Bones.Pelvis) == 0, "and the spine instead of the pelvis"); }
            var torn = Wound.Torn(Person(), BodyShape.Join(new[] { cloth, buckle }), new[] { Bones.Spine1 }); Check(torn != null && torn.Count == 2, "two halves"); var lower = torn[0].Shape; AddsUp(lower.Skin, "the lower half");
            var part = lower.Parts.Single(p => p.Kind == SuitPart.Pads); Check(part.Count > 0, "a piece of the buckle is in the lower half");
            for (var t = part.First; t < part.First + part.Count; t++) { var i = lower.Tri[t]; Check(Follows(lower.Skin, i, Bones.Pelvis) > 0.85f && Follows(lower.Skin, i, Bones.RightHip) < 0.15f, "it goes with the hips, at " + lower.At[i] + ": " + Follows(lower.Skin, i, Bones.RightHip) + " of the thigh"); }
        }

        // The cloth changes from the pelvis to the spine between 0.9 and 1.3 m. A long strap leaves the pelvis at the belt, and so did everything else that is worn: a band came off the belt when the body bent.
        static void LiesOnCloth()
        {
            Func<BodyShape> made = () => Sheet(SuitPart.Cloth, new P3(-0.2f, 0.72f, 0.01f), P3.Right * 0.4f, P3.Up * 0.66f, 20, 33); BodyShape cloth = made(), alone = made();
            var game = new[] { Skinned(false, Sheet(SuitPart.Cloth, new P3(-0.2f, 0.7f, 0), P3.Right * 0.4f, P3.Up * 0.7f, 20, 35), (p, s, i) => Two(s, i, Bones.Pelvis, Math.Max(0, Math.Min(1, (1.3f - p.Y) / 0.4f)), Bones.Spine1)), Skinned(true, Sheet(SuitPart.Cloth, new P3(0.3f, 1.2f, 0), P3.Right * 0.1f, P3.Up * 0.3f, 4, 12), (p, s, i) => Two(s, i, Bones.RightShoulder, 1, 0)) };
            Func<float, float, float, float, float, BodyShape> piece = (x, y, z, wide, high) => Sheet(SuitPart.Pads, new P3(x, y, z), P3.Right * wide, P3.Up * high, 2, Math.Max(2, (int)(high / 0.02f)));
            // The band has a seam. The buckle on it is wider, so it covers 8 points of the cloth itself. The pouch hangs 10 cm away from it. The strap is too long, and the last piece ends above the armpits.
            BodyShape band = BodyShape.Join(new[] { piece(-0.025f, 0.93f, 0.02f, 0.05f, 0.15f), piece(-0.025f, 1.08f, 0.02f, 0.05f, 0.15f) }), disc = piece(0.035f, 1.07f, 0.02f, 0.1f, 0.1f), lower = piece(0.035f, 0.93f, 0.02f, 0.1f, 0.1f), buckle = piece(-0.065f, 1.09f, 0.03f, 0.08f, 0.08f), pouch = piece(0.035f, 1.175f, 0.11f, 0.1f, 0.09f), strap = piece(-0.165f, 0.74f, 0.02f, 0.05f, 0.5f), upper = piece(0.15f, 1, 0.02f, 0.045f, 0.3f); var worn = BodyShape.Join(new[] { band, disc, lower, buckle, pouch, strap, upper });
            SuitFit.Weigh(new[] { alone }, game, Person()); SuitFit.Weigh(new[] { worn, cloth }, game, Person()); AddsUp(worn.Skin, "what is worn"); for (var i = 0; i < cloth.At.Length; i++) Near(Follows(cloth.Skin, i, Bones.Pelvis), Follows(alone.Skin, i, Bones.Pelvis), 1e-6, "the cloth itself stays as it is");
            Func<float, float> below = y => { var at = (y - 0.72f) / 0.02f; var row = Math.Max(0, Math.Min(32, (int)at)); at -= row; return Follows(cloth.Skin, row * 21 + 10, Bones.Pelvis) * (1 - at) + Follows(cloth.Skin, (row + 1) * 21 + 10, Bones.Pelvis) * at; };
            int discs = band.At.Length, lowers = discs + disc.At.Length, buckles = lowers + lower.At.Length, straps = buckles + buckle.At.Length + pouch.At.Length, uppers = straps + strap.At.Length, high = 0;
            for (var i = 0; i < worn.At.Length; i++)
            {
                var y = worn.At[i].Y; var hips = Follows(worn.Skin, i, Bones.Pelvis);
                if (i < discs) Near(hips, below(y), 0.03, "a band bends with the cloth, at " + worn.At[i]);
                else if (i < buckles) { Near(hips, below(i < lowers ? 1.12f : 0.98f), 0.03, "a disc moves with the cloth below it, at " + worn.At[i]); Near(hips, Follows(worn.Skin, i < lowers ? discs : lowers, Bones.Pelvis), 1e-6, "all of it alike"); }
                else if (i < straps) Check(hips == 0, "neither a buckle on the band nor a pouch lies on the cloth, at " + worn.At[i] + ": " + hips);
                else if (i >= uppers) Near(hips, Follows(worn.Skin, uppers, Bones.Pelvis), 1e-6, "one that ends higher stays stiff");
                else if (y > 1.15f && y < 1.22f) { high++; Check(hips < 0.05f && below(y) > 0.15f, "a long strap follows the spine there, at " + worn.At[i] + ": " + hips); }
            }
            Check(high > 5, "the strap was looked at");
        }

        // ---- Hands

        static void ArmsLowered()
        {
            // The game's skeleton with a bone more in each hand, and one of its helpers in between.
            var names = Bones.Names.Concat(new[] { "rig_right_hand_index_base", "rig_left_hand_index_base" }).ToArray(); var up = Bones.Up.Concat(new[] { Bones.RightHand, Bones.LeftHand }).ToArray();
            var at = Person().Rest.Concat(new[] { Person().Rest[Bones.RightHand] + P3.Right * 0.1f, Person().Rest[Bones.LeftHand] - P3.Right * 0.1f }).ToArray(); var turned = names.Select((n, i) => Q4.About(new P3(0.3f, 1, 0.2f).Unit, i * 7)).ToArray();
            SuitFit.Lower(names, up, at, turned, out var stood, out var stands); Func<int, Q4> by = b => stands[b] * turned[b].Back;
            for (var i = 0; i < names.Length; i++)
            {
                if (up[i] >= 0) Near((stood[i] - stood[up[i]]).Length, (at[i] - at[up[i]]).Length, 1e-4, "no bone gets longer: " + names[i]); var q = stands[i]; Near(q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W, 1, 1e-4, "a turn: " + names[i]);
                var arm = i < Bones.All ? Bones.IsArm(i) : true; if (!arm) { Close(stood[i], at[i], 1e-5, "only the arms move: " + names[i]); Near(Q4.Apart(stands[i], turned[i]), 0, 0.05, "or turn"); }
                else if (i >= Bones.All || Bones.IsFinger(i) || i >= Bones.Count) Near(Q4.Apart(by(i), by(up[i])), 0, 0.1, "what hangs on a hand or a forearm comes along: " + names[i]);
            }
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand }) Check(stood[hand].Y < at[hand].Y - 0.2f && stood[hand].X * at[hand].X > 0, "they are lowered: " + stood[hand]);
            // The suit's arms aren't mirror images. By that much they differ in its meshes.
            var apart = new[] { 2, 6, 11 }; for (var k = 0; k < 3; k++) { Q4 r = by(Bones.RightShoulder + k), l = by(Bones.LeftShoulder + k); Near(Q4.Apart(new Q4(l.X, -l.Y, -l.Z, l.W), r), apart[k], 1, "the left one is turned otherwise: " + Bones.Names[Bones.LeftShoulder + k]); }
        }

        // Skin around each finger of a glove, 13 mm from its bones, from the knuckle or the thumb's middle joint to the tip. each: finger, bone of it, how far along that, place and outward.
        static void Around(bool right, Action<int, int, float, P3, P3> each)
        {
            var hand = right ? Bones.RightHand : Bones.LeftHand;
            for (var f = 0; f < 5; f++) for (var k = f == 4 ? 1 : 0; k < 3; k++)
            {
                P3 a = Glove.At(hand + 1 + f * 3 + k), b = k < 2 ? Glove.At(hand + 2 + f * 3 + k) : a + (a - Glove.At(hand + f * 3 + k)).Unit * 0.02f; var way = (b - a).Unit; P3 x = P3.Cross(way, P3.Up).Unit, y = P3.Cross(x, way);
                foreach (var t in new[] { 0.1f, 0.3f, 0.5f, 0.7f, 0.9f }) for (var c = 0; c < 8; c++) { var o = x * (float)Math.Cos(c * Math.PI / 4) + y * (float)Math.Sin(c * Math.PI / 4); each(f, k, t, a + (b - a) * t + o * 0.013f, o); }
            }
        }

        static void FingersApart()
        {
            var seen = 0;
            Around(true, (f, k, t, p, o) =>
            {
                var much = Glove.Share(p, o); Near(much.Sum(), 1, 1e-4, "it adds up"); Check(much.All(w => w >= 0), "none pulls the other way"); var what = "finger " + f + ", bone " + k + " at " + t; seen++;
                // Up to the web the skin belongs to the hand and to both fingers beside it. From there on nothing of a finger may follow another one.
                if (k > 0 || t > 0.6f) Check(much.Skip(1).Where((w, b) => b / 3 != f).Sum() < 0.001f, what + " follows only itself: " + string.Join(" ", much.Select(w => w.ToString("F2"))));
                if (t == 0.5f && (k > 0 || f == 4)) Check(much[1 + f * 3 + k] > 0.95f, what + ": in the middle of a bone the skin follows that one, not by " + much[1 + f * 3 + k]);
                if (k < 2 && t == 0.9f) Check(much[2 + f * 3 + k] > 0.01f && much[2 + f * 3 + k] < 0.6f, what + ": before a joint it begins to follow the next one: " + much[2 + f * 3 + k]);
                if (k == 2) { var folded = Glove.Share(p, -o); Check(folded.Skip(1).Where((w, b) => b / 3 != f).Sum() < 0.001f, what + ": a rim that is folded inwards belongs to it as well"); }
                var other = Glove.Share(p + P3.Right * 0.0005f, o); for (var b = 0; b < much.Length; b++) Near(other[b], much[b], 0.06, "half a millimetre changes little, " + what);
            });
            Check(seen == 14 * 40, "all of them were looked at: " + seen);
            // The ball of the hand is the thumb's root. The heel of the hand and its other edge stay.
            P3 root = Glove.At(Bones.RightHand + 13), middle = Glove.At(Bones.RightHand + 14); var ball = Glove.Share(P3.Mix(root, middle, 0.5f) - P3.Up * 0.02f, -P3.Up); Check(ball[13] > 0.8f && ball[0] < 0.2f, "the ball of the hand: " + ball[13]);
            foreach (var still in new[] { new P3(-0.03f, 0.04f, 0), new P3(0.02f, 0, -0.04f), new P3(0.08f, 0, -0.035f) }) Check(Glove.Share(still, still.Across(P3.Right).Unit)[0] > 0.97f, "the rest of the palm stays with the hand: " + still);
        }

        // The sides of index and middle finger that face each other, 0.6 mm apart where they meet. There the skin turns round, so its two halves look to different fingers.
        static void WebShared()
        {
            var body = Person(); const int Long = 24;
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand })
            {
                var side = hand == Bones.RightHand ? 1 : -1; var web = side > 0 ? Sheet(SuitPart.Gloves, new P3(), P3.Right, P3.Up, Long, 4) : Sheet(SuitPart.Gloves, new P3(), P3.Up, P3.Right, 4, Long); web.Skin = Skin.Stiff(web.At.Length, hand); var far = new float[web.At.Length];
                for (var i = 0; i < web.At.Length; i++)
                {
                    float along = side > 0 ? web.Uv[i * 2] : web.Uv[i * 2 + 1], high = side > 0 ? web.Uv[i * 2 + 1] : web.Uv[i * 2]; far[i] = (along - 0.5f) * 0.08f; var index = far[i] > 0 ? 1 : -1; if (Math.Abs(far[i]) < 1e-4f) index = 0;
                    web.At[i] = body.SkinAt[hand] + body.SkinTurned[hand] * new P3((0.16f + Math.Abs(far[i])) * side, -0.02f + high * 0.015f, 0.0675f + index * 0.0003f + Math.Abs(far[i]) * (index > 0 ? 0.4f : 0.22f));   // the two fingers spread
                    web.Out[i] = body.SkinTurned[hand] * (index == 0 ? P3.Right * side : P3.Ahead * -index);
                }
                Glove.Weigh(web, new Fabric(web.At, web.Tri), body); AddsUp(web.Skin, "a web"); Func<int, int, float> finger = (i, f) => Enumerable.Range(hand + 1 + f * 3, 3).Sum(b => Follows(web.Skin, i, b));
                for (var i = 0; i < web.At.Length; i++) if (Math.Abs(far[i]) > 0.03f) Check(finger(i, far[i] > 0 ? 0 : 1) > 0.95f, "further out each side follows its own finger, at " + far[i] + ": " + finger(i, 0) + " and " + finger(i, 1));
                for (var t = 0; t < web.Tri.Length; t += 3) for (var k = 0; k < 3; k++) { int a = web.Tri[t + k], b = web.Tri[t + (k + 1) % 3]; Check(Math.Abs(finger(a, 0) - finger(b, 0)) < 0.35f, "no step from one point to the next: " + finger(a, 0) + " and " + finger(b, 0) + " at " + far[a]); }
            }
        }

        // The table can be wrong in itself: all other tests ask it where a finger is.
        static void FingersInOrder()
        {
            foreach (var hand in new[] { "rig_right_hand", "rig_left_hand" })
            {
                Func<string, P3> at = bone => Glove.At(Bones.Of(hand + "_" + bone)); var right = hand == "rig_right_hand"; var side = right ? 1 : -1; var row = new[] { "index", "middle", "ring", "pinky" };
                for (var f = 0; f < 4; f++) for (var k = 1; k <= 3; k++) { if (f > 0) Check(at(row[f - 1] + k).Z > at(row[f] + k).Z + 0.01f, "from front to back: " + row[f - 1] + k + ", " + row[f] + k); if (k > 1) Check(at(row[f] + k).X * side > at(row[f] + (k - 1)).X * side + 0.015f, "outwards along the finger: " + row[f] + k); }
                for (var k = 0; k < 3; k++) Check(at("thumb" + k).Y < at("index1").Y && at("thumb" + k).X * side < at("index1").X * side, "the thumb is below and behind: thumb" + k);
                foreach (var name in row.Concat(new[] { "thumb" })) { var last = Bones.Of(hand + "_" + name + (name == "thumb" ? 2 : 3)); var finger = (last - Bones.Of(hand) - 1) / 3; Near((Glove.Tip(right, finger) - Glove.At(last)).Length, 0.027, 0.006, "each has its own tip: " + name); }
            }
        }

        // The same glove on both hands: every point has to follow the same bones as its mirror image.
        static void LeftAsRight()
        {
            var body = Person(); var made = new List<BodyShape>();
            foreach (var hand in new[] { Bones.RightHand, Bones.LeftHand })
            {
                var h = hand; Func<P3, P3> on = p => body.SkinTurned[h] * (h == Bones.RightHand ? p : new P3(-p.X, p.Y, p.Z)); var fingers = new List<BodyShape>();
                for (var f = 0; f < 5; f++) fingers.Add(Tube(SuitPart.Gloves, new[] { 1, 2, 3 }.Select(k => Glove.At(Bones.RightHand + f * 3 + k)).Concat(new[] { Glove.Tip(true, f) }).ToArray(), 0.011f, (p, s, i) => { }));
                var glove = BodyShape.Join(fingers.ToArray()); for (var i = 0; i < glove.At.Length; i++) { glove.At[i] = body.SkinAt[h] + on(glove.At[i]); glove.Out[i] = on(glove.Out[i]); }
                glove.Skin = Skin.Stiff(glove.At.Length, h); Glove.Weigh(glove, new Fabric(glove.At, glove.Tri), body); made.Add(glove);
            }
            for (var i = 0; i < made[0].At.Length; i++) for (var b = 0; b <= Bones.Fingers; b++) Near(Follows(made[1].Skin, i, Bones.LeftHand + b), Follows(made[0].Skin, i, Bones.RightHand + b), 0.01, "bone " + b + " of the hand");
        }

        static void GloveWhole()
        {
            var body = Person();
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand })
            {
                var h = hand; var side = hand == Bones.RightHand ? 1 : -1; Func<P3, P3> on = p => body.SkinAt[h] + body.SkinTurned[h] * p; P3 flat = body.SkinTurned[h] * new P3(0.06f * side, 0, 0), wide = body.SkinTurned[h] * new P3(0, 0, 0.1f);
                // As thick as a finger, with a ring every centimetre, as on the real one.
                P3[] bones = { new P3(-0.04f * side, 0, 0), new P3(0.1f * side, 0, 0), Glove.At(h + 4), Glove.At(h + 5), Glove.At(h + 6), Glove.Tip(side > 0, 1) }; var through = new List<P3>();
                for (var k = 0; k + 1 < bones.Length; k++) { var steps = (int)Math.Ceiling((bones[k + 1] - bones[k]).Length / 0.01f); for (var i = 0; i < steps; i++) through.Add(on(P3.Mix(bones[k], bones[k + 1], i / (float)steps))); }
                through.Add(on(bones[bones.Length - 1])); var glove = Tube(SuitPart.Gloves, through.ToArray(), 0.011f, (p, s, i) => { });
                // The same skin once more, facing a little forward, for the points that a seam has twice.
                var seam = Tube(SuitPart.Gloves, through.ToArray(), 0.011f, (p, s, i) => { }); for (var i = 0; i < seam.At.Length; i++) seam.Out[i] = (seam.Out[i] + flat.Unit * 0.5f).Unit; glove = BodyShape.Join(new[] { glove, seam });
                // It lies on the back of the hand, across the knuckles. The skin of the game's hand: wrongly all on the ring finger, as it was, and a little on the forearm.
                var plate = side > 0 ? Sheet(SuitPart.Gloves, on(new P3(0.095f, 0.025f, -0.02f)), wide, flat, 6, 4) : Sheet(SuitPart.Gloves, on(new P3(-0.095f, 0.025f, -0.02f)), flat, wide, 4, 6);
                var both = BodyShape.Join(new[] { glove, plate }); both.Skin = new Skin(both.At.Length); for (var i = 0; i < both.At.Length; i++) { both.Skin.Bone[i * 4] = h + 10; both.Skin.Weight[i * 4] = 0.75f; both.Skin.Bone[i * 4 + 1] = h - 1; both.Skin.Weight[i * 4 + 1] = 0.25f; }
                var f = new Fabric(both.At, both.Tri); Glove.Weigh(both, f, body); AddsUp(both.Skin, "a glove"); var bent = 0;
                for (var i = 0; i < both.At.Length; i++)
                {
                    Near(Follows(both.Skin, i, h - 1), 0.25, 0.0052, "the forearm keeps its share, but for two shares under 1%, which Pack leaves out"); if (i >= glove.At.Length) Near(Follows(both.Skin, i, h), 0.75, 1e-4, "the plate is stiff, at " + both.At[i]); else if (Follows(both.Skin, i, h + 5) + Follows(both.Skin, i, h + 6) > 0.7f) bent++;
                    Check(Follows(both.Skin, i, h + 10) < 0.5f, "not all on the ring finger any more"); var first = f.First[f.Id[i]]; for (var k = 0; k < 4; k++) Check(both.Skin.Bone[i * 4 + k] == both.Skin.Bone[first * 4 + k] && both.Skin.Weight[i * 4 + k] == both.Skin.Weight[first * 4 + k], "points in one place go together");
                }
                Check(bent > 120, "and the finger bends: " + bent);
            }
        }

        // ---- What isn't drawn

        static void ClothTucked()
        {
            BodyShape cloth = Sheet(SuitPart.Cloth, new P3(-0.15f, 0.4f, 0.1f), P3.Right * 0.3f, P3.Up * 0.3f, 30, 30), pad = Sheet(SuitPart.Pads, new P3(-0.1f, 0.45f, 0.11f), P3.Right * 0.2f, P3.Up * 0.2f, 5, 5); var body = BodyShape.Join(new[] { cloth, pad }); SuitFit.Tuck(body); int hidden = 0, edge = 0;
            for (var i = 0; i < cloth.At.Length; i++)
            {
                var p = cloth.At[i]; var inside = 0.1f - Math.Max(Math.Abs(p.X), Math.Abs(p.Y - 0.55f)); var sunk = (body.At[i] - p).Length; if (inside < -0.001f) Check(sunk == 0 && body.Under[i] < 0, "beside the pad nothing changes at " + p); else if (inside > 0.075f) { Check(body.Under[i] == 1, "deep under it: not drawn"); Near(sunk, SuitFit.SinkMost, 1e-5, "and all the way in"); hidden++; } else { if (inside < 0.03f) Check(body.Under[i] < 0, "near its edge it is still drawn"); if (sunk > 0) { edge++; Check(body.At[i].Z < p.Z, "inwards"); } }
            }
            Check(hidden > 9 && edge > 50, "both were seen: " + hidden + ", " + edge); for (var i = cloth.At.Length; i < body.At.Length; i++) Check((body.At[i] - pad.At[i - cloth.At.Length]).Length == 0, "the pad stays");
            var drawn = body.Whole(); Check(drawn.Count == 2 && drawn[0].Tri.Length < cloth.Tri.Length && drawn[1].Tri.Length == pad.Tri.Length, "less cloth is drawn"); Check(body.Take(0, t => !body.Hidden(t, new bool[2])).Tri.Length == cloth.Tri.Length, "but all of it where the pad isn't");
            // One that lies 3 cm above the cloth: they never touch, and one can look far in under its edge.
            var high = Sheet(SuitPart.Pads, new P3(-0.1f, 0.45f, 0.13f), P3.Right * 0.2f, P3.Up * 0.2f, 5, 5); body = BodyShape.Join(new[] { cloth, high }); SuitFit.Tuck(body); for (var i = 0; i < cloth.At.Length; i++) { var p = cloth.At[i]; Check((body.At[i] - p).Length == 0, "nothing to push in"); if (0.1f - Math.Max(Math.Abs(p.X), Math.Abs(p.Y - 0.55f)) < 0.045f) Check(body.Under[i] < 0, "4 cm in under a high pad the cloth is still there"); }
            // The same with a pad that faces the other way: it doesn't cover anything.
            var back = Sheet(SuitPart.Pads, new P3(0.075f, 0.475f, 0.11f), P3.Right * -0.15f, P3.Up * 0.15f, 5, 5); body = BodyShape.Join(new[] { cloth, back }); SuitFit.Tuck(body); Check(body.Under.All(u => u < 0), "only the outside of a pad covers cloth");
        }

        static void OwnViewClear()
        {
            var eyes = new P3(0, 1.72f, 0.05f); Func<BodyShape, int, BodyShape> on = (s, bone) => { s.Skin = Skin.Stiff(s.At.Length, bone); return s; };
            var body = BodyShape.Join(new[]
            {
                on(Sheet(SuitPart.Cloth, new P3(-0.35f, 0.9f, 0.12f), P3.Right * 0.7f, P3.Up * 0.7f, 70, 70), Bones.Spine2), on(Sheet(SuitPart.Cloth, new P3(0.4f, 0.9f, 0), P3.Right * 0.1f, P3.Up * 0.4f, 5, 5), Bones.RightElbow),
                on(Sheet(SuitPart.Pads, new P3(-0.05f, 1.45f, 0.15f), P3.Right * 0.1f, P3.Up * 0.15f, 3, 3, "collar"), Bones.Spine3), on(Sheet(SuitPart.Pads, new P3(-0.1f, 0.95f, 0.13f), P3.Right * 0.2f, P3.Up * 0.2f, 5, 5, "belt"), Bones.Spine1),
                on(Sheet(SuitPart.Plate, new P3(-0.15f, 1.15f, 0.13f), P3.Right * 0.3f, P3.Up * 0.3f, 5, 5), Bones.Spine2), on(Sheet(SuitPart.Helmet, new P3(-0.1f, 1.6f, 0.2f), P3.Right * 0.2f, P3.Up * 0.2f, 3, 3), Bones.Head),
                on(Sheet(SuitPart.Gloves, new P3(0.4f, 0.7f, 0), P3.Right * 0.1f, P3.Up * 0.1f, 3, 3), Bones.RightHand), on(Sheet(SuitPart.Pack, new P3(-0.15f, 1.1f, -0.3f), P3.Right * 0.3f, P3.Up * 0.4f, 3, 3), Bones.Spine3)
            });
            SuitFit.Tuck(body); OwnView.Take(body, eyes, out var seen, out var cast); Check(seen.Select(m => m.Name).SequenceEqual(new[] { "Cloth", "belt" }), "seen: " + string.Join(", ", seen.Select(m => m.Name))); Check(cast.Select(m => m.Name).SequenceEqual(new[] { "Cloth", "collar", "Plate", "Pack" }), "only a shadow: " + string.Join(", ", cast.Select(m => m.Name)));
            foreach (var m in seen) foreach (var p in m.At) Check((p - eyes).Length >= OwnView.Clear, "nothing near the eyes: " + p);
            var cloth = seen[0]; Check(cloth.Tri.Length > 70 * 70 * 6 * 0.8f && cloth.Tri.Length < 70 * 70 * 6, "most of the cloth: " + cloth.Tri.Length / 3); int under = 0, plate = 0; foreach (var p in cloth.At) { if (Math.Abs(p.X) < 0.03f && Math.Abs(p.Y - 1.05f) < 0.03f) under++; if (Math.Abs(p.X) < 0.08f && p.Y > 1.22f && p.Y < 1.38f) plate++; }
            Check(under == 0, "none under the belt"); Check(plate > 100, "but under the plate, which isn't seen"); OwnView.Take(body, eyes, out seen, out cast, new[] { true, true, true, false, false, true, true, true }); Check(seen.Single().Name == "belt" && cast.Single().Name == "Plate", "parts that need no new mesh are skipped");
            // Pads between two bones, something on the head that isn't the helmet, a large pad near the eyes, the other sleeve.
            Func<BodyShape, float, BodyShape> half = (s, arm) => { s.Skin = new Skin(s.At.Length); for (var i = 0; i < s.At.Length; i++) { s.Skin.Bone[i * 4] = Bones.RightShoulder; s.Skin.Weight[i * 4] = arm; s.Skin.Bone[i * 4 + 1] = Bones.Spine3; s.Skin.Weight[i * 4 + 1] = 1 - arm; } return s; };
            body = BodyShape.Join(new[]
            {
                half(Sheet(SuitPart.Pads, new P3(0.25f, 1.3f, 0), P3.Right * 0.1f, P3.Up * 0.1f, 3, 3, "shoulder"), 0.6f), half(Sheet(SuitPart.Pads, new P3(0.1f, 1.3f, 0.1f), P3.Right * 0.1f, P3.Up * 0.1f, 3, 3, "strap"), 0.4f),
                on(Sheet(SuitPart.Pads, new P3(-0.05f, 1.5f, 0.3f), P3.Right * 0.1f, P3.Up * 0.05f, 3, 3, "chin"), Bones.Head), on(Sheet(SuitPart.Pads, new P3(-0.2f, 1.3f, 0.12f), P3.Right * 0.4f, P3.Up * 0.3f, 60, 50, "large"), Bones.Spine3),
                on(Sheet(SuitPart.Cloth, new P3(-0.5f, 0.9f, 0), P3.Right * 0.1f, P3.Up * 0.4f, 5, 5, "sleeve"), Bones.LeftElbow)
            });
            OwnView.Take(body, eyes, out seen, out cast); Check(seen.Single().Name == "strap" && cast.Single().Name == "large", "seen: " + string.Join(", ", seen.Select(m => m.Name)) + "; only a shadow: " + string.Join(", ", cast.Select(m => m.Name)));
        }

        static void ShapesJoin()
        {
            BodyShape a = Sheet(SuitPart.Cloth, new P3(), P3.Right, P3.Up, 2, 2), b = Sheet(SuitPart.Pads, new P3(0, 0, 1), P3.Right, P3.Up, 3, 1); b.Skin = Skin.Stiff(b.At.Length, Bones.Head); var both = BodyShape.Join(new[] { a, b }); Check(both.Pieces == 2 && both.Parts.Length == 2 && both.Piece[0] == 0 && both.Piece[9] == 1 && both.Under.All(u => u == -1), "two pieces, two parts");
            var back = both.Take(1, null); Check(back.Part == 1 && back.At.Length == b.At.Length && back.Tri.Length == b.Tri.Length && back.Skin.Bone[0] == Bones.Head && back.Kind == SuitPart.Pads, "the second one again"); for (var t = 0; t < b.Tri.Length; t++) { Close(back.At[back.Tri[t]], b.At[b.Tri[t]], 0, "its corners"); Near(back.Uv[back.Tri[t] * 2], b.Uv[b.Tri[t] * 2], 0, "its picture"); }
            Check(both.Take(0, t => false) == null && both.Whole(new[] { true, false }).Single().Part == 1, "nothing left is no mesh");
        }

        static void TangentsFound()
        {
            var s = Sheet(SuitPart.Cloth, new P3(), P3.Right, P3.Up, 3, 3); var side = new float[s.At.Length * 4]; Relief.Find(s.At, s.Out, s.Uv, s.Tri, side); for (var i = 0; i < s.At.Length; i++) { Close(new P3(side[i * 4], side[i * 4 + 1], side[i * 4 + 2]), P3.Right, 1e-4, "the picture's right"); Near(side[i * 4 + 3], P3.Dot(P3.Cross(s.Out[i], P3.Right), P3.Up) < 0 ? -1 : 1, 0, "which way up"); }
            for (var i = 0; i < s.At.Length; i++) s.Uv[i * 2] = 1 - s.Uv[i * 2]; var was = side[3]; Relief.Find(s.At, s.Out, s.Uv, s.Tri, side); for (var i = 0; i < s.At.Length; i++) { Close(new P3(side[i * 4], side[i * 4 + 1], side[i * 4 + 2]), -P3.Right, 1e-4, "a mirrored picture's right"); Near(side[i * 4 + 3], -was, 0, "and the other way up"); }
            Relief.Put(side, 0, P3.Up, new P3(), 1); Near(new P3(side[0], side[1], side[2]).Length, 1, 1e-5, "any direction where the picture has none"); Near(side[1], 0, 1e-5, "along the surface");
        }
    }
}
