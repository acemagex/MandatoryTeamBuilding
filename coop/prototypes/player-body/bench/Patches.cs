// The grey patches and caps of a patch kit, on the real suit (src/Core/Body/SuitPatch.cs): how they look, how long they take, and how much of a wound can still be seen from anywhere around it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        // A column for each wound. From above: open, closed, closed from where the beam came out, and closed with the body bent. The last two columns are the player's own view, open and closed.
        static void Patches(BodyShape suit)
        {
            const int Size = 360; var hanging = Pose("hanging"); var bent = Pose("knees up"); bent.Reach(Bones.RightShoulder, bent.At(Bones.RightShoulder) + new P3(0, 0.05f, 0.4f), -P3.Up); var whole = suit.Whole(); var at = sBody.SkinAt; var clock = new Stopwatch(); var number = 0; var rows = new List<Action<Picture, int>>();
            Func<int, float, P3> on = (bone, part) => P3.Mix(at[bone], at[bone + 1], part); var all = suit; var closes = new List<Opening>(); Console.WriteLine("patches, on one thread:");

            Action<string, int, BodyShape, Opening, P3> show = (what, bone, open, one, exit) =>
            {
                clock.Restart(); var made = SuitPatch.Make(sBody, open, new[] { one }); var ms = clock.ElapsedMilliseconds; if (made == null) { Console.WriteLine("  " + what + ": NO PATCH"); return; }
                clock.Restart(); var meshes = made.Shape.Whole(made.Same); var points = meshes.Sum(m => m.At.Length); var second = clock.ElapsedMilliseconds; List<PartMesh> before = open.Whole(), after = made.Shape.Whole(); var stump = !(one.Wide > 0);
                P3 In(Joints pose) => pose.At(bone) + pose.Turned(bone) * one.At; P3 Out(Joints pose) => pose.At(bone) + pose.Turned(bone) * exit; P3 Way(Joints pose) => (pose.Turned(bone) * one.Way).Unit * (stump ? -1 : 1);
                // A little from the side, as one looks at it, and not straight along the beam.
                P3 Beside(P3 way) => (P3.Cross(way, Math.Abs(way.Y) < 0.8f ? P3.Up : P3.Right).Unit * 0.45f + P3.Up * 0.25f) * 0.4f;
                rows.Add((sheet, x) =>
                {
                    P3 i = In(hanging), o = Out(hanging), w = Way(hanging), ib = In(bent), wb = Way(bent);
                    Draw(sheet, x, 0, Size, Size, i - w * 0.4f + Beside(w), i, 50, before, hanging); Draw(sheet, x, Size, Size, Size, i - w * 0.4f + Beside(w), i, 50, after, hanging);
                    if (stump) Draw(sheet, x, Size * 2, Size, Size, i - w * 0.1f + Beside(w) * 2, i, 50, after, hanging); else Draw(sheet, x, Size * 2, Size, Size, o + w * 0.4f + Beside(w), o, 50, after, hanging);
                    Draw(sheet, x, Size * 3, Size, Size, ib - wb * 0.4f + Beside(wb), ib, 50, after, bent);
                });
                var said = "";
                foreach (var (name, pose) in new[] { ("hanging", hanging), ("bent", bent) })
                {
                    int was = 0, still = 0;
                    foreach (var end in stump ? new[] { In(pose) } : new[] { In(pose), Out(pose) }) for (var i = 0; i < 27; i++)
                    {
                        var way = new P3(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1); if (way.Length < 0.5f) continue; var eye = end + way.Unit * 0.35f;
                        var dressed = new Picture(150, 150); Draw(dressed, 0, 0, 150, 150, eye, end, 60, whole, pose, new P3(), true); if (dressed.Inside() > 40) continue;   // the eye is in the body there
                        var one1 = new Picture(150, 150); Draw(one1, 0, 0, 150, 150, eye, end, 60, before, pose); was = Math.Max(was, one1.Red()); var two = new Picture(150, 150); Draw(two, 0, 0, 150, 150, eye, end, 60, after, pose); still = Math.Max(still, two.Red());
                    }
                    said += ", " + name + " " + was + " and then " + still;
                }
                Console.WriteLine("  " + what + ": " + ms + " ms and " + second + " ms for " + meshes.Count + " new meshes of " + points + " points. Dots of 22500 that show flesh, open and closed" + said);
            };

            Action<string, int, P3, P3> hole = (what, bone, through, along) =>
            {
                var back = sBody.SkinTurned[bone].Back; P3 way = back * along.Unit, from = back * (through - along.Unit * 0.7f - at[bone]); number++;
                var made = Wound.Hole(sBody, suit, bone, from, way, 0.025f); if (made == null || !SuitAim.Enters(suit, sBody, bone, from, way, 0.5f, out var enters)) { Console.WriteLine("  " + what + ": MISSED"); return; }
                if (!SuitAim.Enters(suit, sBody, bone, from + way * 1.4f, -way, 0.5f, out var leaves)) leaves = enters; made.Shape.Parts.Last().Wound = number; show(what, bone, made.Shape, new Opening { Number = number, Bone = bone, At = enters, Way = way, Wide = 0.025f }, leaves);
                var too = Wound.Hole(sBody, all, bone, from, way, 0.025f); if (too == null) return; for (var p = all.Parts.Length; p < too.Shape.Parts.Length; p++) too.Shape.Parts[p].Wound = number; all = too.Shape; closes.Add(new Opening { Number = number, Bone = bone, At = enters, Way = way, Wide = 0.025f });
            };
            hole("chest", Bones.Spine2, at[Bones.Spine2] + new P3(0.08f, 0.02f, 0), -P3.Ahead); hole("belly, slanted", Bones.Spine1, at[Bones.Spine1], new P3(0.4f, -0.3f, -1)); hole("back, through the pack", Bones.Spine3, at[Bones.Spine3] + new P3(0.05f, -0.1f, 0), P3.Ahead); hole("flank", Bones.Spine1, at[Bones.Spine1] + P3.Up * 0.05f, P3.Right); hole("back, out below the pack", Bones.Spine1, at[Bones.Spine1] + new P3(0.05f, 0, 0), new P3(0, -0.8f, 1));
            hole("head, through the visor", Bones.Head, at[Bones.Head] + P3.Up * 0.05f, -P3.Ahead); hole("upper arm", Bones.RightShoulder, on(Bones.RightShoulder, 0.5f), -P3.Ahead); hole("forearm, at its side", Bones.RightElbow, on(Bones.RightElbow, 0.5f) + P3.Up * 0.045f, -P3.Ahead);
            hole("thigh", Bones.RightHip, on(Bones.RightHip, 0.55f), -P3.Ahead); hole("shin, from the side", Bones.LeftKnee, on(Bones.LeftKnee, 0.4f), P3.Right);

            foreach (var (what, first, part, slant) in new[] { ("forearm off", Bones.RightElbow, 0.45f, 20), ("upper arm off", Bones.LeftShoulder, 0.6f, 30), ("thigh off", Bones.LeftHip, 0.6f, 30), ("shin off, slanted", Bones.RightKnee, 0.6f, 45) })
            {
                var bone = first; var along = sBody.SkinTurned[bone].Back * (at[bone + 1] - at[bone]); var normal = Q4.About(P3.Cross(along.Unit, P3.Ahead).Unit, slant) * along.Unit; number++;
                if (!Wound.Across(sBody, suit, ref bone, along * part, ref normal, out var away) || !Wound.Stump(sBody, bone, normal, away, out var end)) { Console.WriteLine("  " + what + ": MISSED"); continue; }
                var two = Wound.Off(sBody, suit, bone, normal, away); if (two == null) { Console.WriteLine("  " + what + ": MISSED"); continue; } for (var p = suit.Parts.Length; p < two[1].Shape.Parts.Length; p++) two[1].Shape.Parts[p].Wound = number;
                show(what, bone, two[1].Shape, new Opening { Number = number, Bone = bone, At = end, Way = normal }, end);
            }

            var pictures = new Picture((rows.Count + 2) * Size, 4 * Size); for (var x = 0; x < rows.Count; x++) rows[x](pictures, x * Size);
            var closed = SuitPatch.Make(sBody, all, closes);
            if (closed != null) for (var k = 0; k < 2; k++) for (var r = 0; r < 4; r++) { var pose = r % 2 == 0 ? hanging : bent; OwnView.Take(k == 0 ? all : closed.Shape, sEyes, out var seen, out _); var eyes = pose.At(Bones.Head) + pose.Turned(Bones.Head) * (sBody.SkinTurned[Bones.Head].Back * (sEyes - at[Bones.Head])); Draw(pictures, (rows.Count + k) * Size, r * Size, Size, Size, eyes, eyes + (r < 2 ? new P3(0, -1, 0.35f) : new P3(0.25f, -0.7f, 0.7f)), 75, seen, pose); }
            pictures.Save(Path.Combine(sOut, "patches.png"));
        }
    }
}
