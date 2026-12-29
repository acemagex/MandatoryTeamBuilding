// The body's bones by fixed numbers, a pose of them, and where that pose puts every joint.
// The numbers go into wounds and messages, so they never change once the mod has been given to anyone. Clips have the names. docs/design/player-rig.md has the same list.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public static class Bones
    {
        public const int Pelvis = 0, LeftHip = 1, LeftKnee = 2, LeftFoot = 3, LeftToe = 4, RightHip = 5, RightKnee = 6, RightFoot = 7, RightToe = 8,
            Spine1 = 9, Spine2 = 10, Spine3 = 11, LeftCollar = 12, LeftShoulder = 13, LeftElbow = 14, LeftHand = 15,
            Neck1 = 31, Neck2 = 32, Head = 33, RightCollar = 34, RightShoulder = 35, RightElbow = 36, RightHand = 37;

        public const int Count = 53;                                     // what a clip moves and a message may name
        public const int LeftTwist = 53, RightTwist = 54, All = 55;      // the skin of the forearms, turned by our code alone
        public const int Fingers = 15;                                   // of each hand, right behind it: three joints each for index, middle, pinky, ring and thumb
        const int Thumb = 13;                                            // the first of the thumb's, counted from the hand

        public static readonly string[] Names = MakeNames();
        public static readonly int[] Up = MakeUp();                      // the bone each one hangs on; -1 for the pelvis

        static string[] MakeNames()
        {
            var names = new string[All];
            foreach (var right in new[] { false, true })
            {
                var side = right ? "rig_right_" : "rig_left_";
                var leg = right ? RightHip : LeftHip; var arm = right ? RightCollar : LeftCollar;
                foreach (var n in new[] { "hip", "knee", "foot", "toe" }) names[leg++] = side + n;
                foreach (var n in new[] { "collarbone", "shoulder", "elbow", "hand" }) names[arm++] = side + n;
                foreach (var n in new[] { "index", "middle", "pinky", "ring", "thumb" }) for (var k = 1; k <= 3; k++) names[arm++] = side + "hand_" + n + (n == "thumb" ? k - 1 : k);   // thumb0 to thumb2: the last two are called as in the game
                names[right ? RightTwist : LeftTwist] = side + "lowerarm_twist";
            }
            names[Pelvis] = "rig_pelvis"; names[Spine1] = "rig_spine1"; names[Spine2] = "rig_spine2"; names[Spine3] = "rig_spine3";
            names[Neck1] = "rig_neck1"; names[Neck2] = "rig_neck2"; names[Head] = "rig_head";
            return names;
        }

        static int[] MakeUp()
        {
            var up = new int[All];
            for (var i = 0; i < All; i++) up[i] = i - 1;   // most hang on the one before
            up[LeftHip] = up[RightHip] = up[Spine1] = Pelvis;
            up[LeftCollar] = up[RightCollar] = up[Neck1] = Spine3;
            foreach (var hand in new[] { LeftHand, RightHand }) for (var k = 1; k <= Fingers; k += 3) up[hand + k] = hand;
            up[LeftTwist] = LeftElbow; up[RightTwist] = RightElbow;
            return up;
        }

        // -1 when there is no such bone.
        public static int Of(string name) { return Array.IndexOf(Names, name); }

        public static bool IsFinger(int bone) { return (bone > LeftHand && bone <= LeftHand + Fingers) || (bone > RightHand && bone <= RightHand + Fingers); }

        // The bone that the game's own body has in its place. The game's thumbs have only two joints, so there the root of ours stays with the hand.
        public static int InGame(int bone) { return bone == LeftHand + Thumb ? LeftHand : bone == RightHand + Thumb ? RightHand : bone; }

        public static bool IsLeg(int bone) { return bone >= LeftHip && bone <= RightToe; }

        // The nearest bone that Joints works out: the hand for a finger, the elbow for the skin of the forearm.
        public static int Worked(int bone) { while (bone >= Count || IsFinger(bone)) bone = Up[bone]; return bone; }

        // From the shoulder joint down to the fingertips. The collarbone belongs to the chest.
        public static bool IsArm(int bone) { return (bone >= LeftShoulder && bone < Neck1) || (bone >= RightShoulder && bone < Count) || bone >= LeftTwist; }

        // What moves on its own when a body goes limp: 0 the trunk, 1 and 2 the legs, 3 and 4 the arms, 5 neck and head. The left ones first.
        public static int Limb(int bone) { return IsLeg(bone) ? bone < RightHip ? 1 : 2 : IsArm(bone) ? bone < Neck1 || bone == LeftTwist ? 3 : 4 : bone >= Neck1 && bone <= Head ? 5 : 0; }

        // "Upper body" for a clip: everything but the hips and legs.
        public static bool IsUpper(int bone) { return bone >= Spine1; }

        // The bone itself and everything that hangs on it, in an order in which each comes after the one it hangs on.
        public static int[] From(int bone, bool fingers)
        {
            var with = new List<int> { bone };
            for (var i = bone + 1; i < Count; i++) if (with.Contains(Up[i]) && (fingers || !IsFinger(i))) with.Add(i);
            return with.ToArray();
        }
    }

    // A body's measures: where its joints are in the T-pose, seen from the point on the ground between the feet.
    public sealed class Skeleton
    {
        public readonly P3[] Rest;           // each bone's joint in the T-pose
        public readonly P3[] From;           // the same, seen from the bone it hangs on
        public readonly P3 Eyes;             // between the eyes in the T-pose
        public readonly BodyPose Standing;   // arms down, as the suit's meshes stand
        public readonly P3 LeftRoll, RightRoll;   // along the forearms
        public readonly P3[] SkinAt; public readonly Q4[] SkinTurned;   // how all bones stood when the skin was fitted

        // skinAt, skinTurned: null when that is exactly how Standing has them.
        public Skeleton(P3[] joints, P3 eyes, BodyPose standing, P3[] skinAt = null, Q4[] skinTurned = null)
        {
            if (joints.Length != Bones.All) throw new ArgumentException("a body has " + Bones.All + " bones, not " + joints.Length);
            Rest = joints; Eyes = eyes; Standing = standing;
            From = new P3[Bones.All];
            for (var i = 0; i < Bones.All; i++) From[i] = Bones.Up[i] < 0 ? joints[i] : joints[i] - joints[Bones.Up[i]];
            LeftRoll = From[Bones.LeftHand].Unit; RightRoll = From[Bones.RightHand].Unit;
            SkinAt = skinAt; SkinTurned = skinTurned;
            if (skinAt == null || skinTurned == null) { var stands = new Joints(this); stands.Set(standing); stands.All(out SkinAt, out SkinTurned); }
        }

        // From the game's own model: where its joints are in the T-pose, and where and how they stand in the suit, which is where the skin was fitted. What it says of fingers isn't used. eyes: in the standing suit.
        public static Skeleton Fitted(P3[] joints, P3[] stood, Q4[] stands, P3 eyes)
        {
            joints = (P3[])joints.Clone(); stood = (P3[])stood.Clone(); stands = (Q4[])stands.Clone(); var standing = new BodyPose();
            for (var b = 0; b < Bones.All; b++)   // each comes after the one it hangs on
            {
                var up = Bones.Up[b];
                // The model's own twist bones are turned 10 degrees against the elbow. Only we move ours, so they can stand as the elbow does, or the forearms would be wrung in every pose.
                if (b >= Bones.Count) { stands[b] = stands[up]; joints[b] = joints[up] + stands[up].Back * (stood[b] - stood[up]); }
                // Its fingers don't fit the suit's gloves. Those have joints of their own, which rest as the glove was made.
                if (Bones.IsFinger(b)) { var hand = Bones.Worked(b); stands[b] = stands[hand]; stood[b] = stood[hand] + stands[hand] * Glove.At(b); joints[b] = joints[hand] + Glove.At(b); }
                if (b < Bones.Count) standing.Turn[b] = up < 0 ? stands[b].Unit : (stands[up].Back * stands[b]).Unit;
            }
            standing.Move = stood[Bones.Pelvis] - joints[Bones.Pelvis];
            // The eyes are known for the standing suit. In the T-pose the head may be a little elsewhere.
            return new Skeleton(joints, stands[Bones.Head].Back * (eyes - stood[Bones.Head]) + joints[Bones.Head], standing, stood, stands);
        }
    }

    // How far each bone has turned since the T-pose, as seen from the bone it hangs on, in the body's own axes.
    // So it doesn't matter which way a bone's own axes point in any tool. Bones keep their length: only the pelvis moves.
    public sealed class BodyPose
    {
        public readonly Q4[] Turn = new Q4[Bones.Count];
        public P3 Move;

        public BodyPose() { Clear(); }

        public void Clear() { for (var i = 0; i < Turn.Length; i++) Turn[i] = Q4.None; Move = new P3(); }
        public void Copy(BodyPose from) { Array.Copy(from.Turn, Turn, Turn.Length); Move = from.Move; }

        // Brings this pose nearer to another one: 0 leaves it, 1 makes it the same. upper: hips and legs stay as they are.
        // way: for a fade that takes a while, one for each bone, kept between the frames: which way round it goes.
        public void Fade(BodyPose to, float much, bool upper = false, Q4[] way = null)
        {
            if (much <= 0) return;
            for (var i = upper ? Bones.Spine1 : 0; i < Turn.Length; i++)
            {
                if (much >= 1) { Turn[i] = to.Turn[i]; if (way != null) way[i] = new Q4(); }
                else Turn[i] = way == null ? Q4.Mix(Turn[i], to.Turn[i], much) : Q4.Mix(Turn[i], to.Turn[i], much, ref way[i]);
            }
            if (!upper) Move = much >= 1 ? to.Move : P3.Mix(Move, to.Move, much);
        }

        // How far the joint that is furthest from there has to turn, in degrees. Fingers don't count: they are small.
        public float Far(BodyPose from, bool upper = false)
        {
            var far = 0f; for (var i = upper ? Bones.Spine1 : 0; i < Turn.Length; i++) if (!Bones.IsFinger(i)) far = Math.Max(far, Q4.Apart(from.Turn[i], Turn[i]));
            return far;
        }

        // Makes this pose the change that led to it from another one.
        public void Since(BodyPose from)
        {
            for (var i = 0; i < Turn.Length; i++) Turn[i] = (from.Turn[i].Back * Turn[i]).Unit;
            Move -= from.Move;
        }

        // Puts a change on top. Each bone turns about its own axes, so the change is as large in every pose, and an elbow goes on bending as elbows do.
        public void Add(BodyPose change)
        {
            for (var i = 0; i < Turn.Length; i++)
            {
                var was = Turn[i]; Turn[i] = (was * change.Turn[i]).Unit; if (i != Bones.LeftKnee && i != Bones.RightKnee) continue;
                var by = change.Turn[i].AngleAbout(P3.Right); Turn[i] = (Q4.About(P3.Right, Knee(was.AngleAbout(P3.Right), by) - by) * Turn[i]).Unit;
            }
            Move += change.Move;
        }

        // How much further a knee can bend, or back: it bends one way only. bent, by: degrees.
        public static float Knee(float bent, float by) { return Math.Max(Math.Min(0, 2 - bent), Math.Min(Math.Max(0, 125 - bent), by)); }
    }

    // Where a pose puts the joints, in the body's own space. Every change below moves what hangs on that bone along.
    // Fingers are left out: nothing asks where they are, and Unity works that out for the skin anyway.
    public sealed class Joints
    {
        static readonly int[][] sWith = MakeWith();
        static int[][] MakeWith() { var w = new int[Bones.Count][]; for (var i = 0; i < w.Length; i++) w[i] = Bones.From(i, false); return w; }

        public readonly Skeleton Body;
        public readonly BodyPose Pose = new BodyPose();
        readonly Q4[] mTurn = new Q4[Bones.Count];
        readonly P3[] mAt = new P3[Bones.Count];

        public Joints(Skeleton body) { Body = body; Update(Bones.Pelvis); }

        public P3 At(int bone) { return mAt[bone]; }

        // How far a bone has turned since the T-pose, all in all.
        public Q4 Turned(int bone) { return mTurn[bone]; }

        // A point that is fixed to a bone, given by where it is in the T-pose.
        public P3 On(int bone, P3 inRest) { return mAt[bone] + mTurn[bone] * (inRest - Body.Rest[bone]); }

        public P3 Eyes => On(Bones.Head, Body.Eyes);

        public void Set(BodyPose pose) { Pose.Copy(pose); Update(Bones.Pelvis); }

        // After changing Pose by hand: from this bone on.
        public void Update(int bone)
        {
            foreach (var i in sWith[bone])
            {
                var up = Bones.Up[i];
                if (up < 0) { mAt[i] = Body.Rest[i] + Pose.Move; mTurn[i] = Pose.Turn[i]; continue; }
                mAt[i] = mAt[up] + mTurn[up] * Body.From[i];
                mTurn[i] = mTurn[up] * Pose.Turn[i];
            }
        }

        // All of them, with the fingers and the skin of the forearms.
        public void All(out P3[] at, out Q4[] turned)
        {
            at = new P3[Bones.All]; turned = new Q4[Bones.All];
            for (var i = 0; i < Bones.All; i++)
            {
                var up = Bones.Up[i]; var turn = i < Bones.Count ? Pose.Turn[i] : Rolled(i == Bones.RightTwist);
                at[i] = up < 0 ? Body.Rest[i] + Pose.Move : at[up] + turned[up] * Body.From[i]; turned[i] = up < 0 ? turn : turned[up] * turn;
            }
        }

        Q4 Above(int bone) { return Bones.Up[bone] < 0 ? Q4.None : mTurn[Bones.Up[bone]]; }

        // Turns a bone about its joint, in the body's axes, on top of how it is.
        public void Turn(int bone, Q4 by) { Put(bone, by * mTurn[bone]); }

        // Makes a bone stand like this, in the body's axes, whatever it hangs on.
        public void Put(int bone, Q4 turned)
        {
            Pose.Turn[bone] = (Above(bone).Back * turned).Unit;
            Update(bone);
        }

        // Turns a row of bones so that the last of them ends up like this, each by about the same amount.
        public void Share(int[] row, Q4 turned)
        {
            var last = row[row.Length - 1];
            for (var i = 0; i < row.Length; i++) Turn(row[i], (turned * mTurn[last].Back).Part(1f / (row.Length - i)));
        }

        // Two bones and a goal: an arm to a grip, a leg to a wall. bend: which way the elbow or knee points.
        // much: how far to go from the pose as it is towards that. Returns by how much the goal is too far away.
        public float Reach(int first, P3 goal, P3 bend, float much = 1)
        {
            int second = first + 1, end = first + 2;
            float ab = Body.From[second].Length, bc = Body.From[end].Length;
            var to = goal - mAt[first]; var far = to.Length;
            var line = far > 1e-5f ? to * (1 / far) : (mAt[end] - mAt[first]).Unit;
            var d = Math.Max(Math.Abs(ab - bc) + 0.01f, Math.Min((ab + bc) * 0.998f, far));
            var side = bend.Across(line);
            if (side.Length < 0.01f) side = (mAt[second] - mAt[first]).Across(line);   // the goal lies exactly where the elbow should point
            if (side.Length < 0.001f) side = P3.Cross(line, Math.Abs(line.X) < 0.9f ? P3.Right : P3.Up);
            side = side.Unit;
            var cos = Math.Max(-1, Math.Min(1, (ab * ab + d * d - bc * bc) / (2 * ab * d)));
            var middle = mAt[first] + line * (ab * cos) + side * (ab * (float)Math.Sqrt(1 - cos * cos)); var tip = mAt[first] + line * d;

            Q4 a = Pose.Turn[first], b = Pose.Turn[second];
            Turn(first, Q4.Between(mAt[second] - mAt[first], middle - mAt[first]));
            Turn(second, Q4.Between(mAt[end] - mAt[second], tip - mAt[second]));
            if (much < 1)
            {
                Pose.Turn[first] = Q4.Mix(a, Pose.Turn[first], much); Pose.Turn[second] = Q4.Mix(b, Pose.Turn[second], much);
                Update(first);
            }
            return Math.Max(0, far - d);
        }

        // How much the skin of a forearm rolls: half as far as the hand does. All of it at the wrist would wring the sleeve like a sweet wrapper.
        // Counted from the standing pose, because the skin was fitted there.
        public Q4 Rolled(bool right)
        {
            var hand = right ? Bones.RightHand : Bones.LeftHand; var along = right ? Body.RightRoll : Body.LeftRoll;
            var roll = Pose.Turn[hand].AngleAbout(along) - Body.Standing.Turn[hand].AngleAbout(along);
            if (roll > 180) roll -= 360; else if (roll < -180) roll += 360;
            return Q4.About(along, roll / 2);
        }
    }
}
