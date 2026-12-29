// The shapes of blood that flies by itself: drops with a tail, lumps, small ones, and what is frozen. Each is about 1 across, longest
// along its third axis, and what flies gives it its size (Blood.Shape). Made once, on a second thread. No game code.
//
// The colours are here too. Painted: a few reds with a clear step between them, by how much blood there is at that point.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public static class BloodShapes
    {
        public const int Each = 4;   // of each form at most: a layer of particles takes no more

        public static Shell[] Of(BloodForm form)
        {
            switch (form)
            {
                case BloodForm.Tail: return Tails();
                case BloodForm.Lump: return Lumps();
                case BloodForm.Small: return Small();
                case BloodForm.Ice: return Ice();
                case BloodForm.Hail: return new[] { Chip(61, 1.1f, 0.9f, 1.1f, 0.3f, false), Chip(62, 0.9f, 0.7f, 1.5f, 0.3f, false), Chip(63, 1.15f, 1, 0.8f, 0.3f, false) };
                case BloodForm.Stick: return new[] { Chip(41, 1.1f, 0.8f, 1.15f, 0.4f, false), Chip(42, 0.9f, 1, 1.15f, 0.4f, false), Chip(44, 1, 0.8f, 1.2f, 0.4f, false) };
                default: return new[] { Chip(51, 1, 1, 1, 0.34f, false), Chip(52, 1.1f, 1, 0.9f, 0.34f, false), Chip(53, 0.8f, 1, 1.15f, 0.34f, false) };
            }
        }

        sealed class Making
        {
            public readonly List<P3> At = new List<P3>(), Out = new List<P3>(); public readonly List<float> Thick = new List<float>(); public readonly List<int> Tri = new List<int>();
            public int Add(P3 at, P3 outward, float thick) { At.Add(at); Out.Add(outward); Thick.Add(thick); return At.Count - 1; }
            public void Face(int a, int b, int c) { Tri.Add(a); Tri.Add(b); Tri.Add(c); }
            public Making With(Shell o, P3 at, float size, float thick = 1) { var from = At.Count; for (var i = 0; i < o.At.Length; i++) Add(o.At[i] * size + at, o.Out[i], o.Thick[i] * thick); foreach (var t in o.Wet) Tri.Add(t + from); return this; }
            public Shell Done() => new Shell { At = At.ToArray(), Out = Out.ToArray(), Thick = Thick.ToArray(), Wet = Tri.ToArray(), Dull = new int[0] };
        }

        static float Clamp(float x) => x > 0 ? x < 1 ? x : 1 : 0;

        // ---- Liquid: a few balls that have run into each other. The surface is looked for from a bent line through them outwards, ring by ring.

        struct Ball { public P3 At; public float R; public Ball(float x, float y, float z, float r) { At = new P3(x, y, z); R = r; } }

        static float Depth(Ball[] all, float soft, P3 p)   // below 0: inside
        {
            var sum = 0f; foreach (var b in all) sum += (float)Math.Exp(-((p - b.At).Length - b.R) / soft); return -soft * (float)Math.Log(Math.Max(sum, 1e-30f));
        }

        static Shell Run(Ball[] all, float soft, int rings, int around)
        {
            float low = all.Min(b => b.At.Z - b.R - soft), high = all.Max(b => b.At.Z + b.R + soft);
            P3 Middle(float z) { float sum = 1e-6f, x = 0, y = 0; foreach (var b in all) { var w = (float)Math.Exp(-(z - b.At.Z) * (z - b.At.Z) / (b.R * b.R * 0.8f)) * b.R; sum += w; x += b.At.X * w; y += b.At.Y * w; } return new P3(x / sum, y / sum, z); }
            while (Depth(all, soft, Middle(low)) > 0 && low < high) low += 0.005f;
            while (Depth(all, soft, Middle(high)) > 0 && high > low) high -= 0.005f;
            P3 Normal(P3 p) { const float e = 0.004f; return new P3(Depth(all, soft, p + P3.Right * e) - Depth(all, soft, p - P3.Right * e), Depth(all, soft, p + P3.Up * e) - Depth(all, soft, p - P3.Up * e), Depth(all, soft, p + P3.Ahead * e) - Depth(all, soft, p - P3.Ahead * e)).Unit; }
            float Thick(P3 p, P3 n) { var t = 0.02f; while (t < 3 && Depth(all, soft, p - n * t) < 0) t += 0.02f; return t; }
            var s = new Making(); var volume = 0f; P3 first = Middle(low), last = Middle(high); s.Add(first, Normal(first), Thick(first, Normal(first)));
            for (var j = 1; j <= rings; j++)   // closer together where it narrows, or a tail loses its shape
            {
                var part = j / (rings + 1f); var z = low + (high - low) * (0.6f * (0.5f - 0.5f * (float)Math.Cos(Math.PI * part)) + 0.4f * part); var mid = Middle(z);
                for (var i = 0; i < around; i++)
                {
                    var a = 2 * Math.PI * (i + (j % 2) * 0.5f) / around; var way = new P3((float)Math.Cos(a), (float)Math.Sin(a), 0); float r = 0; const float step = 0.02f; while (r < 4 && Depth(all, soft, mid + way * (r + step)) < 0) r += step;
                    var p = mid + way * r; var n = Normal(p); s.Add(p, n, Thick(p, n)); volume += r * r * (high - low) / rings / around;
                }
            }
            s.Add(last, Normal(last), Thick(last, Normal(last)));
            var to = 0.5f / (float)Math.Pow(volume * 0.75, 1 / 3.0); var most = s.Thick.Max(); var centre = (first + last) * 0.5f;   // as much as in a ball 1 across
            for (var i = 0; i < s.At.Count; i++) { s.At[i] = (s.At[i] - centre) * to; s.Thick[i] = Clamp(s.Thick[i] / most); }
            var end = s.At.Count - 1;
            for (var i = 0; i < around; i++) { var k = (i + 1) % around; var b = end - around; s.Face(0, 1 + k, 1 + i); s.Face(end, b + i, b + k); }
            for (var j = 0; j < rings - 1; j++) for (var i = 0; i < around; i++)
            {
                int k = (i + 1) % around, a = 1 + j * around, b = a + around;
                if (j % 2 == 0) { s.Face(a + i, a + k, b + i); s.Face(a + k, b + k, b + i); } else { s.Face(a + i, a + k, b + k); s.Face(a + i, b + k, b + i); }
            }
            return s.Done();
        }

        // Large ones that have been flying for a while: never a ball.
        static Shell[] Lumps() => new[]
        {
            Run(new[] { new Ball(0, 0, 0, 0.5f), new Ball(0.22f, 0.05f, 0.52f, 0.36f), new Ball(-0.10f, 0.28f, -0.32f, 0.30f) }, 0.10f, 9, 10),
            Run(new[] { new Ball(0, 0, 0, 0.46f), new Ball(-0.30f, 0.10f, 0.34f, 0.34f), new Ball(0.30f, -0.12f, 0.30f, 0.27f), new Ball(0.05f, 0.05f, -0.50f, 0.25f) }, 0.09f, 9, 10),
            Run(new[] { new Ball(0, 0, -0.32f, 0.44f), new Ball(0.12f, 0.02f, 0.22f, 0.22f), new Ball(0.04f, 0.10f, 0.62f, 0.31f) }, 0.07f, 10, 10),
            Run(new[] { new Ball(0, 0, 0, 0.5f), new Ball(0.16f, -0.24f, 0.24f, 0.34f), new Ball(-0.26f, 0.16f, 0.12f, 0.30f), new Ball(0.08f, 0.20f, -0.40f, 0.24f) }, 0.08f, 9, 10)
        };

        // Fresh ones, which have only just torn off.
        static Shell[] Tails() => new[]
        {
            Run(new[] { new Ball(0, 0, 0.35f, 0.44f), new Ball(0.03f, 0.02f, -0.12f, 0.26f), new Ball(0.09f, 0, -0.48f, 0.15f), new Ball(0.20f, 0.03f, -0.86f, 0.09f) }, 0.07f, 11, 9),
            Run(new[] { new Ball(0, 0, 0.30f, 0.40f), new Ball(0.18f, 0.10f, 0.10f, 0.28f), new Ball(-0.04f, 0, -0.40f, 0.14f), new Ball(-0.14f, 0.05f, -0.80f, 0.17f) }, 0.06f, 11, 9),
            Run(new[] { new Ball(0, 0, 0.55f, 0.32f), new Ball(0.05f, 0.05f, 0.05f, 0.17f), new Ball(-0.05f, 0, -0.40f, 0.26f), new Ball(0.05f, -0.03f, -0.85f, 0.10f) }, 0.05f, 11, 9),
            Run(new[] { new Ball(0, 0, 0.40f, 0.36f), new Ball(0.22f, 0, 0.72f, 0.22f), new Ball(0, 0.08f, -0.10f, 0.20f), new Ball(-0.10f, 0.03f, -0.55f, 0.11f) }, 0.06f, 11, 9)
        };

        // The many small ones have next to no corners, and one of them brings two crumbs of its own.
        static Shell[] Small()
        {
            Shell one = Run(new[] { new Ball(0, 0, 0.1f, 0.46f), new Ball(0.12f, 0.06f, -0.26f, 0.32f) }, 0.08f, 4, 6), crumb = Run(new[] { new Ball(0, 0, 0, 0.5f) }, 0.05f, 2, 5);
            return new[] { one, new Making().With(one, new P3(), 0.92f).With(crumb, new P3(0.35f, 0.5f, -1.0f), 0.34f, 0.6f).With(crumb, new P3(-0.7f, -0.2f, 0.75f), 0.25f, 0.55f).Done(), Run(new[] { new Ball(0, 0, 0.24f, 0.36f), new Ball(0.05f, 0, -0.30f, 0.26f) }, 0.05f, 5, 6) };
        }

        // ---- Frozen. Every face is flat and has a shade of its own.

        static Shell Flat(P3[] at, List<int> tri, ref Dice dice)
        {
            var s = new Making(); var mid = new P3(); foreach (var p in at) mid += p * (1f / at.Length);
            for (var i = 0; i < tri.Count; i += 3)
            {
                P3 a = at[tri[i]], b = at[tri[i + 1]], c = at[tri[i + 2]]; var n = P3.Cross(b - a, c - a); if (n.Length < 1e-7f) continue; n = n.Unit;
                if (P3.Dot(n, a + b + c - mid * 3) < 0) { n = -n; var o = b; b = c; c = o; }
                var u = Clamp(dice.In(0, 0.42f) + 0.40f * Math.Max(0, n.Y) + (dice.Next() > 0.90f ? 0.30f : 0)); s.Face(s.Add(a, n, u), s.Add(b, n, Clamp(u + 0.12f)), s.Add(c, n, u));
            }
            return s.Done();
        }

        // A lump: a ball of 20 faces, each in four when it is fine, knocked about and with some sides cut off.
        static Shell Chip(uint seed, float x, float y, float z, float rough, bool finer = true)
        {
            var dice = new Dice(seed); const float t = 1.618034f;
            var at = new[] { new P3(-1, t, 0), new P3(1, t, 0), new P3(-1, -t, 0), new P3(1, -t, 0), new P3(0, -1, t), new P3(0, 1, t), new P3(0, -1, -t), new P3(0, 1, -t), new P3(t, 0, -1), new P3(t, 0, 1), new P3(-t, 0, -1), new P3(-t, 0, 1) }.Select(p => p.Unit * 0.5f).ToList();
            var tri = new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            var half = new Dictionary<int, int>(); var fine = new List<int>();
            int Mid(int a, int b) { var key = Math.Min(a, b) * 100 + Math.Max(a, b); if (!half.TryGetValue(key, out var m)) { half[key] = m = at.Count; at.Add((at[a] + at[b]).Unit * 0.5f); } return m; }
            for (var i = 0; i < tri.Length; i += 3) { int a = tri[i], b = tri[i + 1], c = tri[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a); fine.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca }); }
            if (!finer) { fine = tri.ToList(); at.RemoveRange(12, at.Count - 12); }
            var cuts = new P3[5]; var far = new float[5]; for (var k = 0; k < 5; k++) { cuts[k] = dice.Way(); far[k] = dice.In(0.22f, 0.40f); }
            var own = dice.Way() * 20;
            for (var i = 0; i < at.Count; i++)
            {
                var p = at[i] * (dice.In(1 - rough * 0.6f, 1 + rough * 0.6f) * (0.70f + 0.62f * Grit.At(at[i] * 5.5f + own)));
                for (var k = 0; k < 5; k++) { var over = P3.Dot(p, cuts[k]) - far[k]; if (over > 0) p -= cuts[k] * (over * 0.85f); }
                at[i] = p;
            }
            var whole = 0.5f * at.Count / at.Sum(p => p.Length);   // what was cut off is made up for: as large as it was meant to be
            for (var i = 0; i < at.Count; i++) at[i] = new P3(at[i].X * x, at[i].Y * y, at[i].Z * z) * whole;
            return Flat(at.ToArray(), fine, ref dice);
        }

        static Shell[] Ice()
        {
            Shell one = Chip(21, 1.1f, 0.9f, 1.0f, 0.2f), two = Chip(23, 1, 1.1f, 0.9f, 0.2f, false);
            return new[] { Chip(11, 1.25f, 0.85f, 1.1f, 0.18f), new Making().With(one, new P3(), 0.85f).With(two, new P3(0.36f, 0.18f, 0.28f), 0.55f).With(Chip(9, 0.24f, 0.20f, 1.6f, 0.3f, false), new P3(-0.2f, 0.12f, -0.3f), 0.7f).Done(), Chip(31, 0.75f, 0.42f, 1.7f, 0.22f), Chip(34, 0.95f, 1.15f, 0.8f, 0.26f) };
        }

        // ---- Colours: red, green and blue as in a picture, 0 to 1

        static readonly float[] sThin = { 0.90f, 0.12f, 0.07f }, sMid = { 0.66f, 0.020f, 0.026f }, sDeep = { 0.42f, 0.008f, 0.016f }, sHeart = { 0.22f, 0.004f, 0.012f };
        static readonly float[] sCore = { 0.25f, 0.025f, 0.028f }, sCrust = { 0.44f, 0.075f, 0.07f }, sFrost = { 0.72f, 0.40f, 0.37f };
        static float Step(float at, float x) { x = Clamp((x - at + 0.045f) / 0.09f); return x * x * (3 - 2 * x); }

        // The one that flies: thickness goes along it from end to end.
        public static float Flying(int rgb, float thick) => Wet(rgb, 0.02f + 0.84f * thick);

        public static float Wet(int rgb, float thick)
        {
            var c = sThin[rgb] + (sMid[rgb] - sThin[rgb]) * Step(0.13f, thick); c += (sDeep[rgb] - c) * Step(0.42f, thick); return c + (sHeart[rgb] - c) * Step(0.78f, thick);
        }

        // The crust on what still hangs together. Only broken pieces have pale faces.
        public static float Crust(int rgb, float thick) => Dull(rgb, 0.22f + 0.30f * thick);

        public static float Dull(int rgb, float shade) => shade < 0.5f ? sCore[rgb] + (sCrust[rgb] - sCore[rgb]) * shade * 2 : sCrust[rgb] + (sFrost[rgb] - sCrust[rgb]) * (shade * 2 - 1);
    }
}
