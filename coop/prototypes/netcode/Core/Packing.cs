// DRAFT for N5, compiled, its offline tests pass, never run in the game. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// Goes into src\Core\. No game code here, and no clock. Takes the place of N2's Travel and Posed.ToBytes.
//
// The two messages that are made of short records (src\Core\Brief.cs): Motion, 25 times a second, may get lost; Tags, which
// has to arrive and says what the numbers in Motion stand for.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace ShipCoop
{
    // What a number in Motion stands for, and how that group was at that moment. A group gets another number whenever anything in
    // here changes: other parts, another owner. So a record never needs to say for which of them it is.
    public struct Tag
    {
        public const int Size = 35 + Brief.Size;           // 59 bytes
        public const byte Done = 1;                        // from a joining player: it is the host's from here on
        public const byte Bent = 2, Calm = 4;              // N6: it is a piece of a body, and Bends is in here; it has been left alone for a while, so its drag is Limbs.LateDrag

        public ushort Number;                              // counts up for each player whose groups these are. Never 0
        public ulong Group;
        public int Parts, Shape, Turn;                     // Parts 0: it is gone. Shape: the last change to the ship that is in it. Turn: N4's, filled in by the host
        public Vec Middle;                                 // where its middle is, seen from the part that it is named after
        public byte Flags;
        public Brief Now;
        public uint[] Bends;                               // N6: with Bent, how each limb of Parts is turned against the one above it, by the numbers of the limbs. Only those are sent, 4 bytes each, without the uppermost

        public Stance Stance(Brief now, double time, int by)
        {
            return new Stance { Time = time, At = now.At, Turn = now.Turn, Speed = now.Speed, Spin = now.Spin, Coasts = now.Coasts, Middle = Middle, Shape = Shape, Drag = (Flags & Calm) != 0 ? Limbs.LateDrag : ShipCoop.Stance.PartDrag, By = (byte)by };
        }
    }

    public sealed class Tags
    {
        public const int Most = 200;

        public int Visit;
        public double Time;
        public byte By;
        public Tag[] Groups = new Tag[0];

        public byte[] ToBytes()
        {
            var state = new byte[Brief.Size];
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write(Time); w.Write(By); w.Write((byte)Groups.Length);
                foreach (var g in Groups) { w.Write(g.Number); w.Write(g.Group); w.Write(g.Parts); w.Write(g.Shape); w.Write(g.Turn); g.Middle.Write(w); w.Write(g.Flags); g.Now.Write(state, 0); w.Write(state);
                    if ((g.Flags & Tag.Bent) != 0) for (var i = Limbs.First(g.Parts) + 1; i < Limbs.Count; i++) if (Limbs.Has(g.Parts, i)) w.Write(g.Bends[i]); }
            });
        }

        public static Tags From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var said = new Tags { Visit = r.ReadInt32(), Time = r.ReadDouble(), By = r.ReadByte() }; var count = r.ReadByte();
                if (double.IsNaN(said.Time) || double.IsInfinity(said.Time) || said.By >= Session.MaxPlayers || count > Most) throw new InvalidDataException("Bad groups");
                said.Groups = new Tag[count];
                for (var i = 0; i < count; i++)
                {
                    var g = new Tag { Number = r.ReadUInt16(), Group = r.ReadUInt64(), Parts = r.ReadInt32(), Shape = r.ReadInt32(), Turn = r.ReadInt32(), Middle = Vec.Read(r), Flags = r.ReadByte() };
                    var state = r.ReadBytes(Brief.Size);
                    if (g.Number == 0 || g.Parts < 0 || g.Shape < 0 || state.Length < Brief.Size) throw new InvalidDataException("Bad group");
                    g.Now = Brief.Read(state, 0);
                    if ((g.Flags & Tag.Bent) != 0)
                    {
                        if (g.Parts == 0 || g.Parts > Limbs.All || !Limbs.Is(g.Group) || Limbs.First(g.Parts) != Limbs.Limb(g.Group)) throw new InvalidDataException("Bad body");
                        g.Bends = new uint[Limbs.Count];
                        for (var limb = Limbs.First(g.Parts) + 1; limb < Limbs.Count; limb++) if (Limbs.Has(g.Parts, limb)) g.Bends[limb] = r.ReadUInt32();
                    }
                    said.Groups[i] = g;
                }
                return said;
            });
        }
    }

    // On the receiving side: what each player's numbers stand for.
    public sealed class Known
    {
        const int MostLater = 128;

        struct Early { public int By; public ushort Number; public double Time; public Brief Now; }

        readonly Dictionary<ushort, Tag>[] mTags = new Dictionary<ushort, Tag>[Session.MaxPlayers];
        readonly Dictionary<ulong, ushort>[] mNumbers = new Dictionary<ulong, ushort>[Session.MaxPlayers];
        readonly List<Early> mLater = new List<Early>();
        public int Unknown;                                // for the log

        public Known() { for (var i = 0; i < mTags.Length; i++) { mTags[i] = new Dictionary<ushort, Tag>(); mNumbers[i] = new Dictionary<ulong, ushort>(); } }

        // before: records with this number that got here first, for the caller to use after the tag's own state.
        public void Is(int by, Tag tag, List<KeyValuePair<double, Brief>> before)
        {
            ushort had; Tag old;
            if (mNumbers[by].TryGetValue(tag.Group, out had) && had != tag.Number) mTags[by].Remove(had);
            if (mTags[by].TryGetValue(tag.Number, out old) && old.Group != tag.Group) mNumbers[by].Remove(old.Group);   // the numbers went round once
            if (tag.Parts == 0) { mTags[by].Remove(tag.Number); mNumbers[by].Remove(tag.Group); }
            else { mTags[by][tag.Number] = tag; mNumbers[by][tag.Group] = tag.Number; }
            for (var i = 0; i < mLater.Count;)
            {
                if (mLater[i].By != by || mLater[i].Number != tag.Number) { i++; continue; }
                before.Add(new KeyValuePair<double, Brief>(mLater[i].Time, mLater[i].Now)); mLater.RemoveAt(i);
            }
        }

        public bool Find(int by, ushort number, out Tag tag) { return mTags[by].TryGetValue(number, out tag); }

        // Its tag isn't here yet. It will be: that has to arrive.
        public void Later(int by, ushort number, double time, Brief now)
        {
            Unknown++;
            if (mLater.Count == MostLater) mLater.RemoveAt(0);
            mLater.Add(new Early { By = by, Number = number, Time = time, Now = now });
        }

        // Hosting, for somebody who joins: the guests' tags. Their states are filled in by the caller, as they are now.
        public IEnumerable<Tag> All(int by) { return mTags[by].Values; }
        public void Left(int by) { mTags[by].Clear(); mNumbers[by].Clear(); mLater.RemoveAll(e => e.By == by); }
        public void Clear() { for (var by = 0; by < mTags.Length; by++) Left(by); }
    }

    // One packet: a player, and the groups that their PC moves. 25 times a second. The host passes on those of joining players as
    // they are.
    public static class Motion
    {
        public const int Room = 1180, Header = 10;         // bytes. With what goes around it this fits in one packet everywhere
        public const byte Player = 1, Whole = 2;           // flags: the player is in it; it is the last one about this moment, and nothing had to wait
        const double Tick = 0.0001;                        // seconds, as in Happened

        public struct Head { public byte Flags, By, Nth, Visit; public double Time; public ushort Number; public bool HasPlayer { get { return (Flags & Player) != 0; } } public bool IsWhole { get { return (Flags & Whole) != 0; } } }

        // The number of the ship in one byte. 0: that player isn't in a ship. When that changes to the host's own ship, the host tells them of every group (Speaker.Clear).
        public static byte Short(int visit) { return (byte)(visit <= 0 ? 0 : (visit - 1) % 255 + 1); }

        public static double Round(double time) { return Ticks(time) * Tick; }   // as the others will read it
        static uint Ticks(double time) { return (uint)Math.Max(0, Math.Min(uint.MaxValue, Math.Round(time / Tick))); }

        public static int Begin(byte[] to, Head head)
        {
            to[0] = (byte)(head.Flags | head.By << 2 | head.Nth << 4); to[1] = head.Visit; Brief.Put(to, 2, Ticks(head.Time), 4); Brief.Put(to, 6, head.Number, 2);
            to[8] = to[9] = 0;                             // how long the player's part is (PlayerIs), and how many bodies' bends come behind it (N6)
            return Header;
        }

        public static void PlayerIs(byte[] packet, int bytes) { packet[8] = (byte)bytes; }   // at most Players.Most, which is 97

        // N6: how a piece of a body is bent: its number, how many limbs, and 4 bytes for each. Returns where the next one goes.
        public static int Bend(byte[] to, int at, ushort number, int limbs, uint[] bends)
        {
            Brief.Put(to, at, number, 2); var many = 0;
            for (var i = Limbs.First(limbs) + 1; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) { Brief.Put(to, at + 3 + 4 * many, bends[i], 4); many++; }
            to[at + 2] = (byte)many; to[9]++;
            return at + 3 + 4 * many;
        }

        // On the way in, packet[9] times, from Header + packet[8] on. limbs: which ones those are is in the number's tag. False: that tag is for others.
        public static bool Bend(byte[] packet, ref int at, int limbs, uint[] bends)
        {
            int many = packet[at + 2], from = at + 3; at = from + 4 * many;
            if (limbs <= 0 || limbs > Limbs.All || Limbs.HowMany(limbs) != many + 1) return false;
            for (var i = Limbs.First(limbs) + 1; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) { bends[i] = (uint)Brief.Get(packet, from, 4); from += 4; }
            return true;
        }

        // records: where the first group starts. The rest of the packet is groups.
        public static Head Read(byte[] packet, out int records)
        {
            if (packet.Length < Header) throw new InvalidDataException("Bad movement");
            var head = new Head { Flags = (byte)(packet[0] & 3), By = (byte)(packet[0] >> 2 & 3), Nth = (byte)(packet[0] >> 4), Visit = packet[1], Time = Brief.Get(packet, 2, 4) * Tick, Number = (ushort)Brief.Get(packet, 6, 2) };
            records = Header + packet[8];
            for (var i = 0; i < packet[9]; i++) { if (records + 3 > packet.Length || packet[records + 2] == 0 || packet[records + 2] >= Limbs.Count) throw new InvalidDataException("Bad movement"); records += 3 + 4 * packet[records + 2]; }
            if (records > packet.Length || (packet.Length - records) % Brief.Numbered != 0 || head.HasPlayer != packet[8] > 0) throw new InvalidDataException("Bad movement");
            return head;
        }

        public static ushort Number(byte[] packet, int at) { return (ushort)Brief.Get(packet, at, 2); }

        // Hosting: a joining player's packet goes on to the others from the network's own thread, at once, so a long frame of the host's
        // game doesn't hold it up. Whatever they wrote as their own player number, it is theirs from here on. Nothing has to be taken
        // out: a number means nothing to the others until the host has passed on its tag, and it only does that for what it accepts.
        // The player in it is read here already, or one that makes no sense would cost the others their connection and not the one who sent it.
        public static void From(byte[] packet, int player) { int at; var head = Read(packet, out at); if (head.HasPlayer) Players.Read(packet, Header, Header + packet[8], head.Visit, head.Time, head.Number); packet[0] = (byte)(packet[0] & ~(3 << 2) | player << 2); }
    }

    // A player in a packet, right behind the header: 31 bytes, 2 more with the splitsaw, 32 more with the stinger burning, 32 more with a grapple out.
    public static class Players
    {
        public const int Most = Brief.Size + 7 + 2 + 32 + 32;

        // p: N2's Posed, with N3's Pose.On and Pose.OnAt and N4's Took. Its Pose.Visit and Pose.Time are the packet's.
        public static int Write(byte[] to, int at, Posed p)
        {
            var from = at; var pose = p.Pose;
            new Brief { At = new Vec(pose.X, pose.Y, pose.Z), Turn = new Rot(pose.Qx, pose.Qy, pose.Qz, pose.Qw), Speed = p.Speed, Spin = p.Spin }.Write(to, at); at += Brief.Size;
            Brief.Put(to, at, (ushort)pose.Push, 2);
            to[at + 2] = (byte)((int)pose.Tool | (int)pose.Beam << 3 | (int)pose.Rope << 5 | (pose.Saw ? 128 : 0)); to[at + 3] = pose.Victim; to[at + 4] = pose.Strain; to[at + 5] = p.Took; to[at + 6] = p.Limp ? (byte)1 : (byte)0; at += 7;   // the last one: bit 0: N6's, knocked out. The others are for the damage work (burning and so on), which gives them their meaning
            if (pose.Saw) { Brief.Put(to, at, (ushort)(short)Math.Round(Math.Max(-360, Math.Min(360, pose.SawTurn)) * 90), 2); at += 2; }
            if (pose.Beam != Beam.None) { at = Put(to, at, pose.Hit); Brief.Put(to, at, pose.On, 8); at = Put(to, at + 8, pose.OnAt); }
            if (pose.Rope != Rope.None) { Brief.Put(to, at, pose.Hook.Part, 8); at = Put(to, at + 8, pose.Hook.Point); at = Put(to, at, pose.Hook.Normal); }
            return at - from;
        }

        public static Posed Read(byte[] from, int at, int end, int visit, double time, ushort number)
        {
            if (end - at < Brief.Size + 7) throw new InvalidDataException("Bad position");
            var b = Brief.Read(from, at); at += Brief.Size;
            var how = from[at + 2];
            var p = new Posed { Number = number, Speed = b.Speed, Spin = b.Spin, Took = from[at + 5], Limp = (from[at + 6] & 1) != 0 };
            var pose = new Pose { Visit = visit, Time = time, X = b.At.X, Y = b.At.Y, Z = b.At.Z, Qx = (float)b.Turn.X, Qy = (float)b.Turn.Y, Qz = (float)b.Turn.Z, Qw = (float)b.Turn.W,
                Push = (Push)Brief.Get(from, at, 2), Tool = (Tool)(how & 7), Beam = (Beam)(how >> 3 & 3), Rope = (Rope)(how >> 5 & 3), Saw = (how & 128) != 0, Victim = from[at + 3], Strain = from[at + 4] };
            at += 7;
            var more = (pose.Saw ? 2 : 0) + (pose.Beam != Beam.None ? 32 : 0) + (pose.Rope != Rope.None ? 32 : 0);
            if (end - at != more || (pose.Push & ~Push.All) != 0 || pose.Tool > Tool.Charge || pose.Rope > Rope.Hooked || pose.Victim > Session.MaxPlayers || pose.Strain > 100) throw new InvalidDataException("Bad position");
            if (pose.Saw) { pose.SawTurn = (short)(ushort)Brief.Get(from, at, 2) / 90f; at += 2; }
            if (pose.Beam != Beam.None) { pose.Hit = Vector(from, ref at); pose.On = Brief.Get(from, at, 8); at += 8; pose.OnAt = Vector(from, ref at); }
            if (pose.Rope != Rope.None) { pose.Hook.Part = Brief.Get(from, at, 8); at += 8; pose.Hook.Point = Vector(from, ref at); pose.Hook.Normal = Vector(from, ref at); }
            p.Pose = pose;
            return p;
        }

        [StructLayout(LayoutKind.Explicit)]
        struct Same { [FieldOffset(0)] public float Number; [FieldOffset(0)] public uint Bits; }   // the four bytes of a float, without making an array for it

        static int Put(byte[] to, int at, Vec v)
        {
            var same = new Same { Number = v.X }; Brief.Put(to, at, same.Bits, 4);
            same.Number = v.Y; Brief.Put(to, at + 4, same.Bits, 4);
            same.Number = v.Z; Brief.Put(to, at + 8, same.Bits, 4);
            return at + 12;
        }

        static Vec Vector(byte[] from, ref int at)
        {
            var v = new Vec(BitConverter.ToSingle(from, at), BitConverter.ToSingle(from, at + 4), BitConverter.ToSingle(from, at + 8)); at += 12;
            if (!Vec.Sane(v.X) || !Vec.Sane(v.Y) || !Vec.Sane(v.Z)) throw new InvalidDataException("Bad position");
            return v;
        }
    }
}
