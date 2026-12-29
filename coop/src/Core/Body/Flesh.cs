// The plain end of a cut, and what all of the picture is painted with: here and not from somewhere, so it is ours. No Unity, any thread.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // One end with its bone in the middle: bone, muscles with pale skin between them, fat, a rim of blood, the suit's lining. A cut shows it until its true inside is ready (Section.cs), and for good where that
    // can't be made. It is one tile of the picture (Tissues.cs).
    public static class Flesh
    {
        const float Rim = 0.94f;           // of the tile's half: how far out an end reaches. Beyond it is more lining, for edges that lie outside

        internal struct Tint { public float R, G, B; public Tint(float r, float g, float b) { R = r; G = g; B = b; } }
        static readonly Tint Lining = new Tint(0.10f, 0.075f, 0.075f), Blood = new Tint(0.34f, 0.012f, 0.014f), Fat = new Tint(0.80f, 0.54f, 0.38f), Skin = new Tint(0.66f, 0.24f, 0.18f), Muscle = new Tint(0.60f, 0.055f, 0.055f),
            Pale = new Tint(0.72f, 0.34f, 0.28f), Marrow = new Tint(0.55f, 0.13f, 0.09f), Spongy = new Tint(0.80f, 0.50f, 0.36f), Bone = new Tint(0.90f, 0.83f, 0.68f), Worn = new Tint(0.76f, 0.60f, 0.44f), Dark = new Tint(0.30f, 0.01f, 0.012f);

        // The middles of the muscles, from the bone outwards.
        static readonly float[] sMiddles = { 0.45f, 0.10f, 0.22f, 0.42f, -0.20f, 0.46f, -0.47f, 0.12f, -0.40f, -0.32f, -0.02f, -0.52f, 0.40f, -0.36f, 0.68f, -0.05f, -0.62f, -0.10f, 0.05f, 0.72f, 0.55f, 0.48f, -0.52f, 0.52f, -0.60f, -0.55f, 0.32f, -0.68f, -0.25f, -0.75f, 0.70f, -0.45f };

        // Row by row from the bottom. Color: red, green, blue. Bumps: which way the surface leans, as the game's shader reads it. Wet: how smooth it is, in the last of four, and no metal, no shade.
        public sealed class Picture
        {
            public readonly byte[] Color, Bumps, Wet;
            public Picture(int wide, int high) { Color = new byte[wide * high * 3]; Bumps = new byte[wide * high * 4]; Wet = new byte[wide * high * 4]; }
        }

        const float Steep = 2.2f, Steepest = 1.2f;   // how much the surface leans, and at most: 1 is 45 degrees. Steeper means fewer glints; less smooth would spread the shine and look pale

        // Flesh in a strong light is dark red with small glints. On an even face the white of the lamp lies over all of it, and it looks pale and dry, like ham (run 133).
        internal static float Lean(float by) => Math.Max(-Steepest, Math.Min(Steepest, by * Steep));
        internal static byte Byte(float v) => (byte)(v <= 0 ? 0 : v >= 1 ? 255 : v * 255);

        // high: how far it stands out, 0 to about 1. wet: 1 is a mirror.
        internal static Tint End(float x, float y, out float high, out float wet)   // x, y: from -1 to 1 over the picture
        {
            x /= Rim; y /= Rim;
            float r = (float)Math.Sqrt(x * x + y * y), nx = r < 1e-4f ? 1 : x / r, ny = r < 1e-4f ? 0 : y / r, w = r + 0.05f * (Noise(nx * 3 + 7, ny * 3 + 7, 51) - 0.5f) + 0.02f * (Noise(x * 22, y * 22, 53) - 0.5f);
            if (w > 0.955f) { high = 0.6f + 0.15f * Noise(x * 60, y * 60, 71); wet = 0.2f; return Lining; }
            if (w > 0.915f) { high = 0.4f + 0.2f * Noise(x * 14, y * 14, 73); wet = 0.9f; return Blood; }
            if (w > 0.835f) { high = 0.5f + 0.4f * Rough(x * 18, y * 18, 79); wet = 0.72f; return Mix(Fat, Skin, Noise(x * 16, y * 16, 57) * 0.9f); }
            var b = r + 0.03f * (Noise(x * 9, y * 9, 61) - 0.5f);
            if (b >= 0.225f) return Meat(x, y, out high, out wet);
            if (b >= 0.205f) { high = 0.35f; wet = 0.9f; return Blood; }
            if (b >= 0.125f) { high = 0.8f + 0.15f * Noise(x * 34, y * 34, 83); wet = 0.6f; return Mix(Bone, Worn, Noise(x * 20, y * 20, 67)); }
            var hollow = Noise(x * 48, y * 48, 63); high = 0.45f + 0.4f * hollow; wet = 0.75f; return Mix(Marrow, Spongy, hollow * 0.8f);
        }

        static Tint Meat(float x, float y, out float high, out float wet)
        {
            float wx = x + 0.1f * (Rough(x * 4, y * 4, 11) - 0.5f), wy = y + 0.1f * (Rough(x * 4, y * 4, 17) - 0.5f), first = 9, second = 9; var which = 0;
            for (var i = 0; i < sMiddles.Length / 2; i++) { float dx = wx - sMiddles[i * 2], dy = wy - sMiddles[i * 2 + 1], d = (float)Math.Sqrt(dx * dx + dy * dy); if (d < first) { second = first; first = d; which = i; } else if (d < second) second = d; }
            var grain = Rough(x * 26, y * 26, 23); var between = Math.Max(0, 1 - (second - first) / 0.05f); high = 0.5f * grain + 0.9f * Rough(x * 7, y * 7, 89) - 0.35f * between; wet = 0.86f;
            var tone = (0.82f + 0.36f * Any(which, 3, 5)) * (0.62f + 0.75f * grain); var c = new Tint(Muscle.R * tone, Muscle.G * tone, Muscle.B * tone);
            c = Mix(c, Pale, (Noise(x * 9 + y * 3, y * 30 - x * 5, 31) - 0.72f) * 1.6f);   // threads of fat
            if (second - first < 0.028f) c = Mix(Pale, c, 0.25f + (second - first) / 0.035f);
            return Mix(c, Dark, (Rough(x * 5, y * 5, 41) - 0.52f) * 3);                      // blood that stands on it
        }

        internal static Tint Mix(Tint a, Tint b, float t) { t = t < 0 ? 0 : t > 1 ? 1 : t; return new Tint(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t); }
        internal static float Any(int x, int y, int seed) { unchecked { var n = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177); n = (n ^ (n >> 13)) * 1274126177u; return ((n ^ (n >> 16)) & 0xffff) / 65535f; } }
        internal static float Noise(float x, float y, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); float fx = x - ix, fy = y - iy; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Any(ix, iy, seed), b = Any(ix + 1, iy, seed), c = Any(ix, iy + 1, seed), d = Any(ix + 1, iy + 1, seed); a += (b - a) * fx; c += (d - c) * fx; return a + (c - a) * fy;
        }
        internal static float Rough(float x, float y, int seed) => (Noise(x, y, seed) * 4 + Noise(x * 2.1f, y * 2.1f, seed + 1) * 2 + Noise(x * 4.3f, y * 4.3f, seed + 2)) / 7;

        // ---- Where on the picture each point of an end lies

        // lid: the points of one end. normal: what it lies across. middle: where its bone goes through it, or null. uv, at: where to write, 2 for each point. The same straight rule for all points, so it
        // doesn't matter how the end is divided into triangles.
        public static void OnEnd(IList<P3> lid, P3 normal, P3? middle, float[] uv, IList<int> at)
        {
            if (lid.Count == 0) return;
            var sum = new P3(); foreach (var p in lid) sum += p; var c = sum * (1f / lid.Count); var n = normal.Unit;
            var u = Math.Abs(n.X) < 0.8f ? P3.Right : P3.Ahead; u = (u - n * P3.Dot(u, n)).Unit; var v = P3.Cross(n, u);
            Reach(lid, c, u, v, out var wide, out var high);
            if (middle != null) { var off = middle.Value - c; if (Math.Abs(P3.Dot(off, u)) < wide * 0.6f && Math.Abs(P3.Dot(off, v)) < high * 0.6f) { c = middle.Value; Reach(lid, c, u, v, out wide, out high); } }
            for (var i = 0; i < lid.Count; i++) { var d = lid[i] - c; Tissues.Plain(0.5f + 0.5f * Rim * P3.Dot(d, u) / wide, 0.5f + 0.5f * Rim * P3.Dot(d, v) / high, out uv[at[i] * 2], out uv[at[i] * 2 + 1]); }
        }
        static void Reach(IList<P3> lid, P3 c, P3 u, P3 v, out float wide, out float high) { wide = high = 0.005f; foreach (var p in lid) { var d = p - c; wide = Math.Max(wide, Math.Abs(P3.Dot(d, u))); high = Math.Max(high, Math.Abs(P3.Dot(d, v))); } }

        // For a lining, and for what has no middle, such as the inside of a hole: muscle.
        public static void Inside(P3 p, float[] uv, int at) { Tissues.Around(Tissue.Muscle, p, uv, at); }
    }
}
