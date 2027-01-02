// Offline tests of the whole move for a hole in the front of the belly: when it plays, that he moves as in the clip then, and that everything else about a hole goes on as before. With the mod's own clip.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("stomach")]
        static void StomachGroup()
        {
            Test("the whole move plays for a hole in the front of the belly, and for no other", StomachFits);
            Test("a hand with a tool in it, or one that is gone, stays away, and the other one does its part", StomachHands);
            Test("trunk and hands go as in the clip, so no hand is deeper in the suit than there, and the legs go on as they play", StomachFollows);
            Test("no finger stands in the air, with both hands on him or with one", StomachFingers);
            Test("nothing snaps, not even when another hole comes before it or after it", StomachSmooth);
            Test("a hand that hangs beside him comes straight, and one from elsewhere goes round him", StomachStraight);
            Test("hit again in the belly he stays folded, and any other hole gets the poses", StomachAgain);
            Test("after it everything is as before, at 30 and at 144 frames a second too", StomachEnds);
            Test("without the clip, or with one that can't be right, a hole in the belly gets the six poses", StomachWithout);
            Test("the hands need no search, a grip and a clip that wants them go first, and a stump keeps its hand", StomachInPlay);
            Test("a hand that leaves the wound for a tool goes round the thigh, and softly", StomachFetches);
            Test("the head goes with the clip only for the others, and until the player looks around", StomachHead);
        }

        static ClipStore sOwnClips; static ClipStore OwnClips() => sOwnClips ??= ClipStore.Own(w => throw new Exception(w));
        static IBodyMove sStomach; static IBodyMove StomachClip() => sStomach ??= OwnClips()[StomachHit.Name] ?? throw new Exception("the clip isn't there");
        static Reacting Whole() => new Reacting(StomachClip());

        // Straight from ahead, at this height and so far to the right. This body's arms are plain ones, so its palms come down on 0.92 m; the suit's do at 1.02.
        // Its fingers are half as long as the suit's, too. So right between its hands there are 12 to 14 cm to each of them, where the suit has 9 at most, and a hole for both is a little to the right.
        const float Palms = 0.92f, Middle = 0.03f;
        static Blow InBelly(float high, float x) { var body = Person(); var bone = high < body.SkinAt[Bones.Spine1].Y ? Bones.Pelvis : Bones.Spine1; return In(bone, new P3(x, high, body.SkinAt[Bones.Spine1].Z + 0.1f), P3.Ahead); }

        static void StomachFits()
        {
            bool Plays(Blow blow) { var h = Whole().Hit(blow); return h.Flinch.Whole; }
            foreach (var high in new[] { 0.88f, Palms, 0.95f }) foreach (var x in new[] { -0.12f, -0.06f, -Middle, Middle, 0.06f, 0.12f }) Check(Plays(InBelly(high, x)), "a hole " + high + " m up and " + x + " to the right");
            foreach (var high in new[] { 1.24f, 1.32f, 1.45f }) foreach (var x in new[] { -0.1f, 0, 0.1f }) Check(!Plays(InBelly(high, x)), "one " + high + " m up is in the chest");
            foreach (var high in new[] { 0.88f, Palms, 1.12f, 1.3f }) foreach (var round in new[] { 90, 135, 180, -135, -90 }) Check(!Plays(InTrunk(high, round)), "one " + high + " m up, from " + round + " degrees, isn't in front");
            foreach (var bone in new[] { Bones.LeftHip, Bones.RightHip, Bones.LeftKnee, Bones.LeftShoulder, Bones.RightElbow }) Check(!Plays(InLimb(bone, 0.4f, P3.Ahead)), "one in " + Bones.Names[bone]);
            var head = Whole().Hit(In(Bones.Head, Person().SkinAt[Bones.Head], P3.Ahead)); Check(!head.Flinch.On, "one in the head");
        }

        static void StomachHands()
        {
            var both = Whole().Hit(InBelly(Palms, Middle)); Check(both.Hands[0] != null && both.Hands[1] != null, "both hands come"); var tool = new Reacting(StomachClip()) { Tool = true }.Hit(InBelly(Palms, -0.05f)); Check(tool.Flinch.Whole && tool.Hands[0] == null && tool.Hands[1] != null, "with a tool the left one does");
            foreach (var gone in new[] { true, false }) { var one = Whole().Hit(InBelly(Palms, gone ? -0.05f : 0.05f), right: !gone, left: gone); Check(one.Flinch.Whole && one.Hands[gone ? 0 : 1] == null && one.Hands[gone ? 1 : 0] != null, (gone ? "the right" : "the left") + " arm is gone"); }
            var none = Whole().Hit(InBelly(Palms, Middle), false, false); Check(none.Flinch.Whole && none.Hands.All(h => h == null), "without hands he only folds");
            // Only the hand that has the tool lies near it: then the other one goes to the hole itself, as before.
            var far = InBelly(Palms, 0.1f); Check(Whole().Hit(far).Flinch.Whole, "the right hand lies near it"); Check(!new Reacting(StomachClip()) { Tool = true }.Hit(far).Flinch.Whole, "the left one is too far away");
            // A tool that comes into the hand meanwhile takes it away.
            both.For(1.2f); both.Tool = true; both.For(1); Close(both.Motion.Joints.At(Bones.RightHand) - both.Motion.Joints.At(Bones.RightShoulder), BodyMotion.ToolHand, 0.02, "the tool goes on pointing where he looks");
        }

        static void StomachFollows()
        {
            foreach (var tool in new[] { false, true })
            {
                var h = new Reacting(StomachClip()) { Tool = tool, Exact = true }; h.Feel.HoleJerk = 0; h.Hit(InBelly(Palms, -0.05f)); Check(h.Flinch.Whole, "it plays"); var pose = new BodyPose(); var clip = new Joints(Person()); var trunk = new[] { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.LeftCollar, Bones.RightCollar };
                for (var i = 1; i < 170; i++)
                {
                    h.Step(); var at = i / 60f; if (at < 0.45f) continue; StomachClip().At(at, pose); clip.Set(pose); var j = h.Motion.Joints; var when = " " + at.ToString("F2") + " s after the hit"; P3 On(Joints of, int bone) => of.Turned(Bones.Pelvis).Back * (of.At(bone) - of.At(Bones.Pelvis));
                    foreach (var b in trunk) Check(Q4.Apart(j.Pose.Turn[b], pose.Turn[b]) < 0.5f, Bones.Names[b] + " is " + Q4.Apart(j.Pose.Turn[b], pose.Turn[b]) + " degrees from the clip's," + when);
                    foreach (var hand in new[] { Bones.RightHand, Bones.LeftHand })
                    {
                        if (tool && hand == Bones.RightHand) continue; Close(On(j, hand), On(clip, hand), 0.004, "a wrist" + when); Close(On(j, hand - 1), On(clip, hand - 1), 0.01, "an elbow" + when);
                        Check(Q4.Apart(j.Turned(Bones.Pelvis).Back * j.Turned(hand), clip.Turned(Bones.Pelvis).Back * clip.Turned(hand)) < 1.5f, "a hand has turned" + when); if (at > 0.9f && at < 2.3f) for (var k = 1; k <= Bones.Fingers; k++) Check(Q4.Apart(j.Pose.Turn[hand + k], pose.Turn[hand + k]) < 3, Bones.Names[hand + k] + when);
                    }
                }
            }
            // The legs are whatever plays. With the poses they are drawn up.
            var hit = new Reacting(StomachClip()) { Exact = true }.Hit(InBelly(Palms, Middle)); for (var i = 0; i < 240; i++) { hit.Step(); foreach (var b in new[] { Bones.LeftHip, Bones.LeftKnee, Bones.LeftFoot, Bones.RightHip, Bones.RightKnee, Bones.RightFoot }) Check(Q4.Apart(hit.Pose.Turn[b], Hanging().Turn[b]) < 0.05f, Bones.Names[b] + " leaves what plays"); }
        }

        // Person with fingers as on the suit, to half a centimetre: their own lie too near each other to show that one stands off.
        static Skeleton SuitFingered()
        {
            var at = (P3[])Person().Rest.Clone(); var fingers = new[]   // index, middle, pinky, ring
            {
                new P3(0.12f, -0.005f, 0.065f), new P3(0.17f, -0.02f, 0.085f), new P3(0.2f, -0.03f, 0.1f), new P3(0.125f, -0.005f, 0.045f), new P3(0.185f, -0.02f, 0.055f), new P3(0.22f, -0.03f, 0.065f),
                new P3(0.125f, -0.005f, -0.005f), new P3(0.17f, -0.025f, -0.01f), new P3(0.195f, -0.035f, -0.01f), new P3(0.125f, -0.005f, 0.02f), new P3(0.18f, -0.02f, 0.02f), new P3(0.215f, -0.03f, 0.025f)
            };
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand }) for (var k = 0; k < fingers.Length; k++) at[hand + 1 + k] = at[hand] + new P3(hand == Bones.LeftHand ? -fingers[k].X : fingers[k].X, fingers[k].Y, fingers[k].Z);
            return new Skeleton(at, Person().Eyes, Person().Standing);
        }

        static void StomachFingers()
        {
            // The clip's own have 5.9 cm between two tips at most. A finger that stood in the air had 9.
            const float Near = 0.065f; var body = SuitFingered();
            void Lies(Reacting h, float seconds, string what, bool right = false, bool left = true)
            {
                for (var i = 1; i <= seconds * 60; i++) { h.Step(); foreach (var hand in new[] { true, false }) if (hand ? right : left) { var gap = Presses.Gap(body, h.Motion.Pose, hand); Check(gap < Near, what + ": two fingertips of the " + (hand ? "right" : "left") + " hand are " + gap + " m apart, " + i / 60f + " s later"); } }
            }
            Lies(Whole().Hit(InBelly(Palms, Middle)), 5, "both hands", true); Lies(new Reacting(StomachClip()) { Tool = true }.Hit(InBelly(Palms, -0.05f)), 5, "with a tool in the right hand");
            Lies(Whole().Hit(InBelly(Palms, -0.05f), right: false), 5, "without the right arm"); Lies(Whole().Hit(InBelly(Palms, 0.05f), left: false), 5, "without the left arm", true, false);
            // Each hand's fingers are the same whether the other one is there or not. So when a tool takes the right one, those of the left one stay as they lie.
            var both = Whole().Hit(InBelly(Palms, Middle)); both.For(1.2f); both.Tool = true; var was = (Q4[])both.Motion.Pose.Turn.Clone();
            for (var i = 1; i <= 60; i++) { both.Step(); for (var k = 1; k <= Bones.Fingers; k++) { var joint = Bones.LeftHand + k; var by = Q4.Apart(was[joint], both.Motion.Pose.Turn[joint]); Check(by < 1.5f, Bones.Names[joint] + " turns by " + by + " degrees in one frame, " + i / 60f + " s after a tool came"); was[joint] = both.Motion.Pose.Turn[joint]; } }
            Lies(both, 2, "once the right hand has a tool");
        }

        static void StomachSmooth()
        {
            // As HoleSmooth, by the same limits. Only while a hand is on its way to the first hole, the elbow may turn a little faster on this round body. On the suit that is measured apart: player-body.md.
            var belly = InBelly(Palms, -0.05f); var others = new[] { belly, InTrunk(1.12f, 90), InTrunk(1.3f, 180), InLimb(Bones.LeftShoulder, 0.5f, P3.Ahead), InLimb(Bones.RightHip, 0.4f, P3.Ahead) }; var plays = new List<KeyValuePair<Blow, Blow?>> { new KeyValuePair<Blow, Blow?>(belly, null) }; var snaps = new List<string>();
            foreach (var other in others) { plays.Add(new KeyValuePair<Blow, Blow?>(belly, other)); plays.Add(new KeyValuePair<Blow, Blow?>(other, belly)); }
            foreach (var play in plays) foreach (var after in play.Value == null ? new[] { 20f } : new[] { 0.05f, 0.15f, 0.25f, 0.35f, 0.5f, 1.2f, 2.9f, 3.4f, 3.9f }) foreach (var tool in new[] { false, true })
            {
                var h = new Reacting(StomachClip()) { Tool = tool }; h.For(1); h.Hit(play.Key); var was = (Q4[])h.Motion.Pose.Turn.Clone(); var j = h.Motion.Joints; var head = j.Turned(Bones.Head); var most = 0f; var say = "";
                for (var i = 0; i < (play.Value == null ? 330 : after * 60 + 110); i++)
                {
                    if (i == (int)(after * 60)) h.Hit(play.Value.Value); h.Step(); var where = " in one frame, " + (i / 60f).ToString("F2") + " s after a hole in " + Bones.Names[play.Key.Bone] + (play.Value == null ? "" : ", with one in " + Bones.Names[play.Value.Value.Bone] + " at " + after) + (tool ? ", with a tool" : "");
                    for (var b = 0; b < Bones.Count; b++) { var by = Q4.Apart(was[b], h.Motion.Pose.Turn[b]); if (by > most) { most = by; say = Bones.Names[b] + " turns by " + by.ToString("F1") + " degrees" + where; } was[b] = h.Motion.Pose.Turn[b]; }
                    var nods = Q4.Apart(head, j.Turned(Bones.Head)); Check(nods < 6.5f, "the head jumps by " + nods + where); head = j.Turned(Bones.Head);   // in the clip it nods by up to 5.5
                }
                if (most >= (play.Value == null ? 12.5f : after < 1 ? 20 : 16)) snaps.Add(say);
            }
            Check(snaps.Count == 0, string.Join("; ", snaps));
        }

        // On the map of somebody so thick that the hands would lie well in him. From rest they come as without any map. Pushed out on their way and let go again as they arrive, the elbow would snap.
        static void StomachStraight()
        {
            var plain = PlainSuit(); var line = Person().SkinAt[Bones.Spine1].Z; var thick = new Girth(Person(), new BodyShape { At = plain.At.Select((p, i) => Girth.Of(plain.Skin.Bone[i * 4]) == Bones.Pelvis ? new P3(p.X * 1.5f, p.Y, line + (p.Z - line) * 1.5f) : p).ToArray(), Out = plain.Out, Tri = plain.Tri, Skin = plain.Skin });
            float Apart(Blow? before)
            {
                var two = new[] { thick, null }.Select(map => { var h = new Reacting(StomachClip()); h.For(1); if (before != null) { h.Hit(before.Value); h.For(2); } h.Motion.Girth = map; h.Hit(InBelly(Palms, Middle)); Check(h.Flinch.Whole, "it plays"); return h; }).ToArray(); var most = 0f;
                for (var i = 0; i < 150; i++) { foreach (var h in two) h.Step(); foreach (var bone in new[] { Bones.LeftElbow, Bones.LeftHand, Bones.RightElbow, Bones.RightHand }) most = Math.Max(most, (two[0].Motion.Joints.At(bone) - two[1].Motion.Joints.At(bone)).Length); }
                return most;
            }
            var rest = Apart(null); Check(rest < 0.0005f, "from rest an arm is pushed aside by " + rest + " m"); var thigh = Apart(InLimb(Bones.LeftHip, 0.4f, P3.Ahead)); Check(thigh > 0.01f, "from the thigh it goes round him, by " + thigh + " m");
        }

        static void StomachAgain()
        {
            float Bent(Reacting r) => r.Chest.Z; var h = Whole().Hit(InBelly(Palms, Middle)); h.For(1.4f); var folded = Bent(h); Check(folded > 0.5f, "he is folded: " + folded); var number = h.Flinch.Number; h.Hit(InBelly(Palms, 0.05f)); Check(h.Flinch.Whole && h.Flinch.Number != number, "it goes on for the second one");
            for (var i = 0; i < 60; i++) { h.Step(); Check(Bent(h) > folded - 0.15f, "he opens up to " + Bent(h) + " and was folded by " + folded); } h.For(0.7f); Check(h.Flinch.On && Bent(h) > 0.15f, "and he is folded for longer than by the first one alone"); h.For(2.5f); Check(!h.Flinch.On, "then it is over");
            h = Whole().Hit(InBelly(Palms, Middle)); h.For(1); h.Hit(InTrunk(1.12f, 180)); Check(h.Flinch.On && !h.Flinch.Whole, "a hole in the back"); h.For(4.6f); Check(h.Flinch.On, "gets its own time"); h.For(3.5f); Check(!h.Flinch.On, "and ends");
            h = Whole().Hit(InLimb(Bones.LeftHip, 0.4f, P3.Ahead)); h.For(1.5f); h.Hit(InBelly(Palms, Middle)); Check(h.Flinch.Whole, "a leg first, then the belly"); h.For(4.6f); Check(!h.Flinch.On, "ends with the clip");
        }

        static void StomachEnds()
        {
            foreach (var frame in new[] { 1 / 30f, 1 / 60f, 1 / 144f })
            {
                Reacting h = new Reacting(StomachClip()) { Frame = frame }.Hit(InBelly(Palms, 0.03f)), calm = new Reacting { Frame = frame }; h.For(2); Check(h.Flinch.On, "he still holds himself"); h.For(4); calm.For(6); Check(!h.Flinch.On && !h.Flinch.Whole && h.Flinch.Bows == 0 && h.Flinch.Hand(true) == null && h.Flinch.Hand(false) == null, "it is over");
                for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(h.Motion.Pose.Turn[b], calm.Motion.Pose.Turn[b]) < 0.5f, Bones.Names[b] + " stays bent");
            }
            Reacting slow = new Reacting(StomachClip()) { Frame = 1 / 30f }.Hit(InBelly(Palms, Middle)), fast = new Reacting(StomachClip()) { Frame = 1 / 144f }.Hit(InBelly(Palms, Middle));
            foreach (var part in new[] { 0.5f, 1, 1, 1 }) { slow.For(part); fast.For(part); for (var b = 0; b < Bones.Count; b++) if (!Bones.IsFinger(b)) Check(Q4.Apart(slow.Motion.Pose.Turn[b], fast.Motion.Pose.Turn[b]) < 6, Bones.Names[b] + " " + Q4.Apart(slow.Motion.Pose.Turn[b], fast.Motion.Pose.Turn[b]) + " degrees apart"); }
        }

        sealed class SaysNothing : IBodyMove   // a clip that says nothing
        {
            public string Name => StomachHit.Name; public float Seconds => 4; public bool Loops => false; public ClipKeeps Keeps => default; public IList<ClipEvent> Events => new List<ClipEvent>(); public void At(float seconds, BodyPose into) { }
        }

        static void StomachWithout()
        {
            foreach (var clip in new IBodyMove[] { null, new SaysNothing() }) { Reacting h = new Reacting(clip).Hit(InBelly(Palms, 0)), old = new Reacting().Hit(InBelly(Palms, 0)); Check(h.Flinch.On && !h.Flinch.Whole, "the poses play"); h.For(2); old.For(2); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(h.Motion.Pose.Turn[b], old.Motion.Pose.Turn[b]) < 0.01f, Bones.Names[b]); Check(h.Hands.Any(p => p != null), "and a hand is looked for"); }
            var none = new Flinch(Person(), null, StomachClip()); none.Hit(new BodyFeel(), InBelly(Palms, 0)); Check(!none.On, "without the poses nothing moves, as before");
        }

        static void StomachInPlay()
        {
            var w = new Hurting(stomach: StomachClip()); w.Hit(InBelly(Palms, Middle)).For(1); Check(w.Hurts.Flinch.Whole && w.Hurts.Searches == 0 && w.Off(true) < 0.005f && w.Off(false) < 0.005f, "both hands are there: " + w.Off(true) + " and " + w.Off(false));
            // What another thread still looks for when the belly is hit is for nobody.
            var waits = new List<Action>(); w = new Hurting(waits.Add, StomachClip()); w.Hit(InLimb(Bones.LeftHip, 0.4f, P3.Ahead)).For(0.3f); w.Hit(InBelly(Palms, Middle)).For(0.1f); waits[0](); w.For(1.5f); Check(waits.Count == 1 && w.Hurts.Flinch.Hand(false)?.Bone == Bones.Pelvis && w.Off(false) < 0.005f, "the hand is on the belly and not on the leg");
            w = new Hurting(stomach: StomachClip()) { Left = new Grip { On = true, Number = 1, At = new P3(-0.25f, 1.3f, 0.45f) } }; w.For(1); w.Hit(InBelly(Palms, Middle)).For(1); Check(w.Off(false) > 0.1f && w.Off(true) < 0.005f, "a hand that holds a part keeps it"); w.Left = new Grip(); w.For(1); Check(w.Off(false) < 0.03f, "and comes once it has let go: " + w.Off(false));
            // By the share of its way that is left after half a second: how long that way is hangs on the clip. With FromLeg it is 77%. If that were 1 it would be 51%, and for a hand that comes as from rest nothing.
            w = new Hurting(stomach: StomachClip()); w.Hit(InLimb(Bones.LeftHip, 0.4f, P3.Ahead)).For(2); w.Hit(InBelly(Palms, Middle)).Step(); var far = w.Off(false); w.For(29 / 60f); Check(w.Off(true) < 0.005f && w.Off(false) > far * 0.65f, "the hand that was free is there when he has folded, and the one at the thigh takes its time: " + w.Off(true) + " m, and " + w.Off(false) + " of " + far);
            // A shot arm is held in front of the chest. From there its hand goes straight to where it will lie, and never comes nearer to him than where it was and where it lies. By way of the clip's hand, which comes from well in front of him, it was. That it crosses the other forearm there is known: player-body.md.
            foreach (var arm in new[] { Bones.LeftShoulder, Bones.RightShoulder })
            {
                w = new Hurting(stomach: StomachClip()); w.Hit(InLimb(arm, 0.5f, P3.Ahead)).For(2); w.Hit(InBelly(Palms, Middle)); var hand = arm + 2; float Ahead() { var j = w.Motion.Joints; return (j.Turned(Bones.Pelvis).Back * (j.At(hand) - j.At(Bones.Pelvis))).Z; } var from = Ahead();
                var way = new List<float>(); for (var i = 0; i < 90; i++) { w.Step(); way.Add(Ahead()); } var most = Math.Min(from, way[89]) - way.Min();
                Check(most < 0.02f, Bones.Names[hand] + " is " + most + " m further back than where it came from and where it lies, " + way.IndexOf(way.Min()) / 60f + " s after the hit");
            }
            w = new Hurting(stomach: StomachClip()) { ClipHands = 1 }; w.Hit(InBelly(Palms, Middle)).For(1); Check(w.Off(true) > 0.1f && w.Off(false) > 0.1f, "a clip that wants the hands has them");
            w = new Hurting(stomach: StomachClip()).Lose(RightLegOff); w.For(2.5f); w.Hit(InBelly(Palms, Middle)).For(1); Check(w.Hurts.Flinch.Holds && !w.Hurts.Flinch.Whole && Math.Min(w.Off(true), w.Off(false)) < 0.02f, "who holds a stump goes on with that");
            w = new Hurting(stomach: StomachClip()); w.Hit(InBelly(Palms, Middle)).For(1); w.Lose(LeftLegOff).For(2); Check(w.Hurts.Flinch.Holds && !w.Hurts.Flinch.Whole && w.Off(false) < 0.02f, "and a leg that comes off meanwhile takes the hand: " + w.Off(false));
        }

        // As PlayerBody has it: his clips play, and the one for changing a tool takes the hands. Hurting has only a body that hangs.
        sealed class Fetching
        {
            public readonly WoundHold Hurts; public readonly Stumps Stumps = new Stumps(); public readonly BodyMotion Motion = new BodyMotion(Person()); public Tool Tool; readonly BodyFeel mFeel = new BodyFeel(); readonly BodyClips mClips = new BodyClips(OwnClips(), Person());
            public Fetching(IBodyMove stomach) { Hurts = new WoundHold(Person(), new SixPoses(), PlainGirth(), null, null, stomach); For(0.5f); }
            public Joints Step()
            {
                mClips.Step(mFeel, 1 / 60f, Push.None, Tool); var has = mClips.Shown != Tool.None; Hurts.Step(mFeel, 1 / 60f, false, Q4.None, has, Stumps, Motion, mClips.Pose, mClips.Hands, mClips.LeftFree);
                var now = new BodyInput { Seconds = 1 / 60f, Eyes = new P3(0, 1.7f, 0), View = Q4.None, Tool = has, ClipHands = mClips.Hands, LeftFree = mClips.LeftFree, ClipHead = mClips.Head, ClipLegs = mClips.Legs }; Hurts.Into(ref now); Motion.Step(mFeel, now, mClips.Pose); return Motion.Joints;
            }
            public void For(float seconds) { for (var i = (int)Math.Round(seconds * 60); i > 0; i--) Step(); }

            // How far the right hand with all its fingers is from the middle of the right thigh.
            public float FromThigh()
            {
                var j = Motion.Joints; P3 hip = j.At(Bones.RightHip), thigh = j.At(Bones.RightKnee) - hip; var least = float.MaxValue;
                for (var k = 0; k <= Bones.Fingers; k++) { var at = j.At(Bones.RightHand + k) - hip; least = Math.Min(least, (at - thigh * Math.Max(0, Math.Min(1, P3.Dot(at, thigh) / P3.Dot(thigh, thigh)))).Length); } return least;
            }
        }

        static void StomachFetches()
        {
            // A tool is behind the hip, and the whole move leaves the thighs where they are. With the arm as far forward as on the belly the hand went there through the thigh, and with the arm as the clip has it too, only a second later. On the suit a hand nearer than about 13 cm to the thigh's middle is in it.
            var wrong = new List<string>();
            foreach (var whole in new[] { true, false }) foreach (var after in new[] { 0.9f, 1.2f, 1.6f, 1.9f })
            {
                var f = new Fetching(whole ? StomachClip() : null); if (!whole) f.Stumps.Lose(Bones.LeftElbow);   // the poses would give the hole to one hand, and that one may be the left
                var blow = InBelly(Palms, whole ? Middle : 0); f.Hurts.Hole(blow.Bone, blow.At, blow.Way); f.For(after); Check(f.Hurts.Flinch.Whole == whole && f.Hurts.Flinch.Hand(true) != null, "the right hand is on it, " + after + " s after the hit" + (whole ? "" : ", with the poses"));
                f.Tool = Tool.Cutter; var least = float.MaxValue; var when = 0f; var most = 0f; Q4 last = f.Motion.Joints.Pose.Turn[Bones.RightShoulder], before = last;
                for (var i = 1; i <= 90; i++)
                {
                    var turn = f.Step().Pose.Turn[Bones.RightShoulder]; if (i > 1) most = Math.Max(most, Q4.Apart(before, turn)); before = last; last = turn; if (i < 9) continue;   // it has left the belly, where it lay near the thigh
                    var off = f.FromThigh(); if (off < least) { least = off; when = i / 60f; }
                }
                if (least < 0.125f || most > 25) wrong.Add("with a tool " + after + " s after the hit" + (whole ? "" : " and the poses") + " the hand comes within " + (least * 100).ToString("F1") + " cm of the thigh's middle, " + when.ToString("F2") + " s later, and the shoulder turns by up to " + most.ToString("F1") + " degrees in two frames");
            }
            Check(wrong.Count == 0, string.Join("; ", wrong));
        }

        static void StomachHead()
        {
            var h = Whole().Hit(InBelly(Palms, Middle)); h.For(1.2f); Check(h.Flinch.Bows > 35, "the head hangs by " + h.Flinch.Bows); h.View = Q4.About(P3.Up, 40); h.For(0.5f); Check(h.Flinch.Bows == 0 && Q4.Apart(h.Motion.Turned * h.Motion.Joints.Turned(Bones.Head), h.View) < 0.5f, "it goes where the player looks");
            var own = new Reacting(StomachClip()) { Exact = true }.Hit(InBelly(Palms, Middle)); for (var i = 0; i < 270; i++) { own.Step(); Close(own.Motion.Place + own.Motion.Turned * own.Motion.Joints.Eyes, new P3(0, 1.7f, 0), 0.001, "the own eyes"); Check(Q4.Apart(own.Motion.Turned * own.Motion.Joints.Turned(Bones.Head), Q4.None) < 0.5f, "the own head never moves"); }
        }
    }
}
