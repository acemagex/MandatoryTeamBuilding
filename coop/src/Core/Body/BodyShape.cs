// The whole suit as plain arrays, resting, in the body's own space. The figure others see, the own body, wounds and halves are all made from
// this, on any thread. What comes out is one PartMesh for each part of the suit, ready to become a mesh in one go.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public enum SuitPart { Cloth, Pads, Plate, Gloves, Helmet, Pack, Flesh, Patch, Broken }   // Flesh: what a cut lays open. Patch: what a patch kit puts over that (SuitPatch.cs). Broken: the dark inside of plates and cloth that broke (Crush.cs)

    public sealed class ShapePart
    {
        public string Name; public SuitPart Kind;
        public int Material;        // its number in the list of the suit's materials; -1 for flesh, Grey for a patch, Torn for the inside of the suit, Edge for where something hard broke, Crease for where glass did, Hollow for the dark in a helmet
        public int First, Count;    // where its triangles are in Tri
        public int Wound = Never;   // for flesh: the number of the wound that laid it open. A patch kit closes all up to one number
        public float Since = Cold;  // for flesh: when a splitsaw laid it open, by the game's clock. Its end glows from then on (SawMarks.cs)
        public int Bone = -1; public P3 Middle;   // for such an end: where it is, as that bone sees it (CutHeat.Light)
        public CutPlane Plane;      // for flesh: the cut that laid it open, as long as its end shows the plain picture (Section.Fill). Otherwise null

        public const int Never = int.MaxValue;   // no kit closes it
        public const float Cold = float.NegativeInfinity;   // nothing hot has made it
        public const int Grey = -2, Torn = -3, Edge = -4, Crease = -5, Hollow = -6;

        public ShapePart At(int first, int count) { return new ShapePart { Name = Name, Kind = Kind, Material = Material, Wound = Wound, Since = Since, Bone = Bone, Middle = Middle, Plane = Plane, First = first, Count = count }; }
    }

    public sealed class BodyShape
    {
        public P3[] At, Out;        // points, and which way the surface faces there
        public float[] Side;        // tangents, 4 each: for the relief in the pictures
        public float[] Uv;          // 2 each
        public Skin Skin;
        public int[] Tri;
        public ShapePart[] Parts;
        public int[] Piece;         // which loose piece of the suit each point belongs to
        public int[] Under;         // for cloth deep under a pad: that pad's piece. Inner for the lining that a cut leaves inside the cloth. Otherwise -1
        public const int Inner = -2;
        public int Pieces;          // how many there are
        public int[] Lump;          // for a piece of a body, by bone: -1 for one it has lost, and the same number for those that hang together. Null for a whole one

        public bool Has(int bone) { return Lump == null || Lump[bone] >= 0; }

        // Which bones the skin of one part follows.
        public bool[] Follows(int part)
        {
            var follows = new bool[Bones.All]; var p = Parts[part];
            for (var t = p.First; t < p.First + p.Count; t++) for (var k = Tri[t] * 4; k < Tri[t] * 4 + 4; k++) if (Skin.Weight[k] > 0) follows[Skin.Bone[k]] = true;
            return follows;
        }

        // Cloth that lies deep under a pad isn't drawn. shown: the pieces that are; null for all of them.
        public bool Hidden(int triangle, bool[] shown)
        {
            for (var k = 0; k < 3; k++) { var u = Under[Tri[triangle + k]]; if (u < 0 || (shown != null && !shown[u])) return false; }
            return true;
        }

        // One part, with only the points and triangles that keep says yes to (it gets the place of a triangle in Tri). Null when nothing is left.
        public PartMesh Take(int part, Func<int, bool> keep)
        {
            var p = Parts[part]; var into = new Dictionary<int, int>(); var from = new List<int>(); var tri = new List<int>(p.Count);
            for (var t = p.First; t < p.First + p.Count; t += 3)
            {
                if (keep != null && !keep(t)) continue;
                for (var k = 0; k < 3; k++)
                {
                    var i = Tri[t + k];
                    if (!into.TryGetValue(i, out var n)) { into[i] = n = from.Count; from.Add(i); }
                    tri.Add(n);
                }
            }
            if (tri.Count == 0) return null;
            var m = new PartMesh { Part = part, Name = p.Name, Kind = p.Kind, Material = p.Material, Wound = p.Wound, At = new P3[from.Count], Out = new P3[from.Count], Side = new float[from.Count * 4], Uv = new float[from.Count * 2], Skin = new Skin(from.Count), Tri = tri.ToArray() };
            for (var n = 0; n < from.Count; n++)
            {
                var i = from[n]; m.At[n] = At[i]; m.Out[n] = Out[i];
                Array.Copy(Side, i * 4, m.Side, n * 4, 4); Array.Copy(Uv, i * 2, m.Uv, n * 2, 2);
                Array.Copy(Skin.Bone, i * 4, m.Skin.Bone, n * 4, 4); Array.Copy(Skin.Weight, i * 4, m.Skin.Weight, n * 4, 4);
            }
            return m;
        }

        // The figure as others see it. skip: parts that need no new mesh, or null.
        public List<PartMesh> Whole(bool[] skip = null)
        {
            var made = new List<PartMesh>();
            for (var p = 0; p < Parts.Length; p++) { if (skip != null && p < skip.Length && skip[p]) continue; var m = Take(p, t => !Hidden(t, null)); if (m != null) made.Add(m); }
            return made;
        }

        // Puts several parts behind each other in one shape. The pieces of each are numbered on from the last one's.
        public static BodyShape Join(IList<BodyShape> all)
        {
            int points = 0, tri = 0, parts = 0; foreach (var s in all) { points += s.At.Length; tri += s.Tri.Length; parts += s.Parts.Length; }
            var j = new BodyShape { At = new P3[points], Out = new P3[points], Side = new float[points * 4], Uv = new float[points * 2], Skin = new Skin(points), Tri = new int[tri], Parts = new ShapePart[parts], Piece = new int[points], Under = new int[points] };
            int point = 0, corner = 0, part = 0;
            foreach (var s in all)
            {
                var n = s.At.Length;
                Array.Copy(s.At, 0, j.At, point, n); Array.Copy(s.Out, 0, j.Out, point, n); Array.Copy(s.Side, 0, j.Side, point * 4, n * 4); Array.Copy(s.Uv, 0, j.Uv, point * 2, n * 2);
                Array.Copy(s.Skin.Bone, 0, j.Skin.Bone, point * 4, n * 4); Array.Copy(s.Skin.Weight, 0, j.Skin.Weight, point * 4, n * 4);
                for (var i = 0; i < n; i++) { j.Piece[point + i] = s.Piece[i] + j.Pieces; j.Under[point + i] = -1; }
                for (var i = 0; i < s.Tri.Length; i++) j.Tri[corner + i] = s.Tri[i] + point;
                foreach (var p in s.Parts) j.Parts[part++] = p.At(p.First + corner, p.Count);
                point += n; corner += s.Tri.Length; j.Pieces += s.Pieces;
            }
            return j;
        }
    }

    // One part of a figure, with nothing in it that isn't drawn.
    public sealed class PartMesh
    {
        public int Part;            // its place in the shape's Parts
        public string Name; public SuitPart Kind; public int Material, Wound;
        public P3[] At, Out; public float[] Side, Uv; public Skin Skin; public int[] Tri;
    }

    // Tangents, for the relief that the materials paint on. Unity can work them out too, but only on the game's own thread, where they were most of a cut's hitch.
    public static class Relief
    {
        public static void Find(P3[] at, P3[] outward, float[] uv, int[] tri, float[] side)
        {
            var n = at.Length; P3[] along = new P3[n], across = new P3[n];   // where the picture's right and up go
            for (var t = 0; t < tri.Length; t += 3)
            {
                int a = tri[t], b = tri[t + 1], c = tri[t + 2]; P3 p = at[b] - at[a], q = at[c] - at[a];
                float u1 = uv[b * 2] - uv[a * 2], v1 = uv[b * 2 + 1] - uv[a * 2 + 1], u2 = uv[c * 2] - uv[a * 2], v2 = uv[c * 2 + 1] - uv[a * 2 + 1], area = u1 * v2 - u2 * v1;
                if (Math.Abs(area) < 1e-14f) continue;
                P3 right = (p * v2 - q * v1) * (1 / area), up = (q * u1 - p * u2) * (1 / area);
                right = right.Unit; up = up.Unit;
                along[a] += right; along[b] += right; along[c] += right; across[a] += up; across[b] += up; across[c] += up;
            }
            for (var i = 0; i < n; i++) Put(side, i, outward[i], along[i], P3.Dot(P3.Cross(outward[i], along[i]), across[i]) < 0 ? -1 : 1);
        }

        // Any direction along the surface will do where the picture has none.
        public static void Put(float[] side, int i, P3 outward, P3 along, float hand)
        {
            var s = along.Across(outward).Unit;
            if (s.Length < 0.5f) s = P3.Cross(outward, Math.Abs(outward.X) < 0.9f ? P3.Right : P3.Up).Unit;
            side[i * 4] = s.X; side[i * 4 + 1] = s.Y; side[i * 4 + 2] = s.Z; side[i * 4 + 3] = hand;
        }
    }
}
