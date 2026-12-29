// What the player sees while something takes their life, and how strongly: without air it gets dark and cold from the edges, and ice grows on the visor. Losing blood, the colours go and the
// edges turn a dark red. Both have a trace of the heart with the time that is left. It grows with how near death is (Dying.cs), and is gone in the very frame in which nothing takes the
// life any more. The middle, where one aims, stays clear, and nothing flashes: the heart beats at most 1.5 times a second, and moves the edges only a little.
// Drawn by src\DyingScreen.cs. No game code here.
using System;

namespace ShipCoop
{
    public sealed class DyingLook
    {
        public const float Fastest = 1.5f, Slowest = 0.7f;   // beats a second
        const float First = 0.2f;        // how strong it is from the beginning: whoever loses their life has to see that at once
        const float Comes = 0.5f, Turns = 0.4f;   // seconds until it is there, and from one cause to the other
        const float HeartFrom = 0.6f, HeartFull = 0.8f;   // how near death the heart begins to be heard, and is as loud as it gets

        float mIn, mCold;

        public float Air { get; private set; }     // how strongly each of the two shows, 0 to 1
        public float Blood { get; private set; }
        public bool Shows { get; private set; }
        public bool Chokes { get; private set; }   // what the words say
        public float Near { get; private set; }
        public float Left { get; private set; }
        public double Beats { get; private set; }  // of the heart so far: the trace shows the last ones
        public bool Beat { get; private set; }     // one begins in this frame
        public float Pulse { get; private set; }   // 1 at a beat, and soon 0 again

        public float Pace => Fastest + (Slowest - Fastest) * Late;
        public float High => 1 - 0.7f * Late;      // of the trace
        public float Heart => Clamp((Near - HeartFrom) / (HeartFull - HeartFrom));   // how loud
        public string Word => Chokes ? "NO AIR" : "BLOOD LOSS";
        float Late => Clamp(2 * Near - 1);

        public void Step(Dying dying, float seconds)
        {
            if (dying.Dead || (dying.Of != DyingOf.Air && dying.Of != DyingOf.Blood)) { Clear(); return; }
            var begins = !Shows; seconds = Math.Max(0, Math.Min(0.1f, seconds)); Shows = true;
            Chokes = dying.Of == DyingOf.Air; Near = Clamp(dying.Near); Left = dying.Left;
            mIn = Math.Min(1, mIn + seconds / Comes);
            var to = Chokes ? 1f : 0; mCold = begins ? to : mCold < to ? Math.Min(to, mCold + seconds / Turns) : Math.Max(to, mCold - seconds / Turns);
            var strong = mIn * (First + (1 - First) * (float)Math.Pow(Near, 1.3)); Air = strong * mCold; Blood = strong * (1 - mCold);

            var was = Math.Floor(Beats); Beats += Pace * seconds; Beat = begins || Math.Floor(Beats) > was;
            var since = (float)(Beats - Math.Floor(Beats)) / Pace; Pulse = since < 0.08f ? since / 0.08f : (float)Math.Exp((0.08f - since) / 0.25f);
        }

        public void Clear() { mIn = mCold = Air = Blood = Near = Pulse = 0; Left = float.PositiveInfinity; Beats = 0; Shows = Chokes = Beat = false; }

        // "0:12": never less than what is left.
        public static int Whole(float left) => left >= 0 && left < 3600 ? (int)Math.Ceiling(left) : -1;
        public static string Clock(int whole) => whole < 0 ? "-:--" : whole / 60 + ":" + (whole % 60).ToString("00");

        static float Clamp(float x) => x > 0 ? Math.Min(1, x) : 0;
    }

    // The three pictures of it, as how opaque each point is: from the left to the right and from the bottom up.
    public static class DyingPaint
    {
        public const int EdgeWide = 256, EdgeHigh = 144, IceWide = 960, IceHigh = 540, TraceWide = 256, TraceHigh = 64;
        public const float Spike = 0.31f;   // where in a beat it is

        // Clear in the middle, and full in the corners.
        public static byte[] Edge()
        {
            var all = new byte[EdgeWide * EdgeHigh];
            for (var y = 0; y < EdgeHigh; y++) for (var x = 0; x < EdgeWide; x++) all[y * EdgeWide + x] = Byte(Smooth((Out(x, EdgeWide, y, EdgeHigh) - 0.55f) / 0.7f));
            return all;
        }

