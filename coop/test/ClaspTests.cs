// Offline tests of the hand of somebody who holds another player: it lies on their suit, stays out of it, and stays there. On the plain suit of HoleTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("clasps")]
        static void ClaspsGroup()
        {
            Test("a hand on another player lies on their suit and not in it, wherever it holds them, also close up", ClaspLies);
            Test("round an arm or a shin the fingers close, and only once the hand is there", ClaspGrips);
            Test("it stays where it is while both move, and looks for no other place", ClaspStays);
            Test("when they turn away under it, it goes over to the near side without a jump", ClaspGoesOver);
            Test("no hand lies on an arm that has been cut off, or beyond the cut", ClaspLost);
            Test("two hands on one spot lie beside each other", ClaspTwo);
            Test("it lets go, and the arm is as before", ClaspLetsGo);
            Test("a hold that begins at arm's length ends as good as one from close by, and without a jump", ClaspDrawn);
            Test("the search runs beside the game: on the bodies as they were, one hand after the other, and an old one counts no more", ClaspBeside);
            Test("a search that goes wrong is told, also from another thread", ClaspWrong);
            Test("the first search, made beforehand, works", () => Clasp.Prepare(PlainGirth(), Person()));
        }

        // One who holds and one who is held, both hanging still at first. The held one is where the spot is so far in front of the other one's eyes.
        sealed class Holding
        {
            public readonly BodyFeel Feel = new BodyFeel(); public readonly BodyMotion Holder = new BodyMotion(Person()), Held = new BodyMotion(Person()); public readonly Clasp Right, Left;
            public P3 Eyes, Theirs; public Q4 View = Q4.None, TheirView; public int Bone; public P3 At; public bool WithRight, WithLeft, Reaches; public BodyPiece Piece; public float Frame = 1 / 60f;   // Reaches: with no place yet the arm stretches out, as in BodySenses.Hand
            public Holding(Blow spot, float far, float turned, bool right, bool left, Action<Action> runs = null, bool reaches = false, BodyPiece piece = null)
            {
                Piece = piece;
                Right = new Clasp(runs); Left = new Clasp(runs); Reaches = reaches;
                Bone = spot.Bone; At = spot.At; WithRight = right; WithLeft = left; TheirView = Q4.About(P3.Up, turned); Held.Step(Feel, Looks(Theirs, TheirView), Hanging()); Theirs = new P3(0, -0.1f, far) - Spot; Held.Reset(); Step();
            }
            public P3 Spot => Held.At(Bone) + Held.Turned * Held.Joints.Turned(Bone) * At;
            public Holding Step()
            {
                Held.Step(Feel, Looks(Theirs, TheirView, Frame), Hanging()); var now = Looks(Eyes, View, Frame); if (!Holder.Known) Holder.Step(Feel, now, Hanging());
                if (WithRight && Right.On(PlainGirth(), Held, Holder, Bone, At, 1, true, Left, Frame, out var grip, Piece)) now.RightHand = grip; else if (WithRight && Reaches) now.RightHand = Stretched(Bones.RightShoulder); else if (!WithRight) Right.Off();
                if (WithLeft && Left.On(PlainGirth(), Held, Holder, Bone, At, 1, false, Right, Frame, out grip, Piece)) now.LeftHand = grip; else if (WithLeft && Reaches) now.LeftHand = Stretched(Bones.LeftShoulder); else if (!WithLeft) Left.Off();
                Holder.Step(Feel, now, Hanging()); return this;
            }
            Grip Stretched(int shoulder) { var back = Holder.At(shoulder) - Spot; return new Grip { On = true, Number = int.MinValue + 2, At = Spot + back.Unit * Math.Min(0.25f, back.Length / 2) }; }
            public Holding For(float seconds) { for (var i = (int)Math.Round(seconds / Frame); i > 0; i--) Step(); return this; }

            // Along the middle of a hand, from the wrist to the longest finger's end, the thumb, and along the forearm: each with how thick it is there. In the world.
            public IEnumerable<KeyValuePair<P3, float>> Hand(bool right)
            {
                var j = Holder.Joints; int hand = right ? Bones.RightHand : Bones.LeftHand, middle = hand + 4, side = right ? 1 : -1; P3 World(P3 at) => Holder.Place + Holder.Turned * at;
                j.All(out var at_, out var turned); yield return new KeyValuePair<P3, float>(World(at_[hand] + turned[hand] * new P3(side * 0.085f, 0, 0)), 0.03f); yield return new KeyValuePair<P3, float>(World(at_[middle]), 0.02f);
                yield return new KeyValuePair<P3, float>(World(at_[middle + 1]), 0.009f); yield return new KeyValuePair<P3, float>(World(at_[middle + 2]), 0.009f); yield return new KeyValuePair<P3, float>(World(at_[middle + 2] + turned[middle + 2] * (j.Body.From[middle + 2] * 0.8f)), 0.009f);
                yield return new KeyValuePair<P3, float>(World(at_[hand + 15]), 0.009f); foreach (var t in new[] { 0.5f, 0.8f }) yield return new KeyValuePair<P3, float>(World(P3.Mix(at_[hand - 1], at_[hand], t)), 0.045f);
            }
            // How deep a point of the world is in the held one's suit, and in which part.
            public float Deep(P3 at, out int part) { var inside = Held.Turned.Back * (at - Held.Place); var most = float.MinValue; part = 0; foreach (var p in Girth.Parts.Append(Bones.Head)) { var deep = PlainGirth().Depth(Held.Joints, p, inside); if (deep > most) { most = deep; part = p; } } return most; }
        }

        static Blow[] Spots() => new[] { InTrunk(1.4f, 0), InTrunk(1.3f, 30), InTrunk(1.12f, 0), InTrunk(1.2f, 80), InLimb(Bones.LeftShoulder, 0.5f, P3.Ahead), InLimb(Bones.RightElbow, 0.5f, P3.Ahead), InLimb(Bones.LeftHip, 0.5f, P3.Ahead), InLimb(Bones.RightKnee, 0.5f, P3.Ahead) };

        // How far the suit is from a point of the hand, the way the palm faces: straight to the middle of the body it would be a long way beside a slanted chest.
        // The knuckles are where the real suit has them, 12.5 cm from the wrist: the plain one's hand is shorter, and with the heel up there is air under the middle of a palm.
        static float Under(Holding h, Press press, bool right)
        {
            var j = h.Holder.Joints; var wrist = right ? Bones.RightHand : Bones.LeftHand; var from = h.Holder.Place + h.Holder.Turned * (j.At(wrist) + j.Turned(wrist) * new P3(right ? 0.125f : -0.125f, 0, 0)); var way = h.Held.Turned * h.Held.Joints.Turned(press.Bone) * press.Turn * -P3.Up; var far = 0f; while (far < 0.2f && h.Deep(from + way * far, out _) < 0) far += 0.005f; return far;
        }

        static void ClaspLies()
        {
            // They are drawn to 0.8 m from the eyes (Dials.Hands.Arm). Nearer than that when both are squeezed in somewhere, further away for a moment at the beginning.
            foreach (var spot in Spots()) foreach (var far in new[] { 0.5f, 0.65f, 0.8f, 0.95f, 1.15f }) foreach (var turned in new[] { 180, 230, 100 }) foreach (var right in new[] { false, true })
            {
                var h = new Holding(spot, far, turned, right, !right).For(1.5f); var c = right ? h.Right : h.Left; var where = (right ? "right" : "left") + " hand on " + Bones.Names[spot.Bone] + ", " + far + " m away, turned by " + turned; if (far > 1 && c.Is == null) continue; Check(c.Is != null, "no hand comes: " + where);
                foreach (var p in h.Hand(right)) { var deep = h.Deep(p.Key, out var part) + p.Value; Check(deep < 0.03f, "it is " + deep + " m in " + Bones.Names[part] + ": " + where); }
                var off = -h.Hand(right).Take(5).Max(p => h.Deep(p.Key, out _) + p.Value); Check(off < 0.03f, "it is " + off + " m off the suit: " + where); var under = Under(h, c.Is, right); Check(under < 0.07f, "there is nothing under its knuckles for " + under + " m, with " + c.Is.Wraps + " fingers closed: " + where + ", its heel costs " + c.Is.Costs); if (turned == 180) Check(c.Is.Off < (Bones.Limb(spot.Bone) == 0 ? 0.13f : 0.08f), "it lies " + c.Is.Off + " m beside the spot: " + where);   // on the trunk it may go over to an edge
                Check(c.Times == 1, "it has looked " + c.Times + " times: " + where);
            }
            // Of a glove and a boot there is no map: there it is the wrist or the ankle.
            foreach (var bone in new[] { Bones.Head, Bones.LeftHand, Bones.RightFoot }) { var at = bone == Bones.Head ? new P3(0, 0.02f, 0.2f) : new P3(); var h = new Holding(new Blow { Bone = bone, At = at }, 0.8f, 180, true, false).For(1.5f); Check(h.Right.Is != null && (h.Holder.At(Bones.RightHand) - h.Spot).Length < 0.25f, "a hand on " + Bones.Names[bone] + " is " + (h.Holder.At(Bones.RightHand) - h.Spot).Length + " m away"); foreach (var p in h.Hand(true)) { var deep = h.Deep(p.Key, out _) + p.Value; Check(deep < 0.03f, "a hand on " + Bones.Names[bone] + " is " + deep + " m in it"); } }
        }

        static void ClaspGrips()
        {
            foreach (var spot in new[] { InLimb(Bones.LeftShoulder, 0.5f, P3.Ahead), InLimb(Bones.RightElbow, 0.5f, P3.Ahead), InLimb(Bones.RightKnee, 0.5f, P3.Ahead) }) foreach (var right in new[] { false, true })
            {
                var h = new Holding(spot, 0.8f, 180, right, !right); var where = (right ? "right" : "left") + " hand on " + Bones.Names[spot.Bone]; int hand = right ? Bones.RightHand : Bones.LeftHand; var was = new Q4[Bones.Fingers]; var most = 0f; Now();
                for (var i = 0; i < 90; i++) { h.Step(); for (var k = 0; k < Bones.Fingers; k++) most = Math.Max(most, Q4.Apart(was[k], h.Holder.Pose.Turn[hand + 1 + k])); Now(); }
                var c = (right ? h.Right : h.Left).Is; Check(c != null && c.Wraps > 2, (c == null ? "no hand" : c.Wraps + " fingers") + " close round it: " + where); Check(most < 25, "a finger's joint turns by " + most + " degrees in a frame: " + where);
                h.Holder.Joints.All(out var at, out var turned);
                for (var f = 0; f < 4; f++) { var last = hand + 3 + f * 3; var deep = h.Deep(h.Holder.Place + h.Holder.Turned * (at[last] + turned[last] * (Person().From[last] * 0.8f)), out _) + 0.009f; Check(deep < 0.02f && deep > -0.05f, "the end of finger " + f + " is " + deep + " m in: " + where); }

                void Now() { for (var k = 0; k < Bones.Fingers; k++) was[k] = h.Holder.Pose.Turn[hand + 1 + k]; }
            }
        }

        static void ClaspStays()
        {
            foreach (var frame in new[] { 1 / 30f, 1 / 60f, 1 / 144f }) foreach (var spot in new[] { InTrunk(1.4f, 0), InLimb(Bones.LeftShoulder, 0.5f, P3.Ahead) })
            {
                var h = new Holding(spot, 0.8f, 180, true, false) { Frame = frame }.For(1); var p = h.Right.Is; var time = 0f;
                for (; time < 3; time += frame)
                {
                    h.Theirs += new P3(0.05f, 0.03f, 0.02f) * frame; h.Eyes += new P3(0.02f, 0.03f, 0) * frame; h.View = Looking(5 * (float)Math.Sin(time)); h.TheirView = Q4.About(P3.Up, 180 + 15 * (float)Math.Sin(time)); h.Step();
                    var there = h.Held.At(p.Bone) + h.Held.Turned * h.Held.Joints.Turned(p.Bone) * p.At; Close(h.Holder.At(Bones.RightHand), there, 0.015, "the wrist, at " + time + " s"); Check(Q4.Apart(h.Holder.Turned * h.Holder.Joints.Turned(Bones.RightHand), h.Held.Turned * h.Held.Joints.Turned(p.Bone) * p.Turn) < 1, "and it turns with them");
                }
                Check(h.Right.Times == 1, "it has looked " + h.Right.Times + " times");
            }
        }

        static void ClaspGoesOver()
        {
            foreach (var spot in new[] { InTrunk(1.35f, 0), InLimb(Bones.RightHip, 0.5f, P3.Ahead) }) foreach (var right in new[] { false, true })
            {
                var h = new Holding(spot, 0.75f, 180, right, !right).For(1); int hand = right ? Bones.RightHand : Bones.LeftHand; var was = h.Holder.At(hand); Q4 stood = h.Holder.Joints.Turned(hand), hung = h.Holder.Joints.Turned(hand - 2); float fast = 0, turns = 0, swings = 0;
                for (var i = 0; i < 360; i++)
                {
                    h.TheirView = Q4.About(P3.Up, 180 + Math.Min(170, i * 170 / 240f)); h.Step(); fast = Math.Max(fast, (h.Holder.At(hand) - was).Length); turns = Math.Max(turns, Q4.Apart(h.Holder.Joints.Turned(hand), stood)); was = h.Holder.At(hand); stood = h.Holder.Joints.Turned(hand);
                    swings = Math.Max(swings, Q4.Apart(h.Holder.Joints.Turned(hand - 2), hung)); hung = h.Holder.Joints.Turned(hand - 2);
                }
                var c = right ? h.Right : h.Left; var where = (right ? "right" : "left") + " hand on " + Bones.Names[spot.Bone]; Check(c.Times > 1 && c.Times < 8, "it has looked " + c.Times + " times: " + where); Check(fast < 0.12f && turns < 16 && swings < 16, "it goes by " + fast + " m and turns by " + turns + " degrees in a frame, and the upper arm by " + swings + ": " + where);
                foreach (var p in h.Hand(right)) { var deep = h.Deep(p.Key, out var part) + p.Value; Check(deep < 0.05f, "in the end it is " + deep + " m in " + Bones.Names[part] + ": " + where); }
            }
        }

        static void ClaspLost()
        {
            // The hand holds the arm, or a flank with the arm before it: where that is still there, the hand lies on it.
            var whole = new BodyPiece(Person()); var way = Person().From[Bones.LeftElbow].Unit; var rest = whole.Off(Bones.LeftShoulder, way, Wound.AtShoulder + 0.02f)[1]; Check(!rest.Has(Bones.LeftElbow) && rest.Has(Bones.LeftShoulder), "the arm is cut off below the shoulder"); var onArm = 0;
            foreach (var held in new[] { InTrunk(1.2f, -60), InTrunk(1.2f, -80), InTrunk(1.2f, -100), InLimb(Bones.LeftShoulder, 0.8f, P3.Ahead), InLimb(Bones.LeftElbow, 0.3f, P3.Ahead) }) foreach (var turned in new[] { 180, 210, 240, 270 })
            {
                var spot = held; var where = "held at " + Bones.Names[spot.Bone] + ", turned by " + turned; var h = new Holding(spot, 0.7f, turned, true, false).For(1); if (h.Right.Is != null && Bones.Limb(h.Right.Is.Bone) == 3) onArm++; else continue;
                h.Piece = rest; h.For(1); Lies(h, "after the cut, " + where); Lies(new Holding(spot, 0.7f, turned, true, false, null, false, rest).For(1), where);
            }
            Check(onArm > 0, "with the arm still there, no hand lies on it, so this proves nothing");

            void Lies(Holding h, string where) { var c = h.Right.Is; Check(c == null || c.Bone != Bones.LeftElbow, "it lies on the lost forearm: " + where); Check(c == null || c.Bone != Bones.LeftShoulder || rest.Holds(c.Bone, c.Palm(true) - way * 0.02f) > 0, "it lies beyond the cut: " + where); }
        }

        static void ClaspTwo()
        {
            foreach (var first in new[] { 0, 1, 2 })
            {
                var h = new Holding(InTrunk(1.35f, 0), 0.8f, 180, first != 1, first != 0).For(1); var was = first == 1 ? h.Left.Is : h.Right.Is; h.WithRight = h.WithLeft = true; h.For(1); Check(h.Right.Is != null && h.Left.Is != null, "both hold on"); Check((first == 1 ? h.Left.Is : h.Right.Is) == was, "the first one stays where it is");
                var apart = float.MaxValue; foreach (var a in h.Hand(true).Take(5)) foreach (var b in h.Hand(false).Take(5)) apart = Math.Min(apart, (a.Key - b.Key).Length); Check(apart > 0.06f, "they are " + apart + " m apart");
                Check((h.Holder.At(Bones.RightHand) - h.Holder.At(Bones.LeftHand)).X > 0.05f, "and don't cross");
            }
        }

        // As every hold in the game begins: from further away than an arm reaches, and drawn to 0.8 m within a second. The arm's first quarter of a second doesn't count: there it swings out from hanging loose, as to any grip.
        // From then on the hand itself hardly moves, so what can jump is the elbow, when the first place is found.
        static void ClaspDrawn()
        {
            foreach (var spot in Spots()) foreach (var right in new[] { false, true })
            {
                var h = new Holding(spot, 1.4f, 180, right, !right, null, true); var where = (right ? "right" : "left") + " hand on " + Bones.Names[spot.Bone]; int hand = right ? Bones.RightHand : Bones.LeftHand; var was = h.Holder.At(hand); Q4 stood = h.Holder.Joints.Turned(hand), hung = h.Holder.Joints.Turned(hand - 2); float fast = 0, turns = 0, swings = 0;
                for (var i = 0; i < 240; i++)
                {
                    if (i < 60) h.Theirs -= P3.Ahead * 0.01f; h.Step(); if (i == 15) fast = turns = swings = 0; fast = Math.Max(fast, (h.Holder.At(hand) - was).Length); turns = Math.Max(turns, Q4.Apart(h.Holder.Joints.Turned(hand), stood)); was = h.Holder.At(hand); stood = h.Holder.Joints.Turned(hand);
                    swings = Math.Max(swings, Q4.Apart(h.Holder.Joints.Turned(hand - 2), hung)); hung = h.Holder.Joints.Turned(hand - 2);
                }
                var c = right ? h.Right : h.Left; Check(c.Is != null, "it has a place: " + where); Check(fast < 0.06f && turns < 10 && swings < 7, "it goes by " + fast + " m and turns by " + turns + " degrees in a frame, and the upper arm by " + swings + ": " + where);
                Presses.Still(PlainGirth(), h.Held.Joints, Clasp.From(h.Holder, h.Held), c.Is, right, out var score, out var deep); var near = new Holding(spot, 0.8f, 180, right, !right).For(1.5f); var best = (right ? near.Right : near.Left).Is;
                Check(score < best.Score + 9 && deep < Math.Max(0.02f, best.Deep + 0.01f), "it is " + score + " bad and " + deep + " m deep, one from close by " + best.Score + " and " + best.Deep + ": " + where); Check(c.Is.Off < best.Off + 0.06f, "it lies " + c.Is.Off + " m beside the spot, one from close by " + best.Off + ": " + where); Check(c.Times < 9, "it has looked " + c.Times + " times: " + where);
            }
        }

        static void ClaspBeside()
        {
            var later = new List<Action>(); var at = InTrunk(1.35f, 0); var h = new Holding(at, 0.8f, 180, true, true, later.Add); Check(later.Count == 1, "only one hand looks, not " + later.Count);
            // They move on meanwhile, and the search doesn't see that.
            h.TheirView = Q4.About(P3.Up, 120); h.Eyes += P3.Up * 0.2f; h.For(0.3f); Check(later.Count == 1 && h.Right.Is == null && h.Left.Is == null, "and has no place yet"); later[0](); h.Step(); var one = new Holding(at, 0.8f, 180, true, false).Right.Is;
            Check(h.Right.Is != null && h.Right.Is.Bone == one.Bone, "then it has one"); Close(h.Right.Is.At, one.At, 0.001, "the same as when it was looked for at once"); Check(later.Count == 2 && h.Left.Is == null, "and the other hand looks"); later[1](); h.Step(); Check(h.Left.Is != null && h.Left.Is.Beside, "for a place beside it");
            // The same when both have a place and need another one: looking at the same time, each would keep clear of the place that the other one is leaving.
            later.Clear(); h.TheirView = Q4.About(P3.Up, 350); h.For(2.5f); Check(later.Count == 1, "when they turn away, one hand looks and the other one waits, not " + later.Count); later[0](); h.Step(); h.Step(); Check(later.Count == 2, "and looks as soon as the first one is done, not " + later.Count);
            later.Clear(); h = new Holding(at, 0.8f, 180, true, false, later.Add); h.WithRight = false; h.For(0.1f); later[0](); h.WithRight = true; h.Step(); Check(h.Right.Is == null && later.Count == 2, "what was looked for before they let go counts no more");
            // And really on another thread, while both go on.
            h = new Holding(at, 0.8f, 180, true, true, work => System.Threading.Tasks.Task.Run(work)); for (var i = 0; i < 3000 && (h.Right.Is == null || h.Left.Is == null); i++) { h.TheirView = Q4.About(P3.Up, 180 + 5 * (float)Math.Sin(i * 0.1f)); h.Step(); System.Threading.Thread.Sleep(5); }
            Check(h.Right.Is != null && h.Left.Is != null, "both hands get there");
        }

        static void ClaspWrong()
        {
            var h = new Holding(InTrunk(1.35f, 0), 0.8f, 180, false, false).For(0.2f); var told = 0;
            foreach (var runs in new Action<Action>[] { null, work => { var thread = new System.Threading.Thread(() => work()); thread.Start(); thread.Join(); } })
                try { new Clasp(runs).On(null, h.Held, h.Holder, h.Bone, h.At, 1, true, null, h.Frame, out _); } catch (InvalidOperationException e) { Check(e.InnerException != null, "with the error itself"); told++; }
            Check(told == 2, "told " + told + " times of 2");
        }

        static void ClaspLetsGo()
        {
            var h = new Holding(InTrunk(1.4f, 0), 0.8f, 180, true, false).For(1); h.WithRight = false; h.For(1.5f); var free = new Holding(InTrunk(1.4f, 0), 0.8f, 180, false, false).For(2.5f); Check(h.Right.Is == null, "it is off");
            for (var b = Bones.RightCollar; b < Bones.Count; b++) Check(Q4.Apart(h.Holder.Pose.Turn[b], free.Holder.Pose.Turn[b]) < 1, Bones.Names[b] + " is as before");
        }
    }
}
