// Things that happened on one PC, waiting until the others get to that moment. A cut and its beam, a blast and what it breaks.
// No game code here, and no clock. docs/design/netcode/n3-events.md has the reasons.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // When something happened, and on whose PC. The session puts it in front of the messages that say so in the table (Shown.InTime),
    // and takes it off again.
    public struct Happened
    {
        public const int Size = 5;
        const double Tick = 0.0001;                        // seconds. 32 bits of it are 119 hours of session time
        public const byte Past = 255;                      // By, for somebody who joins: it happened long ago, and there is no moment to wait for

        public double Time;                                // session time, on that PC
        public byte By;                                    // whose moment it is: the player who fired, not always the one who tells it

        public static readonly Happened LongAgo = new Happened { By = Past };

        public static byte[] Pack(double time, int by, byte[] body)
        {
            var bytes = new byte[Size + body.Length];
            BitConverter.GetBytes((uint)Math.Max(0, Math.Min(uint.MaxValue, Math.Round(time / Tick)))).CopyTo(bytes, 0);
            bytes[4] = (byte)by;
            body.CopyTo(bytes, Size);
            return bytes;
        }

        // players: how many there can be. Takes it off the front again.
        public static Happened Unpack(byte[] bytes, int players, out byte[] body)
        {
            if (bytes.Length < Size || (bytes[4] >= players && bytes[4] != Past)) throw new InvalidDataException("Bad moment");
            body = new byte[bytes.Length - Size];
            Buffer.BlockCopy(bytes, Size, body, 0, body.Length);
            return new Happened { Time = BitConverter.ToUInt32(bytes, 0) * Tick, By = bytes[4] };
        }
    }

    public enum Due { InTime, Now, InTurn }                // at its moment; as soon as it is here: this player's own, or history for somebody who joined; no moment of its own, but not before what goes before it

    // The changes to the ship. They have to be made in the order in which the host numbered them, as each one builds on what
    // the others left. But they have moments on the timelines of several players, and those aren't always in that order. So a
    // change is made when its moment has come, or that of a later one.
    public sealed class Agenda<T>
    {
        public const double Ahead = 0.02;                  // seconds: the game needs a physics step before a cut shows
        public const double Longest = 0.6;                 // seconds that anything waits, whatever its moment says. More than any delay (Timeline.Worst)

        struct Item { public T What; public double Time, Latest; public int By; public Due Due; }

        readonly List<Item> mItems = new List<Item>();     // a list and not a queue: it is looked through from the end
        int mFirst, mDue;                                  // where it begins, and how many from there may be made
        public int Count { get { return mItems.Count - mFirst; } }
        public bool Behind { get { return mDue > 0; } }    // some should have been made already. Count alone says little: while somebody melts something there is always one waiting
        public int InTime, TooLate, Early;                 // for the log
        public double Worst;                               // seconds that one was made too late

        // now: this PC's session time.
        public void Add(T what, Happened when, Due due, double now)
        {
            if (mFirst > 64 && mFirst * 2 > mItems.Count) { mItems.RemoveRange(0, mFirst); mFirst = 0; }
            mItems.Add(new Item { What = what, Time = when.Time, By = when.By, Due = due, Latest = now + Longest });
        }

        // shown: the moment that is shown of what this player does (Timeline.At, for the frame).
        public bool Next(Func<int, double> shown, double now, out T what)
        {
            what = default(T);
            if (Count == 0) return false;
            if (mDue == 0)
            {
                for (var i = mItems.Count - 1; i >= mFirst && mDue == 0; i--) if (Ready(mItems[i], shown, now)) mDue = i - mFirst + 1;
                if (mDue == 0 && mItems[mFirst].Due == Due.InTurn) mDue = 1;
                if (mDue == 0) return false;
            }
            var item = mItems[mFirst];
            mItems[mFirst] = new Item();
            mFirst++; mDue--;
            if (mFirst == mItems.Count) { mItems.Clear(); mFirst = 0; }
            if (item.Due == Due.InTime)
            {
                var late = shown(item.By) + Ahead - item.Time;
                if (late < 0) Early++;
                else if (late <= Ahead) InTime++;
                else { TooLate++; Worst = Math.Max(Worst, late - Ahead); }
            }
            what = item.What;
            return true;
        }

        public bool Any(Predicate<T> which)
        {
            for (var i = mFirst; i < mItems.Count; i++) if (which(mItems[i].What)) return true;
            return false;
        }

        public bool Peek(out T what) { what = Count == 0 ? default(T) : mItems[mFirst].What; return Count > 0; }
        public T[] All() { return mItems.Skip(mFirst).Select(i => i.What).ToArray(); }
        public string Report() { return InTime + " in time, " + Early + " early, " + TooLate + " too late (at most " + (Worst * 1000).ToString("F0") + " ms)"; }

        static bool Ready(Item item, Func<int, double> shown, double now)
        {
            return item.Due == Due.Now || (item.Due == Due.InTime && (item.Time <= shown(item.By) + Ahead || now >= item.Latest));
        }

        public void Clear() { mItems.Clear(); mFirst = mDue = 0; }
    }

    // What isn't a change to the ship: beams, blasts, sounds. Each at its own moment, in no order but that.
    public sealed class Moments<T>
    {
        struct Item { public T What; public double Time, Latest; public int By; }

        readonly List<Item> mItems = new List<Item>();
        public int Count { get { return mItems.Count; } }
        public const int Most = 1000;

        public void Add(T what, Happened when, double now)
        {
            if (mItems.Count < Most) mItems.Add(new Item { What = what, Time = when.Time, By = when.By, Latest = now + Agenda<T>.Longest });
        }

        // The one that is due first. ahead: 0 for what shows at once.
        public bool Next(Func<int, double> shown, double now, double ahead, out T what)
        {
            var best = -1;
            for (var i = 0; i < mItems.Count; i++)
            {
                var item = mItems[i];
                if (item.Time > shown(item.By) + ahead && now < item.Latest) continue;
                if (best < 0 || item.Time < mItems[best].Time) best = i;
            }
            what = best < 0 ? default(T) : mItems[best].What;
            if (best >= 0) mItems.RemoveAt(best);
            return best >= 0;
        }

        public void Left(int player) { mItems.RemoveAll(i => i.By == player); }
        public void Clear() { mItems.Clear(); }
    }
}
