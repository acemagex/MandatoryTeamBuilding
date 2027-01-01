// How a living player reacts to a hole: the part that was hit gives way for a moment, then the body bends around the hole and hangs there, and only later it opens again. The owner has approved six poses
// for a hole in the belly; from another side the same bend goes another way, with the same timing. The rule: docs\animation-pipeline.md, "What the mod's code works out". Which place a hand goes to: Press.cs.
// A hole in the front of the belly, where the hands of the whole move for it lie, gets that instead: StomachHit.cs.
// The same for a limb that is off (Lose): he bends over what is left of it and holds it until somebody has closed it. How the limb and the hand go: StumpHold.cs.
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
        const float Over = 7.7f, Comes = 0.35f, Takes = 0.4f;   // it is all over; how soon it is there at all; and how soon a second hole has taken over
        const float Hug = 24;                                  // degrees that both shoulders come forward to hold an arm. Without it no hand gets round the chest plate. With a tool there is no such hand, and the arm that has it would be in the belly
        const float Twists = 26;                               // degrees that the chest turns to a leg that the hand from the other side holds. Turned by 10 that arm goes through the belly, and no hand finds a place
        const float Clears = 40;                               // degrees further forward that the arm whose hand holds the wound begins and ends, when he is bent as far as in the approved poses. From and to where the clip has it, the forearm went 5 cm into the belly
        const float Passes = 35;                               // degrees further out that the right arm goes while it reaches for a tool, bent as far by the whole move for the belly. That one leaves the legs where they are, so the thigh is between the belly and the place behind the hip. With the arm further forward the hand went 9 cm into it, and with the arm as the clip has it nearly as far, a second later. In the poses the thigh is out of the way
        const float Peak = 0.06f;                              // seconds until the jerk is at its largest
        static readonly int[] sMoved = { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.LeftHip, Bones.LeftKnee, Bones.LeftFoot, Bones.RightHip, Bones.RightKnee, Bones.RightFoot, Bones.LeftCollar, Bones.RightCollar };
        const int Hips = 0, Spine = 1, Left = 4, Right = 7, Collar = 10, Joint = 12;   // where they are in that row. A leg is its hip, its knee and its foot

        readonly Joints mJoints; readonly Skeleton mBody; readonly P3[][] mKeys;   // of the approved poses: how each joint is turned, as an axis as long as the angle
        P3[][] mPlan; readonly P3[] mFrom = new P3[Joint], mNow = new P3[Joint]; float mFromMuch, mMuch, mAt = float.MaxValue, mGives, mLooks; Q4 mView; bool mSeen;
        Blow mBlow; bool mBusy; float mBows, mBowed;   // mBusy: with a tool in the right hand none comes to an arm that was hit. mBowed: how far the head hung when a second hole came
        float mTime, mSince;               // seconds since the hit, for the breath and the head: mAt goes back and forth while he holds a stump. And since this began, in which it takes over from what was there before
        Stump mStump; bool mClosed, mBack; float mRate = 1; readonly P3[] mMore = new P3[2]; float mLifts; readonly float[] mFree = new float[2]; float mPasses;   // mMore: how much further the hip and the knee of a leg that is off go, and mLifts: how far that has come. mFree: how far each arm is brought forward, the right one first, and mPasses: the right one further out
        Blow mShot; float mShotAt = float.MaxValue;   // a hole that came while he holds a stump
        readonly StomachHit mStomach; bool mWhole; readonly bool[] mLeads = new bool[2];   // the whole move for the belly, or null without its clip. mWhole: it plays, and not the poses. mLeads: the hand has set out for something since he was calm, the right one first

        // poses: null when the clip isn't there. Then nothing ever moves. stomach: the whole move for the belly. Without it a hole there gets the poses, too. girth: of the whole suit, for that move alone.
        public Flinch(Skeleton body, IBodyMove poses, IBodyMove stomach = null, Girth girth = null)
        {
            mBody = body; mJoints = new Joints(body); if (poses == null) return; if (stomach != null) mStomach = new StomachHit(body, stomach, girth); mKeys = new P3[sWhen.Length][]; var pose = new BodyPose();
            for (var k = 0; k < sWhen.Length; k++) { poses.At(k / 30f, pose); mKeys[k] = new P3[Joint]; for (var i = 0; i < Joint; i++) mKeys[k][i] = Log(pose.Turn[sMoved[i]]); }
        }

        public bool Knows => mKeys != null;          // the poses are there. Without them nothing moves
        public bool On => mAt < Ends;
        public bool Whole => On && mWhole;           // the whole move for the belly plays, and leads the hands itself: there is no place to look for
        float Ends => mWhole ? mStomach.Over : Over;
        public float At => mAt;                      // seconds since the hit, by the reaction's own clock
        public float Bows { get; private set; }      // degrees that the head hangs down on top of where the player looks, or up below 0. Not on the own body
        public int Number { get; private set; }      // another one for each hole
        public Blow Blow => mBlow;

        public void End() { mAt = mShotAt = float.MaxValue; mWhole = mLeads[0] = mLeads[1] = false; mMuch = Bows = mFree[0] = mFree[1] = mPasses = 0; mStump = new Stump(); }

        // A hole that has just come. One that comes while the body still reacts to another takes over from there.
        // right, left: which hands are there and have nothing else to do. False: the hands have nothing to do for it.
        public bool Hit(BodyFeel feel, Blow blow, bool tool = false, bool right = true, bool left = true)
        {
            if (mKeys == null || Bones.Limb(blow.Bone) == 5) return false;   // that kills
            if (Holds) { mShot = blow; mShotAt = 0; return false; }   // who holds a stump doesn't let go for a hole: the part that was hit gives way, and that's all
            right &= !tool; mStump = new Stump(); mBusy = tool; var whole = mStomach != null && mStomach.Fits(blow, right, left); var goesOn = whole && Whole; var busy = Bones.IsLeg(mBlow.Bone) ? StomachHit.FromLeg : 1; Starts(feel, blow, false, whole); if (whole) Lead(Number, mStomach.Hands(Number, right, left, mLeads[0] ? busy : StomachHit.Quick, mLeads[1] ? busy : StomachHit.Quick, goesOn)); return true;
        }

        // A limb that has just come off, as Stumps gives it.
        // again: it is no news, but this body is, or a hand has become free for it. Then he holds it without a jolt, and from how he stands.
        public bool Lose(BodyFeel feel, Stump stump, bool tool = false, bool again = false)
        {
            if (mKeys == null || stump.Bone <= 0) return false; mStump = stump; mBusy = tool; mClosed = mBack = false; mRate = again && On && mAt > Far ? 0 : 1;
            var back = mBody.SkinTurned[stump.Bone].Back; Starts(feel, new Blow { Bone = stump.Bone, At = stump.At, Out = stump.Normal.Unit, Way = back * (Bones.IsLeg(stump.Bone) ? P3.Ahead : P3.Up) }, again); return true;   // it jolts away from the body: up is outward for an arm, as the skin was fitted with the arms out
        }

        // Somebody has closed it. The body opens again from where it is, and then the hand leaves.
        public void Closed() { mClosed = true; }
        public bool Holds => On && mStump.Bone > 0 && !mClosed;
        public float LegsStay => On && Bones.IsLeg(mStump.Bone) ? mMuch : 0;   // how far the legs stay as they are here, whatever the body does: a hand holds one of them

        void Starts(BodyFeel feel, Blow blow, bool again = false, bool whole = false)
        {
            Array.Copy(mNow, mFrom, Joint); mFromMuch = On ? mMuch : 0; mBlow = blow; mSince = 0; mMore[0] = mMore[1] = new P3(); mLifts = 0; Number++; var bows = 0f; if (!whole) mPlan = Plan(feel, blow, out bows); var stays = whole && Whole; mWhole = whole; if (again && On) return;   // the clocks go on, or he would open up and bend once more
            mAt = stays ? Math.Min(mAt, StomachHit.Folded) : 0; mTime = again ? Calm : 0; mBowed = again ? 0 : Bows; mBows = again ? 0 : bows; mShotAt = float.MaxValue; mSeen = false; mLooks = 1;
        }
        const float Calm = 10;   // seconds after which a jolt and a hanging head are long over

        // How fast the clock goes. While he holds a stump it swings there and back between two of the approved poses, in about 10 s, and it turns round slowly: so nothing stops, and all that comes is within what the hand was tried for.
        const float Early = 2.4f, Far = 3.9f, Swings = 0.5f, Turns = 0.5f;
        float Rate(float seconds)
        {
            if (mStump.Bone <= 0) return 1; if (mClosed) return mRate = Toward(mRate, mAt < sWhen[4] ? 1.6f : 1, seconds * 3); if (mAt < sWhen[2] && !mBack) return mRate;
            if (mAt > Far) mBack = true; else if (mAt < Early) mBack = false; return mRate = Toward(mRate, mBack ? -Swings : Swings, seconds * Turns);
        }

        // ---- Where the body goes

        // Bends the approved poses round this hole.
        P3[][] Plan(BodyFeel feel, Blow blow, out float bows)
        {
            var plan = new P3[sWhen.Length][]; var limb = Bones.Limb(blow.Bone); var hang = Hanging(feel); bows = limb == 0 ? 1 : 0.5f;
            var stood = mBody.SkinAt[blow.Bone] + mBody.SkinTurned[blow.Bone] * blow.At; var line = mBody.SkinAt[Bones.Spine1].Z; var round = limb == 0 ? (float)Math.Atan2(stood.X, stood.Z - line) : limb == 3 ? -0.9f : limb == 4 ? 0.9f : limb == 1 ? -0.25f : 0.25f; if (mBusy && mStump.Bone > 0 && !Bones.IsLeg(mStump.Bone)) round = 0;   // the arm with the tool points where he looks, so a body that bends to the side bends into it
            float front = Math.Max(0, (float)Math.Cos(round)), side = Math.Abs((float)Math.Sin(round)), back = Math.Max(0, -(float)Math.Cos(round)), sum = front + side + back;
            var much = (front + side * feel.HoleSide + back * feel.HoleBack) / sum * feel.HoleFold; var tips = (front + side * 0.5f + back * 0.4f) / sum * feel.HoleFold; var legs = (front + side * 0.65f) / sum * Math.Min(1, feel.HoleFold);
            // High in the chest nobody folds over: there the upper back takes most of it, and less of it.
            var high = limb != 0 ? 0.3f : Math.Max(0, Math.Min(1, (stood.Y - mBody.SkinAt[Bones.Spine1].Y) / (mBody.SkinAt[Bones.Neck1].Y - mBody.SkinAt[Bones.Spine1].Y))); var less = 1 - 0.55f * Smooth((high - 0.4f) / 0.4f); much *= less; tips *= less; legs *= less;
            var hurt = limb == 1 ? Left : limb == 2 ? Right : -1; var shin = hurt >= 0 && Bones.Worked(blow.Bone) != sMoved[hurt]; var inward = hurt == Left ? 1 : -1; var off = mStump.Bone > 0; var pulls = shin && !off;
            if (limb == 3 || limb == 4) { much *= off ? 0.6f : 0.45f; tips *= 0.4f; legs = 0.35f; } else if (limb != 0) { much *= off ? 0.95f : shin ? 1.1f : 0.8f; legs = pulls ? 0.4f : 0.6f; if (pulls) bows = 1; }   // over a stump he bends further than round a hole. Over a shin he folds further and looks down at it, or no hand gets near. The other leg stays lower then, as the other hand comes down to it
            var after = back / sum; var turns = after * (stood.X >= 0 && !mBusy ? 6 : -6);   // to the side whose hand goes round to a hole in the back
            if (back > 0) bows *= 1 - Math.Min(1, back / sum * 1.3f);

            var mean = new P3[Joint]; for (var k = 1; k < 5; k++) for (var i = 0; i < Joint; i++) mean[i] += mKeys[k][i] * 0.25f;
            for (var k = 0; k < sWhen.Length; k++)
            {
                var p = plan[k] = new P3[Joint]; var key = mKeys[k]; p[Hips] = Turned(key[Hips], round) * tips;
                for (var i = 0; i < 3; i++) p[Spine + i] = Turned(key[Spine + i], round) * (much * (1 + (high - 0.3f) * (i - 1))) + new P3(0, turns, 0) * sHeld[k];
                if (Bones.IsLeg(mStump.Bone) && mStump.Right != (limb == 2)) for (var i = 0; i < 3; i++) p[Spine + i] += new P3(0, (limb == 2 ? Twists : -Twists) / 3, 0) * sHeld[k];
                for (var i = Left; i < Collar; i++) p[i] = P3.Mix(hang[i], key[i], legs + after * 0.55f * sFloats[k]);
                if ((limb == 3 || limb == 4) && !mBusy) { p[Collar] = new P3(0, Hug, 0) * sHeld[k]; p[Collar + 1] = new P3(0, -Hug, 0) * sHeld[k]; }
                // The legs go to the side that he bends to. When he arches they are nearly straight at first, and float forward later: with the shins folded back behind him he seemed to kneel.
                foreach (var first in new[] { Left, Right }) { p[first] += new P3(after * 16 * sArched[k], 0, -(float)Math.Sin(round) * -14 * side / sum * sHeld[k]); p[first + 1] += new P3(after * -26 * sArched[k], 0, 0); }
                if (hurt < 0) continue;
                var drifts = 0.3f;   // the leg that was hit is drawn up, and still never quite holds still
                var drawn = pulls ? sPulled[k] : sDrawn[k]; p[hurt] = P3.Mix(hang[hurt], new P3(pulls ? -94 : shin ? -84 : -76, 0, inward * 6), drawn) + (key[hurt] - mean[hurt]) * drifts; p[hurt + 1] = P3.Mix(hang[hurt + 1], new P3(shin ? 104 : 88, 0, 0), drawn) + (key[hurt + 1] - mean[hurt + 1]) * drifts;
            }
            return plan;
        }
        static readonly float[] sHeld = { 0.25f, 0.9f, 1, 1, 0.95f, 0.45f }, sDrawn = { 0.25f, 0.9f, 1, 1, 0.8f, 0.2f }, sPulled = { 0.3f, 1, 1, 1, 1, 0.25f }, sArched = { 0.5f, 1, 0.6f, 0.2f, 0, 0 }, sFloats = { 0, 0, 0.4f, 0.9f, 1, 0.5f };   // how much of it there is at each of the six times; how far a leg that was hit is drawn up, and one that was hit in the shin, all the time that the hand is there, as it only just gets to it; and how straight the legs are and how far they float forward after a hole in the back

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

        // Who floats and holds a wound is never quite still: he breathes, short as it hurts, and the legs drift, each in its own time, the knee behind the hip and the foot behind the knee. Degrees on top of the poses.
        const float Breath = 2.4f, LeftDrifts = 4.4f, RightDrifts = 5.3f, Behind = 0.7f; static readonly float[] sDrifts = { 3.5f, 5, 3 };   // seconds: for one breath, for once there and back, and how much later the next joint comes
        static float Wave(float at, float every) => (float)Math.Sin(2 * Math.PI * at / every);
        static float Settles(float at) => Smooth((at - 0.8f) / 1.2f);
        static float Air(float at) => (0.5f + 0.5f * Wave(at - 0.8f - Breath / 4, Breath)) * (0.8f + 0.2f * Wave(at, Breath * 2.7f));   // no breath is as deep as the last one
        P3 Alive(int joint, float at, float time)
        {
            var much = Settles(at); if (much <= 0 || joint == Hips || joint == Spine) return new P3();
            if (joint < Left || joint >= Collar) { var air = Air(time) * much; return joint < Left ? new P3(joint == Spine + 1 ? -2 : -3, 0, 0) * air : new P3(0, 0, joint == Collar ? -5 : 5) * air; }   // the chest opens and the shoulders rise
            var left = joint < Right; var k = joint - (left ? Left : Right); var every = left ? LeftDrifts : RightDrifts; var from = k * Behind + (left ? 0 : 1.1f); if (Bones.Limb(mBlow.Bone) == (left ? 1 : 2)) much *= 0.35f;   // a hand lies on the leg that was hit
            return new P3(sDrifts[k] * Wave(time - from, every), 0, k == 0 ? 1.5f * Wave(time - from, every * 1.4f) : 0) * much;
        }
        P3 Lives(int joint, float at, float time) { return Between(joint, at) + Alive(joint, at, time) + More(joint, at); }

        // What a leg that is off needs on top of that, so that the hand gets at its end.
        P3 More(int joint, float at)
        {
            var k = mStump.Bone <= 0 ? -1 : joint - (Bones.Limb(mStump.Bone) == 1 ? Left : Bones.Limb(mStump.Bone) == 2 ? Right : Joint); return k < 0 || k > 1 ? new P3() : mMore[k] * (Up(at) * Smooth(mLifts));
        }
        static float Up(float at) { return Smooth((at - 0.05f) / 0.85f) * (1 - Smooth((at - 4.4f) / 2.2f)); }

        // How the body will stand while a hand is on the hole: at the last five of the six times, as it leaves about then, and once between each two of them: at 5.6 s, where nobody had looked, a forearm was 4 cm in the belly.
        // The second one is where he has settled, and the last ones, Late of them, are after a hand has gone that doesn't stay to the end. calm: how it stands otherwise.
        // motion: knows where the hand with the tool is, if there is one.
        public Joints[] Stands(BodyPose calm, BodyMotion motion, bool tool)
        {
            var stands = new Joints[mPlan == null ? 0 : sLooks.Length]; for (var k = 0; k < stands.Length; k++) stands[k] = Stand(calm, motion, tool, sLooks[k], sLooks[k]); return Plans = stands;
        }
        Joints Stand(BodyPose calm, BodyMotion motion, bool tool, float at, float time)
        {
            var pose = new BodyPose(); pose.Copy(calm); for (var i = 0; i < Joint; i++) pose.Turn[sMoved[i]] = Exp(Lives(i, at, time)); var j = new Joints(mBody); j.Set(pose); if (tool) motion.HoldTool(j); return j;
        }

        // The same for a stump: on the way there, and all between the two poses that he stays in, each with the breath and the drifting legs at another moment of theirs. drawn: how far a leg is drawn up in each.
        public Joints[] Stands(BodyPose calm, BodyMotion motion, bool tool, out float[] drawn)
        {
            var stands = new Joints[mPlan == null ? 0 : sHeldAt.Length]; drawn = new float[stands.Length]; for (var k = 0; k < stands.Length; k++) { stands[k] = Stand(calm, motion, tool, sHeldAt[k], sHeldTime[k]); drawn[k] = Up(sHeldAt[k]); } return Plans = stands;
        }
        static readonly float[] sHeldAt = { 0.93f, 1.93f, 1.43f, 2.15f, 2.15f, 2.6f, 3.05f, 3.5f, 3.95f, 4.2f, 4.2f }, sHeldTime = { 0.93f, 1.93f, 1.43f, 12.6f, 20.4f, 9.3f, 14.8f, 7.1f, 17.6f, 5.2f, 16 };
        static readonly float[] sLooks = { 0.93f, 1.93f, 3.33f, 4.73f, 1.43f, 2.63f, 4.03f, 5.53f, 6.33f }; public const int Late = 2;

        public Joints[] Plans { get; private set; }   // for the bench: as Stands gave them last

        // The hands, as Presses.Find has them for this hole: the right one first. Said a moment later is early enough.
        // The arm with a tool in it needs nothing: it lies on that side of the body already, and pressing would bring it 2 cm nearer to a hole there at most.
        Press[] mHands; int mHandsOf; public void Lead(int number, Press[] hands) { mHands = hands; mHandsOf = number; }
        public void Lead(int number, StumpHold held) { Lead(number, held.Hands); if (number != Number) return; mMore[0] = held.Hip; mMore[1] = held.Knee; mLifts = 0; }
        public Press Hand(bool right) { var h = On && mHands != null && mHandsOf == Number ? mHands[right ? 0 : 1] : null; if (h == null || mAt < h.Since) return null; h.Lets = mAt >= h.Until; mLeads[right ? 0 : 1] = true; if (!mWhole) Eases(h, right); return h; }

        // Nobody holds a wound with the same force all the time: hands that never moved on it looked like a statue's. With the breath the palm comes up by a few millimetres and the elbow goes out, and each finger lets go and presses again in its own time. Only ever away from the suit, so nothing sinks in deeper than Presses found it.
        void Eases(Press h, bool right)
        {
            float much = Settles(mAt), air = Air(mTime) * much; h.Up = h.Loose ? new P3(0, 0.008f, 0) * air : h.Turn * P3.Up * (0.004f * air); h.Out = new P3(right ? 0.07f : -0.07f, 0.03f, 0) * air; if (h.Fingers == null) return;
            if (h.Eased == null) h.Eased = (Q4[])h.Fingers.Clone(); var axis = P3.Ahead * (right ? -1 : 1);
            for (var i = 0; i < 12; i++) { int finger = i / 3, joint = i % 3; h.Eased[i] = h.Fingers[i] * Q4.About(axis, -sOpens[joint] * much * (0.5f + 0.5f * Wave(mTime - 0.35f * finger, Breath * (1 + 0.13f * finger))) * (0.65f + 0.35f * Wave(mTime + finger, 5.1f))); }
        }
        static readonly float[] sOpens = { 5, 4, 2 };   // degrees at the most, from the knuckle on


        // ---- In each frame

        const float Begun = 0.01f;   // from here on a hand is on its way to where a clip wants it

        // Changes the pose that plays. used: the player pushes, brakes or turns the body, and that goes first. view: where they look. right, left: how far a clip has that hand to itself, 0 to 1. fetches: how much of that is for changing the tool.
        public void Step(BodyFeel feel, float seconds, bool used, Q4 view, BodyPose pose, float right = 0, float left = 0, float fetches = 0)
        {
            if (!On) { Bows = 0; return; }
            var by = seconds * feel.HoleSpeed; mTime += by; mSince += by; mAt += by * Rate(by); mLifts = Math.Min(1, mLifts + seconds / 0.5f); if (!On) { End(); return; }
            mGives = Toward(mGives, used ? 1 : 0, seconds / 0.5f); if (!mSeen) { mSeen = true; mView = view; } if (Q4.Apart(mView, view) > 10) mLooks = Math.Max(0, mLooks - seconds / 0.35f);
            var last = mWhole ? mStomach.Leaves : sWhen[5]; var there = Smooth(mAt / Comes) * (1 - Smooth((mAt - last) / (Ends - last))); var takes = Smooth(mSince / Takes); mMuch = mFromMuch + (there - mFromMuch) * (mFromMuch > 0 ? takes : 1); if (mWhole) mStomach.At(mAt);
            var held = !Bones.IsLeg(mStump.Bone) ? -1 : Bones.Limb(mStump.Bone) == 1 ? Left : Right;   // that leg doesn't go back for a push: a hand is on it
            for (var i = 0; i < Joint; i++)
            {
                mNow[i] = mWhole ? Stomach(feel, i, pose) : Lives(i, mAt, mTime); if (mFromMuch > 0) mNow[i] = P3.Mix(mFrom[i], mNow[i], takes);
                var much = mMuch * (i == Hips || (i >= Left && i < Collar && (held < 0 || i < held || i > held + 2)) ? 1 - 0.65f * Smooth(mGives) : 1); pose.Turn[sMoved[i]] = Q4.Mix(pose.Turn[sMoved[i]], Exp(mNow[i]), much);
            }
            // A hand that has its place isn't moved by this. The arm that was hit follows once it is let go, or at once when no hand comes to what is left of it. A hand that a clip has goes where that one says.
            float Folded(P3[] of) => of[Spine].X + of[Spine + 1].X + of[Spine + 2].X; var folded = Math.Max(0, Math.Min(1.1f, Folded(mNow) * mMuch / Math.Max(1, Folded(mKeys[2])))); var knows = mHands != null && mHandsOf == Number; var none = !knows || (mHands[0] == null && mHands[1] == null);
            for (var i = 0; i < 2; i++)
            {
                var h = knows ? mHands[i] : null; var arm = i == 0 ? Bones.RightShoulder : Bones.LeftShoulder; var free = (i == 0 ? right : left) < Begun && (h != null ? !h.Loose || mAt >= h.Until : none && Bones.IsArm(mStump.Bone) && Bones.Limb(mStump.Bone) == Bones.Limb(arm) && !(i == 0 && mBusy));
                mFree[i] = Toward(mFree[i], free ? 1 : 0, seconds / 0.3f); if (mFree[i] > 0) pose.Turn[arm] = Q4.About(P3.Right, -Clears * Smooth(mFree[i]) * folded) * pose.Turn[arm];
            }
            mPasses = Toward(mPasses, mWhole && fetches >= Begun ? 1 : 0, seconds / 0.2f); if (mPasses > 0) pose.Turn[Bones.RightShoulder] = Q4.About(P3.Ahead, Passes * Smooth(mPasses) * folded) * pose.Turn[Bones.RightShoulder];
            Bows = (mWhole ? mBowed + (mStomach.Bows * feel.HoleBow / Usual * there - mBowed) * (mBowed == 0 ? 1 : takes) : mBowed * (1 - Smooth(mTime / 0.8f)) + feel.HoleBow * mBows * Smooth((mTime - 0.1f) / 0.8f) * (1 - Smooth((mTime - feel.HoleBowFor) / 1.2f))) * Smooth(mLooks);
            Jerk(feel, pose, mBlow, mTime); if (mShotAt < 1) { mShotAt += by; Jerk(feel, pose, mShot, mShotAt); }
        }

        // The whole move has the hips, the back and the shoulders. The legs in it are the idle's, so they go on as they play.
        const float Usual = 25;   // degrees of BodyFeel.HoleBow at which the head goes as in the clip
        P3 Stomach(BodyFeel feel, int joint, BodyPose plays) => joint >= Left && joint < Collar ? Log(plays.Turn[sMoved[joint]]) : Log(mStomach.Turn(sMoved[joint])) * (joint < Collar ? feel.HoleFold : 1);

        // What was hit gives way along the beam, at once and only for a moment: a gunshot, not a blow.
        void Jerk(BodyFeel feel, BodyPose pose, Blow blow, float at)
        {
            var much = at / Peak * (float)Math.Exp(1 - at / Peak) * feel.HoleJerk; if (much < 0.05f) return;
            mJoints.Set(pose); var limb = Bones.Limb(blow.Bone); var way = (mJoints.Turned(blow.Bone) * blow.Way).Unit; var hole = mJoints.At(blow.Bone) + mJoints.Turned(blow.Bone) * blow.At;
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
