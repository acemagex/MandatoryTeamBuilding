// How groups of parts move, as a message, and what goes into which packet. No game code here.
using System;
using System.Collections.Generic;
using System.IO;

namespace ShipCoop
{
    // How groups of parts move: 25 times a second from the host to everyone, and from a joining player about what they hold. Not
    // numbered with the changes to the ship. It may get lost.
    public sealed class Travel
    {
        public const int Size = 55, Header = 20, MostGroups = 21;   // bytes; and 21 groups are 1,175 of them, which fits in one packet everywhere
        public const double Swift = 2;                     // what goes 1 m/s may be this many times 1 mm off before that is news, as speeds are rounded more the faster it is (Telling.Look, away)
        public const byte Coasts = 0x40, Asked = 0x10;     // in Move.Flags: nothing pushes it; from the host: no group of its own, only the answer to where this part is

        public int Visit;
        public double Time;                                // the end of the physics step that it was like this after, in session time
        public ushort Number;                              // counts up, for each PC whose groups these are. 0 in one that has to arrive: it may be overtaken, and is used all the same
        public byte By;                                    // the player whose PC moves these. The host passes on what a joining player says about what they hold
        public byte Nth;                                   // its place among the packets with the same time, from 0
        public bool Whole;                                 // it is the last of those, and nothing had to wait for want of room
        public ushort Took;                                // from a joining player: the last push from the host (Shove) that is in here
        public Move[] Groups = new Move[0];

        public byte[] ToBytes()
        {
            return Wire.Write(w =>                         // to do: give Wire.Write the size, or its MemoryStream doubles four times on the way
            {
                w.Write(Visit); w.Write(Time); w.Write(Number); w.Write(By); w.Write(Nth); w.Write(Whole); w.Write(Took); w.Write((byte)Groups.Length);
                var state = new byte[Brief.Size];
                foreach (var m in Groups) { w.Write(m.Part); w.Write((ushort)Math.Min(ushort.MaxValue, m.Parts)); Brief.Of(Stance(m, 0, 0)).Write(state, 0); w.Write(state); m.Middle.Write(w); w.Write(m.Shape); w.Write(m.Turn); w.Write(m.Flags); }
            });
        }

