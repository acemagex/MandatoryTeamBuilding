// The picture that all ends of cuts share: a tile for each tissue, painted here, so it is ours. No Unity, any thread.
// It is painted once, when the mod starts. Which place shows which tile is worked out for each cut (Section.cs).
using System;

namespace ShipCoop
{
    public static class Tissues
    {
        public const int Wide = 1024, High = 512;
        const int Rim = 5;                       // dots at a tile's edge that no triangle reaches: from far away the graphics card mixes neighbours

        struct Tile { public int X, Y, Dots; public float Size; public Tile(int x, int y, int dots, float size) { X = x; Y = y; Dots = dots; Size = size; } }   // Size: metres from edge to edge, as in life

        // In the order of Tissue.
        static readonly Tile[] sTiles =
        {
            new Tile(0, 0, 384, 0.220f),         // muscle
            new Tile(896, 0, 128, 0.080f),       // the suit's lining
            new Tile(832, 256, 64, 0.080f),      // nothing: dark. This one and the next few are nearly plain, so they need few dots
            new Tile(832, 320, 64, 0.070f),      // blood
            new Tile(896, 128, 128, 0.055f),     // fat
            new Tile(0, 384, 128, 0.050f),       // bone
            new Tile(128, 384, 128, 0.055f),     // marrow
            new Tile(256, 384, 128, 0.050f),     // spongy bone
            new Tile(832, 384, 64, 0.060f),      // cartilage
            new Tile(832, 448, 64, 0.050f),      // nerve
            new Tile(640, 0, 256, 0.190f),       // brain
            new Tile(384, 256, 256, 0.170f),     // lung
            new Tile(896, 256, 128, 0.070f),     // heart
            new Tile(896, 384, 128, 0.090f),     // liver, kidneys
            new Tile(384, 0, 256, 0.170f)        // stomach and gut
        };
        static readonly Tile sPlain = new Tile(640, 256, 192, 0);   // a whole end, for as long as its true inside isn't ready (Flesh.cs)

        public static float Size(Tissue what) { return sTiles[(int)what].Size; }

        // x, y: 0 to 1 over the tile. u, v: over the whole picture.
        public static void Place(Tissue what, float x, float y, out float u, out float v) { var t = sTiles[(int)what]; u = (t.X + Rim + x * (t.Dots - 2 * Rim)) / Wide; v = (t.Y + Rim + y * (t.Dots - 2 * Rim)) / High; }

        // The same for the plain end, all of that tile.
        public static void Plain(float x, float y, out float u, out float v) { u = (sPlain.X + x * sPlain.Dots) / Wide; v = (sPlain.Y + y * sPlain.Dots) / High; }

        // For what isn't flat, as the walls of a hole: back and forth over one tile, so it needs no fold.
        public static void Around(Tissue what, P3 p, float[] uv, int at) { var by = 1 / Size(what); Place(what, 0.5f + 0.5f * (float)Math.Sin((p.X + p.Y * 0.7f) * by * 2), 0.5f + 0.5f * (float)Math.Sin((p.Z + p.Y * 0.7f) * by * 2), out uv[at * 2], out uv[at * 2 + 1]); }

        // Which tissue a place on the picture belongs to. For tests, and for whoever wants to know what a cut has laid open.
        public static Tissue? At(float u, float v) { float x = u * Wide, y = v * High; for (var i = 0; i < sTiles.Length; i++) { var t = sTiles[i]; if (x >= t.X && y >= t.Y && x < t.X + t.Dots && y < t.Y + t.Dots) return (Tissue)i; } return null; }

