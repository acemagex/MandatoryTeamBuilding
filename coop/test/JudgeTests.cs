// What the judge works with. It tells how smooth movement is, as a number: one PC moves something along a known path, the others
// show it, with a bad connection between them. The PCs, their frames and their physics steps are imitated here, one after the
// other in a single thread. So a minute takes a moment, and the numbers are the same on every PC and every time. What it judges
// with these is in JudgeTimelineTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("judge")]
        static void Judging()
        {
            Test("the judge can tell good from bad", JudgeSelf);
        }

        // Something that is moved, one physics step at a time.
        sealed class Body
        {
            public double X, Y, Z, Vx, Vy, Vz; public Rot Turn = new Rot(0, 0, 0, 1); public Vec Spin, Arm;   // Arm: from the middle to the part that it is named after
            public Vec Middle { get { return new Vec((float)X, (float)Y, (float)Z); } }
            public Vec Speed { get { return new Vec((float)Vx, (float)Vy, (float)Vz); } set { Vx = value.X; Vy = value.Y; Vz = value.Z; } }
            public Vec Named { get { var arm = Turn.Of(Arm); return new Vec((float)(X + arm.X), (float)(Y + arm.Y), (float)(Z + arm.Z)); } }
            public void Step(double dt) { X += Vx * dt; Y += Vy * dt; Z += Vz * dt; Turn = Rot.By(Spin, dt) * Turn; }
            public Body Copy() { return (Body)MemberwiseClone(); }
        }

        sealed class Scene { public string Name; public Action<Body, double> Begin, Push; }   // Push: by the player who holds it, at this time of the game

        static readonly Scene[] sScenes =
        {
            new Scene { Name = "coasting", Begin = (b, t) => b.Vx = 5 },
            new Scene { Name = "carried", Push = (b, t) =>   // set off, hold that speed, stop, turn round
            {
                var u = t % 6; double ax = 0, ay = 0;
                if (u < 0.8) ax = 7; else if (u >= 1.8 && u < 2.5) { ax = -8; ay = 3; } else if (u >= 3.2 && u < 4) { ax = -7; ay = -3; } else if (u >= 5 && u < 5.7) { ax = 8; ay = 0.43; }
                b.Vx += ax * Step; b.Vy += ay * Step;
            } },
            new Scene { Name = "turning", Begin = (b, t) => { b.Vx = 0.5; b.Arm = new Vec(4, 3, 0); b.Turn = Rot.By(new Vec(1, 0.5f, 0), 1); b.Spin = new Vec(0.5f, 0.6f, 1.28f); } },   // 1.5 radians a second, 5 m from its middle
            new Scene { Name = "knocked", Begin = (b, t) => b.Vx = 6, Push = (b, t) => { if ((int)(t / 3) != (int)((t - Step) / 3)) b.Vx = -b.Vx; } },   // against something hard, every three seconds
        };

        const double Step = 0.02, MostFrame = 0.1;         // the game's physics step, and how much of a long frame its time makes up for

        // One PC: its frames, its game's time, its stopwatch, and the physics steps of each frame.
        sealed class Computer
        {
            readonly Random mRandom;
            readonly double mStarted, mFast;
            public readonly FrameClock Frames = new FrameClock();
            public double Next, Began, Game, Fixed;        // real time: of the next frame, and of this one. The game's: now, and of the last step
            double mBefore;

            public Computer(int seed, double started, double fast) { mRandom = new Random(seed); mStarted = started; mFast = fast; }
            public double Watch(double real) { return mStarted + real * (1 + mFast); }
            double Even() { return mRandom.NextDouble(); }
            double Bell() { return Math.Sqrt(-2 * Math.Log(1 - Even())) * Math.Cos(2 * Math.PI * Even()); }

            // Begins a frame. session: what the session's clock says, by this PC's stopwatch. step: once for each physics step.
            public void Frame(double stand, Func<double, double> session, Action step)
            {
                var took = Next - Began;
                Began = Next;
                Game += Math.Min(took, MostFrame);
                var now = Watch(Began + Even() * 0.0005);  // the stopwatch is read a little later, and not always by the same
                Frames.Skip(now - mBefore - MostFrame);
                while (Fixed + Step <= Game + 1e-9) { Fixed += Step; step(); }
                Frames.Frame(Game, session(now));
                mBefore = now;
                Next = Began + Math.Max(0.002, Even() < 0.003 ? 0.03 : (1 + 0.12 * Bell()) / 130) + stand;
            }

            public double Real(double game) { return Began - (Game - game); }   // of a moment in this frame's steps
        }

        static Body Between(Body a, Body b, double f)
        {
            f = Math.Max(0, Math.Min(1, f));
            var c = b.Copy();
            c.X = a.X + (b.X - a.X) * f; c.Y = a.Y + (b.Y - a.Y) * f; c.Z = a.Z + (b.Z - a.Z) * f;
            Vec axis; var angle = (b.Turn * a.Turn.Back).Angle(out axis);
            c.Turn = Rot.By(new Vec((float)(axis.X * angle), (float)(axis.Y * angle), (float)(axis.Z * angle)), f) * a.Turn;
            return c;
        }

        // ---- The tests

        const string AsPlayed = "ping=57 wobble=6 loss=0.02";

        // A path of its own, shown 80 ms late: perfectly, shaking, and standing still at times.
        static void JudgeSelf()
        {
            Track truth = new Track(), good = new Track(), shaking = new Track(), stopping = new Track();
            var none = new Rot(0, 0, 0, 1);
            Func<double, Vec> path = t => new Vec((float)(3 * Math.Sin(t)), (float)(2 * t), 0);
            for (var i = 0; i < 1000; i++) truth.Add(i * 0.02, path(i * 0.02), none);
            for (var i = 100; i < 2000; i++)
            {
                var t = i / 110.0; var p = path(t - 0.08);
                good.Add(t, p, none);
                shaking.Add(t, new Vec(p.X + (i % 2 == 0 ? 0.01f : -0.01f), p.Y, p.Z), none);
                stopping.Add(t, path(Math.Floor((t - 0.08) * 10) / 10), none);
            }
            Score a = Score.Of(truth, good), b = Score.Of(truth, shaking), c = Score.Of(truth, stopping);
            Check(Math.Abs(a.Behind - 80) <= 4 && a.Off99 < 10 && a.Speed99 < 0.1 && a.Still == 0, "perfect: " + a);
            Check(b.Speed > 1.5 && b.Off > 9 && b.Off < 11, "shaking: " + b);
            Check(c.Still > 80 && c.Speed > 2, "stopping: " + c);
        }

        static void Line(string what, Score score) { Console.WriteLine("     " + what.PadRight(28) + score); }
    }
}
