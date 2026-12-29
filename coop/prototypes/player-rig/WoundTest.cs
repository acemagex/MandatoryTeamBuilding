// Spike, not shipped: are both halves of a sawn body free of the other half's bones? Runs outside the game on the shapes in local\proto, against the built ShipCoop.dll.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace ShipCoop
{
    static class WoundTest
    {
        static int Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var name = new AssemblyName(e.Name).Name + ".dll"; foreach (var d in args.Skip(1)) if (File.Exists(Path.Combine(d, name))) return Assembly.LoadFrom(Path.Combine(d, name)); return null; };
            return Run(args[0]);
        }

        static int Run(string dir)
        {
            var names = new List<string>(); var up = new List<int>(); using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, "rig.bin")))) { var n = r.ReadInt32(); for (var i = 0; i < n; i++) { up.Add(r.ReadInt32()); names.Add(System.Text.Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32()))); r.ReadBytes(4 * 32); } }
            var at = new List<P3>(); var o = new List<Vector3>(); var tri = new List<int>(); var w = new List<BoneWeight>(); var starts = new List<int>();
            foreach (var part in new[] { "Bodysuit", "Accesories", "Helmet", "Gloves", "Chestplate" })
            {
                int n, t, first = at.Count;
                using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, part + ".bin")))) { n = r.ReadInt32(); t = r.ReadInt32(); r.ReadInt32(); for (var i = 0; i < n; i++) at.Add(new P3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); for (var i = 0; i < n; i++) o.Add(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle())); starts.Add(tri.Count); for (var i = 0; i < t * 3; i++) tri.Add(r.ReadInt32() + first); }
                using (var r = new BinaryReader(File.OpenRead(Path.Combine(dir, part + ".skin")))) { r.ReadInt32(); var b = new int[n * 4]; var f = new float[n * 4]; for (var i = 0; i < b.Length; i++) b[i] = r.ReadInt32(); for (var i = 0; i < f.Length; i++) f[i] = r.ReadSingle(); for (var i = 0; i < n; i++) w.Add(new BoneWeight { boneIndex0 = b[i * 4], boneIndex1 = b[i * 4 + 1], boneIndex2 = b[i * 4 + 2], boneIndex3 = b[i * 4 + 3], weight0 = f[i * 4], weight1 = f[i * 4 + 1], weight2 = f[i * 4 + 2], weight3 = f[i * 4 + 3] }); }
            }
            var kit = new BodyKit { Names = names.ToArray(), Up = up.ToArray(), Weights = w.ToArray(), Uv = new Vector2[at.Count], Tri = tri.ToArray(), Starts = starts.ToArray() }; var bad = 0;
            foreach (var cut in new[] { new { Name = "waist", Bone = "rig_spine2", Other = "rig_pelvis", Y = 1.12f, X = 0f }, new { Name = "thigh", Bone = "rig_right_knee", Other = "rig_right_hip", Y = 0.6f, X = 0f }, new { Name = "neck", Bone = "rig_head", Other = "rig_spine2", Y = 1.6f, X = 0f } })
            {
                var top = Array.IndexOf(kit.Names, cut.Bone); Func<int, bool> under = i => { while (i >= 0 && i != top) i = kit.Up[i]; return i == top; }; bool[] one = kit.Names.Select((n, i) => under(i)).ToArray(), two = one.Select(x => !x).ToArray(); var above = cut.Name != "thigh";   // a knee is the lower side
                for (var again = 0; again < 3; again++)
                {
                    var clock = Stopwatch.StartNew(); var halves = Slicer.Cut(at.ToArray(), kit.Tri, new P3(0, 1, 0), cut.Y, kit.Starts); var sliced = clock.Elapsed.TotalMilliseconds; var wounds = new[] { Body.Dress(kit, halves[0], o.ToArray(), above ? one : two, Array.IndexOf(kit.Names, above ? cut.Bone : cut.Other)), Body.Dress(kit, halves[1], o.ToArray(), above ? two : one, Array.IndexOf(kit.Names, above ? cut.Other : cut.Bone)) }; if (again < 2) continue;
                    for (var k = 0; k < 2; k++)
                    {
                        var own = (k == 0) == above ? one : two; int foreign = 0, unsure = 0; foreach (var x in wounds[k].Weights) { var b = new[] { x.boneIndex0, x.boneIndex1, x.boneIndex2, x.boneIndex3 }; var f = new[] { x.weight0, x.weight1, x.weight2, x.weight3 }; for (var j = 0; j < 4; j++) if (f[j] > 0 && !own[b[j]]) foreign++; if (Math.Abs(f.Sum() - 1) > 0.001f) unsure++; }
                        var skewed = wounds[k].Out.Count(v => float.IsNaN(v.x) || Math.Abs(v.magnitude - 1) > 0.2f); bad += foreign + unsure; Console.WriteLine(cut.Name + " half " + k + ": " + wounds[k].At.Length + " points, following lost bones " + foreign + ", weights not adding up " + unsure + ", odd normals " + skewed + ", cap " + halves[k].Cap.Count / 3 + " triangles");
                    }
                    Console.WriteLine(cut.Name + ": cut " + sliced.ToString("F1") + " ms, both dressed " + (clock.Elapsed.TotalMilliseconds - sliced).ToString("F1") + " ms");
                }
            }
            Console.WriteLine(bad == 0 ? "PASS" : "FAIL"); return bad == 0 ? 0 : 1;
        }
    }
}
