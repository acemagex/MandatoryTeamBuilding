// The spot on a suit that a stinger heats, without the game: which part of the surface glows, and how. HotSpots.cs draws it.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class SpotShape
    {
        const float Near = 0.15f;    // metres along the beam in which the surface is looked for, inwards: what a beam meets is rounder than the suit
        const float Outside = 0.18f; // and outwards: the suit has layers. The chest plate is 5 to 9 cm in front of the cloth, a pouch on the thigh up to 17 cm
        const float Right = 0.01f;   // this near to the place it is that surface itself: a beam's spot is on the suit (SuitAim.cs), or a little under a round one, as it is the middle of where the beam has been
        const float Aside = -0.2f;   // what faces further away than this isn't lit: that is the other side of a hand or an arm

        public P3 Middle, Facing;    // on the surface, and which way it faces there
        public readonly List<int> Keep = new List<int>();   // the triangles that some of the spot is on: where each begins in Tri
        P3 mRight, mUp; float mWide;

        // on: the surface, in the resting suit. place: where the beam goes in, and way: out of the body. Null when there is no surface.
        // more: how much further out the surface is kept, for a spot that creeps. drawn and mine say of a triangle whether it is drawn at all, and whether it is on the limb that is hit. Without them, all are.
        public static SpotShape On(SpotMap on, P3 place, P3 way, float radius, float more = 0, Func<int, bool> drawn = null, Func<int, bool> mine = null)
        {
            way = way.Unit; var from = place + way * Outside; var best = float.MaxValue; P3 middle = default, facing = default; var line = on.Between(from, place - way * Near); var tri = on.Tri;
            // A surface right at the place has it, whatever lies over that. One that faces inwards only when no other is there: near a cut the cloth has a lining 1.5 mm under it, which nobody sees from outside.
            foreach (var t in on.Around(place, Right))
            {
                if (drawn != null && !drawn(t)) continue;
                int a = tri[t], b = tri[t + 1], c = tri[t + 2]; var there = Nearest(place, on.At[a], on.At[b], on.At[c]); var off = (there - place).Length; if (off > Right) continue;
                var faces = (on.Out[a] + on.Out[b] + on.Out[c]).Unit; if (P3.Dot(faces, way) <= 0) off += Right;
                if (off < best) { best = off; middle = there; facing = faces; }
            }
            // Otherwise the outermost layer of that limb along the beam, as that is the one that can be seen. Then the nearest one of any limb along it, and then whatever is nearest.
            for (var look = 0; look < 3 && best == float.MaxValue; look++)
                foreach (var t in look < 2 ? line : on.Around(place, Near))
                {
                    int a = tri[t], b = tri[t + 1], c = tri[t + 2]; var faces = (on.Out[a] + on.Out[b] + on.Out[c]).Unit; if (P3.Dot(faces, way) <= 0 || (drawn != null && !drawn(t)) || (look == 0 && mine != null && !mine(t))) continue;
                    P3 there; float off;
                    if (look == 2) { there = Nearest(place, on.At[a], on.At[b], on.At[c]); off = (there - place).Length; if (off > Near) continue; }
                    else { if (!Meets(from, -way, on.At[a], on.At[b], on.At[c], out var far) || far > Outside + Near) continue; there = from - way * far; off = look == 0 ? far : Math.Abs(far - Outside); }
                    if (off < best) { best = off; middle = there; facing = faces; }
                }
            return best == float.MaxValue ? null : Around(on, middle, facing, radius, more, drawn);
        }

        // The same around a middle that is known already: once the hole is there, a line would go through it.
        public static SpotShape Around(SpotMap on, P3 middle, P3 facing, float radius, float more = 0, Func<int, bool> drawn = null)
        {
            var right = P3.Cross(facing, Math.Abs(facing.X) < 0.9f ? P3.Right : P3.Up).Unit; var tri = on.Tri;
            var spot = new SpotShape { Middle = middle, Facing = facing, mRight = right, mUp = P3.Cross(right, facing), mWide = 2 * radius };
            foreach (var t in on.Around(middle, radius + more))
            {
                int a = tri[t], b = tri[t + 1], c = tri[t + 2];
                if (P3.Dot((on.Out[a] + on.Out[b] + on.Out[c]).Unit, facing) < Aside || (Nearest(middle, on.At[a], on.At[b], on.At[c]) - middle).Length >= radius + more || (drawn != null && !drawn(t))) continue;
                spot.Keep.Add(t);
            }
            return spot;
        }

        // Where a place is in a round picture. The middle is at 0.5, 0.5, and the edge of the spot is 0.5 away from that. As far out as it is away, also around a bend: seen flat, the glow would be drawn out over the side of an arm.
        public void InPicture(P3 place, out float x, out float y)
        {
            var off = place - Middle; var flat = off.Across(Facing); var far = off.Length / mWide; var to = flat.Length < 1e-5f ? mRight : flat.Unit;
            x = 0.5f + P3.Dot(to, mRight) * far; y = 0.5f + P3.Dot(to, mUp) * far;
        }

        // How far along a line, one metre long, a triangle is.
        static bool Meets(P3 from, P3 way, P3 a, P3 b, P3 c, out float far)
        {
            far = 0; P3 ab = b - a, ac = c - a, p = P3.Cross(way, ac); var det = P3.Dot(ab, p); if (Math.Abs(det) < 1e-12f) return false;
            var s = from - a; var u = P3.Dot(s, p) / det; if (u < 0 || u > 1) return false;
            var q = P3.Cross(s, ab); var v = P3.Dot(way, q) / det; if (v < 0 || u + v > 1) return false;
            far = P3.Dot(ac, q) / det; return far >= 0;
        }

        // The point of a triangle that is nearest to p.
        static P3 Nearest(P3 p, P3 a, P3 b, P3 c)
        {
            P3 ab = b - a, ac = c - a, normal = P3.Cross(ab, ac); var size = P3.Dot(normal, normal);
            if (size > 1e-18f)
            {
                var ap = p - a; float v = P3.Dot(P3.Cross(ap, ac), normal) / size, w = P3.Dot(P3.Cross(ab, ap), normal) / size;
                if (v >= 0 && w >= 0 && v + w <= 1) return a + ab * v + ac * w;
            }
            P3 best = OnLine(p, a, b), other = OnLine(p, b, c); if ((other - p).Length < (best - p).Length) best = other;
            other = OnLine(p, c, a); return (other - p).Length < (best - p).Length ? other : best;
        }

        static P3 OnLine(P3 p, P3 a, P3 b) { var ab = b - a; var size = P3.Dot(ab, ab); return size < 1e-18f ? a : a + ab * Math.Max(0, Math.Min(1, P3.Dot(p - a, ab) / size)); }
    }

    // What a hot spot looks like. heat: 0 to 1.
    public static class Glow
    {
        // Metal that is heated: a red that can hardly be seen, then orange, then almost white. The sum of it grows faster than the heat, as the eye would see nothing of the last part otherwise.
        public static void Color(float heat, out float red, out float green, out float blue)
        {
            heat = Clean(heat); red = heat * heat; green = red * (0.05f + 0.3f * heat); blue = red * 0.08f * heat * heat;
        }

        // How wide it is, next to the whole spot: it spreads.
        public static float Size(float heat) => 0.45f + 0.55f * Clean(heat);

        // One point of the round picture. off: how far from the middle, with 1 at the edge. The middle is hotter, so it is less red.
        public static void Picture(float off, out float red, out float green, out float blue)
        {
            var left = Math.Max(0, 1 - Clean(off)); red = left * left * (3 - 2 * left); green = red * (0.4f + 0.6f * red); blue = red * red * red;
        }

        static float Clean(float share) => share > 0 ? Math.Min(1, share) : 0;   // also what isn't a number
    }
}
