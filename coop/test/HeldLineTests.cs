// The line of a grapple with a player on its end: it reels them in, or keeps its length. What the game does with the key needs the game (test\game\PlayTest.cs).
using System;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("reeling")]
        static void Reeling()
        {
            Test("the key reels in, or stops a line that reels by itself", () => Check(HeldLine.Reels(false, true) && !HeldLine.Reels(false, false) && HeldLine.Reels(true, false) && !HeldLine.Reels(true, true), "the wrong way round"));
            Test("without the key nobody is pulled", ReelKeeps);
            Test("they get no further than they were", ReelHolds);
            Test("the key pulls them in, and no faster than the rule says", ReelPulls);
            Test("letting go of it stops them where they are", ReelStops);
            Test("then the line is that long", ReelShorter);
            Test("they can come nearer by themselves", ReelFree);
            Test("a holder who flies off takes them along", ReelTows);
            Test("a holder who comes doesn't push them away", ReelComes);
            Test("no pull is stronger than the rule says", ReelLimits);
        }

        // One player on the line of another one, who is at At and goes at Goes, on the same straight line. Far: metres between them.
        sealed class OnLine
        {
            public const float Step = 0.02f;
            readonly HeldLine mLine = new HeldLine();
            public double Me, Speed, At, Goes; public float Hardest;
            public double Far => At - Me;
            public float Length => mLine.Length;

            public OnLine(double far) { At = far; }

            public OnLine For(double seconds, bool reels, Action<OnLine> look = null)
            {
                for (var i = 0; i < Math.Round(seconds / Step); i++)
                {
                    var way = Far >= 0 ? 1 : -1;
                    var pull = mLine.Pull((float)Math.Abs(Far), (float)(Speed * way), (float)(Goes * way), reels, Step);
                    Hardest = Math.Max(Hardest, Math.Abs(pull)); Speed += way * pull * Step; Me += Speed * Step; At += Goes * Step;
                    look?.Invoke(this);
                }
                return this;
            }
        }

        static void ReelKeeps() { var one = new OnLine(20).For(5, false); Check(one.Me == 0 && one.Speed == 0 && one.Length == 20, "moved " + one.Me); }

        static void ReelHolds()
        {
            var furthest = 0.0; var one = new OnLine(10) { Speed = -4 }.For(8, false, o => furthest = Math.Max(furthest, o.Far));
            Check(furthest > 10 && furthest < 12, "got to " + furthest + " m"); Check(Math.Abs(one.Far - 10) < 0.2 && Math.Abs(one.Speed) < 0.1, "at " + one.Far + " m in the end, at " + one.Speed + " m/s");
        }

        static void ReelPulls()
        {
            var fastest = 0.0; var one = new OnLine(40).For(3, true, o => fastest = Math.Max(fastest, o.Speed));
            Check(one.Far < 25, "only as near as " + one.Far + " m"); Check(fastest > Dials.Grapple.Fastest * 0.95 && fastest <= Dials.Grapple.Fastest + 0.01, "at " + fastest + " m/s");
        }

        static void ReelStops()
        {
            var one = new OnLine(30).For(2, true); var from = one.Far; Check(one.Speed > 5, "it didn't come at all"); one.For(2, false); var stopped = one.Far;
            Check(Math.Abs(one.Speed) < 0.05, "still at " + one.Speed + " m/s"); Check(from - stopped > 1 && from - stopped < 8, "it took " + (from - stopped) + " m"); one.For(5, false); Check(Math.Abs(one.Far - stopped) < 0.3, "then from " + stopped + " to " + one.Far);
        }

        static void ReelShorter()
        {
            var one = new OnLine(30).For(2, true).For(2, false); var far = one.Far; Check(Math.Abs(one.Length - far) < 0.1, "a length of " + one.Length + " at " + far + " m");
            var furthest = 0.0; one.Speed = -4; one.For(4, false, o => furthest = Math.Max(furthest, o.Far)); Check(furthest < far + 2, "got from " + far + " to " + furthest + " m");
            Check(new OnLine(1).For(1, true).Length == Dials.Grapple.Slack, "shorter than where it goes slack");
        }

        static void ReelFree()
        {
            var one = new OnLine(20) { Speed = 3 }.For(4, false); Check(Math.Abs(one.Speed - 3) < 0.001 && one.Length == 20, "never reeled: " + one.Speed + " m/s, " + one.Length + " m");
            one = new OnLine(30).For(1, true).For(2, false); one.Speed = 3; one.For(2, false); Check(Math.Abs(one.Speed - 3) < 0.001, "after reeling: " + one.Speed + " m/s");
        }

        static void ReelTows()
        {
            var one = new OnLine(10) { Goes = 5 }.For(10, false); Check(Math.Abs(one.Speed - 5) < 0.1 && one.Far < 12.5, "at " + one.Speed + " m/s, " + one.Far + " m behind");
            one = new OnLine(20) { Goes = 3 }.For(2, true).For(2, false); Check(Math.Abs(one.Speed - 3) < 0.1, "stopped to " + one.Speed + " m/s beside a holder at 3");
        }

        static void ReelComes()
        {
            var least = 0.0; new OnLine(20) { Goes = -3 }.For(4, false, o => least = Math.Min(least, o.Speed)); Check(least == 0, "pushed off at " + least + " m/s");
            new OnLine(20) { Goes = -3 }.For(1, true).For(2, false, o => least = Math.Min(least, o.Speed)); Check(least > -0.001, "after reeling, pushed off at " + least + " m/s");
        }

        static void ReelLimits()
        {
            foreach (var reels in new[] { true, false })
                foreach (var speed in new[] { -30.0, 0, 30 })
                {
                    var one = new OnLine(15) { Speed = speed }.For(3, reels).For(3, !reels); Check(one.Hardest <= Dials.Grapple.Pull + 0.001f, "a pull of " + one.Hardest + " at " + speed + " m/s"); Check(!double.IsNaN(one.Me), "nowhere");
                }
        }
    }
}
