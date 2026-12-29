// When things happen, and where they are by then. No game code here, and no clock either: whoever asks says what time it
// is, so that the tests can let a minute pass in no time.
//
// Session time is the host's stopwatch. Every message that says when something was so says it in session time. The game's own
// time can't do that: it stands still for whatever a frame takes beyond 0.1 s, and never catches up.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // What the host's stopwatch says, worked out from pings. Those that were quickest there and back say it best: the less time
    // they took, the less there is to be wrong about. The mean of several, as on bad Wi-Fi even the quickest one is up to 9 ms
    // wrong, and it is another one every few seconds: what is carried at 5 m/s then goes to and fro by 5 cm.
    public sealed class SessionClock
    {
        public const int Keep = 64, Recent = 16, Best = 8; // pings to choose from: five or six come in a second, so about 12 seconds. How many of them are the last 3 seconds, and how many of the quickest count
        public const double Slack = 0.02, Near = 0.03;     // seconds: one that took this much longer than the quickest says nothing. When the last 3 seconds say something this different, a clock was put elsewhere
        public const double Rate = 0.01, Far = 0.25;       // it goes 1% faster or slower to get there, and jumps only when this far off

        struct Ping { public double Ahead, Trip; }

        readonly object mGate = new object();              // pings come in on another thread
        readonly Queue<Ping> mPings = new Queue<Ping>();
        double mAhead, mGoal, mAsked, mTrip = -1;
        int mHeard;

        public int Jumps { get; private set; }             // for the log
        public double Trip { get { lock (mGate) return mTrip; } }     // seconds there and back, -1 before the first one
        public double Ahead { get { lock (mGate) return mAhead; } }   // of our own clock

        // A ping and its answer: sent and back by our clock, came and left by the host's.
        public void Heard(double sent, double came, double left, double back)
        {
            var trip = back - sent - (left - came);
            if (!(trip >= 0 && trip < 60)) return;
            lock (mGate)
            {
                mPings.Enqueue(new Ping { Ahead = (came - sent + (left - back)) / 2, Trip = trip });
                if (mPings.Count > Keep) mPings.Dequeue();
                var recent = mPings.Skip(mPings.Count - Recent).OrderBy(p => p.Trip).First();
                var quick = mPings.OrderBy(p => p.Trip).Take(Best).ToArray();
                mGoal = quick.Where(p => p.Trip <= quick[0].Trip + Slack).Average(p => p.Ahead); mTrip = recent.Trip;
                if (Math.Abs(mGoal - recent.Ahead) > Near) { while (mPings.Count > Recent) mPings.Dequeue(); mGoal = recent.Ahead; }
                if (++mHeard <= Recent) mAhead = mGoal;      // just connected: nothing moves here yet
                else if (Math.Abs(mGoal - mAhead) > Far) { mAhead = mGoal; Jumps++; }
            }
        }

        // The session time at this moment of our own clock. It may be asked about the past too.
        public double At(double now)
        {
            lock (mGate)
            {
                if (now > mAsked)
                {
                    var most = (now - mAsked) * Rate;
                    mAhead += Math.Max(-most, Math.Min(most, mGoal - mAhead));
                    mAsked = now;
                }
                return now + mAhead;
            }
        }
    }

    // Which session time goes with the game's own time. Bodies move by the game's time, so this is what makes a stamp fit the
    // physics step that it belongs to. A frame is noticed a little late or early, and that must not shake every stamp: small
    // differences are worked off slowly. A bigger one means that the game's time stood still.
    public sealed class FrameClock
    {
        public const double Rate = 0.02, Jump = 0.03;

        double mApart, mLast;
        bool mKnown;
        public double Lost { get; private set; }           // seconds that the game's time stood still, for the log

        // Once in every frame: its game time, and the session time when it began.
        public void Frame(double game, double session)
        {
            var apart = session - game;
            if (!mKnown || Math.Abs(apart - mApart) > Jump)
            {
                if (mKnown && apart > mApart) Lost += apart - mApart;
                mApart = apart; mKnown = true;
            }
            else
            {
                var most = Math.Max(0, game - mLast) * Rate;
                mApart += Math.Max(-most, Math.Min(most, apart - mApart));
            }
            mLast = game;
        }

        // As soon as it is known that a frame took longer than the game lets its own time go on: the physics steps that make up
        // for that frame come before Frame is called again.
        public void Skip(double seconds) { if (mKnown && seconds > 0) { mApart += seconds; Lost += seconds; } }

        public double At(double game) { return game + mApart; }
        public void Restart() { mKnown = false; Lost = 0; }   // another session, so another clock
    }

    // Which way something is turned.
    public struct Rot
    {
        public double X, Y, Z, W;
        public Rot(double x, double y, double z, double w) { X = x; Y = y; Z = z; W = w; }

        // How far something turns that spins like this, in radians a second.
        public static Rot By(Vec spin, double seconds)
        {
            double x = spin.X, y = spin.Y, z = spin.Z, fast = Math.Sqrt(x * x + y * y + z * z);
            if (fast < 1e-9) return new Rot(0, 0, 0, 1);
            var half = fast * seconds / 2; var s = Math.Sin(half) / fast;
            return new Rot(x * s, y * s, z * s, Math.Cos(half));
        }

        public Rot Back { get { return new Rot(-X, -Y, -Z, W); } }

        public static Rot operator *(Rot a, Rot b)
        {
            return new Rot(a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                           a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
        }

        public Vec Of(Vec v)
        {
            double tx = 2 * (Y * v.Z - Z * v.Y), ty = 2 * (Z * v.X - X * v.Z), tz = 2 * (X * v.Y - Y * v.X);
            return new Vec((float)(v.X + W * tx + Y * tz - Z * ty), (float)(v.Y + W * ty + Z * tx - X * tz), (float)(v.Z + W * tz + X * ty - Y * tx));
        }

        // The way it has to turn, and by how many radians, to be turned like this.
        public double Angle(out Vec axis)
        {
            var s = W < 0 ? -1 : 1;                        // the short way round
            var sin = Math.Sqrt(X * X + Y * Y + Z * Z);
            axis = sin < 1e-9 ? new Vec(0, 1, 0) : new Vec((float)(s * X / sin), (float)(s * Y / sin), (float)(s * Z / sin));
            return sin < 1e-9 ? 0 : 2 * Math.Atan2(sin, s * W);
        }
    }

    // How a number was spread since the last look, for the log: what most of them stayed under, and the worst. It counts in
    // steps, so that adding one costs next to nothing.
    public sealed class Spread
    {
        readonly double mStep;
        readonly int[] mCounts;
        public int Count { get; private set; }
        public double Most { get; private set; }

        public Spread(double step, int steps) { mStep = step; mCounts = new int[steps]; }

        public void Add(double value)
        {
            if (!(value >= 0)) value = 0;
            lock (mCounts)
            {
                mCounts[(int)Math.Min(mCounts.Length - 1, value / mStep)]++;
                Count++;
                Most = Math.Max(Most, value);
            }
        }

        // What this share of them stayed under, to the nearest step.
        public double Under(double share)
        {
            lock (mCounts)
            {
                var left = share * Count;
                for (var i = 0; i < mCounts.Length - 1; i++) if ((left -= mCounts[i]) <= 0) return Math.Min(Most, (i + 1) * mStep);
                return Most;
            }
        }

        public int Over(double value) { lock (mCounts) return mCounts.Skip((int)Math.Ceiling(value / mStep - 1e-9)).Sum(); }

        public void Clear() { lock (mCounts) { Array.Clear(mCounts, 0, mCounts.Length); Count = 0; Most = 0; } }

        // In milliseconds: typical, worst 2% and worst.
        public string Ms() { return Count == 0 ? "none" : (Under(0.5) * 1000).ToString("F0") + "/" + (Under(0.98) * 1000).ToString("F0") + "/" + (Most * 1000).ToString("F0") + " ms"; }
    }
}
