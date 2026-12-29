// Spike, not shipped: runs SkinFit and Slicer offline on data dumped from this PC's own copy of the game (local\proto, ignored).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static class Bench
    {
        public sealed class Shape { public P3[] At, Out; public int[] Tri; public Skin Skin; }
        public static string Dir;
        static P3[] Points(BinaryReader r, int n) { var p = new P3[n]; for (var i = 0; i < n; i++) p[i] = new P3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return p; }

        public static Shape Load(string name)
        {
            using (var r = new BinaryReader(new BufferedStream(File.OpenRead(Path.Combine(Dir, name + ".bin")))))
            {
                int n = r.ReadInt32(), t = r.ReadInt32(), w = r.ReadInt32();
                var s = new Shape { At = Points(r, n), Out = Points(r, n), Tri = new int[t * 3] };
                for (var i = 0; i < t * 3; i++) s.Tri[i] = r.ReadInt32();
                if (w == 0) return s;
                s.Skin = new Skin(n);
                for (var i = 0; i < n * 4; i++) s.Skin.Weight[i] = r.ReadSingle();
                for (var i = 0; i < n * 4; i++) s.Skin.Bone[i] = r.ReadInt32();
                return s;
            }
        }

        public static string[] Names; public static int[] Up; public static float[][] Bind, Fit;   // 4x4, by rows
        public static void LoadRig()
        {
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(Dir, "rig.bin"))))
            {
                var n = r.ReadInt32(); Names = new string[n]; Up = new int[n]; Bind = new float[n][]; Fit = new float[n][];
                for (var i = 0; i < n; i++)
                {
                    Up[i] = r.ReadInt32(); Names[i] = Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32()));
                    Bind[i] = Enumerable.Range(0, 16).Select(k => r.ReadSingle()).ToArray(); Fit[i] = Enumerable.Range(0, 16).Select(k => r.ReadSingle()).ToArray();
                }
            }
        }

        // Rigid matrices only.
        static float[] Inverse(float[] m)
        {
            var r = new float[16]; r[15] = 1;
            for (var i = 0; i < 3; i++) { for (var j = 0; j < 3; j++) r[i * 4 + j] = m[j * 4 + i]; r[i * 4 + 3] = -(m[i] * m[3] + m[4 + i] * m[7] + m[8 + i] * m[11]); }
            return r;
        }
        static float[] Times(float[] a, float[] b) { var r = new float[16]; for (var i = 0; i < 4; i++) for (var j = 0; j < 4; j++) for (var k = 0; k < 4; k++) r[i * 4 + j] += a[i * 4 + k] * b[k * 4 + j]; return r; }

        public static void Pose(Shape s, float[][] from, float[][] to)
        {
            var m = from.Select((b, i) => Times(to[i], Inverse(b))).ToArray();
            for (var i = 0; i < s.At.Length; i++)
            {
                P3 p = s.At[i], n = s.Out[i], q = new P3(), o = new P3();
                for (var k = 0; k < 4; k++)
                {
                    var w = s.Skin.Weight[i * 4 + k]; if (w == 0) continue; var a = m[s.Skin.Bone[i * 4 + k]];
                    q += new P3(a[0] * p.X + a[1] * p.Y + a[2] * p.Z + a[3], a[4] * p.X + a[5] * p.Y + a[6] * p.Z + a[7], a[8] * p.X + a[9] * p.Y + a[10] * p.Z + a[11]) * w;
                    o += new P3(a[0] * n.X + a[1] * n.Y + a[2] * n.Z, a[4] * n.X + a[5] * n.Y + a[6] * n.Z, a[8] * n.X + a[9] * n.Y + a[10] * n.Z) * w;
                }
                s.At[i] = q; s.Out[i] = o;
            }
        }

        // The game steers these helpers from its clips. Ours share their weight between the bones they sit between instead.
        public static void DropHelpers(Skin skin)
        {
            var to = new Dictionary<int, int>();
            for (var i = 0; i < Names.Length; i++)
            {
                if (Names[i].EndsWith("_elbow_stretchtracker")) to[i] = Array.IndexOf(Names, Names[i].Replace("_elbow_stretchtracker", "_elbow"));
                if (Names[i].EndsWith("_collar_shoulder_track")) to[i] = Array.IndexOf(Names, Names[i].Replace("_collar_shoulder_track", "_shoulder"));
                if (Names[i].Contains("_hand_") && Names[i].EndsWith("_base")) to[i] = Up[i];
            }
            var more = new List<KeyValuePair<int, float>>();
            for (var i = 0; i < skin.Bone.Length; i += 4)
            {
                var sum = new Dictionary<int, float>();
                for (var k = 0; k < 4; k++)
                {
                    var w = skin.Weight[i + k]; if (w == 0) continue; int b = skin.Bone[i + k], t; float v;
                    if (!to.TryGetValue(b, out t)) { sum.TryGetValue(b, out v); sum[b] = v + w; continue; }
                    if (Names[b].EndsWith("_base")) { sum.TryGetValue(t, out v); sum[t] = v + w; continue; }
                    sum.TryGetValue(t, out v); sum[t] = v + w / 2; var u = Up[t]; sum.TryGetValue(u, out v); sum[u] = v + w / 2;
                }
                var best = sum.OrderByDescending(p => p.Value).Take(4).ToArray(); var total = best.Sum(p => p.Value);
                for (var k = 0; k < 4; k++) { skin.Bone[i + k] = k < best.Length ? best[k].Key : 0; skin.Weight[i + k] = k < best.Length ? best[k].Value / total : 0; }
            }
        }

        static void Save(string name, Skin s)
        {
            using (var w = new BinaryWriter(File.Create(Path.Combine(Dir, name + ".skin"))))
            {
                w.Write(s.Bone.Length / 4); foreach (var b in s.Bone) w.Write(b); foreach (var f in s.Weight) w.Write(f);
            }
        }

        static SkinSource Join(params Shape[] all)
        {
            var skin = new Skin(all.Sum(s => s.At.Length)); var o = 0;
            foreach (var s in all) { Array.Copy(s.Skin.Bone, 0, skin.Bone, o, s.Skin.Bone.Length); Array.Copy(s.Skin.Weight, 0, skin.Weight, o, s.Skin.Weight.Length); o += s.Skin.Bone.Length; }
            return new SkinSource(all.SelectMany(s => s.At).ToArray(), all.SelectMany(s => s.Out).ToArray(), skin);
        }

        // Only the triangles' points that a test accepts, so the game's hidden helmet doesn't take part.
        static Shape Only(Shape s, Func<P3, bool> keep, bool[] without = null)
        {
            var at = Enumerable.Range(0, s.At.Length).Where(i => keep(s.At[i]) && (without == null || Enumerable.Range(i * 4, 4).Sum(j => without[s.Skin.Bone[j]] ? s.Skin.Weight[j] : 0) < 0.15f)).ToArray(); var k = new Skin(at.Length);
            for (var i = 0; i < at.Length; i++) for (var j = 0; j < 4; j++) { k.Bone[i * 4 + j] = s.Skin.Bone[at[i] * 4 + j]; k.Weight[i * 4 + j] = s.Skin.Weight[at[i] * 4 + j]; }
            return new Shape { At = at.Select(i => s.At[i]).ToArray(), Out = at.Select(i => s.Out[i]).ToArray(), Skin = k, Tri = new int[0] };
        }

        const float Armpit = 1.27f;
        static Func<int, SkinSource> From(string part, Shape s, SkinSource hand, SkinSource body, SkinSource ribs)
        {
            if (part == "Gloves") return i => hand;
            if (part == "Bodysuit") { var side = SkinFit.PieceReach(s.At, s.Tri, Armpit); return i => s.At[i].Y >= Armpit ? body : side[i] > 0.35f ? hand : ribs; }
            if (part == "Chestplate") return i => ribs;
            var reach = SkinFit.PieceReach(s.At, s.Tri, 9); return i => reach[i] > 0.35f && s.At[i].Y > 1.2f ? body : ribs;   // the shoulder pads; the rest hangs on the body
        }

        static void Main(string[] args)
        {
            Dir = args[0]; LoadRig();
            Shape suit = Load("geo_suit"), arms = Load("geo_arms");
            var parts = new[] { "Bodysuit", "Accesories", "Chestplate", "Gloves", "Helmet" }.ToDictionary(n => n, n => Load(n));
            var clock = Stopwatch.StartNew();
            Pose(suit, Bind, Fit); Pose(arms, Bind, Fit); DropHelpers(suit.Skin); DropHelpers(arms.Skin);
            Console.WriteLine("posed the source in " + clock.ElapsedMilliseconds + " ms"); clock.Restart();
            var onArm = Names.Select(n => n.Contains("_hand") || n.Contains("elbow") || n.Contains("lowerarm") || n.EndsWith("_shoulder") || n.Contains("shoulder_twist")).ToArray();
            var hand = Join(arms); var body = Join(arms, Only(suit, p => p.Y < 1.60f)); var ribs = Join(Only(suit, p => p.Y < 1.60f, onArm)); Console.WriteLine("indexed in " + clock.ElapsedMilliseconds + " ms");
            foreach (var p in parts)
            {
                clock.Restart(); Skin made; var s = p.Value;
                if (p.Key == "Helmet") { made = new Skin(s.At.Length); var head = Array.IndexOf(Names, "rig_head"); for (var i = 0; i < s.At.Length; i++) { made.Bone[i * 4] = head; made.Weight[i * 4] = 1; } }
                else made = SkinFit.Make(s.At, s.Out, s.Tri, From(p.Key, s, hand, body, ribs), Names.Length, p.Key == "Accesories" ? 0.45f : p.Key == "Chestplate" ? 9 : 0, p.Key == "Bodysuit" ? 10 : p.Key == "Accesories" ? 3 : 1);
                Console.WriteLine(p.Key + ": " + s.At.Length + " points in " + clock.ElapsedMilliseconds + " ms, bones " + made.Bone.Where((b, i) => made.Weight[i] > 0.05f).Distinct().Count());
                Save(p.Key, made); s.Skin = made;
            }
            if (args.Length > 1) SliceBench.Run(parts, args);
        }
    }
}
