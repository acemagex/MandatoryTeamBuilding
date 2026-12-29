// DRAFT for N5, compiled, its offline tests pass, never run in the game. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// Goes into src\Core\. No game code here, and no clock. Takes the place of N2's Teller.
//
// What one other PC has to be told. The host has one of these for each joining player, as what is near one of them is far from
// another. When not everything fits in a packet, what they would see most of goes first.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public sealed class Speaker
    {
        // One group, for the one it is told to.
        sealed class Line
        {
            public ulong Group; public int Parts, Shape, Turn; public Vec Middle; public byte Flags;
            public ushort Number;                          // 0: they don't know it
            public readonly Telling Telling = new Telling();
            public Stance Now; public double Score; public bool Certain;
            public uint[] Bends; public Bending Bending;   // N6: of a piece of a body. The array is its owner's, and has how it is bent right now
        }

        readonly Dictionary<ulong, Line> mLines = new Dictionary<ulong, Line>();
        readonly Dictionary<ushort, Line> mNumbers = new Dictionary<ushort, Line>();
        readonly List<Line> mDue = new List<Line>(), mCertain = new List<Line>(), mBent = new List<Line>();
        static readonly Comparison<Line> sOrder = (a, b) => b.Score.CompareTo(a.Score), sWaits = (a, b) => a.Bending.Time.CompareTo(b.Bending.Time);
        const int MostBent = 4;                            // N6: bodies whose bends go into one packet, 172 bytes. The one who waits longest goes first
        const double Often = 0.16;                         // seconds
        const double Swift = 2;                            // as if it were this many metres further away for each m/s: nobody sees 2 mm on what flies 1 m/s, and the speed is rounded more the faster it is
        ushort mNext, mPacket; bool mBehind;               // the last packet didn't have everything
        public int Told, Left;                             // records, and those that didn't fit, for the log

        // At each look, for each group that this PC moves. now: its state. reach: how far its furthest part is from its middle.
        // away: how far it is from the eyes of the one it is told to. Far away, one step off isn't seen.
        // N6, for a piece of a body: parts are its limbs, flags are Tag.Calm or 0, and bends is how it is bent. With one limb only: null.
        public void Look(ulong group, Stance now, int parts, int turn, double reach, bool pushed, double away, byte flags = 0, uint[] bends = null)
        {
            Line line; bool certain;
            if (!mLines.TryGetValue(group, out line)) mLines[group] = line = new Line { Group = group };
            if (line.Number == 0 || line.Parts != parts || line.Shape != now.Shape || line.Turn != turn || line.Flags != flags || line.Middle.Minus(now.Middle).Size() > 0.001)
            {
                Name(line); line.Parts = parts; line.Shape = now.Shape; line.Turn = turn; line.Middle = now.Middle; line.Flags = flags;
                line.Bends = bends; if (bends != null && line.Bending == null) line.Bending = new Bending();
                line.Telling.Forget(); line.Telling.Look(ref now, reach, pushed, out certain, away);
                line.Now = now; line.Certain = true; mCertain.Add(line);
                return;
            }
            now.Middle = line.Middle;                      // they have that one
            line.Bends = bends;
            if (bends != null && !mBent.Contains(line) && line.Bending.Look(parts, bends, now.Time)) mBent.Add(line);
            double wait = 0.04, weight = 0; var told = line.Telling.Told;
            if (line.Telling.Look(ref now, reach, pushed, out certain, Math.Max(away, now.Speed.Size() * Swift))) { wait += now.Time - line.Telling.Waits; weight = line.Telling.Weight; }
            // While not everything fits, silence proves nothing, and what they were told is pushed stops after Course.Guess without a word.
            if (mBehind && !told.Coasts && !told.Still && now.Time - told.Time >= Often) { wait = Math.Max(wait, 0.04 + now.Time - told.Time - Often); weight = Math.Max(weight, Math.Max(1, 20 * Telling.Off / Math.Max(Telling.Off, away * Telling.Sight))); }
            if (weight == 0) return;
            line.Now = now; line.Certain = certain; line.Score = wait * weight;
            (certain ? mCertain : mDue).Add(line);
        }

        // It isn't this PC's any more. last: how it was, for a joining player who gives it back to the host.
        public void Over(ulong group, Stance last)
        {
            Line line;
            if (!mLines.TryGetValue(group, out line) || line.Number == 0) return;
            last.Middle = line.Middle; line.Now = last; line.Flags |= Tag.Done; line.Certain = true; mCertain.Add(line);
        }

        // They have to hear it again: the host refused something about it, or it is somebody else's now.
        public void Forget(ulong group) { Line line; if (mLines.TryGetValue(group, out line)) { line.Telling.Forget(); if (line.Number != 0) { mNumbers.Remove(line.Number); line.Number = 0; } } }

        // Whether they have been told for certain that it lies still, with the parts it has now. Then its sleeping body isn't worth a look.
        public bool Quiet(ulong group, int parts, int shape, int turn) { Line line; return mLines.TryGetValue(group, out line) && line.Number != 0 && line.Telling.Quiet && line.Parts == parts && line.Shape == shape && line.Turn == turn; }

        // They asked about a group that isn't here (Msg.Where): it has no parts.
        public void None(ulong group)
        {
            Line line;
            if (!mLines.TryGetValue(group, out line)) mLines[group] = line = new Line { Group = group };
            if (line.Number == 0) Name(line);              // no tag may go without one
            line.Parts = 0; line.Now = new Stance { Turn = Sums.Straight }; line.Flags = 0; line.Bends = null; line.Certain = true; mCertain.Add(line);
        }

        public void Gone(ulong group) { Forget(group); mLines.Remove(group); }

        void Name(Line line)
        {
            if (line.Number != 0) mNumbers.Remove(line.Number);
            do if (++mNext == 0) mNext = 1; while (mNumbers.ContainsKey(mNext));
            line.Number = mNext; mNumbers[mNext] = line;
        }

        // After all the looks. packet: at least Motion.Room long. player: how long the player's part is, which is in the packet
        // already, right after the header. Gives back how long the packet is now.
        public int Fill(byte[] packet, int player, int visit, double time, int by)
        {
            time = Motion.Round(time);                     // as they will read it
            var at = Motion.Begin(packet, new Motion.Head { Visit = Motion.Short(visit), Time = time, By = (byte)by, Number = ++mPacket, Flags = player > 0 ? Motion.Player : (byte)0 }) + player;
            Motion.PlayerIs(packet, player);
            if (mBent.Count > MostBent) mBent.Sort(sWaits);
            for (var i = 0; i < mBent.Count && i < MostBent; i++) { var line = mBent[i]; if (line.Number == 0 || line.Bends == null) continue; at = Motion.Bend(packet, at, line.Number, line.Parts, line.Bends); line.Bending.Tell(line.Parts, line.Bends, time); }
            mBent.Clear();                                 // who had to wait is due again at the next look
            mDue.Sort(sOrder);
            var fit = Math.Min(mDue.Count, (Motion.Room - at) / Brief.Numbered);
            for (var i = 0; i < fit; i++)
            {
                var line = mDue[i];
                Brief.Put(packet, at, line.Number, 2);
                Said(line, Brief.Of(line.Now).Write(packet, at + 2), time, false);
                at += Brief.Numbered;
            }
            Told += fit; Left += mDue.Count - fit;
            mBehind = fit < mDue.Count;
            if (!mBehind) packet[0] |= Motion.Whole;
            mDue.Clear();
            return at;
        }

        // What has to arrive; ask until it gives null. Before the packet, so that its numbers are mostly known when that comes.
        public Tags Certain(int visit, double time, int by)
        {
            if (mCertain.Count == 0) return null;
            var count = Math.Min(Tags.Most, mCertain.Count); var said = new Tags { Visit = visit, Time = time, By = (byte)by, Groups = new Tag[count] };
            for (var i = 0; i < count; i++)
            {
                var line = mCertain[i]; var now = Brief.Of(line.Now).Write(mScratch, 0);
                said.Groups[i] = new Tag { Number = line.Number, Group = line.Group, Parts = line.Parts, Shape = line.Shape, Turn = line.Turn, Middle = line.Middle, Flags = (byte)(line.Flags | (line.Bends != null ? Tag.Bent : 0)), Now = now, Bends = line.Bends };
                Said(line, now, time, true); if (line.Bends != null) line.Bending.Tell(line.Parts, line.Bends, time);
                if (line.Parts == 0) Gone(line.Group); else if ((line.Flags & Tag.Done) != 0) Forget(line.Group);
            }
            mCertain.RemoveRange(0, count);
            return said;
        }
        readonly byte[] mScratch = new byte[Brief.Size];

        // They have it as it was rounded on the way, so that is what they go on from.
        static void Said(Line line, Brief as_, double time, bool certain)
        {
            var told = line.Now;
            told.Time = time; told.At = as_.At; told.Turn = as_.Turn; told.Speed = as_.Speed; told.Spin = as_.Spin;
            line.Telling.Tell(told, certain && told.Still);   // a new number isn't yet the word that it lies still
        }

        // They have nothing any more: they just came into the ship, or have loaded it again.
        public void Clear() { mBehind = false; mLines.Clear(); mNumbers.Clear(); mDue.Clear(); mCertain.Clear(); mBent.Clear(); }
    }
}