        static readonly Flesh.Tint Red = new Flesh.Tint(0.50f, 0.045f, 0.045f), Pale = new Flesh.Tint(0.70f, 0.33f, 0.27f), Dark = new Flesh.Tint(0.27f, 0.010f, 0.012f), Blood = new Flesh.Tint(0.30f, 0.010f, 0.012f), Bone = new Flesh.Tint(0.93f, 0.87f, 0.73f), Worn = new Flesh.Tint(0.82f, 0.68f, 0.50f),
            Yellow = new Flesh.Tint(0.86f, 0.63f, 0.42f), Marrow = new Flesh.Tint(0.62f, 0.22f, 0.12f), Rosy = new Flesh.Tint(0.78f, 0.42f, 0.36f), Milk = new Flesh.Tint(0.80f, 0.82f, 0.80f), Cream = new Flesh.Tint(0.90f, 0.84f, 0.70f), Grey = new Flesh.Tint(0.72f, 0.45f, 0.42f), Cloth = new Flesh.Tint(0.115f, 0.11f, 0.115f), Night = new Flesh.Tint(0.020f, 0.008f, 0.010f),
            Lung = new Flesh.Tint(0.62f, 0.25f, 0.25f), Liver = new Flesh.Tint(0.30f, 0.060f, 0.040f), Slime = new Flesh.Tint(0.34f, 0.19f, 0.10f);

        public static Flesh.Picture Paint()
        {
            var all = new Flesh.Picture(Wide, High); var high = new float[Wide * High];
            for (var i = 0; i <= sTiles.Length; i++)
            {
                var plain = i == sTiles.Length; var t = plain ? sPlain : sTiles[i]; var each = t.Size * 100 / t.Dots;   // centimetres in a dot
                for (var y = 0; y < t.Dots; y++) for (var x = 0; x < t.Dots; x++)
                {
                    var at = (t.Y + y) * Wide + t.X + x; float wet; var c = plain ? Flesh.End((x + 0.5f) / t.Dots * 2 - 1, (y + 0.5f) / t.Dots * 2 - 1, out high[at], out wet) : Look((Tissue)i, x * each, y * each, out high[at], out wet);
                    all.Color[at * 3] = Flesh.Byte(c.R); all.Color[at * 3 + 1] = Flesh.Byte(c.G); all.Color[at * 3 + 2] = Flesh.Byte(c.B); all.Wet[at * 4 + 1] = 255; all.Wet[at * 4 + 3] = Flesh.Byte(wet);
                }
                for (var y = 0; y < t.Dots; y++) for (var x = 0; x < t.Dots; x++)
                {
                    int left = Math.Max(0, x - 1), right = Math.Min(t.Dots - 1, x + 1), low = Math.Max(0, y - 1), up = Math.Min(t.Dots - 1, y + 1), at = ((t.Y + y) * Wide + t.X + x) * 4; Func<int, int, float> h = (p, q) => high[(t.Y + q) * Wide + t.X + p];
                    float a = Flesh.Lean(h(left, y) - h(right, y)), b = Flesh.Lean(h(x, low) - h(x, up)), z = 1 / (float)Math.Sqrt(1 + a * a + b * b); all.Bumps[at] = Flesh.Byte(0.5f + 0.5f * a * z); all.Bumps[at + 1] = Flesh.Byte(0.5f + 0.5f * b * z); all.Bumps[at + 2] = Flesh.Byte(0.5f + 0.5f * z); all.Bumps[at + 3] = 255;
                }
            }
            // What no tile covers is dark, flat and dry, as from far away a little of it mixes with the tiles beside it.
            for (var i = 0; i < all.Bumps.Length; i += 4) if (all.Bumps[i + 3] == 0) { all.Bumps[i] = all.Bumps[i + 1] = 128; all.Bumps[i + 2] = all.Bumps[i + 3] = all.Wet[i + 1] = 255; }
            return all;
        }

