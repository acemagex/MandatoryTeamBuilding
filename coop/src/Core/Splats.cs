// What blood looks like on a wall: by how it came in. Straight on it is a pool with tongues and spray all around, at a slant it is drawn
// out, with a tail and spots ahead of it, and where a lot came down it is many of those in one. All of them are in one picture,
// painted here on a second thread from fixed numbers. No game code.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public static class Splats
    {
        public const int Wide = 2048, High = 1024, Cell = 512, Kinds = 3;   // a cell holds one large splash or four small ones
        const float Across = 4;                                              // how much of a splash one picture shows: the drop itself is 1 wide
        const float Large = 0.16f;                                           // metres: from there on it is many in one
        static readonly float[] sInto = { 1, 0.58f, 0.32f };                 // straight on, at a slant, along the wall
        static readonly int[] sLargeAt = { 0, 2, 4 }, sLarge = { 2, 2, 1 };  // which cells, and how many. The small ones of each kind are in cells 5 to 7

        // Which picture a stain gets. look: 0 to 255, its own number.
        public struct Piece
        {
            public float U, V, Size;   // its corner in the picture and how much of the width that is. Of the height it is twice as much
            public float Half;         // metres: half of the square that it lies on
            public float Turn;         // degrees, round its normal: only one that came in straight can lie any way round
            public bool Mirrored;
        }

        public static Piece Of(float size, float stretch, int look)
        {
            var kind = stretch < 1.33f ? 0 : stretch < 2.1f ? 1 : 2; var large = size > Large; var p = new Piece { Half = 1.48f * size * (kind == 0 ? 1 : 0.86f) * (large ? 0.95f : 1), Mirrored = (look & 1) != 0, Turn = kind == 0 ? (look >> 3) * 11.6f : 0 };
            var cell = large ? sLargeAt[kind] + (look >> 1) % sLarge[kind] : 5 + kind; p.U = cell % 4 * 0.25f; p.V = cell / 4 * 0.5f; p.Size = 0.25f;
            if (!large) { var n = look >> 1 & 3; p.Size = 0.125f; p.U += (n & 1) * 0.125f; p.V += (n >> 1) * 0.25f; }
            return p;
        }

        // How dry it is after so many seconds, 0 to 1, in steps: each has a material of its own.
        public const int Steps = 6;
        public static int Dry(float age) => Math.Min(Steps - 1, (int)(Steps * Math.Sqrt(Math.Max(0, age) / 110)));

        // ---- How thick it lies on a square, above 0 where there is any. It came from below and went to the top.

        static float Clamp(float x) => x > 0 ? x < 1 ? x : 1 : 0;
        static float Smooth(float a, float b, float x) { x = Clamp((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float Noise(float x, float y) => Grit.At(x, y, 0.5f);

        public static float[] Splash(int wide, uint seed, float into)   // into: 1 is straight on, 0.3 is nearly along the wall
        {
            var dice = new Dice(seed); var slant = Smooth(0.95f, 0.45f, into); var half = Math.Min(3, 1 / Math.Max(into, 0.1f)) * 0.5f; var low = -0.60f * slant * half;   // it begins where it hit
            var parts = new List<(float X, float Y, float X2, float Y2, float R, float R2)>(); void Add(float x, float y, float x2, float y2, float r, float r2) => parts.Add((x, y, x2, y2, r, r2));
            // The pool: a few that overlap, or its outline would be a circle.
            for (var i = 0; i < 6; i++)
            {
                if (slant > 0.3f)
                {
                    float t = i / 5f, at = low - half * 0.42f + half * 1.62f * t, fat = 0.44f * (float)Math.Pow(1 - 0.93f * t, 0.75f) * (t < 0.1f ? 0.80f : 1), sway = 0.10f * (float)Math.Sin(t * 5 + dice.Next()) * t;
                    Add(sway, at, sway * 1.2f + dice.In(-0.05f, 0.05f) * t, at + half * 0.30f, fat, fat * 0.80f);
                }
                else { var a = 2 * Math.PI * (i + dice.In(-0.35f, 0.35f)) / 6; var r = dice.In(0.04f, 0.24f); float x = (float)Math.Sin(a) * r, y = (float)Math.Cos(a) * r; Add(x, y, x * 1.2f, y * 1.2f, dice.In(0.20f, 0.34f), 0.20f); }
            }
            // Tongues out of its edge: broad where they leave it, thin in the middle, a bead at the end. A few are long, and most are only a bulge.
            var many = (int)((20 + (int)(dice.Next() * 7) - (int)(slant * 11)) * 0.62f); float main = dice.In(0, 6.28f), group = dice.In(0, 6.28f);
            for (var i = 0; i < many; i++)
            {
                var a = 2 * (float)Math.PI * (i + dice.In(-0.42f, 0.42f)) / many; a += 0.45f * (float)Math.Sin(2 * a + group) * (1 - slant); var more = 0.35f + 0.65f * (0.5f + 0.5f * (float)Math.Cos(a - main)) + slant * 0.3f;
                if (slant > 0.05f) a = (a - (float)Math.PI) * (1 - 0.66f * slant);
                float ex = (float)Math.Sin(a), ey = (float)Math.Cos(a), dx = ex * (1 - 0.88f * slant), dy = ey * (1 - slant) + slant, l = (float)Math.Sqrt(dx * dx + dy * dy); dx /= l; dy /= l;
                var bend = dice.In(-0.25f, 0.25f) * (1 - slant); float x = ex * (0.36f - 0.06f * slant), y = slant > 0.05f ? ey * 0.36f * (1 - slant) + slant * (low + half * dice.In(-0.35f, 0.75f)) : ey * 0.36f, roll = dice.Next();
                var far = 0.04f + (0.07f + 0.13f * dice.Next() + (roll > 0.80f ? dice.In(0.20f, 0.50f) : roll > 0.45f ? 0.08f : 0)) * more + slant * 0.10f; var w = (0.026f + 0.075f * dice.Next() * dice.Next()) * (1 + 0.35f * slant) * 1.75f; var thin = roll > 0.45f ? w * dice.In(0.28f, 0.45f) : w * 0.6f;
                float mx = x + (dx - dy * bend * 0.4f) * far * 0.6f, my = y + (dy + dx * bend * 0.4f) * far * 0.6f, tx = x + (dx - dy * bend) * far, ty = y + (dy + dx * bend) * far; Add(x, y, mx, my, w * 1.35f, thin * 1.3f); Add(mx, my, tx, ty, thin * 1.3f, thin);
                var bead = Math.Max(thin * 1.2f, w * dice.In(0.45f, 0.95f)); Add(tx, ty, tx + dx * bead, ty + dy * bead, bead, bead * 0.8f);
                if (roll > 0.55f) { var on = far + dice.In(0.10f, 0.34f); var r = bead * dice.In(0.4f, 0.95f); float qx = x + (dx - dy * bend) * on, qy = y + (dy + dx * bend) * on; Add(qx, qy, qx + dx * r * dice.In(0.3f, 2.4f), qy + dy * r * dice.In(0.3f, 2.4f), r, r * 0.45f); }   // torn off its end
            }
            var top = low + half * 1.05f;
            if (slant > 0.3f) { var far = dice.In(0.45f, 0.8f) * slant; var x = dice.In(-0.07f, 0.07f); Add(0, top - 0.30f, x * 0.6f, top + far * 0.55f, 0.15f, 0.035f); Add(x * 0.6f, top + far * 0.55f, x, top + far, 0.035f, 0.022f); Add(x, top + far, x, top + far + 0.05f, 0.050f, 0.040f); }   // its tail
            // Spots around it, or ahead of it, each drawn out along its own way. A few large ones among many fine ones.
            var spots = 15 + (int)(dice.Next() * 5);
            for (var i = 0; i < spots; i++)
            {
                float a, x, y;
                if (slant > 0.3f) { a = dice.In(-0.30f, 0.30f); var far = top - 0.2f + 1.25f * (float)Math.Pow(dice.Next(), 1.5f); x = (float)Math.Sin(a) * (far - low + 0.25f) + dice.In(-0.10f, 0.10f); y = far; }
                else { a = dice.In(0, 6.28f); if (dice.Next() < 0.6f) a = main + dice.In(-0.9f, 0.9f); var far = 0.54f + 1.1f * (float)Math.Pow(dice.Next(), 1.6f); x = (float)Math.Sin(a) * far; y = (float)Math.Cos(a) * far; }
                float r = 0.020f + 0.075f * (float)Math.Pow(dice.Next(), 2.2f), l = r * dice.In(0.4f, 2.6f) * (1 + 1.4f * slant); Add(x, y, x + (float)Math.Sin(a) * l, y + (float)Math.Cos(a) * l, r, r * 0.42f);
            }
            for (var i = 0; i < 14; i++)
            {
                var a = slant > 0.3f ? dice.In(-0.42f, 0.42f) : dice.In(0, 6.28f); var far = slant > 0.3f ? top - 0.6f + 1.9f * dice.Next() : 0.5f + 1.3f * (float)Math.Pow(dice.Next(), 1.4f); var r = dice.In(0.007f, 0.015f);
                float x = slant > 0.3f ? (float)Math.Sin(a) * (0.55f + Math.Max(0, far - low) * 0.8f) : (float)Math.Sin(a) * far, y = slant > 0.3f ? far : (float)Math.Cos(a) * far; Add(x, y, x, y + 0.003f, r, r);
            }

            // One outline around all of it: what comes close melts together.
            const float soft = 0.022f; var sum = new float[wide * wide]; var px = Across / wide; int Pixel(float v) => Math.Max(0, Math.Min(wide - 1, (int)((v + Across / 2) / px)));
            foreach (var p in parts)
            {
                var big = Math.Max(p.R, p.R2) + 5 * soft; int i0 = Pixel(Math.Min(p.X, p.X2) - big), i1 = Pixel(Math.Max(p.X, p.X2) + big), j0 = Pixel(Math.Min(p.Y, p.Y2) - big), j1 = Pixel(Math.Max(p.Y, p.Y2) + big);
                float dx = p.X2 - p.X, dy = p.Y2 - p.Y, len = dx * dx + dy * dy, own = Math.Min(soft, Math.Max(p.R, p.R2) * 0.35f + 0.002f);
                for (var j = j0; j <= j1; j++) for (var i = i0; i <= i1; i++)
                {
                    float x = (i + 0.5f) * px - Across / 2 - p.X, y = (j + 0.5f) * px - Across / 2 - p.Y, t = len < 1e-9f ? 0 : Clamp((x * dx + y * dy) / len), ox = x - dx * t, oy = y - dy * t, d = p.R + (p.R2 - p.R) * t - (float)Math.Sqrt(ox * ox + oy * oy);
                    if (d > -5 * own) sum[j * wide + i] += (float)Math.Exp(Math.Min(60, d > 0 ? d / soft : d / own));
                }
            }
            var move = dice.Way() * 30;
            for (var n = 0; n < sum.Length; n++)
            {
                if (sum[n] <= 0) { sum[n] = -0.1f; continue; }
                var d = soft * (float)Math.Log(sum[n]); float x = n % wide * px, y = n / wide * px; var bite = (Grit.At(x * 5 + move.X, y * 5 + move.Y, move.Z) - 0.5f) * 0.13f + (Grit.At(x * 13 + move.X, y * 13 + move.Y, move.Z) - 0.5f) * 0.06f;
                var edge = Math.Min(Math.Min(x, Across - x), Math.Min(y, Across - y));   // the picture ends there, and a spot that it cuts in two would have a straight side
                sum[n] = d + bite * Clamp(d / 0.05f + 0.15f) * (1 - Smooth(0.10f, 0.25f, d)) - 0.5f * Math.Max(0, 0.12f - edge);
            }
            return sum;
        }

        // Where a lot came down: many drops of one spill, each with its own shape, run into each other.
        public static float[] Many(int wide, uint seed, int kind)
        {
            var dice = new Dice(seed + 900); var all = new float[wide * wide]; for (var n = 0; n < all.Length; n++) all[n] = -0.1f;
            for (var n = 0; n < 15; n++)
            {
                var size = n == 0 ? 0.62f : 0.10f + 0.32f * (float)Math.Pow(dice.Next(), 1.6f); var from = Splash(n == 0 ? wide : wide / 2, seed * 7 + (uint)(kind * 31 + 40 + n), sInto[kind]); var fine = n == 0 ? wide : wide / 2;
                float a = dice.In(0, 6.28f), r = n == 0 ? 0 : 0.18f + 0.95f * dice.Next(), ox = (float)Math.Cos(a) * r * (kind == 0 ? 0.9f : 0.55f), oy = (float)Math.Sin(a) * r * (kind == 0 ? 0.9f : 1.15f);
                for (var j = 0; j < wide; j++) for (var i = 0; i < wide; i++)
                {
                    float x = (((i + 0.5f) / wide - 0.5f) * Across - ox) / size / Across + 0.5f, y = (((j + 0.5f) / wide - 0.5f) * Across - oy) / size / Across + 0.5f; if (x <= 0 || y <= 0 || x >= 1 || y >= 1) continue;
                    var d = Between(from, fine, x, y) * size; var at = j * wide + i; all[at] = d <= 0 || all[at] <= 0 ? Math.Max(all[at], d) : (float)Math.Sqrt(all[at] * all[at] + d * d);
                }
            }
            return all;
        }

        static float Between(float[] a, int wide, float u, float v)
        {
            float x = u * wide - 0.5f, y = v * wide - 0.5f; int i = Math.Max(0, Math.Min(wide - 2, (int)x)), j = Math.Max(0, Math.Min(wide - 2, (int)y)); x = Clamp(x - i); y = Clamp(y - j); var n = j * wide + i;
            return (a[n] + (a[n + 1] - a[n]) * x) * (1 - y) + (a[n + wide] + (a[n + wide + 1] - a[n + wide]) * x) * y;
        }

        // ---- The picture: red, green, blue and how much there is, and which way the surface leans. Row by row from the bottom

        public sealed class Picture { public byte[] Color, Bumps; }

        const float Cut = 0.0035f;   // thinner than this there is none

        // Before it is compressed: four bytes for each point. Of the bumps the leaning to the right is in the last, and to the top in the second, as the game's shader takes them.
        public static Picture Paint()
        {
            var all = new Picture { Color = new byte[Wide * High * 4], Bumps = new byte[Wide * High * 4] };
            for (var kind = 0; kind < Kinds; kind++)
            {
                for (var n = 0; n < sLarge[kind]; n++) { var cell = sLargeAt[kind] + n; Put(all, Many(Cell, (uint)(n * 13 + kind + 3), kind), Cell, cell % 4 * Cell, cell / 4 * Cell, kind, n * 13.7f + 5); }
                for (var n = 0; n < 4; n++) Put(all, Splash(Cell / 2, (uint)(n * 7 + kind * 31 + 3), sInto[kind]), Cell / 2, (5 + kind) % 4 * Cell + (n & 1) * Cell / 2, (5 + kind) / 4 * Cell + (n >> 1) * Cell / 2, kind, n * 13.7f);
            }
            return all;
        }

        static byte Byte(float v) => (byte)(v <= 0 ? 0 : v >= 1 ? 255 : v * 255 + 0.5f);

        static void Put(Picture to, float[] d, int wide, int left, int low, int kind, float own)
        {
            float Hill(int i, int j)
            {
                i = Math.Max(0, Math.Min(wide - 1, i)); j = Math.Max(0, Math.Min(wide - 1, j)); var h = d[j * wide + i]; if (h <= 0) return 0; float u = (i + 0.5f) / wide, v = (j + 0.5f) / wide;
                return 0.030f * (1 - (float)Math.Exp(-h / 0.022f)) + 0.05f * h + 0.007f * Noise(u * 17 + own, v * 17);
            }
            var px = Across / wide;
            for (var j = 0; j < wide; j++) for (var i = 0; i < wide; i++)
            {
                var h = d[j * wide + i]; float u = (i + 0.5f) / wide, v = (j + 0.5f) / wide; var at = ((low + j) * Wide + left + i) * 4;
                // Thin over most of it, thicker along its rim and in a few pools. Not darker towards the middle, or it is a target.
                var pool = (kind == 0 ? Smooth(0.46f, 0.70f, 0.62f * Noise(u * 11 + 3 + own, v * 11) + 0.38f * Noise(u * 27, v * 27 + 9 + own)) : 0.62f * Smooth(0.44f, 0.86f, 0.50f * Noise(u * 15 + 3 + own, v * 8) + 0.30f * Noise(u * 34, v * 22 + 9 + own) + 0.30f * Smooth(0.35f, 0.75f, v))) * Smooth(0.03f, 0.10f, h);
                var edge = Smooth(0.004f, 0.012f, h) * (1 - Smooth(0.016f, 0.040f, h)); var thick = 0.05f + 1.12f * Math.Max((0.24f + 0.16f * Noise(u * 19, v * 19 + 40)) * Smooth(0, 0.020f, h) + 0.50f * pool, 0.52f * edge);
                for (var c = 0; c < 3; c++) to.Color[at + c] = Byte(BloodShapes.Wet(c, h > 0 ? thick : 0.25f));   // around it the same red, or its edge gets a rim of something else from further away
                to.Color[at + 3] = Byte(0.5f + (h - Cut) / (4 * px));   // cut off at one half, and between two points of the picture the edge is still smooth
                float x = (Hill(i - 1, j) - Hill(i + 1, j)) * 1.5f, y = (Hill(i, j - 1) - Hill(i, j + 1)) * 1.5f, z = 2 * px, l = 1 / (float)Math.Sqrt(x * x + y * y + z * z);
                to.Bumps[at] = 255; to.Bumps[at + 1] = Byte(0.5f + 0.5f * y * l); to.Bumps[at + 2] = 255; to.Bumps[at + 3] = Byte(0.5f + 0.5f * x * l);
            }
        }

        // ---- Compressed as the graphics card reads it (DXT5), with all smaller copies for the distance: a quarter of the memory

        public static Picture Packed() { var p = Paint(); return new Picture { Color = Pack(p.Color, true), Bumps = Pack(p.Bumps, false) }; }

        static byte[] Pack(byte[] all, bool cut)
        {
            int wide = Wide, high = High, size = 0; for (int w = wide, h = high; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2)) { size += Math.Max(1, w / 4) * Math.Max(1, h / 4) * 16; if (w == 1 && h == 1) break; }
            var to = new byte[size]; var at = 0; var share = cut ? Share(all, 0) : 0;
            for (; ; )
            {
                for (var j = 0; j < high; j += 4) for (var i = 0; i < wide; i += 4) { Block(all, wide, high, i, j, to, at); at += 16; }
                if (wide == 1 && high == 1) return to;
                all = Smaller(all, wide, high); wide = Math.Max(1, wide / 2); high = Math.Max(1, high / 2);
                if (!cut || wide < 32) continue;
                // Small spots fade in a smaller copy and would be gone from further away. So as much of it stays as there was.
                int low = 0, most = 128; while (low < most) { var mid = (low + most) / 2; if (Share(all, mid) < share) low = mid + 1; else most = mid; }
                for (var n = 3; n < all.Length; n += 4) all[n] = (byte)Math.Min(255, all[n] + low);
            }
        }

        static float Share(byte[] all, int more) { var n = 0; for (var i = 3; i < all.Length; i += 4) if (all[i] + more >= 128) n++; return n * 4f / all.Length; }

        static byte[] Smaller(byte[] all, int wide, int high)
        {
            int w = Math.Max(1, wide / 2), h = Math.Max(1, high / 2); var to = new byte[w * h * 4];
            for (var j = 0; j < h; j++) for (var i = 0; i < w; i++) for (var c = 0; c < 4; c++)
            {
                int i1 = Math.Min(wide - 1, i * 2 + 1), j1 = Math.Min(high - 1, j * 2 + 1); to[(j * w + i) * 4 + c] = (byte)((all[(j * 2 * wide + i * 2) * 4 + c] + all[(j * 2 * wide + i1) * 4 + c] + all[(j1 * wide + i * 2) * 4 + c] + all[(j1 * wide + i1) * 4 + c] + 2) / 4);
            }
            return to;
        }

        // Sixteen points in 16 bytes: two values of the fourth number and two colours, and for each point which mixture of the two it is.
        static void Block(byte[] all, int wide, int high, int left, int low, byte[] to, int at)
        {
            int least = 255, most = 0, r0 = 255, r1 = 0, g0 = 255, g1 = 0, b0 = 255, b1 = 0;
            int From(int n) => (Math.Min(high - 1, low + n / 4) * wide + Math.Min(wide - 1, left + n % 4)) * 4;
            for (var n = 0; n < 16; n++)
            {
                var p = From(n); least = Math.Min(least, all[p + 3]); most = Math.Max(most, all[p + 3]);
                r0 = Math.Min(r0, all[p]); r1 = Math.Max(r1, all[p]); g0 = Math.Min(g0, all[p + 1]); g1 = Math.Max(g1, all[p + 1]); b0 = Math.Min(b0, all[p + 2]); b1 = Math.Max(b1, all[p + 2]);
            }
            to[at] = (byte)most; to[at + 1] = (byte)least; ulong bits = 0;
            if (most > least) for (var n = 0; n < 16; n++)
            {
                var part = ((most - all[From(n) + 3]) * 14 + (most - least)) / (2 * (most - least)); bits |= (ulong)(part == 0 ? 0 : part >= 7 ? 1 : part + 1) << (3 * n);   // 0 is the first, 1 the second, 2 to 7 lie between them
            }
            for (var n = 0; n < 6; n++) to[at + 2 + n] = (byte)(bits >> (8 * n));
            // The colours of these pictures all lie on one line from dark to bright, so the darkest and the brightest corner will do.
            int Pack16(int r, int g, int b) => (r * 31 + 127) / 255 << 11 | (g * 63 + 127) / 255 << 5 | (b * 31 + 127) / 255; int first = Pack16(r1, g1, b1), second = Pack16(r0, g0, b0); uint which = 0;
            int R(int c) => (c >> 11) * 255 / 31; int G(int c) => (c >> 5 & 63) * 255 / 63; int B(int c) => (c & 31) * 255 / 31;
            int dr = R(first) - R(second), dg = G(first) - G(second), db = B(first) - B(second), length = dr * dr + dg * dg + db * db;
            if (length > 0) for (var n = 0; n < 16; n++)
            {
                var p = From(n); var part = ((R(first) - all[p]) * dr + (G(first) - all[p + 1]) * dg + (B(first) - all[p + 2]) * db) * 3f / length; which |= (part < 0.5f ? 0u : part < 1.5f ? 2u : part < 2.5f ? 3u : 1u) << (2 * n);
            }
            to[at + 8] = (byte)first; to[at + 9] = (byte)(first >> 8); to[at + 10] = (byte)second; to[at + 11] = (byte)(second >> 8); for (var n = 0; n < 4; n++) to[at + 12 + n] = (byte)(which >> (8 * n));
        }
    }
}
