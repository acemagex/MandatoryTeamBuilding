// The clocks, the maths of movement, and which news to believe. At made-up times, except where two real sessions talk.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("timeline")]
        static void TimelineTests()
        {
            Test("the session's clock is found from pings", ClockFromPings);
            Test("the session's clock goes on evenly", ClockEvenly);
            Test("the game's time gets its session time", FrameTime);
            Test("a part goes on around the middle of its body", AroundTheMiddle);
            Test("numbers for the log are spread right", Spreading);
            Test("nothing goes back to older news", OnlyNewer);
            Test("which parts a group has, and since when", SinceWhen);
            Test("a change isn't made until its pieces are out", PiecesOut);
            Test("nothing is said of a group while it comes apart, but not for ever", ComingApart);
            Test("recordings of two PCs are compared", Recordings);
            Test("and with other values in the middle, each on its own", OtherValues);
        }

        // These wait for real seconds to pass.
        [Group("pings")]
        static void PingTests()
        {
            Test("both PCs tell the same time", SameTime);
            Test("the time and the ping come soon, and messages keep when they came in", SoonKnown);
            Test("the connection knows best when a message came in", WhenItCameIn);
        }

        // The host's stopwatch is 5000 s ahead of ours. seconds: how long to go on, with ways of 20 to 60 ms.
        // often: how many of them have that longer way out.
        static SessionClock Pinged(Random random, double seconds, double ahead, double drift, double longer, out double worst, double often = 1)
        {
            var clock = new SessionClock(); worst = 0;
            for (var t = 0.0; t < seconds; t += 0.2)
            {
                double there = 0.02 + random.NextDouble() * 0.04 + (random.NextDouble() < often ? longer : 0), back = 0.02 + random.NextDouble() * 0.04;
                Func<double, double> host = w => ahead + w * (1 + drift);
                clock.Heard(t, host(t + there), host(t + there + 0.003), t + there + 0.003 + back);
                if (t > 4) worst = Math.Max(worst, Math.Abs(clock.At(t + 0.2) - host(t + 0.2)));
            }
            return clock;
        }

        static void ClockFromPings()
        {
            double worst;
            var clock = Pinged(new Random(1), 60, 5000, 0, 0, out worst);
            Check(worst < 0.02 && clock.Jumps == 0 && clock.Trip > 0.04 && clock.Trip < 0.08, "off by " + worst + ", trip " + clock.Trip);
            clock = Pinged(new Random(2), 600, -5000, 0.0002, 0, out worst);
            Check(worst < 0.021 && clock.Jumps == 0, "with drift, off by " + worst + ", " + clock.Jumps + " jumps");
            clock = Pinged(new Random(3), 60, 5000, 0, 0.1, out worst);
            Check(worst > 0.03 && worst < 0.07, "a way that is longer than the other shows as half of that: " + worst);
            clock = Pinged(new Random(6), 60, 5000, 0, 0.2, out worst, 0.5);   // half of them wait behind something else on the way out: the quick ones know better
            Check(worst < 0.021 && clock.Jumps == 0, "the slow ones were believed: off by " + worst);
            var fresh = new SessionClock();
            Check(fresh.Trip < 0, "a trip before the first ping");
            fresh.Heard(10, 200, 200.5, 12.5);
            fresh.Heard(10, 200, 200, 9); fresh.Heard(10, double.NaN, 200, 11); fresh.Heard(10, 200, 200, double.PositiveInfinity);   // back before it left, and no numbers at all
            Check(fresh.Trip == 2 && fresh.Ahead == 189, "nonsense was believed: " + fresh.Trip + ", " + fresh.Ahead);
        }

        // Even while it corrects itself it never stands still, runs back, or hurries by more than 1%.
        static void ClockEvenly()
        {
            var random = new Random(4);
            var clock = new SessionClock(); var last = 0.0;
            for (var i = 0; i < 6000; i++)
            {
                var t = i * 0.01;
                if (i % 20 == 0) { double there = 0.03 + random.NextDouble() * 0.2, back = 0.03 + random.NextDouble() * 0.01; clock.Heard(t - there - back, t - back + 70, t - back + 70, t); }
                var now = clock.At(t);
                if (i > 500) Check(now - last > 0.0098 && now - last < 0.0102, "a step of " + (now - last) + " at " + t);
                last = now;
            }
            Check(clock.Jumps == 0, "jumped");
            for (var i = 0; i < SessionClock.Keep; i++) { var t = 60 + i * 0.2; clock.Heard(t, t + 80, t + 80, t); }   // the host's PC slept
            Check(clock.Jumps == 1 && Math.Abs(clock.At(64) - 144) < 0.001, "didn't follow a jump");
        }

        // The game's time stands still for whatever a frame takes beyond 0.1 s.
        static void FrameTime()
        {
            var random = new Random(5);
            var frames = new FrameClock(); double game = 0, real = 100, before = 100, worst = 0;
            for (var i = 0; i < 20000; i++)
            {
                var took = i % 3000 == 2999 ? 0.5 : 0.007 + random.NextDouble() * 0.002;
                real += took; game += Math.Min(took, 0.1);
                var seen = real + random.NextDouble() * 0.001;   // read a little late
                frames.Skip(seen - before - 0.1);
                before = seen;
                if (i > 0) worst = Math.Max(worst, Math.Abs(frames.At(game) - real));   // already in the physics steps, which come first
                frames.Frame(game, seen);
                worst = Math.Max(worst, Math.Abs(frames.At(game) - real));
            }
            Check(worst < 0.003, "off by " + worst);
            Near(frames.Lost, 6 * 0.4, 0.02, "time lost");
            real += 3; frames.Frame(game, real);   // the game was paused, and nobody said so
            Near(frames.At(game), real, 1e-9, "after a pause"); Near(frames.Lost, 6 * 0.4 + 3, 0.02, "time lost with the pause");
            frames.Restart(); frames.Frame(5, 7000);
            Check(frames.Lost == 0 && frames.At(6) == 7001, "a new session");
        }

        // A record names a part, and a path goes through the middle of its body.
        static void AroundTheMiddle()
        {
            var turn = Rot.By(new Vec(0.4f, 1.1f, -0.3f), 1);
            var move = new Move { Part = 1, Parts = 2, At = new Vec(10, 20, 30), Qx = (float)turn.X, Qy = (float)turn.Y, Qz = (float)turn.Z, Qw = (float)turn.W, Speed = new Vec(1, -2, 0.5f), Spin = new Vec(0.9f, -0.4f, 1.2f), Middle = new Vec(3, -4, 1), Shape = 6 };
            var middle = move.At.Add(turn.Of(move.Middle)); var begins = Travel.Stance(move, 5, 2); begins.Drag = 0;
            Check(begins.Time == 5 && begins.By == 2 && begins.Shape == 6 && begins.At.Minus(middle).Size() < 0.00001, "the path doesn't begin in its middle");
            foreach (var seconds in new[] { 0.0, 0.1, 0.4, 0.8 })
            {
                var then = Travel.Record(begins.Carried(seconds), 1, 2, 0); var itsTurn = new Rot(then.Qx, then.Qy, then.Qz, then.Qw);
                var its = then.At.Add(itsTurn.Of(then.Middle));
                Check(its.Minus(new Vec((float)(middle.X + seconds), (float)(middle.Y - 2 * seconds), (float)(middle.Z + 0.5 * seconds))).Size() < 0.0001, "the middle doesn't go straight after " + seconds);
                Vec axis; Near((itsTurn * turn.Back).Angle(out axis), Math.Sqrt(0.81 + 0.16 + 1.44) * seconds, 0.0001, "turned");
            }
            // There and back in a message, and the same in many small steps.
            var back = Travel.Record(begins, 1, 2, 3); Check(back.At.Minus(move.At).Size() < 0.00001 && back.Turn == 3 && back.Shape == 6 && back.Parts == 2, "changed on the way");
            var steps = begins; for (var i = 0; i < 100; i++) steps = steps.Carried(0.004);
            Check(steps.Named.Minus(begins.Carried(0.4).Named).Size() < 0.001, "small steps end elsewhere");
            Check(begins.Carried(0.3).Carried(-0.3).Named.Minus(begins.Named).Size() < 0.001, "and back");
        }

        static void Spreading()
        {
            var spread = new Spread(0.001, 100);
            Check(spread.Ms() == "none" && spread.Under(0.5) == 0, "empty");
            for (var i = 1; i <= 1000; i++) spread.Add(i <= 970 ? 0.0105 : 0.0505);
            spread.Add(3); spread.Add(-1); spread.Add(double.NaN);
            Check(spread.Count == 1003 && spread.Most == 3, "count or most");
            Near(spread.Under(0.5), 0.011, 1e-9, "typical"); Near(spread.Under(0.98), 0.051, 1e-9, "worst 2%");
            Check(spread.Over(0.05) == 31 && spread.Over(0.011) == 31 && spread.Over(0) == 1003, "over: " + spread.Over(0.05));
            Check(spread.Ms() == "11/51/3000 ms", spread.Ms());
            spread.Clear();
            Check(spread.Count == 0 && spread.Most == 0 && spread.Over(0) == 0, "not cleared");
        }

        static void OnlyNewer()
        {
            var news = new News();
            Check(news.Newest(3, 0, 10, true) && news.Newest(3, 0, 10.1, true), "in order");
            Check(!news.Newest(3, 0, 10.05, true) && news.Late == 1, "overtaken");
            Check(news.Newest(3, 1, 10.05, true) && news.Newest(4, 0, 10.05, true), "another player's, or another part's");
            Check(!news.Newest(3, 0, 1, true) && !news.Newest(3, 0, 9, false) && news.Newest(3, 0, 1, false), "a clock that starts again is believed only in what has to arrive");
        }

        static void SinceWhen()
        {
            var shapes = new Shapes(); double since;
            Func<ulong[], List<ulong>> list = l => l.ToList();
            Check(shapes.See(3, list(new ulong[] { 3, 5, 9 }), 0, 1, out since) == 0 && since == 1, "new");
            Check(shapes.See(3, list(new ulong[] { 9, 3, 5 }), 4, 2, out since) == 0 && since == 1, "another order isn't another group");
            Check(shapes.See(3, list(new ulong[] { 3, 5 }), 4, 3, out since) == 4 && since == 3, "a part less");
            Check(shapes.See(3, list(new ulong[] { 3, 6 }), 5, 4, out since) == 5 && since == 4, "another part");
            Check(shapes.See(9, list(new ulong[] { 9 }), 5, 4, out since) == 5, "the piece that came off");
            Check(shapes.See(3, list(new ulong[] { 3, 6 }), 8, 9, out since) == 5 && since == 4, "nothing happened to it");
        }

        static void PiecesOut()
        {
            var made = new Progress(); made.Restart(4);
            Check(!made.Look(10, false) && made.Made == 4, "nothing began");
            made.Start(5, 10);
            Check(!made.Look(11, true) && !made.Look(30, true) && made.Made == 4, "the cut isn't out yet");
            made.Cut(31);
            Check(!made.Look(32, false) && made.Look(31 + Progress.Frames, false) && made.Made == 5, "a few frames after it is out");
            // A cut that began after another was finished: that one counts, whatever the new one does.
            made.Start(6, 40); made.Start(7, 41);
            Check(made.Look(43, true) && made.Made == 6 && !made.Look(60, true) && made.Look(61, false) && made.Made == 7, "two in a row: " + made.Made);
            // The next change begins in the very frame that the pieces come out, and doesn't make the cut any more finished.
            made.Start(8, 70); made.Cut(75); made.Start(9, 75);
            Check(!made.Look(75, false) && !made.Look(74 + Progress.Frames, false) && made.Made == 7, "done before its pieces had settled, as something else came after it: " + made.Made);
            Check(made.Look(75 + Progress.Frames, false) && made.Made == 9, "and then both: " + made.Made);
            // One quick cut after another: each is finished in its turn, however many follow. Here two are always still settling.
            for (var i = 0; i < 9; i++) { made.Start(10 + i, 100 + 2 * i); made.Cut(101 + 2 * i); made.Look(101 + 2 * i, false); Check(made.Made == Math.Max(9, 8 + i), "in a row of cuts, " + made.Made + " finished after cut " + (10 + i)); }
            made.Start(30, 170); made.Restart(0);
            Check(!made.Look(99, false) && made.Made == 0, "another ship");
        }

        static void ComingApart()
        {
            var apart = new Unsettled<string>();
            Check(!apart.Has("a") && !apart.Look(5), "nothing happened");
            apart.Add("a", 10);
            Check(apart.Has("a") && !apart.Has("b") && !apart.Look(9 + Progress.Frames) && apart.Has("a"), "too early");
            apart.Add("a", 12);   // cut again before it is done
            Check(!apart.Look(10 + Progress.Frames) && apart.Has("a"), "done, though it was cut again meanwhile");
            Check(apart.Look(12 + Progress.Frames) && !apart.Has("a") && apart.Count == 0, "not done");
            apart.Add("b", 20); apart.Told(); Check(apart.Has("b"), "told about something that was still coming apart");
            Check(apart.Look(20 + Progress.Frames) && !apart.Has("b"), "not done after it was left out");
            apart.Told(); Check(apart.Count == 0, "told, and still remembered");
            apart.Add("b", 30); apart.Clear(); Check(!apart.Has("b"), "another ship");

            // On a fast PC there are many frames between two tellings. As long as none was missed, every cut gets its whole silence.
            const int most = Unsettled<string>.Most;
            foreach (var every in new[] { 1, most - 1 })
            {
                for (var frame = 0; frame < most; frame++) { apart.Look(frame); if (frame % every == 0) apart.Add("b", frame); }
                apart.Look(most);
                Check(apart.Has("b"), "cut every " + every + " frames, and told a frame after the last one");
                apart.Clear();
            }

            // Something that changes again and again, while movement is only told every few frames. The change comes before or after that in its frame.
            foreach (var first in new[] { true, false })
                for (var every = 1; every <= 5; every++)
                    for (var telling = 1; telling <= 15; telling++)
                    {
                        int last = 0, longest = 0;
                        for (var frame = 1; frame <= 600; frame++)
                        {
                            if (first && frame % every == 0) apart.Add("c", frame);
                            apart.Look(frame);
                            if (frame % telling == 0) { if (!apart.Has("c")) { longest = Math.Max(longest, frame - last); last = frame; } apart.Told(); }
                            if (!first && frame % every == 0) apart.Add("c", frame);
                        }
                        longest = Math.Max(longest, 600 - last);
                        Check(longest < most + 2 * telling, "changing every " + every + " frames and told every " + telling + ", nothing was said for " + longest);
                        apart.Clear();
                    }
        }

        static void Recordings()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ShipCoop-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                string one = Path.Combine(folder, "one.csv"), two = Path.Combine(folder, "two.csv");
                using (Recording a = new Recording(one, 0, "1"), b = new Recording(two, 1, "1"))
                {
                    Check(a.Due(5) && !a.Due(5.01) && a.Due(5.02), "how often");
                    Check(!a.Due(5 + Recording.Longest + 1) && a.Full && !a.Due(6), "no end to it");
                    for (var i = 0; i < 500; i++)
                    {
                        var t = 5000 + i * 0.02;
                        a.Add(t, Recording.Group(0xAB), true, new Vec((float)(i * 0.04), 1, -2.5f), 0, 0, 0, 1);   // 2 m/s
                        b.Add(t, Recording.Group(0xAB), false, new Vec((float)(i * 0.04 - 0.12), 1, -2.5f), 0, 0, 0, 1);   // 60 ms behind
                        b.Add(t, Recording.Player(1), true, new Vec(1, 1, (float)Math.Sin(i * 0.02)), 0, 0, 0, 1);
                    }
                }
                File.AppendAllText(two, "5010.0000,Gab,0,1");   // the game was closed in the middle of a line
                var said = new StringWriter(); var console = Console.Out; int result;
                Console.SetOut(said); try { result = Score.Compare(one, two); } finally { Console.SetOut(console); }
                Check(result == 0 && said.ToString().Contains("A to B Gab") && said.ToString().Contains("   60 ms ") && !said.ToString().Contains("P1"), "compared: " + said);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        // Somebody turns a value in the middle: what came before and after it stands in a table each.
        static void OtherValues()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ShipCoop-test-" + Guid.NewGuid().ToString("N")); var console = Console.Out;
            try
            {
                string one = Path.Combine(folder, "one.csv"), two = Path.Combine(folder, "two.csv"), old = Path.Combine(folder, "old.csv");
                using (Recording a = new Recording(one, 0, "1"), b = new Recording(two, 1, "1"), c = new Recording(old, 1, "1"))
                {
                    a.Values(5000, ""); b.Values(5000.5, "");
                    for (var i = 0; i < 2000; i++)
                    {
                        var t = 5000 + i * 0.02;
                        if (i == 1000) a.Values(t, "grapple.pull=9");
                        if (i == 1005) b.Values(t, "grapple.pull=9");
                        var late = i < 1005 ? 0.06 : i < 1500 ? 0.3 : 0.12;   // it settles within ten seconds
                        a.Add(t, Recording.Group(0xAB), true, new Vec((float)(i * 0.04), 1, -2.5f), 0, 0, 0, 1);   // 2 m/s
                        foreach (var to in new[] { b, c }) to.Add(t, Recording.Group(0xAB), false, new Vec((float)(i * 0.04 - late * 2), 1, -2.5f), 0, 0, 0, 1);
                    }
                }
                Func<string, string[]> compared = with =>
                {
                    var said = new StringWriter(); int result;
                    Console.SetOut(said); try { result = Score.Compare(one, with); } finally { Console.SetOut(console); }
                    Check(result == 0, "it found nothing: " + said);
                    return said.ToString().Split('\n').Select(l => l.TrimEnd()).Where(l => l.StartsWith("Values") || l.StartsWith("Which") || l.StartsWith("For") || l.StartsWith("A to B")).ToArray();
                };
                var lines = compared(two);
                Check(lines.Length == 4 && lines[0] == "Values: all as usual, from 0 s to 20 s" && lines[1].Contains("   60 ms     0/   0 mm")
                    && lines[2] == "Values: grapple.pull=9, from 20 s to the end, without the first 10 s" && lines[3].Contains("  120 ms     0/   0 mm"), "a table each: " + string.Join(" / ", lines));
                lines = compared(old);
                Check(lines.Length == 2 && lines[0] == "Which values counted isn't written down in both of them", "with one of an older version: " + string.Join(" / ", lines));
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        // ---- Two real sessions. The joining PC's stopwatch is made to be ten minutes ahead of the host's.

        static Session JoinAhead(string rough)
        {
            var settings = Make(false);
            settings.Rough = Rough.Parse(rough + " drift=1000"); settings.Rough.Start = Session.Now - 600000;
            return new Session(settings);
        }

        static void SameTime()
        {
            using (var host = new Session(Make(true)))
            using (var join = JoinAhead("ping=80 wobble=20 loss=2 uneven=10"))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                var worst = 0.0;
                for (var i = 0; i < 80; i++)
                {
                    Thread.Sleep(50);
                    var now = Session.Now; var off = Math.Abs(host.At(now) - join.At(now));
                    if (i > 20) worst = Math.Max(worst, off - join.HostClock.Trip / 2);   // more can't be known: the whole trip may have been in one way
                }
                Check(worst < 0.01, "apart by " + worst + " s more than half a trip");
                Check(join.HostClock.Ahead < -590, "the test's clocks are the same: " + join.HostClock.Ahead);
                Check(host.HostClock == null && host.Others().Single().PingMs >= 80 && join.Others().Single().PingMs >= 80, "pings " + host.Others().Single().PingMs + ", " + join.Others().Single().PingMs);
            }
        }

        // A connection that knows when its messages came in, as Steam's does: before somebody got round to reading them.
        sealed class LateLook : MemoryStream, ILoose
        {
            readonly Stream mInner; public double Late;
            public LateLook(Stream inner) { mInner = inner; }
            public void SendLoose(byte[] frame) { mInner.Write(frame, 0, frame.Length); }   // the other side is a home network's, where they go among the rest
            public Action<byte[], double> Arrived { get; set; }
            public double CameIn { get; private set; }
            public bool Apart => false;
            public int Ahead => 0;
            public override int ReadTimeout { get { return mInner.ReadTimeout; } set { mInner.ReadTimeout = value; } }
            public override int WriteTimeout { get { return mInner.WriteTimeout; } set { mInner.WriteTimeout = value; } }
            public override int Read(byte[] buffer, int offset, int count) { var n = mInner.Read(buffer, offset, count); CameIn = Session.Now - Late; return n; }
            public override void Write(byte[] buffer, int offset, int count) { mInner.Write(buffer, offset, count); }
            protected override void Dispose(bool disposing) { mInner.Dispose(); base.Dispose(disposing); }
        }

        sealed class LateDoor : Door
        {
            public LateLook Last;
            public override Stream Open(Action<string> status) { return Last = new LateLook(new System.Net.Sockets.TcpClient("127.0.0.1", sPort).GetStream()); }
            public override void Close() { }
        }

        static void WhenItCameIn()
        {
            var door = new LateDoor(); var settings = Make(false); settings.Door = door;
            using (var host = new Session(Make(true)))
            using (var join = new Session(settings))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                door.Last.Late = 3;
                host.SendLoose(Msg.Moves, new byte[3]); Wait(() => join.Unread.Count > 0, "for the first"); host.Send(Msg.Gone, new byte[3]);
                foreach (var kind in new[] { Msg.Moves, Msg.Gone }) { var at = Next(join, kind).At; var late = Session.Now - at; Check(late >= 3, kind + ": " + late + " s ago, though the connection said 3"); }
            }
        }

        static void SoonKnown()
        {
            using (var host = new Session(Make(true)))
            using (var join = JoinAhead("ping=60"))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                var now = Session.Now;
                Check(join.HostClock.Trip > 0 && Math.Abs(host.At(now) - join.At(now)) < join.HostClock.Trip, "not known on connecting: " + (host.At(now) - join.At(now)));
                host.SendLoose(Msg.Moves, new byte[3]);
                Thread.Sleep(400);   // a busy frame here
                var frame = Next(join, Msg.Moves);
                Check(Session.Now - frame.At > 0.2, "marked as if it had just come in");
            }
        }
    }
}
