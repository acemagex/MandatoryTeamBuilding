// How a living body gives way to a blow: the hull that it flies into, a loose part that meets it, somebody's push. What was struck stops there, and all the rest goes on towards what struck it, so the body closes round that place.
// One strength, by the speed of the blow, drives all of it, and what flies off as well (Blood.Hard). A slow touch does next to nothing. The rule: docs\animation-pipeline.md, "What the mod's code works out".
// It needs only what every PC is told: which way the blow came, and how fast. The place says no more than that way, as the game takes a player for a ball of 30 cm around the eyes.
using System;

namespace ShipCoop
{
    // To: towards what struck, as the hips see it. Speed: m/s. Push: by another player, with nothing solid there. At, Out: in the world, a place on what struck, and which way is away from it. Neither for a push.
    // Far, Along: as in Stop.
    public struct Thump { public P3 To; public float Speed, Far; public bool Push, Along; public P3 At, Out; }

    public sealed class Thud
    {
        // The body at the hardest blow, in degrees, for one from each of these six sides. Anything between them is mixed. Near: the arm or leg on the side that was struck. Far: the other one.
        const int Front = 0, Behind = 1, Near = 2, Far = 3, Above = 4, Below = 5;
        // Towards what struck it, and forwards for a blow from above or below: each of the three joints of the spine; the hips, which go the other way, so that the legs float ahead of him; and the head, as a part of its dial.
        static readonly float[] sSpine = { 15, 8, 10, 10, 12, 12 }, sHips = { -14, -8, -8, -8, -8, -4 }, sHead = { 1, 0.7f, 0.7f, 0.7f, 0.7f, 0.85f };
        // And besides, how far of its dial the whole body tips away from what struck it. It hangs below the eyes, which stay where they are, so its seat and boots go the furthest. From above or below there is no such way.
        static readonly float[] sAway = { 1, 1, 1, 1, 0, 0 };
        const float Neck = 12, Straightens = 0.25f;   // degrees that the head may then stand off the chest: further, the helmet goes into the pack or the chest plate. So the back straightens by what is more, but by no more than this part of the lean, as he still has to fold
        // From hanging straight down: how far up in front, and how far outwards. And how far knee and elbow are bent.
        static readonly float[] sThigh = { 58, 2, 30, 42, 72, 70 }, sThighOut = { 8, 6, 16, -10, 12, 12 }, sKnee = { 82, 70, 62, 72, 105, 100 }, sArm = { 90, -50, 35, 60, 105, 40 }, sArmOut = { 18, 38, 22, -8, 32, 24 }, sElbow = { 40, 25, 62, 55, 55, 30 };

        const float Slid = 0.04f, Folds = 9;          // metres that the pack goes down at most, and by how many degrees beyond those of the neck it does
        static readonly int[] sMoved = { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.LeftHip, Bones.LeftKnee, Bones.RightHip, Bones.RightKnee, Bones.LeftShoulder, Bones.LeftElbow, Bones.RightShoulder, Bones.RightElbow };
        const int Hips = 0, Spine = 1, Legs_ = 4, Arms = 8, Head = 12, Pack = 13, All = 14;   // where they are in that row. The head comes after it: it isn't turned here, but where the view is known. And the pack, which has metres in X
        // How fast each goes there, 1/s. From rest nothing turns faster than its angle times this and through e: 575 degrees a second for an arm. When a second blow throws it right back, it goes there more slowly (Fastest).
        static readonly float[] sQuick = { 20, 24, 24, 24, 20, 20, 19, 19, 17, 19, 16, 18, 22, 24 };
        const float Small = 1 / 120f, Late = 1.35f, Settles = 0.5f, Lasts = 0.5f, Fastest = 700;   // Late: the legs come back last. Settles: seconds until the springs are at rest. Lasts: seconds in which the thrusters don't matter yet. Fastest: degrees a second

        readonly Skeleton mBody; readonly Joints mJoints; readonly P3[] mPlan = new P3[All], mNow = new P3[All], mSpeed = new P3[All]; readonly float[] mQuick = new float[All];   // each an axis as long as the angle, on top of the pose that plays
        Thump mBlow; float mMuch, mAt = float.MaxValue, mGives, mLooks; Q4 mView; bool mNew;

        public Thud(Skeleton body) { mBody = body; mJoints = new Joints(body); }

        // The one strength, 0 to 1.
        public static float Much(BodyFeel feel, float speed) { return !(speed > feel.BlowFrom) ? 0 : Math.Min(1, (speed - feel.BlowFrom) / (feel.BlowFull - feel.BlowFrom)); }