        // x, y: centimetres on the tile. high: how far it stands out, 0 to about 1. wet: 1 is a mirror.
        static Flesh.Tint Look(Tissue what, float x, float y, out float high, out float wet)
        {
            switch (what)
            {
                case Tissue.Lining: { var weave = 0.5f + 0.25f * (float)(Math.Sin(x * 26) + Math.Sin(y * 26)); high = 0.35f * weave + 0.2f * Flesh.Noise(x * 6, y * 6, 101); wet = 0.18f; return Lit(Flesh.Mix(Cloth, Dark, (Flesh.Rough(x * 0.8f, y * 0.8f, 102) - 0.52f) * 1.4f), 0.75f + 0.5f * weave); }
                case Tissue.Hollow: high = 0.3f * Flesh.Rough(x * 1.5f, y * 1.5f, 103); wet = 0.15f; return Night;
                case Tissue.Blood: high = 0.35f + 0.3f * Flesh.Rough(x * 3, y * 3, 104); wet = 0.92f; return Lit(Blood, 0.75f + 0.5f * Flesh.Noise(x * 4, y * 4, 105));
                case Tissue.Fat: return Fat(x, y, out high, out wet);
                case Tissue.Bone: { var pores = Flesh.Noise(x * 24, y * 24, 108); high = 0.75f + 0.12f * Flesh.Noise(x * 9, y * 9, 109); wet = 0.50f; var c = Flesh.Mix(Bone, Worn, Flesh.Rough(x * 2.4f, y * 2.4f, 110) * 1.1f - 0.15f); return pores > 0.86f ? Flesh.Mix(c, Marrow, 0.35f) : c; }
                case Tissue.Marrow: { var lump = Flesh.Rough(x * 5, y * 5, 111); high = 0.3f + 0.4f * lump; wet = 0.82f; return Flesh.Mix(Marrow, Yellow, (lump - 0.42f) * 1.7f); }
                case Tissue.Spongy:   // a net of bone with marrow in it
                {
                    Cells(x * 5.2f, y * 5.2f, 112, out var first, out var second, out _); var net = Math.Max(0, Math.Min(1, 1.35f - (second - first) * 4.2f)); high = 0.30f + 0.5f * net; wet = 0.72f - 0.2f * net; return Flesh.Mix(Flesh.Mix(Marrow, Dark, 0.35f), Worn, net);
                }
                case Tissue.Cartilage: high = 0.6f + 0.1f * Flesh.Noise(x * 3, y * 3, 113); wet = 0.84f; return Flesh.Mix(Milk, Rosy, Flesh.Rough(x * 2, y * 2, 114) * 0.45f);
                case Tissue.Nerve: high = 0.55f + 0.15f * Flesh.Noise(x * 8, y * 8, 115); wet = 0.74f; return Flesh.Mix(Cream, Rosy, Flesh.Noise(x * 5, y * 5, 116) * 0.35f);
                case Tissue.Brain:    // folds: dark lines where a slow wave is near 0, grey beside them and white in between
                {
                    float wx = x + 1.1f * (Flesh.Rough(x * 0.8f, y * 0.8f, 117) - 0.5f), wy = y + 1.1f * (Flesh.Rough(x * 0.8f, y * 0.8f, 118) - 0.5f); var fold = Math.Abs(Flesh.Noise(wx * 1.05f, wy * 1.05f, 119) - 0.5f) * 2 + Math.Abs(Flesh.Noise(wx * 1.9f, wy * 1.9f, 120) - 0.5f) * 0.9f;
                    high = 0.25f + 0.6f * Math.Min(1, fold * 2.4f); wet = 0.80f; if (fold < 0.17f) return Flesh.Mix(Dark, Grey, fold * 4.2f); return Flesh.Mix(Lit(Grey, 0.92f + 0.16f * Flesh.Noise(x * 5, y * 5, 134)), Cream, Math.Min(0.62f, (fold - 0.58f) * 1.9f));
                }
                case Tissue.Lung:     // spongy, with pale rings: the pipes that lead into it
                {
                    var foam = Flesh.Rough(x * 7, y * 7, 121); Cells(x * 0.42f, y * 0.42f, 122, out var first, out _, out var which); var wide = 0.05f + 0.10f * Flesh.Any(which, 2, 123); wet = 0.68f;
                    if (first < wide * 0.62f) { high = 0.05f; return Dark; } if (first < wide) { high = 0.8f; return Flesh.Mix(Milk, Rosy, 0.4f); }
                    high = 0.25f + 0.65f * foam; return Flesh.Mix(Lit(Lung, 0.62f + 0.75f * foam), Dark, (Flesh.Rough(x * 1.2f, y * 1.2f, 124) - 0.55f) * 2.4f);
                }
                case Tissue.Heart: { var grain = Flesh.Rough(x * 3 + y, y * 9 - x * 2, 125); high = 0.35f + 0.5f * grain; wet = 0.86f; return Flesh.Mix(Lit(Red, 0.55f + 0.55f * grain), Pale, (Flesh.Noise(x * 4, y * 4, 126) - 0.82f) * 2); }
                case Tissue.Organ: { var smooth = Flesh.Rough(x * 1.6f, y * 1.6f, 127); Cells(x * 0.9f, y * 0.9f, 128, out var first, out _, out _); high = 0.45f + 0.2f * smooth; wet = 0.90f; return first < 0.09f ? Dark : Lit(Liver, 0.75f + 0.55f * smooth); }
                case Tissue.Gut:      // loops in the fat that holds them, most of them cut across and a few along: a wall, its pale inside, and what is in them
                {
                    Cells(x * 0.36f, y * 0.36f, 129, out var first, out var second, out var which); wet = 0.84f; var speck = Flesh.Rough(x * 4, y * 4, 130); float round = 0.40f + 0.28f * Flesh.Any(which, 5, 135) - first, deep = Math.Min(round, (second - first) * 0.5f) / 0.36f;   // deep: centimetres from the outside of the loop
                    var along = Along(x, y, out var way, out var loop); if (along > -0.12f) { deep = along; which = loop; deep += deep > 0.3f ? 0.11f * (float)Math.Sin(way * 7) : 0; } else deep = Math.Min(deep, -0.12f - along);   // its inside lies in folds across it
                    if (deep < 0.03f) { var fat = Fat(x, y, out high, out wet); high *= 0.5f; return Flesh.Mix(fat, Red, 0.25f); }
                    var kind = Flesh.Any(which, 3, 131); if (deep < 0.09f) { high = 0.2f; return Flesh.Mix(Dark, Red, 0.35f + 0.5f * speck); } if (deep < 0.42f || kind < 0.3f && deep < 0.95f) { high = 0.55f + 0.3f * speck; return Flesh.Mix(Rosy, Red, 0.25f + 0.55f * speck); } if (deep < 0.55f) { high = 0.6f; return Flesh.Mix(Rosy, Cream, 0.35f); }
                    high = 0.15f + 0.25f * speck; return kind < 0.55f ? Lit(Dark, 0.6f + 0.7f * speck) : Lit(Slime, 0.5f + 0.8f * speck);
                }
                default:              // muscle: bundles with pale skin between them, threads of fat, and blood that stands on it
                {
                    float wx = x + 0.9f * (Flesh.Rough(x * 0.45f, y * 0.45f, 11) - 0.5f), wy = y + 0.9f * (Flesh.Rough(x * 0.45f, y * 0.45f, 17) - 0.5f); Cells(wx * 0.36f, wy * 0.36f, 132, out var first, out var second, out var which);
                    var grain = Flesh.Rough(x * 3.1f, y * 3.1f, 23); var apart = (second - first) / 0.36f; high = 0.5f * grain + 0.7f * Flesh.Rough(x * 0.9f, y * 0.9f, 89) - 0.35f * Math.Max(0, 1 - apart / 0.5f); wet = 0.86f;
                    var c = Lit(Red, (0.80f + 0.40f * Flesh.Any(which, 4, 133)) * (0.62f + 0.75f * grain)); c = Flesh.Mix(c, Pale, (Flesh.Noise(x * 1.1f + y * 0.4f, y * 3.6f - x * 0.6f, 31) - 0.74f) * 1.6f); if (apart < 0.22f) c = Flesh.Mix(Pale, c, 0.15f + apart * 2.8f);
                    return Flesh.Mix(c, Dark, (Flesh.Rough(x * 0.6f, y * 0.6f, 41) - 0.54f) * 3);
                }
            }
        }

