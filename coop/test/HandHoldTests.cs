// Offline tests of one player who holds another by hand: how the two pull at each other, each on their own PC, and see the other one a moment late. The game's hands need the game (test\game\GraspTest.cs).
using System;
using System.Collections.Generic;
using System.IO;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("hands")]
        static void HandGroup()
        {
            Test("the two come together without swinging, however late they see each other", HandHoldTests.Together);
            Test("a pair that drifts goes on as it did", HandHoldTests.Drifts);
            Test("whoever thrusts takes the other one along", HandHoldTests.Thrusts);
            Test("whoever turns swings the other one around", HandHoldTests.Swings);
            Test("two who hold each other pull no harder than one", HandHoldTests.Each);
            Test("an arm has some play, and pulls only so hard", HandHoldTests.Limits);
            Test("a push takes a while and a throw one step, and each is told once", HandHoldTests.Pushed);
            Test("the hand keeps them at arm's length", HandHoldTests.Wants);
            Test("a wall before them is nearer, and one beside them isn't", HandHoldTests.Picks);
            Test("what is said of a hold", HandHoldTests.Said);
        }
    }

    static class HandHoldTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        const double Step = 0.02;
        static readonly double[] sLate = { 0.04, 0.1, 0.2, 0.3 };   // seconds: on one line, over Steam, and two bad ones

        // A holds B, and B may hold A as well. Each PC knows its own player as they are, and the other one as they were.
        sealed class Two
        {
            public readonly List<Afloat> A = new List<Afloat>(), B = new List<Afloat>();
            public Vec Wanted = HandPull.Wanted(new Vec(-0.25f, -0.3f, 0.5f)), Spot = new Vec(0.05f, -0.35f, 0.15f);
            public bool Each; public double Late, Wrong; public Vec Thrust, Spin;   // Wrong: how far the clocks are apart

            // Face to face. They have come this way for a while: without that, each would guess the other one too far ahead at first.
            public Two(double late, double apart, Vec speed)
            {
                Late = late; const int Before = 20;
                for (var i = -Before; i <= 0; i++) { A.Add(new Afloat { Eyes = speed.Times(Step * i), Look = Sums.Straight, Speed = speed }); B.Add(new Afloat { Eyes = new Vec(0, 0, (float)apart).Add(speed.Times(Step * i)), Look = new Rot(0, 1, 0, 0), Speed = speed }); }
            }

            public Afloat Of(List<Afloat> who) => who[who.Count - 1];
            Afloat Shown(List<Afloat> who) => who[Math.Max(0, who.Count - 1 - (int)Math.Round(Late / Step))].By(Late + Wrong);
            public Vec Off => HandPull.Off(Of(A), Wanted, Of(B), Spot);
            public double Apart => Of(A).Speed.Minus(Of(B).Speed).Size();

            // What a player's own PC does to them.
            Vec Pull(Afloat me, Afloat other, bool holder)
            {
                Afloat a = holder ? me : other, b = holder ? other : me;
                return HandPull.On(HandPull.Off(a, Wanted, b, Spot), a.Speed.Minus(b.Speed), Each ? 2 : 1).Times(holder ? -1 : 1);
            }

            static Afloat Goes(Afloat one, Vec pull, Vec spin) { one.Speed = one.Speed.Add(pull.Times(Step)); one.Eyes = one.Eyes.Add(one.Speed.Times(Step)); one.Look = Rot.By(spin, Step) * one.Look; return one; }

            public void Run(double seconds, Action look = null)
            {
                for (var i = (int)Math.Round(seconds / Step); i > 0; i--)
                {
                    Afloat a = Of(A), b = Of(B); var onA = Pull(a, Shown(B), true); var onB = Pull(b, Shown(A), false);
                    if (Each) { onA = onA.Add(Pull(a, Shown(B), false)); onB = onB.Add(Pull(b, Shown(A), true)); }
                    A.Add(Goes(a, onA.Add(Thrust), Spin)); B.Add(Goes(b, onB, new Vec())); look?.Invoke();
                }
            }
        }

        static double Play => Dials.Hands.Play / 100;

        public static void Together()
        {
            foreach (var late in sLate)
            {
                var two = new Two(late, 1.9, new Vec()); var start = two.Off.Size(); Check(start > 0.4, "they begin " + start + " m from it"); var from = two.Off; double most = 0, past = 0;
                two.Run(4, () => { most = Math.Max(most, two.Apart); past = Math.Max(past, -two.Off.Dot(from) / start); });
                Check(two.Off.Size() < Play + 0.03, late + " s late, they are " + two.Off.Size() + " m from it after 4 s"); Check(two.Apart < 0.03, late + " s late, they still go at " + two.Apart);
                Check(past < Play + 0.06, late + " s late, they swing " + past + " m past it"); Check(most > 0.2 && most < 3, late + " s late, they come at " + most + " m/s");
                var middle = two.Of(two.A).Eyes.Add(two.Of(two.B).Eyes).Times(0.5).Minus(new Vec(0, 0, 0.95f)).Size(); Check(middle < 0.06, late + " s late, their middle has moved by " + middle);
            }
        }

        public static void Drifts()
        {
            foreach (var late in sLate) foreach (var wrong in new[] { -0.01, 0, 0.01 })
            {
                var two = new Two(late, 1.05, new Vec(0, 6, 0)) { Wrong = wrong }; Func<double> goes = () => (two.Of(two.A).Speed.Y + two.Of(two.B).Speed.Y) / 2; two.Run(4); var first = goes(); two.Run(20);
                Check(Math.Abs(first - 6) < (wrong == 0 ? 0.01 : 0.5), late + " s late and " + wrong + " wrong, 6 m/s are " + first + " once the arm is right"); Check(Math.Abs(goes() - first) < 0.05, late + " s late and " + wrong + " wrong, " + first + " m/s are " + goes() + " 20 s later"); Check(two.Apart < 0.1, "one goes " + two.Apart + " m/s faster");
            }
        }

        public static void Thrusts()
        {
            foreach (var late in sLate)
            {
                var two = new Two(late, 1.05, new Vec()); two.Run(1); two.Thrust = new Vec(0, 4, 0); double most = 0; two.Run(3, () => most = Math.Max(most, two.Off.Size()));
                Check(most < 0.9, late + " s late, the arm gets " + most + " m too long"); var fast = two.Of(two.B).Speed.Y; Check(fast > (late > 0.15 ? 2 : 4) && fast < 6.1, late + " s late, the other one goes at " + fast + " after 3 s, and 6 would be a half of the thrust");
                two.Thrust = new Vec(); two.Run(3); Check(two.Off.Size() < Play + 0.06 && two.Apart < 0.08, late + " s late, it doesn't calm down: " + two.Off.Size() + " m, " + two.Apart + " m/s");
            }
        }

        public static void Swings()
        {
            foreach (var late in sLate)
            {
                var two = new Two(late, 1.05, new Vec()); two.Run(1); two.Spin = new Vec(0, (float)(Math.PI / 2 / 0.5), 0); two.Run(0.5); two.Spin = new Vec(); var off = two.Off.Size(); Check(off > 0.5, "they were there at once"); two.Run(3);
                Check(two.Off.Size() < Play + 0.03 && two.Apart < 0.05, late + " s late, after a quarter turn: " + two.Off.Size() + " m, " + two.Apart + " m/s");
            }
        }

        public static void Each()
        {
            foreach (var late in sLate)
            {
                var one = new Two(late, 1.9, new Vec()); var both = new Two(late, 1.9, new Vec()) { Each = true }; one.Wanted.Y = both.Wanted.Y = one.Spot.Y;   // the same hold from both sides
                for (var i = 0; i < 150; i++) { one.Run(Step); both.Run(Step); Check(one.Off.Minus(both.Off).Size() < 0.001, "another way after " + i + " steps"); }
            }
        }

        public static void Limits()
        {
            var still = new Vec(); Check(HandPull.On(new Vec(0, 0, (float)Play - 0.01f), still, 1).Size() == 0, "it pulls within its play");
            var soft = HandPull.On(new Vec(0, 0, (float)Play + 0.5f), still, 1); Check(Math.Abs(soft.Z - 0.25 * Dials.Hands.Stiff) < 0.001 && soft.X == 0, "half a metre pulls with " + soft.Z);
            Check(Math.Abs(HandPull.On(new Vec(0, 9, 0), new Vec(50, 0, 0), 1).Size() - Dials.Hands.Pull) < 0.001, "harder than the most"); Check(HandPull.On(still, new Vec(1, 0, 0), 1).X > 0, "it doesn't slow them down");
            var seen = new Afloat { Speed = new Vec(5, 0, 0), Look = Sums.Straight }; Check(Math.Abs(seen.By(0.2).Eyes.X - 1) < 0.001 && seen.By(9).Eyes.X < 2.01 && seen.By(-1).Eyes.X == 0, "carried on to " + seen.By(9).Eyes.X);
            var turned = new Afloat { Eyes = new Vec(1, 2, 3), Look = Rot.By(new Vec(0.3f, 1, -0.5f), 1) }; Check(turned.AsSeen(turned.Sees(new Vec(0.4f, -1, 2))).Minus(new Vec(0.4f, -1, 2)).Size() < 0.0001, "there and back");
        }

        static HandShove Push(out int steps, params float[] gained)
        {
            var shove = new HandShove(); for (steps = 1; steps < 200; steps++) if (shove.Step(new Vec(0, 0, steps <= gained.Length ? gained[steps - 1] : 0), Step)) return shove;
            throw new Exception("it is never over");
        }

        public static void Pushed()
        {
            var one = Push(out var steps, 7); Check(Math.Abs(one.Speed.Z - 7) < 0.001 && one.Any && steps <= 4, "a throw: " + one.Speed.Z + " after " + steps + " steps");
            var many = new float[13]; for (var i = 1; i < many.Length; i++) many[i] = 0.4f;   // the first step comes too early for it
            one = Push(out steps, many); Check(Math.Abs(one.Speed.Z - 4.8) < 0.001 && steps <= 17, "a push: " + one.Speed.Z + " after " + steps + " steps");
            one = Push(out steps); Check(!one.Any && steps * Step < 0.2, "nothing: after " + steps + " steps"); one = Push(out steps, 0.1f, 0.1f); Check(!one.Any, "a touch");
            many = new float[150]; for (var i = 0; i < many.Length; i++) many[i] = 0.1f; one = Push(out steps, many); Check(steps * Step <= HandShove.Longest + Step, "a push without an end: " + steps + " steps");
        }

        public static void Wants()
        {
            var near = HandPull.Wanted(new Vec(-0.2f, -0.2f, 0.3f)); Check(Math.Abs(near.Size() - Dials.Hands.Arm) < 0.001 && near.X < 0 && near.Y < 0, "too near: " + near.Size());
            var far = HandPull.Wanted(new Vec(0, -0.3f, 1)); Check(far.Z == 1, "it was moved"); var none = HandPull.Wanted(new Vec()); Check(none.Z > 0.4 && none.Size() < 2, "without the game's place"); Check(HandPull.Wanted(new Vec(0, 0, 50)).Size() <= 2, "far away");
        }

        public static void Picks()
        {
            Check(HandPull.Nearer(false, 0, 0, 2, 0.1), "there is nothing else"); Check(!HandPull.Nearer(true, 1, 0, 1.3, 0), "a wall in front of them"); Check(HandPull.Nearer(true, 1.5, 0, 1.3, 0), "a wall behind them");
            Check(HandPull.Nearer(true, 0.8, 0.03, 1.3, 0), "a floor at the edge of the view"); Check(!HandPull.Nearer(true, 1.6, 0, 1.3, 0.02), "they are beside what is looked at");
        }

        public static void Said()
        {
            var hold = new HandHold { Visit = 4, Victim = 2, Hands = HandHold.Right, Bone = Bones.Spine3, At = new Vec(0.1f, 0.2f, 0.3f), Spot = new Vec(0, -0.4f, 0.1f), Wanted = new Vec(0.2f, -0.3f, 0.8f) };
            var back = HandHold.From(hold.ToBytes()); Check(back.Visit == 4 && back.Victim == 2 && back.Hands == 2 && back.Bone == Bones.Spine3 && back.At.Z == 0.3f && back.Spot.Y == -0.4f && back.Wanted.Z == 0.8f, "another one came back");
            Check(HandHold.From(new HandHold { Visit = 1, Victim = 1 }.ToBytes()).Hands == 0, "letting go");
            Bad(h => h.Victim = 9, "the ninth player"); Bad(h => h.Hands = 4, "a third hand"); Bad(h => h.Bone = Bones.All, "a bone that nobody has"); Bad(h => h.At = new Vec(0, 3, 0), "far from the bone"); Bad(h => h.Spot = new Vec(0, 0, 9), "far from their eyes"); Bad(h => h.Wanted = new Vec(float.NaN, 0, 0), "nowhere");
        }

        static void Bad(Action<HandHold> change, string what)
        {
            var hold = new HandHold { Visit = 4, Victim = 2, Hands = 1, Bone = Bones.Spine3 }; change(hold);
            try { HandHold.From(hold.ToBytes()); } catch (InvalidDataException) { return; }
            throw new Exception(what + " was taken");
        }
    }
}
