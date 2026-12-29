// Joining: the changes to the ship have numbers, and are made in that order. When one is missing, this PC asks for everything
// from there on. When that doesn't bring it either, it loads the ship again. No game code here, and no clock.
using System.IO;

namespace ShipCoop
{
    public sealed class Row
    {
        public const double Patience = 5;                  // seconds until it asks once more: as long as a full history takes on a slow line
        public const int Most = 2;                         // times that it asks, before it loads the ship again

        public int Visit { get; }
        public int Made { get; private set; }              // the last one that was taken
        public int Asked { get; private set; }             // for the log: how often one was missing
        public bool Lost { get; private set; }             // the ship is loaded again, and gets a new Row
        int mUntil, mTimes; double mAt; bool mGoesOn;      // mUntil: the one that showed the gap. 0: nothing is missing. mGoesOn: one came in since the last look

        // made: the last one that this PC has already, when it comes back into the same ship.
        public Row(int visit, int made = 0) { Visit = visit; Made = made; }

        public bool Missing => mUntil > 0;

        // Whether to make this change now. False: we have it, it is for another ship, or it will come again.
        public bool Take(int visit, int step)
        {
            if (visit != Visit || step <= Made) return false;
            if (step > Made + 1)
            {
                if (mUntil == 0) { mTimes = 0; Asked++; }
                if (step > mUntil) mUntil = step;
                return false;                              // not kept: the answer has it as well, in its place
            }
            Made = step; mTimes = mUntil > 0 ? 1 : 0; mGoesOn = true;
            if (Made >= mUntil) mUntil = 0;
            return true;
        }

        // Every frame. from: the first one that the host has to send again, with all that come after it. -1, once: the whole ship, as this PC loads it again.
        public bool Ask(double now, out int from)
        {
            from = Made + 1;
            if (mUntil == 0 || Lost) return false;
            if (mGoesOn) { mAt = now; mGoesOn = false; }   // the answer is coming in, so there is no need to ask again
            if (mTimes > 0 && now - mAt < Patience) return false;
            if (mTimes >= Most) { Lost = true; from = -1; return true; }
            mTimes++; mAt = now;
            return true;
        }
    }

    // Joining: a change to the ship is missing here, so the host tells them all again from that one on. From: its number, or -1 for the whole ship.
    public sealed class Again
    {
        public int Visit, From;

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(From); }); }
        public static Again Read(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var again = new Again { Visit = r.ReadInt32(), From = r.ReadInt32() };
                if (again.From < -1 || again.From == 0) throw new InvalidDataException("Bad number of a change");
                return again;
            });
        }
    }
}
