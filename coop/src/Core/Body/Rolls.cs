// How a player's body goes along with a roll. The turning itself is the game's, and hips and legs follow it by themselves (Hips and Legs in BodyMotion.cs): the head goes ahead and the boots come last. Here is the rest of it:
// he starts it himself, or he looks like a figure on a spit: chest and hips lean into it, most of all at first. The arms come later: each keeps its direction for a moment, and then sweeps the other way. The one on that side floats up, the other one comes in front of the belly, and the legs trail a bit more.
// All of it is slow, as the game's roll is: after a second it has turned the view by 9 degrees, and after four by 140. While it lasts the arms drift. Each limb is a weight on a spring, so it comes in its turn, and when the roll ends it goes on past where it was and settles in about two seconds.
// It goes on top of whatever plays, a thrust too. Every PC works it out from the thrusters, which it is told of anyway. The rule: docs\animation-pipeline.md, "What the mod's code works out".
using System;

namespace ShipCoop
{
    public sealed class Rolls
    {
        // In degrees, for a roll to the right. To the left it is the mirror image.
        const float Leans = 3, Twists = 1, HipsGo = 4;                 // each of the three joints of the spine, and the hips
        const float ToolTwists = 1.5f;                                    // with a tool in the hand the upper two turn that shoulder forward instead, each by so much: the hand stays where the view has it, and its forearm would be in the belly
        const float Floats = 26, FloatsAhead = 8, FloatsBent = 12;     // the arm on the side that the head goes to: outward, forward, and at the elbow
        const float Crosses = 3, CrossesAhead = 10, CrossesBent = 3, CrossesIn = 24;   // the other one: inward, forward, at the elbow, and how far the upper arm turns about itself
        const float Room = 0.035f;                                     // metres that the pack goes down the back while the chest leans, or its upper end would be in the helmet: that stays where the view has it
        const float Begins = 1.4f;                                     // seconds: how soon the bit more at the start (sStarts) is gone
        const float Ahead = 7, Bends = 5;                              // how far a drifting arm goes to and fro, and its elbow, besides what sSways has
        const float Trails = 8, Tucks = 8;                             // both legs, to the side that the head goes to, and how much further the knees bend

        const int Chest = 0, RightArm = 1, LeftArm = 2, RightLeg = 3, LeftLeg = 4, Hips = 5, All = 6;
        static readonly float[] sPull = { 4.2f, 2.9f, 2.7f, 3.2f, 2.9f, 5 }, sDamping = { 0.85f, 0.75f, 0.75f, 0.65f, 0.65f, 0.85f }, sEvery = { 3.7f, 5.2f, 4.8f, 5.9f, 6.3f, 4.3f };   // 1/s; 1 is without swinging back; seconds for once there and back
        static readonly float[] sStarts = { 0.25f, 0.55f, 0.45f, 0.2f, 0.2f, 1.3f }, sSways = { 0.07f, 0.22f, 0.3f, 0.15f, 0.15f, 0.07f };   // how much more of it there is at the start, and how much of it comes and goes while the roll lasts, each part in its own time
        static readonly float[] sPullAfter = { 3, 2.7f, 2.5f, 2.6f, 2.4f, 2.8f }, sDampingAfter = { 0.7f, 0.42f, 0.42f, 0.45f, 0.45f, 0.7f };   // when it is over: slower, and further past where it was
        const int Tried = 7, Spots = 14; const float Each = 0.2f, Less = 0.004f, Gives = 0.5f, Spare = 0.01f;   // so many shares of it are tried for an arm, from none of it to 1.4 times as much; how many metres in the suit count like doing none of it; the seconds from all of it to none; and so many metres it keeps from the suit where the clip does
        const float Small = 1 / 120f; static readonly int[] sIn = { Bones.Pelvis, Bones.LeftHip, Bones.RightHip }, sSpine = { Bones.Spine1, Bones.Spine2, Bones.Spine3 };

        readonly Joints mJoints, mWas; readonly float[] mAt = new float[All], mSpeed = new float[All], mShare = { 1, 1 }, mGoal = { 1, 1 }, mDeep = new float[Spots]; readonly float[][] mClear = { new float[Spots], new float[Spots] }; float mTime, mSince, mTool; bool mLeft; int mTo; float mKept;   // mSince: seconds since this roll began. mTool: how far that shoulder is forward for a tool. mTo: which way it goes. mAt, 1: all the way to the right, -1: to the left. mShare: how much of it each arm does, the right one first, and mGoal: where that goes. mClear: how deep each spot of it may be in the suit
        public Rolls(Skeleton body) { mJoints = new Joints(body); mWas = new Joints(body); }

        public void End() { Array.Clear(mAt, 0, All); Array.Clear(mSpeed, 0, All); mShare[0] = mShare[1] = mGoal[0] = mGoal[1] = 1; mTime = mSince = 0; mTo = 0; }
        public bool On { get { for (var i = 0; i < All; i++) if (Math.Abs(mAt[i]) > 0.002f || Math.Abs(mSpeed[i]) > 0.01f) return true; return false; } }

