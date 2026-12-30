// Whether the dark that lies behind the cracks of a crushed suit (src\Core\Body\Flat.cs) comes to lie in or before a plate: a black patch on it, as in run 260 of 2026-12-30. It came up on one body of five, so nobody should have to find it in a picture.
// The offline tests use this (CrushTests.cs), and so do the runs in the game (test\game\ShipCoop.Tests.csproj).
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    static class Darkness
    {
        public const float Most = 2;   // square centimetres. The squares here are 4 mm wide and those that the mod measures with 6, so along a steep wall single ones can be left. The patch that one saw had about 50.
        public const float Square = 0.16f;   // of them each

        // The most of it on this suit, in square centimetres, from the way that the first thing pressed and the five others.
        public static float Before(Skeleton body, BodyShape suit, IEnumerable<Met> places)
        {
            foreach (var met in places) { var most = 0; foreach (var side in Round(body.SkinTurned[met.Bone] * met.Way, false)) most = Math.Max(most, Of(suit, side).Before); return most * Square; } return 0;
        }

        // Six sides by the way that something pressed, or with the eight slants between them.
        public static IEnumerable<P3> Round(P3 way, bool slants)
        {
            way = way.Unit; P3 v = (Math.Abs(way.Y) > 0.8f ? P3.Ahead : P3.Up).Across(way).Unit, u = P3.Cross(v, way); for (var n = 0; n < 27; n++) { int x = n % 3 - 1, y = n / 3 % 3 - 1, z = n / 9 - 1, many = Math.Abs(x) + Math.Abs(y) + Math.Abs(z); if (many == 1 || (slants && many == 3)) yield return (u * x + v * y + way * z).Unit; }
        }

        // Looked at from straight before a side, in squares of 4 mm: where the dark is what one sees although a plate is right there (Before), where one sees the dark at all, and the widest square of that, in metres. Through: where one looks right through somebody, although there is something hard close by on two opposite sides.
        public static (int Before, int Dark, float Widest, int Through) Of(BodyShape s, P3 side)
        {
            const float Step = 0.004f; P3 v = (Math.Abs(side.Y) > 0.8f ? P3.Ahead : P3.Up).Across(side).Unit, u = P3.Cross(v, side); float a0 = 9, a1 = -9, b0 = 9, b1 = -9; bool Hard(ShapePart p) => p.Kind == SuitPart.Plate || p.Kind == SuitPart.Pack || p.Kind == SuitPart.Helmet;
            foreach (var p in s.Parts) if (Hard(p)) for (var t = p.First; t < p.First + p.Count; t++) { var w = s.At[s.Tri[t]]; float a = P3.Dot(w, u), b = P3.Dot(w, v); a0 = Math.Min(a0, a); a1 = Math.Max(a1, a); b0 = Math.Min(b0, b); b1 = Math.Max(b1, b); }
            int wide = (int)((a1 - a0) / Step) + 1, high = (int)((b1 - b0) / Step) + 1; float[] dark = new float[wide * high], hard = new float[wide * high], rest = new float[wide * high]; for (var i = 0; i < dark.Length; i++) dark[i] = hard[i] = rest[i] = -9;
            foreach (var p in s.Parts)
            {
                var on = p.Material == ShapePart.Torn ? dark : Hard(p) ? hard : rest; for (var t = p.First; t < p.First + p.Count; t += 3)
                {
                    P3 In(int k) { var w = s.At[s.Tri[t + k]]; return new P3((P3.Dot(w, u) - a0) / Step, (P3.Dot(w, v) - b0) / Step, P3.Dot(w, side)); } P3 one = In(0), two = In(1), three = In(2); var area = (two.X - one.X) * (three.Y - one.Y) - (three.X - one.X) * (two.Y - one.Y); if (area < 1e-6f) continue;   // what looks away isn't drawn
                    for (var y = Math.Max(0, (int)Math.Ceiling(Math.Min(one.Y, Math.Min(two.Y, three.Y)))); y <= Math.Min(high - 1, Math.Max(one.Y, Math.Max(two.Y, three.Y))); y++) for (var x = Math.Max(0, (int)Math.Ceiling(Math.Min(one.X, Math.Min(two.X, three.X)))); x <= Math.Min(wide - 1, Math.Max(one.X, Math.Max(two.X, three.X))); x++)
                    {
                        float q = ((two.X - x) * (three.Y - y) - (three.X - x) * (two.Y - y)) / area, r = ((three.X - x) * (one.Y - y) - (one.X - x) * (three.Y - y)) / area, w = 1 - q - r; if (q < 0 || r < 0 || w < 0) continue; var z = q * one.Z + r * two.Z + w * three.Z; if (z > on[y * wide + x]) on[y * wide + x] = z;
                    }
                }
            }
            int before = 0, all = 0, through = 0; var most = 0; const int Close = 5; bool Any(int x, int y, int by, int over) { for (var k = 1; k <= Close; k++) { int i = x + by * k, j = y + over * k; if (i >= 0 && j >= 0 && i < wide && j < high && hard[j * wide + i] > -9) return true; } return false; }
            for (var y = 0; y < high; y++) for (var x = 0; x < wide; x++) { var i = y * wide + x; if (dark[i] <= -9 && hard[i] <= -9 && rest[i] <= -9 && ((Any(x, y, 1, 0) && Any(x, y, -1, 0)) || (Any(x, y, 0, 1) && Any(x, y, 0, -1)))) through++; }
            var square = new int[wide * high]; for (var y = 0; y < high; y++) for (var x = 0; x < wide; x++)
            {
                var i = y * wide + x; if (dark[i] <= -9 || rest[i] > dark[i] || hard[i] > dark[i] + 0.0001f) continue;   // in the same plane it flickers, so that counts
                all++; if (hard[i] > dark[i] - 0.04f) before++;
                square[i] = x == 0 || y == 0 ? 1 : 1 + Math.Min(square[i - 1], Math.Min(square[i - wide], square[i - wide - 1])); most = Math.Max(most, square[i]);
            }
            return (before, all, most * Step, through);
        }
    }
}
