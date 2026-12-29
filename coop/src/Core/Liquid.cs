// The surface of a liquid: rods and skins that melt together where they come close, and threads that are too thin for that. One takes
// some tenths of a second to make, so that is done ahead of time, on a second thread (Spurts.cs). No game code.
//
// Each point of the surface also knows which drops it hangs on. So the drops can pull it along later: a strand between two that part
// gets longer and not thicker.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // What something hangs on: three drops at most, and how much on each. 0 is the wound, 1 the first drop. Both ends of a rod, and the corners of a tile, name the same three.
    public readonly struct Hold
    {
        public readonly int A, B, C; public readonly float Ha, Hb, Hc;
        public Hold(int a, float ha, int b = 0, float hb = 0, int c = 0, float hc = 0) { A = a; Ha = ha; B = b; Hb = hb; C = c; Hc = hc; }
    }

    // A shape as the game draws it.
    public sealed class Shell
    {
        public P3[] At, Out;
        public float[] Thick;     // how much is behind that point, 0 to 1: it says which red it has
        public int[] Wet, Dull;   // three for each triangle. Dull: what freezes first
        public byte[] On;         // which drops each point hangs on, four for each, and how much. Null: nothing pulls at it
        public float[] Much;
    }

    // Uneven without a pattern, 0 to 1, and the same everywhere for the same place.
    public static class Grit
    {
        static float Any(int x, int y, int z) { unchecked { var n = (uint)(x * 374761393 + y * 668265263 + z * 1440662683); n = (n ^ (n >> 13)) * 1274126177u; return ((n ^ (n >> 16)) & 0xffff) / 65535f; } }
        static int Low(float v) { var i = (int)v; return v < i ? i - 1 : i; }

        public static float At(float x, float y, float z)
        {
            int i = Low(x), j = Low(y), k = Low(z); x -= i; y -= j; z -= k; x = x * x * (3 - 2 * x); y = y * y * (3 - 2 * y); z = z * z * (3 - 2 * z);
            float a = Any(i, j, k), b = Any(i, j + 1, k), c = Any(i, j, k + 1), d = Any(i, j + 1, k + 1);
            a += (Any(i + 1, j, k) - a) * x; b += (Any(i + 1, j + 1, k) - b) * x; c += (Any(i + 1, j, k + 1) - c) * x; d += (Any(i + 1, j + 1, k + 1) - d) * x;
            a += (b - a) * y; c += (d - c) * y; return a + (c - a) * z;
        }

        public static float At(P3 p) => At(p.X, p.Y, p.Z);
    }

    public sealed class Liquid
    {
        const int Side = 8, Cells = Side * Side * Side;   // of a brick: the grid has places only near the liquid
        const float Thickest = 0.040f;                    // metres: from there on it is as dark as it gets

        struct Rod { public P3 A, D; public float R, Dr, Per; public Hold From, To; }
        struct Hoop { public P3 At; public float R; public Hold On; }
        struct Tile { public P3 A, B, C, Mid; public float Far, Half, Torn, Ma, Mb, Mc, Na, Nb, Nc, Own; public Hold Ha, Hb, Hc; }   // M and N: where in the skin each corner is, which stays the same while it stretches
        sealed class Brick { public int I, J, K; public readonly List<int> Rods = new List<int>(), Tiles = new List<int>(); public readonly float[] V = new float[Cells]; public readonly int[] Point = new int[Cells]; }

        // What it works with is kept for the next one: a clean-up of memory stops every thread, also the one that draws the game.
        sealed class Bench
        {
            public readonly Stack<Brick> Free = new Stack<Brick>(); public int[] Where = new int[0];
            public readonly List<P3> At = new List<P3>(), Out = new List<P3>(); public readonly List<float> Thick = new List<float>(), Much = new List<float>(); public readonly List<byte> On = new List<byte>(); public readonly List<int> Wet = new List<int>(), Dull = new List<int>();
        }
        [ThreadStatic] static Bench sBench;
        Bench mBench;

        readonly float mGrain, mSoft;
        readonly List<Rod> mRods = new List<Rod>(); readonly List<Tile> mTiles = new List<Tile>();
        readonly List<Hoop> mHoops = new List<Hoop>(); readonly List<(int From, int Sides)> mThreads = new List<(int, int)>();
        Rod[] mRod; Tile[] mTile;
        int[] mWhere; int mBx, mBy, mBz; P3 mLow; readonly List<Brick> mBricks = new List<Brick>();
        float mReach, mFar;

        public float Rough = 0.005f, Warp = 0.016f;   // metres: how uneven its surface is, and how far all of it is bent out of shape
        public P3 Flow;                               // the unevenness moves along with this
        public float Frost;                           // how much of it freezes first, 0 to 1. Thin places do

        // grain: metres from one point of the surface to the next. soft: how close things melt together.
        public Liquid(float grain, float soft = 0.003f) { mGrain = grain; mSoft = soft; mFar = 5 * soft; }

        public void Add(P3 a, float ra, in Hold from, P3 b, float rb, in Hold to)
        {
            var d = b - a; var l = P3.Dot(d, d);
            mRods.Add(new Rod { A = a, D = d, R = ra, Dr = rb - ra, Per = l < 1e-12f ? 0 : 1 / l, From = from, To = to });
        }

        // A piece of a skin. ma, na: where in the skin that corner is, the same for as long as there is this skin. torn: 0 to 1. half: half its thickness.
        public void Add(P3 a, P3 b, P3 c, float ma, float na, float mb, float nb, float mc, float nc, float own, float half, float torn, in Hold ha, in Hold hb, in Hold hc)
        {
            if (P3.Cross(b - a, c - a).Length < 1e-9f) return;   // two corners on one spot: where two strands leave the same drop. There is no nearest place on it
            var mid = (a + b + c) * (1 / 3f);
            mTiles.Add(new Tile { A = a, B = b, C = c, Mid = mid, Far = Math.Max((a - mid).Length, Math.Max((b - mid).Length, (c - mid).Length)), Half = half, Torn = torn, Ma = ma, Na = na, Mb = mb, Nb = nb, Mc = mc, Nc = nc, Own = own, Ha = ha, Hb = hb, Hc = hc });
        }

        // Something too thin for the grid: a thread, a small drop, a speck. It goes through one hoop after the other, three at least, and the first and the last are points.
        public void Thread(int sides) => mThreads.Add((mHoops.Count, sides));
        public void Through(P3 at, float r, in Hold on) => mHoops.Add(new Hoop { At = at, R = r, On = on });

        // Where a place of the liquid ends up when all of it is bent out of shape. Threads aren't bent by themselves.
        public P3 Bent(P3 q) { var p = q; for (var n = 0; n < 12; n++) p += (q - p - Uneven(p)) * 0.5f; return p; }

        static float Clamp(float x) => x > 0 ? x < 1 ? x : 1 : 0;
        static float Smooth(float a, float b, float x) { x = Clamp((x - a) / (b - a)); return x * x * (3 - 2 * x); }

        // ---- How far a place is from each

        static float Far(in Rod r, P3 p, out float t)
        {
            float x = p.X - r.A.X, y = p.Y - r.A.Y, z = p.Z - r.A.Z; t = (x * r.D.X + y * r.D.Y + z * r.D.Z) * r.Per; t = t > 0 ? t < 1 ? t : 1 : 0;
            x -= r.D.X * t; y -= r.D.Y * t; z -= r.D.Z * t; return (float)Math.Sqrt(x * x + y * y + z * z) - r.R - r.Dr * t;
        }

        // v, w: how much of B and of C the nearest place of it is.
        static float Far(in Tile t, P3 p, out float v, out float w)
        {
            P3 ab = t.B - t.A, ac = t.C - t.A, ap = p - t.A; float d1 = P3.Dot(ab, ap), d2 = P3.Dot(ac, ap); v = w = 0;
            if (d1 <= 0 && d2 <= 0) return ap.Length;
            var bp = p - t.B; float d3 = P3.Dot(ab, bp), d4 = P3.Dot(ac, bp); if (d3 >= 0 && d4 <= d3) { v = 1; return bp.Length; }
            var vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) { v = d1 / (d1 - d3); return (ap - ab * v).Length; }
            var cp = p - t.C; float d5 = P3.Dot(ab, cp), d6 = P3.Dot(ac, cp); if (d6 >= 0 && d5 <= d6) { w = 1; return cp.Length; }
            var vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) { w = d2 / (d2 - d6); return (ap - ac * w).Length; }
            var va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) { w = (d4 - d3) / (d4 - d3 + d5 - d6); v = 1 - w; return (bp - (t.C - t.B) * w).Length; }
            var s = 1 / (va + vb + vc); v = vb * s; w = vc * s; return (ap - ab * v - ac * w).Length;
        }

        // Half its thickness there. Below 0 there is a hole.
        static float Half(in Tile t, float v, float w)
        {
            float u = 1 - v - w, m = t.Ma * u + t.Mb * v + t.Mc * w, n = t.Na * u + t.Nb * v + t.Nc * w;
            return t.Half - 0.0085f * Smooth(0.62f - 0.10f * m - 0.28f * t.Torn, 0.80f, 0.75f * Grit.At(m * 5, n * 4, t.Own) + 0.25f * Grit.At(m * 14, n * 11, t.Own + 7));
        }

        P3 Uneven(P3 p)
        {
            p -= Flow; float x = p.X * 26, y = p.Y * 26, z = p.Z * 26, a = p.X * 75, b = p.Y * 75, c = p.Z * 75; const float k = 0.32f, half = -0.5f * (1 + k);
            return new P3(Grit.At(x, y, z) + k * Grit.At(a, b, c) + half, Grit.At(x + 31, y + 7, z + 3) + k * Grit.At(a + 31, b + 7, c + 3) + half, Grit.At(x + 5, y + 47, z + 19) + k * Grit.At(a + 5, b + 47, c + 19) + half) * Warp;
        }

        // ---- The grid: how far each place is from the liquid, below 0 inside of it

        Brick At(int i, int j, int k, bool make)
        {
            var n = (k * mBy + j) * mBx + i; if (mWhere[n] > 0) return mBricks[mWhere[n] - 1];
            if (!make) return null;
            var b = sBench.Free.Count > 0 ? sBench.Free.Pop() : new Brick(); b.I = i; b.J = j; b.K = k; Array.Clear(b.Point, 0, Cells); mBricks.Add(b); mWhere[n] = mBricks.Count; return b;
        }

        void Near(P3 lo, P3 hi, float far, int rod, int tile)
        {
            var wide = mGrain * Side; var corner = 0.87f * wide;
            int I(float v, float low, int most) => Math.Max(1, Math.Min(most - 2, (int)((v - low) / wide)));
            int i0 = I(lo.X - far, mLow.X, mBx), i1 = I(hi.X + far, mLow.X, mBx), j0 = I(lo.Y - far, mLow.Y, mBy), j1 = I(hi.Y + far, mLow.Y, mBy), k0 = I(lo.Z - far, mLow.Z, mBz), k1 = I(hi.Z + far, mLow.Z, mBz);
            for (var k = k0; k <= k1; k++) for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++)
            {
                var mid = mLow + new P3(i + 0.5f, j + 0.5f, k + 0.5f) * wide;
                if (rod >= 0) { if (Far(mRod[rod], mid, out _) < far + corner) At(i, j, k, true).Rods.Add(rod); }
                else if ((mid - mTile[tile].Mid).Length < mTile[tile].Far + far + corner && Far(mTile[tile], mid, out _, out _) < far + corner) At(i, j, k, true).Tiles.Add(tile);
            }
        }

        void Fill(Brick b)
        {
            var corner = mLow + new P3(b.I * Side, b.J * Side, b.K * Side) * mGrain; var n = 0; var soft = 1 / mSoft; var most = 4 * mSoft;
            for (var k = 0; k < Side; k++) for (var j = 0; j < Side; j++) for (var i = 0; i < Side; i++, n++)
            {
                var p = corner + new P3(i, j, k) * mGrain; b.V[n] = mFar; var near = 1f;
                foreach (var r in b.Rods) near = Math.Min(near, Far(mRod[r], p, out _));   // most places are far from everything, and cost no more than this
                if (near > mReach) foreach (var t in b.Tiles) { if ((p - mTile[t].Mid).Length - mTile[t].Far > mReach) continue; near = Math.Min(near, Far(mTile[t], p, out _, out _)); if (near <= mReach) break; }
                if (near > mReach) continue;
                var q = p + Uneven(p); double sum = 0;
                foreach (var r in b.Rods) { var d = Far(mRod[r], q, out _); if (d < most) sum += Math.Exp(Math.Min(60, -d * soft)); }
                foreach (var t in b.Tiles) { if ((q - mTile[t].Mid).Length - mTile[t].Far > most) continue; var d = Far(mTile[t], q, out var v, out var w); if (d < most) { d -= Half(mTile[t], v, w); if (d < most) sum += Math.Exp(Math.Min(60, -d * soft)); } }
                if (sum <= 0) continue;
                var far = -mSoft * (float)Math.Log(sum); var o = p - Flow;
                b.V[n] = Math.Min(mFar, far + Rough * Clamp(-far / 0.006f + 0.25f) * (0.7f * Grit.At(o * 62) + 0.3f * Grit.At(o * 140) - 0.5f));
            }
        }

        float V(int i, int j, int k)
        {
            var b = mWhere[((k >> 3) * mBy + (j >> 3)) * mBx + (i >> 3)]; return b == 0 ? mFar : mBricks[b - 1].V[(((k & 7) << 3 | (j & 7)) << 3) | (i & 7)];
        }
        int Point(int i, int j, int k)
        {
            var b = mWhere[((k >> 3) * mBy + (j >> 3)) * mBx + (i >> 3)]; return b == 0 ? 0 : mBricks[b - 1].Point[(((k & 7) << 3 | (j & 7)) << 3) | (i & 7)];
        }
        float V(P3 p)
        {
            float x = (p.X - mLow.X) / mGrain, y = (p.Y - mLow.Y) / mGrain, z = (p.Z - mLow.Z) / mGrain; int i = (int)x, j = (int)y, k = (int)z; x -= i; y -= j; z -= k;
            if (i < 0 || j < 0 || k < 0 || i + 1 >= mBx * Side || j + 1 >= mBy * Side || k + 1 >= mBz * Side) return mFar;
            float a = V(i, j, k), b = V(i, j + 1, k), c = V(i, j, k + 1), d = V(i, j + 1, k + 1); a += (V(i + 1, j, k) - a) * x; b += (V(i + 1, j + 1, k) - b) * x; c += (V(i + 1, j, k + 1) - c) * x; d += (V(i + 1, j + 1, k + 1) - d) * x;
            a += (b - a) * y; c += (d - c) * y; return a + (c - a) * z;
        }

        // ---- The surface where that is nothing: a point in each cell that it goes through, and a face for each edge of the grid that it cuts

        // drops: how many there are, without the wound.
        public Shell Surface(int drops)
        {
            var b = mBench = sBench ??= new Bench(); b.At.Clear(); b.Out.Clear(); b.Thick.Clear(); b.Much.Clear(); b.On.Clear(); b.Wet.Clear(); b.Dull.Clear();
            if (mRods.Count + mTiles.Count > 0) Melted(drops);
            for (var n = 0; n < mThreads.Count; n++) Drawn(mThreads[n].From, n + 1 < mThreads.Count ? mThreads[n + 1].From : mHoops.Count, mThreads[n].Sides);
            return new Shell { At = b.At.ToArray(), Out = b.Out.ToArray(), Thick = b.Thick.ToArray(), Wet = b.Wet.ToArray(), Dull = b.Dull.ToArray(), On = b.On.ToArray(), Much = b.Much.ToArray() };
        }

        void Melted(int drops)
        {
            var bench = mBench; mRod = mRods.ToArray(); mTile = mTiles.ToArray(); mReach = 0.75f * Warp + 2 * mGrain;
            P3 lo = new P3(1e9f, 1e9f, 1e9f), hi = new P3(-1e9f, -1e9f, -1e9f);
            void In(P3 p, float r) { lo = new P3(Math.Min(lo.X, p.X - r), Math.Min(lo.Y, p.Y - r), Math.Min(lo.Z, p.Z - r)); hi = new P3(Math.Max(hi.X, p.X + r), Math.Max(hi.Y, p.Y + r), Math.Max(hi.Z, p.Z + r)); }
            foreach (var r in mRod) { In(r.A, r.R); In(r.A + r.D, r.R + r.Dr); }
            foreach (var t in mTile) In(t.Mid, t.Far + t.Half);
            var wide = mGrain * Side; mLow = lo - new P3(1, 1, 1) * (mReach + 2 * wide); int Bricks(float from, float to) => (int)((to + mReach - from) / wide) + 4;
            mBx = Bricks(mLow.X, hi.X); mBy = Bricks(mLow.Y, hi.Y); mBz = Bricks(mLow.Z, hi.Z);
            if (bench.Where.Length < mBx * mBy * mBz) bench.Where = new int[mBx * mBy * mBz]; else Array.Clear(bench.Where, 0, mBx * mBy * mBz); mWhere = bench.Where;
            for (var n = 0; n < mRod.Length; n++)
            {
                var r = mRod[n]; var b = r.A + r.D; var thick = Math.Max(r.R, r.R + r.Dr);
                Near(new P3(Math.Min(r.A.X, b.X), Math.Min(r.A.Y, b.Y), Math.Min(r.A.Z, b.Z)) - new P3(1, 1, 1) * thick, new P3(Math.Max(r.A.X, b.X), Math.Max(r.A.Y, b.Y), Math.Max(r.A.Z, b.Z)) + new P3(1, 1, 1) * thick, mReach, n, -1);
            }
            for (var n = 0; n < mTile.Length; n++) { var t = mTile[n]; var r = new P3(1, 1, 1) * t.Far; Near(t.Mid - r, t.Mid + r, mReach + t.Half, -1, n); }
            foreach (var b in mBricks) Fill(b);

            var corner = new float[8]; var pull = new float[drops + 1];
            foreach (var b in mBricks) for (var n = 0; n < Cells; n++)
            {
                int i = b.I * Side + (n & 7), j = b.J * Side + (n >> 3 & 7), k = b.K * Side + (n >> 6); var inside = 0;
                for (var c = 0; c < 8; c++) if ((corner[c] = V(i + (c & 1), j + (c >> 1 & 1), k + (c >> 2))) < 0) inside++;
                if (inside == 0 || inside == 8) continue;
                float x = 0, y = 0, z = 0; var many = 0;
                for (var c = 0; c < 8; c++) for (var e = 1; e < 8; e <<= 1)
                {
                    if ((c & e) != 0) continue; float u = corner[c], w = corner[c | e]; if (u < 0 == w < 0) continue;
                    var t = u / (u - w); many++; x += (c & 1) + (e == 1 ? t : 0); y += (c >> 1 & 1) + (e == 2 ? t : 0); z += (c >> 2) + (e == 4 ? t : 0);
                }
                var p = mLow + new P3(i + x / many, j + y / many, k + z / many) * mGrain; var s = mGrain * 0.8f;
                var o = new P3(V(p + P3.Right * s) - V(p - P3.Right * s), V(p + P3.Up * s) - V(p - P3.Up * s), V(p + P3.Ahead * s) - V(p - P3.Ahead * s)).Unit;
                var deep = 0.5f * mGrain; while (deep < Thickest && V(p - o * deep) < 0) deep += 0.5f * mGrain;
                Pulls(b, p + Uneven(p), pull, bench.On, bench.Much); bench.At.Add(p); bench.Out.Add(o); bench.Thick.Add(Clamp(deep / Thickest)); b.Point[n] = bench.At.Count;
            }
            foreach (var b in mBricks) for (var n = 0; n < Cells; n++)
            {
                int i = b.I * Side + (n & 7), j = b.J * Side + (n >> 3 & 7), k = b.K * Side + (n >> 6); var here = b.V[n] < 0;
                if (V(i + 1, j, k) < 0 != here) Face(here, Point(i, j - 1, k - 1), Point(i, j, k - 1), Point(i, j, k), Point(i, j - 1, k));
                if (V(i, j + 1, k) < 0 != here) Face(here, Point(i - 1, j, k - 1), Point(i - 1, j, k), Point(i, j, k), Point(i, j, k - 1));
                if (V(i, j, k + 1) < 0 != here) Face(here, Point(i - 1, j - 1, k), Point(i, j - 1, k), Point(i, j, k), Point(i - 1, j, k));
            }
            void Face(bool here, int a, int b, int c, int d)
            {
                if (a == 0 || b == 0 || c == 0 || d == 0) return;
                if (here) { Three(a - 1, b - 1, c - 1); Three(a - 1, c - 1, d - 1); } else { Three(a - 1, c - 1, b - 1); Three(a - 1, d - 1, c - 1); }
            }
            foreach (var b in mBricks) { b.Rods.Clear(); b.Tiles.Clear(); bench.Free.Push(b); }
            mBricks.Clear(); mWhere = null;
        }

        void Three(int a, int b, int c)
        {
            var to = mBench.Wet;
            if (Frost > 0) { var mid = (mBench.At[a] + mBench.At[b] + mBench.At[c]) * (1 / 3f) - Flow; if (0.75f * (0.65f * Grit.At(mid * 34) + 0.35f * Grit.At(mid * 95)) + 0.25f * mBench.Thick[a] < Frost) to = mBench.Dull; }
            to.Add(a); to.Add(b); to.Add(c);
        }

        // One thread, from hoop to hoop, with so many sides.
        void Drawn(int from, int to, int sides)
        {
            if (to - from < 3) return;
            P3 way = P3.Ahead, side = new P3(); var last = 0;
            for (var n = from; n < to; n++)
            {
                Hoop h = mHoops[n], before = mHoops[Math.Max(from, n - 1)], after = mHoops[Math.Min(to - 1, n + 1)]; var step = after.At - before.At; var far = step.Length; if (far > 1e-6f) way = step * (1 / far);
                side = side.Across(way); if (side.Length < 0.1f) side = P3.Cross(way, Math.Abs(way.Y) < 0.9f ? P3.Up : P3.Right); side = side.Unit; var up = P3.Cross(way, side); var first = mBench.At.Count;
                if (n == from) { Put(h.At, -way, 0.02f, h.On); last = first; continue; }
                if (n == to - 1) { Put(h.At, way, 0.02f, h.On); for (var i = 0; i < sides; i++) Three(last + i, last + (i + 1) % sides, first); return; }
                var wider = far > 1e-6f ? (after.R - before.R) / far : 0;
                for (var i = 0; i < sides; i++) { var a = 2 * Math.PI * i / sides; var outward = side * (float)Math.Cos(a) + up * (float)Math.Sin(a); Put(h.At + outward * Math.Max(h.R, 0.0003f), (outward - way * wider).Unit, Clamp(2 * h.R / Thickest), h.On); }
                for (var i = 0; i < sides; i++)
                {
                    var k = (i + 1) % sides; if (n == from + 1) { Three(last, first + k, first + i); continue; }
                    Three(last + i, last + k, first + i); Three(last + k, first + k, first + i);
                }
                last = first;
            }
        }

        void Put(P3 at, P3 outward, float thick, in Hold h)
        {
            var b = mBench; b.At.Add(at); b.Out.Add(outward); b.Thick.Add(thick);
            b.On.Add((byte)h.A); b.On.Add((byte)h.B); b.On.Add((byte)h.C); b.On.Add(0); b.Much.Add(h.Ha); b.Much.Add(h.Hb); b.Much.Add(h.Hc); b.Much.Add(0);
        }

        // What pulls at a point: all that is about as close as the closest, and of that the strongest four. It changes slowly from one to the next: when
        // two that have melted together fly apart, the liquid between them is drawn out, and a sharp change would be a fold.
        const float Shared = 0.006f, NotShared = 0.020f;

        void Pulls(Brick b, P3 q, float[] pull, List<byte> on, List<float> much)
        {
            Array.Clear(pull, 0, pull.Length); var near = 1f;
            foreach (var r in b.Rods) near = Math.Min(near, Far(mRod[r], q, out _));
            foreach (var t in b.Tiles) near = Math.Min(near, Far(mTile[t], q, out _, out _) - mTile[t].Half);
            foreach (var r in b.Rods)
            {
                var d = Far(mRod[r], q, out var t) - near; if (d > NotShared) continue; var h = (float)Math.Exp(-d / Shared); ref readonly var rod = ref mRod[r];
                pull[rod.From.A] += h * (rod.From.Ha + (rod.To.Ha - rod.From.Ha) * t); pull[rod.From.B] += h * (rod.From.Hb + (rod.To.Hb - rod.From.Hb) * t); pull[rod.From.C] += h * (rod.From.Hc + (rod.To.Hc - rod.From.Hc) * t);
            }
            foreach (var n in b.Tiles)
            {
                var d = Far(mTile[n], q, out var v, out var w) - mTile[n].Half - near; if (d > NotShared) continue; var h = (float)Math.Exp(-d / Shared); var u = 1 - v - w; ref readonly var t = ref mTile[n];
                pull[t.Ha.A] += h * (t.Ha.Ha * u + t.Hb.Ha * v + t.Hc.Ha * w); pull[t.Ha.B] += h * (t.Ha.Hb * u + t.Hb.Hb * v + t.Hc.Hb * w); pull[t.Ha.C] += h * (t.Ha.Hc * u + t.Hb.Hc * v + t.Hc.Hc * w);
            }
            var sum = 0f; var from = much.Count;
            for (var e = 0; e < 4; e++)
            {
                var best = 0; for (var n = 1; n < pull.Length; n++) if (pull[n] > pull[best]) best = n;
                on.Add((byte)best); much.Add(pull[best]); sum += pull[best]; pull[best] = 0;
            }
            for (var e = 0; e < 4; e++) much[from + e] = sum > 0 ? much[from + e] / sum : e == 0 ? 1 : 0;
        }
    }
}