        // How far an arm with a tool goes out with the trunk, in degrees. The view holds that arm, so when he leans to the left the belly would swing into it. To the right it swings away.
        public float ToolOut => Math.Max(0, -Leans * 3 * mAt[Chest] - HipsGo * mAt[Hips]);

        public float Slides => Room * Math.Min(1, Soft(mAt[Chest]));   // as Thud has it

        // Changes the pose that plays. girth: the map of the suit, so that no arm goes further into it than the clip has it, where there is any other way. Null: nobody looks.
        // shown: the body as it was drawn last. Hips and legs swing after the clip has been read, by 9 cm at a thigh, so an arm that looked at the clip's legs would lie in the real ones. Null: the clip's.
        // tool: there is one in the right hand. That arm isn't ours then.
        // kept: 0 to 1, how far a clip needs the hands where it has them: on a tool that is being changed, or on the collar. The arms only go along with the chest then.
        public void Step(float seconds, Push push, BodyPose pose, Girth girth, Joints shown = null, bool tool = false, float kept = 0)
        {
            mKept = Math.Max(0, Math.Min(1, kept));
            var to = (push & Push.RollRight) != 0 ? 1 : (push & Push.RollLeft) != 0 ? -1 : 0; if (to == 0 && !On) { End(); return; }
            if (to != 0) mLeft = to < 0; if (to != 0 && to != mTo) mSince = 0; mTo = to; mTool += Math.Max(-seconds / Gives, Math.Min(seconds / Gives, (tool ? 1 : 0) - mTool)); var steps = Math.Max(1, (int)Math.Ceiling(seconds / Small)); var h = seconds / steps;
            for (var s = 0; s < steps; s++)
            {
                mTime += h; mSince += h; var first = (float)Math.Exp(-mSince / Begins);
                for (var i = 0; i < All; i++)
                {
                    var k = As(i, mLeft); var goal = to * (1 + sStarts[k] * first + sSways[k] * Wave(mTime / sEvery[k] + k * 0.3f)); float pull = to == 0 ? sPullAfter[k] : sPull[k], damping = to == 0 ? sDampingAfter[k] : sDamping[k];
                    mSpeed[i] += (pull * pull * (goal - mAt[i]) - 2 * damping * pull * mSpeed[i]) * h; mAt[i] += mSpeed[i] * h;
                }
            }

            var j = mJoints; j.Set(pose); for (var arm = 0; arm < 2 && girth != null; arm++) { Deep(girth, j, j, arm, mClear[arm]); for (var i = 0; i < Spots; i++) mClear[arm][i] = Math.Max(-Spare, Math.Min(Less, mClear[arm][i])); }   // no deeper than the clip has it, and out of the suit where the clip isn't
            j.Turn(Bones.Pelvis, Q4.About(P3.Ahead, -HipsGo * mAt[Hips]));
            foreach (var b in sSpine) j.Turn(b, Q4.About(P3.Ahead, -Leans * mAt[Chest]) * Q4.About(P3.Up, P3.Mix(new P3(Twists * mAt[Chest], 0, 0), new P3(b == Bones.Spine1 ? 0 : -ToolTwists * Soft(mAt[Chest]), 0, 0), mTool).X));
            mWas.Set(j.Pose); for (var limb = LeftLeg; limb >= RightArm; limb--) Moves(girth, shown ?? j, limb, seconds);
            pose.Copy(j.Pose);
        }

        static int As(int part, bool left) => !left || part == Chest || part == Hips ? part : part % 2 == 1 ? part + 1 : part - 1;   // to the left the two sides change places
        static float Wave(float at) => (float)Math.Sin(2 * Math.PI * at);

        // An arm does as much of it as leaves it the most room. Less isn't always better: the chest leans in any case and takes the arm along, and then the way out can be the free one, away from the pouch on a thigh, even further than usual.
        // It goes there within half a second and not at once, or the arm would snap. What it has it keeps until something else is clearly better.
        void Moves(Girth girth, Joints shown, int limb, float seconds)
        {
            var arm = limb - RightArm; if (arm > 1 || girth == null) { Limb(limb, 1); return; }
            float best = 1, least = float.MaxValue;
            for (var k = Tried; k >= 0; k--)
            {
                var share = k * Each; Limb(limb, share); Deep(girth, mJoints, shown, arm, mDeep); var over = 0f; for (var i = 0; i < Spots; i++) over = Math.Max(over, mDeep[i] - mClear[arm][i]);
                over += Less * Math.Abs(1 - share) - (over > 0 && share == mGoal[arm] ? Less : 0); if (over < least) { least = over; best = share; }
            }
            mGoal[arm] = best; mShare[arm] += Math.Max(-seconds / Gives, Math.Min(seconds / Gives, best - mShare[arm])); Limb(limb, mShare[arm]);
        }

