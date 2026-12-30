// Offline tests of how a living player holds what is left of a limb: the hand gets there wherever the cut is, and stays until somebody has closed it. On the plain suit of HoleTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("stumps")]
        static void StumpsGroup()
        {
            Test("beyond a cut there is no suit, and before it everything is as it was", GirthCut);
            Test("the last limb that came off is the one he holds, until it is closed", StumpLast);
            Test("a hand comes to the stump, wherever the cut is, and stays out of the suit", StumpEverywhere);
            Test("the chest turns to a leg that the hand from the other side holds, and only then", StumpTurns);
            Test("he holds it for as long as it takes, and lets go when it is closed", StumpLasts);
            Test("nothing jumps: not as it comes off, not while he holds it, and not when another limb follows", StumpSmooth);
            Test("a hole meanwhile jolts him, and the hand stays", StumpAndHole);
            Test("with a tool in that hand, or without the hand, the body still bends over it", StumpNoHand);
        }

        // All along each limb, straight and slanted.
        static IEnumerable<Stump> Cuts()
        {
            foreach (var slant in new[] { 0f, 25f })
            {
                foreach (var left in new[] { false, true }) { var arm = left ? Bones.LeftShoulder : Bones.RightShoulder; foreach (var along in new[] { 0.07f, 0.1f, 0.18f, 0.27f }) yield return Cut(arm, along, slant, 60, left); foreach (var along in new[] { 0.05f, 0.12f, 0.2f }) yield return Cut(arm + 1, along, slant, 60, left); }
                foreach (var hip in new[] { Bones.LeftHip, Bones.RightHip }) { foreach (var along in new[] { 0.13f, 0.22f, 0.34f }) yield return Cut(hip, along, slant, 60, false); foreach (var along in new[] { 0.08f, 0.2f, 0.32f }) yield return Cut(hip + 1, along, slant, 60, false); }
            }
        }
        static string Where(Stump on) => Bones.Names[on.Bone] + ", " + (on.At.Length * 100).ToString("F0") + " cm along it";

        // The hand is where it was found, seen from the limb.
        static float Astray(Reacting h, Stump on)
        {
            var p = h.Held.Hands[on.Right ? 0 : 1]; var j = h.Motion.Joints; return (j.At(on.Right ? Bones.RightHand : Bones.LeftHand) - j.At(p.Bone) - j.Turned(p.Bone) * p.At).Length;
        }

        static void GirthCut()
        {
            var body = Person(); var j = new Joints(body); j.Set(body.Standing); j.Turn(Bones.RightKnee, Q4.About(P3.Right, 50)); var on = Cut(Bones.RightHip, 0.2f, 0, 0, false); Girth whole = PlainGirth(), rest = whole.Without(on); P3 hip = j.At(Bones.RightHip), way = (j.At(Bones.RightKnee) - hip).Unit;
            Near(rest.Depth(j, Bones.RightHip, hip + way * 0.1f), whole.Depth(j, Bones.RightHip, hip + way * 0.1f), 0.001f, "10 cm before it"); Near(rest.Depth(j, Bones.RightHip, hip + way * 0.17f), 0.03f, 0.002f, "3 cm before it"); Near(rest.Depth(j, Bones.RightHip, hip + way * 0.25f), -0.05f, 0.002f, "5 cm beyond it");
            var shin = P3.Mix(j.At(Bones.RightKnee), j.At(Bones.RightFoot), 0.5f); Check(whole.Depth(j, Bones.RightKnee, shin) > 0.05f && rest.Depth(j, Bones.RightKnee, shin) <= -1, "the shin is gone, too"); var other = P3.Mix(j.At(Bones.LeftKnee), j.At(Bones.LeftFoot), 0.5f); Near(rest.Depth(j, Bones.LeftKnee, other), whole.Depth(j, Bones.LeftKnee, other), 0.0001f, "the other leg");
            var both = rest.Without(Cut(Bones.LeftHip, 0.2f, 0, 0, false)); Check(both.Depth(j, Bones.LeftKnee, other) <= -1 && both.Depth(j, Bones.RightKnee, shin) <= -1, "both legs");
        }

        static void StumpLast()
        {
            var s = new Stumps(); P3 at = new P3(0.1f, 0, 0), way = P3.Right; Check(s.Last.Bone == 0, "whole"); s.Lose(Bones.LeftElbow, at, way, 3); Check(s.Last.Bone == Bones.LeftElbow && s.Last.Right, "the right hand for the left arm"); s.Lose(Bones.RightKnee, at, way, 5); Check(s.Last.Bone == Bones.RightKnee && !s.Last.Right, "the later one");
            s.Lose(Bones.LeftHip, at, way, 4); Check(s.Last.Bone == Bones.RightKnee, "news that comes late doesn't take over"); s.Patch(4); Check(s.Last.Bone == Bones.RightKnee, "it is still open"); s.Patch(5); Check(s.Last.Bone == 0, "all are closed");
        }

        static void StumpEverywhere()
        {
            var said = new List<string>();
            foreach (var on in Cuts())
            {
                var h = new Reacting().Lose(on); var p = h.Held.Hands[on.Right ? 0 : 1]; if (p == null) { said.Add("no hand comes: " + Where(on)); continue; } if (p.Deep > 0.025f) said.Add("it sinks in by " + p.Deep + ": " + Where(on));
                h.For(1.8f); var most = 0f; for (var i = 0; i < 900; i++) { h.Step(); most = Math.Max(most, Astray(h, on)); } if (most > 0.02f) said.Add("the hand is " + most + " m off its place: " + Where(on));
                var j = h.Motion.Joints; var wrist = on.Right ? Bones.RightHand : Bones.LeftHand; var palm = j.At(wrist) + j.Turned(wrist) * new P3(on.Right ? 0.085f : -0.085f, -0.036f, 0); var far = (palm - j.At(on.Bone) - j.Turned(on.Bone) * on.At).Length; if (p.Bone != on.Bone && p.Bone != on.Bone - 1) { far = (palm - j.At(on.Bone)).Length; if (far > 0.25f) said.Add("the palm is " + far + " m from the hip: " + Where(on)); }
                else if (p.Bone != on.Bone) { far = (palm - j.At(on.Bone)).Length; if (far > 0.22f) said.Add("the palm is " + far + " m from the joint: " + Where(on)); }
                else if (far > (h.Held.OnEnd ? 0.045f : 0.13f)) said.Add("the palm is " + far + " m from the end: " + Where(on));
            }
            Check(said.Count == 0, said.Count + " things: " + string.Join("; ", said));
        }

        static void StumpTurns()
        {
            float Aside(int hip) { var h = new Reacting().Lose(Cut(hip, 0.22f, 0, 0, false)); h.For(2); return (h.Motion.Joints.Turned(Bones.Spine3) * P3.Ahead).X; }
            float to = Aside(Bones.RightHip), not = Aside(Bones.LeftHip); Check(to > 0.3f && Math.Abs(not) < 0.15f, "the left hand holds both: to the right leg " + to + ", to the left one " + not);
        }

        static void StumpLasts()
        {
            foreach (var on in new[] { Cut(Bones.RightElbow, 0.1f, 10, 0, false), Cut(Bones.LeftShoulder, 0.2f, 0, 0, true), Cut(Bones.RightHip, 0.25f, 10, 0, false), Cut(Bones.LeftKnee, 0.15f, 0, 0, false) })
            {
                var h = new Reacting().Lose(on); h.For(60); Check(h.Flinch.Holds && Astray(h, on) < 0.02f, "after a minute he still holds it: " + Where(on)); h.Flinch.Closed(); Check(!h.Flinch.Holds, "closed"); h.For(6.5f); Check(!h.Flinch.On, "6.5 s later it is over: " + Where(on));
                h.For(1); var calm = new Reacting(); calm.For(9); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(h.Motion.Pose.Turn[b], calm.Motion.Pose.Turn[b]) < 0.5f, Bones.Names[b] + " stays bent: " + Where(on));
            }
        }

        static void StumpSmooth()
        {
            // The animation page's limit, as for the holes. What hangs on a cut has no skin any more, so it may turn as it likes.
            var cuts = new[] { Cut(Bones.RightElbow, 0.1f, 10, 0, false), Cut(Bones.LeftKnee, 0.15f, 0, 0, false), Cut(Bones.LeftElbow, 0.15f, 0, 0, true), Cut(Bones.RightHip, 0.2f, 10, 0, false) };
            for (var one = 0; one < cuts.Length; one++) foreach (var next in new[] { 0, 1 })
            {
                Stump first = cuts[one], second = cuts[(one + 1) % cuts.Length]; var h = new Reacting().Lose(first); var was = (Q4[])h.Motion.Pose.Turn.Clone(); var most = 0f; var say = "";
                for (var i = 0; i < 1100; i++)
                {
                    if (next > 0 && i == 180) h.Lose(second, !(second.Right && first.Bone >= Bones.RightShoulder) && !(!second.Right && Bones.Limb(first.Bone) == 3)); if (i == 800) h.Flinch.Closed(); h.Step();
                    for (var b = 0; b < Bones.Count; b++)
                    {
                        var by = Q4.Apart(was[b], h.Motion.Pose.Turn[b]); was[b] = h.Motion.Pose.Turn[b]; var gone = new[] { first, next > 0 && i >= 180 ? second : first }.Any(s => Bones.Limb(b) == Bones.Limb(s.Bone) && b > s.Bone); if (gone || by <= most) continue;
                        most = by; say = Bones.Names[b] + " turns by " + by.ToString("F1") + " degrees in one frame, " + (i / 60f).ToString("F2") + " s after " + Where(first) + (next > 0 ? ", with " + Where(second) + " at 3 s" : "");
                    }
                }
                Check(most < (next > 0 ? 16 : 12.5f), say);
            }
        }

        static void StumpAndHole()
        {
            foreach (var on in new[] { Cut(Bones.RightElbow, 0.1f, 10, 0, false), Cut(Bones.LeftHip, 0.25f, 0, 0, false) })
            {
                Reacting with = new Reacting().Lose(on), without = new Reacting().Lose(on); with.For(4); without.For(4); var number = with.Flinch.Number; with.Hit(InTrunk(1.12f, 0)); Check(with.Flinch.Number == number && with.Flinch.Holds, "he still holds it"); var most = 0f; float late = 0;
                for (var i = 0; i < 90; i++) { with.Step(); without.Step(); var by = Q4.Apart(with.Motion.Joints.Turned(Bones.Spine2), without.Motion.Joints.Turned(Bones.Spine2)); most = Math.Max(most, by); if (i > 60) late = Math.Max(late, by); Check(Astray(with, on) < 0.02f, "the hand stays: " + Where(on)); }
                Check(most > 0.5f && late < 0.1f, "the body gives way for a moment: by " + most + ", and later by " + late);
            }
        }

        static void StumpNoHand()
        {
            foreach (var on in new[] { Cut(Bones.LeftElbow, 0.12f, 0, 0, true), Cut(Bones.RightHip, 0.25f, 0, 0, false) })
            {
                var h = new Reacting { Tool = on.Right, Exact = true }; var calm = h.Chest; h.Lose(on, on.Right).For(2); Check(h.Held.Hands[on.Right ? 0 : 1] == null && h.Flinch.Hand(on.Right) == null, "no hand comes: " + Where(on)); Check((h.Chest - calm).Z > 0.05f, "he bends over it: " + (h.Chest - calm));
            }
            var none = new Flinch(Person(), null); Check(!none.Lose(new BodyFeel(), Cut(Bones.LeftElbow, 0.12f, 0, 0, true)) && !none.Holds, "without the clip"); Check(!new Flinch(Person(), new SixPoses()).Lose(new BodyFeel(), new Stump()), "nothing is off");
        }
    }
}
