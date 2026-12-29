// Spike, not shipped: our own compact animation clip and its player. Plain C# 5, no Unity calls.
// A clip holds, for every bone and frame, how far it has turned from the T-pose compared with its parent, in the body's own axes
// (x right, y up, z forward), so it doesn't matter which way the bones' own axes point in the tool or in the game.
using System;
using System.IO;
using System.Text;

namespace ShipCoop
{
    public struct Q4
    {
        public float X, Y, Z, W;
        public Q4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public static readonly Q4 None = new Q4(0, 0, 0, 1);
        public static Q4 operator *(Q4 a, Q4 b) { return new Q4(a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X, a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z); }
        public Q4 Back { get { return new Q4(-X, -Y, -Z, W); } }
        public static P3 operator *(Q4 q, P3 v) { var u = new P3(q.X, q.Y, q.Z); var t = P3.Cross(u, v) * 2; return v + t * q.W + P3.Cross(u, t); }
        // The short way round, straight and then evened out: fine between frames 1/30 s apart, and for fading one clip into another.
        public static Q4 Mix(Q4 a, Q4 b, float t)
        {
            var s = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W < 0 ? -t : t; var r = new Q4(a.X * (1 - t) + b.X * s, a.Y * (1 - t) + b.Y * s, a.Z * (1 - t) + b.Z * s, a.W * (1 - t) + b.W * s);
            var l = 1 / (float)Math.Sqrt(r.X * r.X + r.Y * r.Y + r.Z * r.Z + r.W * r.W); return new Q4(r.X * l, r.Y * l, r.Z * l, r.W * l);
        }
    }

    public sealed class Clip
    {
        public string[] Bones; public int Frames, Rate; public bool Loops;
        Q4[] mTurn; P3[] mMove;   // the turns, bone after bone in every frame; how far the pelvis has moved

        public float Seconds { get { return (Loops ? Frames : Frames - 1) / (float)Rate; } }

        public static Clip Read(byte[] file)
        {
            var r = new BinaryReader(new MemoryStream(file)); if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "SCAN" || r.ReadByte() != 1) throw new InvalidDataException("not a clip this version can play");
            var c = new Clip { Rate = r.ReadByte(), Loops = r.ReadByte() != 0, Frames = r.ReadUInt16() }; c.Bones = new string[r.ReadByte()];
            for (var i = 0; i < c.Bones.Length; i++) c.Bones[i] = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
            c.mTurn = new Q4[c.Frames * c.Bones.Length]; c.mMove = new P3[c.Frames];
            for (var f = 0; f < c.Frames; f++)
            {
                c.mMove[f] = new P3(r.ReadInt16() * 0.0002f, r.ReadInt16() * 0.0002f, r.ReadInt16() * 0.0002f);
                for (var b = 0; b < c.Bones.Length; b++) c.mTurn[f * c.Bones.Length + b] = Turn(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16());
            }
            return c;
        }

        // Three numbers of 15 bits; the fourth and largest follows from them. Its place is in the two spare bits. Error under 0.01 degrees.
        static Q4 Turn(ushort a, ushort b, ushort c)
        {
            const float Most = 0.70710678f; float x = (a & 0x7FFF) / 32767f * 2 * Most - Most, y = (b & 0x7FFF) / 32767f * 2 * Most - Most, z = (c & 0x7FFF) / 32767f * 2 * Most - Most, w = (float)Math.Sqrt(Math.Max(0, 1 - x * x - y * y - z * z));
            switch (a >> 15 << 1 | b >> 15) { case 0: return new Q4(w, x, y, z); case 1: return new Q4(x, w, y, z); case 2: return new Q4(x, y, w, z); default: return new Q4(x, y, z, w); }
        }

        public void At(float seconds, Q4[] turns, out P3 move)
        {
            var at = seconds * Rate; if (Loops) at -= Frames * (float)Math.Floor(at / Frames); else at = Math.Max(0, Math.Min(Frames - 1, at));
            int a = Math.Min((int)at, Frames - 1), b = Loops ? (a + 1) % Frames : Math.Min(a + 1, Frames - 1), n = Bones.Length; var t = at - a;
            move = mMove[a] + (mMove[b] - mMove[a]) * t;
            for (var i = 0; i < n; i++) turns[i] = Q4.Mix(mTurn[a * n + i], mTurn[b * n + i], t);
        }
    }
}
