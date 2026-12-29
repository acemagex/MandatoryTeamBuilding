// Offline tests of the reticle that turns red on a player: how it goes there, follows them and lets go. What it is on is up to the tools, and needs the game (test\game\ReticleTest.cs).
using System;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("reticle")]
        static void ReticleGroup()
        {
            Test("it turns red within a tenth of a second, and lets go once nobody is there", ReticleTests.Red);
            Test("at the edge of a body it doesn't flicker", ReticleTests.Edge);
            Test("it goes to them without a jump, and is there soon", ReticleTests.Goes);
            Test("it stays on somebody who drifts past, and doesn't trail behind", ReticleTests.Follows);
            Test("from one place on them to the next it goes softly too", ReticleTests.Changes);
            Test("where it only turns red, it never moves", ReticleTests.Stays);
            Test("another tool begins anew", ReticleTests.Forgets);
            Test("the same at 30 and at 140 pictures a second", ReticleTests.Frames);
        }
    }

    static class ReticleTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        const float Frame = 1 / 60f, Sticks = 0.12f;

        static void Run(Latch latch, int who, int spot, float seconds, float frame = Frame) { for (var i = (int)Math.Round(seconds / frame); i > 0; i--) latch.Step(who, spot, Sticks, frame); }

        // Where it stands after this frame. The game's own reticle is in the middle, at 0.
        static float Stand(Latch latch, float spot, float frame = Frame) { float x = spot, y = 0; latch.Follow(ref x, ref y, 0, 0, frame); return x; }

        public static void Red()
        {
            var latch = new Latch(); latch.Step(-1, -1, Sticks, Frame); Check(latch.On < 0 && latch.Red == 0 && latch.Shape == 0, "red on nobody");
            latch.Step(2, 1, Sticks, Frame); Check(latch.On == 2 && latch.Red > 0 && latch.Red < 0.5f, "after one frame: " + latch.Red);
            Run(latch, 2, 1, 0.1f); Check(latch.Red == 1 && latch.Shape == 1, "after 0.1 s: " + latch.Red + ", " + latch.Shape);
            Run(latch, -1, -1, 0.1f); Check(latch.On == 2 && latch.Red == 1, "gone too early");
            Run(latch, -1, -1, 0.05f); Check(latch.On < 0 && latch.Red == 0 && !latch.Moves, "still on them"); Check(latch.Shape > 0, "the wedges were gone at once");
            Run(latch, -1, -1, 0.25f); Check(latch.Shape == 0, "the wedges stay: " + latch.Shape);
        }

        public static void Edge()
        {
            var latch = new Latch(); Run(latch, 1, 3, 0.2f);
            for (var i = 0; i < 100; i++) { latch.Step(i % 5 == 0 ? 1 : -1, i % 5 == 0 ? 3 : -1, Sticks, Frame); Check(latch.On == 1 && latch.Spot == 3 && latch.Red == 1 && latch.Shape == 1, "it flickers in frame " + i); }
            var none = new Latch(); none.Step(1, 3, 0, Frame); none.Step(-1, -1, 0, Frame); Check(none.On < 0, "at 0 it doesn't stick");
        }

        public static void Goes()
        {
            var latch = new Latch(); latch.Step(1, 0, Sticks, Frame); var was = Stand(latch, 100); Check(was > 5 && was < 40, "the first frame: " + was);
            for (var i = 0; i < 30; i++) { latch.Step(1, 0, Sticks, Frame); var now = Stand(latch, 100); Check(now > was && now <= 100, "it goes back or too far: " + was + ", " + now); was = now; if (i == 14) Check(now > 95, "after a quarter of a second: " + now); }
            Check(was > 99, "after half a second: " + was);
        }

        public static void Follows()
        {
            var latch = new Latch(); float spot = 0, now = 0;
            for (var i = 0; i < 120; i++) { spot += 10; latch.Step(1, 0, Sticks, Frame); now = Stand(latch, spot); }
            Check(Math.Abs(now - spot) < 0.01f, "it trails by " + (spot - now) + " of 10 for each frame");
        }

        public static void Changes()
        {
            var latch = new Latch(); for (var i = 0; i < 60; i++) { latch.Step(1, 0, Sticks, Frame); Stand(latch, 100); }
            latch.Step(1, 4, Sticks, Frame); var now = Stand(latch, 200); Check(now > 105 && now < 140, "to the next place on them: " + now);
            for (var i = 0; i < 60; i++) { latch.Step(1, 4, Sticks, Frame); now = Stand(latch, 200); }
            latch.Step(3, 4, Sticks, Frame); now = Stand(latch, 100); Check(now < 195 && now > 160, "to somebody else: " + now); Check(latch.Red == 1, "and it stays red");
            // Let go and caught again: from where the game's reticle is then, and not from where it was.
            Run(latch, -1, -1, 0.5f); latch.Step(3, 4, Sticks, Frame); now = Stand(latch, 100); Check(now > 5 && now < 40, "caught again: " + now);
        }

        public static void Stays()
        {
            var latch = new Latch(); Run(latch, 1, -1, 0.5f); Check(latch.On == 1 && latch.Red == 1 && !latch.Moves, "it would move");
            latch.Step(1, 2, Sticks, Frame); Check(latch.Moves, "with a place it moves"); var now = Stand(latch, 100); Check(now < 40, "with a jump: " + now);
        }

        public static void Forgets()
        {
            var latch = new Latch(); Run(latch, 1, 2, 0.5f); Stand(latch, 100); latch.Forget(); Check(latch.On < 0 && latch.Red == 0 && latch.Shape == 0 && !latch.Moves, "something is left");
            latch.Step(1, 2, Sticks, Frame); var now = Stand(latch, 100); Check(now < 40 && latch.Red < 0.5f, "it begins where the other tool left it: " + now);
        }

        public static void Frames()
        {
            Func<float, float> after = rate => { var latch = new Latch(); float now = 0; for (var i = 0; i < Math.Round(0.1f * rate); i++) { latch.Step(1, 0, Sticks, 1 / rate); now = Stand(latch, 100, 1 / rate); } return now; };
            float slow = after(30), fast = after(140); Check(Math.Abs(slow - fast) < 1, "after a tenth of a second it is at " + slow + " and at " + fast);
        }
    }
}
