// Which part of a suit's helmet is its glass, and whether a beam goes through that. A hole there breaks the visor, and one beside it doesn't.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public static class Visor
    {
        const float Large = 0.15f;       // metres: a loose piece of the helmet that is smaller is no visor
        const float Reach = 1.2f;        // metres: a claim begins half a metre before the suit, and the beam leaves the helmet again after another third

        // The loose piece of the helmet that stands out furthest in front, of those that are as large as a face. -1: this suit has nothing like that.
        public static int PieceOf(BodyShape suit)
        {
            var least = new Dictionary<int, P3>(); var most = new Dictionary<int, P3>();
            foreach (var part in suit.Parts)
            {
                if (part.Kind != SuitPart.Helmet) continue;
                for (var t = part.First; t < part.First + part.Count; t++)
                {
                    var i = suit.Tri[t]; var p = suit.At[i]; var piece = suit.Piece[i];
                    if (!least.TryGetValue(piece, out var a)) { least[piece] = most[piece] = p; continue; }
                    var b = most[piece];
                    least[piece] = new P3(Math.Min(a.X, p.X), Math.Min(a.Y, p.Y), Math.Min(a.Z, p.Z)); most[piece] = new P3(Math.Max(b.X, p.X), Math.Max(b.Y, p.Y), Math.Max(b.Z, p.Z));
                }
            }
            var best = -1;
            foreach (var one in most) if (one.Value.X - least[one.Key].X >= Large && one.Value.Y - least[one.Key].Y >= Large && (best < 0 || one.Value.Z > most[best].Z)) best = one.Key;
            return best;
        }

        // On the way in or on the way out. from, way: on the suit as it was made, standing.
        public static bool Hit(BodyShape suit, P3 from, P3 way)
        {
            var glass = PieceOf(suit); way = way.Unit; if (glass < 0 || way.Length < 0.5f) return false;
            foreach (var part in suit.Parts)
            {
                if (part.Kind != SuitPart.Helmet) continue;
                for (var t = part.First; t < part.First + part.Count; t += 3)
                    if (suit.Piece[suit.Tri[t]] == glass && Meets(from, way, suit.At[suit.Tri[t]], suit.At[suit.Tri[t + 1]], suit.At[suit.Tri[t + 2]])) return true;
            }
            return false;
        }

        static bool Meets(P3 from, P3 way, P3 a, P3 b, P3 c)
        {
            P3 one = b - a, two = c - a, side = P3.Cross(way, two); var flat = P3.Dot(one, side); if (Math.Abs(flat) < 1e-9f) return false;
            var to = from - a; var u = P3.Dot(to, side) / flat; if (u < 0 || u > 1) return false;
            var up = P3.Cross(to, one); var v = P3.Dot(way, up) / flat; if (v < 0 || u + v > 1) return false;
            var far = P3.Dot(two, up) / flat; return far >= 0 && far <= Reach;
        }
    }
}
