// Spike, not shipped: times the slicer on the whole suit and saves the halves for a picture.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static class SliceBench
    {
        // The suit as one mesh, as a body would be once dead.
        public static void Run(Dictionary<string, Bench.Shape> parts, string[] args)
        {
            var at = new List<P3>(); var tri = new List<int>(); var clock = new Stopwatch(); var worst = 0.0;
            foreach (var s in parts.Values) { var o = at.Count; at.AddRange(s.At); tri.AddRange(s.Tri.Select(i => i + o)); }
            P3[] all = at.ToArray(); int[] each = tri.ToArray(); Console.WriteLine("whole suit: " + all.Length + " points, " + each.Length / 3 + " triangles");
            var cuts = new[] { new { N = "waist", D = new P3(0.15f, 1, 0.1f), P = new P3(0, 1.08f, 0) }, new { N = "neck", D = new P3(0, 1, 0.2f), P = new P3(0, 1.56f, 0) }, new { N = "thighs", D = new P3(-0.3f, 1, 0), P = new P3(0, 0.68f, 0) }, new { N = "arm", D = new P3(0.35f, -1, 0), P = new P3(0.33f, 1.14f, -0.05f) }, new { N = "lengthways", D = new P3(1, 0.1f, 0), P = new P3(0.02f, 1, 0) } };
            foreach (var c in cuts)
            {
                var n = c.D * (1 / c.D.Length); Half[] h = null; var times = new List<double>();
                for (var i = 0; i < 12; i++) { clock.Restart(); h = Slicer.Cut(all, each, n, P3.Dot(c.P, n)); times.Add(clock.Elapsed.TotalMilliseconds); }
                times.Sort(); worst = Math.Max(worst, times[6]);
                Console.WriteLine(c.N + ": median " + times[6].ToString("F1") + " ms, first " + times.Max().ToString("F1") + " ms; halves " + h[0].At.Count + " and " + h[1].At.Count + " points, new " + h[0].Old.Count(k => k < 0) + ", cap " + h[0].Cap.Count / 3 + " triangles");
                using (var w = new BinaryWriter(File.Create(Path.Combine(Bench.Dir, "cut-" + c.N + ".bin")))) foreach (var s in h) { Put(w, s.At, s.Skin); Put(w, s.CapAt, s.Cap); }
            }
            var line = new P3(0.25f, -0.1f, -1); line = line * (1 / line.Length); var hole = Slicer.Hole(all, each, new P3(0.12f, 0.74f, 0.4f), line, 0.8f, 0.035f); var took = new List<double>();
            for (var i = 0; i < 12; i++) { clock.Restart(); hole = Slicer.Hole(all, each, new P3(0.12f, 0.74f, 0.4f), line, 0.8f, 0.035f); took.Add(clock.Elapsed.TotalMilliseconds); }
            took.Sort(); Console.WriteLine("hole through a thigh: median " + took[6].ToString("F1") + " ms");
            // The lining has to face the middle of the hole, or the game doesn't draw it.
            var inward = 0; var first = new P3(0.12f, 0.74f, 0.4f); for (var i = 0; i < hole.Cap.Count; i += 3) { P3 a = hole.CapAt[hole.Cap[i]], b = hole.CapAt[hole.Cap[i + 1]], c = hole.CapAt[hole.Cap[i + 2]]; var d = a - first; if (P3.Dot(P3.Cross(b - a, c - a), first + line * P3.Dot(d, line) - a) > 0) inward++; }
            Console.WriteLine("lining: " + inward + " of " + hole.Cap.Count / 3 + " triangles face the hole" + (inward == hole.Cap.Count / 3 ? " PASS" : " FAIL"));
            using (var w = new BinaryWriter(File.Create(Path.Combine(Bench.Dir, "cut-hole.bin")))) { Put(w, hole.At, hole.Skin); Put(w, hole.CapAt, hole.Cap); }
        }
        static void Put(BinaryWriter w, List<P3> at, List<int> tri) { w.Write(at.Count); w.Write(tri.Count / 3); foreach (var p in at) { w.Write(p.X); w.Write(p.Y); w.Write(p.Z); } foreach (var i in tri) w.Write(i); }
    }
}
