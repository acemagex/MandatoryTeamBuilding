// What the host's game tells the others about cold and radiation (Msg.Cold). No game code here, so it can be tested on its own.
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public enum Element : byte { None, Fire, Cold, Current, Unknown }   // what a leak or a cloud is doing: a cloud can burn or be frozen

    // A part that has lost strength: what is left, from 0 to 1. At set points the game lets a part spray, leak or radiate.
    public struct WeakPart { public ulong Part; public float Left; }

    // A leak, measured from the part itself.
    public struct Leak { public ulong Part; public Vec At, Way; public Element State; }

    // A radioactive cloud. It stays where it came out, also when the part it came from moves on or is gone.
    public sealed class Cloud
    {
        public const int Figures = 16;
        public int Number;   // the host's own count, so that everyone means the same one
        public Vec At;
        public Element State;
        public bool Grows;
        public float Grown, Left;   // how much it has grown, and the seconds until it is gone; below 0: it stays
        public int[] Look = new int[4], Harm = new int[4];   // the game's numbers for how it looks and how it hurts
        public float[] Sizes = new float[Figures];   // how fast it grows, how big it gets, then size and damage, as in the game

        public void Write(BinaryWriter w)
        {
            w.Write(Number); At.Write(w); w.Write((byte)State); w.Write(Grows); w.Write(Grown); w.Write(Left);
            foreach (var n in Look) w.Write(n);
            foreach (var n in Harm) w.Write(n);
            foreach (var s in Sizes) w.Write(s);
        }

        public static Cloud Read(BinaryReader r)
        {
            var it = new Cloud { Number = r.ReadInt32(), At = Vec.Read(r), State = ColdNow.State(r), Grows = r.ReadBoolean(), Grown = ColdNow.Figure(r), Left = ColdNow.Figure(r) };
            for (var i = 0; i < 4; i++) it.Look[i] = r.ReadInt32();
            for (var i = 0; i < 4; i++) it.Harm[i] = r.ReadInt32();
            for (var i = 0; i < it.Sizes.Length; i++) it.Sizes[i] = ColdNow.Figure(r);
            return it;
        }
    }

    // From the host: everything there is, each time something changes. All of it may be empty.
    public sealed class ColdNow
    {
        public const int Max = 2000, MaxClouds = 100;
        public int Visit;
        public ulong[] Frozen = new ulong[0], Chills = new ulong[0];   // Chills: parts that give off cold themselves, such as a coolant pipe that is about to burst
        public WeakPart[] Weak = new WeakPart[0];
        public Leak[] Leaks = new Leak[0];
        public Cloud[] Clouds = new Cloud[0];

        internal static Element State(BinaryReader r) { var state = (Element)r.ReadByte(); if (state >= Element.Unknown) throw new InvalidDataException("Bad state"); return state; }
        internal static float Figure(BinaryReader r) { var f = r.ReadSingle(); if (float.IsNaN(f) || float.IsInfinity(f)) throw new InvalidDataException("Bad number"); return f; }
        static int Count(BinaryReader r, int most) { var n = r.ReadUInt16(); if (n > most) throw new InvalidDataException("Too much cold"); return n; }

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit);
                w.Write((ushort)Frozen.Length); foreach (var n in Frozen) w.Write(n);
                w.Write((ushort)Chills.Length); foreach (var n in Chills) w.Write(n);
                w.Write((ushort)Weak.Length); foreach (var p in Weak) { w.Write(p.Part); w.Write(p.Left); }
                w.Write((ushort)Leaks.Length); foreach (var l in Leaks) { w.Write(l.Part); l.At.Write(w); l.Way.Write(w); w.Write((byte)l.State); }
                w.Write((ushort)Clouds.Length); foreach (var c in Clouds) c.Write(w);
            });
        }

        public static ColdNow From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var it = new ColdNow { Visit = r.ReadInt32() };
                it.Frozen = new ulong[Count(r, Max)];
                for (var i = 0; i < it.Frozen.Length; i++) it.Frozen[i] = r.ReadUInt64();
                it.Chills = new ulong[Count(r, Max)];
                for (var i = 0; i < it.Chills.Length; i++) it.Chills[i] = r.ReadUInt64();
                it.Weak = new WeakPart[Count(r, Max)];
                for (var i = 0; i < it.Weak.Length; i++)
                {
                    it.Weak[i] = new WeakPart { Part = r.ReadUInt64(), Left = Figure(r) };
                    if (!(it.Weak[i].Left >= 0 && it.Weak[i].Left <= 1)) throw new InvalidDataException("Bad strength");
                }
                it.Leaks = new Leak[Count(r, Max)];
                for (var i = 0; i < it.Leaks.Length; i++) it.Leaks[i] = new Leak { Part = r.ReadUInt64(), At = Vec.Read(r), Way = Vec.Read(r), State = State(r) };
                it.Clouds = new Cloud[Count(r, MaxClouds)];
                for (var i = 0; i < it.Clouds.Length; i++) it.Clouds[i] = Cloud.Read(r);
                if (it.Clouds.Select(c => c.Number).Distinct().Count() != it.Clouds.Length) throw new InvalidDataException("The same cloud twice");
                return it;
            });
        }

        // Whether there is anything new to tell. How far a cloud has grown and how long it stays go on by themselves on every PC.
        public bool Same(ColdNow other)
        {
            return other != null && Visit == other.Visit && Frozen.SequenceEqual(other.Frozen) && Chills.SequenceEqual(other.Chills) && Weak.SequenceEqual(other.Weak) && Leaks.SequenceEqual(other.Leaks)
                && Clouds.Length == other.Clouds.Length && Clouds.Zip(other.Clouds, (a, b) => a.Number == b.Number && a.State == b.State).All(ok => ok);
        }
    }
}
