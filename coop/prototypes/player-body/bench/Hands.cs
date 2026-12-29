// The suit's hands from close by, and the suit as a file for Cascadeur, both made by the code that the game uses. So what is animated there is what players see.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        // ---- The suit for Cascadeur

        // suit.glb: the T-pose in centimetres, the left hand at +X, no turn on any joint. suit-hands.json: where the glove ends beyond each finger's last joint, which the .glb can't say.
        // They hold the game's shapes, so they stay in local\ like the pictures.
        static void Write(BodyShape[] parts)
        {
            var into = Path.GetDirectoryName(Path.GetFullPath(sOut)); var straight = new Joints(sBody); straight.Set(new BodyPose()); var list = new List<Glb.Part>();
            foreach (var s in parts)
            {
                new Bend(straight).Skin(s, out var at, out var o); var name = s.Parts[0].Name;
                list.Add(new Glb.Part { Name = "SM_Bodysuit_Mesh_" + name, Color = name == "Accesories" ? new P3(0.75f, 0.45f, 0.12f) : name == "Bodysuit" ? new P3(0.42f, 0.38f, 0.32f) : name == "Gloves" ? new P3(0.15f, 0.15f, 0.15f) : new P3(0.65f, 0.65f, 0.7f), At = at, Out = o, Bone = s.Skin.Bone, Weight = s.Skin.Weight, Tri = s.Tri });
            }
            // The pack was never extracted, only written into the first suit.glb. It is stiff and hangs on one bone, so it was taken from there.
            if (File.Exists(Path.Combine(sIn, "ThrusterPack.bin"))) { var pack = Shape("ThrusterPack", out _); var on = Skin.Stiff(pack.At.Length, Bones.Spine3); list.Add(new Glb.Part { Name = "SM_Character_ThrusterPack_Cine", Color = new P3(0.65f, 0.65f, 0.7f), At = pack.At, Out = pack.Out, Bone = on.Bone, Weight = on.Weight, Tri = pack.Tri }); }
            else Console.WriteLine("  suit.glb goes without its thruster pack: there is no ThrusterPack.bin");
            File.WriteAllBytes(Path.Combine(into, "suit.glb"), Glb.Make(Bones.Names.Concat(new[] { "above" }).ToArray(), Bones.Up.Select(u => u < 0 ? Bones.All : u).Concat(new[] { -1 }).ToArray(), sBody.Rest, list));   // it was written for the game's figure, where something is above the pelvis. That one is left out

            Func<P3, string> cm = p => "[" + string.Join(", ", new[] { -p.X, p.Y, p.Z }.Select(v => (v * 100).ToString("0.00", CultureInfo.InvariantCulture))) + "]"; var text = new List<string>();
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand })
            {
                var fingers = new List<string>(); for (var f = 0; f < Bones.Fingers / 3; f++) fingers.Add("    \"" + Bones.Names[hand + 3 + f * 3] + "\": { \"joint\": " + cm(Glove.At(hand + 3 + f * 3)) + ", \"tip\": " + cm(Glove.Tip(hand == Bones.RightHand, f)) + " }");
                text.Add("  \"" + Bones.Names[hand] + "\": {\n" + string.Join(",\n", fingers) + "\n  }");
            }
            File.WriteAllText(Path.Combine(into, "suit-hands.json"), "{\n  \"about\": \"Where the glove ends beyond the last joint of each finger. Centimetres from the hand's joint in the axes of suit.glb: x to the figure's left, y up, z ahead.\",\n" + string.Join(",\n", text) + "\n}\n");
            Console.WriteLine("suit.glb: " + sBody.Rest.Length + " bones less the two that only we use, " + list.Count + " meshes, " + list.Sum(p => p.At.Length) + " points");
        }

        // ---- From close by

        // Bends a finger as a hinge would, towards the palm. bone: its first joint, or the thumb's.
        static void Curl(BodyPose pose, int bone, float a, float b, float c)
        {
            var right = bone > Bones.RightHand; var finger = (bone - (right ? Bones.RightHand : Bones.LeftHand) - 1) / 3; P3 way = Glove.Tip(right, finger) - Glove.At(bone), across = P3.Cross(way, Glove.At(bone + 1) - Glove.At(bone)).Unit;   // its joints lie in one plane
            if ((Q4.About(across, 30) * way).Y > way.Y) across = -across;
            pose.Turn[bone] = Q4.About(across, a); pose.Turn[bone + 1] = Q4.About(across, b); pose.Turn[bone + 2] = Q4.About(across, c);
        }

        static void Fist(BodyPose pose, int hand, float much)
        {
            for (var f = 0; f < 4; f++) Curl(pose, hand + 1 + f * 3, 62 * much, 88 * much, 55 * much);
            Curl(pose, hand + 13, 22 * much, 34 * much, 40 * much);
        }

        static void Hands(BodyShape suit)
        {
            const int Size = 380; var sheet = new Picture(6 * Size, 4 * Size); var whole = suit.Whole().Where(p => p.Kind == SuitPart.Gloves || p.Kind == SuitPart.Pads || p.Kind == SuitPart.Cloth).ToList(); var row = 0;
            foreach (var hand in new[] { Bones.RightHand, Bones.LeftHand })
            {
                var side = hand == Bones.RightHand ? 1 : -1; var column = 0; var views = new[] { new P3(0.12f * side, 0.42f, 0.1f), new P3(0.1f * side, -0.42f, 0.12f) };   // onto the back of the hand, and into the palm
                foreach (var how in new[] { "flat", "loose", "fist", "handle", "thumb", "one finger" })
                {
                    var pose = new BodyPose();
                    switch (how)
                    {
                        case "loose": Fist(pose, hand, 0.35f); break;
                        case "fist": Fist(pose, hand, 1); break;
                        case "handle": Fist(pose, hand, 0.72f); break;
                        case "thumb": Curl(pose, hand + 13, 25, 40, 45); break;
                        case "one finger": Curl(pose, hand + 1, 62, 88, 55); break;
                    }
                    var stands = new Joints(sBody); stands.Set(pose); P3 at = stands.At(hand), look = at + new P3(0.11f * side, -0.02f, 0.03f); var bar = how == "handle" ? Bar(at + new P3(0.125f * side, -0.062f, 0.03f), new P3(0.12f * side, 0, 1).Unit, 0.019f) : null;
                    for (var v = 0; v < 2; v++)
                    {
                        Draw(sheet, column * Size, (row + v) * Size, Size, Size, look + views[v], look, 42, whole, stands); if (bar != null) sheet.Draw(column * Size, (row + v) * Size, Size, Size, look + views[v], LookAt(look + views[v], look), 42, bar.At, bar.Out, bar.Tri, new P3(0.9f, 0.4f, 0.2f));
                    }
                    column++;
                }
                row += 2;
            }
            sheet.Save(Path.Combine(sOut, "hands.png"));
            // What a body costs in each frame grows with its bones. The skin itself is Unity's work, and has as many points and as many weights as before.
            const int Often = 20000; var posed = new BodyPose(); Fist(posed, Bones.LeftHand, 0.5f); var body = new Joints(sBody); for (var i = 0; i < 200; i++) body.Set(posed); var clock = System.Diagnostics.Stopwatch.StartNew(); for (var i = 0; i < Often; i++) body.Set(posed);
            Console.WriteLine("one pose put on all " + Bones.Count + " bones: " + (clock.Elapsed.TotalMilliseconds * 1000 / Often).ToString("F1") + " microseconds");
        }

        // A tool's handle.
        static BodyShape Bar(P3 middle, P3 way, float thick)
        {
            const int Round = 24; P3 x = P3.Cross(way, P3.Up).Unit, y = P3.Cross(x, way); var s = new BodyShape { At = new P3[Round * 2], Out = new P3[Round * 2] }; var tri = new List<int>();
            for (var i = 0; i < Round; i++)
            {
                var a = 2 * Math.PI * i / Round; var o = x * (float)Math.Cos(a) + y * (float)Math.Sin(a); for (var e = 0; e < 2; e++) { s.At[i * 2 + e] = middle + way * (e == 0 ? -0.09f : 0.09f) + o * thick; s.Out[i * 2 + e] = o; }
                int k = (i + 1) % Round * 2, j = i * 2; tri.AddRange(new[] { j, j + 1, k, k, j + 1, k + 1 });
            }
            s.Tri = tri.ToArray(); return s;
        }
    }
}
