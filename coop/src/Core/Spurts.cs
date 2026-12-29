// Blood as it leaves a wound is one liquid for a moment: ragged clots, thick ropes and thin threads between them, and films. They thin
// out, tear and draw back, and loose drops and spray fly all around from the start. In air what is left pulls together into beads.
// Without air it gets a crust, and then it is in pieces. No game code.
//
// Such a shape takes too long to make while somebody is hit, so there is a fixed set of them, made ahead of time on a second thread:
// a few plans of how the drops fly, each at a few moments. They come from fixed numbers alone, so every PC has the same ones, and the
// seed of a wound picks one (Blood.cs). Between those moments the drops pull the shape along: src\OurBlood.cs.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // The same numbers on every PC for the same seed.
    public struct Dice
    {
        uint mNow;
        public Dice(uint seed) { unchecked { mNow = (seed ^ 0x9E3779B9) * 2654435761; } if (mNow == 0) mNow = 1; Next(); }
        public float Next() { unchecked { mNow ^= mNow << 13; mNow ^= mNow >> 17; mNow ^= mNow << 5; } return (mNow >> 8) / 16777216f; }
        public float In(float from, float to) => from + (to - from) * Next();
        public P3 Way() { for (; ; ) { var p = new P3(In(-1, 1), In(-1, 1), In(-1, 1)); var l = p.Length; if (l > 0.1f && l < 1) return p * (1 / l); } }
    }

    // What leaves a wound as one: ahead, wide, or with a beat of the heart. A large wound has several of them.
    public enum Flow : byte { None, Jet, Fan, Beat }

    // A speck of spray, and what is left of a strand or a film when a spurt has come apart. Only looks: it touches nothing and leaves no stain.
    public struct Crumb
    {
        public Hold On; public P3 Off, Along;   // beside the line between those drops, and which way it lies, in the space of the spurt
        public float Wide, Long;                // metres
        public bool Flake;                      // of a film
    }

    // How the drops of one spurt fly, ahead being the third axis, and what hangs between them.
    public sealed class Plan
    {
        public const int Most = 25;   // drops
        static readonly int[] sLooks = { 0, 4, 3, 3 }, sMany = { 0, Most, 10, 6 };
        static readonly float[] sWide = { 0, 28, 40, 16 }, sHigh = { 0, 28, 20, 16 }, sSlow = { 0, 0.4f, 0.4f, 0.6f }, sFast = { 0, 2.3f, 3, 1.8f };   // about as in Blood.cs. Where a kind differs, the drops pull the shape to where they are

        public readonly Flow Is; public readonly int Look, Many;
        public readonly float[] X, Y;                                      // how far aside, in a circle of 1
        public readonly float[] Quick, Small, Long;                        // 0 to 1, and of Small the largest are the largest drops
        public readonly int[] From, Beads, Pieces;                         // From: the drop that it hangs on, or -1 for the wound. Into how many a strand comes apart, in air and without
        public readonly float[] Lasts, Girth, Turn, Bulge; public readonly P3[] Side;   // Girth: how thick a strand is, next to what is usual
        public readonly List<(int A, int B)> Films = new List<(int, int)>();   // between which two strands
        public readonly Crumb[] Spray;                                     // fine specks between the drops, from the first moment on. Only On, Wide and Long
        public Crumb[] Beaded, Broken;                                     // what is left of all this in air, and without
        readonly P3[] mWay;

        public static int Looks(Flow of) => sLooks[(int)of];
        public static int Count(Flow of) => sMany[(int)of];
        public static float Size(float small) => 0.005f + 0.042f * small * small * small * small;   // metres. Most are smaller than 1.5 cm, and few larger than 3
        public static float Speed(float slowest, float fastest, float quick, float small) => slowest + (fastest - slowest) * quick * (1.2f - 0.4f * small);   // the larger, the slower

        // Made when somebody first asks for a plan, and not together with Plan: Size and Speed are for bits of suit too, and those fly at every gore level.
        static class Every
        {
            public static readonly Plan[][] Plans = new Plan[4][];
            static Every() { for (var f = 1; f < Plans.Length; f++) { Plans[f] = new Plan[sLooks[f]]; for (var n = 0; n < Plans[f].Length; n++) Plans[f][n] = new Plan((Flow)f, n); } }
        }

        public static Plan Of(Flow of, int look) => Every.Plans[(int)of][look % sLooks[(int)of]];
        // The seed of a wound counts in steps of 8 (OpenWound.Seed), so its lowest bits alone would give one player the same plan again and again.
        public static Plan Of(Flow of, uint seed) => Every.Plans[(int)of][(seed ^ seed >> 3 ^ seed >> 7) % (uint)sLooks[(int)of]];

        Plan(Flow of, int look)
        {
            Is = of; Look = look; Many = sMany[(int)of]; var n = Many; var dice = new Dice((uint)(4000 + (int)of * 100 + look));
            X = new float[n]; Y = new float[n]; Quick = new float[n]; Small = new float[n]; Long = new float[n]; From = new int[n]; Beads = new int[n]; Pieces = new int[n]; Lasts = new float[n]; Girth = new float[n]; Turn = new float[n]; Bulge = new float[n]; Side = new P3[n]; mWay = new P3[n];
            // Spread evenly, or one plan has all of the large ones, or all of them on one side, and is seen again and again.
            int[] far = Mixed(n, ref dice), quick = Mixed(n, ref dice), small = Mixed(n, ref dice), kind = Mixed(n, ref dice); float wide = (float)Math.Tan(sWide[(int)of] * Math.PI / 180), high = (float)Math.Tan(sHigh[(int)of] * Math.PI / 180);   // a fan is flat: a saw and a wall send it to the sides
            for (var i = 0; i < n; i++)
            {
                var r = (float)Math.Sqrt((far[i] + dice.Next()) / n); var a = 2.39996f * far[i] + dice.In(-0.5f, 0.5f); X[i] = r * (float)Math.Cos(a); Y[i] = r * (float)Math.Sin(a);
                Quick[i] = (quick[i] + dice.Next()) / n; Small[i] = (small[i] + dice.Next()) / n; Long[i] = dice.In(0.3f, 1.2f);
                // A fifth of the drops are loose at once, a quarter hang on a thread, and the others on a rope. Alike they would look like twigs.
                var part = (kind[i] + 0.5f) / n; var more = dice.Next(); if (part < 0.20f) { Lasts[i] = 0.05f + 0.09f * more; Girth[i] = 0.5f; } else if (part < 0.46f) { Lasts[i] = 0.40f + 0.70f * more; Girth[i] = dice.In(0.25f, 0.55f); } else { Lasts[i] = 0.75f + 0.90f * more; more = dice.Next(); Girth[i] = 0.80f + 0.90f * more * more; }
                Turn[i] = dice.In(0, 6.28f); Bulge[i] = dice.In(0.05f, 0.16f); Side[i] = dice.Way(); Beads[i] = 2 + (int)(dice.Next() * 3); Pieces[i] = (int)(100 * dice.Next());
                mWay[i] = new P3(X[i] * wide, Y[i] * high, 1).Unit * Speed(sSlow[(int)of], sFast[(int)of], Quick[i], Small[i]);
            }
            for (var i = 0; i < n; i++)
            {
                From[i] = -1; var best = mWay[i].Length * 0.5f;   // rather on a neighbour than on the wound, or it is a brush
                for (var j = 0; j < n; j++) { if (j == i || mWay[j].Length >= mWay[i].Length) continue; var apart = (mWay[i] - mWay[j]).Length; if (apart < best) { best = apart; From[i] = j; } }
            }
            for (var i = 0; i < n; i++) Pieces[i] = Math.Max(1, Math.Min(5, (int)Math.Round((From[i] < 0 ? mWay[i] : mWay[i] - mWay[From[i]]).Length * Spurts.ApartFrozen / (0.045f + 0.0003f * Pieces[i]))));   // one for about every 6 cm
            // A film between two strands that leave the same drop and stay close. Each has one with its two closest. Loose drops have none.
            for (var i = 0; i < n; i++)
            {
                if (Lasts[i] < Loose) continue;
                int first = -1, second = -1; float one = 0.1f, two = 0.1f;   // the cosine of the widest angle
                for (var j = 0; j < n; j++)
                {
                    if (j == i || From[j] != From[i] || Lasts[j] < Loose) continue; P3 a = mWay[i], b = mWay[j]; if (From[i] >= 0) { a -= mWay[From[i]]; b -= mWay[From[i]]; }
                    var open = P3.Dot(a.Unit, b.Unit); if (open > 0.9995f) continue;
                    if (open > one) { second = first; two = one; first = j; one = open; } else if (open > two) { second = j; two = open; }
                }
                foreach (var j in new[] { first, second }) if (j >= 0 && !Films.Contains((Math.Min(i, j), Math.Max(i, j)))) Films.Add((Math.Min(i, j), Math.Max(i, j)));
            }
            Spray = new Crumb[2 * n];
            for (var i = 0; i < Spray.Length; i++)
            {
                // Between the wound and two drops, wherever those are: so it flies along with them.
                int a = (int)(dice.Next() * n) % n, b = (int)(dice.Next() * n) % n; if (b == a) b = (a + 1) % n; float back = dice.Next(), wound = 0.02f + 0.5f * back * back, first = (1 - wound) * dice.In(0.5f, 1), thick = 0.0026f + 0.0050f * (float)Math.Pow(dice.Next(), 2);
                Spray[i] = new Crumb { On = new Hold(0, wound, a + 1, first, b + 1, 1 - wound - first), Wide = thick, Long = thick * dice.In(1, 2.6f) };
            }
            Spurts.Crumbs(this);
        }

        const float Loose = 0.2f;   // seconds

        static int[] Mixed(int n, ref Dice dice) { var all = new int[n]; for (var i = 0; i < n; i++) { var j = (int)(dice.Next() * (i + 1)); all[i] = all[j]; all[j] = i; } return all; }

        // Where the wound and the drops are after so long, as the shape was made. In air they slow down.
        public P3[] Places(float age, bool air)
        {
            var far = air ? (1 - (float)Math.Exp(-Blood.Slows * age)) / Blood.Slows : age; var all = new P3[Many + 1];
            for (var i = 0; i < Many; i++) all[i + 1] = mWay[i].Unit * 0.02f + mWay[i] * far; return all;
        }
    }

    public static class Spurts
    {
        public const float Apart = 0.80f, ApartFrozen = 0.54f;   // seconds, in air and without: from then on every drop is a thing of its own
        const float Crusts = 0.39f;                              // without air: from then on it freezes. The owner chose these from pictures (26 December 2026)
        const int Path = 14;

        // The moments that there are shapes of. In air and without they are the same ones, and without air one of them has a crust. The drops pull each from sUntil of the one before to its own.
        static readonly float[] sAges = { 0.05f, 0.11f, 0.20f, 0.32f, 0.47f, 0.66f }, sUntil = { 0.08f, 0.15f, 0.255f, Crusts, 0.56f };
        public const int Moments = 6, Crust = 4;   // Crust: the one where it freezes. Its Dull faces do so first

        public static int Moment(float age, bool air) { var last = air ? Moments - 1 : Crust; var m = 0; while (m < last && age >= sUntil[m]) m++; return m; }

        // How much of a shape is frozen by now: nothing, its Dull faces, or all of it.
        public static int Frost(float age, bool air) => air || age < Crusts ? 0 : age < Crusts + 0.6f * (ApartFrozen - Crusts) ? 1 : 2;

        // Where the wound and the drops are in that shape.
        public static P3[] Places(Plan of, int moment) => of.Places(sAges[moment], true);

        static float Clamp(float x) => x > 0 ? x < 1 ? x : 1 : 0;

        // ---- Strands: a line from drop to drop, bent, and how thick it is along it

        static P3[] Line(Plan of, int i, P3[] at)
        {
            var root = of.From[i] < 0; P3 a = root ? of.Side[i].Across(P3.Ahead) * 0.034f : at[of.From[i] + 1], to = at[i + 1] - a; var far = to.Length; if (far < 1e-4f) return null;
            var side = of.Side[i].Across(to.Unit).Unit; var third = P3.Cross(to.Unit, side); var line = new P3[Path + 1]; var loose = 0.014f * Math.Min(1, far / 0.10f);
            for (var k = 0; k <= Path; k++)
            {
                var s = k / (float)Path; var arc = (float)Math.Sin(Math.PI * s);
                line[k] = a + to * s + side * (arc * (far * of.Bulge[i] + loose * (Grit.At(s * 4 + of.Turn[i], i, 3) - 0.5f))) + third * (arc * (far * 0.05f * (float)Math.Sin(s * 7 + of.Turn[i]) + loose * (Grit.At(s * 4 + of.Turn[i], i, 9) - 0.5f)));
            }
            return line;
        }
        static P3 On(P3[] line, float s) { var x = s * Path; var k = Math.Min(Path - 1, (int)x); return P3.Mix(line[k], line[k + 1], x - k); }

        static float Life(Plan of, int i, float age) => age / (of.Lasts[i] * (of.From[i] < 0 ? 0.70f : 1));   // from 1 on there is none

        static float Thick(Plan of, int i, float far, float life) =>
            of.Girth[i] * (0.0014f + 0.0165f * (float)Math.Sqrt(Plan.Size(of.Small[i]))) * 1.45f * (float)Math.Sqrt(Math.Min(1.6f, 0.11f / Math.Max(far, 0.03f))) * (1 - 0.55f * life * life) * (of.From[i] < 0 ? 1.35f : 1);

        static float Phase(Plan of, int i, float s) => 2 * (float)Math.PI * of.Beads[i] * s + 1.4f * (float)Math.Sin(3 * s + of.Turn[i]);   // it has a bead where this has gone round
        static float Crack(Plan of, int i, int n) => n <= 0 ? 0 : n >= of.Pieces[i] ? 1 : (n + 0.5f * (Grit.At(n * 3.7f, of.Turn[i] * 5, 1) - 0.5f)) / of.Pieces[i];   // where a frozen one breaks

        const float Tears = 0.58f;   // of its life

        // Half as thick as it is there. It is thicker towards the larger one of its two drops and uneven all along. At one place it gets thinner and tears, and then both ends draw back, each to a point.
        static float Wide(Plan of, int i, float s, float far, float thick, float life)
        {
            var root = of.From[i] < 0; var there = !root && of.Small[i] > of.Small[of.From[i]] ? s : 1 - s; var turn = of.Turn[i] * 1.7f; var tear = 0.30f + 0.40f * (turn - (float)Math.Floor(turn)); var apart = s < tear ? (tear - s) / tear : (s - tear) / (1 - tear);
            var neck = life < Tears ? 1 - 0.75f * life / Tears * (float)Math.Exp(-8 * apart * apart) : Clamp((apart - (life - Tears) / (1 - Tears)) / 0.55f);
            var end = 1 + Math.Min(1, of.Girth[i]) * (1.3f * (float)Math.Exp(-(1 - s) * far / 0.02f) + (root ? 2.6f : 0.9f) * (float)Math.Exp(-s * far / 0.03f) * (1 - life));
            return thick * (0.55f + 0.75f * there) * (0.55f + 0.90f * Grit.At(s * 5, of.Turn[i] * 3, i)) * (1 + (0.10f + 0.35f * life) * (float)Math.Cos(Phase(of, i, s))) * neck * end;
        }

        // One of the pieces that a frozen strand breaks into: where its middle is, and half its length and thickness. It has drawn itself together: a lump, and now and then a splinter. False: nothing is left there.
        static bool Piece(Plan of, int i, int n, float far, float thick, float life, out float middle, out float half, out float r)
        {
            float a = Crack(of, i, n), b = Crack(of, i, n + 1), room = (b - a) * far * 0.5f, any = Grit.At(n * 5.1f, of.Turn[i] * 7, 2); middle = (a + b) / 2; half = 0; r = 1.3f * Wide(of, i, middle, far, thick, life); if (r < 0.0016f) return false;
            if (any > 0.80f) { half = Math.Max(r, Math.Min(room * 0.85f, r * 3)); r *= 0.75f; return true; }
            half = Math.Max(r, Math.Min(room * 0.88f, r * (1.2f + 1.1f * any))); r *= Math.Min(1.6f, (float)Math.Sqrt(Math.Max(1, room / half))); return true;
        }

        // The surface around all of a spurt at one of its moments. fine: how much closer its points lie than usual.
        public static Shell Make(Plan of, int moment, float fine = 1)
        {
            var age = sAges[moment]; var at = Places(of, moment);
            var f = new Liquid((of.Is == Flow.Beat ? 0.0036f : 0.0042f) / fine) { Flow = P3.Ahead * (age * 0.5f), Frost = moment == Crust ? 0.52f : 0, Warp = 0.031f * (1 - 0.55f * Clamp((age - 0.3f) / 0.4f)) };   // calmer towards the end: from then on the drops are where they really are
            var lines = new P3[of.Many][]; for (var i = 0; i < of.Many; i++) lines[i] = Line(of, i, at);
            for (var i = 0; i < of.Many; i++) { if (lines[i] == null) continue; Drop(f, of, i, at[i + 1], lines[i], age); Strand(f, of, i, lines[i], age); }
            foreach (var (a, b) in of.Films) if (lines[a] != null && lines[b] != null) Film(f, of, a, b, lines[a], lines[b], age);
            foreach (var c in of.Spray)
            {
                var mid = at[c.On.A] * c.On.Ha + at[c.On.B] * c.On.Hb + at[c.On.C] * c.On.Hc; var r = c.Wide * 0.5f; var way = mid.Unit * (r * (1 + (c.Long / c.Wide - 1) * Clamp(1 - age))); f.Thread(4); f.Through(mid - way * 1.3f, 0, c.On); f.Through(mid, r, c.On); f.Through(mid + way * 0.8f, 0, c.On);
            }
            return f.Surface(of.Many);
        }

        static void Drop(Liquid f, Plan of, int i, P3 at, P3[] line, float age)
        {
            var size = Plan.Size(of.Small[i]); var r = size * 0.5f; var pull = Math.Max(0, 1 - age / 0.9f); var on = new Hold(i + 1, 1);
            var fly = at.Unit; var behind = ((line[Path - 2] - at).Unit - fly * 0.6f).Unit;
            if (size <= 0.012f)   // a head, and a tail that ends in a point
            {
                var mid = f.Bent(at); f.Thread(6); f.Through(mid + fly * (r * (0.9f + 0.5f * pull)), 0, on); f.Through(mid + fly * (r * (0.5f + 0.3f * pull)), r * 0.62f, on); f.Through(mid + behind * (r * 0.1f), r * (0.86f - 0.20f * pull), on);
                f.Through(mid + behind * (r * (0.6f + 1.1f * pull)), r * (0.55f - 0.10f * pull), on); f.Through(mid + behind * (r * (0.9f + 2.4f * pull)), r * 0.24f, on); f.Through(mid + behind * (r * (1.05f + 4.2f * pull)), 0, on); return;
            }
            // A clot: several lumps, each with a tail of its own. All of it is long one way and flat another, and some of the lumps throw out a thread.
            P3 along = of.Side[i], flat = P3.Cross(along, fly).Unit; var place = new P3[7]; var wide = new float[7]; var holds = new Hold[7];
            for (var n = 0; n < 7; n++)
            {
                var dice = new Dice((uint)(i * 97 + n * 1009 + of.Look * 31 + 13)); var way = dice.Way(); way = way + along * (0.8f * P3.Dot(way, along)) - flat * (0.5f * P3.Dot(way, flat));
                var from = at + way * (r * dice.In(0.30f, 1.05f)); var thick = r * dice.In(0.20f, 0.46f); var drag = r * dice.In(0.3f, 2.2f) * (0.35f + pull);
                P3 b = at + (from - at) * 0.8f + behind * (drag * 0.5f), c = at + (from - at) * 0.45f + behind * drag; f.Add(from, thick, on, b, thick * 0.72f, on); f.Add(b, thick * 0.72f, on, c, thick * 0.30f, on);
                if (n >= 2 || pull < 0.2f) continue;
                way = (way.Unit + fly * dice.In(-0.8f, 0.9f)).Unit; var l = (0.010f + r * dice.In(0.8f, 2.6f)) * Math.Min(1, age * 6); var bend = dice.Way().Across(way) * (l * 0.14f); var thin = 0.0014f + 0.06f * r;
                for (var k = 0; k < place.Length; k++)
                {
                    var s = k / (place.Length - 1f); place[k] = from + way * (l * s) + bend * (4 * s * (1 - s)); holds[k] = on; wide[k] = k == place.Length - 1 ? 0 : thin * (1.6f * (1 - s) + (n == 0 ? 1.1f * (float)Math.Exp(-100 * (s - 0.83f) * (s - 0.83f)) : 0));   // the first one has a bead near its end
                }
                Thread(f, place, wide, holds, 0, place.Length - 1);
            }
        }

        const float Fat = 0.0024f, Thin = 0.0036f, None = 0.0003f;   // metres: from Fat on it shows on the grid, and up to Thin it is a thread. In between it is both, so that there is no gap

        static void Strand(Liquid f, Plan of, int i, P3[] line, float age)
        {
            var life = Life(of, i, age); if (life >= 1) return;
            var far = (line[Path] - line[0]).Length; var thick = Thick(of, i, far, life); var many = Math.Max(10, Math.Min(80, (int)(far / 0.008f))); var at = new P3[many + 1]; var r = new float[many + 1]; var on = new Hold[many + 1];
            for (var k = 0; k <= many; k++) { var s = k / (float)many; at[k] = On(line, s); r[k] = Wide(of, i, s, far, thick, life); on[k] = new Hold(of.From[i] + 1, 1 - s, i + 1, s); }
            for (var k = 1; k <= many; k++) if (Math.Min(r[k - 1], r[k]) >= Fat) f.Add(at[k - 1], r[k - 1], on[k - 1], at[k], r[k], on[k]);
            for (var k = 0; k <= many; k++)   // each thin part begins and ends inside of a thick one, or in the air with a point
            {
                if (r[k] <= None || r[k] >= Thin) continue;
                var from = k; while (k < many && r[k + 1] > None && r[k + 1] < Thin) k++;
                Thread(f, at, r, on, Math.Max(0, from - 1), Math.Min(many, k + 1));
            }
        }

        // Bent out of shape as the thick parts are, or it would end beside them.
        static void Thread(Liquid f, P3[] at, float[] r, Hold[] on, int from, int to)
        {
            if (to - from < 2) return;
            P3 before = f.Bent(at[from]), here = before; f.Thread(4);
            for (var k = from; k <= to; k++) { var after = k < to ? f.Bent(at[k + 1]) : here; f.Through(k == from || k == to ? here : (before + here * 2 + after) * 0.25f, Math.Min(r[k], Thin), on[k]); before = here; here = after; }
        }

        // A film gets holes, and draws back towards the drop that it leaves. False: there is none any more.
        static bool Filmed(Plan of, int a, int b, float age, out float part, out float torn) { torn = age / (0.36f + 0.30f * Math.Min(of.Lasts[a], of.Lasts[b])); part = 0.98f * (1 - 0.80f * torn); return torn < 1; }

        // Where in the skin between two strands a place is, along it and across, and what it hangs on.
        static P3 Skin(Plan of, int a, int b, P3[] one, P3[] two, float s, float w, out Hold on) { on = new Hold(of.From[a] + 1, 1 - s, a + 1, s * (1 - w), b + 1, s * w); return P3.Mix(On(one, s), On(two, s), w); }

        static void Film(Liquid f, Plan of, int a, int b, P3[] one, P3[] two, float age)
        {
            if (!Filmed(of, a, b, age, out var part, out var torn)) return;
            const int along = 7, across = 5; var facing = P3.Cross(one[Path] - one[0], two[Path] - two[0]).Unit; var at = new P3[(along + 1) * (across + 1)]; var on = new Hold[at.Length]; var m = new float[at.Length];
            for (var k = 0; k <= along; k++) for (var n = 0; n <= across; n++)
            {
                float w = n / (float)across, s = k / (float)along * part * (1 - (0.5f + 1.6f * torn) * w * (1 - w)); var c = k * (across + 1) + n;
                at[c] = Skin(of, a, b, one, two, s, w, out on[c]) + facing * (0.16f * (On(one, s) - On(two, s)).Length * (float)Math.Sin(Math.PI * w) * (float)Math.Sin(3.5f * s + of.Turn[a])); m[c] = s;
            }
            var half = 0.0042f * (1.1f - 0.45f * torn); var own = of.Turn[a] * 9 + b;
            void Tile(int x, int y, int z) => f.Add(at[x], at[y], at[z], m[x], x % (across + 1) / (float)across, m[y], y % (across + 1) / (float)across, m[z], z % (across + 1) / (float)across, own, half, torn, on[x], on[y], on[z]);
            for (var k = 0; k < along; k++) for (var n = 0; n < across; n++) { var c = k * (across + 1) + n; Tile(c, c + 1, c + across + 1); Tile(c + 1, c + across + 2, c + across + 1); }
        }

        // ---- What is left of the strands and films, and the spray, which flies on

        internal static void Crumbs(Plan of)
        {
            var all = new List<Crumb>(); var at = of.Places(Apart, true); var age = sAges[Moments - 1];   // what its last shape still had
            for (var i = 0; i < of.Many; i++)
            {
                var life = Life(of, i, age); var line = Line(of, i, at); if (life >= 1 || line == null) continue;
                var far = (line[Path] - line[0]).Length; float thick = Thick(of, i, far, life), was = Phase(of, i, 0); const int steps = 60;
                for (var k = 1; k < steps; k++)
                {
                    var now = Phase(of, i, k / (float)steps); var round = (int)Math.Floor(now / (2 * Math.PI)); var s = k / (float)steps; var r = Wide(of, i, s, far, thick, life);
                    if (round != (int)Math.Floor(was / (2 * Math.PI)) && s > 0.06f && s < 0.94f && r > 0.0008f) all.Add(Bit(of, i, line, s, r * 2.6f, Math.Min(0.05f, far / of.Beads[i] * 0.45f)));
                    was = now;
                }
            }
            all.AddRange(of.Spray); of.Beaded = all.ToArray(); all.Clear(); at = of.Places(ApartFrozen, false); age = sAges[Crust];
            for (var i = 0; i < of.Many; i++)
            {
                var life = Life(of, i, age); var line = Line(of, i, at); if (life >= 1 || line == null) continue; var far = (line[Path] - line[0]).Length; var thick = Thick(of, i, far, life);
                for (var n = 0; n < of.Pieces[i]; n++) if (Piece(of, i, n, far, thick, life, out var middle, out var half, out var wide)) all.Add(Bit(of, i, line, middle, wide * 2.6f, Math.Max(wide, half) * 2.6f));
            }
            foreach (var (a, b) in of.Films)
            {
                P3[] one = Line(of, a, at), two = Line(of, b, at); if (one == null || two == null || !Filmed(of, a, b, age, out var part, out _)) continue;
                for (var n = 0; n < 3; n++)   // flakes, each lying its own way: side by side they are a bundle
                {
                    var dice = new Dice((uint)((int)of.Is * 7919 + of.Look * 977 + a * 131 + b * 17 + n)); float s = part * (n + dice.In(0.2f, 0.8f)) / 3, w = dice.In(0.15f, 0.85f); var mid = Skin(of, a, b, one, two, s, w, out var on);
                    var wide = Math.Min(0.034f, (On(one, s) - On(two, s)).Length * 0.35f + 0.006f) * dice.In(0.5f, 1); all.Add(new Crumb { On = on, Off = mid - (at[on.A] * on.Ha + at[on.B] * on.Hb + at[on.C] * on.Hc), Along = dice.Way(), Wide = wide, Long = wide * dice.In(1, 1.5f), Flake = true });
                }
            }
            all.AddRange(of.Spray); of.Broken = all.ToArray();

            static Crumb Bit(Plan of, int i, P3[] line, float s, float wide, float long_)
            {
                P3 a = On(line, Math.Max(0, s - 0.05f)), b = On(line, Math.Min(1, s + 0.05f)); P3 from = of.From[i] < 0 ? new P3() : line[0], to = line[Path];
                return new Crumb { On = new Hold(of.From[i] + 1, 1 - s, i + 1, s), Off = On(line, s) - P3.Mix(from, to, s), Along = (b - a).Unit, Wide = wide, Long = Math.Max(wide, long_) };
            }
        }
    }
}
