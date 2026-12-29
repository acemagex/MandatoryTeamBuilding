// How what has to arrive goes out to one other PC. No game code here.
//
// A burst of cuts, or a ship for somebody who joins, takes seconds on a slow line. So a long message goes out in pieces, and never
// more of them than the line takes in a quarter of a second. What waits, waits here, and movement goes past it. That only works
// where movement has a way of its own, as over Steam: in one stream nothing may get into the middle of a message.
using System.Collections.Concurrent;
using System.IO;

namespace ShipCoop
{
    public sealed class Pieces
    {
        public const int Size = 16 * 1024;                 // bytes that go out before the others get a turn
        public const int MostAhead = 64 * 1024;            // bytes on their way that haven't arrived: at 256 KB/s, a quarter of a second

        readonly Stream mStream; readonly ILoose mApart; readonly ConcurrentQueue<byte[]> mQueue; readonly double mPatience;
        byte[] mRest; int mAt, mAhead = int.MaxValue; double mWent = double.MinValue;

        // patience: seconds in which nothing at all gets out, after which the line counts as dead. One long message may take longer than that.
        public Pieces(Stream stream, ConcurrentQueue<byte[]> queue, double patience)
        {
            mStream = stream; mQueue = queue; mPatience = patience;
            mApart = stream as ILoose; if (mApart != null && !mApart.Apart) mApart = null;
        }

        public bool Midway => mRest != null;               // in the middle of a message, so nothing else may go into the stream
        public bool Full { get; private set; }             // the line has enough for now. Look again soon

        // True: there may be more, so come back at once.
        public bool Write(double now)
        {
            Full = false;
            for (var sent = 0; sent < Size;)
            {
                if (mRest == null && !mQueue.TryDequeue(out mRest)) { mRest = null; mWent = now; return false; }
                if (mApart != null && Waits(now)) return false;
                var count = mApart == null ? mRest.Length : System.Math.Min(Size - sent, mRest.Length - mAt);
                mStream.Write(mRest, mAt, count);
                sent += count; mAt += count; mAhead = int.MaxValue;
                if (mAt == mRest.Length) { mRest = null; mAt = 0; }
            }
            return true;
        }

        bool Waits(double now)
        {
            var ahead = mApart.Ahead;
            if (ahead < MostAhead) { mWent = now; return false; }
            if (ahead < mAhead) mWent = now;               // it goes out, however slowly
            mAhead = ahead;
            if (now - mWent > mPatience) throw new IOException("The other player's connection is too slow");
            return Full = true;
        }
    }
}