        // Small lumps with thin skins between them.
        static Flesh.Tint Fat(float x, float y, out float high, out float wet)
        {
            Cells(x * 3.3f, y * 3.3f, 106, out var first, out var second, out var which); var skin = Math.Max(0, 1 - (second - first) * 5); high = 0.45f + 0.22f * (1 - skin); wet = 0.66f;
            return Flesh.Mix(Flesh.Mix(Yellow, Rosy, 0.18f + 0.30f * Flesh.Any(which, 1, 107) + 0.25f * Flesh.Rough(x, y, 136)), Red, 0.20f * skin);
        }

        // Loops of the gut that lie along the cut: places on the tile that each goes through, in centimetres. They run out over the tile's edge, where the mirror goes on with them.
        static readonly float[][] sLoops =
        {
            new[] { -2f, 4.4f, 0.6f, 4.2f, 3.4f, 3.4f, 5.4f, 5.2f, 4.4f, 8.0f, 6.4f, 10.0f, 9.0f, 8.8f, 9.4f, 6.0f, 11.8f, 4.4f, 14.4f, 5.8f, 16.6f, 5.4f, 19f, 5.6f },
            new[] { 13.4f, 19f, 13.2f, 16.4f, 14.6f, 14.2f, 13.2f, 11.8f, 10.6f, 12.4f, 9.4f, 14.6f, 6.8f, 14.0f, 4.6f, 15.8f, 4.8f, 19f }
        };
        const float Thick = 1.15f;   // half of that