        // Ice that grew from the edges, with a ragged end. It is made of plates, each lighter or darker than the next one and with fine needles that lie its own way, as frost has them on a window.
        public static byte[] Ice()
        {
            var all = new byte[IceWide * IceHigh];
            for (var y = 0; y < IceHigh; y++)
                for (var x = 0; x < IceWide; x++)
                {
                    float u = x / (float)IceHigh, v = y / (float)IceHigh, ragged = Cloud(u * 5, v * 5) * 0.34f + Cloud(u * 17, v * 17) * 0.12f;
                    var there = Smooth((Out(x, IceWide, y, IceHigh) - 0.62f - ragged) / 0.4f); if (there <= 0) continue;
                    // Bent, or the borders would be as straight as in a window of lead glass
                    float bu = u + 0.05f * Cloud(u * 6 + 7, v * 6) + 0.025f * Cloud(u * 26, v * 26), bv = v + 0.05f * Cloud(u * 6, v * 6 + 7) + 0.025f * Cloud(u * 26, v * 26 + 7);
                    float large = Plate(bu * 7, bv * 7, 0.05f, out var light, out var turned), small = Plate(bu * 24 + 3, bv * 24, 0.10f, out var spark, out _);
                    float a = (float)Math.Cos(turned), b = (float)Math.Sin(turned), along = u * a + v * b, across = v * a - u * b;
                    var needle = 1 - Math.Abs(2 * Cloud(across * 60, along * 5) - 1); needle *= needle; needle *= needle;   // thin and sharp
                    all[y * IceWide + x] = Byte(there * (0.12f + 0.22f * light + 0.13f * spark + 0.46f * needle * (0.4f + 0.6f * Cloud(u * 9 + 3, v * 9)) + 0.55f * large + 0.26f * small * Cloud(u * 13, v * 13 + 5)));
                }
            return all;
        }

        // One beat, as a line that begins where it ends.
        public static byte[] Trace()
        {
            var all = new byte[TraceWide * TraceHigh]; var at = new float[TraceWide];
            for (var x = 0; x < TraceWide; x++) at[x] = (0.32f + 0.62f * Beat(x / (float)TraceWide)) * TraceHigh;
            for (var x = 0; x < TraceWide; x++)
            {
                // A steep line covers all heights up to the next point
                float next = at[(x + 1) % TraceWide], low = Math.Min(at[x], next), high = Math.Max(at[x], next);
                for (var y = 0; y < TraceHigh; y++) { var off = y < low ? low - y : y > high ? y - high : 0; all[y * TraceWide + x] = Byte(1.6f - off * 0.75f); }
            }
            return all;
        }

        // The hill before it, the spike with its dips, and the hill behind: 0 between them, and 1 at the top.
        static float Beat(float t) => 0.12f * Hill(t, 0.18f, 0.03f) - 0.14f * Hill(t, Spike - 0.025f, 0.010f) + Hill(t, Spike, 0.012f) - 0.3f * Hill(t, Spike + 0.03f, 0.012f) + 0.22f * Hill(t, 0.55f, 0.05f);
        static float Hill(float t, float at, float wide) { var x = (t - at) / wide; return (float)Math.Exp(-0.5f * x * x); }

        // How far out a point is: 0 in the middle, 1 at the middle of each edge, more in the corners.
        static float Out(int x, int wide, int y, int high)
        {
            double u = Math.Abs(2 * (x + 0.5) / wide - 1), v = Math.Abs(2 * (y + 0.5) / high - 1);
            return (float)Math.Pow(Math.Pow(u, 2.2) + Math.Pow(v, 2.2), 1 / 2.2);
        }

        static float Smooth(float x) { x = x > 0 ? Math.Min(1, x) : 0; return x * x * (3 - 2 * x); }
        static byte Byte(float x) => (byte)(255 * (x > 0 ? Math.Min(1, x) : 0));

        // A number from 0 to 1 for each square, always the same one.
        static float Chance(int x, int y, int which)
        {
            unchecked { var h = (uint)(x * 374761393 + y * 668265263 + which * 974634777); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f; }
        }

        static float Cloud(float x, float y)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y); float s = Smooth(x - i), t = Smooth(y - j);
            float low = Chance(i, j, 0) * (1 - s) + Chance(i + 1, j, 0) * s, high = Chance(i, j + 1, 0) * (1 - s) + Chance(i + 1, j + 1, 0) * s;
            return low * (1 - t) + high * t;
        }

        // 1 where two plates meet: there the nearest two middles are as far away as each other. light: 0 to 1, and turned: which way it lies, both the same all over one plate.
        static float Plate(float x, float y, float wide, out float light, out float turned)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y), its = 0, own = 0; float first = 9, second = 9;
            for (var a = i - 1; a <= i + 1; a++) for (var b = j - 1; b <= j + 1; b++)
                {
                    float dx = a + Chance(a, b, 1) - x, dy = b + Chance(a, b, 2) - y, away = dx * dx + dy * dy;
                    if (away < first) { second = first; first = away; its = a; own = b; } else if (away < second) second = away;
                }
            light = Chance(its, own, 3); turned = Chance(its, own, 4) * (float)Math.PI;
            return Smooth(1 - (float)(Math.Sqrt(second) - Math.Sqrt(first)) / wide);
        }
    }
}
