// Tests how a body moves by itself, without the game: joints, hips, legs, hands. On a made-up person with round measures.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("joints")]
        static void JointTests()
        {
            Test("the bones keep their numbers and hang together", BoneNumbers);
            Test("turns are added, shared and split", TurnMaths);
            Test("a pose puts every joint in its place", PosePlaces);
            Test("standing puts every bone where the skin was fitted", SkeletonFits);
            Test("a hand reaches a grip, or says how far it is off", HandReaches);
            Test("a row of bones shares a turn", RowShares);
            Test("a sleeve turns half as far as the hand", SleeveTurns);
            Test("a pose fades into another, also only above the hips", PoseFades);
        }

        [Group("hips")]
        static void HipTests()
        {
            Test("the hips stay while the view turns", HipsStay);
            Test("a view past the limit drags them along", HipsDragged);
            Test("they get back under the view, without swinging past it", HipsCatchUp);
            Test("a roll that runs out by itself ends with them under the view", HipsRollOut);
            Test("nothing of the body is in view while a tool is aimed", HipsBusy);
            Test("looking straight down doesn't spin them", HipsLookingDown);
            Test("slow and fast PCs work out the same hips", HipsAnyRate);
            Test("a limit that is turned down closes in on the hips", HipsLimitTurned);
            Test("air pulls the boots along, as far as the view allows", HipsPulled);
            Test("the numbers of a body come from the dials, and follow them", FeelFromDials);
        }

        [Group("moving")]
        static void MovingTests()
        {
            Test("the eyes stay where the game has them, and look where the player looks", EyesStay);
            Test("legs trail behind and come to rest", LegsTrail);
            Test("slow and fast PCs work out the same legs", LegsAnyRate);
            Test("a hand holds on while the body moves", HandHolds);
            Test("a hand goes over to another grip, and feet hold too", GripsChange);
            Test("a neck turns only so far", NeckLimit);
            Test("the body leans towards what is too far away, but not the own one", BodyLeans);
            Test("the chest doesn't swing round for what is behind or below", LeanRound);
            Test("a hand that has to turn half round goes one way", HandRound);
            Test("a tool is held where the player looks", ToolHeld);
            Test("a tool lies in the glove as in the stiff suit", ToolInGlove);
            Test("feet come up in front of a wall", FeetUp);
            Test("somebody who holds on is pulled from that hand", BodyPulled);
            Test("a pull doesn't jerk at the arm that holds on, whichever way it goes", ArmPulled);
            Test("a new life begins without a pull", BodyJumps);
            Test("braking looks like the push against the movement", BrakeAgainst);
            Test("legs don't trail twice", LegsOnce);
            Test("which stump is open, and which hand holds it", StumpWho);
            Test("a hand lies flat on a stump, wherever the cut was", StumpHeld);
            Test("a hand comes to a stump and leaves it without a jump", StumpComes);
            Test("no dial at either end takes a body apart", DialsAtTheirEnds);
        }

        // ---- Somebody 1.8 m tall

        static Skeleton sPerson;
        static Skeleton Person()
        {
            if (sPerson != null) return sPerson;
            var at = new P3[Bones.All];
            at[Bones.Pelvis] = new P3(0, 0.92f, 0); at[Bones.Spine1] = new P3(0, 1.08f, -0.04f); at[Bones.Spine2] = new P3(0, 1.3f, -0.06f); at[Bones.Spine3] = new P3(0, 1.48f, -0.05f);
            at[Bones.Neck1] = new P3(0, 1.56f, -0.05f); at[Bones.Neck2] = new P3(0, 1.64f, -0.04f); at[Bones.Head] = new P3(0, 1.71f, -0.03f);
            foreach (var right in new[] { false, true })
            {
                var side = right ? 1 : -1; int leg = right ? Bones.RightHip : Bones.LeftHip, collar = right ? Bones.RightCollar : Bones.LeftCollar;
                at[leg] = new P3(0.11f * side, 0.88f, 0); at[leg + 1] = new P3(0.15f * side, 0.45f, 0.04f); at[leg + 2] = new P3(0.17f * side, 0.1f, -0.05f); at[leg + 3] = new P3(0.18f * side, 0.03f, 0.08f);
                at[collar] = new P3(0.05f * side, 1.44f, 0); at[collar + 1] = new P3(0.2f * side, 1.47f, -0.05f); at[collar + 2] = new P3(0.52f * side, 1.46f, -0.08f); at[collar + 3] = new P3(0.74f * side, 1.47f, -0.05f);
                for (var k = 1; k <= Bones.Fingers; k++) at[collar + 3 + k] = at[collar + 3] + new P3((0.05f + (k - 1) % 3 * 0.03f) * side, 0, ((k - 1) / 3 - 2) * 0.02f);
                at[right ? Bones.RightTwist : Bones.LeftTwist] = P3.Mix(at[collar + 2], at[collar + 3], 0.5f);
            }
            var stands = new BodyPose(); stands.Turn[Bones.RightShoulder] = Q4.About(P3.Ahead, -70); stands.Turn[Bones.LeftShoulder] = Q4.About(P3.Ahead, 70);
            stands.Turn[Bones.RightHand] = Q4.About(P3.Ahead, -8); stands.Turn[Bones.LeftHand] = Q4.About(P3.Ahead, 8);
            return sPerson = new Skeleton(at, new P3(0, 1.72f, 0.05f), stands);
        }

        static void Close(P3 a, P3 b, double by, string what) { Check((a - b).Length <= by, what + ": " + a + " vs " + b); }

        static BodyPose Hanging() { var p = new BodyPose(); p.Copy(Person().Standing); Legs.Hang(new BodyFeel(), p); return p; }

        static BodyInput Looks(P3 eyes, Q4 view, float seconds = 1 / 60f) { return new BodyInput { Seconds = seconds, Eyes = eyes, View = view }; }

        // ---- Joints

        static void BoneNumbers()
        {
            Check(Bones.Of("rig_pelvis") == 0 && Bones.Of("rig_left_hip") == 1 && Bones.Of("rig_right_toe") == 8 && Bones.Of("rig_spine3") == 11 && Bones.Of("rig_left_hand") == 15, "the first ones"); Check(Bones.Worked(Bones.Of("rig_right_hand_index1")) == Bones.RightHand && Bones.Worked(Bones.LeftTwist) == Bones.LeftElbow && Bones.Worked(Bones.Head) == Bones.Head, "fingers count as the hand");
            Check(Bones.Of("rig_left_hand_index1") == 16 && Bones.Of("rig_left_hand_thumb0") == 28 && Bones.Of("rig_left_hand_thumb2") == 30 && Bones.Of("rig_head") == 33 && Bones.Of("rig_right_hand") == 37 && Bones.Of("rig_right_hand_thumb2") == 52, "fingers and the right side");
            foreach (var hand in new[] { "rig_left_hand", "rig_right_hand" }) { int root = Bones.Of(hand + "_thumb0"), whole = Bones.Of(hand); Check(Bones.Up[root] == whole && Bones.Up[Bones.Of(hand + "_thumb1")] == root && Bones.Up[Bones.Of(hand + "_thumb2")] == root + 1 && Bones.InGame(root) == whole && Bones.InGame(root + 1) == root + 1 && Bones.IsFinger(root), "a thumb has a root, which the game's has not"); }
            Check(Enumerable.Range(0, Bones.All).Count(b => Bones.InGame(b) != b) == 2 && Enumerable.Range(0, Bones.All).Count(Bones.IsFinger) == 30, "and all else is in the game's body");
            Check(Bones.Of("rig_left_lowerarm_twist") == 53 && Bones.Of("rig_right_lowerarm_twist") == 54 && Bones.Of("rig_tail") == -1, "the forearms' skin, and no such bone");
            Check(Bones.Names.All(n => n != null) && Bones.Names.Distinct().Count() == Bones.All, "every bone has a name of its own");
            for (var i = 1; i < Bones.All; i++) Check(Bones.Up[i] >= 0 && Bones.Up[i] < i, "each comes after the one it hangs on: " + Bones.Names[i]);
            Check(Bones.Up[Bones.Of("rig_right_hand_ring1")] == Bones.RightHand && Bones.Up[Bones.Of("rig_right_hand_ring2")] == Bones.Of("rig_right_hand_ring1") && Bones.Up[Bones.RightCollar] == Bones.Spine3 && Bones.Up[Bones.Spine1] == 0, "what hangs on what");
            Check(Bones.From(Bones.RightShoulder, false).SequenceEqual(new[] { 35, 36, 37 }) && Bones.From(Bones.RightShoulder, true).Length == 18, "an arm");
            Check(Bones.IsArm(Bones.LeftShoulder) && !Bones.IsArm(Bones.LeftCollar) && !Bones.IsArm(Bones.Head) && Bones.IsArm(Bones.RightTwist) && Bones.IsLeg(Bones.LeftToe) && !Bones.IsLeg(Bones.Spine1), "which part of the body");
        }

        static void TurnMaths()
        {
            var q = Q4.About(P3.Up, -90); Close(q * P3.Right, P3.Ahead, 1e-5, "a quarter to the left"); Close(q.Back * P3.Ahead, P3.Right, 1e-5, "and back");
            Close(Q4.About(P3.Right, 90) * P3.Ahead, -P3.Up, 1e-5, "looking down, as in Unity");
            Near(q.Angle, 90, 0.001, "its angle"); Near(q.Part(1 / 3f).Angle, 30, 0.001, "a third of it"); Near(new Q4(-q.X, -q.Y, -q.Z, -q.W).Part(0.5f).AngleAbout(P3.Up), -45, 0.001, "half of the same turn, written the other way");
            Near(q.AtMost(20).Angle, 20, 0.001, "at most"); Near((Q4.About(P3.Up, 100) * Q4.About(P3.Ahead, 35)).AngleAbout(P3.Ahead), 35, 0.001, "the part of it about its own line");
            foreach (var to in new[] { P3.Up, -P3.Right, new P3(0.3f, -0.5f, 0.8f).Unit, P3.Right }) Close(Q4.Between(P3.Right, to) * P3.Right, to, 1e-4, "from one direction to another");
            Near(Q4.Apart(Q4.Mix(Q4.None, q, 0.5f), Q4.About(P3.Up, -45)), 0, 0.01, "half the way");
            Close((Q4.About(P3.Up, 30) * Q4.About(P3.Right, 40)) * P3.Ahead, Q4.About(P3.Up, 30) * (Q4.About(P3.Right, 40) * P3.Ahead), 1e-5, "the right one first");
            Check(new P3().Unit.Length == 0 && new Q4().Unit.W == 1, "nothing to divide by");
        }

        static void PosePlaces()
        {
            var body = Person(); var j = new Joints(body); for (var i = 0; i < Bones.Count; i++) if (!Bones.IsFinger(i)) Close(j.At(i), body.Rest[i], 1e-5, "at rest " + Bones.Names[i]);
            var p = new BodyPose(); p.Turn[Bones.RightShoulder] = Q4.About(P3.Up, -90); p.Turn[Bones.RightElbow] = Q4.About(P3.Up, -90); p.Move = new P3(0, 0.1f, 0); j.Set(p);
            Close(j.At(Bones.RightShoulder), body.Rest[Bones.RightShoulder] + p.Move, 1e-5, "the shoulder only moves along");
            Close(j.At(Bones.RightElbow), j.At(Bones.RightShoulder) + new P3(0.03f, -0.01f, 0.32f), 1e-5, "the upper arm points ahead");
            Close(j.At(Bones.RightHand), j.At(Bones.RightElbow) + new P3(-0.22f, 0.01f, -0.03f), 1e-5, "the forearm across the chest");
            j.All(out var at, out var turned);
            for (var i = 0; i < Bones.Count; i++) if (!Bones.IsFinger(i)) { Close(at[i], j.At(i), 1e-5, "with the fingers, " + Bones.Names[i]); Near(Q4.Apart(turned[i], j.Turned(i)), 0, 0.05, "its turn"); }
            var tip = Bones.Of("rig_right_hand_middle3"); Close(at[tip], j.On(Bones.RightHand, body.Rest[tip]), 1e-5, "fingers go with the hand");
        }

        static void SkeletonFits()
        {
            // The forearms of the game's model stand a little differently than its T-pose says, and its fingers don't fit the gloves: those have joints of their own.
            var body = Person(); P3[] stood = (P3[])body.SkinAt.Clone(); var stands = (Q4[])body.SkinTurned.Clone(); for (var b = 0; b < Bones.All; b++) if (Bones.IsFinger(b)) stood[b] += new P3(0.004f, -0.006f, 0.003f * (b % 3)); else if (b >= Bones.Count) stands[b] = Q4.About(P3.Up, 10) * stands[b];
            var eyes = new P3(0, 1.7f, 0.06f); var fitted = Skeleton.Fitted(body.Rest, stood, stands, eyes); var j = new Joints(fitted); j.Set(fitted.Standing); j.All(out var at, out var turned); Close(j.Eyes, eyes, 1e-4, "the eyes");
            for (var b = 0; b < Bones.All; b++) { if (Bones.IsFinger(b)) { var hand = Bones.Worked(b); stood[b] = stood[hand] + stands[hand] * Glove.At(b); } Close(at[b], stood[b], 1e-4, Bones.Names[b]); Close(fitted.SkinAt[b], stood[b], 1e-6, "where its skin was fitted"); Near(Q4.Apart(turned[b], fitted.SkinTurned[b]), 0, 0.1, "and turned as its skin: " + Bones.Names[b]); }
        }

        static void HandReaches()
        {
            var body = Person(); var j = new Joints(body); j.Set(body.Standing); var shoulder = j.At(Bones.RightShoulder); var arm = body.From[Bones.RightElbow].Length + body.From[Bones.RightHand].Length;
            foreach (var goal in new[] { new P3(0, 0, 0.4f), new P3(0.3f, 0.3f, 0.1f), new P3(-0.3f, -0.2f, 0.2f), new P3(0, -0.53f, 0) })
            {
                j.Set(body.Standing); Near(j.Reach(Bones.RightShoulder, shoulder + goal, new P3(0.4f, -1, -0.3f)), 0, 1e-4, "within reach"); Close(j.At(Bones.RightHand), shoulder + goal, 0.001, "the hand is there");
                Near((j.At(Bones.RightElbow) - shoulder).Length, body.From[Bones.RightElbow].Length, 1e-4, "the upper arm keeps its length");
            }
            j.Set(body.Standing); j.Reach(Bones.RightShoulder, shoulder + new P3(0, 0, 0.35f), -P3.Up); Check(j.At(Bones.RightElbow).Y < shoulder.Y - 0.1f, "the elbow hangs down when it is asked to");
            j.Set(body.Standing); Near(j.Reach(Bones.RightShoulder, shoulder + new P3(0, 0, 2), -P3.Up), 2 - arm * 0.998f, 0.001, "how far it is off"); Check(j.At(Bones.RightHand).Z > shoulder.Z + arm * 0.99f, "and it points there");
            j.Set(body.Standing); var was = j.At(Bones.RightHand); j.Reach(Bones.RightShoulder, shoulder + new P3(0, 0, 0.4f), -P3.Up, 0.5f); var half = j.At(Bones.RightHand);
            Check((half - was).Length > 0.1f && (half - shoulder - new P3(0, 0, 0.4f)).Length > 0.1f, "half the way is in between"); j.Set(body.Standing); j.Reach(Bones.RightShoulder, shoulder, -P3.Up); Check(!float.IsNaN(j.At(Bones.RightHand).X), "a goal in the shoulder itself");
        }

        static void RowShares()
        {
            var j = new Joints(Person()); var row = new[] { Bones.Neck1, Bones.Neck2, Bones.Head }; j.Turn(Bones.Spine3, Q4.About(P3.Up, 20)); var to = Q4.About(P3.Right, 60) * Q4.About(P3.Up, 30); j.Share(row, to);
            Near(Q4.Apart(j.Turned(Bones.Head), to), 0, 0.1, "the last one stands as asked"); var all = Q4.Apart(j.Turned(Bones.Spine3), to);
            foreach (var b in row) Near(j.Pose.Turn[b].Angle, all / 3, 3, "each took a third");
        }

        static void SleeveTurns()
        {
            var body = Person(); var j = new Joints(body); j.Set(body.Standing); Near(j.Rolled(true).Angle, 0, 0.01, "standing"); var along = body.RightRoll;
            j.Pose.Turn[Bones.RightHand] = body.Standing.Turn[Bones.RightHand] * Q4.About(along, 80); Near(j.Rolled(true).AngleAbout(along), 40, 1.5, "half of 80"); Near(j.Rolled(false).Angle, 0, 0.01, "not the other one");
        }

        static void PoseFades()
        {
            BodyPose a = new BodyPose(), b = new BodyPose(); b.Turn[Bones.RightKnee] = Q4.About(P3.Right, 60); b.Turn[Bones.Spine2] = Q4.About(P3.Right, 60); b.Move = new P3(0, 1, 0);
            a.Fade(b, 0.5f); Near(a.Turn[Bones.RightKnee].Angle, 30, 0.1, "half"); Near(a.Move.Y, 0.5, 1e-5, "half the way"); a.Clear(); a.Fade(b, 1, true);
            Check(a.Turn[Bones.RightKnee].Angle == 0 && a.Move.Y == 0, "legs stay"); Near(a.Turn[Bones.Spine2].Angle, 60, 0.01, "the rest goes all the way"); a.Fade(new BodyPose(), 0); Near(a.Turn[Bones.Spine2].Angle, 60, 0.01, "nothing happens");
        }

        // ---- Hips

        // Turns the view evenly from one way to another.
        static void Look(Hips hips, BodyFeel feel, Q4 from, Q4 to, float seconds, int rate = 60, bool used = false, bool busy = false)
        {
            var n = Math.Max(1, (int)Math.Round(seconds * rate)); for (var i = 1; i <= n; i++) hips.Step(feel, 1f / rate, Q4.Mix(from, to, i / (float)n), used, busy);
        }

        static Q4 Looking(float down, float side = 0) { return Q4.About(P3.Up, side) * Q4.About(P3.Right, down); }

        static void HipsStay()
        {
            var feel = new BodyFeel(); var h = new Hips(); h.Reset(Q4.None);
            foreach (var to in new[] { Looking(60), Looking(-25), Looking(0, 40), Looking(0, -40) }) { Look(h, feel, h.Turned * h.Away, to, 0.5f); Near(h.Turned.Angle, 0, 0.5, "they stay at " + to); Near(Q4.Apart(h.Turned * h.Away, to), 0, 0.1, "and know where the view is"); }
            Check(h.Spin.Length < 0.5f, "and don't turn");
        }

        static void HipsDragged()
        {
            var feel = new BodyFeel(); var h = new Hips(); h.Reset(Q4.None); Look(h, feel, Q4.None, Looking(120), 1); Near(h.Down, 80, 0.1, "the limit"); Near(Q4.Apart(h.Turned, Looking(40)), 0, 0.5, "dragged by the rest");
            h.Reset(Q4.None); Look(h, feel, Q4.None, Looking(-70), 1); Near(Q4.Apart(h.Turned, Looking(-40)), 0, 0.5, "upwards the limit is 30");
            h.Reset(Q4.None); Look(h, feel, Q4.None, Looking(0, 90), 1); Near(Q4.Apart(h.Turned, Looking(0, 45)), 0, 0.5, "to the side it is 45"); Check(h.Spin.Y > 40, "turning to the right"); Look(h, feel, Looking(0, 90), Looking(0, 90), 0.1f); Check(h.Spin.Length < 0.5f, "until the view stops");
            h.Reset(Q4.None); Look(h, feel, Q4.None, Q4.About(P3.Ahead, 50), 1); Near(Q4.Apart(h.Turned, Q4.About(P3.Ahead, 30)), 0, 0.5, "a roll takes them along after 20");
        }

        static void HipsCatchUp()
        {
            var feel = new BodyFeel(); var h = new Hips(); h.Reset(Q4.None); var view = Looking(60); Look(h, feel, Q4.None, view, 0.5f); var last = h.Down;
            for (var i = 0; i < 30; i++) { h.Step(feel, 1 / 60f, view, true, false); Check(h.Down <= last + 0.001f && h.Down >= -0.01f, "evenly, without swinging past"); last = h.Down; }
            Check(h.Down < 60 * 0.06f, "nearly there after half a second: " + h.Down);
            var aside = Looking(30, 35) * Q4.About(P3.Ahead, 15); h.Reset(Q4.None); Look(h, feel, Q4.None, aside, 0.5f); Check(Q4.Apart(h.Turned, aside) > 40, "turned away in every direction"); Look(h, feel, aside, aside, 0.5f, 60, true); Check(Q4.Apart(h.Turned, aside) < 4, "and back from all of them: " + Q4.Apart(h.Turned, aside));
            h.Reset(Q4.None); Look(h, feel, Q4.None, view, 0.5f); h.Step(feel, 1 / 60f, view, true, false); Look(h, feel, view, view, 0.75f); Check(h.Down < 1, "a tap is enough to get all the way: " + h.Down);
        }

        // As the game rolls: faster for as long as the key is held, and then slower by itself.
        static void HipsRollOut()
        {
            foreach (var rate in new[] { 30, 144 })
            {
                var feel = new BodyFeel(); var h = new Hips(); h.Reset(Q4.None); float rolled = 0, speed = 0, most = 0; for (var i = 0; i < 8 * rate; i++) { var held = i < 4 * rate; speed = held ? speed + 17f / rate : speed / (1 + 2f / rate); rolled += speed / rate; h.Step(feel, 1f / rate, Q4.About(P3.Ahead, rolled), held, false); most = Math.Max(most, Math.Abs(h.Away.AngleAbout(P3.Ahead))); }
                Check(most > 5, "they come after the view: " + most); Near(h.Away.AngleAbout(P3.Ahead), 0, 1, "and end under it, at " + rate + " frames a second");
            }
        }

        static void HipsBusy()
        {
            var feel = new BodyFeel(); var h = new Hips(); h.Reset(Q4.None); var view = Looking(70); Look(h, feel, Q4.None, view, 0.5f); var was = h.Down; h.Step(feel, 1 / 60f, view, false, true); Check(was - h.Down > 0.5f && was - h.Down < 3, "it begins at once, without a jump: " + (was - h.Down));
            Look(h, feel, view, view, 0.3f, 60, false, true); Near(h.Down, 35, 0.1, "the limit while a tool is aimed"); Look(h, feel, view, Looking(140), 1, 60, false, true); Near(h.Down, 35, 0.1, "also for a view that turns on");
            Look(h, feel, Looking(140), Looking(160), 1); Near(h.Down, 35, 0.1, "and a moment longer"); Look(h, feel, Looking(160), Looking(160), 1); Look(h, feel, Looking(160), Looking(190), 1); Near(h.Down, 65, 0.5, "then they stay behind again");
            h.Reset(Q4.None); Look(h, feel, Q4.None, Looking(20), 0.5f, 60, false, true); Near(h.Turned.Angle, 0, 0.1, "a small turn doesn't move them");
        }

        static void HipsLookingDown()
        {
            for (var down = -150; down <= 150; down += 25) for (var side = -80; side <= 80; side += 20) for (var roll = -60; roll <= 60; roll += 30)
            {
                if (Math.Sqrt(down * down + side * side) > 170) continue;
                Hips.Split(Hips.Join(down, side, roll), out var d, out var s, out var r); Near(d, down, 0.1, "down"); Near(s, side, 0.1, "side"); Near(r, roll, 0.1, "roll");
            }
            // Past straight down and a little to the side and back, in small circles: two of the usual angles would flip here.
            var feel = new BodyFeel { HipsDown = 90 }; var h = new Hips(); h.Reset(Q4.None); Look(h, feel, Q4.None, Looking(89), 1); var before = h.Turned;
            for (var i = 1; i <= 120; i++) { var a = i * Math.PI / 30; var view = Q4.About(P3.Ahead, 3 * (float)Math.Sin(a)) * Looking(89 + 3 * (float)(1 - Math.Cos(a))); h.Step(feel, 1 / 60f, view, false, false); Check(h.Spin.Length < 60, "no whirl: " + h.Spin.Length); }
            Check(Q4.Apart(before, h.Turned) < 12, "they stay about where they were: " + Q4.Apart(before, h.Turned));
        }

        static Q4 Wandering(float t) { return Looking(70 * (float)Math.Sin(t * 1.3), 160 * (float)Math.Sin(t * 0.7)) * Q4.About(P3.Ahead, 30 * (float)Math.Sin(t * 0.9)); }

        static void HipsAnyRate()
        {
            var feel = new BodyFeel(); Hips slow = new Hips(), fast = new Hips(); slow.Reset(Wandering(0)); fast.Reset(Wandering(0)); var most = 0f;
            for (var i = 0; i < 300; i++)
            {
                float t = i / 30f; bool used = (int)(t / 2) % 2 == 1, busy = (int)(t / 3) % 2 == 1; slow.Step(feel, 1 / 30f, Wandering(t + 1 / 30f), used, busy);
                for (var k = 1; k <= 5; k++) fast.Step(feel, 1 / 150f, Wandering(t + k / 150f), used, busy);
                most = Math.Max(most, Q4.Apart(slow.Turned, fast.Turned));
            }
            Check(most < 3, "30 and 150 frames a second are " + most + " degrees apart");
        }

        // Somebody tries another number, or loads a set of them, while a player looks away from their hips.
        static void HipsLimitTurned()
        {
            foreach (var away in new[] { Looking(80), Looking(-30), Looking(0, 45), Looking(0, -45), Q4.About(P3.Ahead, 20) })
            {
                var h = new Hips(); h.Reset(Q4.None); Look(h, new BodyFeel(), Q4.None, away, 1); var most = Q4.Apart(h.Turned, away); Check(most > 19, "as far away as they may be: " + most);
                var less = new BodyFeel { HipsDown = 10, HipsUp = 10, HipsSide = 10, HipsRoll = 10 }; var was = h.Turned;
                for (var i = 0; i < 60; i++) { h.Step(less, 1 / 60f, away, false, false); Check(Q4.Apart(was, h.Turned) < less.LimitSpeed / 60 + 0.1f, "without a jump: " + Q4.Apart(was, h.Turned)); was = h.Turned; }
                Near(Q4.Apart(h.Turned, away), 10, 0.2, "and then it counts"); h.Step(new BodyFeel(), 1 / 60f, away, false, false); Near(Q4.Apart(was, h.Turned), 0, 0.1, "a higher one moves nothing");
            }
        }

        // How far the boots are off the way the air goes.
        static float OffPull(Q4 hips, P3 pull) { return (float)(Math.Acos(Math.Max(-1, Math.Min(1, P3.Dot(hips * -P3.Up, pull.Unit)))) * 180 / Math.PI); }

        static void HipsPulled()
        {
            var feel = new BodyFeel { PullEase = 0.7f };   // the times below go by that
            var h = new Hips(); Action<Q4, P3, float, bool> pull = (view, to, seconds, busy) => { for (var i = 0; i < Math.Round(seconds * 60); i++) { h.Step(feel, 1 / 60f, view, false, busy, to); Check(h.Spin.Length < 750, "no jump: " + h.Spin.Length); } };
            // Boots along the pull, wherever the player looks, and no further off the view than a back and a neck can bend.
            foreach (var view in new[] { Q4.None, Looking(40, 120) }) foreach (var c in new[] { new[] { 0, -1, 0, 0 }, new[] { 0, -1, 1, 0 }, new[] { 1, -1, 0, 0 }, new[] { 0, 0, 1, 10 }, new[] { 1, 0, 0, 30 }, new[] { -1, 0, 0, 30 }, new[] { 0, 0, -1, 30 } })
            {
                var to = view * new P3(c[0], c[1], c[2]).Unit; h.Reset(view); pull(view, to, 0.35f, false); Check(OffPull(h.Turned, to) < c[3] + 30, "half the time, most of the way"); pull(view, to, 1.2f, false); Near(OffPull(h.Turned, to), c[3], 1, "to " + string.Join(" ", c)); Near(Q4.Apart(h.Turned * h.Away, view), 0, 0.1, "and they know where the view is");
                pull(view, new P3(), 1.5f, false); Near(Q4.Apart(h.Turned, view), 0, 1, "back under the view when it is over");
            }
            h.Reset(Q4.None); pull(Q4.None, P3.Ahead * 0.5f, 1.5f, false); Near(Q4.Apart(h.Turned, Q4.None), 40, 1, "half a pull, half the way"); h.Reset(Q4.None); pull(Q4.None, P3.Ahead, 1.5f, true); Near(Q4.Apart(h.Turned, Q4.None), feel.BusyLimit, 1, "no further than anything else while a tool is aimed");
            // From hips that had stayed behind it comes out the same: they go under the view first.
            h.Reset(Q4.None); Look(h, feel, Q4.None, Looking(60), 0.5f); pull(Looking(60), P3.Up, 1.5f, false); var late = h.Turned; h.Reset(Looking(60)); pull(Looking(60), P3.Up, 1.5f, false); Near(Q4.Apart(late, h.Turned), 0, 1, "whatever the hips did before");
            // From straight above every side is as near. A view that trembles must not throw the body about. The hips tremble with it, so look at what the pull adds to them.
            h.Reset(Q4.None); pull(Q4.None, P3.Up, 1, false); var plain = new Hips(); plain.Reset(Q4.None); var was = h.Turned;
            for (var i = 0; i < 180; i++)
            {
                var view = Q4.About(P3.Right, 1.5f * (float)Math.Sin(i * 1.7)) * Q4.About(P3.Ahead, 1.5f * (float)Math.Sin(i * 2.3)); h.Step(feel, 1 / 60f, view, false, false, P3.Up); plain.Step(feel, 1 / 60f, view, true, false);
                var adds = view.Back * h.Turned * plain.Turned.Back * view; Check(Q4.Apart(was, adds) < 0.3f, "it stays on its side: " + Q4.Apart(was, adds)); was = adds;
            }
            // Slow and fast PCs, while the player looks round.
            Hips slow = new Hips(), fast = new Hips(); var most = 0f; Func<float, Q4> looks = t => Looking(30 * (float)Math.Sin(t * 1.3), 40 * (float)Math.Sin(t * 2)); slow.Reset(looks(0)); fast.Reset(looks(0));
            for (var i = 0; i < 150; i++) { var to = i < 75 ? new P3(0.3f, 0.2f, -1) : new P3(); slow.Step(feel, 1 / 30f, looks((i + 1) / 30f), false, false, to); for (var k = 1; k <= 5; k++) fast.Step(feel, 1 / 150f, looks(i / 30f + k / 150f), false, false, to); most = Math.Max(most, Q4.Apart(slow.Turned, fast.Turned)); }
            Check(most < 2, "30 and 150 frames a second are " + most + " degrees apart");
        }

        // Somebody who holds on and looks at that hand, with the hole behind: the hand stays, the boots go to the hole, and the head goes on looking.
        static void BodyPulled()
        {
            var feel = new BodyFeel { PullEase = 0.7f }; var m = new BodyMotion(Person()); var clip = Hanging(); var hold = new P3(-0.15f, 0, 0.3f); var behind = 0f;
            for (var i = 0; i < 180; i++)
            {
                var now = Looks(new P3(), Q4.None); now.LeftHand = new Grip { On = true, At = hold }; now.ClipLegs = 1; if (i >= 60) now.Pull = -P3.Ahead; m.Step(feel, now, clip);
                if (i == 59) behind = m.At(Bones.LeftFoot).Z; if (i >= 59) Close(m.At(Bones.LeftHand), hold, 0.01, "the hand stays, frame " + i);
            }
            Check(m.At(Bones.LeftFoot).Z < behind - 0.6f, "the boots go to the hole: from " + behind + " to " + m.At(Bones.LeftFoot).Z); Near(Q4.Apart(m.Turned * m.Joints.Turned(Bones.Head), Q4.None), 0, 1, "the head looks where the player does");
            for (var i = 0; i < 90; i++) { var now = Looks(new P3(), Q4.None); now.Pull = -P3.Ahead; now.ClipHead = now.ClipHands = now.ClipLegs = 1; m.Step(feel, now, clip); } Near(Q4.Apart(m.Turned, Q4.None), 0, 1, "a clip that has the head keeps the body under the view");
        }

        // The body swings from the hold and back again, and on the way the hold comes within reach and out of it. In 1/30 s a joint turns by 12 degrees at most and that changes by 7. When leaning
        // ended as steeply as its formula says, it was 33 and 28.
        static void ArmPulled()
        {
            var feel = new BodyFeel(); var clip = Hanging(); var watch = new[] { Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.LeftShoulder, Bones.LeftElbow };
            foreach (var hold in new[] { new P3(-0.15f, 0, 0.4f), new P3(-0.6f, 0, 0.2f), new P3(-0.4f, -0.2f, 0.4f), new P3(0, 0, 0.5f) }) for (var way = 0; way < 27; way++)
            {
                var pull = new P3(way % 3 - 1, way / 3 % 3 - 1, way / 9 - 1); if (pull.Length < 0.5f) continue;
                var m = new BodyMotion(Person()); var film = new List<Q4[]>();
                for (var i = 0; i < 160; i++)
                {
                    var now = Looks(new P3(), Q4.None); now.LeftHand = new Grip { On = true, At = hold }; if (i >= 40 && i < 100) now.Pull = pull.Unit; m.Step(feel, now, clip); film.Add(watch.Select(b => m.Pose.Turn[b]).ToArray()); if (i < 20) continue;
                    var at = "hold " + hold + ", pull " + pull + ", frame " + i; Close(m.At(Bones.LeftHand), hold, 0.01, "the hand stays, " + at);
                    for (var k = 0; k < watch.Length; k++) { float turn = Q4.Apart(film[i - 2][k], film[i][k]), was = Q4.Apart(film[i - 4][k], film[i - 2][k]); Check(turn < 20 && Math.Abs(turn - was) < 12, at + ": " + Bones.Names[watch[k]] + " turns by " + turn + " after " + was); }
                }
            }
        }

        // Each dial has a number here and each number a dial, but for how the legs hang when there is no clip, and for the reaction to a hole: nothing in the game starts that yet, so its dials would do nothing.
        static void FeelFromDials()
        {
            var fields = typeof(BodyFeel).GetFields().Where(f => !f.IsStatic).ToArray(); var alone = new[] { "ThighRight", "ThighLeft", "KneeRight", "KneeLeft", "FootDown", "HoleJerk", "HoleFold", "HoleSide", "HoleBack", "HoleSpeed", "HoleHand", "HoleBow", "HoleBowFor" };
            var dials = Dials.List.All.Where(d => d.Key.StartsWith("body.")).ToArray(); Check(dials.Length == fields.Length - alone.Length, dials.Length + " dials for " + fields.Length + " numbers");
            try
            {
                foreach (var f in fields.Where(f => !alone.Contains(f.Name)))
                {
                    var dial = Dials.List.Find("body." + char.ToLowerInvariant(f.Name[0]) + f.Name.Substring(1)); Check(dial != null, f.Name + " has no dial"); var part = dial.Unit == "%" || dial.Unit == "cm" ? 100 : 1;
                    var before = BodyFeel.Now; Check(before == BodyFeel.Now, "a new one is made every time"); Near((float)f.GetValue(before), dial.Usual / part, 1e-5, f.Name + " as usual");
                    Check(Dials.List.Turn(dial, dial.Most) == null, "refused: " + dial.Key); Near((float)f.GetValue(BodyFeel.Now), dial.Most / part, 1e-5, f.Name + " turned"); Check(Dials.List.Turn(dial, dial.Usual) == null, "refused: " + dial.Key);
                }
            }
            finally { Dials.List.Reset(); }
        }

        // ---- The whole body

        static void EyesStay()
        {
            var m = new BodyMotion(Person()); var feel = new BodyFeel(); var clip = Hanging();
            for (var i = 0; i < 300; i++)
            {
                var t = i / 60f; var now = Looks(new P3((float)Math.Sin(t), t * 0.5f, t), Wandering(t)); now.Exact = true; now.Used = i % 100 > 60; now.Tool = i > 150; now.LeftHand = new Grip { On = i > 100, At = now.Eyes + new P3(1, 0, 2) }; m.Step(feel, now, clip);
                Close(m.Place + m.Turned * m.Joints.Eyes, now.Eyes, 0.0005, "the eyes"); Near(Q4.Apart(m.Turned * m.Joints.Turned(Bones.Head), now.View), 0, 0.5, "the view");
            }
        }

        // Everything at once: a wild view, pushes, tools, grips that are too far away, air that pulls, a wall and a stump. Whatever a dial says, the eyes stay in place and nothing gets lost.
        static void DialsAtTheirEnds()
        {
            var clip = Hanging(); var stump = Cut(Bones.RightElbow, 0.1f, 15, 40, false);
            try
            {
                foreach (var dial in Dials.List.All.Where(d => d.Key.StartsWith("body."))) foreach (var end in new[] { dial.Least, dial.Most })
                {
                    Dials.List.Reset(); Check(Dials.List.Turn(dial, end) == null, "refused: " + dial.Key); var feel = BodyFeel.Now; var m = new BodyMotion(Person()); var what = dial.Key + " " + dial.Show(end);
                    for (var i = 0; i < 240; i++)
                    {
                        var t = i / 30f; var now = Looks(new P3((float)Math.Sin(t) * 2, t * 0.5f, t), Wandering(t), 1 / 30f); now.Used = i % 60 > 40; now.Busy = i % 90 > 60; now.Tool = i > 120; now.Exact = i > 200; now.Room = i % 80 > 40 ? 0.3f : 0; now.Wall = i % 160 > 80 ? new P3(0.4f, -0.8f, 0.4f) : new P3();
                        if (i % 100 > 50) now.LeftHand = new Grip { On = true, At = now.Eyes + new P3(1, 0, 2) }; if (i > 180) now.Pull = new P3(0, 0.6f, 0.8f); if (i > 100 && i < 180) now.Stump = stump;
                        m.Step(feel, now, clip); if (now.Exact) Close(m.Place + m.Turned * m.Joints.Eyes, now.Eyes, 0.0005, what + ": the eyes");
                        m.Joints.All(out var at, out var turned); for (var b = 0; b < Bones.Count; b++) { var q = turned[b]; Near(q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W, 1, 1e-3, what + ": how " + Bones.Names[b] + " is turned"); Check(at[b].Length < 3, what + ": " + Bones.Names[b] + " is at " + at[b]); }
                    }
                }
            }
            finally { Dials.List.Reset(); }
        }

        static P3 FootBehind(BodyMotion m) { return m.Joints.At(Bones.RightFoot) - m.Joints.At(Bones.Pelvis); }

        static void LegsTrail()
        {
            var m = new BodyMotion(Person()); var feel = new BodyFeel(); var clip = Hanging(); var eyes = new P3(); Action<int, P3> go = (frames, speed) => { for (var i = 0; i < frames; i++) { eyes += speed * (1 / 60f); m.Step(feel, Looks(eyes, Q4.None), clip); } };
            go(60, new P3()); var rest = FootBehind(m); go(20, new P3(0, 0, 3)); Check(FootBehind(m).Z < rest.Z - 0.04f, "behind when it starts: " + (FootBehind(m).Z - rest.Z)); go(240, new P3(0, 0, 3)); Close(FootBehind(m), rest, 0.01, "at rest while it glides");
            go(20, new P3()); Check(FootBehind(m).Z > rest.Z + 0.04f, "they swing on when it stops"); go(240, new P3()); Close(FootBehind(m), rest, 0.01, "and come to rest"); go(20, new P3(3, 0, 0)); Check(FootBehind(m).X < rest.X - 0.02f, "to the side too");
            var most = 0f; for (var i = 0; i < 60; i++) { go(1, new P3(100, 0, 0)); most = Math.Max(most, (FootBehind(m) - rest).Length); } Check(most > 0.1f && most < 0.45f, "never further than they can: " + most);
            // Going up opens the knees, and hips that catch up throw the feet ahead.
            m = new BodyMotion(Person()); eyes = new P3(); go(60, new P3()); var knee = m.Pose.Turn[Bones.RightKnee].Angle; go(20, new P3(0, 3, 0)); Check(m.Pose.Turn[Bones.RightKnee].Angle < knee - 4, "knees open on the way up: " + (m.Pose.Turn[Bones.RightKnee].Angle - knee));
            m = new BodyMotion(Person()); for (var i = 0; i < 120; i++) m.Step(feel, Looks(eyes, Looking(Math.Min(60, i))), clip); rest = FootBehind(m); most = 0; for (var i = 0; i < 40; i++) { var now = Looks(eyes, Looking(60)); now.Used = true; m.Step(feel, now, clip); most = Math.Max(most, FootBehind(m).Z - rest.Z); } Check(most > 0.04f, "the feet come later than the hips: " + most);
            // A clip that keeps the head has all of the body, legs and spine too.
            m = new BodyMotion(Person()); eyes = new P3(); go(60, new P3()); rest = FootBehind(m); for (var i = 0; i < 20; i++) { eyes += new P3(0, 0, 0.05f); var now = Looks(eyes, Q4.None); now.ClipHead = 1; m.Step(feel, now, clip); Close(FootBehind(m), rest, 0.001, "the clip has the legs"); }
            // Seen for the first time while it already glides.
            m = new BodyMotion(Person()); eyes = new P3(); go(1, new P3(0, 0, 5)); rest = FootBehind(m); for (var i = 0; i < 30; i++) { go(1, new P3(0, 0, 5)); Close(FootBehind(m), rest, 0.01, "nothing swings"); }
        }

        static void LegsAnyRate()
        {
            var feel = new BodyFeel(); var clip = Hanging(); var made = new[] { 30, 150 }.Select(rate => new { Rate = rate, Body = new BodyMotion(Person()) }).ToArray(); var most = 0f;
            Func<float, P3> path = t => new P3(2 * (float)Math.Sin(t), (float)Math.Sin(t * 1.7), 3 * (float)Math.Cos(t * 0.8));
            for (var i = 0; i < 180; i++)
            {
                foreach (var b in made) for (var k = 1; k <= b.Rate / 30; k++) b.Body.Step(feel, Looks(path(i / 30f + k / (float)b.Rate), Q4.None, 1f / b.Rate), clip);
                if (i > 15) most = Math.Max(most, (FootBehind(made[0].Body) - FootBehind(made[1].Body)).Length);
            }
            Check(most < 0.03f, "feet are up to " + most + " m apart");
        }

        static void HandHolds()
        {
            var m = new BodyMotion(Person()); var feel = new BodyFeel(); var clip = Hanging(); var grip = new Grip { On = true, At = new P3(-0.2f, -0.4f, 0.35f), Turned = true, Turn = Q4.About(P3.Right, -30) }; var last = new P3(); var eyes = new P3();
            m.Step(feel, Looks(eyes, Q4.None), clip); last = m.At(Bones.LeftHand);
            for (var i = 0; i < 60; i++) { var now = Looks(eyes, Q4.None); now.LeftHand = grip; m.Step(feel, now, clip); Check((m.At(Bones.LeftHand) - last).Length < 0.12f, "it goes there, it doesn't jump"); last = m.At(Bones.LeftHand); }
            Close(last, grip.At, 0.003, "it is there"); Near(Q4.Apart(m.Turned * m.Joints.Turned(Bones.LeftHand), grip.Turn), 0, 0.5, "and stands as asked");
            for (var i = 0; i < 90; i++) { eyes += new P3(0.001f, 0.001f, 0); var now = Looks(eyes, Looking(i / 5f)); now.LeftHand = grip; m.Step(feel, now, clip); Close(m.At(Bones.LeftHand), grip.At, 0.02, "it holds on while the body moves"); }
            for (var i = 0; i < 60; i++) m.Step(feel, Looks(eyes, Looking(18)), clip);
            // Fast, and with the hips on their way back: a grip that is a moment behind would show.
            var quick = new BodyMotion(Person()); var from = eyes; for (var i = 0; i < 60; i++) { var now = Looks(from, Looking(Math.Min(40, i * 2))); now.LeftHand = grip; quick.Step(feel, now, clip); }
            for (var i = 0; i < 12; i++) { from += new P3(0, 0, 1 / 60f); var now = Looks(from, Looking(40)); now.LeftHand = grip; now.Used = true; quick.Step(feel, now, clip); Close(quick.At(Bones.LeftHand), grip.At, 0.01, "it stays on the grip at 1 m/s"); }
            var free = new BodyMotion(Person()); free.Step(feel, Looks(eyes, Looking(18)), clip); Near((m.At(Bones.LeftHand) - m.At(Bones.LeftShoulder)).Length, (free.At(Bones.LeftHand) - free.At(Bones.LeftShoulder)).Length, 0.01, "and lets go");
        }

        static void GripsChange()
        {
            var feel = new BodyFeel(); var clip = Hanging(); var m = new BodyMotion(Person()); P3 a = new P3(-0.2f, -0.45f, 0.35f), b = new P3(0, -0.35f, 0.4f); Action<int, int, P3> hold = (frames, number, at) => { for (var i = 0; i < frames; i++) { var now = Looks(new P3(), Q4.None); now.LeftHand = new Grip { On = true, Number = number, At = at }; m.Step(feel, now, clip); } };
            hold(60, 1, a); Close(m.At(Bones.LeftHand), a, 0.003, "on the first"); hold(1, 2, b); var way = (a - b).Length; Check((m.At(Bones.LeftHand) - b).Length > way * 0.5f, "it doesn't jump to the next"); hold(30, 2, b); Close(m.At(Bones.LeftHand), b, 0.003, "but gets there");
            // Far away, and turned far round, it takes its time: 3 m/s and 400 degrees a second at most.
            var far = new BodyMotion(Person()); P3 was = new P3(); var stood = Q4.None; var first = new Grip { On = true, Number = 1, At = new P3(-0.6f, -0.35f, 0.15f), Turned = true, Turn = Q4.None }; var next = new Grip { On = true, Number = 2, At = new P3(0.15f, -0.35f, 0.2f), Turned = true, Turn = Q4.None }; var round = next; round.Number = 3; round.Turn = Q4.About(P3.Up, 170);
            for (var i = 0; i < 180; i++) { var now = Looks(new P3(), Q4.None); now.LeftHand = i < 60 ? first : i < 120 ? next : round; far.Step(feel, now, clip); P3 at = far.At(Bones.LeftHand); var turn = far.Joints.Turned(Bones.LeftHand); if (i >= 60) Check((at - was).Length < 0.06f && Q4.Apart(turn, stood) < 8, "frame " + i + ": the hand goes " + (at - was).Length + " and turns by " + Q4.Apart(turn, stood)); was = at; stood = turn; if (i == 119) Close(at, next.At, 0.003, "over there"); }
            Check(Q4.Apart(stood, round.Turn) < 0.5f, "and round: " + Q4.Apart(stood, round.Turn));
            // Let go of for a moment, and back while the hand is still near.
            for (var i = 0; i < 4; i++) m.Step(feel, Looks(new P3(), Q4.None), clip); var last = m.At(Bones.LeftHand); hold(1, 2, a); Check((m.At(Bones.LeftHand) - last).Length < 0.12f, "nor back to it"); hold(40, 2, a); Close(m.At(Bones.LeftHand), a, 0.003, "there again");
            var foot = m.At(Bones.RightFoot) + new P3(0.03f, 0.12f, 0.05f); for (var i = 0; i < 60; i++) { var now = Looks(new P3(), Q4.None); now.RightFoot = new Grip { On = true, At = foot }; m.Step(feel, now, clip); } Close(m.At(Bones.RightFoot), foot, 0.005, "a foot on a rail");
            // A tool taken out while that hand holds on, and a clip that needs both hands.
            for (var i = 0; i < 60; i++) { var now = Looks(new P3(), Q4.None); now.Tool = true; now.RightHand = new Grip { On = true, At = new P3(0.2f, -0.45f, 0.35f) }; m.Step(feel, now, clip); } Close(m.At(Bones.RightHand), new P3(0.2f, -0.45f, 0.35f), 0.003, "the grip comes before the tool");
            var none = new BodyMotion(Person()); for (var i = 0; i < 60; i++) { var now = Looks(new P3(), Q4.None); none.Step(feel, now, clip); now.ClipHands = 1; now.LeftHand = now.RightHand = new Grip { On = true, At = new P3(0, -0.45f, 0.9f) }; m.Step(feel, now, clip); }
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand }) Close(m.At(hand), none.At(hand), 0.01, "the clip has the hands, and nothing leans");
            for (var i = 0; i < 60; i++) { var now = Looks(new P3(), Q4.None); now.ClipHands = now.LeftFree = 1; now.LeftHand = now.RightHand = new Grip { On = true, At = new P3(0, -0.45f, 0.35f) }; m.Step(feel, now, clip); }
            Close(m.At(Bones.LeftHand), new P3(0, -0.45f, 0.35f), 0.005, "while the tool changes the left hand holds on"); Check((m.At(Bones.RightHand) - new P3(0, -0.45f, 0.35f)).Length > 0.1f, "and only that one");
            m.Reset(); Check(!m.Known, "forgotten"); m.Step(feel, Looks(new P3(1, 0, 0), Looking(70)), clip); Near(Q4.Apart(m.Turned, Looking(70)), 0, 0.1, "and begun again");
        }

        static void NeckLimit()
        {
            // With nothing in the spine the neck would have to take all of it.
            var feel = new BodyFeel { SpineShare = 0 }; var clip = Hanging(); var m = new BodyMotion(Person()); for (var i = 0; i <= 78; i++) m.Step(feel, Looks(new P3(), Looking(i)), clip);
            Near(Q4.Apart(m.Joints.Turned(Bones.Spine3), m.Joints.Turned(Bones.Head)), feel.TurnedAside, 1, "the chest takes the rest"); Near(Q4.Apart(m.Turned * m.Joints.Turned(Bones.Head), Looking(78)), 0, 0.5, "the head looks there"); Close(m.Place + m.Turned * m.Joints.Eyes, new P3(), 0.0005, "from the same place");
        }

        static void BodyLeans()
        {
            var feel = new BodyFeel(); var clip = Hanging(); var body = Person();
            foreach (var far in new[] { 0.6f, 0.75f, 0.85f })
            {
                var m = new BodyMotion(body); var goal = new P3(-0.2f, -0.35f, far); var last = new P3();
                for (var i = 0; i < 90; i++) { var now = Looks(new P3(), Q4.None); now.LeftHand = new Grip { On = true, At = goal }; m.Step(feel, now, clip); if (i > 0) Check((m.At(Bones.Spine3) - last).Length < 0.08f, "smoothly"); last = m.At(Bones.Spine3); }
                Close(m.At(Bones.LeftHand), goal, 0.01, "the hand gets there, " + far + " m ahead"); Near(Q4.Apart(m.Turned * m.Joints.Turned(Bones.Head), Q4.None), 0, 1, "and the head still looks ahead");
                Check((m.Place + m.Turned * m.Joints.Eyes).Length < 0.65f, "the figure's head isn't far from the eyes");
            }
            // Both hands on something far away, one after the other: whichever lacks more, no joint may jump.
            foreach (var far in new[] { 0.7f, 0.9f })
            {
                var m = new BodyMotion(body); var watch = new[] { Bones.Spine3, Bones.LeftShoulder, Bones.RightShoulder, Bones.Head, Bones.Pelvis }; P3[] was = null;
                for (var i = 0; i < 120; i++) { var now = Looks(new P3(), Q4.None); now.LeftHand = new Grip { On = i < 90, At = new P3(-0.18f, -0.35f, far) }; now.RightHand = new Grip { On = i >= 30 && i < 60, At = new P3(0.18f, -0.35f, far) }; m.Step(feel, now, clip); var at = watch.Select(m.At).ToArray(); for (var k = 0; was != null && k < at.Length; k++) Check((at[k] - was[k]).Length < 0.06f, Bones.Names[watch[k]] + " moves " + (at[k] - was[k]).Length + " m in frame " + i); was = at; }
            }
            var own = new BodyMotion(body); for (var i = 0; i < 90; i++) { var now = Looks(new P3(), Q4.None); now.Exact = true; now.LeftHand = new Grip { On = true, At = new P3(-0.2f, -0.35f, 0.85f) }; own.Step(feel, now, clip); }
            Close(own.Place + own.Turned * own.Joints.Eyes, new P3(), 0.0005, "the own eyes don't move for it");
        }

        static void ToolInGlove()
        {
            // Gear bends the stiff arm about this elbow, by this much. A point of the glove and the tool in it must come to the same place both ways.
            var body = Person(); var suit = new P3(0.02f, 1, 0.01f); BodyMotion.ToolPlace(body, suit, out var at, out var turned); var elbow = new P3(0.375f, 0.215f, 0.010f); var bend = Q4.Between(new P3(0.05f, -0.23f, 0.045f), new P3(-0.12f, 0, 1));
            var hold = BodyMotion.ToolPose(body); P3 hand = hold.At(Bones.RightHand); var how = hold.Turned(Bones.RightHand); Near(Q4.Apart(how * turned, Q4.None), 0, 0.05, "it points straight ahead");
            foreach (var off in new[] { new P3(), new P3(0.03f, -0.08f, 0.02f) }) { var rest = body.SkinAt[Bones.RightHand] + off; var stiff = elbow + bend * (rest - suit - elbow); Close(hand + how * (at + turned * stiff), hand + how * (body.SkinTurned[Bones.RightHand].Back * off), 1e-4, "the same point of the glove"); }
        }

        static void ToolHeld()
        {
            var m = new BodyMotion(Person()); var feel = new BodyFeel(); var clip = Hanging();
            foreach (var view in new[] { Q4.None, Looking(50), Looking(-20, 30) })
            {
                for (var i = 0; i < 60; i++) { var now = Looks(new P3(), view); now.Tool = true; m.Step(feel, now, clip); }
                var fore = view.Back * (m.At(Bones.RightHand) - m.At(Bones.RightElbow)); Close(fore.Unit, new P3(-0.12f, 0, 1).Unit, 0.01, "the forearm points where the player looks"); Close(m.At(Bones.RightElbow) - m.At(Bones.RightShoulder), view * m.ToolElbow, 0.003, "with the elbow where it hangs"); Near(Q4.Apart(m.Turned * m.Joints.Turned(Bones.RightHand), view * m.ToolTurn), 0, 0.5, "and the tool with it");
            }
            for (var i = 0; i < 60; i++) { var now = Looks(new P3(), Q4.None); now.Tool = true; now.ClipHands = 1; m.Step(feel, now, clip); }
            Check(m.At(Bones.RightHand).Y < m.At(Bones.RightShoulder).Y - 0.45f, "a clip that needs the hand gets it");
            Check(BodyInput.Aims(Tool.Cutter, Beam.None, Rope.None) && BodyInput.Aims(Tool.Grapple, Beam.None, Rope.Flying) && !BodyInput.Aims(Tool.Grapple, Beam.None, Rope.None) && !BodyInput.Aims(Tool.None, Beam.None, Rope.None), "what counts as aiming");
            Check(BodyInput.Uses(Push.Brake) && BodyInput.Uses(Push.RollLeft) && BodyInput.Uses(Push.Leveling) && !BodyInput.Uses(Push.LookDown | Push.LookLeft) && !BodyInput.Uses(Push.None), "what counts as using the body");
        }

        static void FeetUp()
        {
            BodyMotion near = new BodyMotion(Person()), free = new BodyMotion(Person()); var feel = new BodyFeel(); var clip = Hanging();
            for (var i = 0; i < 180; i++) { var now = Looks(new P3(), Q4.None); free.Step(feel, now, clip); now.Room = 0.2f; near.Step(feel, now, clip); }
            Check(near.At(Bones.RightFoot).Y > free.At(Bones.RightFoot).Y + 0.1f && near.At(Bones.LeftFoot).Y > free.At(Bones.LeftFoot).Y + 0.1f, "pulled up by " + (near.At(Bones.RightFoot).Y - free.At(Bones.RightFoot).Y));
            for (var i = 0; i < 180; i++) { var now = Looks(new P3(), Q4.None); now.Room = 2; near.Step(feel, now, clip); } Close(near.At(Bones.RightFoot), free.At(Bones.RightFoot), 0.01, "and down again");
            // As far as they have to, and no further: the boots stand on the wall, whatever the clip does with the legs.
            var own = ClipStore.Own(w => { }); var poses = new Dictionary<string, BodyPose> { { "hanging", clip }, { "standing", Person().Standing } }; foreach (var name in new[] { BodyClips.Drift, "thrust_hold", "thrust_up_hold", "brace_hold" }) { var pose = new BodyPose(); own[name].At(own[name].Seconds / 2, pose); poses.Add(name, pose); }
            Func<BodyMotion, float> lowest = m => new[] { Bones.RightFoot, Bones.LeftFoot }.Min(f => { var rest = m.Joints.Body.Rest; return Math.Min(m.On(f, new P3(rest[f].X, 0, rest[f].Z - 0.08f)).Y, m.On(f, new P3(rest[f + 1].X, 0, rest[f + 1].Z + 0.09f)).Y); });
            var wrong = new List<string>(); foreach (var pose in poses) foreach (var room in new[] { 0.45f, 0.6f, 0.75f, 0.9f })
            {
                if (pose.Key == "thrust_hold" && room < 0.7f) continue;   // tilted forwards and with the toes stretched, it doesn't fit there
                BodyMotion m = new BodyMotion(Person()), away = new BodyMotion(Person()); for (var i = 0; i < 240; i++) { var now = Looks(new P3(), Q4.None); away.Step(feel, now, pose.Value); now.Room = room; now.Wall = -P3.Up; m.Step(feel, now, pose.Value); }
                var wall = m.At(Bones.Pelvis).Y - room; float over = lowest(m) - wall, before = lowest(away) - wall;
                if (before > 0.03f ? Math.Abs(over - before) > 0.001f : over < -0.01f || over > 0.12f) wrong.Add(pose.Key + ", " + room + " m free: the boots " + (over * 100).ToString("F0") + " cm above the wall, " + (before * 100).ToString("F0") + " without looking at it");
            }
            Check(wrong.Count == 0, string.Join("; ", wrong));
            // Coming down on it at 2 m/s and stopping there: never far into it on the way.
            var lands = new BodyMotion(Person()); var eyes = 1.2f; var deepest = 0f; for (var i = 0; i < 240; i++) { eyes = Math.Max(0, eyes - 2 / 60f); var now = Looks(new P3(0, eyes, 0), Q4.None); now.Room = lands.Known ? Math.Max(0.01f, lands.At(Bones.Pelvis).Y + 1.3f) : 0; now.Wall = -P3.Up; lands.Step(feel, now, clip); deepest = Math.Max(deepest, -1.3f - lowest(lands)); }
            Check(deepest < 0.12f, "landing goes " + deepest.ToString("F2") + " m into the wall");
        }

        static void BrakeAgainst()
        {
            var feel = new BodyFeel(); var clip = Hanging(); Func<P3, Q4, BodyMotion> going = (speed, view) => { var m = new BodyMotion(Person()); for (var i = 0; i < 60; i++) m.Step(feel, Looks(speed * (i / 60f), view), clip); return m; };
            foreach (var one in new Dictionary<Push, P3> { { Push.Back, new P3(0.3f, 0, 2) }, { Push.Forward, new P3(0, 0.5f, -2) }, { Push.Left, new P3(1, 0.4f, 0) }, { Push.Right, new P3(-1, 0, 0.4f) }, { Push.Down, new P3(0, 3, 1) }, { Push.Up, new P3(1, -3, 0) } }) foreach (var degrees in new[] { 0f, 70f, 170f })
            {
                // As the player sees it, whichever way that is in the world.
                var view = Q4.About(new P3(0.2f, 1, 0.3f).Unit, degrees); Check(going(view * one.Value, view).Against(Push.Brake | Push.LookUp | Push.RollLeft, view) == (one.Key | Push.LookUp | Push.RollLeft), "against " + one.Value + ", turned by " + degrees);
            }
            var flies = going(new P3(0, 0, 2), Q4.None); Check(flies.Against(Push.Forward | Push.Up, Q4.None) == (Push.Forward | Push.Up), "a push stays what it is"); Check(flies.Against(Push.Brake | Push.Forward, Q4.None) == Push.Back, "braking goes before it");
            // Nearly diagonal: it stays with what it began with, until that is plainly wrong, or until the next time.
            var at = new P3(0, 0, 2 * 59 / 60f); Action<int, P3> go = (frames, speed) => { for (var i = 0; i < frames; i++) { at += speed * (1 / 60f); flies.Step(feel, Looks(at, Q4.None), clip); } };
            go(60, new P3(1.2f, 0, 1)); Check(flies.Against(Push.Brake, Q4.None) == Push.Back, "no flicker"); flies.Against(Push.None, Q4.None); Check(flies.Against(Push.Brake, Q4.None) == Push.Left, "the next time anew"); go(60, new P3(0, 0, 0.05f)); Check(flies.Against(Push.Brake, Q4.None) == Push.Left, "until it stands still"); go(60, new P3(0, -2, 0)); Check(flies.Against(Push.Brake, Q4.None) == Push.Up, "another way altogether");
            Check(going(new P3(), Q4.None).Against(Push.Brake, Q4.None) == Push.None && new BodyMotion(Person()).Against(Push.Brake, Q4.None) == Push.None, "nothing to push against");
        }

        static void LegsOnce()
        {
            var feel = new BodyFeel(); var clip = Hanging(); BodyMotion m = new BodyMotion(Person()), still = new BodyMotion(Person()); var eyes = new P3(); for (var i = 0; i < 60; i++) { m.Step(feel, Looks(eyes, Q4.None), clip); still.Step(feel, Looks(eyes, Q4.None), clip); } var rest = FootBehind(still);
            for (var i = 0; i < 40; i++) { eyes += new P3(0, 0, 0.05f); var now = Looks(eyes, Q4.None); now.ClipLegs = 1; m.Step(feel, now, clip); Close(FootBehind(m), rest, 0.001, "the clip lets them trail"); }
            for (var i = 0; i < 180; i++) { var now = Looks(eyes, Q4.None); now.ClipLegs = 1; now.Room = 0.2f; m.Step(feel, now, clip); } Check(FootBehind(m).Y > rest.Y + 0.1f, "in front of a wall they still come up");
        }

        // ---- A hand on a stump

        static void StumpWho()
        {
            var s = new Stumps(); P3 at = new P3(0.1f, 0, 0), way = P3.Right; Check(s.Is == BodyState.Nothing && !s.Lost(Bones.RightHand) && s.For(BodyState.RightArmOff).Bone == 0, "whole"); foreach (var b in new[] { -1, Bones.Pelvis, Bones.Spine3, Bones.Head, 999 }) s.Lose(b, at, way, 1); Check(s.Is == BodyState.Nothing && !s.Lost(Bones.Head) && !s.Lost(-1) && !s.Lost(999), "only limbs come off");
            s.Lose(Bones.RightElbow, at, way, 1); var held = s.For(BodyState.RightArmOff); Check(s.Is == (BodyState.RightArmOff | BodyState.NoToolArm) && s.Lost(Bones.RightHand) && s.Lost(Bones.RightShoulder) && held.Bone == Bones.RightElbow && !held.Right, "the left hand holds the right arm"); Close(held.At, at, 0, "where it ends"); Check(s.For(BodyState.Choking).Bone == 0 && s.For(BodyState.LeftArmOff).Bone == 0, "only while its clip plays");
            s.Patch(1); Check(s.Is == BodyState.NoToolArm && s.For(BodyState.RightArmOff).Bone == 0, "patched"); s.Lose(Bones.RightShoulder, at, way, 2); Check(s.For(BodyState.RightArmOff).Bone == Bones.RightShoulder, "the same arm further up"); s.Patch(1); Check(s.For(BodyState.RightArmOff).Bone != 0, "an older kit doesn't close it");
            s.Lose(Bones.LeftHand, at, way, 3); Check(s.For(BodyState.RightArmOff).Bone == 0 && s.For(BodyState.LeftArmOff).Bone == 0, "no hand is left");
            s = new Stumps(); s.Lose(Bones.LeftElbow, at, way, 1); s.Lose(Bones.LeftKnee, at, way, 2); Check(s.Is == (BodyState.LeftArmOff | BodyState.LeftLegOff) && s.For(BodyState.LeftArmOff).Right && s.For(BodyState.LeftLegOff).Bone == 0, "the right hand for the left arm, none for the leg"); s = new Stumps(); s.Lose(Bones.RightFoot, at, way, 1); Check(!s.For(BodyState.RightLegOff).Right && s.For(BodyState.RightLegOff).Bone == Bones.RightFoot, "a leg gets the left hand");
            s = new Stumps(); s.Lose(Bones.RightHand); Check(s.Lost(Bones.RightHand) && s.Is == BodyState.NoToolArm, "nobody knows where it was cut, so nobody holds a stump");
        }

        // Bent over it, the limb where the clip brings it: an arm across the front, a leg up with the shin turned to the left hand.
        static BodyPose Hurts(int bone)
        {
            var j = new Joints(Person()); j.Set(Hanging()); var side = bone >= Bones.Neck1 || (bone >= Bones.RightHip && bone <= Bones.RightToe) ? 1 : -1;
            j.Turn(Bones.Spine1, Q4.About(P3.Right, Bones.IsLeg(bone) ? 35 : 20)); if (!Bones.IsLeg(bone)) { var shoulder = side > 0 ? Bones.RightShoulder : Bones.LeftShoulder; j.Reach(shoulder, j.At(shoulder) + new P3(-0.17f * side, -0.01f, 0.43f), new P3(0.7f * side, -0.1f, 0.6f)); return j.Pose; }
            var hip = side > 0 ? Bones.RightHip : Bones.LeftHip; j.Pose.Turn[hip] = Q4.About(P3.Ahead, side > 0 ? -68 : -43) * Q4.About(P3.Right, -100); j.Pose.Turn[hip + 1] = Q4.About(P3.Right, 95); j.Update(Bones.Pelvis); return j.Pose;
        }

        // along: metres from the joint, on the bone. slant: degrees that the cut is tilted, about a line across the bone.
        static Stump Cut(int bone, float along, float slant, float around, bool right)
        {
            var body = Person(); var axis = body.From[bone + 1].Unit; var across = Q4.About(axis, around) * P3.Cross(axis, Math.Abs(axis.X) < 0.9f ? P3.Right : P3.Up).Unit; var normal = Q4.About(across, slant) * axis;
            Check(Wound.Stump(body, bone, normal, along * P3.Dot(normal, axis), out var at), "a cut that is allowed"); return new Stump { Bone = bone, At = at, Normal = normal, Right = right };
        }

        // How far the middle of the palm is from the stump's, and how many degrees it doesn't face it.
        static void Lies(BodyMotion m, Stump s, out float off, out float tilted)
        {
            var hand = s.Right ? Bones.RightHand : Bones.LeftHand; var stands = m.Joints.Turned(hand); P3 fingers = stands * new P3(s.Right ? 1 : -1, 0, 0), palm = stands * new P3(0, -1, 0);
            var end = m.Joints.At(s.Bone) + m.Joints.Turned(s.Bone) * s.At; off = (m.Joints.At(hand) + fingers * 0.085f + palm * 0.036f - end).Length; tilted = Q4.Between(palm, -(m.Joints.Turned(s.Bone) * s.Normal)).Angle;
        }

        static void StumpHeld()
        {
            var feel = new BodyFeel(); var cuts = new List<Stump>();
            foreach (var slant in new[] { 0f, 20f }) foreach (var around in new[] { 0f, 130f, 250f }) { foreach (var right in new[] { false, true }) { int arm = right ? Bones.LeftShoulder : Bones.RightShoulder; cuts.Add(Cut(arm, 0.1f, slant, around, right)); cuts.Add(Cut(arm, 0.28f, slant, around, right)); cuts.Add(Cut(arm + 1, 0.05f, slant, around, right)); cuts.Add(Cut(arm + 1, 0.18f, slant, around, right)); } cuts.Add(Cut(Bones.RightHip, 0.2f, slant, around, false)); cuts.Add(Cut(Bones.RightKnee, 0.08f, slant, around, false)); cuts.Add(Cut(Bones.LeftHip, 0.25f, slant, around, false)); cuts.Add(Cut(Bones.LeftKnee, 0.08f, slant, around, false)); }
            foreach (var s in cuts)
            {
                var what = Bones.Names[s.Bone] + " at " + s.At.Length.ToString("F2") + ", facing " + s.Normal + ": "; var clip = Hurts(s.Bone); var m = new BodyMotion(Person()); var eyes = new P3(); var first = s.Right ? Bones.RightShoulder : Bones.LeftShoulder; float off, tilted;
                for (var i = 0; i < 60; i++) { var now = Looks(eyes, Q4.None); now.Stump = s; m.Step(feel, now, clip); }
                for (var i = 0; i < 60; i++) { eyes += new P3(0.02f, 0.01f, 0.03f); var now = Looks(eyes, Looking(i / 3f)); now.Stump = s; now.Used = i > 30; m.Step(feel, now, clip); Lies(m, s, out off, out tilted); Check(off < 0.01f && tilted < 1, what + "off by " + off + " m and " + tilted + " degrees, also while the body moves"); }
                // The elbow heads for its spot in front of the chest, or out to the side for a leg.
                var side = s.Right ? 1 : -1; var spot = m.Joints.At(Bones.Spine3) + m.Joints.Turned(Bones.Spine3) * (Bones.IsLeg(s.Bone) ? new P3(0.45f * side, -0.18f, 0.3f) : new P3(0.26f * side, 0.09f, 0.36f)); var from = m.Joints.At(first); var line = (m.Joints.At(first + 2) - from).Unit; P3 bends = (m.Joints.At(first + 1) - from).Across(line), wants = (spot - from).Across(line);
                if (bends.Length > 0.03f && wants.Length > 0.03f) Check(Q4.Between(bends, wants).Angle < 5, what + "the elbow is " + Q4.Between(bends, wants).Angle + " degrees beside its way"); Check(P3.Dot(bends, m.Joints.Turned(Bones.Spine3) * P3.Up) > -0.2f, what + "it doesn't hang down");
            }
            // Leaning brings a leg nearer, but the own body doesn't lean, and the arm's stump goes with the chest.
            var far = Cut(Bones.RightKnee, 0.3f, 0, 0, false); BodyMotion leans = new BodyMotion(Person()), own = new BodyMotion(Person()); for (var i = 0; i < 90; i++) { var now = Looks(new P3(), Q4.None); now.Stump = far; leans.Step(feel, now, Hurts(far.Bone)); now.Exact = true; own.Step(feel, now, Hurts(far.Bone)); }
            Lies(leans, far, out var near, out _); Lies(own, far, out var without, out _); Check(near <= without + 0.001f, "nearer: " + near + " and " + without); Close(own.Place + own.Turned * own.Joints.Eyes, new P3(), 0.001, "the own eyes stay"); Close(leans.Joints.At(Bones.RightKnee) - leans.Joints.At(Bones.Pelvis), own.Joints.At(Bones.RightKnee) - own.Joints.At(Bones.Pelvis), 0.001, "the leg is where the clip has it");
        }

        static void HandRound()
        {
            // The way it has to stand passes just the other way than it stood, while the hand is halfway there. First as it takes hold, then as it goes over from a grip that leaves the turn to the forearm.
            var feel = new BodyFeel { GripEase = 1 }; var clip = Hanging(); var at = new P3(-0.2f, -0.45f, 0.35f);
            foreach (var held in new[] { false, true })
            {
                var m = new BodyMotion(Person()); var now = Looks(new P3(), Q4.None); if (held) now.LeftHand = new Grip { On = true, Number = 1, At = at }; for (var i = 0; i < 90; i++) m.Step(feel, now, clip);
                var own = m.Joints.Turned(Bones.LeftHand); var last = own; var turn = Q4.None;
                for (var i = 0; i < 90; i++) { turn = own * Q4.About(P3.Right, 170 + Math.Min(i, 60) / 3f); now.LeftHand = new Grip { On = true, Number = 2, At = at, Turned = true, Turn = turn }; m.Step(feel, now, clip); var t = m.Joints.Turned(Bones.LeftHand); Check(Q4.Apart(t, last) < 8, (held ? "from a grip" : "from the clip") + ", frame " + i + ": the hand turns by " + Q4.Apart(t, last)); last = t; }
                Check(Q4.Apart(last, turn) < 0.5f, "and stands as it has to: " + Q4.Apart(last, turn));
            }
        }

        static void LeanRound()
        {
            // Past the left hand's far side, and past the spots right below and above, from ahead to behind and from side to side: there it could turn towards it either way. It does 4.4 degrees at most in a frame, and 7 to 50 without one of the three rules for it.
            var ways = new List<P3[]> { new[] { new P3(0.75f, -0.4f, 0.6f), new P3(0.75f, -0.4f, -0.6f) } };
            foreach (var y in new[] { -1.25f, 0.75f }) for (var i = -4; i <= 4; i++) { ways.Add(new[] { new P3(-0.4f, y, i * 0.1f - 0.04f), new P3(0.4f, y, i * 0.1f - 0.04f) }); ways.Add(new[] { new P3(i * 0.05f, y, 0.4f), new P3(i * 0.05f, y, -0.4f) }); }
            var feel = new BodyFeel(); foreach (var way in ways)
            {
                var m = new BodyMotion(Person()); var clip = Hanging(); var last = Q4.None; var turned = 0f;
                for (var i = -60; i < 120; i++) { var now = Looks(new P3(), Q4.None); now.LeftHand = new Grip { On = true, Number = 3, At = P3.Mix(way[0], way[1], Math.Max(0, i) / 119f) }; m.Step(feel, now, clip); var chest = m.Joints.Turned(Bones.Spine3); if (i > 0) Check(Q4.Apart(chest, last) < 5, "at " + now.LeftHand.At + " the chest turns by " + Q4.Apart(chest, last) + " degrees at once"); last = chest; turned = Math.Max(turned, chest.Angle); }
                Check(turned > 30, "but it leans: " + turned);
            }
        }

        static void StumpComes()
        {
            var feel = new BodyFeel(); var s = Cut(Bones.RightElbow, 0.1f, 15, 40, false); var clip = Hurts(s.Bone); var m = new BodyMotion(Person()); var free = new BodyMotion(Person()); float off, tilted; P3 hand = new P3(), chest = new P3(), elbow = new P3(); var stood = Q4.None; Q4[] arm = null; var part = new Grip { On = true, Number = 7, At = new P3(-0.2f, -0.35f, 0.9f) };
            Action<int, bool, bool, string> go = (frames, stump, grip, what) =>
            {
                for (var i = 0; i < frames; i++)
                {
                    var now = Looks(new P3(), Q4.None); free.Step(feel, now, clip); if (stump) now.Stump = s; if (grip) now.LeftHand = part; m.Step(feel, now, clip); P3 h = m.At(Bones.LeftHand), k = m.At(Bones.Spine3), e = m.At(Bones.LeftElbow);
                    if (hand.Length > 0) Check((h - hand).Length < 0.15f && (k - chest).Length < 0.12f && (e - elbow).Length < 0.2f, what + ", frame " + i + ": hand " + (h - hand).Length + ", chest " + (k - chest).Length + ", elbow " + (e - elbow).Length); var t = m.Joints.Turned(Bones.LeftHand); if (hand.Length > 0) Check(Q4.Apart(t, stood) < 12.5f, what + ", frame " + i + ": the hand turns by " + Q4.Apart(t, stood)); var c = m.Joints.Turned(Bones.Spine3); var u = m.Joints.Turned(Bones.LeftShoulder); var f = m.Joints.Turned(Bones.LeftElbow); if (arm != null) Check(Q4.Apart(c, arm[0]) < 12.5f && Q4.Apart(u, arm[1]) < 12.5f && Q4.Apart(f, arm[2]) < 12.5f, what + ", frame " + i + ": the chest turns by " + Q4.Apart(c, arm[0]) + ", the upper arm by " + Q4.Apart(u, arm[1]) + ", the forearm by " + Q4.Apart(f, arm[2])); arm = new[] { c, u, f }; hand = h; chest = k; elbow = e; stood = t;
                }
            };
            var arrives = (int)(feel.StumpEase * 60) + 9; go(30, false, false, "as the clip has it"); go(15, true, false, "to the stump"); Lies(m, s, out off, out tilted); Check(off > 0.05f, "not before the clip has brought the stump there: " + off); go(arrives - 15, true, false, "to the stump"); Lies(m, s, out off, out tilted); Check(off < 0.003f && tilted < 0.5f, "there: " + off); go(60, true, true, "to a part"); Lies(m, s, out off, out tilted); Check(off > 0.2f, "a hand that holds something has no time for it"); go(arrives, true, false, "from the part to the stump"); Lies(m, s, out off, out tilted); Check(off < 0.003f && tilted < 0.5f, "there again: " + off); go(arrives, false, false, "and away"); Close(hand, free.At(Bones.LeftHand), 0.002, "the hand is the clip's again");
            // The right hand with a tool in it stays there.
            var left = Cut(Bones.LeftElbow, 0.1f, 0, 0, true); var tool = new BodyMotion(Person()); for (var i = 0; i < 60; i++) { var now = Looks(new P3(), Q4.None); now.Tool = true; now.Stump = left; tool.Step(feel, now, Hurts(left.Bone)); } Lies(tool, left, out off, out tilted); Check(off > 0.05f, "a tool goes before it");
            // All together, as PlayerBody does it: from the cut to the kit.
            MadeMove start = MakeMove("stump_arm_right_start", 1, false, ClipKeeps.UpperBody), hold = MakeMove("stump_arm_right_hold", 3, true, ClipKeeps.UpperBody); start.Pose = hold.Pose = clip; var drift = MakeMove("drift", 4, true); drift.Pose = Hanging(); var clips = Chosen(drift, start, hold); var stumps = new Stumps(); var body = new BodyMotion(Person());
            Action<int> run = frames => { for (var i = 0; i < frames; i++) { var now = Looks(new P3(), Q4.None); clips.Is = stumps.Is; clips.Step(feel, 1 / 60f, body.Against(Push.None, now.View), Tool.None); now.ClipHands = clips.Hands; now.ClipHead = clips.Head; now.ClipLegs = clips.Legs; now.Stump = stumps.For(clips.Lasts); body.Step(feel, now, clips.Pose); } };
            run(30); var hangs = body.At(Bones.LeftHand); stumps.Lose(s.Bone, s.At, s.Normal, 1); run(90); Lies(body, s, out off, out tilted); Check(off < 0.003f && tilted < 0.5f, "from the message to the hand: " + off); stumps.Patch(1); run(90); Close(body.At(Bones.LeftHand), hangs, 0.005, "and after the kit it hangs as before");
        }

        static void BodyJumps()
        {
            var m = new BodyMotion(Person()); var feel = new BodyFeel(); var clip = Hanging(); for (var i = 0; i < 60; i++) m.Step(feel, Looks(new P3(0, 0, i * 0.05f), Looking(70)), clip);
            m.Step(feel, Looks(new P3(500, 0, 0), Looking(-30)), clip); Near(Q4.Apart(m.Turned, Looking(-30)), 0, 0.1, "the hips start under the view"); var rest = FootBehind(m); m.Step(feel, Looks(new P3(500, 0, 0), Looking(-30)), clip); Close(FootBehind(m), rest, 0.001, "the legs hang still");
            m.Step(feel, Looks(new P3(500, 0, 0), Looking(-30), 0), clip); Check(!float.IsNaN(m.Place.X), "a frame without time");
        }
    }
}
