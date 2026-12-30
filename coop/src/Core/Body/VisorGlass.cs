// The glass of a helmet, and what is drawn on it: cracks, an opening where it is gone, mist, and a light at its rim. The suit's own visor stays as it is.
// All of this lies a millimetre above it, worked out from the suit itself, once and the same for everyone. Until there is a head in the helmet, an opening
// is only black.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // One thing on the glass, as the head's bone sees it.
    public sealed class OnGlass { public P3[] At, Out; public int[] Tri; }

    public sealed class VisorGlass
    {
        const int Ways = 72, Rings = 36;        // the table of places on the glass: directions around its middle, and steps from there to the rim
        const float Large = 0.15f;              // metres: a piece of the helmet that is smaller is no visor
        const float Most = 1.75f;               // radians away from straight ahead, where even a visor all around would end
        const float Above = 0.001f;             // metres between the glass and what is on it
        const float Fine = 0.03f;               // of the way to the rim: nothing is flat for longer, or the glass, which is round, comes through it
        public const int Mists = 4;             // from the rim inwards
        public const int Rims = 4;              // the same
        const float Band = 0.8f;                // where the light at the rim begins, on the way there. The helmet's frame covers all from about 0.96 on

        readonly P3[] mAt = new P3[(Rings + 1) * Ways], mOut = new P3[(Rings + 1) * Ways];

        public OnGlass Cracked { get; private set; }      // a small star
        public OnGlass Shattered { get; private set; }    // two large ones, from rim to rim
        public OnGlass Open { get; private set; }         // the hole
        public OnGlass Edge { get; private set; }         // and what is left around it
        public OnGlass[] Rim { get; private set; }        // rings along it, for a light. They lie under the cracks and leave the face free
        public OnGlass[] Mist { get; private set; }       // each with the ones before it is more of it

        VisorGlass() { }

        // Null when this suit has nothing that looks like a visor: then nothing is drawn. On any thread.
        public static VisorGlass Of(BodyShape suit, Skeleton body)
        {
            var glass = new VisorGlass(); if (!glass.Measure(suit, body)) return null;
            glass.Cracked = glass.Star(new Random(3), (on, dice) => on.Star(dice, new Spot(-0.3f, 0.25f), 8, 0.25f, 0.6f, 1, 0.0025f));
            glass.Shattered = glass.Star(new Random(5), (on, dice) => { on.Star(dice, new Spot(-0.3f, 0.25f), 12, 0.7f, 1.7f, 3, 0.004f); on.Star(dice, new Spot(0.45f, -0.4f), 8, 0.3f, 0.9f, 1, 0.003f); });
            glass.Break(new Random(7)); glass.Rim = new OnGlass[Rims]; for (var i = 0; i < Rims; i++) glass.Rim[i] = glass.Ring(i == 0 ? 1 : 1 - (1 - Band) * (i + 1) / (Rims + 1), 1 - (1 - Band) * (i + 2) / (Rims + 1));
            glass.Mist = new OnGlass[Mists]; for (var i = 0; i < Mists; i++) glass.Mist[i] = glass.Dots(new Random(11 + i), 1400, 0.7f - i * 0.23f, 1);
            return glass;
        }

        // ---- Where the glass is

        sealed class Piece
        {
            public P3 Least = new P3(9, 9, 9), Most = new P3(-9, -9, -9); public readonly List<int> Tri = new List<int>();
            public void Add(P3 p) { Least = new P3(Math.Min(Least.X, p.X), Math.Min(Least.Y, p.Y), Math.Min(Least.Z, p.Z)); Most = new P3(Math.Max(Most.X, p.X), Math.Max(Most.Y, p.Y), Math.Max(Most.Z, p.Z)); }
        }

        // Which loose piece of the suit is the visor, or -1.
        public static int Pane(BodyShape suit) { var piece = Find(suit); return piece == null ? -1 : suit.Piece[piece.Tri[0]]; }

        // The loose piece of the helmet that stands out furthest in front, of those that are as large as a face.
        static Piece Find(BodyShape suit)
        {
            var all = new Dictionary<int, Piece>();
            foreach (var part in suit.Parts)
            {
                if (part.Kind != SuitPart.Helmet) continue;
                for (var t = part.First; t < part.First + part.Count; t++)
                {
                    var i = suit.Tri[t]; if (!all.TryGetValue(suit.Piece[i], out var piece)) all[suit.Piece[i]] = piece = new Piece();
                    piece.Tri.Add(i); piece.Add(suit.At[i]);
                }
            }
            Piece best = null;
            foreach (var p in all.Values) if (p.Most.X - p.Least.X >= Large && p.Most.Y - p.Least.Y >= Large && (best == null || p.Most.Z > best.Most.Z)) best = p;
            return best;
        }

        // Fills the table: from a place in the helmet, how far the glass goes in each direction, and where it is on the way there.
        bool Measure(BodyShape suit, Skeleton body)
        {
            var piece = Find(suit); if (piece == null) return false;
            var from = new P3((piece.Least.X + piece.Most.X) / 2, (piece.Least.Y + piece.Most.Y) / 2, piece.Least.Z);
            if (!Hit(suit, piece.Tri, from, P3.Ahead, out _, out _)) return false;
            var back = body.SkinTurned[Bones.Head].Back; var head = body.SkinAt[Bones.Head];
            for (var w = 0; w < Ways; w++)
            {
                var turn = w * 2 * Math.PI / Ways; Func<float, P3> way = off => P3.Ahead * (float)Math.Cos(off) + (P3.Right * (float)Math.Cos(turn) + P3.Up * (float)Math.Sin(turn)) * (float)Math.Sin(off);
                float on = 0, past = 0; const float step = 0.07f;
                while (past == 0) { var next = on + step; if (next > Most || !Hit(suit, piece.Tri, from, way(next), out _, out _)) past = next; else on = next; }
                for (var i = 0; i < 7; i++) { var half = (on + past) / 2; if (Hit(suit, piece.Tri, from, way(half), out _, out _)) on = half; else past = half; }
                for (var r = 0; r <= Rings; r++)
                {
                    if (!Hit(suit, piece.Tri, from, way(on * r / Rings), out var at, out var outward)) { if (r == 0) return false; mAt[r * Ways + w] = mAt[(r - 1) * Ways + w]; mOut[r * Ways + w] = mOut[(r - 1) * Ways + w]; continue; }   // a gap between two triangles
                    mAt[r * Ways + w] = back * (at - head); mOut[r * Ways + w] = (back * outward).Unit;
                }
            }
            return true;
        }

        // The outermost place where a line from inside goes out through the glass.
        static bool Hit(BodyShape suit, List<int> tri, P3 from, P3 way, out P3 at, out P3 outward)
        {
            var best = -1f; at = new P3(); outward = new P3();
            for (var t = 0; t < tri.Count; t += 3)
            {
                P3 a = suit.At[tri[t]], ab = suit.At[tri[t + 1]] - a, ac = suit.At[tri[t + 2]] - a, h = P3.Cross(way, ac); var d = P3.Dot(ab, h); if (Math.Abs(d) < 1e-12f) continue;
                var s = from - a; var u = P3.Dot(s, h) / d; if (u < -1e-4f || u > 1.0001f) continue;
                var q = P3.Cross(s, ab); var v = P3.Dot(way, q) / d; if (v < -1e-4f || u + v > 1.0001f) continue;
                var far = P3.Dot(ac, q) / d; if (far <= best || far <= 0) continue;
                var normal = (suit.Out[tri[t]] * (1 - u - v) + suit.Out[tri[t + 1]] * u + suit.Out[tri[t + 2]] * v).Unit; if (P3.Dot(normal, way) <= 0) continue;   // its inner side
                best = far; at = from + way * far; outward = normal;
            }
            return best > 0;
        }

        // A place on the glass: 0, 0 is its middle, and 1 away from there is the rim, whatever its shape.
        public struct Spot
        {
            public readonly float X, Y;
            public Spot(float x, float y) { X = x; Y = y; }
            public float Away => (float)Math.Sqrt(X * X + Y * Y);
            public static Spot Towards(double angle, float far) => new Spot((float)Math.Cos(angle) * far, (float)Math.Sin(angle) * far);
            public static Spot operator +(Spot a, Spot b) => new Spot(a.X + b.X, a.Y + b.Y);
            public static Spot Mix(Spot a, Spot b, float t) => new Spot(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }

        public P3 Place(Spot spot, out P3 outward)
        {
            var ring = Math.Min(spot.Away, 1) * Rings; var way = Math.Atan2(spot.Y, spot.X) / (2 * Math.PI) * Ways; if (way < 0) way += Ways;
            int r = Math.Min((int)ring, Rings - 1), w = (int)way % Ways, next = (w + 1) % Ways; float across = ring - r, along = (float)(way - Math.Floor(way));
            outward = P3.Mix(P3.Mix(mOut[r * Ways + w], mOut[r * Ways + next], along), P3.Mix(mOut[(r + 1) * Ways + w], mOut[(r + 1) * Ways + next], along), across).Unit;
            return P3.Mix(P3.Mix(mAt[r * Ways + w], mAt[r * Ways + next], along), P3.Mix(mAt[(r + 1) * Ways + w], mAt[(r + 1) * Ways + next], along), across);
        }

        // ---- What is on it

        OnGlass Star(Random dice, Action<Sheet, Random> draw) { var on = new Sheet(this); draw(on, dice); return on.Made; }

        // The hole's edge goes in and out, so that pointed shards stay at the rim.
        void Break(Random dice)
        {
            const int corners = 46, steps = 28, across = 3; var edge = new Spot[corners]; var hole = new Sheet(this); var rest = new Sheet(this);
            for (var i = 0; i < corners; i++) edge[i] = Spot.Towards((i + 0.7 * dice.NextDouble()) * 2 * Math.PI / corners, i % 2 == 0 ? In(dice, 0.88f, 0.97f) : In(dice, 0.55f, 0.84f));
            for (var i = 0; i < corners; i++)
            {
                Spot a = edge[i], b = edge[(i + 1) % corners]; var row = new int[across + 1]; var before = new int[across + 1];
                for (var k = 0; k <= steps; k++)
                {
                    for (var j = 0; j <= across; j++) row[j] = hole.Point(Spot.Mix(new Spot(), Spot.Mix(a, b, (float)j / across), (float)k / steps), Above);
                    for (var j = 0; k > 0 && j < across; j++) { hole.Face(before[j], row[j], row[j + 1]); if (k > 1) hole.Face(before[j], row[j + 1], before[j + 1]); }
                    var last = before; before = row; row = last;
                }
                rest.Line(new[] { a, Spot.Mix(a, b, 0.5f), b }, 0.003f, 0.003f, Above * 1.5f);
                if (i % 2 == 0 && dice.NextDouble() < 0.5) rest.Line(new[] { a, Spot.Towards(Math.Atan2(a.Y, a.X) + In(dice, -0.08f, 0.08f), 1) }, 0.0025f, 0.001f, Above);
            }
            Open = hole.Made; Edge = rest.Made;
        }

        // All around the glass. The first one is twice as wide as the others, as the frame covers half of it.
        OnGlass Ring(float outer, float inner)
        {
            const int around = 2 * Ways, across = 2; var on = new Sheet(this); var row = new int[across + 1]; var before = new int[across + 1];
            for (var i = 0; i <= around; i++)
            {
                for (var j = 0; j <= across; j++) row[j] = on.Point(Spot.Towards(i % around * 2 * Math.PI / around, inner + (outer - inner) * j / across), Above * 0.6f);
                for (var j = 0; i > 0 && j < across; j++) { on.Face(before[j], row[j], row[j + 1]); on.Face(before[j], row[j + 1], before[j + 1]); }
                var last = before; before = row; row = last;
            }
            return on.Made;
        }

        // Drops so small that they are mist from a few steps away. No see-through material is needed for them, which the game may not have.
        OnGlass Dots(Random dice, int many, float inner, float outer)
        {
            var on = new Sheet(this); inner = Math.Max(0, inner);
            for (var i = 0; i < many; i++)
            {
                var away = (float)Math.Sqrt(inner * inner + (outer * outer - inner * inner) * dice.NextDouble());   // as many for each bit of glass
                on.Dot(Spot.Towards(dice.NextDouble() * 2 * Math.PI, away), In(dice, 0.0015f, 0.003f), dice.NextDouble() * Math.PI, Above * In(dice, 0.5f, 0.9f));
            }
            return on.Made;
        }

        static float In(Random dice, float least, float most) => least + (most - least) * (float)dice.NextDouble();

        // Points and triangles, all facing outwards.
        sealed class Sheet
        {
            const float Step = 0.07f;       // between two kinks of a crack

            readonly VisorGlass mGlass; readonly List<P3> mAt = new List<P3>(), mOut = new List<P3>(); readonly List<int> mTri = new List<int>();
            public Sheet(VisorGlass glass) { mGlass = glass; }
            public OnGlass Made => new OnGlass { At = mAt.ToArray(), Out = mOut.ToArray(), Tri = mTri.ToArray() };

            int Add(P3 at, P3 outward) { mAt.Add(at); mOut.Add(outward); return mAt.Count - 1; }
            public int Point(Spot spot, float above) { var at = mGlass.Place(spot, out var outward); return Add(at + outward * above, outward); }

            public void Face(int a, int b, int c)
            {
                var turned = P3.Dot(P3.Cross(mAt[b] - mAt[a], mAt[c] - mAt[a]), mOut[a]) < 0;
                mTri.Add(a); mTri.Add(turned ? c : b); mTri.Add(turned ? b : c);
            }

            // from, to: how wide it is at its two ends, in metres.
            public void Line(IList<Spot> along, float from, float to, float above)
            {
                if (along.Count < 2) return; along = Finer(along);
                var n = along.Count; var at = new P3[n]; var outward = new P3[n]; for (var i = 0; i < n; i++) at[i] = mGlass.Place(along[i], out outward[i]);
                int left = -1, right = -1;
                for (var i = 0; i < n; i++)
                {
                    var side = P3.Cross(outward[i], at[Math.Min(i + 1, n - 1)] - at[Math.Max(i - 1, 0)]).Unit * ((from + (to - from) * i / (n - 1)) / 2);
                    int l = Add(at[i] + outward[i] * above + side, outward[i]), r = Add(at[i] + outward[i] * above - side, outward[i]);
                    if (i > 0) { Face(left, l, r); Face(left, r, right); }
                    left = l; right = r;
                }
            }

            // The same line with more places on it.
            static List<Spot> Finer(IList<Spot> along)
            {
                var all = new List<Spot> { along[0] };
                for (var i = 1; i < along.Count; i++)
                {
                    var parts = Math.Max(1, (int)Math.Ceiling(new Spot(along[i].X - along[i - 1].X, along[i].Y - along[i - 1].Y).Away / Fine));
                    for (var k = 1; k <= parts; k++) all.Add(Spot.Mix(along[i - 1], along[i], (float)k / parts));
                }
                return all;
            }

            public void Dot(Spot spot, float half, double turn, float above)
            {
                var at = mGlass.Place(spot, out var outward); at += outward * above;
                var x = P3.Cross(outward, Math.Abs(outward.Y) < 0.9f ? P3.Up : P3.Right).Unit; var y = P3.Cross(outward, x);
                var one = (x * (float)Math.Cos(turn) + y * (float)Math.Sin(turn)) * half; var two = P3.Cross(outward, one);
                int a = Add(at + one, outward), b = Add(at + two, outward), c = Add(at - one, outward), d = Add(at - two, outward); Face(a, b, c); Face(a, c, d);
            }

            // Where something has hit the glass: cracks outwards with a kink at every step, here and there a branch, and pieces of rings between them.
            public void Star(Random dice, Spot at, int rays, float least, float most, int rings, float wide)
            {
                var all = new List<Spot>[rays];
                for (var i = 0; i < rays; i++)
                {
                    var angle = (i + 0.6 * dice.NextDouble()) * 2 * Math.PI / rays; all[i] = Way(dice, at, angle, In(dice, least, most)); Line(all[i], wide, wide * 0.3f, Above);
                    if (all[i].Count > 3 && dice.NextDouble() < 0.6) Line(Way(dice, all[i][all[i].Count / 2], angle + (dice.NextDouble() < 0.5 ? -1 : 1) * In(dice, 0.4f, 0.9f), least * 0.6f), wide * 0.6f, wide * 0.2f, Above);
                }
                for (var ring = 1; ring <= rings; ring++)
                    for (var i = 0; i < rays; i++)
                    {
                        List<Spot> one = all[i], two = all[(i + 1) % rays]; var step = 1 + ring * 2; if (one.Count <= step || two.Count <= step || dice.NextDouble() < 0.25) continue;
                        var middle = Spot.Mix(one[step], two[step], In(dice, 0.35f, 0.65f)); Line(new[] { one[step], Spot.Mix(at, middle, In(dice, 0.95f, 1.12f)), two[step] }, wide * 0.6f, wide * 0.6f, Above);
                    }
            }

            static List<Spot> Way(Random dice, Spot from, double angle, float length)
            {
                var line = new List<Spot> { from };
                for (var gone = 0f; gone < length; gone += Step)
                {
                    angle += In(dice, -0.22f, 0.22f); var next = line[line.Count - 1] + Spot.Towards(angle, Step); if (next.Away > 0.98f) break;   // the rim
                    line.Add(next);
                }
                return line;
            }
        }
    }
}
