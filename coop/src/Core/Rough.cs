// Imitates a bad connection, for testing. It sits between the mod and the real connection (Steam or home network)
// and holds everything up in both directions, so only one of the two PCs needs it. No game code here.
// Most messages must arrive, in order. There a lost packet is never missing: it is sent again, and everything behind
// it waits. Positions are sent loosely: those are gone when their packet is lost, and wait for nothing.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace ShipCoop
{
    public sealed class Rough
    {
        public double Ping;           // seconds there and back, on top of the real connection's own
        public double Wobble;         // up to this many seconds more, different each time
        public double Loss;           // share of packets lost, 0 to 0.5
        public int Burst = 1;         // that many packets in a row are lost at a time; the share stays the same
        public double Uneven;         // the way out takes this many seconds longer than the way back
        public double Speed;          // bytes per second each way; 0: no limit
        public double Gap, Every;     // nothing gets through for Gap seconds, every Every seconds
        public double Hitch, HitchEvery;   // this PC's game stands still for Hitch seconds, every HitchEvery seconds
        public double Drift;          // this PC's clock is fast by this share: 0.0001 is 0.36 s in an hour
        public string Text = "";

        public double Start = Session.Now;   // the tests that make up their own time set this
        double mOnce;                 // for tests: nothing gets through until then
        public void GapNow(double seconds) { Interlocked.Exchange(ref mOnce, Session.Now + seconds); }

        static readonly Dictionary<string, string> Presets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Far", "ping=150 wobble=10 loss=0.5" },
            { "Wifi", "ping=60 wobble=40 loss=3 gap=0.5/20" },
            { "Terrible", "ping=300 wobble=80 loss=5 speed=64 gap=2/30" },
            { "Drops", "ping=80 wobble=10 loss=1 gap=15/60" },
            { "Stutter", "ping=57 wobble=10 loss=0.5 hitch=0.5/10" },
        };

        // "Off", a name from the list above, or your own: ping, wobble and uneven in ms, loss in %, burst in packets, speed
        // in KB/s, gap and hitch as seconds/every, drift in millionths.
        // Null when off. Throws FormatException with a readable text.
        public static Rough Parse(string text)
        {
            text = (text ?? "").Trim();
            if (text == "" || text.Equals("Off", StringComparison.OrdinalIgnoreCase)) return null;
            string preset;
            var rough = new Rough();
            foreach (var word in (Presets.TryGetValue(text, out preset) ? preset : text).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var at = word.IndexOf('=');
                var value = at < 0 ? "" : word.Substring(at + 1);
                switch (at < 0 ? "" : word.Substring(0, at).ToLowerInvariant())
                {
                    case "ping": rough.Ping = Number(value, 5000) / 1000; break;
                    case "wobble": rough.Wobble = Number(value, 5000) / 1000; break;
                    case "loss": rough.Loss = Number(value, 50) / 100; break;
                    case "burst":
                        var burst = Number(value, 100);
                        if (burst < 1 || burst != Math.Floor(burst)) throw new FormatException("burst must be a whole number from 1 to 100");
                        rough.Burst = (int)burst;
                        break;
                    case "uneven": rough.Uneven = Number(value, 5000) / 1000; break;
                    case "drift": rough.Drift = Number(value, 10000) / 1e6; break;
                    case "speed": rough.Speed = Number(value, 1000000) * 1024; break;
                    case "gap": Often("gap", value, 600, out rough.Gap, out rough.Every); break;
                    case "hitch": Often("hitch", value, 10, out rough.Hitch, out rough.HitchEvery); break;   // longer, and the others think this PC has gone
                    default: throw new FormatException("\"" + word + "\" isn't known. Use Off, " + string.Join(", ", Presets.Keys.ToArray()) + ", or ping=, wobble=, uneven=, loss=, burst=, speed=, gap=, hitch= and drift=");
                }
            }
            if (rough.Uneven > rough.Ping) throw new FormatException("uneven can't be more than ping: the way back would take less than no time");
            rough.Text = preset == null ? text : text + " (" + preset + ")";
            return rough;
        }

        static double Number(string text, double most)
        {
            double n;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out n) || !(n >= 0 && n <= most)) throw new FormatException("\"" + text + "\" must be a number from 0 to " + most.ToString(CultureInfo.InvariantCulture));
            return n;
        }

        // Such as 2/30: two seconds, every thirty.
        static void Often(string what, string value, double most, out double length, out double every)
        {
            var parts = value.Split('/');
            if (parts.Length != 2) throw new FormatException(what + " needs two numbers, such as " + what + "=2/30");
            length = Number(parts[0], most); every = Number(parts[1], 3600);
            if (every <= length) throw new FormatException("the second number of " + what + " must be larger than the first");
        }

        // How far this PC's clock has run ahead of a good one.
        public double Ahead(double time) { return Drift * (time - Start); }

        // How long the game should stand still now; mostly 0. The first time comes after HitchEvery seconds.
        double mHitched = double.MinValue;
        public double Stand(double time)
        {
            if (Hitch <= 0) return 0;
            if (mHitched == double.MinValue) mHitched = Start;
            if (time - mHitched < HitchEvery) return 0;
            mHitched = time;
            return Hitch;
        }

        // The chance that a packet is lost when the one before it wasn't. With bursts there are fewer, longer losses.
        public double LossStarts { get { return Loss / (Burst - Loss * Burst + Loss); } }

        // The end of the gap this moment falls in, or the moment itself. The first gap comes after Every seconds.
        public double AfterGap(double time)
        {
            var once = Interlocked.CompareExchange(ref mOnce, 0, 0);
            if (time < once) return once;
            if (Gap <= 0) return time;
            var since = time - Start;
            if (since < Every) return time;
            var into = since % Every;
            return into < Gap ? time + Gap - into : time;
        }
    }

    // What a bad connection does in one direction: when things sent now will arrive, if at all. It takes the time from
    // whoever asks, so that tests can let a minute pass in no time.
    public sealed class RoughLane
    {
        const int Packet = 1200;   // about as much as Steam puts in one

        readonly Rough mRough;
        readonly Random mRandom;
        readonly double mWay;
        readonly Queue<KeyValuePair<double, byte[]>> mItems = new Queue<KeyValuePair<double, byte[]>>();
        readonly List<KeyValuePair<double, byte[]>> mLoose = new List<KeyValuePair<double, byte[]>>();
        double mFree, mLast;
        int mMoreLost;
        public int Waiting;

        public RoughLane(Rough rough, int seed, bool back) { mRough = rough; mRandom = new Random(seed); mWay = (rough.Ping + (back ? -rough.Uneven : rough.Uneven)) / 2; }

        bool Lost()
        {
            if (mMoreLost > 0) { mMoreLost--; return true; }
            if (mRandom.NextDouble() >= mRough.LossStarts) return false;
            mMoreLost = mRough.Burst - 1;
            return true;
        }

        public void Add(byte[] data, double now)
        {
            mFree = Math.Max(now, mFree) + (mRough.Speed > 0 ? data.Length / mRough.Speed : 0);
            var due = mFree + mWay + mRandom.NextDouble() * mRough.Wobble;
            for (var sent = 0; sent < data.Length; sent += Packet)
                for (var lost = Lost(); lost; lost = mRandom.NextDouble() < mRough.Loss) due += mRough.Ping + 0.03;   // noticed and sent again, later than the rest of a burst
            mLast = Math.Max(mLast, mRough.AfterGap(due));
            mItems.Enqueue(new KeyValuePair<double, byte[]>(mLast, data));
            Waiting += data.Length;
        }

        public void AddLoose(byte[] data, double now)
        {
            if (mRough.AfterGap(now) > now || mFree > now + 0.5) return;
            mFree = Math.Max(now, mFree) + (mRough.Speed > 0 ? data.Length / mRough.Speed : 0);
            for (var sent = 0; sent < data.Length; sent += Packet) if (Lost()) return;
            mLoose.Add(new KeyValuePair<double, byte[]>(mFree + mWay + mRandom.NextDouble() * mRough.Wobble, data));
        }

        // Those that have arrived, each with when, which may not be the order they were sent in.
        public List<KeyValuePair<double, byte[]>> TakeLoose(double now)
        {
            var due = mLoose.Where(l => l.Key <= now).OrderBy(l => l.Key).ToList();
            if (due.Count > 0) mLoose.RemoveAll(l => l.Key <= now);
            return due;
        }

        public double NextLoose { get { return mLoose.Count == 0 ? double.MaxValue : mLoose.Min(l => l.Key); } }
        public bool Any { get { return mItems.Count > 0; } }
        public double Due { get { return mItems.Peek().Key; } }
        public byte[] Take() { var data = mItems.Dequeue().Value; Waiting -= data.Length; return data; }
    }

    public sealed class RoughStream : Stream, ILoose
    {
        const int Full = 512 * 1024;   // as Steam: this much may wait

        static int sSeed = 1;

        readonly Stream mInner;
        readonly object mGate = new object(), mWriting = new object();
        readonly RoughLane mOut, mIn;
        byte[] mData = new byte[0];
        int mUsed;
        bool mClosed;
        Exception mBroken;   // the real connection's own end, told after everything that arrived before it

        public RoughStream(Stream inner, Rough rough)
        {
            mInner = inner;
            mInnerLoose = inner as ILoose;
            mOut = new RoughLane(rough, Interlocked.Increment(ref sSeed), false);
            mIn = new RoughLane(rough, Interlocked.Increment(ref sSeed), true);
            if (mInnerLoose != null) mInnerLoose.Arrived = (bytes, at) => { lock (mGate) { mIn.AddLoose(bytes, at); Monitor.PulseAll(mGate); } };
            mInner.WriteTimeout = 10000;
            new Thread(Sender) { IsBackground = true, Name = "ShipCoop rough send" }.Start();
            new Thread(Receiver) { IsBackground = true, Name = "ShipCoop rough receive" }.Start();
        }

        readonly ILoose mInnerLoose;   // null over a home network, where loose messages travel among the others
        public Action<byte[], double> Arrived { get; set; }
        public double CameIn { get; private set; }
        public bool Apart => mInnerLoose != null && mInnerLoose.Apart;
        public int Ahead { get { lock (mGate) return mOut.Waiting + (mInnerLoose == null ? 0 : mInnerLoose.Ahead); } }
        public void SendLoose(byte[] frame) { lock (mGate) { if (mClosed || mBroken != null) return; mOut.AddLoose(frame, Session.Now); Monitor.PulseAll(mGate); } }

        // Home network: takes the loose messages out from among the others. Everything else goes on as it came.
        byte[] mPart = new byte[0];
        void Sort(byte[] data)
        {
            var all = new byte[mPart.Length + data.Length];
            Buffer.BlockCopy(mPart, 0, all, 0, mPart.Length);
            Buffer.BlockCopy(data, 0, all, mPart.Length, data.Length);
            var at = 0;
            while (all.Length - at >= 5)
            {
                var length = 5 + (long)BitConverter.ToInt32(all, at);
                var bad = length < 5 || length > Wire.MaxFrame + 5;   // nonsense; the reader will say so
                if (bad) length = all.Length - at;
                if (all.Length - at < length) break;
                var one = new byte[length];
                Buffer.BlockCopy(all, at, one, 0, one.Length);
                at += one.Length;
                if (!bad && one[4] == (byte)Msg.Loose) mIn.AddLoose(one, Session.Now); else mIn.Add(one, Session.Now);
            }
            mPart = new byte[all.Length - at];
            Buffer.BlockCopy(all, at, mPart, 0, mPart.Length);
        }

        int mReadTimeout = 5000, mWriteTimeout = 5000;
        public override int ReadTimeout { get { return mReadTimeout; } set { mReadTimeout = value; } }
        public override int WriteTimeout { get { return mWriteTimeout; } set { mWriteTimeout = value; } }
        public override bool CanTimeout { get { return true; } }
        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Flush() { }

        // Waits inside mGate until this moment or until something changes.
        void Wait(double until) { Monitor.Wait(mGate, (int)Math.Max(1, Math.Min(1000, (until - Session.Now) * 1000))); }

        void Sender()
        {
            try
            {
                while (true)
                {
                    byte[] data;
                    List<KeyValuePair<double, byte[]>> loose;
                    lock (mWriting)
                    {
                        lock (mGate)
                        {
                            if (mClosed) return;
                            loose = mOut.TakeLoose(Session.Now);
                            data = mOut.Any && mOut.Due <= Session.Now ? mOut.Take() : null;
                            if (data != null) Monitor.PulseAll(mGate);
                        }
                        foreach (var one in loose) if (mInnerLoose != null) mInnerLoose.SendLoose(one.Value); else mInner.Write(one.Value, 0, one.Value.Length);
                        if (data != null) mInner.Write(data, 0, data.Length);
                    }
                    if (data == null) lock (mGate)
                    {
                        if (mClosed) return;
                        var next = Math.Min(mOut.NextLoose, mOut.Any ? mOut.Due : Session.Now + 1);
                        if (next > Session.Now) Wait(next);
                    }
                }
            }
            catch (Exception e) { Break(e); }
        }

        void Receiver()
        {
            try
            {
                var buffer = new byte[64 * 1024];
                while (true)
                {
                    lock (mGate) while (!mClosed && mIn.Waiting >= Full) Wait(Session.Now + 1);
                    lock (mGate) if (mClosed) return;
                    mInner.ReadTimeout = 60000;   // the mod's own patience is kept in Read, below
                    var n = mInner.Read(buffer, 0, buffer.Length);
                    if (n <= 0) throw new EndOfStreamException("closed by the other side");
                    var data = new byte[n];
                    Buffer.BlockCopy(buffer, 0, data, 0, n);
                    lock (mGate) { if (mInnerLoose != null) mIn.Add(data, mInnerLoose.CameIn); else Sort(data); Monitor.PulseAll(mGate); }
                }
            }
            catch (Exception e) { Break(e); }
        }

        void Break(Exception e) { lock (mGate) { if (mBroken == null) mBroken = e; Monitor.PulseAll(mGate); } }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0) return 0;
            var end = Session.Now + mReadTimeout / 1000.0;
            while (true)
            {
                List<KeyValuePair<double, byte[]>> loose;
                lock (mGate)
                {
                    loose = mIn.TakeLoose(Session.Now);
                    if (loose.Count == 0)
                    {
                        if (mUsed == mData.Length)
                        {
                            if (mClosed) throw new ObjectDisposedException("connection");
                            var now = Session.Now;
                            if (mIn.Any && mIn.Due <= now) { CameIn = mIn.Due; mData = mIn.Take(); mUsed = 0; Monitor.PulseAll(mGate); continue; }
                            if (!mIn.Any && mBroken != null) throw new IOException(mBroken.Message);
                            if (now > end) throw new IOException("No answer from the other player");
                            Wait(Math.Min(mIn.NextLoose, mIn.Any ? Math.Min(end, mIn.Due) : end));
                            continue;
                        }
                        var n = Math.Min(count, mData.Length - mUsed);
                        Buffer.BlockCopy(mData, mUsed, buffer, offset, n);
                        mUsed += n;
                        return n;
                    }
                }
                var arrived = Arrived;
                if (arrived != null) foreach (var one in loose) arrived(one.Value, one.Key);
            }
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            var end = Session.Now + mWriteTimeout / 1000.0;
            while (count > 0)
            {
                var size = count;   // whole, so that loose messages never land inside another one
                var data = new byte[size];
                Buffer.BlockCopy(buffer, offset, data, 0, size);
                lock (mGate)
                {
                    while (true)
                    {
                        if (mClosed) throw new ObjectDisposedException("connection");
                        if (mBroken != null) throw new IOException(mBroken.Message);
                        if (mOut.Waiting < Full) break;
                        if (Session.Now > end) throw new IOException("The other player's connection is too slow");
                        Wait(end);
                    }
                    mOut.Add(data, Session.Now);
                    Monitor.PulseAll(mGate);
                }
                offset += size; count -= size;
            }
        }

        protected override void Dispose(bool disposing)
        {
            var left = new List<byte[]>();
            lock (mGate)
            {
                if (mClosed) return;
                mClosed = true;
                // Like Steam, let a last goodbye out, but not through a gap.
                if (mBroken == null && mOut.Waiting < 64 * 1024) while (mOut.Any && mOut.Due < Session.Now + 1.5) left.Add(mOut.Take());
                Monitor.PulseAll(mGate);
            }
            if (disposing && left.Count > 0 && Monitor.TryEnter(mWriting, 50))
            {
                try { foreach (var data in left) mInner.Write(data, 0, data.Length); }
                catch (Exception) { }   // it is being closed anyway
                finally { Monitor.Exit(mWriting); }
            }
            if (disposing) mInner.Dispose();
            base.Dispose(disposing);
        }
    }
}
