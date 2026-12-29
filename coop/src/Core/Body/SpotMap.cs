// The surface of a suit, made quick to search. Its 125,000 triangles lie in runs that are close together, so each run gets the box around it, and only what is in a box that matters is looked at.
// Making the boxes takes milliseconds and is done once for a suit; a search takes next to nothing. No game code here.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class SpotMap
    {
        const int Run = 64 * 3;   // corners

        public readonly P3[] At, Out; public readonly int[] Tri;
        readonly P3[] mLow, mHigh;   // of each run

        public SpotMap(P3[] at, P3[] outward, int[] tri)
        {
            At = at; Out = outward; Tri = tri; var many = (tri.Length + Run - 1) / Run; mLow = new P3[many]; mHigh = new P3[many];
            for (var r = 0; r < many; r++)
            {
                float x0 = float.MaxValue, y0 = x0, z0 = x0, x1 = float.MinValue, y1 = x1, z1 = x1;
                for (int i = r * Run, end = Math.Min(tri.Length, i + Run); i < end; i++)
                {
                    ref var p = ref at[tri[i]];   // no copies: the game's Mono is slow with those
                    if (p.X < x0) x0 = p.X;
                    if (p.X > x1) x1 = p.X;
                    if (p.Y < y0) y0 = p.Y;
                    if (p.Y > y1) y1 = p.Y;
                    if (p.Z < z0) z0 = p.Z;
                    if (p.Z > z1) z1 = p.Z;
                }
                mLow[r] = new P3(x0, y0, z0); mHigh[r] = new P3(x1, y1, z1);
            }
        }

        // The triangles that may be in the box between two corners of it: where each begins in Tri. A few more than are, and never one too few.
        public List<int> Between(P3 one, P3 other)
        {
            const float More = 0.001f;   // rounding
            var low = new P3(Math.Min(one.X, other.X) - More, Math.Min(one.Y, other.Y) - More, Math.Min(one.Z, other.Z) - More); var high = new P3(Math.Max(one.X, other.X) + More, Math.Max(one.Y, other.Y) + More, Math.Max(one.Z, other.Z) + More);
            var found = new List<int>();
            for (var r = 0; r < mLow.Length; r++)
            {
                ref var l = ref mLow[r]; ref var h = ref mHigh[r];
                if (l.X > high.X || h.X < low.X || l.Y > high.Y || h.Y < low.Y || l.Z > high.Z || h.Z < low.Z) continue;
                for (int t = r * Run, end = Math.Min(Tri.Length, t + Run); t < end; t += 3)
                {
                    ref var a = ref At[Tri[t]]; ref var b = ref At[Tri[t + 1]]; ref var c = ref At[Tri[t + 2]];
                    if ((a.X > high.X && b.X > high.X && c.X > high.X) || (a.X < low.X && b.X < low.X && c.X < low.X) || (a.Y > high.Y && b.Y > high.Y && c.Y > high.Y)
                        || (a.Y < low.Y && b.Y < low.Y && c.Y < low.Y) || (a.Z > high.Z && b.Z > high.Z && c.Z > high.Z) || (a.Z < low.Z && b.Z < low.Z && c.Z < low.Z)) continue;
                    found.Add(t);
                }
            }
            return found;
        }

        // The same around a place.
        public List<int> Around(P3 place, float reach) { var off = new P3(reach, reach, reach); return Between(place - off, place + off); }
    }
}
