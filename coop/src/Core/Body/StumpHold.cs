// How a living player holds what is left of a limb that is off. The cut can be anywhere, so no clip knows where the end is. An arm comes in front of the chest and a leg is drawn up, to where the other hand gets at
// the end, and the palm lies on it. Where it doesn't fit there, it holds the limb right above the cut, and when that is out of reach, above the joint: nobody gets at the end of a shin without folding up. For a leg that is off near the hip it presses on the groin, and for an arm that is off near the shoulder on the chest beside it.
// Tried once, when the limb comes off, on the map of the suit without what is gone (Girth.Without). It may run on any thread. The body around it: Flinch.cs. The rule: docs\animation-pipeline.md, "What the mod's code works out".
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class StumpHold
    {
        public readonly Press[] Hands = new Press[2];   // the right one first. That of the arm that is off says where what is left of it is held
        public P3 Hip, Knee;                            // how much further a leg is drawn up than after a hole in it: degrees, as Flinch has them
        public bool OnEnd;                              // the palm is on the end, and not on the limb above it
        public float Score = float.MaxValue;            // how good it is, all in all (see Presses.Judge)
        internal Joints[] Stands; internal P3 End;
    }

    public static partial class Presses
    {
        const float Glove = 0.046f;                          // from the palm's bones to the end of a stump. With Skin the glove sinks into it by a centimetre, as measured on the suit
        const float Above = 4, Joint = 12, Groin = 20;       // how much worse a hand on the limb is than one on its end, one beyond the joint, on the thigh when the shin is off, and one that presses on the groin or on the chest
        const float NoHand = 60;                             // and none at all
        internal const float Opens = 4.9f, Lowers = 5.4f;    // when the hand leaves, and when the arm does, by the reaction's clock. It doesn't get that far before the stump is closed
        const float Thigh = 0.09f, Shin = 0.075f;            // how thick a leg is, from the middle
        const float LegTakes = 1.4f, ArmTakes = 1.25f;       // how much longer than to a hole a hand takes to a stump: that comes to meet it, and the elbow would snap open or shut
        const int Ways = 6;                                  // so many ways to hold the limb are tried with the hand

        // Which way the upper arm and the forearm go, as the upper chest sees them, for the right one. For an arm that is off above the elbow only the first counts.
        static readonly P3[] sUpper = { new P3(0.25f, -0.85f, 0.45f), new P3(0.1f, -0.6f, 0.8f), new P3(0.45f, -0.6f, 0.65f), new P3(0.1f, -0.3f, 0.95f), new P3(0.5f, -0.35f, 0.8f), new P3(-0.15f, -0.5f, 0.85f), new P3(0.7f, -0.5f, 0.5f), new P3(0.4f, -0.9f, 0.15f) };
        static readonly P3[] sLower = { new P3(-0.8f, 0.1f, 0.6f), new P3(-0.6f, 0.5f, 0.6f), new P3(-0.9f, -0.2f, 0.35f), new P3(-0.4f, 0, 0.9f), new P3(-0.5f, -0.4f, 0.8f), new P3(-0.3f, 0.7f, 0.65f), new P3(0, 0.3f, 0.95f) }, sGone = { new P3(-0.5f, 0.2f, 0.85f) };

        // stands: how he stands meanwhile, the second one as he has settled, and drawn: how far a leg is drawn up in each of them, from 0 to 1. on: what is left, as Stumps gives it.
        // free: the hand that would hold it is there and has nothing else to do. Without it the limb still goes where it hurts least.
        public static StumpHold Hold(Girth girth, Joints[] stands, float[] drawn, Stump on, int number, bool free)
        {
            var best = new StumpHold(); if (girth == null || stands.Length == 0) return best; girth = girth.Without(on);
            foreach (var held in Bones.IsArm(on.Bone) ? Raised(girth, stands, on, number) : DrawnUp(girth, stands, drawn, on))
            {
                if (held.Score >= best.Score) break;   // they come in order, and the hand only adds to it
                var hand = free ? Laid(girth, held.Stands, on, number, out held.OnEnd) : null; held.Score += hand == null ? NoHand : hand.Score; held.Hands[on.Right ? 0 : 1] = hand; if (held.Score < best.Score) best = held;
                if (!free) break;
            }
            var hold = on.Right ? 0 : 1; if (free && best.Stands != null && best.Hands[hold] == null && Bones.IsArm(on.Bone)) { var hand = Beside(girth, best.Stands, on, number); if (hand != null) { best.Hands[hold] = hand; best.Score += hand.Score - NoHand; } }
            return best;
        }

        // What is left of an arm is too short to hold, or its slanted end leaves no room: then the palm lies on the chest, in front of that shoulder and a little towards the middle.
        static Press Beside(Girth girth, Joints[] stands, Stump on, int number)
        {
            var calm = stands[1]; var limb = Bones.Limb(on.Bone); var spot = calm.At(limb == 4 ? Bones.RightShoulder : Bones.LeftShoulder) + calm.Turned(Bones.Spine3) * new P3(limb == 4 ? -0.06f : 0.06f, 0, 0.12f);
            var hand = Put(girth, stands, Bones.Spine3, calm.Turned(Bones.Spine3).Back * (spot - calm.At(Bones.Spine3)), on.Right, number, Opens, null, limb); if (hand != null) { hand.Since = 0.35f; hand.Score += Groin; } return hand;
        }

        // How much of a bone of that limb is left: 0 nothing, 1 all of it.
        static float Left(Skeleton body, Stump on, int bone)
        {
            if (bone != on.Bone) return bone < on.Bone ? 1 : 0; var along = body.From[bone + 1]; return P3.Dot(on.At, along) / P3.Dot(along, along);
        }

        // The best few of them, each a bit different from the others: what looks best without the hand may be where it can't lie.
        static List<StumpHold> Few(List<StumpHold> all)
        {
            var few = new List<StumpHold>(); foreach (var one in all.OrderBy(o => o.Score)) if (few.All(f => (f.End - one.End).Length > 0.05f)) { few.Add(one); if (few.Count == Ways) break; }
            return few;
        }

        // An arm: its end in front of the chest, near the other shoulder, and what is left of it out of the chest.
        static List<StumpHold> Raised(Girth girth, Joints[] stands, Stump on, int number)
        {
            var right = Bones.Limb(on.Bone) == 4; int s = right ? 1 : -1, first = right ? Bones.RightShoulder : Bones.LeftShoulder, other = right ? Bones.LeftShoulder : Bones.RightShoulder; var calm = stands[1]; var body = calm.Body;
            float upper = body.From[first + 1].Length, fore = body.From[first + 2].Length, upTo = Left(body, on, first), downTo = Left(body, on, first + 1); var j = new Joints(body); var all = new List<StumpHold>(); var from = calm.Turned(Bones.Spine3).Back * (calm.At(first) - calm.At(Bones.Spine3));
            foreach (var u in sUpper) foreach (var l in downTo > 0 ? sLower : sGone)
            {
                P3 up = new P3(u.X * s, u.Y, u.Z).Unit, low = new P3(l.X * s, l.Y, l.Z).Unit; if (P3.Dot(up, low) < -0.7f) continue;   // the elbow would be folded shut
                var limb = new Press { Number = number * 4 + 3, Bone = Bones.Spine3, At = from + up * upper + low * fore, Loose = true, Elbow = up, Until = Lowers }; j.Set(calm.Pose); Lead(j, limb, right);
                P3 shoulder = j.At(first), elbow = j.At(first + 1), wrist = j.At(first + 2), end = j.At(on.Bone) + j.Turned(on.Bone) * on.At; var deep = girth.Depth(j, Bones.Pelvis, end) + 0.05f;
                for (var share = 0.55f; share < 1; share += 0.13f) if (share <= upTo) deep = Math.Max(deep, girth.Depth(j, Bones.Pelvis, P3.Mix(shoulder, elbow, share)) + Upper - 0.02f);
                for (var i = 0; i < Girth.Shares.Length; i++) if (Girth.Shares[i] <= downTo) deep = Math.Max(deep, girth.Depth(j, Bones.Pelvis, P3.Mix(elbow, wrist, Girth.Shares[i])) + girth.Sleeve[i]);
                var one = new StumpHold { End = end, Score = Clips * Math.Max(0, deep - 0.005f) + 30 * Math.Max(0, (end - j.At(other)).Length - 0.36f) + 15 * Math.Max(0, up.Y + 0.35f) }; one.Hands[right ? 0 : 1] = limb; all.Add(one);
            }
            var few = Few(all);
            foreach (var one in few) one.Stands = stands.Select(k => { var with = new Joints(body); with.Set(k.Pose); Lead(with, one.Hands[right ? 0 : 1], right); return with; }).ToArray();
            return few;
        }

        // A leg: drawn up and turned so that its end is within reach, and out of the belly and the other leg.
        static List<StumpHold> DrawnUp(Girth girth, Joints[] stands, float[] drawn, Stump on)
        {
            var left = Bones.Limb(on.Bone) == 1; int hip = left ? Bones.LeftHip : Bones.RightHip, other = left ? Bones.RightHip : Bones.LeftHip, inward = left ? 1 : -1, shoulder = on.Right ? Bones.RightShoulder : Bones.LeftShoulder; var calm = stands[1]; var body = calm.Body;
            float upTo = Left(body, on, hip), downTo = Left(body, on, hip + 1); P3 thigh = Flinch.Log(calm.Pose.Turn[hip]), knee = Flinch.Log(calm.Pose.Turn[hip + 1]); var all = new List<StumpHold>();
            foreach (var flexed in new[] { -62, -78, -94, -110 }) foreach (var aside in new[] { -6, 6, 18 }) foreach (var twist in new[] { -24, 0, 24 }) foreach (var bent in downTo > 0 ? new[] { 62, 84, 104, 122 } : new[] { 88 })
            {
                var one = new StumpHold { Hip = new P3(flexed, twist * inward, aside * inward) - thigh, Knee = new P3(bent, 0, 0) - knee }; var j = Lifted(calm, hip, one, 1); P3 top = j.At(hip), middle = j.At(hip + 1), foot = j.At(hip + 2); var deep = -1f;
                foreach (var share in new[] { 0.7f, 0.85f, 1 }) if (share <= upTo) { var at = P3.Mix(top, middle, share); deep = Math.Max(deep, Math.Max(girth.Depth(j, Bones.Pelvis, at), Math.Max(girth.Depth(j, other, at), girth.Depth(j, other + 1, at))) + Thigh); }
                foreach (var share in new[] { 0.25f, 0.5f, 0.75f, 1 }) if (share <= downTo) { var at = P3.Mix(middle, foot, share); deep = Math.Max(deep, Math.Max(girth.Depth(j, Bones.Pelvis, at), Math.Max(girth.Depth(j, other, at), girth.Depth(j, other + 1, at))) + Shin); }
                one.End = j.At(on.Bone) + j.Turned(on.Bone) * on.At; var far = 0f; for (var k = 0; k < stands.Length; k++) { var with = Lifted(stands[k], hip, one, drawn[k]); far = Math.Max(far, (with.At(on.Bone) + with.Turned(on.Bone) * on.At + (with.Turned(on.Bone) * on.Normal).Unit * Glove - with.At(shoulder)).Length); }   // the hand has to get there in all of them
                var reach = Reach(far);
                if (downTo > 0) { var over = 0f; for (var k = 0; k < stands.Length; k++) { var with = Lifted(stands[k], hip, one, drawn[k]); over = Math.Max(over, (P3.Mix(with.At(hip), with.At(hip + 1), 0.72f) - with.At(shoulder)).Length); } reach = Math.Min(reach, Joint + Reach(over)); }
                one.Score = Clips * Math.Max(0, deep - 0.01f) + reach + 0.03f * Math.Abs(one.Hip.X) + 0.04f * Math.Abs(twist) + 0.06f * Math.Abs(aside - 6) + 0.01f * Math.Abs(one.Knee.X); all.Add(one);
            }
            var few = Few(all); foreach (var one in few) one.Stands = stands.Select((k, i) => Lifted(k, hip, one, drawn[i])).ToArray();
            return few;
        }

        static float Reach(float far) { return 30 * Math.Max(0, far - 0.45f) + 300 * Math.Max(0, far - 0.53f); }   // an arm is 53 cm long, nearly straight

        static Joints Lifted(Joints from, int hip, StumpHold by, float much)
        {
            var pose = new BodyPose(); pose.Copy(from.Pose); pose.Turn[hip] = Flinch.Exp(Flinch.Log(pose.Turn[hip]) + by.Hip * much); pose.Turn[hip + 1] = Flinch.Exp(Flinch.Log(pose.Turn[hip + 1]) + by.Knee * much); var j = new Joints(from.Body); j.Set(pose); return j;
        }

        // The hand on it: flat on the end, or around the limb with its middle 5.5 cm above the cut. Where neither fits, around the limb above the joint, or for a thigh on the trunk in front of the hip.
        static Press Laid(Girth girth, Joints[] stands, Stump on, int number, out bool onEnd)
        {
            var bone = on.Bone; var calm = stands[1]; P3 end = on.At, faces = on.Normal.Unit;
            if (Girth.Of(bone) < 0) { bone--; var back = calm.Turned(bone).Back; end = back * (calm.At(on.Bone) + calm.Turned(on.Bone) * end - calm.At(bone)); faces = back * (calm.Turned(on.Bone) * faces); }   // cut through a hand or a foot, which have no map
            var hand = Laid(girth, stands, on, bone, end, faces, false, number); onEnd = hand != null && hand.Costs <= 0; if (hand != null) return hand; if (Bones.Limb(bone - 1) == Bones.Limb(bone)) return Laid(girth, stands, on, bone - 1, calm.Body.From[bone], calm.Body.From[bone].Unit, true, number);
            if (!Bones.IsLeg(bone)) return null; var spot = calm.At(bone) + calm.Turned(Bones.Pelvis) * new P3(0, 0.05f, 0.15f); hand = Put(girth, stands, Bones.Spine1, calm.Turned(Bones.Spine1).Back * (spot - calm.At(Bones.Spine1)), on.Right, number, Opens, null, null); if (hand != null) { hand.Since = 0.35f; hand.Score += Groin; } return hand;
        }

        static Press Laid(Girth girth, Joints[] stands, Stump on, int bone, P3 end, P3 faces, bool over, int number)
        {
            var right = on.Right; int shoulder = right ? Bones.RightShoulder : Bones.LeftShoulder, side = right ? 1 : -1; var calm = stands[1]; var body = calm.Body;
            float upper = body.From[shoulder + 1].Length, fore = body.From[shoulder + 2].Length, longest = (upper + fore) * 0.97f; var arm = Bones.IsArm(bone); var parts = new List<int> { Bones.Pelvis, Bones.LeftHip, Bones.LeftKnee, Bones.RightHip, Bones.RightKnee };
            if (arm) { var first = right ? Bones.LeftShoulder : Bones.RightShoulder; parts.Add(first); parts.Add(first + 1); }
            var all = parts.ToArray(); var tries = new List<Try>(); var hurt = arm ? Gone : -1;
            void Add(P3 there, P3 out_, P3 fingers, float off, float costs, float thick)
            {
                var one = new Try { Fingers = fingers, Faces = out_, Off = off, Costs = costs, Wrist = there + out_ * thick - fingers * Palm };
                foreach (var e in sElbows) { one.Elbow = new P3(e.X * side, e.Y, e.Z); Judge(girth, calm, calm, bone, shoulder, upper, fore, longest, all, hurt, 100, ref one); if (one.Score < 100) tries.Add(one); }
            }

            P3 u = P3.Cross(faces, Math.Abs(faces.Y) < 0.9f ? P3.Up : P3.Right).Unit, v = P3.Cross(faces, u); P3 Round(double angle) => u * (float)Math.Cos(angle) + v * (float)Math.Sin(angle);
            if (!over) for (var ring = 0; ring < 2; ring++) for (var way = 0; way < (ring == 0 ? 1 : 8); way++) for (var f = 0; f < 16; f++) Add(end + Round(way * Math.PI / 4) * (ring * 0.025f), faces, Round(f * Math.PI / 8), ring * 0.025f, 0, Glove);
            var along = body.From[bone + 1].Unit; u = P3.Cross(along, Math.Abs(along.Y) < 0.9f ? P3.Up : P3.Right).Unit; v = P3.Cross(along, u);
            foreach (var before in over ? new[] { 0.1f, 0.14f, 0.18f } : P3.Dot(end, along) > (arm ? 0.11f : 0.14f) ? new[] { 0.055f } : new float[0]) for (var way = 0; way < 12; way++)
            {
                if (!girth.Surface(bone, end - along * before + Round(way * Math.PI / 6) * 0.12f, out var there, out var out_) || P3.Dot(there - end, faces) > -0.03f) continue;   // a slanted cut has taken that side
                var across = P3.Cross(along, out_).Unit; foreach (var slant in new[] { -30, 0, 30, 150, 180, 210 }) Add(there, out_, Q4.About(out_, slant) * across, 0, over ? Joint : Above, Skin);
            }
            if (!Best(girth, stands, null, bone, shoulder, upper, fore, longest, all, hurt, tries, 480, 40, out var best)) return null;
            var press = new Press { Number = number * 4 + 1, Bone = bone, At = best.Wrist, Turn = Turned(best.Fingers, best.Faces, side), Elbow = best.Elbow, Since = 0.35f, Until = Opens, Open = true, Takes = arm ? ArmTakes : LegTakes, Deep = best.Deep, Off = best.Off, Score = best.Score, Costs = best.Costs };
            var j = new Joints(body); j.Set(calm.Pose); Lead(j, press, right); press.Wrist = (j.Turned(shoulder + 1).Back * j.Turned(shoulder + 2)).Unit; Close(girth, calm, press, right, false); return press;
        }
    }
}
