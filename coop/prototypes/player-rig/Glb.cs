// Spike, not shipped: writes the suit on its skeleton as a .glb for Cascadeur. T-pose, joints without turns of their own, centimetres
// (Cascadeur takes the numbers as they are), helper bones left out. The file holds the game's meshes, so it stays in local/ and is never committed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    public static class Glb
    {
        public sealed class Part { public string Name; public P3 Color; public P3[] At, Out; public int[] Bone; public float[] Weight; public int[] Tri; }   // four bones a point, in the T-pose, metres, as Unity counts

        static readonly string[] sHelpers = { "_twist", "_stretchtracker", "_track", "_base", "_tip" };
        // The bones a clip moves: for every bone of the game its place in that list, or its nearest parent's.
        public static List<int> Moved(string[] names, int[] up, out int[] into)
        {
            var keep = new List<int>(); into = new int[names.Length]; var pelvis = Array.IndexOf(names, "rig_pelvis"); var todo = new Queue<int>(); todo.Enqueue(pelvis); for (var i = 0; i < into.Length; i++) into[i] = -1;
            while (todo.Count > 0)
            {
                var i = todo.Dequeue(); if (sHelpers.Any(h => names[i].Contains(h))) into[i] = into[up[i]]; else { into[i] = keep.Count; keep.Add(i); }
                for (var k = 0; k < names.Length; k++) if (up[k] == i) todo.Enqueue(k);
            }
            return keep;
        }

        static string N(float f) { return f.ToString("0.#####", CultureInfo.InvariantCulture); }
        static string V(P3 p) { return "[" + N(p.X) + "," + N(p.Y) + "," + N(p.Z) + "]"; }

        public static byte[] Make(string[] names, int[] up, P3[] joints, IList<Part> parts)
        {
            const float Unit = 100; int[] into; var keep = Moved(names, up, out into); Func<P3, P3> flip = p => new P3(-p.X, p.Y, p.Z);   // glTF looks at the same body from the other side
            var data = new MemoryStream(); var w = new BinaryWriter(data); var views = new List<string>(); var reads = new List<string>(); var nodes = new List<string>(); var meshes = new List<string>(); var paints = new List<string>();
            Func<Action, int, string, int, string, int, int> put = (write, count, type, component, more, target) => { var from = data.Length; write(); w.Flush(); views.Add("{\"buffer\":0,\"byteOffset\":" + from + ",\"byteLength\":" + (data.Length - from) + (target > 0 ? ",\"target\":" + target : "") + "}"); reads.Add("{\"bufferView\":" + (views.Count - 1) + ",\"componentType\":" + component + ",\"count\":" + count + ",\"type\":\"" + type + "\"" + more + "}"); return reads.Count - 1; };
            Func<int, P3> at = i => flip(joints[i]) * Unit;
            foreach (var i in keep)
            {
                var kids = Enumerable.Range(0, keep.Count).Where(k => keep[k] != i && into[up[keep[k]]] == into[i]).ToArray(); var from = into[i] == 0 ? new P3() : at(keep[into[up[i]]]);
                nodes.Add("{\"name\":\"" + names[i] + "\",\"translation\":" + V(at(i) - from) + (kids.Length > 0 ? ",\"children\":[" + string.Join(",", kids.Select(k => k.ToString()).ToArray()) + "]" : "") + "}");
            }
            var inverse = put(() => { foreach (var i in keep) { var p = at(i); foreach (var f in new[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -p.X, -p.Y, -p.Z, 1 }) w.Write(f); } }, keep.Count, "MAT4", 5126, "", 0);
            foreach (var p in parts)
            {
                P3 low = new P3(1e9f, 1e9f, 1e9f), high = low * -1; foreach (var v in p.At) { var q = flip(v) * Unit; low = new P3(Math.Min(low.X, q.X), Math.Min(low.Y, q.Y), Math.Min(low.Z, q.Z)); high = new P3(Math.Max(high.X, q.X), Math.Max(high.Y, q.Y), Math.Max(high.Z, q.Z)); }
                Action<P3> write = q => { w.Write(q.X); w.Write(q.Y); w.Write(q.Z); }; var n = p.At.Length;
                var place = put(() => { foreach (var v in p.At) write(flip(v) * Unit); }, n, "VEC3", 5126, ",\"min\":" + V(low) + ",\"max\":" + V(high), 34962);
                var normal = put(() => { foreach (var v in p.Out) { var l = v.Length; write(l > 1e-6f ? flip(v) * (1 / l) : new P3(0, 1, 0)); } }, n, "VEC3", 5126, "", 34962);
                // Two bones of the game can end in the same one here, so add those up.
                var bone = new byte[n * 4]; var weight = new float[n * 4];
                for (var i = 0; i < n; i++) { var used = 0; var sum = 0f; for (var k = i * 4; k < i * 4 + 4; k++) { if (p.Weight[k] <= 0) continue; var b = (byte)Math.Max(0, into[p.Bone[k]]); var j = 0; while (j < used && bone[i * 4 + j] != b) j++; if (j == used) bone[i * 4 + used++] = b; weight[i * 4 + j] += p.Weight[k]; sum += p.Weight[k]; } for (var j = 0; j < used; j++) weight[i * 4 + j] /= sum; }
                var bones = put(() => w.Write(bone), n, "VEC4", 5121, "", 34962); var weights = put(() => { foreach (var f in weight) w.Write(f); }, n, "VEC4", 5126, "", 34962);
                var tri = put(() => { for (var t = 0; t < p.Tri.Length; t += 3) { w.Write(p.Tri[t]); w.Write(p.Tri[t + 2]); w.Write(p.Tri[t + 1]); } }, p.Tri.Length, "SCALAR", 5125, "", 34963);
                paints.Add("{\"name\":\"" + p.Name + "\",\"pbrMetallicRoughness\":{\"baseColorFactor\":[" + N(p.Color.X) + "," + N(p.Color.Y) + "," + N(p.Color.Z) + ",1],\"metallicFactor\":0,\"roughnessFactor\":0.8}}");
                nodes.Add("{\"name\":\"" + p.Name + "\",\"mesh\":" + meshes.Count + ",\"skin\":0}");
                meshes.Add("{\"name\":\"" + p.Name + "\",\"primitives\":[{\"attributes\":{\"POSITION\":" + place + ",\"NORMAL\":" + normal + ",\"JOINTS_0\":" + bones + ",\"WEIGHTS_0\":" + weights + "},\"indices\":" + tri + ",\"material\":" + (paints.Count - 1) + "}]}");
            }
            var roots = new[] { 0 }.Concat(Enumerable.Range(keep.Count, parts.Count)); Func<IEnumerable<string>, string> list = l => "[" + string.Join(",", l.ToArray()) + "]"; while (data.Length % 4 != 0) w.Write((byte)0); w.Flush();
            var json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"ShipCoop\"},\"scene\":0,\"scenes\":[{\"nodes\":" + list(roots.Select(r => r.ToString())) + "}],\"nodes\":" + list(nodes) + ",\"meshes\":" + list(meshes) + ",\"materials\":" + list(paints) + ",\"skins\":[{\"name\":\"skeleton\",\"skeleton\":0,\"joints\":" + list(Enumerable.Range(0, keep.Count).Select(i => i.ToString())) + ",\"inverseBindMatrices\":" + inverse + "}],\"accessors\":" + list(reads) + ",\"bufferViews\":" + list(views) + ",\"buffers\":[{\"byteLength\":" + data.Length + "}]}";
            while (json.Length % 4 != 0) json += " "; var text = Encoding.ASCII.GetBytes(json); var file = new MemoryStream(); var f2 = new BinaryWriter(file);
            f2.Write(0x46546C67); f2.Write(2); f2.Write((int)(28 + text.Length + data.Length)); f2.Write(text.Length); f2.Write(0x4E4F534A); f2.Write(text); f2.Write((int)data.Length); f2.Write(0x004E4942); f2.Write(data.ToArray()); f2.Flush(); return file.ToArray();
        }
    }
}