        float Holds => 0.12f + 0.4f * mMuch;                       // seconds that it stays as it is, and then opens
        float Opens => 0.7f + 1.5f * mMuch;
        float Over => (Holds + Opens) * Late + Settles;
        float Left(float at, float late) { return 1 - Flinch.Smooth((at - Holds * late) / (Opens * late)); }

        public bool On => mAt < Over;
        public float At => mAt;                                    // seconds since the blow, by the reaction's own clock
        public int Number { get; private set; }                    // another one for each blow that counted
        public P3 Nods => On ? mNow[Head] : new P3();   // how far the head goes on: an axis as the hips see it, as long as the angle. Not on the own body
        // Metres that the thruster pack gives way, down along the back: where the chest folds further than the head goes on, the helmet would go into its upper end. It goes and comes back as the back does, by a spring of its own: straight from how far they stand apart right now it would snap.
        public float Slides => On ? Math.Max(0, mNow[Pack].X) : 0;
        public float Legs => On ? mMuch * Left(mAt, Late) : 0;     // how far it has the legs, 0 to 1: they needn't trail as well
        public Stop Stop => !On || mBlow.Push || mBlow.Out.Length < 0.5f ? new Stop() : new Stop { Much = 1 - Flinch.Smooth((mAt - Over + 0.8f) / 0.7f), Number = Number, At = mBlow.At, Out = mBlow.Out, Far = mBlow.Far, Along = mBlow.Along };

        public void End() { mAt = float.MaxValue; mMuch = 0; mNew = false; Array.Clear(mNow, 0, All); Array.Clear(mSpeed, 0, All); }

        // A blow that has just come. One while the body still gives way to another takes over from where that one has it, unless it is much the weaker: who slides along a wall touches it again and again.
        public void Hit(BodyFeel feel, Thump blow)
        {
            var much = Much(feel, blow.Speed) * (blow.Push ? feel.BlowPush : 1); blow.To = blow.To.Unit; if (much <= 0 || blow.To.Length < 0.5f || (On && much < 0.6f * mMuch * Left(mAt, 1))) return;
            mBlow = blow; mMuch = much; mAt = 0; mGives = 0; mLooks = 1; mNew = true; Number++;
        }

        // ---- Where the body goes

        // A row of the table for this way. The squares of its three parts are 1 together, so it changes little by little with the way.
        static float Of(float[] row, P3 to, bool right)
        {
            float x = to.X * to.X, y = to.Y * to.Y, z = to.Z * to.Z; return row[to.Z > 0 ? Front : Behind] * z + row[to.X > 0 == right ? Near : Far] * x + row[to.Y > 0 ? Above : Below] * y;
        }

        // The same for what bends towards the blow, as a turn. The part of it from above or below bends forwards.
        static P3 Toward(float[] row, P3 to)
        {
            var flat = (float)Math.Sqrt(to.X * to.X + to.Z * to.Z); var by = flat < 1e-4f ? 0 : (row[to.Z > 0 ? Front : Behind] * to.Z * to.Z + row[Near] * to.X * to.X) / flat;
            return new P3(to.Z * by + row[to.Y > 0 ? Above : Below] * to.Y * to.Y, 0, -to.X * by);
        }

