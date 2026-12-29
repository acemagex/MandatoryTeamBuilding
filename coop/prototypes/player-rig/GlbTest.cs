// Spike, not shipped: makes the suit for Cascadeur without the game, from shapes dumped to local\proto. The game run makes the same file from the game itself.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static class GlbTest
    {
        // folder of the shapes, T-pose (name and a 4x4 matrix by rows, one bone a line), the file to write
        static void Main(string[] a)
        {
            Bench.Dir = a[0]; Bench.LoadRig(); var pose = File.ReadAllLines(a[1]).Select(l => l.Split(' ')).ToDictionary(p => p[0], p => p.Skip(1).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray()); var t = Bench.Names.Select(n => pose[n]).ToArray();
            var parts = new List<Glb.Part>();
            foreach (var n in new[] { "Bodysuit", "Accesories", "Chestplate", "Gloves", "Helmet" })
            {
                var s = Bench.Load(n); s.Skin = new Skin(s.At.Length); using (var r = new BinaryReader(File.OpenRead(Path.Combine(a[0], n + ".skin")))) { r.ReadInt32(); for (var i = 0; i < s.Skin.Bone.Length; i++) s.Skin.Bone[i] = r.ReadInt32(); for (var i = 0; i < s.Skin.Weight.Length; i++) s.Skin.Weight[i] = r.ReadSingle(); }
                Bench.Pose(s, Bench.Fit, t); parts.Add(new Glb.Part { Name = n, Color = Color(n), At = s.At, Out = s.Out, Bone = s.Skin.Bone, Weight = s.Skin.Weight, Tri = s.Tri });
            }
            var file = Glb.Make(Bench.Names, Bench.Up, t.Select(m => new P3(m[3], m[7], m[11])).ToArray(), parts); File.WriteAllBytes(a[2], file); Console.WriteLine(a[2] + ": " + file.Length / 1024 + " KB, " + parts.Sum(p => p.At.Length) + " points");
        }
        public static P3 Color(string part) { return part.Contains("Accesories") ? new P3(0.75f, 0.45f, 0.12f) : part.Contains("Chestplate") ? new P3(0.7f, 0.7f, 0.72f) : part.Contains("Gloves") ? new P3(0.15f, 0.15f, 0.15f) : part.Contains("Helmet") ? new P3(0.6f, 0.6f, 0.65f) : new P3(0.42f, 0.38f, 0.32f); }
    }
}
