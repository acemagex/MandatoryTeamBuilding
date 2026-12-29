// The paths, the moment that is shown, the news, and the steering, each by itself. JudgeTimelineTests.cs plays them together.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("paths")]
        static void Paths()
        {
            Test("silence means that it goes on", PathSilence);
            Test("without any word it slows down and waits", PathGuess);
            Test("between two states", PathCurve);
            Test("a knock doesn't swing out", PathKnock);
            Test("the last moment before a knock is known without being sent", PathBeforeKnock);
            Test("another PC takes over", PathOwners);
            Test("news about a piece that isn't made here yet", PathShapes);
            Test("late news doesn't make it jump", PathLate);
            Test("something put elsewhere doesn't slide there", PathPut);
            Test("their clock was put back", PathAgain);
            Test("drag is that of the game's physics", PathDrag);
            Test("a piece goes on as the whole did", PathPiece);
            Test("what flies freely changes hands without a jerk", PathHanded);
        }

        static Stance Moving(double time, double x, double speed, bool coasts = false, int by = 0, int shape = 0, float drag = 0)
        {
            return new Stance { Time = time, At = new Vec((float)x, 0, 0), Turn = Sums.Straight, Speed = new Vec((float)speed, 0, 0), Coasts = coasts, By = (byte)by, Shape = shape, Drag = drag };
        }

        static double Shows(Course path, double time, double heard, int made = 0)
        {
            Stance s;
            Check(path.At(time, heard, made, out s), "nothing is known at " + time);
            return s.Named.X + path.Off.X;
        }

        static void Equal(double value, double should, double most, string what) { Check(Math.Abs(value - should) <= most, what + ": " + value + ", should be " + should); }

        static void PathSilence()
        {
            var path = new Course();
            path.Add(Moving(10, 0, 5, true, drag: Stance.PartDrag), 0);
            Stance s;
            path.At(11.9, 12, 0, out s);
            Equal(s.At.X, Moving(10, 0, 5, true, drag: Stance.PartDrag).Carried(1.9).At.X, 1e-4, "place after 1.9 s of silence");
            // The same for something that is pushed: the PC that moves it would have said so.
            var held = new Course();
            held.Add(Moving(10, 0, 5), 0);
            Equal(Shows(held, 11, 11.02), 5, 1e-4, "held, after 1 s of silence");
        }

        static void PathGuess()
        {
            var held = new Course(); held.Add(Moving(10, 0, 5), 0);
            Equal(Shows(held, 10.15, 10), 0.75, 1e-4, "held, 0.15 s without a word");
            Equal(Shows(held, 11, 10), 5 * 0.2, 1e-4, "held, 1 s without a word");   // 0.15 s in full, and half of the last 0.1
            var free = new Course(); free.Add(Moving(10, 0, 5, true), 0);
            Equal(Shows(free, 10.9, 10), 4.5, 1e-4, "coasting, 0.9 s without a word");
            Equal(Shows(free, 13, 10), 5 * 2.45, 1e-3, "coasting, 3 s without a word");
        }

        static void PathCurve()
        {
            // Pushed with 8 m/s2: exact between the states too.
            var path = new Course(); Func<double, double> x = t => 4 * t * t;
            for (var i = 0; i < 10; i++) path.Add(Moving(i * 0.04, x(i * 0.04), 8 * i * 0.04), i * 0.04 - 0.04);
            for (var t = 0.0; t < 0.36; t += 0.003) Equal(Shows(path, t, 0.36), x(t), 0.0005, "at " + t);
            // Turning, seen from a part that is 5 m from the middle.
            var spin = new Vec(0.5f, 0.6f, 1.28f); var turning = new Course(); var turn = Rot.By(new Vec(1, 0.5f, 0), 1); var middle = new Vec(-4, -3, 0);
            for (var i = 0; i < 10; i++) turning.Add(new Stance { Time = i * 0.04, Turn = Rot.By(spin, i * 0.04) * turn, Spin = spin, Middle = middle }, i * 0.04 - 0.04);
            for (var t = 0.0; t < 0.36; t += 0.003)
            {
                Stance s;
                turning.At(t, 0.36, 0, out s);
                var should = new Vec().Minus((Rot.By(spin, t) * turn).Of(middle));
                Equal(s.Named.Minus(should).Size(), 0, 0.0005, "turning, at " + t);
            }
        }

        static void PathKnock()
        {
            foreach (var share in new[] { 0.0, 0.2, 0.5, 0.8, 1.0 })
            {
                var path = new Course(); double corner = 6 * 0.04 * share, end = corner - 6 * 0.04 * (1 - share), low = Math.Min(0, end), high = corner;
                path.Add(Moving(1, 0, 6), 0); path.Add(Moving(1.04, end, -6), 1);
                for (var t = 1.0; t <= 1.04; t += 0.001)
                {
                    var v = Shows(path, t, 1.04); var should = t - 1 < 0.04 * share ? 6 * (t - 1) : corner - 6 * (t - 1 - 0.04 * share);
                    Check(v > low - 0.03 && v < high + 0.03, "swings out to " + v + " with a knock at " + share);
                    Equal(v, should, 0.125, "knock at " + share + ", " + t);
                }
            }
        }

        static void PathBeforeKnock()
        {
            var path = new Course();
            path.Add(Moving(1, 0, 6, true), 0);
            var knocked = Moving(2, 6 * 0.99 - 6 * 0.01, -6);
            path.Add(knocked, 1.96);                       // the packet of 1.96 came, and said nothing about it
            Equal(Shows(path, 1.5, 2), 3, 1e-3, "long before the knock");
            Equal(Shows(path, 1.95, 2), 5.7, 1e-3, "right before the knock");
            Equal(Shows(path, 2, 2), 5.88, 1e-3, "after it");
            // When the packets before it got lost, nobody can know. It is straight then, and close.
            var lost = new Course();
            lost.Add(Moving(1, 0, 6), 0); lost.Add(Moving(1.12, 6 * 0.11 - 0.06, -6), 1);
            for (var t = 1.0; t <= 1.12; t += 0.004) { var v = Shows(lost, t, 1.12); Check(v > -0.02 && v < 0.67, "swings out to " + v); }
        }

        static void PathOwners()
        {
            var path = new Course(); double most = 0, was = 0; Stance s;
            for (var i = 0; i < 100; i++)
            {
                var t = i * 0.01;                          // shown up to here; the news is 0.1 s ahead of that
                if (i % 4 == 0) path.Add(Moving(t + 0.1, t + 0.1 + (t < 0.4 ? 0 : 1), 1, by: t < 0.4 ? 1 : 0), t + 0.06);   // from 0.5 on it is told by the host, who has it a metre further
                if (i < 11) { path.At(t, t + 0.1, 0, out s); continue; }
                path.Fade(0.01);
                var now = Shows(path, t, t + 0.1);
                if (i > 11) most = Math.Max(most, now - was);
                was = now;
            }
            Check(most < 0.12, "it jumped by " + most);    // 10 m/s of fading, and its own speed
            Equal(was, 0.99 + 1, 0.03, "in the end");
        }

        static void PathShapes()
        {
            var path = new Course();
            path.Add(Moving(1, 0, 1, true, shape: 4), 0);
            path.Add(Moving(1.04, 20, 1, true, shape: 5), 1);  // the same name, and it is the smaller piece now, which has its middle elsewhere
            path.Add(Moving(1.08, 20.04, 1, true, shape: 5), 1.04);
            Equal(Shows(path, 1.07, 1.08, 4), 0.07, 1e-3, "before the cut is made here");
            Stance s;
            Check(path.At(1.07, 1.08, 5, out s), "nothing is known after the cut");
            Equal(s.Named.X, 20.03, 1e-3, "after the cut");
            Equal(s.Named.X + path.Off.X, 0.07, 0.01, "shown at that moment");
            // A piece with a name of its own has no past: it goes its own way until its first moment has come.
            var piece = new Course();
            piece.Add(Moving(2, 0, 1, shape: 5), 0);
            Check(!piece.At(1.9, 2, 5, out s), "a piece is dragged to where it will be");
        }

        static void PathLate()
        {
            var path = new Course(); var was = 0.0; var most = 0.0;
            path.Add(Moving(0, 0, 3), 0);
            for (var i = 0; i < 200; i++)
            {
                var t = i * 0.01; var heard = t < 0.4 ? 0 : t;   // nothing comes in for 0.4 s
                if (t >= 0.4 && i % 4 == 0) path.Add(Moving(t, 3 * t, 3), i == 40 ? 0 : t - 0.04);
                path.Fade(0.01);
                var now = Shows(path, t, heard);
                most = Math.Max(most, now - was); was = now;
                if (i == 110) Equal(now, 3 * t, 0.01, "0.7 s after the gap");
            }
            Check(most < 0.14, "it jumped by " + most);
        }

        static void PathPut()
        {
            var path = new Course();
            path.Add(Moving(1, 0, 1), 0); path.Add(Moving(1.04, 60, 1), 1);
            Equal(Shows(path, 1.03, 1.04), 0.03, 1e-3, "until then");
            Equal(Shows(path, 1.041, 1.04), 60.001, 1e-3, "from then on");
        }

        static void PathAgain()
        {
            var path = new Course(); double was = 0, most = 0;
            for (var i = 0; i < 200; i++)
            {
                var t = i * 0.01; var wrong = t < 0.8 ? 0 : 0.3;   // from here on their clock says 0.3 s less
                if (i == 80) path.Again(t + 0.1 - wrong);
                if (i % 4 == 0) path.Add(Moving(t + 0.1 - wrong, 2 * (t + 0.1), 2), t + 0.06 - wrong);
                if (i < 11) { Stance s; path.At(t, t + 0.1, 0, out s); continue; }
                path.Fade(0.01);
                var now = Shows(path, t, t + 0.1 - wrong);
                if (i > 11) most = Math.Max(most, Math.Abs(now - was));
                was = now;
            }
            Check(most < 0.13, "it jumped by " + most);
            Check(was < 2 * 1.99 + 0.8 && was > 2 * 1.99, "in the end it is at " + was);   // the moment that is shown isn't put back here, so it is guessed at
            var still = new Course(); still.Add(Moving(5, 3, 0), 0); Shows(still, 5.1, 5.2); still.Again(4);
            Equal(Shows(still, 4.1, 4.2), 3, 1e-6, "what lies still");
        }

        // The game's physics takes away a share of the speed, then moves the body.
        static void PathDrag()
        {
            double x = 0, v = 5;
            for (var i = 0; i < 50; i++) { v *= 1 - 0.1 * 0.02; x += v * 0.02; }
            var after = Moving(0, 0, 5, true, drag: 0.1f).Carried(1);
            Equal(after.At.X, x, 1e-4, "place after a second"); Equal(after.Speed.X, v, 1e-4, "speed after a second");
            Equal(Moving(0, 0, 5, true, drag: 0.1f).Carried(0.5).Carried(0.5).At.X, x, 1e-4, "in two halves");
        }

        // The whole turns around x = 0 once in 2 pi seconds. The piece has its middle at x = 3, and the part that it is named after at x = 2.
        static void PathPiece()
        {
            var whole = new Stance { Time = 1, Turn = Sums.Straight, Speed = new Vec(1, 0, 0), Spin = new Vec(0, 0, 1), Coasts = true, Shape = 4 };
            var piece = whole.Piece(new Vec(2, 0, 0), Sums.Straight, new Vec(1, 0, 0));
            Equal(piece.At.X, 3, 1e-6, "its middle"); Equal(piece.Speed.X, 1, 1e-6, "its speed"); Equal(piece.Speed.Y, 3, 1e-6, "and that from the turning"); Equal(piece.Named.X, 2, 1e-6, "the part");
            var path = new Course(); Stance s;
            path.Add(Moving(1.2, 3.1, 1, true, shape: 5), 1.16);   // the news about it came before the cut was made here
            Check(path.Before(piece), "it has no past yet"); Check(!path.Before(piece), "now it has");
            Check(path.At(1.1, 1.2, 5, out s), "nothing is known right after the cut"); Equal(s.At.X, 3.1, 1e-3, "after 0.1 s");
            Check(path.At(1.2, 1.2, 5, out s) && s.Shape == 5, "its own news doesn't count");
        }

        // Off by half a metre at 4 m/s, as when a guest gives back what they threw.
        static void PathHanded()
        {
            foreach (var free in new[] { true, false })
            {
                var path = new Course(); double slowest = 9, was = 0; Stance s;
                for (var i = 0; i < 150; i++)
                {
                    var t = i * 0.01; var theirs = t < 0.5;
                    if (i % 4 == 0) path.Add(Moving(t + 0.1, 4 * (t + 0.1) - (theirs ? 0 : 0.5), 4, free, theirs ? 1 : 0), t + 0.06);
                    if (i < 11) { path.At(t, t + 0.1, 0, out s); continue; }
                    path.Fade(0.01);
                    var now = Shows(path, t, t + 0.1);
                    if (i > 11) slowest = Math.Min(slowest, (now - was) / 0.01);
                    was = now;
                }
                Equal(was, 4 * 1.49 - 0.5, 0.02, "in the end");
                if (free) Check(slowest > 2.95, "it slowed down to " + slowest + " m/s"); else Check(slowest < 2, "it takes too long: " + slowest + " m/s");
            }
        }

        // ---- Which moment is shown

        [Group("playback")]
        static void Playbacks()
        {
            Test("how late packets are", SourceLate);
            Test("packets that were overtaken, and a clock that was put back", SourceOrder);
            Test("the delay", TimelineDelay);
            Test("lost packets don't move the delay", TimelineLoss);
            Test("someone with a bad connection doesn't hold up the others", TimelineAlone);
            Test("it goes a little faster or slower, and never jumps", PlaybackRate);
        }

        static void SourceLate()
        {
            var s = new Source();
            for (var i = 0; i < 300; i++) if (i % 100 != 50) s.Heard((ushort)(65400 + i), i * 0.04, 0, true, i * 0.04 + 0.03 + (i % 10 == 0 ? 0.01 : 0));   // the number starts again at 0 on the way
            Equal(s.Under(0.5), 0.07, 0.001, "typical"); Equal(s.Under(0.98), 0.08, 0.001, "slowest");
            Check(s.Lost == 3 && s.Overtaken == 0, "lost " + s.Lost + ", overtaken " + s.Overtaken);
            Equal(s.Known, 299 * 0.04, 1e-9, "known until"); Equal(s.KnownBefore, 298 * 0.04, 1e-9, "known before that");
            s.Heard(unchecked((ushort)(65400 + 300)), 12, 0, false, 12.03);
            Equal(s.Known, 299 * 0.04, 1e-9, "after a packet that not everything fitted in");
        }

        static void SourceOrder()
        {
            var s = new Source();
            Check(s.Heard(1, 10, 0, true, 10.03) == ShipCoop.Source.News.Next, "the first");
            Check(s.Heard(3, 10.08, 0, true, 10.11) == ShipCoop.Source.News.Next, "one got lost");
            Check(s.Heard(2, 10.04, 0, true, 10.12) == ShipCoop.Source.News.Late, "it was only late");
            Check(s.Heard(3, 10.08, 0, true, 10.12) == ShipCoop.Source.News.Late, "one that comes twice");
            Check(s.Heard(4, 9.8, 0, true, 10.15) == ShipCoop.Source.News.Again, "their clock was put back");
            Equal(s.Known, 9.8, 1e-9, "known after that");
            Check(s.Heard(3, 10.08, 0, true, 10.16) == ShipCoop.Source.News.Old, "one from before that");
            Check(s.Heard(5, 9.84, 0, true, 10.19) == ShipCoop.Source.News.Next, "and on");
            // Three packets about one moment. Everything is known only when all three are there.
            s.Heard(6, 9.88, 0, false, 10.2); s.Heard(7, 9.88, 1, false, 10.2); Equal(s.Known, 9.84, 1e-9, "after two of three");
            s.Heard(8, 9.88, 2, true, 10.2); Equal(s.Known, 9.88, 1e-9, "after all three"); Equal(s.KnownBefore, 9.84, 1e-9, "before them");
            s.Heard(9, 9.92, 0, false, 10.24); s.Heard(11, 9.92, 2, true, 10.24); Equal(s.Known, 9.88, 1e-9, "without the middle one");
            Check(s.Heard(10, 9.92, 1, false, 10.24) == ShipCoop.Source.News.Late, "what the middle one says still counts");
        }

        static void Feed(Timeline time, int player, ref ushort number, double from, double until, double late)
        {
            for (var t = from; t < until; t += 0.04) time.Poses(player).Heard(++number, t, 0, true, t + late);
        }

        static void TimelineDelay()
        {
            var time = new Timeline(4); ushort a = 0, b = 0;
            Feed(time, 0, ref a, 0, 10, 0.03); Feed(time, 1, ref b, 0, 10, 0.06);
            time.Frame(10, 10);
            Equal(time.Delay, 0.06 + 0.04 + 0.025, 0.001, "the slowest of the two counts");
            time.Left(1); time.Frame(10.6, 10.6);
            Equal(time.Delay, 0.03 + 0.04 + 0.025, 0.001, "once that one has left");
            Feed(time, 0, ref a, 10, 31, 0.001); time.Frame(31, 31);   // 20 seconds of it have to be over
            Equal(time.Delay, 0.001 + 0.04 + 0.025, 0.001, "a home network");
        }

        // Around one in fifty is where it matters, as that is the share that may be later.
        static void TimelineLoss()
        {
            foreach (var share in new[] { 0.005, 0.02, 0.05 })
            {
                var time = new Timeline(4); var random = new Random(4); ushort number = 0; double least = 1, most = 0;
                for (var i = 0; i < 5000; i++)
                {
                    var t = i * 0.04; number++;
                    if (random.NextDouble() >= share) time.Poses(1).Heard(number, t, 0, true, t + 0.05 + random.NextDouble() * 0.01);
                    time.Frame(t, t);
                    if (i > 250) { least = Math.Min(least, time.Delay); most = Math.Max(most, time.Delay); }
                }
                Check(most - least < 0.003, "at " + share * 100 + "% it goes between " + least + " and " + most); Equal(most, 0.06 + 0.04 + 0.025, 0.002, "the delay");
            }
        }

        static void TimelineAlone()
        {
            var time = new Timeline(4); ushort a = 0, b = 0; double game = 0;
            for (var i = 0; i < 200; i++) { Feed(time, 0, ref a, game, game + 0.1, 0.03); Feed(time, 1, ref b, game, game + 0.1, 0.35); game += 0.1; time.Frame(game, game); }
            Check(time.Alone(1) && !time.Alone(0), "who is left out");
            Equal(time.Delay, 0.095, 0.002, "of the others"); Equal(game - time.At(game, 0), 0.095, 0.002, "shown of the others");
            Equal(game - time.At(game, 1), 0.35 + 0.04 + 0.025, 0.002, "shown of the slow one");
            for (var i = 0; i < 300; i++) { Feed(time, 0, ref a, game, game + 0.1, 0.03); Feed(time, 1, ref b, game, game + 0.1, 0.05); game += 0.1; time.Frame(game, game); }
            Check(!time.Alone(1), "it got better, and it is still left out");
            Equal(game - time.At(game, 1), 0.05 + 0.04 + 0.025, 0.002, "back with the others");
        }

        static void PlaybackRate()
        {
            var p = new Playback(); p.Frame(0, -0.1);
            var was = p.At(0);
            for (var i = 1; i < 2000; i++)
            {
                var game = i * 0.01; p.Frame(game, game - (i < 1000 ? 0.2 : 0.1));
                var went = p.At(game) - was; was = p.At(game);
                Check(went > 0.0095 && went < 0.0103, "it went " + went + " in 0.01 s");
            }
            Equal(was, 19.99 - 0.1, 0.001, "in the end"); Check(p.Jumps == 0, "it jumped");
            p.Frame(20, 20.5); Check(p.Jumps == 1 && Math.Abs(p.At(20) - 20.5) < 1e-9, "too far to get there slowly");
        }

        // ---- What there is to tell

        [Group("telling")]
        static void Tellings()
        {
            Test("what coasts is told about once a second", TellCoasting);
            Test("what is carried, all the time", TellCarried);
            Test("a knock at once, and twice more", TellKnock);
            Test("what comes to rest, once in a way that arrives", TellRest);
            Test("what is held still, once a second", TellHeld);
            Test("eight hundred at once", TellMany);
            Test("a thousand set off in one moment: near and fast ones first", TellNearFirst);
            Test("and what is far still gets its turn", TellFarToo);
            Test("a large one is as near as its end, and turning counts", TellSize);
        }

        // One look, 25 times a second. Says whether it was told.
        static bool Looks(Telling telling, Stance s, bool pushed, out bool certain)
        {
            if (!telling.Look(ref s, 3, pushed, out certain)) return false;
            telling.Tell(s, certain);
            return true;
        }

        static void Drags(Body b, int steps) { for (var i = 0; i < steps; i++) { b.Vx *= 0.998; b.Vy *= 0.998; b.Vz *= 0.998; b.Spin = b.Spin.Times(0.998); b.Step(Step); } }
        static Stance AsState(Body b, double time) { return new Stance { Time = time, At = b.Middle, Turn = b.Turn, Speed = b.Speed, Spin = b.Spin, Drag = Stance.PartDrag }; }

        static void TellCoasting()
        {
            var telling = new Telling(); var b = new Body { Vx = 5, Spin = new Vec(0.3f, 1, 0) }; var told = 0; bool certain;
            for (var i = 0; i < 250; i++) { Drags(b, 2); if (Looks(telling, AsState(b, i * 0.04), false, out certain)) told++; Check(!certain, "it isn't still"); }
            Check(told >= 11 && told <= 13, "told " + told + " times in ten seconds");   // three to begin with, then once a second
        }

        static void TellCarried()
        {
            var telling = new Telling(); var b = new Body(); var told = 0; bool certain;
            for (var i = 0; i < 100; i++) { for (var j = 0; j < 2; j++) { b.Vx += 8 * Math.Cos(i * 0.1) * Step; b.Step(Step); } if (Looks(telling, AsState(b, i * 0.04), true, out certain)) told++; }
            Check(told > 85, "told " + told + " times out of 100");
        }

        static void TellKnock()
        {
            var telling = new Telling(); var b = new Body { Vx = 2 }; var when = new List<int>(); bool certain;
            for (var i = 0; i < 40; i++) { if (i == 20) b.Vx = -2; Drags(b, 2); if (Looks(telling, AsState(b, i * 0.04), false, out certain)) when.Add(i); }
            Check(when.SequenceEqual(new[] { 0, 1, 2, 20, 21, 22 }), "told at " + string.Join(", ", when));
        }

        static void TellRest()
        {
            var telling = new Telling(); var b = new Body { Vx = 1 }; var sure = 0; var told = 0; bool certain;
            for (var i = 0; i < 100; i++) { if (i == 10) b.Vx = 0; b.Step(2 * Step); if (Looks(telling, AsState(b, i * 0.04), false, out certain)) { if (i >= 10) told++; if (certain) { sure++; Check(i >= 17 && i <= 19, "sure at " + i); } } }
            Check(sure == 1 && told == 4, "after it stopped, told " + told + " times, " + sure + " of them sure"); Check(telling.Quiet, "it still looks");
            b.X += 0.01; Check(Looks(telling, AsState(b, 4), false, out certain), "moved, and not told");
        }

        static void TellHeld()
        {
            var telling = new Telling(); var b = new Body(); var told = 0; bool certain;
            for (var i = 0; i < 250; i++) if (Looks(telling, AsState(b, i * 0.04), true, out certain)) { told++; Check(!certain, "it is still held"); }
            Check(told >= 11 && told <= 13, "told " + told + " times in ten seconds");
        }

        static void TellMany()
        {
            var random = new Random(4); var teller = new Teller(); double bytes = 0, most = 0, told = 0;
            var all = Enumerable.Range(0, 800).Select(i => new KeyValuePair<Telling, Body>(new Telling(), new Body { X = i, Vx = random.NextDouble() * 4 - 2, Vy = random.NextDouble() * 4 - 2, Spin = new Vec((float)random.NextDouble(), 0, 1) })).ToArray();
            for (var i = 0; i < 250; i++)
            {
                double now = 0;
                foreach (var one in all)
                {
                    if (random.NextDouble() < 0.02) one.Value.Vx = -one.Value.Vx;   // half a knock a second each
                    Drags(one.Value, 2);
                    var s = AsState(one.Value, i * 0.04); bool certain;
                    if (one.Key.Look(ref s, 3, false, out certain)) teller.Add(one.Key, s, Travel.Record(s, 1, 1, 0), certain);
                }
                teller.Send(1, i * 0.04, 0, 0, (said, certain) => { now += said.ToBytes().Length; told += said.Groups.Length; });
                bytes += now; most = Math.Max(most, now);
                if (i > 50) Check(all.All(o => o.Key.Waits == 0 || i * 0.04 - o.Key.Waits < 1.5), "one waits for more than 1.5 s");
            }
            Console.WriteLine("     " + (bytes / 10 / 1000).ToString("F0") + " KB/s for 800 moving groups, " + (told / 10).ToString("F0") + " records a second");
            Check(most <= Teller.MostPackets * (Travel.Header + Travel.MostGroups * Travel.Size), "too much at once: " + most);
        }

        // The largest ship blows up: 1,050 groups that lie still set off in one moment. Eyes: a player floats beside it. How far off that player sees each one, which reaches 3 m, until there is word of it, in radians, and when the last word comes.
        static double[] SetOff(bool eyes, out double last)
        {
            var random = new Random(5); var teller = new Teller(); var from = new Vec(16, 2, 0); var told = new Dictionary<ulong, double>(); last = 0;
            double Next(double most) => (random.NextDouble() * 2 - 1) * most;
            var all = Enumerable.Range(0, 1050).Select(i => new KeyValuePair<Telling, Body>(new Telling(), new Body { X = Next(12), Y = Next(8), Z = Next(45) })).ToArray();
            foreach (var one in all) one.Key.Tell(AsState(one.Value, 0), true);
            foreach (var one in all) { one.Value.Vx = Next(12); one.Value.Vy = Next(12); one.Value.Vz = Next(12); }
            var seen = all.Select(o => AsState(o.Value, 0)).Select(s => s.Speed.Size() / Math.Max(1, s.At.Minus(from).Size() - 3)).ToArray();
            if (eyes) teller.Eyes.Add(from);
            for (var i = 1; i <= 50 && told.Count < all.Length; i++)
            {
                for (var n = 0; n < all.Length; n++)
                {
                    Drags(all[n].Value, 2); var s = AsState(all[n].Value, i * 0.04);
                    if (all[n].Key.Look(ref s, 3, false, out var certain)) teller.Add(all[n].Key, s, Travel.Record(s, (ulong)n + 1, 1, 0), certain);
                }
                teller.Send(1, i * 0.04, 0, 0, (said, certain) => { foreach (var move in said.Groups) if (!told.ContainsKey(move.Part)) told[move.Part] = (i - 1) * 0.04; });
            }
            Check(told.Count == all.Length, "only " + told.Count + " were told"); last = told.Values.Max();
            return told.Select(t => seen[(int)t.Key - 1] * t.Value).OrderBy(v => v).ToArray();
        }

        static void TellNearFirst()
        {
            var was = SetOff(false, out var lastWas); var now = SetOff(true, out var last); string Of(double[] off) => off[(int)(0.95 * off.Length)].ToString("F2") + " and " + off[off.Length - 1].ToString("F2");
            Console.WriteLine("     1,050 pieces, 95% and the worst: " + Of(was) + " radians off until there is word of it, and with near and fast ones first " + Of(now) + ". The last word after " + lastWas.ToString("F2") + " and " + last.ToString("F2") + " s");
            Check(now[now.Length - 1] < 0.4, "the worst is " + now[now.Length - 1]); Check(now[now.Length - 1] < was[was.Length - 1] / 4, "no better than before: " + was[was.Length - 1]); Check(last <= lastWas + 0.041, "the last one is later: " + last);
        }

        // A hundred pieces right beside a player are knocked in every look, over twice of what fits, and far away one is knocked once.
        static void TellFarToo()
        {
            var teller = new Teller(); teller.Eyes.Add(new Vec()); var all = Enumerable.Range(0, 101).Select(i => new KeyValuePair<Telling, Body>(new Telling(), new Body { X = i == 0 ? 500 : 2, Vx = 1 })).ToArray(); var heard = 0;
            for (var i = 0; i < 100; i++)
            {
                for (var n = 0; n < all.Length; n++)
                {
                    var b = all[n].Value; if (n > 0) b.Vx = i % 2 == 0 ? 20 : -20; else if (i == 50) b.Vx = 1.5;
                    if (n == 0) b.Step(2 * Step);
                    var s = AsState(b, i * 0.04); if (all[n].Key.Look(ref s, 3, false, out var certain)) teller.Add(all[n].Key, s, Travel.Record(s, (ulong)n + 1, 1, 0), certain);
                }
                teller.Send(1, i * 0.04, 0, 0, (said, certain) => { if (i >= 50 && heard == 0 && said.Groups.Any(m => m.Part == 1)) heard = i; });
            }
            Check(heard > 0 && (heard - 50) * 0.04 <= Teller.Start + 0.2, "word of the far one came " + (heard == 0 ? "never" : "after " + ((heard - 50) * 0.04).ToString("F2") + " s"));
        }

        // 300 pieces set off at 15 m. In the same moment half of the ship does, slowly, with its middle at 21 m and its end at the player's visor, and a panel right beside them only begins to turn.
        static void TellSize()
        {
            foreach (var counts in new[] { true, false })   // false: as if they had no size, so this proves something
            {
                var teller = new Teller(); teller.Eyes.Add(new Vec()); var first = new HashSet<ulong>();
                for (var n = 0; n < 302; n++)
                {
                    bool half = n == 300, panel = n == 301; var b = new Body { X = half ? 21 : panel ? 3 : 15 }; var telling = new Telling(); telling.Tell(AsState(b, 0), true);
                    if (panel) b.Spin = new Vec(0, 3, 0); else b.Vx = half ? 1 : 4; Drags(b, 2); var s = AsState(b, 0.04);
                    Check(telling.Look(ref s, half ? (counts ? 20.5 : 1) : panel ? (counts ? 1 : 0) : 3, false, out var certain), "piece " + n + " is no news"); teller.Add(telling, s, Travel.Record(s, (ulong)n + 1, 1, 0), certain);
                }
                teller.Send(1, 0.04, 0, 0, (said, certain) => { foreach (var move in said.Groups) first.Add(move.Part); });
                Check(first.Count == Teller.MostPackets * Travel.MostGroups, first.Count + " were told first"); Check(first.Contains(301) == counts && first.Contains(302) == counts, (counts ? "" : "without a size, ") + "told first: the half " + first.Contains(301) + ", the panel " + first.Contains(302));
            }
        }

        // ---- Other players

        [Group("shown")]
        static void ShownPlayers()
        {
            Test("a player goes along smoothly", ShownSmooth);
            Test("a beam slides, but doesn't sweep to something far away", ShownBeam);
            Test("a respawn doesn't slide", ShownRespawn);
            Test("a silent player stops, and disappears", ShownSilent);
            Test("another ship starts afresh", ShownElsewhere);
        }

        static Posed Going(double time, float x, float speed) { return new Posed { Pose = At(time, x), Speed = new Vec(speed, 0, 0) }; }

        static void ShownSmooth()
        {
            var shown = new ShownPlayer(1); Pose p; var next = 0; double before = -1;
            for (var i = 0; i < 1200; i++)
            {
                var t = i / 120.0;
                for (; next * 0.04 <= t; next++) shown.Add(Going(next * 0.04, next * 0.08f, 2), next * 0.04 - 0.04);
                if (t < 0.2) continue;
                Check(shown.At(t - 0.1, next * 0.04, 1 / 120.0, out p), "missing");
                Near(p.X, 2 * (t - 0.1), 0.001, "position"); Near(p.Time, t - 0.1, 1e-9, "moment");
                if (before >= 0) Near(p.X - before, 2 / 120.0, 0.001, "one frame");
                before = p.X;
            }
        }

        static void ShownBeam()
        {
            var shown = new ShownPlayer(1); Pose p;
            Func<double, float, Posed> burns = (t, x) => new Posed { Pose = new Pose { Visit = 1, Time = t, Qw = 1, Beam = Beam.Melting, Hit = new Vec(x, 0, 0) } };
            shown.Add(burns(1, 0), 0); shown.Add(burns(1.04, 2), 1); shown.Add(burns(1.08, 50), 1.04);
            Check(shown.At(1.02, 1.08, 0.01, out p) && Math.Abs(p.Hit.X - 1) < 0.01, "between: " + p.Hit.X);
            Check(shown.At(1.06, 1.08, 0.04, out p) && p.Hit.X == 2, "it jumps: " + p.Hit.X);
        }

        static void ShownRespawn()
        {
            var shown = new ShownPlayer(1); Pose p;
            shown.Add(Going(0, 0, 0), 0); shown.Add(Going(0.04, 100, 0), 0);
            for (var t = 0.0; t < 0.2; t += 0.01) { Check(shown.At(t, 0.04, 0.01, out p), "missing"); Check(p.X == 0 && t < 0.0401 || p.X == 100 && t > 0.0399, "at " + p.X + " after " + t); }
        }

        static void ShownSilent()
        {
            var shown = new ShownPlayer(1); Pose p;
            shown.Add(new Posed { Pose = new Pose { Visit = 1, X = 3, Qw = 1, Beam = Beam.Melting, Push = Push.Up, State = new PlayerState { Choking = true, Pulled = true }, Pull = new Vec(0, 1, 0) }, Speed = new Vec(1, 0, 0) }, 0);
            Check(shown.At(0.1, 0, 0.1, out p) && p.Beam == Beam.Melting && p.State.Pulled && p.Pull.Y == 1, "a tenth of a second");
            Check(shown.At(2, 0, 1.9, out p) && p.X < 3.5 && p.Beam == Beam.None && p.Push == Push.None, "a short gap: at " + p.X);
            Check(!p.State.Pulled && p.Pull.Size() == 0 && p.State.Choking, "air that pulls ends with it, and what lasts on somebody doesn't: " + p.State);
            Check(!shown.At(5, 0, 3, out p), "still there after 5 s");

            // Somebody on their grapple stays on it, but isn't reeled in any more.
            var holder = new ShownPlayer(1); holder.Add(new Posed { Pose = new Pose { Visit = 1, Qw = 1, Rope = Rope.Hooked, Victim = 3, Reels = true } }, 0);
            Check(holder.At(1.4, 0, 1.4, out p) && p.Reels && p.Victim == 3, "it reels for 1.4 s"); Check(holder.At(1.6, 0, 0.2, out p) && !p.Reels && p.Victim == 3, "after 1.6 s: reels " + p.Reels + ", holds " + p.Victim);
        }

        static void ShownElsewhere()
        {
            var shown = new ShownPlayer(1); Pose p;
            for (var i = 0; i < 5; i++) shown.Add(Going(i * 0.04, 1, 0), i * 0.04 - 0.04);
            Check(shown.At(0.16, 0.16, 0.01, out p) && p.X == 1, "at first");
            var there = Going(0.2, 2, 0); there.Pose.Visit = 2; shown.Add(there, 0.16);
            Check(shown.At(0.21, 0.2, 0.05, out p) && p.X == 2 && p.Visit == 2, "at " + p.X + " in ship " + p.Visit);
        }

        // ---- Steering

        [Group("steering")]
        static void Steerings()
        {
            Test("in free flight it is exactly on its path", SteerFree);
            Test("a group with other parts in it than on the other PC", SteerOtherParts);
            Test("it glides there from elsewhere", SteerGlide);
            Test("something is in the way", SteerStuck);
            Test("held back for good, it still counts as there", SteerHeld);
            Test("a fast one that is stuck gets through sooner, but not when somebody is in its way", SteerSooner);
            Test("one that bounces off a wall on both PCs doesn't go through it, also when the news of that is late", SteerBounces);
            Test("one that is knocked far off its way comes back, and through nothing", SteerKnocked);
            Test("the wait: shorter with the distance, whole again when going through things didn't help", SteerWait);
            Test("who is near the way of a part", SteerBeside);
            Test("somebody at the far end of a long one, and somebody who flies into its way", SteerMeets);
            Test("right next to a player it is gentle", SteerGentle);
            Test("after a hit it gives way", SteerHit);
            Test("at rest it is left alone", SteerRest);
            Test("a knock that is still to come wakes it", SteerWakes);
            Test("another player's delay doesn't pull it back", SteerSkips);
            Test("too far away: it is put there", SteerPut);
            Test("put elsewhere on its own PC: it doesn't fly there", SteerMoved);
        }

        static Follower.Body Solid(Body b) { return new Follower.Body { At = b.Named, Turn = b.Turn, Speed = b.Speed, Spin = b.Spin, Middle = new Vec(-b.Arm.X, -b.Arm.Y, -b.Arm.Z) }; }

        // Two seconds of following something that goes on as it was. each: after every step.
        static Follower Follows(Stance start, Body b, bool player, int steps, Action<int, Follower, Follower.What> each)
        {
            var f = new Follower(); f.Course.Add(start, 0);
            for (var i = 0; i < steps; i++)
            {
                var t = i * Step; var what = f.Step(Solid(b), t, 1e9, 0, t, player);
                if (what == Follower.What.Put) { b.Turn = f.Turn; var arm = b.Turn.Of(b.Arm); b.X = f.At.X - arm.X; b.Y = f.At.Y - arm.Y; b.Z = f.At.Z - arm.Z; }
                if (what == Follower.What.Put || what == Follower.What.Steer) { b.Speed = f.Speed; b.Spin = f.Spin; }
                b.Step(Step);
                if (each != null) each(i, f, what);
            }
            return f;
        }

        static Stance Start(Vec speed, Vec spin, Vec arm) { return new Stance { Time = 0, Turn = Sums.Straight, Speed = speed, Spin = spin, Middle = new Vec(-arm.X, -arm.Y, -arm.Z), Coasts = true }; }

        static void SteerFree()
        {
            var arm = new Vec(4, 3, 0); var start = Start(new Vec(3, 1, 0), new Vec(0, 0.4f, 1.2f), arm); var b = new Body { Arm = arm };
            Follows(start, b, false, 100, (i, f, what) =>
            {
                var should = start.Carried((i + 1) * Step);
                Check(b.Named.Minus(should.Named).Size() < 0.002, "step " + i + ": off by " + b.Named.Minus(should.Named).Size());
                Check(b.Speed.Minus(should.Speed).Size() < 0.03, "step " + i + ": its speed is off by " + b.Speed.Minus(should.Speed).Size());
            });
        }

        // So its middle is elsewhere too. The part that it is named after goes where the other PC says, all the same.
        static void SteerOtherParts()
        {
            foreach (var arm in new[] { new Vec(-3, 4, -1), new Vec(0, 0, 0), new Vec(2, 2, 5) })
            {
                var start = Start(new Vec(1, -2, 0.5f), new Vec(0.9f, -0.4f, 1.2f), new Vec(-3, 4, -1));
                var b = new Body { X = 0.5, Y = -0.5, Z = 0.2, Arm = arm, Turn = Rot.By(new Vec(0, 1, 0), 0.5) };
                Follows(start, b, false, 200, null);       // long enough for 1.9 m at 1 m/s, as what flies freely isn't hurried
                var should = start.Carried(200 * Step); Vec axis;
                Equal(b.Named.Minus(should.Named).Size(), 0, 0.002, "left over with its middle at " + arm.X); Equal((b.Turn * should.Turn.Back).Angle(out axis), 0, 0.001, "turned");
            }
        }

        static void SteerGlide()
        {
            var b = new Body { X = -1, Vx = 5 }; var fastest = 0.0;
            var f = Follows(Start(new Vec(5, 0, 0), new Vec(), new Vec()), b, false, 60, (i, g, what) => fastest = Math.Max(fastest, b.Vx));
            Equal(b.X, 60 * Step * 5, 0.005, "in the end"); Check(fastest < 15.01, "it went " + fastest + " m/s"); Check(f.Puts == 0 && f.Ghosts == 0, "put or stuck");
        }

        // A wall at 1 m, which isn't there on the PC that moves it.
        static void SteerStuck()
        {
            var b = new Body(); var through = -1;
            var f = Follows(Start(new Vec(1, 0, 0), new Vec(), new Vec()), b, false, 200, (i, g, what) =>
            {
                if (!g.Ghost && b.X > 1 && b.X < 1.2) { b.X = 1; b.Vx = 0; }
                if (g.Ghost && through < 0) through = i;
            });
            Check(through > 75 && through < 95, "it went through at step " + through);   // at the wall after 50, 0.2 m off 10 later, half a second of patience
            Equal(b.X, 4, 0.06, "in the end"); Check(f.Ghosts == 1 && f.Puts == 0 && !f.Ghost, f.Ghosts + " times stuck, " + f.Puts + " times put");
        }

        // What is held back is let through in the end, or it counts as there. In between it would stay loose for good on this PC, while it is joined on
        // the host's: two parts did, 0.17 m and 0.02 m off (run 15, 2026-12-26).
        static void SteerHeld()
        {
            for (var off = 0.0; off < 1; off += 0.01)
            {
                var held = new Blocked(); held.Start(0);
                for (var game = 0.0; game < 10 && held.Ghosts == 0; game += Step) held.Look(off, game);
                Check(held.Ghosts > 0 || off < Follower.Held - 0.01, off.ToString("F2") + " m off for good, and that doesn't count as there");
            }
        }

        // A wall at 1 m, which isn't there on the PC that moves it, as in SteerStuck. somebody: near its way, so nobody lets it through early. Metres that it was off at most.
        static double SteerOff(double speed, bool somebody) { return SteerOff(speed, f => somebody, new Vec()); }
        static double SteerOff(double speed, Func<Follower, bool> somebody, Vec arm)
        {
            var b = new Body { Vx = speed, Arm = arm }; var now = 0.0; var most = 0.0; double due = -1, there = -1;
            var f = Follows(Start(new Vec((float)speed, 0, 0), new Vec(), arm), b, false, 200, (i, g, what) =>
            {
                now = i * Step; if (due >= 0 && there < 0 && !g.Ghost) there = now; if (g.Early && !somebody(g)) { due = now + g.Takes; g.Pass(now); } most = Math.Max(most, g.Missing);
                if (!g.Ghost && b.X > 1 && b.X < 1.5) { b.X = 1; b.Vx = 0; }
            });
            if (due >= 0) Equal(there, due, 0.08, speed + " m/s: when it was there again"); Check(f.Ghosts == 1 && f.Puts == 0 && !f.Ghost, speed + " m/s: " + f.Ghosts + " times through it, " + f.Puts + " times put"); Equal(b.X, 200 * Step * speed, 0.1, speed + " m/s: in the end"); return most;
        }

        static void SteerSooner()
        {
            foreach (var speed in new[] { 1, 2, 5.2, 8 })
            {
                double sooner = SteerOff(speed, false), whole = SteerOff(speed, true);
                Check(sooner < 1.3 && sooner < whole - 0.05, speed + " m/s: " + sooner.ToString("F2") + " m off, and " + whole.ToString("F2") + " with the whole wait"); Check(whole > 0.5 * speed, speed + " m/s: with somebody in its way it goes through after " + whole.ToString("F2") + " m, so sooner than it used to");
            }
            try { Check(Dials.List.Turn(Dials.Steer.AtOnce, 50) == null, "50 m is refused"); Check(SteerOff(5.2, false) > 2.4, "at 50 m it is still sooner"); Check(Dials.List.Turn(Dials.Steer.Patience, 0.2f) == null, "0.2 s is refused"); Check(SteerOff(5.2, true) < 1.5, "the whole wait can't be tuned"); } finally { Dials.List.Reset(); }
        }

        // The PC that moves it tells how it is in every second step, and this one shows it 0.15 s later. Both have a wall at 3 m, and it comes back from there with this share of its
        // speed: with little, the wall holds it in every step while this PC still pushes it on. late: seconds
        // for which nothing arrives, from just before it is there. By then this PC still guesses that it flies on, while it has bounced here too. What was guessed wrong
        // fades slowly beside a player, and slowest for what somebody else has just handed over: until it has, the part should still be beyond the wall.
        static void SteerBounces()
        {
            const double Wall = 3, Delay = 0.15, Way = 0.05;
            foreach (var slow in new[] { "", ", beside a player", ", just handed over" }) foreach (var back in new[] { 0.6, 0.1 }) foreach (var speed in new[] { 2, 5.2, 8 }) foreach (var late in new[] { 0, 0.2, 0.4 })
            {
                var there = new Body { Vx = speed }; var here = new Body { Vx = speed }; var f = new Follower(); var news = new Queue<KeyValuePair<double, Stance>>(); double known = -1, off = 0, deep = 0, gap = Wall / speed - 0.05, least = 9; int bounced = 0, ghosts = 0; var on = false;
                for (var i = 0; i < 300; i++)
                {
                    var t = i * Step;
                    if (i % 2 == 0) news.Enqueue(new KeyValuePair<double, Stance>(t > gap && t < gap + late ? gap + late + Way : t + Way, new Stance { Time = t, Turn = Sums.Straight, At = new Vec((float)there.X, 0, 0), Speed = new Vec((float)there.Vx, 0, 0), Coasts = true }));
                    while (news.Count > 0 && news.Peek().Key <= t) { var said = news.Dequeue().Value; f.Course.Add(said, known); known = said.Time; }
                    there.Step(Step); if (there.X > Wall) { there.X = Wall; there.Vx *= -back; }
                    if (t < Delay) continue; if (!on) { on = true; if (slow != ", just handed over") here.X = speed * (t - Delay); }   // right where it should be. A few cm beside that are what is left of a hand-over
                    var what = f.Step(Solid(here), t - Delay, known, 0, t, slow == ", beside a player"); if (f.Early) f.Pass(t); off = Math.Max(off, f.Missing); if (f.Ghosts > ghosts) { ghosts = f.Ghosts; least = Math.Min(least, f.Waited); }
                    if (what == Follower.What.Put) here.X = f.At.X; if (what == Follower.What.Put || what == Follower.What.Steer) { here.Speed = f.Speed; here.Spin = f.Spin; }
                    here.Step(Step); if (here.X > Wall && !f.Ghost) { here.X = Wall; here.Vx *= -back; bounced++; } deep = Math.Max(deep, here.X - Wall);
                }
                var how = speed + " m/s, " + back + " of that back, nothing for " + late + " s" + slow + ": "; Check(bounced > 0 || late == 0, how + "it never came to the wall");   // with the news on time it turns right there, and touches nothing
                // After 0.4 s without news the path glides back for so long that the whole wait can be over first. That is as it always was. But never sooner, and what fades at the normal speed is back on this side by then.
                Check(ghosts == 0 || (late > 0.3 && least >= Dials.Steer.Patience), how + "let through after " + least.ToString("F2") + " s"); Check(deep <= 0 || slow != "", how + ghosts + " times let through, " + deep.ToString("F2") + " m deep, " + off.ToString("F2") + " m off at most");
                Equal(here.X, there.X + Delay * speed * back, 0.05, how + "in the end");
            }
        }

        // By something that isn't there on the PC that moves it. For a moment it gives way, so it is further off than the distance from which a stuck one doesn't wait at all.
        static void SteerKnocked()
        {
            var b = new Body { Vx = 4 }; var most = 0.0;
            var f = Follows(Start(new Vec(4, 0, 0), new Vec(), new Vec()), b, false, 100, (i, g, what) => { if (g.Early) g.Pass(i * Step); most = Math.Max(most, g.Missing); if (i == 20) b.Vx = -8; });
            Check(most > Dials.Steer.AtOnce, "only " + most.ToString("F2") + " m off, so this proves nothing"); Check(f.Ghosts == 0 && f.Hits == 1, f.Ghosts + " times through things, " + f.Hits + " hits"); Equal(b.X, 100 * Step * 4, 0.05, "in the end");
        }

        static void SteerWait()
        {
            Equal(Blocked.Wait(Follower.Stuck), 0.5, 1e-6, "just stuck"); Equal(Blocked.Wait(0.6), 0.25, 1e-6, "half way"); Equal(Blocked.Wait(1), 0, 1e-6, "from 1 m on"); Equal(Blocked.Wait(4), 0, 1e-6, "and further");
            // Held by something else, 2 m off for good: the first time at once, and then after the whole wait.
            var held = new Blocked(); held.Start(0); var times = new List<double>(); var was = 0;
            for (var game = 0.0; game < 5; game += Step) { held.Look(2, game, true, true); if (held.Early) held.Pass(game); if (held.Ghosts > was) { was = held.Ghosts; times.Add(game); } }
            Check(times.Count >= 3 && times[0] < 0.1 && times[1] - times[0] > 1.5 && times[2] - times[1] > 1.5, "it went through at " + string.Join(", ", times.Select(t => t.ToString("F2")))); held.Look(0.1, 6, true); for (var i = 1; i <= Follower.Tries; i++) held.Look(2, 6 + i * Step, true, true); Check(held.Early, "it was there meanwhile, so it is in a hurry again");
            var free = new Blocked(); free.Start(0); for (var i = 0; i < 20; i++) { free.Look(2, i * Step, true, i == 3); Check(!free.Early, "nothing holds it"); } var guessed = new Blocked(); guessed.Start(0); for (var i = 0; i < 20; i++) { guessed.Look(2, i * Step, false, true); Check(!guessed.Early, "nobody knows yet where it is"); }
        }

        static void SteerBeside()
        {
            Vec from = new Vec(1, 0, 0), to = new Vec(4, 0, 0); Func<float, float, bool> near = (x, y) => Blocked.Beside(new Vec(x, y, 0), from, to, 1);
            Check(near(2, 0.9f) && near(0.2f, 0) && near(4.9f, 0), "beside it, and at its ends"); Check(!near(2, 1.1f) && !near(-0.1f, 0) && !near(5.1f, 0) && !near(4.8f, 0.8f), "further away"); Check(Blocked.Beside(from, from, from, 0.1) && !Blocked.Beside(to, from, from, 1), "no way to go");
        }

        // A beam of 12 m that is named after the part at its left end. Its right end hits something, and whoever floats beyond that end is 13 m from the named part.
        static void SteerMeets()
        {
            var arm = new Vec(-6, 0, 0); Func<float, float, double, Func<Follower, bool>> at = (x, y, speed) => f => f.Meets(new Someone { At = new Vec(x, y, 0), Reach = Someone.Person, Speed = speed }, 6);
            var whole = SteerOff(5.2, f => true, arm); Check(whole > 2.4, "the whole wait: " + whole.ToString("F2") + " m off");
            foreach (var x in new[] { -6, 8 }) Equal(SteerOff(5.2, at(x, 0, 0), arm), whole, 1e-6, "with somebody at " + x + " m it goes through sooner");
            var alone = SteerOff(5.2, f => false, arm); Check(alone < 1.3, "alone: " + alone.ToString("F2") + " m off"); foreach (var y in new[] { 9.3f, 30 }) Equal(SteerOff(5.2, at(1, y, 0), arm), alone, 1e-6, "somebody lying still " + y + " m beside it");
            Equal(SteerOff(5.2, at(1, 9.3f, 10), arm), whole, 1e-6, "somebody who can be there before it is through");
        }

        static void SteerGentle()
        {
            var b = new Body { X = -1 };
            Follows(Start(new Vec(1, 0, 0), new Vec(), new Vec()), b, true, 100, (i, f, what) => Check(b.Vx < 1 + Follower.NextToPlayer * 2 + 0.01, "it came at " + b.Vx + " m/s"));
            Equal(b.X, 2, 0.05, "in the end");
        }

        static void SteerHit()
        {
            var b = new Body(); var was = 0.0;
            Follows(Start(new Vec(4, 0, 0), new Vec(), new Vec()), b, false, 60, (i, f, what) =>
            {
                if (i > 20 && i < 28) Check(b.Vx - was < Follower.SoftSpeed + 0.01, "step " + i + ": pushed from " + was + " to " + b.Vx);
                if (i == 20) b.Vx = -2;                    // it hit something
                was = b.Vx;
            });
            Equal(b.X, 60 * Step * 4, 0.03, "in the end");
        }

        static void SteerRest()
        {
            var b = new Body { X = 0.002 };
            Follows(new Stance { Turn = Sums.Straight }, b, false, 10, (i, f, what) => { if (i > 0) Check(what == Follower.What.Rest, "step " + i + ": " + what); });
        }

        // Knocked while it sleeps: three packets in 0.08 s, and then a second of silence. They are for a little later than what is shown, so it mustn't fall asleep again before that.
        // 0.2 s later here, so that nothing of the knock is to be seen yet when the third packet has come.
        static void SteerWakes()
        {
            var f = new Follower(); var b = new Body(); var asleep = false; var now = 0.0; f.Course.Add(new Stance { Time = -1, Turn = Sums.Straight }, -1);
            Action<int> run = steps => { for (; steps > 0; steps--) { now += Step; if (asleep) continue; var what = f.Step(Solid(b), now - 0.2, now, 0, now, false); asleep = what == Follower.What.Rest; b.Speed = asleep ? new Vec() : f.Speed; b.Spin = asleep ? new Vec() : f.Spin; b.Step(Step); } };
            run(10); Check(asleep, "it sleeps"); var from = now;
            for (var i = 0; i < 3; i++) { f.Course.Add(new Stance { Time = now, Turn = Sums.Straight, At = new Vec((float)(now - from), 0, 0), Speed = new Vec(1, 0, 0), Coasts = true }, now - 0.04); asleep = false; run(2); }
            run(30); Equal(b.X, now - 0.2 + Step - from, 0.01, "how far it has gone since the knock");
        }

        // It goes on with 5 m/s, and now belongs to somebody who is shown 0.3 s later than the others. It loses a quarter of its speed for a while, and never flies back.
        static void SteerSkips()
        {
            var f = new Follower(); var b = new Body(); var slowest = 9.0; f.Course.Add(Start(new Vec(5, 0, 0), new Vec(), new Vec()), 0);
            for (var i = 0; i < 200; i++)
            {
                var t = i * Step; f.Step(Solid(b), i < 50 ? t : t - 0.3, 1e9, 0, t, false);
                b.Speed = f.Speed; b.Spin = f.Spin; b.Step(Step); slowest = Math.Min(slowest, b.Vx);
            }
            Check(slowest > 3.7, "it went at " + slowest + " m/s"); Equal(b.X, 5 * (200 * Step - 0.3), 0.02, "in the end");
        }

        static void SteerPut()
        {
            var b = new Body { X = -7 };
            var f = Follows(Start(new Vec(1, 0, 0), new Vec(), new Vec()), b, false, 3, null);
            Check(f.Puts == 1, "put " + f.Puts + " times"); Equal(b.X, 3 * Step, 0.002, "where");
        }

        static void SteerMoved()
        {
            var b = new Body(); var f = new Follower(); var fastest = 0.0;
            for (var i = 0; i < 20; i++) f.Course.Add(Moving(i * 0.04, i * 0.04 + (i < 10 ? 0 : 60), 1), i * 0.04 - 0.04);
            for (var i = 0; i < 35; i++)
            {
                var t = i * Step; var what = f.Step(Solid(b), t, 0.76, 0, t, false);
                if (what == Follower.What.Put) b.X = f.At.X;
                b.Speed = f.Speed; b.Spin = f.Spin; b.Step(Step);
                fastest = Math.Max(fastest, b.Vx);
            }
            Check(fastest < 11.01, "it flew at " + fastest + " m/s"); Check(f.Puts == 1, "put " + f.Puts + " times"); Equal(b.X, 35 * Step + 60, 0.03, "in the end");
        }
    }
}
