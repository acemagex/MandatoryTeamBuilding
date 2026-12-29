// How a stain lies on what it is on: a few points that follow the surface. Its picture is several times as wide as the drop was, so a
// flat square would stick out over every edge and float in front of every pipe. No game code: whoever uses it says what is there.
using System;

namespace ShipCoop
{
    public sealed class StainSheet
    {
        // What is at this place of the square, x to the right and z ahead: how far above its middle, and which way it faces. False: nothing.
        public delegate bool Touch(float x, float z, out float high, out P3 outward);

        public const int Most = 5;   // points along each side
        const int Halves = 4;        // times that it halves the way to an edge
        public readonly P3[] At = new P3[Most * Most], Out = new P3[Most * Most];
        public readonly float[] U = new float[Most * Most], V = new float[Most * Most];   // 0 to 1, where in the picture
        public readonly int[] Tri = new int[(Most - 1) * (Most - 1) * 6];
        public int Points, Corners;   // how many of those count
        readonly bool[] mThere = new bool[Most * Most];

        // A point with nothing below it goes back to the edge, and its place in the picture goes with it: so the picture ends there, and nothing of it is bent.
        public void Lay(float half, Touch touch)
        {
            var side = half < 0.07f ? 3 : Most; var mid = side / 2; Points = side * side; Corners = 0;
            for (var n = 0; n < Points; n++)
            {
                float x = (n % side - mid) * half / mid, z = (n / side - mid) * half / mid; mThere[n] = touch(x, z, out var high, out var outward) && outward.Y > 0.2f; if (mThere[n]) Put(n, half, new P3(x, high, z), outward);
            }
            var middle = mid * side + mid; if (!mThere[middle]) { mThere[middle] = true; Put(middle, half, new P3(), P3.Up); }   // the drop itself did meet something here
            for (var n = 0; n < Points; n++)
            {
                if (mThere[n]) continue;
                // From the closest one that is there, on the line across or on the line ahead: like that it reaches along an edge. Or else from the middle.
                int i = n % side - mid, j = n / side - mid, from = middle; for (var k = 1; k <= mid && from == middle; k++) { if (k <= Math.Abs(i) && mThere[n - Math.Sign(i) * k]) from = n - Math.Sign(i) * k; else if (k <= Math.Abs(j) && mThere[n - Math.Sign(j) * k * side]) from = n - Math.Sign(j) * k * side; }
                P3 at = At[from], faces = Out[from]; float low = 0, most = 1, fx = at.X, fz = at.Z, x = i * half / mid, z = j * half / mid;
                for (var k = 0; k < Halves; k++) { var t = (low + most) / 2; float px = fx + (x - fx) * t, pz = fz + (z - fz) * t; if (touch(px, pz, out var high, out var outward) && outward.Y > 0.2f) { low = t; at = new P3(px, high, pz); faces = outward; } else most = t; }
                Put(n, half, at, faces);
            }
            for (var j = 0; j < side - 1; j++) for (var i = 0; i < side - 1; i++)
            {
                int a = j * side + i, b = a + 1, c = a + side, d = c + 1;
                if ((i < mid) == (j < mid)) { Face(a, c, d); Face(a, d, b); } else { Face(a, c, b); Face(b, c, d); }   // so that the cuts run outwards from the middle, as the points were drawn back
            }
        }

        void Put(int n, float half, P3 at, P3 outward) { At[n] = at; Out[n] = outward; U[n] = 0.5f + at.X / half * 0.5f; V[n] = 0.5f + at.Z / half * 0.5f; }

        void Face(int a, int b, int c)
        {
            float x = At[b].X - At[a].X, z = At[b].Z - At[a].Z, u = At[c].X - At[a].X, w = At[c].Z - At[a].Z; if (z * u - x * w < 1e-8f) return;   // nothing is left of it
            Tri[Corners++] = a; Tri[Corners++] = b; Tri[Corners++] = c;
        }
    }
}
