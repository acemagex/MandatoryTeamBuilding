// Writes what the mod's code has made of a body as one of our clips, so that prototypes\suit-moves\film.py can draw it: what one sees there is what the game would show.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static partial class Bench
    {
        const int Rate = 30;   // of the clips, as the tools that draw and measure them want it. The bench steps twice as often

        // The eyes stay where they are, as they do in the game when nothing pushes: the hips move instead.
        static void Out(string name, List<Snap> film)
        {
            var file = Path.Combine(sOut, "scenes", name + ".clip"); Directory.CreateDirectory(Path.GetDirectoryName(file)); var each = (int)Math.Round(1 / Frame / Rate); var poses = film.Where((s, i) => i % each == 0).Select(Whole).ToList(); File.WriteAllBytes(file, Packed(poses));
            var back = Clip.Read(name, File.ReadAllBytes(file)); var read = new BodyPose(); float turned = 0, moved = 0;
            for (var f = 0; f < poses.Count; f++) { back.At(f / (float)Rate, read); moved = Math.Max(moved, (read.Move - poses[f].Move).Length); for (var b = 0; b < Bones.Count; b++) turned = Math.Max(turned, Q4.Apart(read.Turn[b], poses[f].Turn[b])); }
            Console.WriteLine("       " + (turned > 0.1f || moved > 0.001f ? "LOOK " : "") + "written to " + file + ": " + poses.Count + " frames, read again at most " + turned.ToString("F2") + " degrees and " + (moved * 1000).ToString("F1") + " mm off");
        }

        // The six poses that the owner has approved for a hole in the belly, as the mod reads them: how far each bends, and where the palms are.
        static void Poses(string file, BodyShape suit)
        {
            var clip = Clip.Read(Path.GetFileNameWithoutExtension(file), File.ReadAllBytes(file)); var pose = new BodyPose(); var j = new Joints(sBody); var whole = suit.Whole(); var sheet = new Picture(6 * 400, 2 * 560); Console.WriteLine(clip.Name + ": " + clip.Frames + " poses. Down, in degrees; and the palms seen from the upper chest, in cm");
            for (var i = 0; i < clip.Frames; i++)
            {
                clip.At(i / (float)clip.Rate, pose); j.Set(pose); Func<int, string> down = b => { Hips.Split(j.Turned(b), out var by, out _, out _); return by.ToString("F0"); };
                j.All(out var all, out _); Func<int, float, string> palm = (b, along) => { var p = j.Turned(Bones.Spine3).Back * ((along < 0 ? all[b + 6] : j.At(b) + j.Turned(b) * P3.Right * (b == Bones.RightHand ? along : -along)) - j.At(Bones.Spine3)) * 100; return p.X.ToString("F0") + " " + p.Y.ToString("F0") + " " + p.Z.ToString("F0"); };
                Console.WriteLine("  " + i + ": hips " + down(Bones.Pelvis) + ", chest " + down(Bones.Spine3) + ", head " + down(Bones.Head) + "; right palm " + palm(Bones.RightHand, 0.085f) + " (wrist " + palm(Bones.RightHand, 0) + ", middle finger's last joint " + palm(Bones.RightHand, -1) + "), left palm " + palm(Bones.LeftHand, 0.085f) + "; hips moved " + (pose.Move.Length * 100).ToString("F1") + " cm");
                var middle = j.At(Bones.Pelvis) + new P3(0, 0.15f, 0.1f); Draw(sheet, i * 400, 0, 400, 560, middle + new P3(0, 0.1f, 3), middle, 40, whole, j); Draw(sheet, i * 400, 560, 400, 560, middle + new P3(3, 0.1f, 0), middle, 40, whole, j);
            }
            sheet.Save(Path.Combine(sOut, "poses.png"));
            // The map of how far out the suit goes, against the suit itself: how deep the forearms are in the trunk. suit-animation has 4.3 (right) and 2.9 cm in pose 0, and at most 1 in the others.
            var clock = System.Diagnostics.Stopwatch.StartNew(); var girth = new Girth(sBody, suit); Say("the map of the suit", clock);
            for (var i = 0; i < clip.Frames; i++)
            {
                clip.At(i / (float)clip.Rate, pose); j.Set(pose); var said = "  " + i + ":";
                foreach (var right in new[] { true, false })
                {
                    Surface(j, whole, right, out var hand, out var fore, out var corner, out _); var real = Inside(j, whole, right);
                    said += (right ? " right" : "; left") + " forearm at most " + (fore.Max(p => girth.Depth(j, Bones.Pelvis, p)) * 100).ToString("F1") + " cm in, " + (100f * fore.Count(p => girth.Depth(j, Bones.Pelvis, p) > 0) / fore.Count).ToString("F0") + "% of it (the suit itself: " + (real[1] * 100).ToString("F0") + "%), hand "
                        + (hand.Max(p => girth.Depth(j, Bones.Pelvis, p)) * 100).ToString("F1") + " cm, " + (100f * hand.Count(p => girth.Depth(j, Bones.Pelvis, p) > 0) / hand.Count).ToString("F0") + "% (" + (real[0] * 100).ToString("F0") + "%)";
                }
                Console.WriteLine(said);
            }
        }

        static BodyPose Whole(Snap s)
        {
            var p = new BodyPose(); p.Copy(s.Pose); p.Turn[Bones.Pelvis] = (s.Turned * s.Pose.Turn[Bones.Pelvis]).Unit; p.Move = s.Hips + sBody.Eyes - sBody.Rest[Bones.Pelvis]; return p;
        }

        // The format is at the top of Clip.cs, and glb2clip.py writes the same.
        static byte[] Packed(List<BodyPose> poses)
        {
            var into = new MemoryStream(); using (var w = new BinaryWriter(into, Encoding.ASCII))
            {
                w.Write(Encoding.ASCII.GetBytes("SCAN")); w.Write((byte)1); w.Write((byte)Rate); w.Write((byte)0); w.Write((ushort)poses.Count); w.Write((byte)Bones.Count);
                for (var b = 0; b < Bones.Count; b++) { w.Write((byte)Bones.Names[b].Length); w.Write(Encoding.ASCII.GetBytes(Bones.Names[b])); }
                foreach (var p in poses)
                {
                    foreach (var by in new[] { p.Move.X, p.Move.Y, p.Move.Z }) w.Write((short)Math.Max(-32767, Math.Min(32767, Math.Round(by / 0.0002f))));
                    foreach (var turn in p.Turn)
                    {
                        var q = new[] { turn.X, turn.Y, turn.Z, turn.W }; var big = 0; for (var i = 1; i < 4; i++) if (Math.Abs(q[i]) > Math.Abs(q[big])) big = i;
                        var small = Enumerable.Range(0, 4).Where(i => i != big).Select(i => (int)Math.Round((q[i] * (q[big] < 0 ? -1 : 1) / 0.70710678f + 1) / 2 * 32767)).Select(v => Math.Max(0, Math.Min(32767, v))).ToArray();
                        w.Write((ushort)(small[0] | big >> 1 << 15)); w.Write((ushort)(small[1] | (big & 1) << 15)); w.Write((ushort)small[2]);
                    }
                }
            }
            return into.ToArray();
        }
    }
}