        public static Travel From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var said = new Travel { Visit = r.ReadInt32(), Time = r.ReadDouble(), Number = r.ReadUInt16(), By = r.ReadByte(), Nth = r.ReadByte(), Whole = r.ReadBoolean(), Took = r.ReadUInt16() };
                var count = r.ReadByte();
                if (double.IsNaN(said.Time) || double.IsInfinity(said.Time) || count > MostGroups || said.By >= Session.MaxPlayers || body.Length != Header + count * Size) throw new InvalidDataException("Bad movement");
                said.Groups = new Move[count];
                for (var i = 0; i < count; i++)
                {
                    ulong part = r.ReadUInt64(); int parts = r.ReadUInt16(); var now = Brief.Read(r.ReadBytes(Brief.Size), 0); var middle = Vec.Read(r); int shape = r.ReadInt32(), turn = r.ReadInt32(); var flags = r.ReadByte();
                    if (shape < 0 || turn < 0) throw new InvalidDataException("Bad group");
                    said.Groups[i] = Record(new Stance { At = now.At, Turn = now.Turn, Speed = now.Speed, Spin = now.Spin, Coasts = now.Coasts, Middle = middle, Shape = shape }, part, parts, turn, flags);
                }
                return said;
            });
        }

        // A path goes through the middle, a record names a part. So: from the one to the other.
        public static Stance Stance(Move move, double time, int by)
        {
            var turn = new Rot(move.Qx, move.Qy, move.Qz, move.Qw).Unit();
            return new Stance { Time = time, At = move.At.Add(turn.Of(move.Middle)), Turn = turn, Speed = move.Speed, Spin = move.Spin, Middle = move.Middle, Shape = move.Shape, Drag = ShipCoop.Stance.PartDrag, By = (byte)by, Coasts = (move.Flags & Coasts) != 0 };
        }

        public static Move Record(Stance state, ulong part, int parts, int turn, byte flags = 0)
        {
            var at = state.Named; var q = state.Turn;
            return new Move { Part = part, Parts = parts, At = at, Qx = (float)q.X, Qy = (float)q.Y, Qz = (float)q.Z, Qw = (float)q.W, Speed = state.Speed, Spin = state.Spin, Middle = state.Middle, Shape = state.Shape, Turn = turn, Flags = (byte)(flags & ~Coasts | (state.Coasts ? Coasts : 0)) };
        }
    }

    // Puts what has to be told into packets. When it doesn't all fit: news first, and of that what has waited longest, with a start for what the others see go wrong the most.
    public sealed class Teller
    {
        public const int MostPackets = 2;                  // in one look: 25 times a second that is 59 KB/s, a third less than 0.19.0 sends at its worst

        const double Later = 1;                            // seconds that what is only said once more has to wait longer than news
        public const double Start = 0.5;                   // seconds, at most: nothing that becomes news later than this after something else is told before it, however near and fast it is

        struct Item { public Telling Telling; public Stance Stance; public Move Move; public bool Certain; public double Order; }

        readonly List<Item> mItems = new List<Item>(), mCertain = new List<Item>();
        static readonly Comparison<Item> sOrder = (a, b) => a.Order.CompareTo(b.Order);
        ushort mNumber;
        public int Left;                                   // that didn't fit, for the log
        public readonly List<Vec> Eyes = new List<Vec>();  // where the others are. With none in it, only the waiting counts

        public void Add(Telling telling, Stance state, Move move, bool certain)
        {
            var item = new Item { Telling = telling, Stance = state, Move = move, Certain = certain, Order = telling.Waits + (telling.News ? -Ahead(telling, state) : Later) };
            if (certain) mCertain.Add(item); else mItems.Add(item);
        }

        // An explosion sets off everything in one moment, and then nothing has waited longer than anything else. So: how fast it goes wrong on the screen of whoever is nearest, in radians a second.
        // That is what is near, and what is fast, or has just stopped. A large thing is as near as its end, and what turns goes wrong the most there. Half of the start for one radian.
        double Ahead(Telling telling, Stance state)
        {
            if (Eyes.Count == 0) return 0;
            var near = double.MaxValue;
            foreach (var eyes in Eyes) near = Math.Min(near, state.At.Minus(eyes).Size());
            var wrong = (state.Speed.Minus(telling.Told.Speed).Size() + state.Spin.Minus(telling.Told.Spin).Size() * telling.Reach) / Math.Max(1, near - telling.Reach);
            return Start * wrong / (1 + wrong);
        }

        // No group here has this name any more. That has to arrive.
        public void Gone(ulong part, int turn) { mCertain.Add(new Item { Move = new Move { Part = part, Qw = 1, Turn = turn } }); }

        // send: the packet, and whether it has to arrive. An empty one goes out too: it says that everything goes on as before.
        public void Send(int visit, double time, byte by, ushort took, Action<Travel, bool> send)
        {
            mItems.Sort(sOrder);
            var fit = Math.Min(mItems.Count, MostPackets * Travel.MostGroups);
            Left += mItems.Count - fit;
            int at = 0, nth = 0;
            do
            {
                var count = Math.Min(Travel.MostGroups, fit - at);
                var said = Pack(mItems, at, count, visit, time, by);
                at += count;
                said.Took = took; said.Number = ++mNumber; said.Nth = (byte)nth++; said.Whole = at == mItems.Count;
                send(said, false);
            }
            while (at < fit);
            for (at = 0; at < mCertain.Count; at += Travel.MostGroups) { var said = Pack(mCertain, at, Math.Min(Travel.MostGroups, mCertain.Count - at), visit, time, by); said.Took = took; send(said, true); }
            mItems.Clear(); mCertain.Clear();
        }

        readonly byte[] mScratch = new byte[Brief.Size];

        Travel Pack(List<Item> from, int at, int count, int visit, double time, byte by)
        {
            var said = new Travel { Visit = visit, Time = time, By = by, Groups = new Move[count] };
            for (var i = 0; i < count; i++)
            {
                var item = from[at + i];
                if (item.Telling != null)                  // from here on this PC goes by what the others have read, or the rounding would add up unseen
                {
                    var told = Brief.Rounded(item.Stance, mScratch);
                    item.Telling.Tell(told, item.Certain);
                    item.Move = Travel.Record(told, item.Move.Part, item.Move.Parts, item.Move.Turn, item.Move.Flags);
                }
                said.Groups[i] = item.Move;
            }
            return said;
        }
    }
}
