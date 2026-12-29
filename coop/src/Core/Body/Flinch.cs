// How a living player reacts to a hole: the part that was hit gives way for a moment, then the body bends around the hole and hangs there, and only later it opens again. The owner has approved six poses
// for a hole in the belly; from another side the same bend goes another way, with the same timing. The rule: docs\animation-pipeline.md, "What the mod's code works out". Which place a hand goes to: Press.cs.
// It goes on top of whatever plays, and every PC works it out from the wound's news alone.
using System;

namespace ShipCoop
{
    // A hole, as its bone sees it. At: its middle on the suit's outermost layer. Out: out of the body there. Way: the beam's.
    public struct Blow { public int Bone; public P3 At, Out, Way; }

    public sealed class Flinch
    {
        public const string Poses = "hit_belly_poses";   // the clip with the six of them, one frame apart
        static readonly float[] sWhen = { 0.27f, 0.93f, 1.93f, 3.33f, 4.73f, 6.33f };   // seconds after the hit at which each belongs
        const float Over = 7.7f, Comes = 0.5f, Takes = 0.4f;   // it is all over; how soon it is there at all; and how soon a second hole has taken over
        const float Hug = 24;                                  // degrees that both shoulders come forward to hold an arm. Without it no hand gets round the chest plate
        const float Peak = 0.06f;                              // seconds until the jerk is at its largest
        static readonly int[] sMoved = { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.LeftHip, Bones.LeftKnee, Bones.LeftFoot, Bones.RightHip, Bones.RightKnee, Bones.RightFoot, Bones.LeftCollar, Bones.RightCollar };
        const int Hips = 0, Spine = 1, Left = 4, Right = 7, Collar = 10, Joint = 12;   // where they are in that row. A leg is its hip, its knee and its foot

        readonly Joints mJoints; readonly Skeleton mBody; readonly P3[][] mKeys;   // of the approved poses: how each joint is turned, as an axis as long as the angle
        P3[][] mPlan; readonly P3[] mFrom = new P3[Joint], mNow = new P3[Joint]; float mFromMuch, mMuch, mAt = float.MaxValue, mGives, mLooks; Q4 mView; bool mSeen;
        Blow mBlow; float mBows, mBowed;   // mBowed: how far the head hung when a second hole came

        // poses: null when the clip isn't there. Then nothing ever moves.
        public Flinch(Skeleton body, IBodyMove poses)
        {
            mBody = body; mJoints = new Joints(body); if (poses == null) return; mKeys = new P3[sWhen.Length][]; var pose = new BodyPose();
            for (var k = 0; k < sWhen.Length; k++) { poses.At(k / 30f, pose); mKeys[k] = new P3[Joint]; for (var i = 0; i < Joint; i++) mKeys[k][i] = Log(pose.Turn[sMoved[i]]); }
        }

        public bool On => mAt < Over;
        public float At => mAt;                      // seconds since the hit, by the reaction's own clock
        public float Bows { get; private set; }      // degrees that the head hangs down on top of where the player looks. Not on the own body
        public int Number { get; private set; }      // another one for each hole
        public Blow Blow => mBlow;

        public void End() { mAt = float.MaxValue; mMuch = Bows = 0; }

        // A hole that has just come. One that comes while the body still reacts to another takes over from there.
        public void Hit(BodyFeel feel, Blow blow)
        {
            if (mKeys == null || Bones.Limb(blow.Bone) == 5) return;   // that kills
            Array.Copy(mNow, mFrom, Joint); mFromMuch = On ? mMuch : 0; mBowed = Bows; mBlow = blow; mAt = 0; mSeen = false; mLooks = 1; Number++; mPlan = Plan(feel, blow, out mBows);
        }

        // ---- Where the body goes

