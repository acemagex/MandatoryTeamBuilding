// Spike, not shipped: cuts a posed mesh in two along a plane and closes the cut. Plain C# 5, no Unity calls, off-thread safe.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // One side of a cut. From/To/Part say where each new point lies on an old edge, so uv, normals and bone weights follow by the same mix.
    public sealed class Half
    {
        public readonly List<int> Old = new List<int>();        // for kept points: the old point; -1 for new ones
        public readonly List<int> From = new List<int>(), To = new List<int>(); public readonly List<float> Part = new List<float>();
        public readonly List<P3> At = new List<P3>(); public readonly List<int> Skin = new List<int>();     // the old surface
        public readonly List<int> Starts = new List<int>();     // where each of the parts given to the cut begins in Skin
        public readonly List<P3> CapAt = new List<P3>(); public readonly List<int> Cap = new List<int>();   // the closed cut, flat, facing out
    }

    public static class Slicer
    {
        public struct Flat { public float X, Y; public Flat(float x, float y) { X = x; Y = y; } }

        // Points with Dot(p, normal) > away go to the first half.
        public static Half[] Cut(P3[] at, int[] triangles, P3 normal, float away, int[] parts = null)
        {
            var side = new float[at.Length]; for (var i = 0; i < at.Length; i++) side[i] = P3.Dot(at[i], normal) - away;
            var edges = new List<P3>(); var half = Split(at, triangles, side, edges, parts); Close(half, edges, normal); return half;
        }

        // A hole along a line: the first half is the body without it. Its lining is a tube from where the line goes in to where it comes out.
        public static Half Hole(P3[] at, int[] triangles, P3 start, P3 along, float length, float radius, int[] parts = null)
        {
            var side = new float[at.Length];
            for (var i = 0; i < at.Length; i++) { var d = at[i] - start; var t = P3.Dot(d, along); side[i] = Math.Max((d - along * t).Length - radius, Math.Max(-t, t - length)); }
            var edges = new List<P3>(); var half = Split(at, triangles, side, edges, parts); if (edges.Count == 0) return half[0];
            var u = P3.Cross(Math.Abs(along.Y) < 0.9f ? new P3(0, 1, 0) : new P3(1, 0, 0), along); u = u * (1 / u.Length); var v = P3.Cross(along, u); const int Round = 20; var ring = 6;
            // Where the skin is at each angle, so the lining meets it on a slope too. Angles the cut missed take their neighbour's.
            var near = new float[Round]; var far = new float[Round]; for (var i = 0; i < Round; i++) { near[i] = float.MaxValue; far[i] = float.MinValue; }
            foreach (var e in edges)
            {
                var d = e - start; var t = P3.Dot(d, along); var i = ((int)Math.Round(Math.Atan2(P3.Dot(d, v), P3.Dot(d, u)) * Round / (2 * Math.PI)) + Round) % Round;
                near[i] = Math.Min(near[i], t); far[i] = Math.Max(far[i], t);
            }
            for (var k = 0; k < Round * 2; k++) { int i = k % Round, o = (i + Round - 1) % Round; if (near[i] == float.MaxValue) { near[i] = near[o]; far[i] = far[o]; } }
            for (var r = 0; r <= ring; r++) for (var i = 0; i < Round; i++)
            {
                var angle = i * Math.PI * 2 / Round; var ragged = radius * (0.97f + 0.05f * (float)Math.Sin(i * 2.4f + r * 1.7f));
                half[0].CapAt.Add(start + along * (near[i] + 0.002f + (far[i] - near[i] - 0.004f) * r / ring) + u * ((float)Math.Cos(angle) * ragged) + v * ((float)Math.Sin(angle) * ragged));
                if (r == ring) continue; int a = r * Round + i, b = r * Round + (i + 1) % Round, c = a + Round, d = b + Round;
                half[0].Cap.Add(a); half[0].Cap.Add(c); half[0].Cap.Add(b); half[0].Cap.Add(b); half[0].Cap.Add(c); half[0].Cap.Add(d);   // seen from inside the hole
            }
            return half[0];
        }

        // Splits a surface where side changes sign. edges gets the cut line through each triangle, in pairs, the first half on its left.
        static Half[] Split(P3[] at, int[] triangles, float[] side, List<P3> edges, int[] parts)
        {
            for (var i = 0; i < side.Length; i++) if (Math.Abs(side[i]) < 1e-6f) side[i] = 1e-6f;
            var half = new[] { new Half(), new Half() };
            var kept = new[] { new int[at.Length], new int[at.Length] }; var made = new[] { new Dictionary<long, int>(), new Dictionary<long, int>() };
            var corner = new int[3]; var part = 0;
            for (var t = 0; t < triangles.Length; t += 3)
            {
                while (parts != null && part < parts.Length && parts[part] <= t) { half[0].Starts.Add(half[0].Skin.Count); half[1].Starts.Add(half[1].Skin.Count); part++; }
                corner[0] = triangles[t]; corner[1] = triangles[t + 1]; corner[2] = triangles[t + 2];
                bool a = side[corner[0]] > 0, b = side[corner[1]] > 0, c = side[corner[2]] > 0;
                if (a == b && b == c) { var h = a ? 0 : 1; for (var k = 0; k < 3; k++) half[h].Skin.Add(Keep(half[h], kept[h], at, corner[k])); continue; }
                var lone = a == b ? 2 : b == c ? 0 : 1; int p = corner[lone], q = corner[(lone + 1) % 3], r = corner[(lone + 2) % 3];
                int one = side[p] > 0 ? 0 : 1, two = 1 - one;
                int p1 = Keep(half[one], kept[one], at, p), pq1 = New(half[one], made[one], at, side, p, q), pr1 = New(half[one], made[one], at, side, p, r);
                half[one].Skin.Add(p1); half[one].Skin.Add(pq1); half[one].Skin.Add(pr1);
                int q2 = Keep(half[two], kept[two], at, q), r2 = Keep(half[two], kept[two], at, r), pq2 = New(half[two], made[two], at, side, p, q), pr2 = New(half[two], made[two], at, side, p, r);
                half[two].Skin.Add(pq2); half[two].Skin.Add(q2); half[two].Skin.Add(r2); half[two].Skin.Add(pq2); half[two].Skin.Add(r2); half[two].Skin.Add(pr2);
                if (one == 0) { edges.Add(half[one].At[pq1]); edges.Add(half[one].At[pr1]); } else { edges.Add(half[one].At[pr1]); edges.Add(half[one].At[pq1]); }
            }
            return half;
        }

        static int Keep(Half h, int[] kept, P3[] at, int i)
        {
            if (kept[i] == 0) { h.Old.Add(i); h.From.Add(i); h.To.Add(i); h.Part.Add(0); h.At.Add(at[i]); kept[i] = h.At.Count; }
            return kept[i] - 1;
        }

        static int New(Half h, Dictionary<long, int> made, P3[] at, float[] side, int a, int b)
        {
            if (a > b) { var s = a; a = b; b = s; }
            var key = (long)a << 32 | (uint)b; int found; if (made.TryGetValue(key, out found)) return found;
            var part = side[a] / (side[a] - side[b]);
            h.Old.Add(-1); h.From.Add(a); h.To.Add(b); h.Part.Add(part); h.At.Add(at[a] + (at[b] - at[a]) * part); return made[key] = h.At.Count - 1;
        }

        // The suit is many open shells inside each other, so its outline seldom closes. The outlines are joined end to end over small gaps
        // and only the outer ones filled: flesh, bone and padding are painted on that by distance from the edge, not modelled.
        static void Close(Half[] half, List<P3> edges, P3 normal)
        {
            var u = Math.Abs(normal.Y) < 0.9f ? P3.Cross(new P3(0, 1, 0), normal) : P3.Cross(new P3(1, 0, 0), normal); u = u * (1 / u.Length); var v = P3.Cross(normal, u);
            foreach (var loop in Outlines(edges, u, v))
            {
                var flat = new List<Flat>(); foreach (var p in loop) flat.Add(new Flat(P3.Dot(p, u), P3.Dot(p, v)));
                var fill = Fill(flat);
                for (var h = 0; h < 2; h++)
                {
                    var first = half[h].CapAt.Count; half[h].CapAt.AddRange(loop);
                    for (var i = 0; i < fill.Count; i += 3) { half[h].Cap.Add(first + fill[i]); half[h].Cap.Add(first + fill[i + (h == 0 ? 2 : 1)]); half[h].Cap.Add(first + fill[i + (h == 0 ? 1 : 2)]); }
                }
            }
        }

        // One closed line around each separate lump of the cut (one per limb), by walking a coarse grid of what the cut crosses.
        public static List<List<P3>> Outlines(List<P3> edges, P3 u, P3 v)
        {
            var made = new List<List<P3>>(); if (edges.Count == 0) return made;
            const float Step = 0.006f; float lowX = float.MaxValue, lowY = float.MaxValue, highX = float.MinValue, highY = float.MinValue; var depth = 0f;
            var x = new float[edges.Count]; var y = new float[edges.Count];
            for (var i = 0; i < edges.Count; i++) { x[i] = P3.Dot(edges[i], u); y[i] = P3.Dot(edges[i], v); lowX = Math.Min(lowX, x[i]); lowY = Math.Min(lowY, y[i]); highX = Math.Max(highX, x[i]); highY = Math.Max(highY, y[i]); }
            var n = P3.Cross(u, v); depth = P3.Dot(edges[0], n);
            int w = (int)((highX - lowX) / Step) + 7, t = (int)((highY - lowY) / Step) + 7; var wall = new bool[w * t];
            for (var i = 0; i < edges.Count; i += 2)
            {
                float dx = x[i + 1] - x[i], dy = y[i + 1] - y[i]; var steps = (int)(Math.Sqrt(dx * dx + dy * dy) / Step * 2) + 1;
                for (var s = 0; s <= steps; s++) wall[(int)((x[i] + dx * s / steps - lowX) / Step) + 3 + ((int)((y[i] + dy * s / steps - lowY) / Step) + 3) * w] = true;
            }
            // Thicken by one so gaps under a centimetre close, flood the outside, thin back by one.
            var thick = new bool[w * t];
            for (var j = 1; j < t - 1; j++) for (var i = 1; i < w - 1; i++) thick[i + j * w] = wall[i + j * w] || wall[i - 1 + j * w] || wall[i + 1 + j * w] || wall[i + (j - 1) * w] || wall[i + (j + 1) * w];
            var outside = new bool[w * t]; var todo = new Stack<int>(); todo.Push(0); outside[0] = true;
            while (todo.Count > 0)
            {
                int c = todo.Pop(), i = c % w, j = c / w;
                for (var k = 0; k < 4; k++) { int a = i + (k == 0 ? 1 : k == 1 ? -1 : 0), b = j + (k == 2 ? 1 : k == 3 ? -1 : 0); if (a < 0 || b < 0 || a >= w || b >= t || outside[a + b * w] || thick[a + b * w]) continue; outside[a + b * w] = true; todo.Push(a + b * w); }
            }
            var solid = new bool[w * t];
            for (var j = 1; j < t - 1; j++) for (var i = 1; i < w - 1; i++) solid[i + j * w] = !(outside[i + j * w] || outside[i - 1 + j * w] || outside[i + 1 + j * w] || outside[i + (j - 1) * w] || outside[i + (j + 1) * w]);
            var walked = new bool[w * t];
            for (var j = 1; j < t - 1; j++) for (var i = 1; i < w - 1; i++)
            {
                if (!solid[i + j * w] || solid[i - 1 + j * w] || walked[i + j * w]) continue;
                // Around the corners of the cells, solid on the left.
                var loop = new List<P3>(); int cx = i, cy = j, dir = 3, sx = i, sy = j, guard = 0;   // down the left side of the first cell
                cy = j + 1; sy = cy; sx = cx; var area = 0f; Flat last = new Flat(cx, cy);
                do
                {
                    int nx = cx + (dir == 0 ? 1 : dir == 2 ? -1 : 0), ny = cy + (dir == 1 ? 1 : dir == 3 ? -1 : 0);
                    area += last.X * ny - nx * last.Y; last = new Flat(nx, ny); cx = nx; cy = ny;
                    if (dir == 3) walked[cx + cy * w] = true;
                    loop.Add(u * ((cx - 3) * Step + lowX) + v * ((cy - 3) * Step + lowY) + n * depth);
                    // ahead-left and ahead-right cells
                    int ax = dir == 0 ? cx : dir == 1 ? cx - 1 : dir == 2 ? cx - 1 : cx, ay = dir == 0 ? cy : dir == 1 ? cy : dir == 2 ? cy - 1 : cy - 1;
                    int bx = dir == 0 ? cx : dir == 1 ? cx : dir == 2 ? cx - 1 : cx - 1, by = dir == 0 ? cy - 1 : dir == 1 ? cy : dir == 2 ? cy : cy - 1;
                    bool left = solid[ax + ay * w], right = solid[bx + by * w];
                    if (!left) dir = (dir + 1) % 4; else if (right) dir = (dir + 3) % 4;
                } while ((cx != sx || cy != sy) && ++guard < 20000);
                if (Math.Abs(area) * 0.5f * Step * Step > 0.0002f && area > 0) made.Add(Round(loop));   // not the crumbs, nor holes
            }
            return made;
        }

        // The staircase of the grid, evened out and thinned.
        static List<P3> Round(List<P3> loop)
        {
            for (var round = 0; round < 3; round++) { var old = loop.ToArray(); for (var i = 0; i < old.Length; i++) loop[i] = (old[(i + old.Length - 1) % old.Length] + old[i] * 2 + old[(i + 1) % old.Length]) * 0.25f; }
            var few = new List<P3>(); for (var i = 0; i < loop.Count; i += 2) few.Add(loop[i]); return few.Count < 3 ? loop : few;
        }

        // Ear clipping: outlines here have a hundred or so points.
        public static List<int> Fill(List<Flat> p)
        {
            var tri = new List<int>(); var left = new List<int>(); for (var i = 0; i < p.Count; i++) left.Add(i);
            var area = 0f; for (var i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; area += p[i].X * q.Y - q.X * p[i].Y; } if (area < 0) left.Reverse();
            var stuck = 0; var at = 0;
            while (left.Count > 3 && stuck < left.Count)
            {
                at %= left.Count; int a = left[(at + left.Count - 1) % left.Count], b = left[at], c = left[(at + 1) % left.Count]; var ear = Turn(p[a], p[b], p[c]) > 0;
                for (var i = 0; ear && i < left.Count; i++) { var d = left[i]; if (d != a && d != b && d != c && Turn(p[a], p[b], p[d]) >= 0 && Turn(p[b], p[c], p[d]) >= 0 && Turn(p[c], p[a], p[d]) >= 0) ear = false; }
                if (!ear) { at++; stuck++; continue; }
                tri.Add(a); tri.Add(b); tri.Add(c); left.RemoveAt(at); stuck = 0; at++;
            }
            if (left.Count == 3) { tri.Add(left[0]); tri.Add(left[1]); tri.Add(left[2]); }
            return tri;
        }
        static float Turn(Flat a, Flat b, Flat c) { return (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X); }
    }
}
