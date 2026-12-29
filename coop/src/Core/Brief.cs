// Where something is and how it goes on, in 24 bytes, as it travels (Travel). No game code here.
using System;

namespace ShipCoop
{
    public struct Brief
    {
        public const int Size = 24, Numbered = 26;         // bytes, and with a number in front (N5's drafts)
        const double Place = 0.002, PlaceFar = 0.016;      // metres for each step: up to 2 km from the bay's middle, and up to 16 km
        const double Tempo = 0.004, Spins = 0.001;         // m/s and rad/s for each step, up to 8.2 and 2.0. Four times as much each time that isn't enough, up to 524 and 131
        const int Most21 = (1 << 20) - 1, Most12 = 2047;
        const double Half = 0.70710678118654752;

        public const double BlurTurn = 0.00021;            // radians that rounding can turn it by: at most 0.000202, and a little on top, so that what trembles by less than that doesn't go to and fro between two steps

        public Vec At; public Rot Turn; public Vec Speed, Spin;   // of the middle
        public bool Coasts;

        public static Brief Of(Stance s) { return new Brief { At = s.At, Turn = s.Turn, Speed = s.Speed, Spin = s.Spin, Coasts = s.Coasts }; }

        // As the others will read it.
        public static Stance Rounded(Stance s, byte[] scratch) { var b = Of(s).Write(scratch, 0); s.At = b.At; s.Turn = b.Turn; s.Speed = b.Speed; s.Spin = b.Spin; return s; }

        // Metres that rounding can put the part off by that the group is named after. On a long hull a tiny turn is centimetres at the far end.
        public static double Blur(Vec at, Vec middle) { return (Math.Max(Math.Abs(at.X), Math.Max(Math.Abs(at.Y), Math.Abs(at.Z))) < Most21 * Place ? Place : PlaceFar) + middle.Size() * BlurTurn; }

        // Writes it, and gives back what the others will read. That is what this PC has to compare with from now on, or the rounding adds up unseen.
        public Brief Write(byte[] to, int at)
        {
            var most = Math.Max(Math.Abs(At.X), Math.Max(Math.Abs(At.Y), Math.Abs(At.Z)));
            var far = !(most < Most21 * Place); var step = far ? PlaceFar : Place;
            ulong place = Bits(At.X, step, Most21) | Bits(At.Y, step, Most21) << 21 | Bits(At.Z, step, Most21) << 42 | (far ? 1ul << 63 : 0);
            // Rounded twice: when two of the four numbers are nearly the same, the first time can change which of them is the largest, and a part
            // that goes from one PC to the next would turn to and fro by a step.
            Put(to, at, place, 8); Put(to, at + 8, Quarter(Quarter(Quarter(Turn))) | (Coasts ? 1ul << 47 : 0), 6);
            Put(to, at + 14, Triple(Speed, Tempo), 5); Put(to, at + 19, Triple(Spin, Spins), 5);
            return Read(to, at);
        }

        // Nothing in here can be out of bounds: every number that fits in the bits is a place, a turn or a speed.
        public static Brief Read(byte[] from, int at)
        {
            ulong place = Get(from, at, 8), turn = Get(from, at + 8, 6);
            var step = (place >> 63) != 0 ? PlaceFar : Place;
            return new Brief
            {
                At = new Vec((float)Value(place, step, Most21), (float)Value(place >> 21, step, Most21), (float)Value(place >> 42, step, Most21)),
                Turn = Quarter(turn), Coasts = (turn >> 47) != 0, Speed = Triple(Get(from, at + 14, 5), Tempo), Spin = Triple(Get(from, at + 19, 5), Spins)
            };
        }

        // ---- A number from -most to most in as many bits as that takes. No number (NaN) becomes 0

        static ulong Bits(double value, double step, int most) { var n = value / step; return (ulong)((double.IsNaN(n) ? 0 : (long)Math.Round(Math.Max(-most, Math.Min(most, n)))) + most + 1); }
        static double Value(ulong bits, double step, int most) { return ((long)(bits & (ulong)(2 * most + 1)) - most - 1) * step; }

        // Three numbers of 12 bits, and two bits for how large their steps are.
        static ulong Triple(Vec v, double step)
        {
            var most = Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z))); var scale = 0;
            while (scale < 3 && most > Most12 * step) { step *= 4; scale++; }
            return Bits(v.X, step, Most12) | Bits(v.Y, step, Most12) << 12 | Bits(v.Z, step, Most12) << 24 | (ulong)scale << 36;
        }

        static Vec Triple(ulong bits, double step)
        {
            for (var scale = (int)(bits >> 36) & 3; scale > 0; scale--) step *= 4;
            return new Vec((float)Value(bits, step, Most12), (float)Value(bits >> 12, step, Most12), (float)Value(bits >> 24, step, Most12));
        }

        // A turn has four numbers whose squares add up to 1. The largest is left out: two bits say which. The others are never more than 0.71.
        internal static ulong Quarter(Rot turn)
        {
            var r = turn.Unit(); double x = Math.Abs(r.X), y = Math.Abs(r.Y), z = Math.Abs(r.Z), w = Math.Abs(r.W);
            var which = x > y && x > z && x > w ? 0 : y > z && y > w ? 1 : z > w ? 2 : 3;
            var sign = Pick(r, which) < 0 ? -1 : 1; ulong bits = 0; var at = 0;
            for (var i = 0; i < 4; i++) if (i != which) { bits |= (ulong)Math.Round(Math.Max(0, Math.Min(1, Pick(r, i) * sign / Half / 2 + 0.5)) * 32766) << at; at += 15; }   // an even number of steps, so that 0 is one of them
            return bits | (ulong)which << 45;
        }

        internal static Rot Quarter(ulong bits)
        {
            var which = (int)(bits >> 45) & 3; double sum = 0, a = 0, b = 0, c = 0;
            for (var i = 0; i < 3; i++) { var v = ((double)(bits >> (15 * i) & 32767) / 32766 - 0.5) * 2 * Half; sum += v * v; if (i == 0) a = v; else if (i == 1) b = v; else c = v; }
            var most = Math.Sqrt(Math.Max(0, 1 - sum));
            return (which == 0 ? new Rot(most, a, b, c) : which == 1 ? new Rot(a, most, b, c) : which == 2 ? new Rot(a, b, most, c) : new Rot(a, b, c, most)).Unit();
        }

        static double Pick(Rot r, int i) { return i == 0 ? r.X : i == 1 ? r.Y : i == 2 ? r.Z : r.W; }

        public static void Put(byte[] to, int at, ulong value, int bytes) { for (var i = 0; i < bytes; i++) to[at + i] = (byte)(value >> (8 * i)); }
        public static ulong Get(byte[] from, int at, int bytes) { ulong value = 0; for (var i = 0; i < bytes; i++) value |= (ulong)from[at + i] << (8 * i); return value; }
    }
}
