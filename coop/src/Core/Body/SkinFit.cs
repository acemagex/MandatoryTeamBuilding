// Gives a mesh without bones the weights of a body with bones that stands in it. No Unity, so it runs on any thread and in the offline tests.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // Up to four bones for each point.
    public sealed class Skin
    {
        public readonly int[] Bone; public readonly float[] Weight;   // 4 each
        public Skin(int points) { Bone = new int[points * 4]; Weight = new float[points * 4]; }

        public static Skin Stiff(int points, int bone)
        {
            var s = new Skin(points);
            for (var i = 0; i < points; i++) { s.Bone[i * 4] = bone; s.Weight[i * 4] = 1; }
            return s;
        }

        // Keeps the four strongest of what is in from[first] and on, and makes them add up to one. names: the bone of each place, or null when the place is the number.
        public bool Pack(int point, float[] from, int first, int count, int[] names)
        {
            var total = 0f; var o = point * 4;
            for (var k = 0; k < 4; k++)
            {
                var best = -1; var most = 0f;
                for (var b = 0; b < count; b++)
                {
                    var w = from[first + b]; if (w <= most) continue;
                    var name = names == null ? b : names[b]; var used = false;
                    for (var j = 0; j < k; j++) used |= Bone[o + j] == name;
                    if (!used) { best = name; most = w; }
                }
                if (best < 0 || (k > 0 && most < 0.01f)) { for (; k < 4; k++) { Bone[o + k] = 0; Weight[o + k] = 0; } break; }
                Bone[o + k] = best; Weight[o + k] = most; total += most;
            }
            if (total <= 0) return false;
            for (var k = 0; k < 4; k++) Weight[o + k] /= total;
            return true;
        }
    }

    // The game's body, already standing as the suit does, to take weights from. For one thread at a time.
    public sealed class SkinSource
    {
        const float Cell = 0.03f;
        const int Most = 6, Rings = 8;   // so nothing further than 24 cm away is found
        readonly P3[] mAt, mOut; readonly Skin mSkin;
        readonly Dictionary<long, List<int>> mCells = new Dictionary<long, List<int>>();
        readonly int[] mNear = new int[Most]; readonly float[] mFar = new float[Most];

        public SkinSource(P3[] at, P3[] outward, Skin skin)
        {
            mAt = at; mOut = outward; mSkin = skin;
            for (var i = 0; i < at.Length; i++)
            {
                var k = Key(C(at[i].X), C(at[i].Y), C(at[i].Z));
                if (!mCells.TryGetValue(k, out var list)) mCells[k] = list = new List<int>(8);
                list.Add(i);
            }
        }

        static int C(float v) { return (int)Math.Floor(v / Cell); }
        static long Key(int x, int y, int z) { return ((long)(x + 4096) << 40) + ((long)(y + 4096) << 20) + (z + 4096); }

        // Blends the nearest few points that face about the same way, the nearer the more. Adds to sum[first + bone]. False when nothing is near.
        public bool Take(P3 p, P3 n, float[] sum, int first)
        {
            var have = 0;
            int cx = C(p.X), cy = C(p.Y), cz = C(p.Z);
            for (var ring = 0; ring <= Rings; ring++)
            {
                if (have == Most && mFar[Most - 1] < (ring - 1) * Cell * ((ring - 1) * Cell)) break;
                for (var x = -ring; x <= ring; x++) for (var y = -ring; y <= ring; y++) for (var z = -ring; z <= ring; z++)
                {
                    if (Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z))) != ring) continue;
                    if (!mCells.TryGetValue(Key(cx + x, cy + y, cz + z), out var list)) continue;
                    foreach (var i in list)
                    {
                        var d = mAt[i] - p; var dd = P3.Dot(d, d);
                        if (P3.Dot(mOut[i], n) < 0) dd = dd * 4 + 0.0004f;   // the inside, or another limb's side
                        if (have == Most && dd >= mFar[Most - 1]) continue;
                        var at = have < Most ? have++ : Most - 1;
                        while (at > 0 && mFar[at - 1] > dd) { mFar[at] = mFar[at - 1]; mNear[at] = mNear[at - 1]; at--; }
                        mFar[at] = dd; mNear[at] = i;
                    }
                }
            }
            if (have == 0) return false;
            var total = 0f;
            for (var i = 0; i < have; i++) total += 1 / (mFar[i] + 0.00002f);
            for (var i = 0; i < have; i++)
            {
                var share = 1 / (mFar[i] + 0.00002f) / total;
                for (var k = mNear[i] * 4; k < mNear[i] * 4 + 4; k++) if (mSkin.Weight[k] > 0) sum[first + mSkin.Bone[k]] += mSkin.Weight[k] * share;
            }
            return true;
        }
    }

    // A mesh as cloth: which of its points are really one, which hang together, and which lie side by side.
    public sealed class Fabric
    {
        public readonly P3[] At; public readonly int[] Tri;
        public readonly int[] Id;       // points at the same place, whatever their texture seams, share one number
        public readonly int Count;      // of those numbers
        public readonly int[] First;    // one of the points for each number
        int[] mStart, mNext;            // the neighbours of each number, one after the other

        public Fabric(P3[] at, int[] tri)
        {
            At = at; Tri = tri; Id = new int[at.Length];
            var seen = new Dictionary<long, int>(at.Length); var first = new List<int>(at.Length);
            for (var i = 0; i < at.Length; i++)
            {
                long x = (long)Math.Round(at[i].X * 20000) + (1 << 20), y = (long)Math.Round(at[i].Y * 20000) + (1 << 20), z = (long)Math.Round(at[i].Z * 20000) + (1 << 20);
                var k = x << 42 | y << 21 | z;
                if (!seen.TryGetValue(k, out var found)) { seen[k] = found = first.Count; first.Add(i); }
                Id[i] = found;
            }
            Count = first.Count; First = first.ToArray();
        }

        // Which loose piece each point belongs to. below: cut the mesh at this height first.
        public int[] Pieces(float below = float.MaxValue)
        {
            var up = new int[Count]; for (var i = 0; i < Count; i++) up[i] = i;
            for (var t = 0; t < Tri.Length; t += 3)
            {
                if (!(At[Tri[t]].Y < below && At[Tri[t + 1]].Y < below && At[Tri[t + 2]].Y < below)) continue;
                for (var k = 1; k < 3; k++) up[Root(up, Id[Tri[t + k]])] = Root(up, Id[Tri[t]]);
            }
            var all = new int[At.Length]; for (var i = 0; i < all.Length; i++) all[i] = Root(up, Id[i]);
            return all;
        }

        static int Root(int[] up, int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }

        // How far to the side the piece goes that each point belongs to. At 1.27 m the suit's sleeves come away from its ribs, which tells
        // them apart where they touch and the nearest point can't.
        public float[] Reach(float below = float.MaxValue)
        {
            var piece = Pieces(below); var most = new float[Count]; var all = new float[At.Length];
            for (var i = 0; i < all.Length; i++) most[piece[i]] = Math.Max(most[piece[i]], Math.Abs(At[i].X));
            for (var i = 0; i < all.Length; i++) all[i] = most[piece[i]];
            return all;
        }

        void FindNeighbours()
        {
            if (mStart != null) return;
            var pairs = new long[Tri.Length * 2]; var n = 0;
            for (var t = 0; t < Tri.Length; t += 3) for (var k = 0; k < 3; k++)
            {
                long a = Id[Tri[t + k]], b = Id[Tri[t + (k + 1) % 3]];
                if (a != b) { pairs[n++] = a << 32 | b; pairs[n++] = b << 32 | a; }
            }
            Array.Sort(pairs, 0, n);
            var start = new int[Count + 1]; var next = new List<int>(n / 2);
            for (var i = 0; i < n; i++) if (i == 0 || pairs[i] != pairs[i - 1]) { next.Add((int)(pairs[i] & 0xFFFFFFFF)); start[(int)(pairs[i] >> 32) + 1]++; }
            for (var i = 0; i < Count; i++) start[i + 1] += start[i];
            mNext = next.ToArray(); mStart = start;
        }

        // Evens out what each number has in values, width of them, over its neighbours. much: how strongly each number takes part, 0 to 1; null for all of them fully.
        public void Smooth(ref float[] values, int width, int rounds, float[] much)
        {
            if (rounds <= 0) return;
            FindNeighbours();
            var next = new float[values.Length];
            for (var round = 0; round < rounds; round++)
            {
                for (var i = 0; i < Count; i++)
                {
                    int from = mStart[i], to = mStart[i + 1], o = i * width; var m = (much == null ? 1 : much[i]) * 0.5f;
                    if (from == to || m <= 0) { Array.Copy(values, o, next, o, width); continue; }
                    for (var b = 0; b < width; b++) next[o + b] = values[o + b] * (1 - m);
                    m /= to - from;
                    for (var k = from; k < to; k++) { var j = mNext[k] * width; for (var b = 0; b < width; b++) next[o + b] += values[j + b] * m; }
                }
                var old = values; values = next; next = old;
            }
        }

        // How far each number is from the nearest one that isn't inside, along the mesh, up to most.
        public float[] Depth(bool[] inside, float most)
        {
            FindNeighbours();
            var far = new float[Count]; var todo = new Queue<int>();
            for (var i = 0; i < Count; i++) if (inside[i]) far[i] = most; else todo.Enqueue(i);
            while (todo.Count > 0)
            {
                var i = todo.Dequeue();
                for (var k = mStart[i]; k < mStart[i + 1]; k++)
                {
                    var j = mNext[k]; if (!inside[j]) continue;
                    var d = far[i] + (At[First[i]] - At[First[j]]).Length;
                    if (d < far[j] - 1e-5f) { far[j] = d; todo.Enqueue(j); }
                }
            }
            return far;
        }
    }

    public static class SkinFit
    {
        // Weights for one of the suit's parts. source: where each point may take them from. rigidBelow: loose pieces smaller than this move as
        // one, so plates and buckles don't bend. extra: rounds of smoothing on top for the points that much names.
        public static Skin Make(Fabric fabric, P3[] outward, Func<int, SkinSource> source, float rigidBelow, int smooth, int extra = 0, float[] much = null)
        {
            // First everything for all bones, then only the ones that this part follows.
            var wide = new float[fabric.Count * Bones.All];
            for (var i = 0; i < fabric.Count; i++)
            {
                var p = fabric.First[i];
                if (!source(p).Take(fabric.At[p], outward[p], wide, i * Bones.All)) throw new InvalidOperationException("the suit doesn't fit the game's body: nothing near " + fabric.At[p]);
            }
            var used = new List<int>();
            for (var b = 0; b < Bones.All; b++) for (var i = 0; i < fabric.Count; i++) if (wide[i * Bones.All + b] > 0) { used.Add(b); break; }
            var names = used.ToArray(); var width = names.Length; var w = new float[fabric.Count * width];
            for (var i = 0; i < fabric.Count; i++) for (var b = 0; b < width; b++) w[i * width + b] = wide[i * Bones.All + names[b]];

            fabric.Smooth(ref w, width, smooth, null);
            fabric.Smooth(ref w, width, extra, much);
            if (rigidBelow > 0) Stiffen(fabric, w, width, rigidBelow);

            var made = new Skin(fabric.At.Length);
            for (var i = 0; i < made.Bone.Length / 4; i++)
            {
                var first = fabric.First[fabric.Id[i]];
                if (first == i) { made.Pack(i, w, fabric.Id[i] * width, width, names); continue; }
                Array.Copy(made.Bone, first * 4, made.Bone, i * 4, 4); Array.Copy(made.Weight, first * 4, made.Weight, i * 4, 4);
            }
            return made;
        }

        static void Stiffen(Fabric fabric, float[] w, int width, float below)
        {
            var piece = fabric.Pieces(); var size = new int[fabric.Count];
            P3[] low = new P3[fabric.Count], high = new P3[fabric.Count]; var mean = new Dictionary<int, float[]>();
            for (var i = 0; i < fabric.Count; i++)
            {
                var p = fabric.At[fabric.First[i]]; var r = piece[fabric.First[i]];
                if (size[r]++ == 0) { low[r] = high[r] = p; mean[r] = new float[width]; }
                low[r] = new P3(Math.Min(low[r].X, p.X), Math.Min(low[r].Y, p.Y), Math.Min(low[r].Z, p.Z));
                high[r] = new P3(Math.Max(high[r].X, p.X), Math.Max(high[r].Y, p.Y), Math.Max(high[r].Z, p.Z));
                var m = mean[r]; for (var b = 0; b < width; b++) m[b] += w[i * width + b];
            }
            for (var i = 0; i < fabric.Count; i++)
            {
                var r = piece[fabric.First[i]]; if ((high[r] - low[r]).Length > below) continue;
                var m = mean[r]; for (var b = 0; b < width; b++) w[i * width + b] = m[b] / size[r];
            }
        }
    }
}