        // calm: the pose that plays. What it has done with an arm or a leg already isn't done once more.
        void Plan(BodyFeel feel, BodyPose calm)
        {
            var to = mBlow.To; var much = mMuch * feel.BlowBend; P3 bends = Toward(sSpine, to) * much, leans = Toward(sAway, to) * (mMuch * feel.BlowLean); mPlan[Hips] = Toward(sHips, to) * much + leans; mPlan[Head] = Toward(sHead, to) * (mMuch * feel.BlowHead);
            var off = mPlan[Hips] + bends * 3 - mPlan[Head]; bends -= off.Unit * (Math.Max(0, Math.Min(leans.Length * Straightens, off.Length - Neck)) / 3); for (var i = 0; i < 3; i++) mPlan[Spine + i] = bends;
            mPlan[Pack] = new P3(Gives(mPlan[Hips].X + bends.X * 3 - mPlan[Head].X), 0, 0);
            for (var i = 0; i < 2; i++)
            {
                var right = i == 1; int side = right ? 1 : -1, hip = Legs_ + i * 2, arm = Arms + i * 2, shoulder = sMoved[arm]; var uneven = right ? 1.05f : 0.95f;   // no two legs do quite the same
                Aims(hip, Q4.About(P3.Ahead, side * Of(sThighOut, to, right)) * Q4.About(P3.Right, -Of(sThigh, to, right) * uneven), calm, much); Aims(hip + 1, Q4.About(P3.Right, Of(sKnee, to, right) * uneven), calm, much);
                mJoints.Set(mBody.Standing); mJoints.Turn(shoulder + 1, Q4.About(P3.Right, -Of(sElbow, to, right))); mJoints.Turn(shoulder, Q4.About(P3.Ahead, side * Of(sArmOut, to, right))); mJoints.Turn(shoulder, Q4.About(P3.Right, -Of(sArm, to, right)));
                Aims(arm, mJoints.Pose.Turn[shoulder], calm, much); Aims(arm + 1, mJoints.Pose.Turn[shoulder + 1], calm, much);
            }
        }
        // How far the pack has to go down for a chest that stands so many degrees further forwards than the head.
        static float Gives(float off) { return Slid * Flinch.Smooth((off - Neck) / Folds); }
        void Aims(int i, Q4 turned, BodyPose calm, float much) { mPlan[i] = Flinch.Log((turned * calm.Turn[sMoved[i]].Back).Unit) * Math.Min(1.1f, much); }

        // ---- In each frame

        // Changes the pose that plays. used: the player pushes, brakes or turns the body, and after the first moment that goes first. view: where they look.
        public void Step(BodyFeel feel, float seconds, bool used, Q4 view, BodyPose pose)
        {
            if (!On) return; if (seconds > 0) Goes(feel, seconds, used, view, pose); if (!On) return;   // without time nothing moves on, but the pose is a new one in every frame
            for (var i = 0; i < sMoved.Length; i++)
            {
                var bone = sMoved[i]; if (bone == Bones.LeftKnee || bone == Bones.RightKnee) { pose.Turn[bone] = (Q4.About(P3.Right, BodyPose.Knee(pose.Turn[bone].AngleAbout(P3.Right), mNow[i].X)) * pose.Turn[bone]).Unit; continue; }
                pose.Turn[bone] = (Flinch.Exp(mNow[i]) * pose.Turn[bone]).Unit;
            }
        }

        void Goes(BodyFeel feel, float seconds, bool used, Q4 view, BodyPose pose)
        {
            if (mNew) { mNew = false; mView = view; Plan(feel, pose); for (var i = 0; i < All; i++) mQuick[i] = Math.Min(sQuick[i], Fastest * (float)Math.E / Math.Max(1, (mPlan[i] - mNow[i]).Length)); }
            var was = mAt; mAt += seconds * feel.BlowTempo; if (!On) { End(); return; }
            mGives = Math.Max(0, Math.Min(1, mGives + (used && mAt > Lasts ? seconds : -seconds) / 0.5f)); if (Q4.Apart(mView, view) > 10) mLooks = Math.Max(0, mLooks - seconds / 0.35f);
            // In small steps, or a long frame would come out differently.
            var steps = Math.Max(1, (int)Math.Ceiling(seconds / Small)); var h = seconds / steps; float gives = 1 - 0.65f * Flinch.Smooth(mGives), looks = Flinch.Smooth(mLooks);
            for (var k = 1; k <= steps; k++)
            {
                var at = was + (mAt - was) * (k - 0.5f) / steps; float left = Left(at, 1), late = Left(at, Late) * gives;
                for (var i = 0; i < Pack; i++) Spring(ref mNow[i], ref mSpeed[i], mPlan[i] * (i == Hips || (i >= Legs_ && i < Arms) ? late : i == Head ? left * looks : left), mQuick[i], h);
                // Whoever looks elsewhere takes the head back while the chest is still folded, and then the pack has to go further than was planned.
                Spring(ref mNow[Pack], ref mSpeed[Pack], new P3(Math.Max(mPlan[Pack].X * left, Gives(mPlan[Hips].X * late + (mPlan[Spine].X * 3 - mPlan[Head].X * looks) * left)), 0, 0), mQuick[Pack], h);
            }
        }

        // There without swinging past it, worked out exactly, as for the hips.
        static void Spring(ref P3 at, ref P3 speed, P3 to, float pull, float seconds)
        {
            var off = at - to; var left = (float)Math.Exp(-pull * seconds); var push = (speed + off * pull) * seconds;
            at = to + (off + push) * left; speed = (speed - push * pull) * left;
        }
    }
}
