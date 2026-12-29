// Places and turns for the player's body. Unity's own types would do, but the offline tests have no Unity.
// Same meaning as in Unity: x right, y up, z forward, metres; a turn (x, y, z, w) here is the same turn there.
using System;

namespace ShipCoop
{
    public struct P3
    {
        public float X, Y, Z;
        public P3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static readonly P3 Right = new P3(1, 0, 0), Up = new P3(0, 1, 0), Ahead = new P3(0, 0, 1);

        public static P3 operator +(P3 a, P3 b) { return new P3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static P3 operator -(P3 a, P3 b) { return new P3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static P3 operator -(P3 a) { return new P3(-a.X, -a.Y, -a.Z); }
        public static P3 operator *(P3 a, float s) { return new P3(a.X * s, a.Y * s, a.Z * s); }
        public static float Dot(P3 a, P3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static P3 Cross(P3 a, P3 b) { return new P3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public static P3 Mix(P3 a, P3 b, float t) { return a + (b - a) * t; }

        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);

        // One metre long, or nothing at all when there is no direction to keep.
        public P3 Unit { get { var l = Length; return l > 1e-9f ? this * (1 / l) : new P3(); } }

        // What is left of it without the part along a direction one metre long.
        public P3 Across(P3 along) { return this - along * Dot(this, along); }

        public P3 AtMost(float length) { var l = Length; return l > length ? this * (length / l) : this; }

        public override string ToString() { return "(" + X.ToString("F3") + ", " + Y.ToString("F3") + ", " + Z.ToString("F3") + ")"; }
    }

    public struct Q4
    {
        public const float Degrees = 57.29578f;   // in a radian

        public float X, Y, Z, W;
        public Q4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }

        public static readonly Q4 None = new Q4(0, 0, 0, 1);

        // First b, then a, as with Unity's.
        public static Q4 operator *(Q4 a, Q4 b)
        {
            return new Q4(a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                          a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
        }

        public static P3 operator *(Q4 q, P3 v)
        {
            float x = 2 * (q.Y * v.Z - q.Z * v.Y), y = 2 * (q.Z * v.X - q.X * v.Z), z = 2 * (q.X * v.Y - q.Y * v.X);
            return new P3(v.X + q.W * x + q.Y * z - q.Z * y, v.Y + q.W * y + q.Z * x - q.X * z, v.Z + q.W * z + q.X * y - q.Y * x);
        }

        public Q4 Back => new Q4(-X, -Y, -Z, W);

        public Q4 Unit
        {
            get
            {
                var l = (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
                return l > 1e-9f ? new Q4(X / l, Y / l, Z / l, W / l) : None;
            }
        }

        // About a direction one metre long.
        public static Q4 About(P3 axis, float degrees)
        {
            var half = degrees / Degrees / 2; var s = (float)Math.Sin(half);
            return new Q4(axis.X * s, axis.Y * s, axis.Z * s, (float)Math.Cos(half));
        }

        // The shortest turn that makes one direction point like the other.
        public static Q4 Between(P3 from, P3 to)
        {
            from = from.Unit; to = to.Unit;
            var d = P3.Dot(from, to);
            if (d < -0.99999f)   // the opposite way: any axis across it is as short as any other
                return About(P3.Cross(from, Math.Abs(from.X) < 0.9f ? P3.Right : P3.Up).Unit, 180);
            var c = P3.Cross(from, to);
            return new Q4(c.X, c.Y, c.Z, 1 + d).Unit;
        }

        // How far it turns, the short way round, 0 to 180.
        public float Angle => 2 * (float)Math.Atan2(Math.Sqrt(X * X + Y * Y + Z * Z), Math.Abs(W)) * Degrees;

        // A part of this turn: 0.5 is half of it about the same axis, the short way round.
        public Q4 Part(float much)
        {
            var s = (float)Math.Sqrt(X * X + Y * Y + Z * Z);
            if (s < 1e-7f) return None;
            var half = (float)Math.Atan2(s, Math.Abs(W)) * much; var k = (float)Math.Sin(half) / s * (W < 0 ? -1 : 1);
            return new Q4(X * k, Y * k, Z * k, (float)Math.Cos(half));
        }

        public Q4 AtMost(float degrees) { var a = Angle; return a > degrees ? Part(degrees / a) : this; }

        // The part of it that turns about this direction, in degrees from -180 to 180. What is left over tips the direction itself.
        public float AngleAbout(P3 axis)
        {
            var s = X * axis.X + Y * axis.Y + Z * axis.Z;
            if (Math.Abs(s) < 1e-9f && Math.Abs(W) < 1e-9f) return 0;
            var a = 2 * (float)Math.Atan2(s, W) * Degrees;
            return a > 180 ? a - 360 : a < -180 ? a + 360 : a;
        }

        // From one turn to another, the short way round. Straight, and then evened out: exact at both ends, and close enough between.
        public static Q4 Mix(Q4 a, Q4 b, float t)
        {
            var s = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W < 0 ? -t : t;
            return new Q4(a.X * (1 - t) + b.X * s, a.Y * (1 - t) + b.Y * s, a.Z * (1 - t) + b.Z * s, a.W * (1 - t) + b.W * s).Unit;
        }

        // The same while both of them move. way: how far it was to go the last time, and nothing at first. Two turns that are about half a turn apart have two ways round, equally
        // long; without this it would go one way in one frame and the other way in the next.
        public static Q4 Mix(Q4 a, Q4 b, float t, ref Q4 way)
        {
            var goes = a.Back * b; var same = goes.X * way.X + goes.Y * way.Y + goes.Z * way.Z + goes.W * way.W;
            if (same < 0 || (same == 0 && goes.W < 0)) goes = new Q4(-goes.X, -goes.Y, -goes.Z, -goes.W);
            way = goes;
            // Evenly, as straight across would be a quarter faster in the middle of half a turn.
            var s = (float)Math.Sqrt(goes.X * goes.X + goes.Y * goes.Y + goes.Z * goes.Z); if (s < 1e-6f) return a;
            var half = (float)Math.Atan2(s, goes.W) * t; var k = (float)Math.Sin(half) / s; return (a * new Q4(goes.X * k, goes.Y * k, goes.Z * k, (float)Math.Cos(half))).Unit;
        }

        public static float Apart(Q4 a, Q4 b) { return (a.Back * b).Angle; }

        public override string ToString() { return "(" + X.ToString("F4") + ", " + Y.ToString("F4") + ", " + Z.ToString("F4") + ", " + W.ToString("F4") + ")"; }
    }
}
