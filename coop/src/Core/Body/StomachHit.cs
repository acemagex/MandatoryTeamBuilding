// The whole move for a hole in the front of the belly, as the owner has approved it: he folds, both palms press on his stomach, he lets go with one hand after the other and straightens up.
// It was drafted with Kimodo and finished in Cascadeur, so nothing that it has is worked out here: the trunk and the head go as in the clip, and each hand is led along its way there.
// The palms lie on the lower belly, which goes with the hips. So a hand is where the hips of the clip see it, and it stays there when the player looks around and the chest turns above it.
// The legs are the idle's in the clip, so whatever plays goes on with them.
// Any other hole gets the six poses (Flinch.cs) and a place that is looked for (Press.cs).
using System;

namespace ShipCoop
{
    public sealed class StomachHit
    {
        public const string Name = "hit_stomach";   // of the clip
        public const float Near = 0.12f;            // metres from a hole to the nearest hand that comes, counted from its line: from the middle of the palm to the end of the middle finger. That is all of the belly between the belt and the chest plate. Further off it no longer looks as if he held it
        public const float Folded = 0.9f;           // seconds into it: he is folded, and both palms lie on him
        const float Still = 1.33f;                  // in the middle of the time that they lie still
        const float Fades = 0.5f;                   // seconds before and after the clip's end in which it goes over to what plays
        // How long a hand takes to it, against any other hole. In the clip they are in front of him from the start, so 0.35 s. One that may just be at another hole, or on its way back, takes its time, and most of all from a leg, or its elbow would snap.
        // And it goes straight to where it will lie once he is folded. In the clip a hand comes from well in front of him: one that went after it there, by way of where it was, was pushed 7 cm into the belly.
        public const float Quick = 0.47f, FromLeg = 1.6f;
        // When each hand leaves the clip and goes back to what plays: as it lets go of the belly there. In the clip it goes on to hang beside him, on the left nearly 3 cm into the pouch. In the game it floats up in front of him, so from there it would go through the pouch once more, and with a second hole the elbow would go round behind him.
        const float LeavesRight = 2.9f, LeavesLeft = 3.1f;
        static readonly P3 sPalm = new P3(0.085f, -0.036f, 0);   // the middle of the palm's skin, from the right wrist

        readonly IBodyMove mMove; readonly Joints mJoints; readonly BodyPose mPose = new BodyPose(); readonly float[] mTakes = { 1, 1 }; readonly bool[] mComes = new bool[2]; readonly Press[] mHands = { new Press { Until = LeavesRight }, new Press { Until = LeavesLeft } };   // the right one first. mComes: from somewhere else, and not from rest
        readonly float[] mUp;   // In the clip the left index and middle finger lie on the right hand, bent back by 60 degrees. Without that they stood in the air. So then they lie on the suit beside the ring finger, this many degrees above it

        // girth: of the whole suit, or null. By that the left hand's fingers are laid down when it is alone.
        public StomachHit(Skeleton body, IBodyMove move, Girth girth = null)
        {
            mMove = move; mJoints = new Joints(body); foreach (var h in mHands) { h.Bone = Bones.Pelvis; h.Since = 0; h.Fingers = new Q4[Bones.Fingers]; }
            At(Folded); mUp = Presses.Beside(girth, mJoints, false); mHands[1].Alone = new Q4[Bones.Fingers];
        }

        public float Leaves => mMove.Seconds - Fades;
        public float Over => mMove.Seconds + Fades;
        public float Bows { get; private set; }     // degrees that the head looks down, or up below 0

        public bool Fits(Blow blow, bool right, bool left) => Bones.Limb(blow.Bone) == 0 && Far(blow, right, left) <= Near;

        // Metres from a hole to the nearest hand. right, left: which hands are there and have nothing else to do. One that doesn't come doesn't count, unless none does: then he only folds.
        public float Far(Blow blow, bool right, bool left)
        {
            At(Still); var hole = mJoints.At(blow.Bone) + mJoints.Turned(blow.Bone) * blow.At; var none = !right && !left; return Math.Min(right || none ? Far(true, hole) : float.MaxValue, left || none ? Far(false, hole) : float.MaxValue);
        }

        // From the line of a hand to a place, both on the body as it was last looked at.
        float Far(bool right, P3 to)
        {
            var hand = right ? Bones.RightHand : Bones.LeftHand; var turned = mJoints.Turned(hand); var from = mJoints.At(hand) + turned * new P3(right ? sPalm.X : -sPalm.X, sPalm.Y, 0); var least = float.MaxValue; var at = mJoints.At(hand);
            for (var k = 4; k <= 6; k++)   // the middle finger's joints
            {
                at += turned * mJoints.Body.From[hand + k]; turned = turned * mPose.Turn[hand + k]; var along = at - from; var share = Math.Max(0, Math.Min(1, P3.Dot(to - from, along) / Math.Max(1e-6f, P3.Dot(along, along)))); least = Math.Min(least, (from + along * share - to).Length); from = at;
            }
            return least;
        }

        // The hands for a new hole: they go along with every At from now on. null: that one doesn't come. rightTakes, leftTakes: Quick for one that was at rest, or else FromLeg or 1. goesOn: the clip plays already, for a hole before this one.
        public Press[] Hands(int number, bool right, bool left, float rightTakes, float leftTakes, bool goesOn)
        {
            mTakes[0] = rightTakes; mTakes[1] = leftTakes; for (var i = 0; i < 2; i++) { mHands[i].Number = number * 4 + 1; mHands[i].Lets = false; if (!goesOn) mComes[i] = mTakes[i] > Quick; }
            At(Folded); return new[] { right ? mHands[0] : null, left ? mHands[1] : null };
        }

        // Looks at the clip at a moment: Turn, Bows and the hands are from there.
        public void At(float seconds)
        {
            mMove.At(seconds, mPose); mJoints.Set(mPose); var ahead = mJoints.Turned(Bones.Head) * P3.Ahead; Bows = -(float)Math.Asin(Math.Max(-1, Math.Min(1, ahead.Y))) * Q4.Degrees;
            var hips = mJoints.Turned(Bones.Pelvis).Back; var chest = mJoints.Turned(Bones.Spine3).Back;
            for (var i = 0; i < 2; i++)
            {
                var h = mHands[i]; if (seconds > h.Until || (mComes[i] && seconds < Folded)) continue;   // it goes back from where it let go, and not from where the clip takes it then. And what comes from elsewhere has its place there from the start, from Hands
                int hand = i == 0 ? Bones.RightHand : Bones.LeftHand, first = hand - 2; var stands = mJoints.Turned(hand);
                h.At = hips * (mJoints.At(hand) - mJoints.At(Bones.Pelvis)); h.Turn = (hips * stands).Unit; h.Wrist = mPose.Turn[hand]; h.Elbow = chest * (mJoints.At(first + 1) - mJoints.At(first)).Unit; h.Takes = seconds > h.Until - 0.2f ? 1 : mTakes[i];   // back again it takes its time
                for (var k = 0; k < Bones.Fingers; k++) h.Fingers[k] = mPose.Turn[hand + 1 + k];
                if (h.Alone != null) for (var k = 0; k < Bones.Fingers; k++) { var like = k < 6 ? h.Fingers[Presses.Ring + k % 3] : h.Fingers[k]; h.Alone[k] = k < 6 && k % 3 == 0 ? Presses.Lifted(false, mUp[k / 3]) * like : like; }
            }
        }

        public Q4 Turn(int bone) => mPose.Turn[bone];
    }
}
