// Cuts a surface in two along a plane, or makes a hole along a line, and closes what that opens. No Unity, any thread.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // One side of a cut.
    public sealed class Half
    {
        // Each point lies on an old edge, From to To, this Part of the way. A kept point has the same one twice. So everything else about it follows by the same mix.
        public readonly List<int> From = new List<int>(), To = new List<int>(); public readonly List<float> Part = new List<float>();
        public readonly List<P3> At = new List<P3>();
        public readonly List<int> Lid = new List<int>();        // for each point: the lid it is on the edge of, -1 for none
        public readonly List<int> Skin = new List<int>();       // the triangles of the old surface
        public readonly List<int> Starts = new List<int>();     // where each of the parts given to the cut begins in Skin
        public readonly List<P3> CapAt = new List<P3>(), CapOut = new List<P3>(); public readonly List<int> CapLid = new List<int>(), Cap = new List<int>();   // what closes it, facing out
        public int Lining = -1;                                 // where in Cap the lining of the skin begins, -1 for none
        public readonly List<int> LiningOf = new List<int>();   // for each point of the lining, the last ones of CapAt: the point of the skin that it lies under
        public bool Cut;                                        // false: nothing was cut
    }

    // One closed line around a lump of a cut, and which lid that is.
    public sealed class Outline { public int Lid; public List<P3> At; }

    // What closes an edge that lies beside the plane, for each part. A wall is for what has a body inside. Straps and pads are thin, and it would hang from them like a ribbon.
    // Cloth gets a lining on its inside as well. Flesh doesn't: it is that already.
    public enum Closing { None, Wall, Lining }

    public static class Slicer
    {
        const int Round = 20, Rings = 6;        // corners of a hole's lining, and steps along it
        const float Grid = 0.006f;              // metres: how finely outlines are found. Gaps in them up to about twice this close
        const float Crumb = 0.0002f;            // square metres: smaller bits of a cut stay open
        const float Flat = 0.001f;              // metres from the lid: an edge further away gets a wall
        const float Lined = 0.08f, Thin = 0.0015f;   // metres from such an edge: the skin has a lining of flesh there, this far inside it
        const float Joined = 0.25f;             // a line of cut skin of which this much belongs to a second limb runs around both

        // Where the cut runs through one triangle: the two new points, by their numbers in each half.
        struct Seam { public int Tri, A0, B0, A1, B1; }

        // Points with Dot(p, normal) > away go to the first half. parts: where the triangles of each part begin. normal is one metre long.
        public static Half[] Cut(P3[] at, int[] triangles, P3 normal, float away, int[] parts)
        {
            var side = new float[at.Length]; for (var i = 0; i < at.Length; i++) side[i] = P3.Dot(at[i], normal) - away;
            return Cut(at, triangles, side, normal, away, null, parts);
        }

        // side: which half each point goes to, more than 0 for the first, and how far it is from the plane. normal: what the lids lie across, and depth: how far along it.
        // also: when there, a point of the first half has to have more than 0 here too. So the cut follows the plane as far as the one says, and leaves it where the other does.
        // limb: which limb each point belongs to, so that two limbs that lie against each other get a lid each. Null when it doesn't matter.
        // closing: null for nothing. inner: the points of an older cut's lining, or null. It lies inside the skin, so nothing is closed for it.
        public static Half[] Cut(P3[] at, int[] triangles, float[] side, P3 normal, float depth, int[] limb, int[] parts, Closing[] closing = null, float[] also = null, bool[] inner = null)
        {
            var seams = new List<Seam>(); var half = Split(at, triangles, side, also, inner, seams, parts); if (seams.Count == 0) return half;
            var lid = Lids(half[0], seams, limb); var edges = new List<P3>(seams.Count * 2);
            for (var i = 0; i < seams.Count; i++) { var s = seams[i]; edges.Add(half[0].At[s.A0]); edges.Add(half[0].At[s.B0]); half[0].Lid[s.A0] = half[0].Lid[s.B0] = half[1].Lid[s.A1] = half[1].Lid[s.B1] = lid[i]; }
            Close(half, edges, lid, normal, depth); if (closing != null) Wall(half, seams, lid, normal, depth, parts, closing, inner);
            return half;
        }

        // A hole along a line, from start on and right through. may: which points it can touch, null for all. The lining is a tube from where the line goes in
        // to where it comes out; a single sheet has none.
        public static Half Hole(P3[] at, int[] triangles, P3 start, P3 along, float radius, bool[] may, int[] parts, bool[] inner = null)
        {
            var side = new float[at.Length];
            for (var i = 0; i < at.Length; i++) { var d = at[i] - start; var t = P3.Dot(d, along); side[i] = may != null && !may[i] ? 1 : Math.Max((d - along * t).Length - radius, -t); }
            var seams = new List<Seam>(); var half = Split(at, triangles, side, null, inner, seams, parts)[0]; if (seams.Count == 0) return half;
            foreach (var s in seams) half.Lid[s.A0] = half.Lid[s.B0] = 0;

            P3 u = P3.Cross(Math.Abs(along.Y) < 0.9f ? P3.Up : P3.Right, along).Unit, v = P3.Cross(along, u);
            // Where the skin is at each angle, so the lining meets it on a slope too. Skin that faces the shot is where it goes in, skin that faces away where it comes out.
            float[] near = new float[Round], far = new float[Round]; for (var i = 0; i < Round; i++) { near[i] = float.NaN; far[i] = float.NaN; }
            foreach (var s in seams)
            {
                P3 a = half.At[s.A0] - start, b = half.At[s.B0] - start, corner = at[triangles[s.Tri]];
                var facing = P3.Dot(P3.Cross(at[triangles[s.Tri + 1]] - corner, at[triangles[s.Tri + 2]] - corner).Unit, along); if (Math.Abs(facing) < 0.2f) continue;   // along the shot: the lining of an older hole, or the side of a limb
                var goesIn = facing < 0;
                double from = Math.Atan2(P3.Dot(a, v), P3.Dot(a, u)), turn = Math.Atan2(P3.Dot(b, v), P3.Dot(b, u)) - from; if (turn > Math.PI) turn -= 2 * Math.PI; else if (turn < -Math.PI) turn += 2 * Math.PI;
                var steps = (int)(Math.Abs(turn) * Round * 2 / Math.PI) + 1;   // four for each angle, so none is stepped over
                for (var k = 0; k <= steps; k++)
                {
                    var p = P3.Mix(a, b, k / (float)steps); var t = P3.Dot(p, along); var i = ((int)Math.Round(Math.Atan2(P3.Dot(p, v), P3.Dot(p, u)) * Round / (2 * Math.PI)) + Round) % Round;
                    if (goesIn) { if (!(near[i] <= t)) near[i] = t; } else if (!(far[i] >= t)) far[i] = t;
                }
            }
            if (!Walls(near, far)) return half;

            for (var r = 0; r <= Rings; r++) for (var i = 0; i < Round; i++)
            {
                var angle = i * Math.PI * 2 / Round; var ragged = radius * (0.97f + 0.05f * (float)Math.Sin(i * 2.4f + r * 1.7f)); var out_ = u * (float)Math.Cos(angle) + v * (float)Math.Sin(angle);
                var inside = Math.Min(0.002f, (far[i] - near[i]) / 4);
                half.CapAt.Add(start + along * (near[i] + inside + (far[i] - near[i] - inside * 2) * r / Rings) + out_ * ragged); half.CapOut.Add(-out_); half.CapLid.Add(0);
                if (r == Rings) continue;
                int a = r * Round + i, b = r * Round + (i + 1) % Round, c = a + Round, f = b + Round;
                half.Cap.AddRange(new[] { a, c, b, b, c, f });   // seen from inside the hole
            }
            return half;
        }

        // Fills what is missing at some angles. False when the line doesn't go in and out again anywhere, so there is nothing to line.
        static bool Walls(float[] near, float[] far)
        {
            var both = false;
            for (var i = 0; i < Round; i++) { if (far[i] - near[i] < 0.002f) far[i] = float.NaN; both |= !float.IsNaN(near[i]) && !float.IsNaN(far[i]); }
            if (!both) return false;
            float[] n = (float[])near.Clone(), f = (float[])far.Clone();
            for (var i = 0; i < Round; i++)
            {
                // Small gaps are only where layers of the suit don't meet. A wide one, where the line passes half beside the limb, has no wall: there the tube closes to nothing.
                if (float.IsNaN(n[i])) near[i] = Beside(n, i);
                if (float.IsNaN(f[i])) far[i] = Beside(f, i);
                if (float.IsNaN(n[i]) && float.IsNaN(f[i]) && Open(n, f, i) > 3) near[i] = far[i] = (near[i] + far[i]) * 0.5f;
                if (far[i] < near[i]) near[i] = far[i] = (near[i] + far[i]) * 0.5f;
            }
            return true;
        }
        static float Beside(float[] all, int i)
        {
            for (var k = 1; k <= Round / 2; k++) { float a = all[(i + k) % Round], b = all[(i + Round - k) % Round]; if (!float.IsNaN(a)) return float.IsNaN(b) ? a : (a + b) * 0.5f; if (!float.IsNaN(b)) return b; }
            return 0;   // never: at least one is there
        }
        // How many angles side by side, around this one, have no skin at all.
        static int Open(float[] n, float[] f, int i)
        {
            var count = 1;
            for (var way = 1; way < Round; way += Round - 2) for (var k = (i + way) % Round; count < Round && float.IsNaN(n[k]) && float.IsNaN(f[k]); k = (k + way) % Round) count++;
            return count;
        }

        // Splits a surface where side, or also, changes sign. A triangle of an older lining is left out there: the skin gets a new one where it needs it.
        static Half[] Split(P3[] at, int[] triangles, float[] side, float[] also, bool[] inner, List<Seam> seams, int[] parts)
        {
            var first = new bool[side.Length];
            for (var i = 0; i < side.Length; i++) { if (Math.Abs(side[i]) < 1e-6f) side[i] = 1e-6f; if (also != null && Math.Abs(also[i]) < 1e-6f) also[i] = -1e-6f; first[i] = side[i] > 0 && (also == null || also[i] > 0); }
            var half = new[] { new Half(), new Half() };
            var kept = new[] { new int[at.Length], new int[at.Length] }; var made = new[] { new Dictionary<long, int>(), new Dictionary<long, int>() };
            var corner = new int[3]; var part = 0;
            for (var t = 0; t < triangles.Length; t += 3)
            {
                for (; part < parts.Length && parts[part] <= t; part++) foreach (var h in half) h.Starts.Add(h.Skin.Count);
                corner[0] = triangles[t]; corner[1] = triangles[t + 1]; corner[2] = triangles[t + 2];
                bool a = first[corner[0]], b = first[corner[1]], c = first[corner[2]];
                if (a == b && b == c) { var h = a ? 0 : 1; for (var k = 0; k < 3; k++) half[h].Skin.Add(Keep(half[h], kept[h], at, corner[k])); continue; }
                if (inner != null && inner[corner[0]]) continue;

                // One corner is alone on its side: it keeps a triangle, and the other side gets two.
                var lone = a == b ? 2 : b == c ? 0 : 1; int p = corner[lone], q = corner[(lone + 1) % 3], r = corner[(lone + 2) % 3];
                int one = first[p] ? 0 : 1, two = 1 - one;
                int p1 = Keep(half[one], kept[one], at, p), pq1 = Between(half[one], made[one], at, side, also, p, q), pr1 = Between(half[one], made[one], at, side, also, p, r);
                half[one].Skin.Add(p1); half[one].Skin.Add(pq1); half[one].Skin.Add(pr1);
                int q2 = Keep(half[two], kept[two], at, q), r2 = Keep(half[two], kept[two], at, r), pq2 = Between(half[two], made[two], at, side, also, p, q), pr2 = Between(half[two], made[two], at, side, also, p, r);
                half[two].Skin.Add(pq2); half[two].Skin.Add(q2); half[two].Skin.Add(r2); half[two].Skin.Add(pq2); half[two].Skin.Add(r2); half[two].Skin.Add(pr2);
                seams.Add(one == 0 ? new Seam { Tri = t, A0 = pq1, B0 = pr1, A1 = pq2, B1 = pr2 } : new Seam { Tri = t, A0 = pr2, B0 = pq2, A1 = pr1, B1 = pq1 });
            }
            for (; part < parts.Length; part++) foreach (var h in half) h.Starts.Add(h.Skin.Count);   // parts without a triangle at the end
            half[0].Cut = half[1].Cut = seams.Count > 0;
            return half;
        }

        static int Keep(Half h, int[] kept, P3[] at, int i)
        {
            if (kept[i] == 0) { h.From.Add(i); h.To.Add(i); h.Part.Add(0); h.At.Add(at[i]); h.Lid.Add(-1); kept[i] = h.At.Count; }
            return kept[i] - 1;
        }

        static int Between(Half h, Dictionary<long, int> made, P3[] at, float[] side, float[] also, int a, int b)
        {
            if (a > b) { var s = a; a = b; b = s; }
            var key = (long)a << 32 | (uint)b; if (made.TryGetValue(key, out var found)) return found;
            // From the end that is in the first half, to where the first of the two says no: taking the smaller one at both ends, and going by that, would miss the place.
            var into = side[a] > 0 && (also == null || also[a] > 0); int i = into ? a : b, o = into ? b : a; var part = 1f;
            if (side[o] <= 0) part = side[i] / (side[i] - side[o]);
            if (also != null && also[o] <= 0) part = Math.Min(part, also[i] / (also[i] - also[o]));
            if (!into) part = 1 - part;
            h.From.Add(a); h.To.Add(b); h.Part.Add(part); h.At.Add(P3.Mix(at[a], at[b], part)); h.Lid.Add(-1);
            return made[key] = h.At.Count - 1;
        }

        // A place as one number, to a twentieth of a millimetre: a seam in the picture has two points at the same place, and there the skin is still whole.
        public static long Spot(P3 p) { return Step(p.X) << 42 ^ Step(p.Y) << 21 ^ Step(p.Z); }
        static long Step(float v) { return (long)Math.Round(v * 20000.0) + (1 << 20) & 0x1FFFFF; }

        static int Root(int[] up, int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }

        // Which lid each seam belongs to. Seams that run on from each other are one line around a limb, or a piece of one. It belongs to the limb that most of it
        // follows. Where a good part of it follows another limb too, the cut runs through both, as at the hips or the shoulders, and they share a lid.
        static int[] Lids(Half half, List<Seam> seams, int[] limb)
        {
            var lid = new int[seams.Count]; if (limb == null) return lid;
            var limbs = 0; foreach (var l in limb) limbs = Math.Max(limbs, l + 1);
            var spots = new Dictionary<long, int>(); var spot = new int[seams.Count * 2]; var up = new int[seams.Count * 2]; for (var i = 0; i < up.Length; i++) up[i] = i;
            for (var i = 0; i < seams.Count; i++)
            {
                for (var k = 0; k < 2; k++) { var key = Spot(half.At[k == 0 ? seams[i].A0 : seams[i].B0]); if (!spots.TryGetValue(key, out var n)) spots[key] = n = spots.Count; spot[i * 2 + k] = n; }
                up[Root(up, spot[i * 2])] = Root(up, spot[i * 2 + 1]);
            }
            var much = new float[up.Length * limbs];
            for (var i = 0; i < seams.Count; i++)
            {
                var length = (half.At[seams[i].A0] - half.At[seams[i].B0]).Length + 1e-7f; var line = Root(up, spot[i * 2]);
                for (var k = 0; k < 2; k++) { var p = k == 0 ? seams[i].A0 : seams[i].B0; much[line * limbs + limb[half.Part[p] < 0.5f ? half.From[p] : half.To[p]]] += length; }
            }
            var tied = new int[limbs]; for (var i = 0; i < limbs; i++) tied[i] = i;
            var main = new int[up.Length];
            for (var line = 0; line < up.Length; line++)
            {
                var all = 0f; for (var k = 0; k < limbs; k++) { all += much[line * limbs + k]; if (much[line * limbs + k] > much[line * limbs + main[line]]) main[line] = k; }
                for (var k = 0; k < limbs && all > 0.03f; k++) if (much[line * limbs + k] > all * Joined) tied[Root(tied, k)] = Root(tied, main[line]);   // 0.03: a scrap of a line (each length is counted twice) says nothing about limbs
            }
            for (var i = 0; i < lid.Length; i++) lid[i] = Root(tied, main[Root(up, spot[i * 2])]);
            return lid;
        }

        // The suit is many open shells inside each other, so its outline seldom closes. The outlines are joined end to end over small gaps
        // and only the outer ones filled: flesh, bone and padding are a matter of paint, not of shape.
        static void Close(Half[] half, List<P3> edges, int[] lid, P3 normal, float depth)
        {
            P3 u = P3.Cross(Math.Abs(normal.Y) < 0.9f ? P3.Up : P3.Right, normal).Unit, v = P3.Cross(normal, u);
            foreach (var line in Outlines(edges, lid, u, v, depth))
            {
                var loop = line.At; var x = new float[loop.Count]; var y = new float[loop.Count]; for (var i = 0; i < x.Length; i++) { x[i] = P3.Dot(loop[i], u); y[i] = P3.Dot(loop[i], v); }
                var fill = Fill(x, y);
                for (var h = 0; h < 2; h++)
                {
                    var first = half[h].CapAt.Count; half[h].CapAt.AddRange(loop); foreach (var _ in loop) { half[h].CapOut.Add(h == 0 ? -normal : normal); half[h].CapLid.Add(line.Lid); }
                    for (var i = 0; i < fill.Count; i += 3) { half[h].Cap.Add(first + fill[i]); half[h].Cap.Add(first + fill[i + (h == 0 ? 2 : 1)]); half[h].Cap.Add(first + fill[i + (h == 0 ? 1 : 2)]); }
                }
            }
        }

        // One cloth can go on from a limb to the trunk, as at the armpit. There it is parted beside the plane. From such an edge a wall goes straight to the plane,
        // and there it meets the lid: its outline was drawn around the same edges, as they look along the normal.
        static void Wall(Half[] half, List<Seam> seams, int[] lid, P3 n, float depth, int[] parts, Closing[] closing, bool[] inner)
        {
            for (var h = 0; h < 2; h++)
            {
                var beside = new List<Outline>();
                for (var i = 0; i < seams.Count; i++)
                {
                    var s = seams[i]; var p = parts.Length - 1; while (p > 0 && parts[p] > s.Tri) p--; if (closing[p] == Closing.None) continue;
                    var one = half[h]; P3 a = one.At[h == 0 ? s.A0 : s.B1], b = one.At[h == 0 ? s.B0 : s.A1];   // the way round that the skin has this edge
                    float da = P3.Dot(a, n) - depth, db = P3.Dot(b, n) - depth; if (Math.Max(Math.Abs(da), Math.Abs(db)) < Flat) continue;
                    P3 a2 = a - n * da, b2 = b - n * db; beside.Add(new Outline { Lid = lid[i], At = new List<P3> { (a + b) * 0.5f } });
                    if (da * db < 0) { var x = P3.Mix(a, b, da / (da - db)); Face(one, lid[i], x, a, a2); Face(one, lid[i], b, x, b2); }   // it goes through the plane at x, and the wall faces the other way beyond
                    else Face(one, lid[i], b, a, a2, b2);
                }
                if (beside.Count > 0) Line(half[h], beside, closing, inner);
            }
        }

        // Such an edge folds over itself, and no flat lid fits that everywhere. Whoever looks in through what is left open sees flesh on the inside of the skin, and not that it is empty.
        static void Line(Half half, List<Outline> beside, Closing[] closing, bool[] inner)
        {
            // What an older cut lined already has it.
            var old = new HashSet<long>(); for (var t = 0; inner != null && t < half.Skin.Count; t += 3) if (inner[half.From[half.Skin[t]]]) old.Add(Spot(Middle(half, t)));
            half.Lining = half.Cap.Count; P3 low = beside[0].At[0], high = low;
            foreach (var b in beside) { var p = b.At[0]; low = new P3(Math.Min(low.X, p.X), Math.Min(low.Y, p.Y), Math.Min(low.Z, p.Z)); high = new P3(Math.Max(high.X, p.X), Math.Max(high.Y, p.Y), Math.Max(high.Z, p.Z)); }
            for (var part = 0; part < half.Starts.Count; part++)
            {
                if (closing[part] != Closing.Lining) continue; var end = part + 1 < half.Starts.Count ? half.Starts[part + 1] : half.Skin.Count;
                for (var t = half.Starts[part]; t < end; t += 3)
                {
                    P3 a = half.At[half.Skin[t]], b = half.At[half.Skin[t + 1]], c = half.At[half.Skin[t + 2]], m = Middle(half, t);
                    if (m.X < low.X - Lined || m.Y < low.Y - Lined || m.Z < low.Z - Lined || m.X > high.X + Lined || m.Y > high.Y + Lined || m.Z > high.Z + Lined) continue;
                    var near = -1; var least = Lined * Lined; for (var i = 0; i < beside.Count; i++) { var d = beside[i].At[0] - m; var dd = P3.Dot(d, d); if (dd < least) { least = dd; near = i; } }
                    var facing = P3.Cross(b - a, c - a); if (near < 0 || facing.Length < 1e-9f) continue;
                    var inward = facing.Unit * -Thin; if (old.Contains(Spot(m + inward))) continue; Face(half, beside[near].Lid, a + inward, c + inward, b + inward); half.LiningOf.Add(half.Skin[t]); half.LiningOf.Add(half.Skin[t + 2]); half.LiningOf.Add(half.Skin[t + 1]);
                }
            }
        }

        static P3 Middle(Half half, int t) { return (half.At[half.Skin[t]] + half.At[half.Skin[t + 1]] + half.At[half.Skin[t + 2]]) * (1 / 3f); }

        static void Face(Half half, int lid, params P3[] round)
        {
            var first = half.CapAt.Count; var facing = (round.Length == 3 ? P3.Cross(round[1] - round[0], round[2] - round[0]) : P3.Cross(round[2] - round[0], round[3] - round[1])).Unit;
            foreach (var p in round) { half.CapAt.Add(p); half.CapOut.Add(facing); half.CapLid.Add(lid); }
            for (var k = 2; k < round.Length; k++) { half.Cap.Add(first); half.Cap.Add(first + k - 1); half.Cap.Add(first + k); }
        }

        // One closed line around each separate lump of the cut, by walking a coarse grid of what the cut crosses. edges: in pairs. lid: one number for each pair.
        // Lumps with different numbers get a line each, also where they lie against each other. depth: how far along Cross(u, v) the lines lie, whatever the edges do.
        public static List<Outline> Outlines(List<P3> edges, int[] lid, P3 u, P3 v, float depth)
        {
            var made = new List<Outline>(); if (edges.Count == 0) return made;
            float lowX = float.MaxValue, lowY = float.MaxValue, highX = float.MinValue, highY = float.MinValue;
            var x = new float[edges.Count]; var y = new float[edges.Count];
            for (var i = 0; i < edges.Count; i++) { x[i] = P3.Dot(edges[i], u); y[i] = P3.Dot(edges[i], v); lowX = Math.Min(lowX, x[i]); lowY = Math.Min(lowY, y[i]); highX = Math.Max(highX, x[i]); highY = Math.Max(highY, y[i]); }
            var n = P3.Cross(u, v);
            int w = (int)((highX - lowX) / Grid) + 7, t = (int)((highY - lowY) / Grid) + 7; var wall = new bool[w * t];
            var lids = new List<int>(); foreach (var l in lid) if (!lids.Contains(l)) lids.Add(l);
            var own = new bool[lids.Count][]; for (var l = 0; l < own.Length; l++) own[l] = new bool[w * t];
            for (var i = 0; i < edges.Count; i += 2)
            {
                float dx = x[i + 1] - x[i], dy = y[i + 1] - y[i]; var steps = (int)(Math.Sqrt(dx * dx + dy * dy) / Grid * 2) + 1; var mine = own[lids.IndexOf(lid[i / 2])];
                for (var s = 0; s <= steps; s++)
                {
                    var c = (int)((x[i] + dx * s / steps - lowX) / Grid) + 3 + ((int)((y[i] + dy * s / steps - lowY) / Grid) + 3) * w;
                    wall[c] = mine[c] = true;
                }
            }
            // Each limb has what its own skin goes around, also where two limbs touch or press into each other. What only all of them together go around belongs to the nearest.
            var solid = Inside(wall, w, t);
            if (own.Length == 1) own[0] = solid;
            else
            {
                var of = new int[w * t]; var spread = new Queue<int>(); for (var i = 0; i < of.Length; i++) of[i] = -1;
                for (var l = 0; l < own.Length; l++) { own[l] = Inside(own[l], w, t); for (var i = 0; i < of.Length; i++) if (own[l][i] && of[i] < 0) { of[i] = l; spread.Enqueue(i); } }
                while (spread.Count > 0)
                {
                    var c = spread.Dequeue();
                    for (var k = 0; k < 4; k++) { var o = c + (k == 0 ? 1 : k == 1 ? -1 : k == 2 ? w : -w); if (solid[o] && of[o] < 0) { of[o] = of[c]; own[of[c]][o] = true; spread.Enqueue(o); } }
                }
            }

            var walked = new bool[w * t];
            for (var l = 0; l < own.Length; l++)
            {
                var mine = own[l];
                Array.Clear(walked, 0, walked.Length);
                for (var j = 1; j < t - 1; j++) for (var i = 1; i < w - 1; i++)
                {
                    if (!mine[i + j * w] || mine[i - 1 + j * w] || walked[i + j * w]) continue;
                    // Around the corners of the cells, with this lid's own on the left, beginning down the left side of this one.
                    var loop = new List<P3>(); int startX = i, startY = j + 1, cx = startX, cy = startY, way = 3, guard = 0; var area = 0f;
                    do
                    {
                        int nx = cx + (way == 0 ? 1 : way == 2 ? -1 : 0), ny = cy + (way == 1 ? 1 : way == 3 ? -1 : 0);
                        area += (float)cx * ny - (float)nx * cy; cx = nx; cy = ny;
                        if (way == 3) walked[cx + cy * w] = true;
                        loop.Add(u * ((cx - 3) * Grid + lowX) + v * ((cy - 3) * Grid + lowY) + n * depth);
                        // The cells ahead on the left and ahead on the right.
                        int leftX = way == 0 || way == 3 ? cx : cx - 1, leftY = way == 0 || way == 1 ? cy : cy - 1;
                        int rightX = way == 0 || way == 1 ? cx : cx - 1, rightY = way == 1 || way == 2 ? cy : cy - 1;
                        if (!mine[leftX + leftY * w]) way = (way + 1) % 4; else if (mine[rightX + rightY * w]) way = (way + 3) % 4;
                    } while ((cx != startX || cy != startY || way != 3) && ++guard < 20000);   // where two cells touch only at a corner, it comes past there twice
                    if (area * 0.5f * Grid * Grid > Crumb) made.Add(new Outline { Lid = lids[l], At = Even(loop, n) });   // not the crumbs, nor the holes in it, which are walked the other way round
                }
            }
            return made;
        }

        // What these cells go around, with themselves: thicken them by one so gaps up to a centimetre close, flood the outside, thin back by one.
        static bool[] Inside(bool[] wall, int w, int t)
        {
            bool[] thick = new bool[w * t], outside = new bool[w * t], solid = new bool[w * t]; var todo = new Stack<int>(); todo.Push(0); outside[0] = true;
            for (var j = 1; j < t - 1; j++) for (var i = 1; i < w - 1; i++) thick[i + j * w] = wall[i + j * w] || wall[i - 1 + j * w] || wall[i + 1 + j * w] || wall[i + (j - 1) * w] || wall[i + (j + 1) * w];
            while (todo.Count > 0)
            {
                int c = todo.Pop(), i = c % w, j = c / w;
                for (var k = 0; k < 4; k++)
                {
                    int a = i + (k == 0 ? 1 : k == 1 ? -1 : 0), b = j + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (a < 0 || b < 0 || a >= w || b >= t || outside[a + b * w] || thick[a + b * w]) continue;
                    outside[a + b * w] = true; todo.Push(a + b * w);
                }
            }
            for (var j = 1; j < t - 1; j++) for (var i = 1; i < w - 1; i++) solid[i + j * w] = !(outside[i + j * w] || outside[i - 1 + j * w] || outside[i + 1 + j * w] || outside[i + (j - 1) * w] || outside[i + (j + 1) * w]);
            return solid;
        }

        // The staircase of the grid, evened out and thinned. It ran around whole cells, so it is brought in by half a one, to where the skin is.
        static List<P3> Even(List<P3> loop, P3 n)
        {
            for (var round = 0; round < 3; round++) { var old = loop.ToArray(); for (var i = 0; i < old.Length; i++) loop[i] = (old[(i + old.Length - 1) % old.Length] + old[i] * 2 + old[(i + 1) % old.Length]) * 0.25f; }
            var few = new List<P3>(); for (var i = 0; i < loop.Count; i += 2) few.Add(loop[i] + P3.Cross(n, (loop[(i + 1) % loop.Count] - loop[(i + loop.Count - 1) % loop.Count]).Unit) * (Grid / 2));
            return few.Count < 3 ? loop : few;
        }

        // Fills an outline with triangles by cutting off its ears: outlines here have a hundred or so points.
        public static List<int> Fill(float[] x, float[] y)
        {
            var tri = new List<int>(); var left = new List<int>(); for (var i = 0; i < x.Length; i++) left.Add(i);
            var area = 0f; for (var i = 0; i < x.Length; i++) { var q = (i + 1) % x.Length; area += x[i] * y[q] - x[q] * y[i]; }
            if (area < 0) left.Reverse();
            // Slivers along a straight line only when nothing better is left, and at the very end corners without any area.
            var stuck = 0; var at = 0; var least = 1e-9f;
            while (left.Count > 3)
            {
                if (stuck >= left.Count) { if (least < 0) break; least = least > 0 ? 0 : -1e-9f; stuck = 0; }
                at %= left.Count; int a = left[(at + left.Count - 1) % left.Count], b = left[at], c = left[(at + 1) % left.Count]; var ear = Turn(x, y, a, b, c) > least;
                for (var i = 0; ear && i < left.Count; i++) { var d = left[i]; if (d != a && d != b && d != c && Turn(x, y, a, b, d) >= 0 && Turn(x, y, b, c, d) >= 0 && Turn(x, y, c, a, d) >= 0) ear = false; }
                if (!ear) { at++; stuck++; continue; }
                tri.Add(a); tri.Add(b); tri.Add(c); left.RemoveAt(at); stuck = 0; least = 1e-9f; at++;
            }
            if (left.Count == 3) tri.AddRange(left);
            return tri;
        }
        static float Turn(float[] x, float[] y, int a, int b, int c) { return (x[b] - x[a]) * (y[c] - y[a]) - (y[b] - y[a]) * (x[c] - x[a]); }
    }
}
