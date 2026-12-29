// News about the ship for a player who isn't in it: still loading, or staying in the menu or in a ship of their own.
// No game code here, so it can be tested on its own.
//
// It is kept in its order until they arrive, as the numbered changes all have to be made. What is worthless by then isn't
// kept, or the list would grow with every minute they stay away.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class Early
    {
        static readonly Msg[] Whole = { Msg.Hazards, Msg.Cold, Msg.Safe };   // each of these says all there is, so only the last one counts

        struct Last { public Move Move; public int Visit; public byte By; public double Time, At; }

        readonly List<Frame> mKept = new List<Frame>();
        readonly Dictionary<ulong, Frame> mBurns = new Dictionary<ulong, Frame>();   // by part: how far it was melted, since the last cut
        readonly Dictionary<ulong, Last> mMoves = new Dictionary<ulong, Last>();   // by part: where it came to rest, or whatever else was said for certain
        public int Count { get { return mKept.Count + mMoves.Count; } }

        public void Keep(Frame frame)
        {
            if (frame.Loose) return;   // movement: whatever comes to rest is told again for certain
            if (frame.Type == Msg.Moves)
            {
                var said = Travel.From(frame.Body);
                foreach (var move in said.Groups) mMoves[move.Part] = new Last { Move = move, Visit = said.Visit, By = said.By, Time = said.Time, At = frame.At };
                return;
            }
            if (frame.Type == Msg.Burn)   // twenty a second while someone melts something, each with all that was melted so far
            {
                var part = Burning.From(frame.Body).Part;
                Frame before;
                if (mBurns.TryGetValue(part, out before)) mKept.Remove(before);
                mBurns[part] = frame;
            }
            if (frame.Type == Msg.Cuts) mBurns.Clear();   // a piece keeps the name of the whole, so what was said before the cut stays before it
            if (Array.IndexOf(Whole, frame.Type) >= 0) mKept.RemoveAll(f => f.Type == frame.Type);
            mKept.Add(frame);
        }

        public Frame[] Take()
        {
            // Movement says itself which changes to the ship it fits, so it can go last.
            var all = mKept.Concat(mMoves.Values.GroupBy(m => new { m.Visit, m.By, m.Time, m.At }).SelectMany(g => g.Select((m, i) => new { m.Move, i }).GroupBy(m => m.i / Travel.MostGroups, m => m.Move).Select(some => new Frame
            {
                Type = Msg.Moves, At = g.Key.At, Body = new Travel { Visit = g.Key.Visit, By = g.Key.By, Time = g.Key.Time, Groups = some.ToArray() }.ToBytes()
            }))).ToArray();
            Clear();
            return all;
        }

        public void Clear() { mKept.Clear(); mBurns.Clear(); mMoves.Clear(); }
    }
}
