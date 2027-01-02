// Offline tests of what starts, changes and ends the hand on a wound, as PlayerBody uses it: the wounds' news, the kit, the kiosk, a tool, a part in the hand. How the hand lies: HoleTests.cs and StumpHoldTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("wounded")]
        static void WoundedGroup()
        {
            Test("the body bends at once, and the hand comes when another thread has found its place", WoundedBeside);
            Test("the first search, made beforehand, works", () => { var before = WoundHold.Slowest; WoundHold.Prepare(PlainGirth(), Person(), new SixPoses()); Check(WoundHold.Slowest == before, "and isn't counted"); });
            Test("he holds the last stump that is open, until a kit has closed it", WoundedUntilClosed);
            Test("with a new limb from the kiosk he lets go, or holds the stump that is left", WoundedHealed);
            Test("a figure that is new holds an old stump without a jolt, and an old hole is forgotten", WoundedAnew);
            Test("the right hand comes to a stump when its tool is put away, and not while one is only changed", WoundedTool);
            Test("a hand that holds a part keeps it, and comes to the wound after that", WoundedGrip);
            Test("whoever chokes keeps a hand on the stump", WoundedChokes);
            Test("nothing jumps from one of these to the next", WoundedSmooth);
            Test("without the poses or the map of the suit nothing moves", WoundedWithout);
        }

        sealed class Hurting
        {
            public readonly BodyFeel Feel = new BodyFeel(); public readonly BodyMotion Motion = new BodyMotion(Person()); public readonly BodyPose Pose = new BodyPose(); public readonly WoundHold Hurts; public Stumps Stumps = new Stumps(); public bool Tool; public Grip Left; public float ClipHands; int mNumber;
            public Hurting(Action<Action> runs = null, IBodyMove stomach = null) { Hurts = new WoundHold(Person(), new SixPoses(), PlainGirth(), runs, null, stomach); Step(); }
            public Hurting Step(float seconds = 1 / 60f)
            {
                Pose.Copy(Hanging()); Hurts.Step(Feel, seconds, false, Q4.None, Tool, Stumps, Motion, Pose, ClipHands); var now = new BodyInput { Seconds = seconds, Eyes = new P3(0, 1.7f, 0), View = Q4.None, Tool = Tool, LeftHand = Left, ClipHands = ClipHands };
                Hurts.Into(ref now); Motion.Step(Feel, now, Pose); return this;
            }
            public Hurting For(float seconds) { for (var i = (int)Math.Round(seconds * 60); i > 0; i--) Step(); return this; }
            public Hurting Lose(Stump on, bool again = false) { Stumps.Lose(on.Bone, on.At, on.Normal, ++mNumber); if (!again) Hurts.Lost(mNumber); return this; }
            public Hurting Hit(Blow blow) { Hurts.Hole(blow.Bone, blow.At, blow.Way); return this; }

            // How far the hand is from the place that was found for it. Endless: none was, or it is on its way back.
            public float Off(bool right) { var p = Hurts.Flinch.Hand(right); if (p == null || p.Lets) return float.PositiveInfinity; var j = Motion.Joints; return (j.At(right ? Bones.RightHand : Bones.LeftHand) - j.At(p.Bone) - j.Turned(p.Bone) * p.At).Length; }
            public float Bent => Q4.Apart(Motion.Joints.Turned(Bones.Spine3), Q4.None);
        }

        static Stump LeftArmOff => Cut(Bones.LeftElbow, 0.12f, 10, 0, true);
        static Stump RightLegOff => Cut(Bones.RightHip, 0.25f, 10, 0, false);
        static Stump LeftLegOff => Cut(Bones.LeftKnee, 0.15f, 0, 0, false);

        static void WoundedBeside()
        {
            var waits = new List<Action>(); var w = new Hurting(waits.Add); var calm = w.Bent; w.Hit(InTrunk(1.12f, 0)).For(0.7f); Check(waits.Count == 1 && w.Hurts.Flinch.On && w.Bent > calm + 10 && float.IsInfinity(w.Off(false)), "he bends, by " + (w.Bent - calm) + ", and no hand comes yet");
            var other = new Thread(() => waits[0]()); other.Start(); other.Join(); w.For(1.3f); Check(Math.Min(w.Off(false), w.Off(true)) < 0.02f, "then it does: " + w.Off(true) + " and " + w.Off(false));
            // A second hole while the first search still runs: what that finds is for nobody.
            w = new Hurting(waits.Add); w.Hit(InTrunk(1.12f, 0)).For(0.2f); w.Hit(InLimb(Bones.LeftHip, 0.4f, P3.Ahead)).For(0.2f); Check(waits.Count == 3, "both are looked for: " + waits.Count); waits[2](); waits[1](); w.For(1.3f); Check(w.Hurts.Flinch.Hand(false)?.Bone == Bones.LeftHip && w.Hurts.Flinch.Hand(true) == null, "the hand is on the leg, which was hit last");
            var far = new Hurting(); far.Hit(In(Bones.Head, Person().SkinAt[Bones.Head], P3.Ahead)).For(0.5f); Check(!far.Hurts.Flinch.On && far.Hurts.Searches == 0, "a hole in the head");
        }

        static void WoundedUntilClosed()
        {
            var w = new Hurting().Lose(LeftArmOff).For(2); Check(w.Off(true) < 0.02f, "the right hand holds the left arm: " + w.Off(true)); w.Lose(RightLegOff).For(2.5f); Check(w.Off(false) == float.PositiveInfinity && w.Hurts.Flinch.Holds, "the hand for a leg is the left one, and that is gone");
            w = new Hurting().Lose(LeftLegOff).For(2).Lose(RightLegOff).For(2.5f); Check(w.Off(false) < 0.02f && w.Hurts.Searches == 2, "the later one: " + w.Off(false)); w.Stumps.Patch(1); w.For(1); Check(w.Off(false) < 0.02f && w.Hurts.Searches == 2, "a kit for the first one changes nothing"); w.For(30); Check(w.Off(false) < 0.02f, "half a minute later");
            w.Stumps.Patch(2); w.For(0.1f); Check(!w.Hurts.Flinch.Holds, "closed"); w.For(7); Check(!w.Hurts.Flinch.On && w.Hurts.Searches == 2, "and it is over");
        }

        static void WoundedHealed()
        {
            var w = new Hurting().Lose(LeftLegOff).For(1).Lose(RightLegOff).For(3); var bent = w.Bent; w.Stumps = new Stumps(); w.For(0.1f); Check(!w.Hurts.Flinch.Holds && w.Hurts.Flinch.On && w.Bent > bent * 0.7f, "both legs are back: he lets go, and opens little by little"); w.For(7); Check(!w.Hurts.Flinch.On, "and stands as before");
            w = new Hurting().Lose(RightLegOff).For(2); w.Stumps = new Stumps(); w.Hurts.End(); w.Step(); Check(!w.Hurts.Flinch.On, "in another life nothing of it is left");
            // The right one alone is back, and the left stump is said again in the same frame, with the number that it had.
            bent = new Hurting().Lose(LeftLegOff).For(4).Bent; w = new Hurting().Lose(LeftLegOff).For(1).Lose(RightLegOff).For(5); bent = Math.Min(bent, w.Bent); w.Stumps = new Stumps(); var left = LeftLegOff; w.Stumps.Lose(left.Bone, left.At, left.Normal, 1); var least = w.Bent; for (var i = 0; i < 120; i++) { w.Step(); least = Math.Min(least, w.Bent); Check(w.Hurts.Flinch.Holds && w.Hurts.Flinch.Bows == 0, "he holds on, and nothing jolts him"); }
            Check(least > bent * 0.7f, "he goes over to the left one without opening up: " + least + " degrees at the least, and " + bent + " for the one or the other"); Check(w.Off(false) < 0.02f, "and holds it: " + w.Off(false));
        }

        static void WoundedAnew()
        {
            var w = new Hurting().Lose(LeftArmOff, true); var most = 0f; var was = w.Motion.Joints.Turned(Bones.Spine2); for (var i = 0; i < 120; i++) { w.Step(); var now = w.Motion.Joints.Turned(Bones.Spine2); most = Math.Max(most, Q4.Apart(was, now)); was = now; Check(w.Hurts.Flinch.Bows == 0, "the head hangs"); }
            Check(w.Off(true) < 0.02f && most < 3, "he holds it, and turned by " + most + " degrees in a frame at the most"); var number = w.Hurts.Flinch.Number; w.Hurts.Anew(); w.Motion.Reset(); w.For(1.2f); Check(w.Off(true) < 0.02f && w.Hurts.Flinch.Number == number, "out of sight for a while, he still does: " + w.Off(true));
            w = new Hurting().Hit(InTrunk(1.12f, 0)); w.Hurts.Anew(); w.For(0.5f); Check(!w.Hurts.Flinch.On, "a hole from before"); w.Hit(InTrunk(1.12f, 0)).Step(5).For(0.5f); Check(!w.Hurts.Flinch.On, "or from a time in which nobody saw him"); w.Hit(InTrunk(1.12f, 0)).For(1); w.Hurts.Anew(); w.For(0.1f); Check(!w.Hurts.Flinch.On, "and one that he was bent over");
        }

        static void WoundedTool()
        {
            var w = new Hurting { Tool = true }.For(1).Lose(LeftArmOff).For(2); Check(w.Off(true) == float.PositiveInfinity && w.Hurts.Searches == 1, "no hand while it holds a tool"); w.Tool = false; w.For(0.3f); w.Tool = true; w.For(1); Check(w.Hurts.Searches == 1, "the tool is only changed");
            w.Tool = false; w.For(2.5f); Check(w.Hurts.Searches == 2 && w.Off(true) < 0.02f, "put away, the hand comes: " + w.Off(true)); w.Tool = true; w.For(1.5f); Close(w.Motion.Joints.At(Bones.RightHand) - w.Motion.Joints.At(Bones.RightShoulder), BodyMotion.ToolHand, 0.01, "with a tool again it points"); Check(w.Off(true) == float.PositiveInfinity, "and nothing waits for it");
            w = new Hurting().Lose(RightLegOff).For(2); w.Tool = true; w.For(2); Check(w.Hurts.Searches == 1 && w.Off(false) < 0.02f, "a leg is the left hand's, and the tool changes nothing: " + w.Off(false));
        }

        static void WoundedGrip()
        {
            foreach (var hole in new[] { false, true })
            {
                var w = new Hurting { Left = new Grip { On = true, Number = 5, At = new P3(-0.2f, 1.35f, 0.4f) } }.For(1); if (hole) w.Hit(InTrunk(1.12f, 0)); else w.Lose(RightLegOff); w.For(2); Close(w.Motion.At(Bones.LeftHand), w.Left.At, 0.01, "it keeps the part");
                w.Left = new Grip(); w.For(1.6f); Check(w.Off(false) < 0.02f, "and then it comes to the " + (hole ? "hole: " : "stump: ") + w.Off(false));
            }
        }

        static void WoundedChokes()
        {
            var w = new Hurting().Lose(RightLegOff).For(2); w.ClipHands = 1; w.For(1); Check(w.Off(false) < 0.02f, "the left hand stays at the leg: " + w.Off(false)); var now = new BodyInput { ClipHands = 1 }; w.Hurts.Into(ref now); Check(now.ClipHands == 1 && now.LeftFree == 1, "and the right one is the clip's");
            w.Stumps.Patch(1); for (var i = 0; i < 120; i++) { var before = w.Motion.Joints.At(Bones.LeftHand); w.Step(); Check((w.Motion.Joints.At(Bones.LeftHand) - before).Length < 0.06f, "closed, it goes to the neck without a jump"); } now = new BodyInput { ClipHands = 1 }; w.Hurts.Into(ref now); Check(now.LeftFree == 0, "and both are the clip's again");
            w = new Hurting { ClipHands = 1 }.For(1).Lose(LeftArmOff).For(2.5f); Check(w.Off(true) < 0.02f, "with an arm off, the other hand holds that: " + w.Off(true));
        }

        static void WoundedSmooth()
        {
            // The animation page's limit, as for the holes. What hangs on a cut has no skin any more, so it may turn as it likes.
            var w = new Hurting { Tool = true }.For(1); var was = (Q4[])w.Motion.Pose.Turn.Clone(); var most = 0f; var say = ""; var frame = 0;
            void Go(float seconds, string what, params int[] gone)
            {
                for (var i = (int)(seconds * 60); i > 0; i--, frame++)
                {
                    w.Step(); for (var b = 0; b < Bones.Count; b++) { var by = Q4.Apart(was[b], w.Motion.Pose.Turn[b]); was[b] = w.Motion.Pose.Turn[b]; if (by <= most || gone.Any(g => Bones.Limb(b) == Bones.Limb(g) && b >= g)) continue; most = by; say = Bones.Names[b] + " turns by " + by.ToString("F1") + " degrees in one frame, " + what + ", in frame " + frame; }
                }
            }
            Stump arm = LeftArmOff, leg = RightLegOff; w.Lose(arm); Go(2.2f, "an arm is off", arm.Bone); w.Tool = false; Go(3, "the tool is away", arm.Bone); w.Tool = true; Go(2, "the tool is back", arm.Bone); w.Tool = false; Go(1.1f, "away again", arm.Bone); w.Lose(leg); Go(3, "a leg is off, too", arm.Bone, leg.Bone);
            w.Stumps = new Stumps(); w.Stumps.Lose(arm.Bone, arm.At, arm.Normal, 1); Go(3, "the leg is back", arm.Bone, leg.Bone); w.Stumps.Patch(1); Go(1.5f, "closed", arm.Bone, leg.Bone); w.Hit(InTrunk(1.12f, 40)); Go(9, "a hole", arm.Bone); Check(most < 16, say); Check(!w.Hurts.Flinch.On, "and all of it ends");
        }

        static void WoundedWithout()
        {
            foreach (var w in new[] { new WoundHold(Person(), null, PlainGirth()), new WoundHold(Person(), new SixPoses(), null) })
            {
                Check(!w.Can, "it can't"); var s = new Stumps(); var on = RightLegOff; s.Lose(on.Bone, on.At, on.Normal, 1); w.Lost(1); w.Hole(Bones.Spine1, new P3(0, 0, 0.1f), -P3.Ahead); var pose = Hanging(); w.Step(new BodyFeel(), 1 / 60f, false, Q4.None, false, s, new BodyMotion(Person()), pose); var now = new BodyInput { ClipHands = 0.5f }; w.Into(ref now);
                Check(!w.Flinch.On && now.RightPress == null && now.LeftPress == null && now.ClipHands == 0.5f && w.Searches == 0, "nothing"); var calm = Hanging(); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(pose.Turn[b], calm.Turn[b]) < 0.01f, Bones.Names[b] + " moves");
            }
        }
    }
}
