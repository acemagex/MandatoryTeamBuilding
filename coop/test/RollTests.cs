// Offline tests of how a body goes along with a roll. On the plain suit of HoleTests.cs.
using System;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("rolls")]
        static void RollsGroup()
        {
            Test("the arm on the side that the head goes to floats up, the other one comes in front, and the chest leans in", RollLeans);
            Test("he starts it himself: chest and hips lean in further at first, and the arms sweep the other way", RollStarts);
            Test("while it lasts the arms drift, slowly, and when it is over he settles in about two seconds", RollDrifts);
            Test("with a tool that shoulder comes forward, whichever way he rolls, and to the left the arm goes out with the trunk", RollTool);
            Test("the pack goes down the back while he leans, and comes back", RollSlides);
            Test("to the left it is the mirror image", RollMirror);
            Test("when the roll ends the body swings back and is as the clip has it", RollEnds);
            Test("nothing jumps, not even when he rolls back at once", RollSmooth);
            Test("it looks the same at 30 and at 144 frames a second", RollFrames);
            Test("no arm goes deeper into the suit than it was", RollClear);
            Test("an arm keeps out of the legs as they are shown, not as the clip has them", RollSees);
            Test("hands that a clip needs stay where it has them, against the chest", RollKeeps);
        }

        // Hanging arms a little away from the body and a little bent, as in the idle.
        static BodyPose Rests()
        {
            var j = new Joints(Person()); j.Set(Hanging()); foreach (var right in new[] { true, false }) { var s = right ? 1 : -1; var first = right ? Bones.RightShoulder : Bones.LeftShoulder; j.Reach(first, j.At(first) + new P3(0.1f * s, -0.4f, 0.22f), new P3(0.5f * s, -0.4f, -0.8f)); } return j.Pose;
        }
        static Joints Rolling(Rolls rolls, Push push, float seconds, float frame = 1 / 60f, Girth girth = null, Joints shown = null, bool tool = false) { var pose = new BodyPose(); for (var i = (int)Math.Round(seconds / frame); i > 0; i--) { pose.Copy(Rests()); rolls.Step(frame, push, pose, girth, shown, tool); } var j = new Joints(Person()); j.Set(pose); return j; }

        static void RollLeans()
        {
            var calm = new Joints(Person()); calm.Set(Rests()); var j = Rolling(new Rolls(Person()), Push.RollRight, 2); P3 right = j.At(Bones.RightHand) - calm.At(Bones.RightHand), left = j.At(Bones.LeftHand) - calm.At(Bones.LeftHand);
            Check(right.X > 0.08f, "the right hand goes out by " + right); Check(left.X > -0.02f && left.Z > 0.03f, "the left one comes in front by " + left); Check((j.Turned(Bones.Spine3) * P3.Up).X > 0.08f, "the chest leans to " + j.Turned(Bones.Spine3) * P3.Up);
            Check(j.At(Bones.RightFoot).X > calm.At(Bones.RightFoot).X + 0.05f && j.At(Bones.LeftFoot).X > calm.At(Bones.LeftFoot).X + 0.05f, "the boots stay behind");
        }

        static void RollStarts()
        {
            var calm = new Joints(Person()); calm.Set(Rests()); float Leans(Joints j, int bone) => (j.Turned(bone) * P3.Up).X - (calm.Turned(bone) * P3.Up).X; float Out(Joints j) => j.At(Bones.RightElbow).X - j.At(Bones.RightShoulder).X - (calm.At(Bones.RightElbow).X - calm.At(Bones.RightShoulder).X);
            Joints first = Rolling(new Rolls(Person()), Push.RollRight, 1.2f), later = Rolling(new Rolls(Person()), Push.RollRight, 4);
            foreach (var bone in new[] { Bones.Spine3, Bones.Pelvis }) Check(Leans(later, bone) > 0.04f && Leans(first, bone) > Leans(later, bone) * 1.1f, Bones.Names[bone] + " leans in by " + Leans(first, bone) + " at first and by " + Leans(later, bone) + " later"); Check(Out(first) > Out(later) * 1.1f, "the arm sweeps out by " + Out(first) + " m at first, and is at " + Out(later) + " later");
        }

        static void RollDrifts()
        {
            var rolls = new Rolls(Person()); P3[] At(Joints j) => new[] { Bones.RightHand, Bones.LeftHand }.Select(h => j.Turned(Bones.Spine3).Back * (j.At(h) - j.At(Bones.Spine3))).ToArray(); var calm = new Joints(Person()); calm.Set(Rests()); P3[] was = At(Rolling(rolls, Push.RollRight, 1.5f)), rests = At(calm); var gone = new float[2]; var fastest = 0f;
            for (var i = 0; i < 180; i++) { var now = At(Rolling(rolls, Push.RollRight, 1 / 60f)); for (var h = 0; h < 2; h++) { var by = (now[h] - was[h]).Length; gone[h] += by; fastest = Math.Max(fastest, by * 60); } was = now; }
            Check(gone.All(g => g > 0.05f) && fastest < 0.25f, "in 3 s the right hand goes " + gone[0] + " m and the left one " + gone[1] + ", at most " + fastest + " m/s");
            var at = At(Rolling(rolls, Push.None, 1.3f)); var still = At(Rolling(rolls, Push.None, 0.2f)); Check((at[0] - still[0]).Length > 0.002f, "after 1.3 s it still moves"); at = At(Rolling(rolls, Push.None, 1.5f)); for (var h = 0; h < 2; h++) Check((at[h] - rests[h]).Length < 0.03f, "3 s after it a hand is still " + (at[h] - rests[h]).Length + " m from where it rests");
        }

        static void RollTool()
        {
            Rolls left = new Rolls(Person()), right = new Rolls(Person()); Rolling(left, Push.RollLeft, 1, tool: true); Rolling(right, Push.RollRight, 1, tool: true); Check(left.ToolOut > 10 && right.ToolOut == 0, "the arm goes out by " + left.ToolOut + " and " + right.ToolOut + " degrees");
            // To the left it is forward anyway, as the chest turns that way.
            foreach (var push in new[] { Push.RollLeft, Push.RollRight })
            {
                float Ahead(bool tool) { var j = Rolling(new Rolls(Person()), push, 2, tool: tool); return (j.Turned(Bones.Pelvis).Back * (j.At(Bones.RightShoulder) - j.At(Bones.LeftShoulder))).Z; } Check(Ahead(true) > 0.02f && (push == Push.RollLeft || Ahead(true) > Ahead(false) + 0.03f), push + ": that shoulder is " + Ahead(true) + " m ahead of the other one, and " + Ahead(false) + " without a tool");
            }
        }

        static void RollSlides()
        {
            foreach (var push in new[] { Push.RollLeft, Push.RollRight })
            {
                var rolls = new Rolls(Person()); float was = 0, most = 0, fastest = 0; Check(rolls.Slides == 0, "it hangs where it belongs"); for (var i = 0; i < 600; i++) { Rolling(rolls, i < 240 ? push : Push.None, 1 / 60f); most = Math.Max(most, rolls.Slides); fastest = Math.Max(fastest, Math.Abs(rolls.Slides - was)); was = rolls.Slides; }
                Check(most > 0.03f && most < 0.04f && fastest < 0.004f && was < 0.001f, push + ": by " + most + " m at most, " + fastest + " in one frame, and " + was + " at the end");
            }
        }

        // Somebody who changes the tool or chokes while they roll: the chest leans as always, and the arms go along with it.
        static void RollKeeps()
        {
            var calm = new Joints(Person()); calm.Set(Rests()); P3 On(Joints j, int hand) => j.Turned(Bones.Spine3).Back * (j.At(hand) - j.At(Bones.Spine3)); float Off(Joints j) => Math.Max((On(j, Bones.RightHand) - On(calm, Bones.RightHand)).Length, (On(j, Bones.LeftHand) - On(calm, Bones.LeftHand)).Length);
            foreach (var girth in new[] { null, PlainGirth() }) foreach (var push in new[] { Push.RollLeft, Push.RollRight })
            {
                Joints Keeps(float kept) { var rolls = new Rolls(Person()); var pose = new BodyPose(); for (var i = 0; i < 120; i++) { pose.Copy(Rests()); rolls.Step(1 / 60f, push, pose, girth, kept: kept); } var j = new Joints(Person()); j.Set(pose); return j; }
                Joints free = Keeps(0), half = Keeps(0.5f), all = Keeps(1); Check(Off(free) > 0.08f && Off(half) < Off(free) - 0.02f, push + ": the hands go " + Off(free) + " m, and " + Off(half) + " when a clip has half of them"); Check(Off(all) < 0.001f, push + ": they stay where the clip has them, and not " + Off(all) + " m away");
                Check(Math.Abs((all.Turned(Bones.Spine3) * P3.Up).X) > 0.08f, push + ": the chest leans in all the same");
            }
        }

        static void RollMirror()
        {
            Joints right = Rolling(new Rolls(Person()), Push.RollRight, 1), left = Rolling(new Rolls(Person()), Push.RollLeft, 1), calm = new Joints(Person()); calm.Set(Rests());   // from where each hangs at rest: there the two legs aren't alike
            foreach (var b in new[] { Bones.RightElbow, Bones.RightHand, Bones.RightKnee, Bones.RightFoot }) { var other = b < Bones.LeftShoulder ? b - 4 : b - Bones.RightShoulder + Bones.LeftShoulder; P3 a = right.At(b) - calm.At(b), c = left.At(other) - calm.At(other); Close(new P3(-a.X, a.Y, a.Z), c, 0.03, Bones.Names[b]); }
        }

        static void RollEnds()
        {
            var calm = new Joints(Person()); calm.Set(Rests()); var rolls = new Rolls(Person()); Rolling(rolls, Push.RollLeft, 3); var back = false;
            for (var i = 0; i < 90; i++) back |= Rolling(rolls, Push.None, 1 / 60f).At(Bones.LeftHand).X > calm.At(Bones.LeftHand).X + 0.004f; Check(back, "the arm swings back past where it was"); Rolling(rolls, Push.None, 6); Check(!rolls.On, "7.5 s later it is over");
            var j = Rolling(rolls, Push.None, 0.1f); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(j.Turned(b), calm.Turned(b)) < 0.01f, Bones.Names[b] + " is as the clip has it");
        }

        static void RollSmooth()
        {
            foreach (var girth in new[] { null, PlainGirth() })
            {
                var rolls = new Rolls(Person()); var was = Rolling(rolls, Push.None, 1 / 60f, girth: girth); var most = 0f; var say = "";
                for (var i = 0; i < 600; i++) { var j = Rolling(rolls, i < 100 ? Push.RollLeft : i < 200 ? Push.RollRight : i < 215 ? Push.None : i < 400 ? Push.RollLeft : Push.None, 1 / 60f, girth: girth); for (var b = 0; b < Bones.Count; b++) { var by = Q4.Apart(was.Pose.Turn[b], j.Pose.Turn[b]); if (by > most) { most = by; say = Bones.Names[b] + " turns by " + by + " degrees in frame " + i + (girth == null ? "" : ", with the suit"); } } was = j; }
                Check(most < 6, say);
            }
        }

        static void RollFrames()
        {
            Joints slow = Rolling(new Rolls(Person()), Push.RollRight, 1.5f, 1 / 30f), fast = Rolling(new Rolls(Person()), Push.RollRight, 1.5f, 1 / 144f); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(slow.Turned(b), fast.Turned(b)) < 1.5f, Bones.Names[b] + " is " + Q4.Apart(slow.Turned(b), fast.Turned(b)) + " degrees apart");
        }

        static void RollClear()
        {
            float Most(Joints j) => new[] { Bones.RightShoulder, Bones.LeftShoulder }.Max(first => Girth.Shares.Max(s => new[] { Bones.Pelvis, Bones.LeftHip, Bones.RightHip }.Max(part => PlainGirth().Depth(j, part, P3.Mix(j.At(first + 1), j.At(first + 2), s)))));
            var calm = new Joints(Person()); calm.Set(Rests()); var was = Most(calm);
            foreach (var push in new[] { Push.RollLeft, Push.RollRight }) { var rolls = new Rolls(Person()); for (var i = 0; i < 180; i++) { var deep = Most(Rolling(rolls, push, 1 / 60f, girth: PlainGirth())); Check(deep <= Math.Max(was, -0.02f) + 0.01f, push + ", frame " + i + ": " + deep + " m in the suit, and " + was + " without it"); } }
        }

        // Hips and legs swing after the clip has been read. So the thighs here are raised in the shown body only, and an arm that looks at the clip's lies in them.
        static void RollSees()
        {
            float worst = 0, then = 0; var where = "";
            // The forearm in its sleeve and the palm in its glove, not only the line in their middle.
            float In(Joints shown, P3 at, float thick) => thick + Math.Max(PlainGirth().Depth(shown, Bones.LeftHip, at), PlainGirth().Depth(shown, Bones.RightHip, at));
            float Deep(Joints shown, Joints j) => new[] { Bones.RightShoulder, Bones.LeftShoulder }.Max(first => Math.Max(In(shown, j.At(first + 2) + j.Turned(first + 2) * P3.Right * (first == Bones.RightShoulder ? 0.09f : -0.09f), 0.035f), Enumerable.Range(0, Girth.Shares.Length).Max(i => In(shown, P3.Mix(j.At(first + 1), j.At(first + 2), Girth.Shares[i]), PlainGirth().Sleeve[i]))));
            foreach (var push in new[] { Push.RollLeft, Push.RollRight }) foreach (var lasts in new[] { 1.2f, 2.5f, 4 }) for (var up = 60; up <= 110; up += 10) for (var apart = 0; apart <= 30; apart += 15)
            {
                var blind = Rolling(new Rolls(Person()), push, lasts, girth: PlainGirth()); var shown = new Joints(Person()); shown.Set(blind.Pose); foreach (var side in new[] { 1, -1 }) shown.Turn(side > 0 ? Bones.RightHip : Bones.LeftHip, Q4.About(P3.Ahead, side * apart) * Q4.About(P3.Right, -up));
                float was = Deep(shown, blind), now = Deep(shown, Rolling(new Rolls(Person()), push, lasts, girth: PlainGirth(), shown: shown)); var here = push + " for " + lasts + " s, thighs raised by " + up + " and apart by " + apart + " degrees"; if (was > worst) { worst = was; then = now; where = here; }
                Check(now <= Math.Max(was, 0) + 0.015f, here + ": " + now + " m deep, and " + was + " when it looks at the clip's legs");
            }
            Check(worst > 0.02f && then < worst - 0.01f, where + ": " + then + " m deep, and " + worst + " when it looks at the clip's legs");
        }
    }
}