        // Bends the approved poses round this hole.
        P3[][] Plan(BodyFeel feel, Blow blow, out float bows)
        {
            var plan = new P3[sWhen.Length][]; var limb = Bones.Limb(blow.Bone); var hang = Hanging(feel); bows = limb == 0 ? 1 : 0.5f;
            var stood = mBody.SkinAt[blow.Bone] + mBody.SkinTurned[blow.Bone] * blow.At; var line = mBody.SkinAt[Bones.Spine1].Z; var round = limb == 0 ? (float)Math.Atan2(stood.X, stood.Z - line) : limb == 3 ? -0.9f : limb == 4 ? 0.9f : limb == 1 ? -0.25f : 0.25f;
            float front = Math.Max(0, (float)Math.Cos(round)), side = Math.Abs((float)Math.Sin(round)), back = Math.Max(0, -(float)Math.Cos(round)), sum = front + side + back;
            var much = (front + side * feel.HoleSide + back * feel.HoleBack) / sum * feel.HoleFold; var tips = (front + side * 0.5f + back * 0.4f) / sum * feel.HoleFold; var legs = (front + side * 0.65f) / sum * Math.Min(1, feel.HoleFold);
            // High in the chest nobody folds over: there the upper back takes most of it, and less of it.
            var high = limb != 0 ? 0.3f : Math.Max(0, Math.Min(1, (stood.Y - mBody.SkinAt[Bones.Spine1].Y) / (mBody.SkinAt[Bones.Neck1].Y - mBody.SkinAt[Bones.Spine1].Y))); var less = 1 - 0.55f * Smooth((high - 0.4f) / 0.4f); much *= less; tips *= less; legs *= less;
            if (limb == 3 || limb == 4) { much *= 0.45f; tips *= 0.4f; legs = 0.35f; } else if (limb != 0) { much *= 0.8f; legs = 0.6f; }
            if (back > 0) bows *= 1 - Math.Min(1, back / sum * 1.3f);

            var mean = new P3[Joint]; for (var k = 1; k < 5; k++) for (var i = 0; i < Joint; i++) mean[i] += mKeys[k][i] * 0.25f;
            var hurt = limb == 1 ? Left : limb == 2 ? Right : -1; var shin = hurt >= 0 && Bones.Worked(blow.Bone) != sMoved[hurt]; var inward = hurt == Left ? 1 : -1;
            for (var k = 0; k < sWhen.Length; k++)
            {
                var p = plan[k] = new P3[Joint]; var key = mKeys[k]; p[Hips] = Turned(key[Hips], round) * tips;
                for (var i = 0; i < 3; i++) p[Spine + i] = Turned(key[Spine + i], round) * (much * (1 + (high - 0.3f) * (i - 1)));
                for (var i = Left; i < Collar; i++) p[i] = P3.Mix(hang[i], key[i], legs);
                if (limb == 3 || limb == 4) { p[Collar] = new P3(0, Hug, 0) * sHeld[k]; p[Collar + 1] = new P3(0, -Hug, 0) * sHeld[k]; }
                // The legs go to the side that he bends to, and trail behind him when he arches.
                foreach (var first in new[] { Left, Right }) { p[first] += new P3(back / sum * 38, 0, -(float)Math.Sin(round) * -14 * side / sum) * sHeld[k]; p[first + 1] += new P3(back / sum * 20, 0, 0) * sHeld[k]; }
                if (hurt < 0) continue;
                var drifts = 0.3f;   // the leg that was hit is drawn up, and still never quite holds still
                p[hurt] = P3.Mix(hang[hurt], new P3(shin ? -84 : -76, 0, inward * 6), sDrawn[k]) + (key[hurt] - mean[hurt]) * drifts; p[hurt + 1] = P3.Mix(hang[hurt + 1], new P3(shin ? 104 : 88, 0, 0), sDrawn[k]) + (key[hurt + 1] - mean[hurt + 1]) * drifts;
            }
            return plan;
        }
        static readonly float[] sHeld = { 0.25f, 0.9f, 1, 1, 0.95f, 0.45f }, sDrawn = { 0.25f, 0.9f, 1, 1, 0.8f, 0.2f };   // how much of it there is at each of the six times; and how far a leg that was hit is drawn up

        // A bend forward as one towards that side: 0 is ahead, and it goes round by the right.
        static P3 Turned(P3 bend, float round) { float c = (float)Math.Cos(round), s = (float)Math.Sin(round); return new P3(bend.X * c + bend.Z * s, bend.Y, -bend.X * s + bend.Z * c); }

        P3[] Hanging(BodyFeel feel) { var pose = new BodyPose(); pose.Copy(mBody.Standing); Legs.Hang(feel, pose); var hang = new P3[Joint]; for (var i = Left; i < Collar; i++) hang[i] = Log(pose.Turn[sMoved[i]]); return hang; }

