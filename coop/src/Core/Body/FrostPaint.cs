// The picture of frost on a whole suit, the same for all players: nearly white, with a fine grain, and thinner in some places. Our own numbers, no file. It can be made on any thread.
using System;

namespace ShipCoop
{
    public static class FrostPaint
    {
        public const int Wide = 512;   // both ways. It goes on without a seam on all sides

        // Red, green and blue for each point, row by row.
        public static byte[] Paint(int seed = 7)
        {
            var all = new byte[Wide * Wide * 3]; var layers = new[] { Dots(16, seed), Dots(64, seed + 1), Dots(256, seed + 2) }; var much = new[] { 0.35f, 0.25f, 0.4f };
            for (int y = 0, o = 0; y < Wide; y++) for (var x = 0; x < Wide; x++)
            {
                var thick = 0f; for (var k = 0; k < layers.Length; k++) thick += Between(layers[k], x, y) * much[k];
                thick = Math.Max(0, Math.Min(1, (thick - 0.2f) * 2)); thick = thick * thick * (3 - 2 * thick);
                all[o++] = Byte(0.60f + 0.33f * thick); all[o++] = Byte(0.68f + 0.28f * thick); all[o++] = Byte(0.77f + 0.22f * thick);
            }
            return all;
        }

        static byte Byte(float of) => (byte)Math.Round(255 * Math.Max(0, Math.Min(1, of)));

        static float[,] Dots(int many, int seed)
        {
            var random = new Random(seed); var all = new float[many, many];
            for (var y = 0; y < many; y++) for (var x = 0; x < many; x++) all[y, x] = (float)random.NextDouble();
            return all;
        }

        static float Between(float[,] dots, int x, int y)
        {
            var many = dots.GetLength(0); float u = (float)x * many / Wide, v = (float)y * many / Wide; int a = (int)u, b = (int)v, c = (a + 1) % many, d = (b + 1) % many; u -= a; v -= b;
            return (dots[b, a] * (1 - u) + dots[b, c] * u) * (1 - v) + (dots[d, a] * (1 - u) + dots[d, c] * u) * v;
        }
    }
}