        // Puts a limb where it belongs, from where the clip has it.
        void Limb(int limb, float share)
        {
            var j = mJoints; int first = limb == RightArm ? Bones.RightShoulder : limb == LeftArm ? Bones.LeftShoulder : limb == RightLeg ? Bones.RightHip : Bones.LeftHip, second = first + 1; j.Pose.Turn[first] = mWas.Pose.Turn[first]; j.Pose.Turn[second] = mWas.Pose.Turn[second]; j.Update(first);
            if (limb < RightLeg)
            {
                // k: which way the arm itself is out, and not which key is held: the drift changes over where there is none of it, or the arm would jump when he turns back.
                // stays: while the chest is already over and the arm isn't yet, it keeps its direction, or the chest would press the hand into the thigh.
                share *= 1 - mKept; var side = limb == RightArm ? 1 : -1; var k = As(limb, mAt[limb] < 0); var drifts = Soft(mAt[limb]) * share; var stays = Math.Max(0, side * (Leans * 3 * mAt[Chest] + HipsGo * mAt[Hips]) - (Leans * 3 + HipsGo) * Math.Max(0, side * mAt[limb]));
                Arm(j, first, side * mAt[limb] * share, stays * (1 - mKept), Ahead * Wave(mTime / (sEvery[k] * 1.3f) + k * 0.45f) * drifts, Bends * Wave(mTime / (sEvery[k] * 0.8f) + k * 0.7f) * drifts); return;
            }
            j.Turn(first, Q4.About(P3.Ahead, Trails * mAt[limb] * share + HipsGo * mAt[Hips])); j.Pose.Turn[second] = (Q4.About(P3.Right, BodyPose.Knee(j.Pose.Turn[second].AngleAbout(P3.Right), Tucks * Soft(mAt[limb]) * share)) * j.Pose.Turn[second]).Unit; j.Update(second);
        }

        // much: above 0 it floats up, below it comes in front: the upper arm turns about itself, so the forearm swings before the belly. more: how much further out it is, ahead and bends: what it drifts by, in degrees.
        static void Arm(Joints j, int first, float much, float more, float ahead, float bends)
        {
            var side = first == Bones.RightShoulder ? 1 : -1; var soft = Soft(much); j.Turn(first, Q4.About(P3.Ahead, side * ((much > 0 ? Floats : Crosses) * much + more)) * Q4.About(P3.Right, -(much > 0 ? FloatsAhead : CrossesAhead) * soft - ahead));
            P3 upper = j.At(first + 1) - j.At(first), fore = j.At(first + 2) - j.At(first + 1), hinge = P3.Cross(upper, fore); if (hinge.Length > 0.01f * upper.Length * fore.Length) j.Turn(first + 1, Q4.About(hinge.Unit, (much > 0 ? FloatsBent : CrossesBent) * soft + bends));
            if (much < 0) j.Turn(first, Q4.About(upper.Unit, side * CrossesIn * soft));
        }

        // From 0 to 1 whichever side it goes to, and flat where it changes sides, or what depends on it would turn round at once.
        static float Soft(float much) { much = Math.Abs(much); return 1.15f * much * much / (much + 0.15f); }

        // How deep a forearm and its hand are in the trunk and the thighs, at each of these spots: along the forearm, the palm, and the last joints of the first and the third finger in that row, as they are: a thrust has fists. arm: 0 the right one, 1 the left one. shown: whose trunk and thighs. The arm hangs on its chest as it does on j's.
        static void Deep(Girth girth, Joints j, Joints shown, int arm, float[] into)
        {
            var first = arm == 0 ? Bones.RightShoulder : Bones.LeftShoulder; P3 elbow = j.At(first + 1), wrist = j.At(first + 2), along = j.Turned(first + 2) * P3.Right * (arm == 0 ? 1 : -1); var n = 0;
            P3 chest = j.At(Bones.Spine3), there = shown.At(Bones.Spine3); Q4 back = j.Turned(Bones.Spine3).Back, turned = shown.Turned(Bones.Spine3);
            void Look(P3 at, float thick) { var deep = -1f; at = there + turned * (back * (at - chest)); foreach (var part in sIn) deep = Math.Max(deep, girth.Depth(shown, part, at) + thick); into[n++] = deep; }
            for (var i = 0; i < Girth.Shares.Length; i++) Look(P3.Mix(elbow, wrist, Girth.Shares[i]), girth.Sleeve[i]); Look(wrist + along * 0.09f, 0.035f);
            for (var finger = first + 3; finger <= first + 9; finger += 6)
            {
                var at = wrist; var turn = j.Turned(first + 2); for (var k = 0; k < 4; k++) { at += turn * (k < 3 ? j.Body.From[finger + k] : j.Body.From[finger + 2] * 0.8f); if (k < 3) turn = turn * j.Pose.Turn[finger + k]; if (k > 0) Look(at, 0.012f); }
            }
        }
    }
}
