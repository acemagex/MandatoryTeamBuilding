// The numbers that became dials: as usual they give exactly what the constants gave, and turned they do what their sentence says.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("tuned")]
        static void TunedGroup()
        {
            Test("as usual, everything is as it was with the constants", TunedTests.AsBefore);
            Test("tapping free takes as long as the dials say", TunedTests.Taps);
            Test("the tether and the push do what their dials say", TunedTests.Pulls);
            Test("both ends of every number give a speed that can be used", TunedTests.Ends);
        }
    }

    static class TunedTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        // Mashing the key as it was before the dials.
        sealed class OldStruggle
        {
            readonly Queue<double> mTaps = new Queue<double>();
            double mNow;
            public double Progress;
            public void Tap() { mTaps.Enqueue(mNow); }
            public void Step(double seconds)
            {
                mNow += seconds;
                while (mTaps.Count > 0 && mNow - mTaps.Peek() > 1) mTaps.Dequeue();
                var speed = mTaps.Count < 2 ? -0.05 : 1 / 6.0 + (0.5 - 1 / 6.0) * Math.Min(1, (mTaps.Count - 2) / 6.0);
                Progress = Math.Max(0, Math.Min(1, Progress + speed * seconds));
            }
        }

        static void Turn(Dial dial, float value) { var refused = Dials.List.Turn(dial, value); Check(refused == null, dial.Key + " at " + value + " was refused: " + refused); }
        static void Usual() { Dials.List.Reset(); foreach (var dial in Dials.List.All) Check(dial.Now == dial.Usual, dial.Key + " isn't back"); }

        public static void AsBefore()
        {
            Usual();
            foreach (var taps in new[] { 0.5, 1.5, 2, 2.5, 3, 5, 8, 12 })
            {
                Struggle now = new Struggle(); var old = new OldStruggle(); var next = 0.0;
                for (var t = 0.0; t < 12; t += 1 / 60.0)
                {
                    if (t < 9 && t >= next) { now.Tap(); old.Tap(); next += 1 / taps; }   // and the last three seconds without
                    now.Step(1 / 60.0); old.Step(1 / 60.0);
                    Check(Math.Abs(now.Progress - old.Progress) < 1e-9, taps + " taps per second after " + t.ToString("F2") + " s: " + now.Progress + ", it was " + old.Progress);
                }
            }
            foreach (var most in new[] { 0f, 10, 30 })
                foreach (var charge in new[] { 0f, 0.3f, 1, 2, -1 })
                    Check(Launch.SpeedAt(most, charge) == most * (0.5f + 0.5f * (charge >= 1 ? 1 : charge > 0 ? charge : 0)), "a push at " + charge);
            foreach (var far in new[] { 0f, 1.5f, 1.6f, 4, 79 })
                foreach (var going in new[] { -3f, 0, 5, 20 })
                    foreach (var strength in new[] { 0f, 0.5f, 1, 2 })
                    {
                        var missing = Math.Min(8 * strength, (far - 1.5f) * 1.5f) - going;
                        Check(Leash.PullAt(far, going, strength, 0.02f) == (far <= 1.5f || missing <= 0 ? 0 : Math.Min(missing / 0.02f, 6 * strength)), "the tether at " + far + " m, " + going + " m/s, " + strength);
                    }
        }

        // Seconds until free at this many taps each second, or 0 if never within two minutes.
        static double Escape(double taps)
        {
            var s = new Struggle(); var next = 0.0;
            for (var t = 0.0; t < 120; t += 1 / 60.0) { if (t >= next) { s.Tap(); next += 1 / taps; } if (s.Step(1 / 60.0)) return t; }
            return 0;
        }

        public static void Taps()
        {
            Usual();
            try
            {
                var g = new { Slow = Dials.Grapple.TapsSlow, Fast = Dials.Grapple.TapsFast, FreeSlow = Dials.Grapple.FreeSlow, FreeFast = Dials.Grapple.FreeFast };
                Turn(g.FreeSlow, 20); Turn(g.FreeFast, 10);
                double fast = Escape(9), slow = Escape(2.05);
                Check(fast >= 10 && fast < 11.5, "at the fastest it took " + fast + " s, and 10 was asked for");   // the taps of one second have to come first
                Check(slow > 17 && slow < 22, "at the slowest it took " + slow + " s, and 20 was asked for");
                Turn(g.Slow, 5);
                Check(Escape(4) == 0, "free with four taps per second, though five are the least");
                Check(Escape(6.5) > 0, "not free with six");
                Check(Dials.List.Turn(g.Fast, 4) != null && g.Fast.Now == 8, "the fastest below the slowest was let through");
                Check(Dials.List.Turn(g.FreeFast, 20) == null && Dials.List.Turn(g.FreeSlow, 19) != null, "free sooner with slower taps was let through");
                Usual();
                // What is lost without tapping: 50% per second empties half of it in one.
                var s = new Struggle(); for (var i = 0; i < 8; i++) s.Tap(); for (var i = 0; i < 60; i++) s.Step(1 / 60.0);
                var had = s.Progress; Turn(Dials.Grapple.Drain, 50); for (var i = 0; i < 31; i++) s.Step(1 / 60.0);
                Check(had > 0.4 && Math.Abs(had - s.Progress - 0.25) < 0.05, "half a second without tapping went from " + had + " to " + s.Progress);
            }
            finally { Usual(); }
        }

        public static void Pulls()
        {
            Usual();
            try
            {
                Turn(Dials.Tether.Slack, 5); Check(Leash.PullAt(5, 0, 1, 0.02f) == 0 && Leash.PullAt(5.5f, 0, 1, 0.02f) > 0, "slack at 5 m");
                Turn(Dials.Tether.Pull, 2); Check(Leash.PullAt(40, 0, 1, 0.02f) == 2 && Leash.PullAt(40, 0, 2, 0.02f) == 4, "a pull of 2");
                Turn(Dials.Tether.Fastest, 3); Check(Leash.PullAt(40, 2.9f, 1, 0.02f) > 0 && Leash.PullAt(40, 3, 1, 0.02f) == 0, "no faster than 3");
                Turn(Dials.Tether.Eager, 0.5f); Check(Leash.PullAt(7, 0.9f, 1, 0.02f) > 0 && Leash.PullAt(7, 1, 1, 0.02f) == 0, "two metres too far, half a metre per second for each");
                Turn(Dials.Tether.Slack, 10); Check(Dials.List.Turn(Dials.Tether.Longest, 10) != null, "a tether that lets go before it pulls was let through");
                Turn(Dials.Throw.Tap, 0); Check(Launch.SpeedAt(10, 0) == 0 && Launch.SpeedAt(10, 0.5f) == 5 && Launch.SpeedAt(10, 1) == 10, "nothing for a tap");
                Turn(Dials.Throw.Tap, 100); Check(Launch.SpeedAt(10, 0) == 10 && Launch.SpeedAt(10, 1) == 10, "all of it for a tap");
            }
            finally { Usual(); }
        }

        static IEnumerable<float> Both(Dial dial) { yield return dial.Least; yield return dial.Most; }

        public static void Ends()
        {
            Usual();
            try
            {
                foreach (var slack in Both(Dials.Tether.Slack)) foreach (var pull in Both(Dials.Tether.Pull)) foreach (var fastest in Both(Dials.Tether.Fastest)) foreach (var eager in Both(Dials.Tether.Eager))
                {
                    Turn(Dials.Tether.Slack, slack); Turn(Dials.Tether.Pull, pull); Turn(Dials.Tether.Fastest, fastest); Turn(Dials.Tether.Eager, eager);
                    foreach (var far in new[] { 0f, 1, 20, 500 }) foreach (var going in new[] { -50f, 0, 50 }) foreach (var strength in Both(Dials.Tether.Strength))
                    { var a = Leash.PullAt(far, going, strength / 100, 0.02f); Check(a >= 0 && a <= pull * strength / 100, "a pull of " + a + ", and " + pull + " was the most"); }
                }
                foreach (var tap in Both(Dials.Throw.Tap)) foreach (var speed in Both(Dials.Throw.Speed)) foreach (var charge in new[] { 0f, 0.5f, 1, float.NaN })
                { Turn(Dials.Throw.Tap, tap); var push = Launch.SpeedAt(speed, charge); Check(push >= 0 && push <= speed, "a push of " + push); Launch.From(new Launch { Victim = 1, Way = new Vec(0, 0, 1), Speed = push }.ToBytes()); }
                // From the quickest to get free to the hardest: it always ends, and never goes over the edge.
                foreach (var hard in new[] { false, true })
                {
                    Usual();
                    if (hard) { Turn(Dials.Grapple.TapsFast, 15); Turn(Dials.Grapple.TapsSlow, 5); Turn(Dials.Grapple.FreeSlow, 30); Turn(Dials.Grapple.FreeFast, 20); Turn(Dials.Grapple.Drain, 50); }
                    else { Turn(Dials.Grapple.TapsSlow, 1); Turn(Dials.Grapple.TapsFast, 3); Turn(Dials.Grapple.FreeFast, 0.5f); Turn(Dials.Grapple.FreeSlow, 1); Turn(Dials.Grapple.Drain, 0); }
                    var free = Escape(15); Check(free > 0 && free < (hard ? 23 : 1), "free after " + free + " s");
                }
            }
            finally { Usual(); }
        }
    }
}