        internal static P3 Log(Q4 q) { return new P3(q.X, q.Y, q.Z).Unit * (q.W < 0 ? -q.Angle : q.Angle); }
        internal static Q4 Exp(P3 v) { var far = v.Length; return far < 1e-4f ? Q4.None : Q4.About(v * (1 / far), far); }
        public static float Smooth(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        // Between the poses on a curve that goes through each without stopping there: nothing holds quite still in space.
        P3 Between(int joint, float at)
        {
            var k = 0; while (k < sWhen.Length - 2 && at > sWhen[k + 1]) k++; float from = sWhen[k], long_ = sWhen[k + 1] - from, t = Math.Max(0, Math.Min(1, (at - from) / long_));
            P3 Slope(int i) => i == 0 || i == sWhen.Length - 1 ? new P3() : (mPlan[i + 1][joint] - mPlan[i - 1][joint]) * (1 / (sWhen[i + 1] - sWhen[i - 1]));
            float t2 = t * t, t3 = t2 * t; return mPlan[k][joint] * (2 * t3 - 3 * t2 + 1) + Slope(k) * ((t3 - 2 * t2 + t) * long_) + mPlan[k + 1][joint] * (-2 * t3 + 3 * t2) + Slope(k + 1) * ((t3 - t2) * long_);
        }

        // How the body will stand while a hand is on the hole: at the last five of the six times, as it leaves about then. calm: how it stands otherwise.
        // motion: knows where the hand with the tool is, if there is one.
        public Joints[] Stands(BodyPose calm, BodyMotion motion, bool tool)
        {
            var stands = new Joints[mPlan == null ? 0 : sWhen.Length - 1]; for (var k = 0; k < stands.Length; k++) { var pose = new BodyPose(); pose.Copy(calm); for (var i = 0; i < Joint; i++) pose.Turn[sMoved[i]] = Exp(mPlan[k + 1][i]); stands[k] = new Joints(mBody); stands[k].Set(pose); if (tool) motion.HoldTool(stands[k]); }
            return Plans = stands;
        }

        public Joints[] Plans { get; private set; }   // for the bench: as Stands gave them last

        // The hands, as Presses.Find has them for this hole: the right one first. Said a moment later is early enough.
        // The arm with a tool in it needs nothing: it lies on that side of the body already, and pressing would bring it 2 cm nearer to a hole there at most.
        Press[] mHands; int mHandsOf; public void Lead(int number, Press[] hands) { mHands = hands; mHandsOf = number; }
        public Press Hand(bool right) { var h = On && mHands != null && mHandsOf == Number ? mHands[right ? 0 : 1] : null; if (h == null || mAt < h.Since) return null; h.Lets = mAt >= h.Until; return h; }

        // ---- In each frame

        // Changes the pose that plays. used: the player pushes, brakes or turns the body, and that goes first. view: where they look.
        public void Step(BodyFeel feel, float seconds, bool used, Q4 view, BodyPose pose)
        {
            if (!On) { Bows = 0; return; }
            mAt += seconds * feel.HoleSpeed; if (!On) { End(); return; }
            mGives = Toward(mGives, used ? 1 : 0, seconds / 0.5f); if (!mSeen) { mSeen = true; mView = view; } if (Q4.Apart(mView, view) > 10) mLooks = Math.Max(0, mLooks - seconds / 0.35f);
            var takes = Smooth(mAt / Takes); mMuch = mFromMuch + (Smooth(mAt / Comes) * (1 - Smooth((mAt - sWhen[5]) / (Over - sWhen[5]))) - mFromMuch) * (mFromMuch > 0 ? takes : 1);
            for (var i = 0; i < Joint; i++)
            {
                mNow[i] = Between(i, mAt); if (mFromMuch > 0) mNow[i] = P3.Mix(mFrom[i], mNow[i], takes);
                var much = mMuch * (i == Hips || (i >= Left && i < Collar) ? 1 - 0.65f * Smooth(mGives) : 1); pose.Turn[sMoved[i]] = Q4.Mix(pose.Turn[sMoved[i]], Exp(mNow[i]), much);
            }
            Bows = (mBowed * (1 - Smooth(mAt / 0.8f)) + feel.HoleBow * mBows * Smooth((mAt - 0.1f) / 0.8f) * (1 - Smooth((mAt - feel.HoleBowFor) / 1.2f))) * Smooth(mLooks);
            Jerk(feel, pose);
        }

        // What was hit gives way along the beam, at once and only for a moment: a gunshot, not a blow.
        void Jerk(BodyFeel feel, BodyPose pose)
        {
            var much = mAt / Peak * (float)Math.Exp(1 - mAt / Peak) * feel.HoleJerk; if (much < 0.05f) return;
            mJoints.Set(pose); var limb = Bones.Limb(mBlow.Bone); var way = (mJoints.Turned(mBlow.Bone) * mBlow.Way).Unit; var hole = mJoints.At(mBlow.Bone) + mJoints.Turned(mBlow.Bone) * mBlow.At;
            if (limb != 0) { var first = limb == 1 ? Bones.LeftHip : limb == 2 ? Bones.RightHip : limb == 3 ? Bones.LeftShoulder : Bones.RightShoulder; mJoints.Turn(first, Q4.About(P3.Cross((hole - mJoints.At(first)).Unit, way), much)); }
            else
            {
                // The place that was hit goes with the beam and the shoulders stay behind; beside the middle it also turns the chest.
                var axis = P3.Cross(P3.Up, way); mJoints.Turn(Bones.Spine1, Q4.About(axis, much * 0.5f)); mJoints.Turn(Bones.Spine3, Q4.About(axis, -much * 0.7f));
                var off = hole - mJoints.At(Bones.Spine2); mJoints.Turn(Bones.Spine2, Q4.About(P3.Up, Math.Max(-1, Math.Min(1, P3.Cross(off, way).Y / 0.2f)) * much * 0.6f));
            }
            pose.Copy(mJoints.Pose);
        }

        static float Toward(float at, float to, float by) { return at < to ? Math.Min(to, at + by) : Math.Max(to, at - by); }
    }
}
