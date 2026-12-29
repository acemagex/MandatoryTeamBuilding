// Spike, not shipped: gives the Hab suit bone weights taken from the game's own body at load time.
// Plain C# 5 and no Unity calls, so it runs offline (Bench.cs) and in the game (src\RigProbe.cs) alike.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public struct P3
    {
        public float X, Y, Z;
        public P3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static P3 operator +(P3 a, P3 b) { return new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static P3 operator -(P3 a, P3 b) { return new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static P3 operator *(P3 a, float s) { return new P3(a.X * s, a.Y * s, a.Z * s); }
        public static float Dot(P3 a, P3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static P3 Cross(P3 a, P3 b) { return new P3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public float Length { get { return (float)Math.Sqrt(X * X + Y * Y + Z * Z); } }
    }

    // Up to four bones for each point.
    public sealed class Skin
    {
        public int[] Bone; public float[] Weight;   // 4 each
        public Skin(int points) { Bone = new int[points * 4]; Weight = new float[points * 4]; }
    }

    // The game's body, already posed as the suit stands, to take weights from.
    public sealed class SkinSource
    {
        const float Cell = 0.03f;
        readonly P3[] mAt, mOut; readonly Skin mSkin;
        readonly Dictionary<long, List<int>> mCells = new Dictionary<long, List<int>>();

        public SkinSource(P3[] at, P3[] outward, Skin skin)
        {
            mAt = at; mOut = outward; mSkin = skin;
            for (var i = 0; i < at.Length; i++)
            {
                var k = Key(C(at[i].X), C(at[i].Y), C(at[i].Z));
                List<int> list;
                if (!mCells.TryGetValue(k, out list)) mCells[k] = list = new List<int>(8);
                list.Add(i);
            }
        }

        static int C(float v) { return (int)Math.Floor(v / Cell); }
        static long Key(int x, int y, int z) { return ((long)(x + 4096) << 40) + ((long)(y + 4096) << 20) + (z + 4096); }

        // Blends the nearest few points that face about the same way, the nearer the more. Adds to sum[bone]; returns the distance.
        public float Take(P3 p, P3 n, float[] sum, List<int> touched)
        {
            const int Most = 6;
            var near = new int[Most]; var far = new float[Most]; var have = 0;
            int cx = C(p.X), cy = C(p.Y), cz = C(p.Z);
            for (var ring = 0; ring <= 8; ring++)
            {
                if (have == Most && far[Most - 1] < (ring - 1) * Cell * ((ring - 1) * Cell)) break;
                for (var x = -ring; x <= ring; x++) for (var y = -ring; y <= ring; y++) for (var z = -ring; z <= ring; z++)
                {
                    if (Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z))) != ring) continue;
                    List<int> list;
                    if (!mCells.TryGetValue(Key(cx + x, cy + y, cz + z), out list)) continue;
                    foreach (var i in list)
                    {
                        var d = mAt[i] - p; var dd = P3.Dot(d, d);
                        if (P3.Dot(mOut[i], n) < 0) dd = dd * 4 + 0.0004f;   // the inside, or another limb's side
                        if (have == Most && dd >= far[Most - 1]) continue;
                        var at = have < Most ? have++ : Most - 1;
                        while (at > 0 && far[at - 1] > dd) { far[at] = far[at - 1]; near[at] = near[at - 1]; at--; }
                        far[at] = dd; near[at] = i;
                    }
                }
            }
            var total = 0f;
            for (var i = 0; i < have; i++) total += 1 / (far[i] + 0.00002f);
            for (var i = 0; i < have; i++)
            {
                var share = 1 / (far[i] + 0.00002f) / total;
                for (var k = 0; k < 4; k++)
                {
                    var w = mSkin.Weight[near[i] * 4 + k]; if (w <= 0) continue;
                    var b = mSkin.Bone[near[i] * 4 + k];
                    if (sum[b] == 0) touched.Add(b);
                    sum[b] += w * share;
                }
            }
            return have == 0 ? float.MaxValue : (float)Math.Sqrt(far[0]);
        }
    }

    public static class SkinFit
    {
        // Points at the same place, whatever their texture seams, share one number.
        public static int[] Weld(P3[] at, out int count)
        {
            var seen = new Dictionary<long, int>(at.Length); var id = new int[at.Length]; count = 0;
            for (var i = 0; i < at.Length; i++)
            {
                long x = (long)Math.Round(at[i].X * 20000) + (1 << 20), y = (long)Math.Round(at[i].Y * 20000) + (1 << 20), z = (long)Math.Round(at[i].Z * 20000) + (1 << 20);
                var k = x << 42 | y << 21 | z; int found;
                if (!seen.TryGetValue(k, out found)) seen[k] = found = count++;
                id[i] = found;
            }
            return id;
        }

        // How far sideways the loose piece each point belongs to goes. below: cut the mesh at this height first. At 1.27 m
        // the suit's sleeves come away from its ribs there, which tells them apart where they touch and the nearest point can't.
        public static float[] PieceReach(P3[] at, int[] triangles, float below)
        {
            int welded; var id = Weld(at, out welded); var some = new List<int>();
            for (var t = 0; t < triangles.Length; t += 3)
                if (at[triangles[t]].Y < below && at[triangles[t + 1]].Y < below && at[triangles[t + 2]].Y < below) { some.Add(triangles[t]); some.Add(triangles[t + 1]); some.Add(triangles[t + 2]); }
            var up = Pieces(some.ToArray(), id, welded); var most = new float[welded]; var all = new float[at.Length];
            for (var i = 0; i < at.Length; i++) { var r = Root(up, id[i]); most[r] = Math.Max(most[r], Math.Abs(at[i].X)); }
            for (var i = 0; i < at.Length; i++) all[i] = most[Root(up, id[i])];
            return all;
        }

        static int[] Pieces(int[] triangles, int[] id, int welded)
        {
            var up = new int[welded]; for (var i = 0; i < welded; i++) up[i] = i;
            for (var t = 0; t < triangles.Length; t += 3) for (var k = 1; k < 3; k++) up[Root(up, id[triangles[t + k]])] = Root(up, id[triangles[t]]);
            return up;
        }

        static int Root(int[] up, int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }

        // Weights for one of the suit's parts. rigidBelow: loose pieces smaller than this move as one, so plates and buckles don't bend.
        public static Skin Make(P3[] at, P3[] outward, int[] triangles, Func<int, SkinSource> source, int bones, float rigidBelow, int smooth)
        {
            int welded; var id = Weld(at, out welded);
            var sums = new Dictionary<int, float>[welded];
            var sum = new float[bones]; var touched = new List<int>();
            for (var i = 0; i < at.Length; i++)
            {
                if (sums[id[i]] != null) continue;
                source(i).Take(at[i], outward[i], sum, touched);
                var mine = sums[id[i]] = new Dictionary<int, float>(6);
                foreach (var b in touched) { mine[b] = sum[b]; sum[b] = 0; }
                touched.Clear();
            }
            if (smooth > 0) Smooth(sums, triangles, id, welded, smooth, bones);
            if (rigidBelow > 0) Stiffen(sums, at, triangles, id, welded, rigidBelow);

            var made = new Skin(at.Length);
            var packed = new int[welded]; for (var i = 0; i < welded; i++) packed[i] = -1;
            for (var i = 0; i < at.Length; i++)
            {
                var w = id[i];
                if (packed[w] < 0) { Pack(sums[w], made, i); packed[w] = i; }
                else { Array.Copy(made.Bone, packed[w] * 4, made.Bone, i * 4, 4); Array.Copy(made.Weight, packed[w] * 4, made.Weight, i * 4, 4); }
            }
            return made;
        }

        static void Pack(Dictionary<int, float> from, Skin to, int i)
        {
            var total = 0f;
            for (var k = 0; k < 4; k++)
            {
                var best = -1; var most = 0f;
                foreach (var p in from)
                {
                    if (p.Value <= most) continue;
                    var used = false; for (var j = 0; j < k; j++) used |= to.Bone[i * 4 + j] == p.Key;
                    if (!used) { best = p.Key; most = p.Value; }
                }
                if (best < 0 || (k > 0 && most < 0.01f)) break;
                to.Bone[i * 4 + k] = best; to.Weight[i * 4 + k] = most; total += most;
            }
            for (var k = 0; k < 4; k++) to.Weight[i * 4 + k] /= total;
        }

        static void Smooth(Dictionary<int, float>[] sums, int[] triangles, int[] id, int welded, int rounds, int bones)
        {
            var next = new HashSet<int>[welded];
            for (var i = 0; i < welded; i++) next[i] = new HashSet<int>();
            for (var t = 0; t < triangles.Length; t += 3)
                for (var k = 0; k < 3; k++) { int a = id[triangles[t + k]], b = id[triangles[t + (k + 1) % 3]]; if (a != b) { next[a].Add(b); next[b].Add(a); } }
            for (var round = 0; round < rounds; round++)
            {
                var old = (Dictionary<int, float>[])sums.Clone();
                for (var i = 0; i < welded; i++)
                {
                    if (next[i].Count == 0) continue;
                    var mix = new Dictionary<int, float>(8); var share = 0.5f / next[i].Count;
                    foreach (var p in old[i]) mix[p.Key] = p.Value * 0.5f;
                    foreach (var j in next[i]) foreach (var p in old[j]) { float v; mix.TryGetValue(p.Key, out v); mix[p.Key] = v + p.Value * share; }
                    sums[i] = mix;
                }
            }
        }

        static void Stiffen(Dictionary<int, float>[] sums, P3[] at, int[] triangles, int[] id, int welded, float below)
        {
            var up = Pieces(triangles, id, welded);
            var low = new Dictionary<int, P3>(); var high = new Dictionary<int, P3>(); var all = new Dictionary<int, List<int>>();
            var done = new bool[welded];
            for (var i = 0; i < at.Length; i++)
            {
                if (done[id[i]]) continue; done[id[i]] = true;
                var r = Root(up, id[i]); P3 a, b;
                if (!low.TryGetValue(r, out a)) { a = b = at[i]; all[r] = new List<int>(); } else b = high[r];
                low[r] = new P3(Math.Min(a.X, at[i].X), Math.Min(a.Y, at[i].Y), Math.Min(a.Z, at[i].Z));
                high[r] = new P3(Math.Max(b.X, at[i].X), Math.Max(b.Y, at[i].Y), Math.Max(b.Z, at[i].Z));
                all[r].Add(id[i]);
            }
            foreach (var piece in all)
            {
                if ((high[piece.Key] - low[piece.Key]).Length > below) continue;
                var mean = new Dictionary<int, float>();
                foreach (var i in piece.Value) foreach (var p in sums[i]) { float v; mean.TryGetValue(p.Key, out v); mean[p.Key] = v + p.Value / piece.Value.Count; }
                foreach (var i in piece.Value) sums[i] = mean;
            }
        }
    }
}