        // How far inside of such a loop a place lies: less than 0 is beside it. way: how far along it, in centimetres or nearly. loop: which one.
        static float Along(float x, float y, out float way, out int loop)
        {
            var best = -9f; way = 0; loop = 0;
            for (var l = 0; l < sLoops.Length; l++)
            {
                var p = sLoops[l];
                for (var k = 2; k + 5 < p.Length; k += 2)
                {
                    float mx = (p[k] + p[k + 2]) * 0.5f - x, my = (p[k + 1] + p[k + 3]) * 0.5f - y; if (mx * mx + my * my > 12) continue;   // no place on this stretch is near
                    float lastX = p[k], lastY = p[k + 1];
                    for (var n = 1; n <= 6; n++)
                    {
                        var t = n / 6f; float nextX = Curve(p[k - 2], p[k], p[k + 2], p[k + 4], t), nextY = Curve(p[k - 1], p[k + 1], p[k + 3], p[k + 5], t), wx = nextX - lastX, wy = nextY - lastY, at = Math.Max(0, Math.Min(1, ((x - lastX) * wx + (y - lastY) * wy) / (wx * wx + wy * wy)));
                        float dx = x - lastX - wx * at, dy = y - lastY - wy * at, s = (k / 2 + (n - 1 + at) / 6f) * 2.8f, inside = Thick + 0.14f * (float)Math.Sin(s * 1.3f + l) - (float)Math.Sqrt(dx * dx + dy * dy); if (inside > best) { best = inside; way = s; loop = l * 2 + 7; } lastX = nextX; lastY = nextY;
                    }
                }
            }
            return best;
        }
        // A soft line through b and c, coming from a and going on to d.
        static float Curve(float a, float b, float c, float d, float t) { return b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a))); }

        static Flesh.Tint Lit(Flesh.Tint c, float by) { return new Flesh.Tint(c.R * by, c.G * by, c.B * by); }

        // The two nearest of many points strewn about, one for each square. which: the nearest one's number.
        static void Cells(float x, float y, int seed, out float first, out float second, out int which)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); first = second = 9; which = 0;
            for (var j = iy - 1; j <= iy + 1; j++) for (var i = ix - 1; i <= ix + 1; i++)
            {
                float dx = i + 0.12f + 0.76f * Flesh.Any(i, j, seed) - x, dy = j + 0.12f + 0.76f * Flesh.Any(j, i, seed + 7) - y, d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d < first) { second = first; first = d; which = i * 57 + j * 131; } else if (d < second) second = d;
            }
        }
    }
}
