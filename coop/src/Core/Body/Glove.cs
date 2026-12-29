// The suit's own hand: where the joints of its fingers are, and which of them each point of the glove follows. No Unity.
// The game's hand is wider than the suit's glove and has longer fingers. On its joints each finger of the glove bent at the wrong place, and the nearest skin of the game's body, where
// all else of the suit takes its weights from, was often that of the finger beside it. So the glove has joints of its own, measured on its shape, and its weights come from those
// alone. Where the numbers are from: docs/design/player-body.md, "The suit's own hand".
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public static class Glove
    {
        const int Each = 3;                  // joints of a finger
        const float Sink = 0.012f;           // each point is looked at from this far under the skin: there two fingers that nearly touch lie well apart
        const float Shared = 0.015f;         // skin that is this much further from one finger than from another no longer follows it
        const int Web = 8;                   // rounds of evening out, on the skin, which finger a point belongs to. In a web two points half a millimetre apart face two fingers, and a spike of skin was drawn out between them
        const float Knuckle = 0.016f, Root = 0.022f, Middle = 0.009f, Last = 0.008f;   // how far before and after a joint the skin goes over from one bone to the next. Root: the thumb's

        // Metres from the wrist, on the right, as the glove was made: along the arm outwards, up, ahead. The left one is its mirror image. In the order of the bones' numbers.
        // The joints and the tip of each finger lie in one plane, so it bends like a hinge, and at rest it is bent a little towards the palm already: a solver needs both.
        static readonly P3[] sAt =
        {
            new P3(0.1211f, -0.0074f, 0.0668f), new P3(0.1704f, -0.0217f, 0.0874f), new P3(0.2013f, -0.0320f, 0.1003f),      // index
            new P3(0.1269f, -0.0044f, 0.0443f), new P3(0.1833f, -0.0177f, 0.0570f), new P3(0.2197f, -0.0277f, 0.0652f),      // middle
            new P3(0.1240f, -0.0071f, -0.0061f), new P3(0.1699f, -0.0256f, -0.0086f), new P3(0.1964f, -0.0374f, -0.0100f),   // pinky
            new P3(0.1270f, -0.0050f, 0.0198f), new P3(0.1810f, -0.0195f, 0.0225f), new P3(0.2158f, -0.0312f, 0.0242f),      // ring
            new P3(0.0331f, -0.0170f, 0.0389f), new P3(0.0786f, -0.0370f, 0.0716f), new P3(0.1069f, -0.0563f, 0.0923f)       // thumb
        };
        static readonly P3[] sTips = { new P3(0.2274f, -0.0417f, 0.1112f), new P3(0.2480f, -0.0366f, 0.0717f), new P3(0.2204f, -0.0495f, -0.0114f), new P3(0.2440f, -0.0417f, 0.0256f), new P3(0.1279f, -0.0747f, 0.1078f) };

        // Where a finger's joint is in the T-pose, seen from its wrist.
        public static P3 At(int bone) { var right = bone > Bones.RightHand; return Side(sAt[bone - (right ? Bones.RightHand : Bones.LeftHand) - 1], right); }

        // Where the glove ends beyond a finger's last joint, in the middle of the finger. No bone is there, but whoever poses a hand has to know it. finger: in the order of the bones' numbers.
        public static P3 Tip(bool right, int finger) { return Side(sTips[finger], right); }

        static P3 Side(P3 p, bool right) { return right ? p : new P3(-p.X, p.Y, p.Z); }

        // How much a point of the right glove follows each bone: the hand first, then its fingers' joints in the order of their numbers. It adds up to one.
        // p: from the wrist in the T-pose. outward: the way its skin faces.
        public static float[] Share(P3 p, P3 outward) { var near = new float[sTips.Length]; p = Under(p, outward); Nearest(p, near, 0); return Along(p, near, 0); }

        // Where a point is looked at from: inside the glove. Where the skin is folded, as at the rim of the pads under the fingertips, it faces inwards, so the way in is the other one.
        static P3 Under(P3 p, P3 outward)
        {
            P3 under = p - outward * Sink, over = p + outward * Sink; var here = Off(p);
            return Off(under) < here ? under : Off(over) < here ? over : p;
        }

        // Which fingers a point belongs to, from there on in near.
        static void Nearest(P3 p, float[] near, int o)
        {
            var least = Off(p); for (var f = 0; f < sTips.Length; f++) { var one = Math.Max(0, 1 - (Off(p, f) - least) / Shared); near[o + f] = one * one; }
        }

        // And from that which bones, by how far along each of those fingers it is.
        static float[] Along(P3 p, float[] near, int o)
        {
            var much = new float[1 + Bones.Fingers]; var sum = 0f; for (var f = 0; f < sTips.Length; f++) sum += near[o + f];
            for (var f = 0; f < sTips.Length; f++)
            {
                var left = near[o + f] / sum; if (!(left > 0)) continue; var before = new P3();
                for (var k = 0; k < Each; k++)
                {
                    // The skin goes over in the plane that lies half way between the bones on either side.
                    P3 at = Joint(f, k), after = Joint(f, k + 1); var half = k == 1 ? Middle : k == 2 ? Last : f == sTips.Length - 1 ? Root : Knuckle;
                    var beyond = left * Smooth((P3.Dot(p - at, ((at - before).Unit + (after - at).Unit).Unit) + half) / (2 * half));
                    much[k == 0 ? 0 : f * Each + k] += left - beyond; left = beyond; before = at;
                }
                much[f * Each + Each] += left;
            }
            return much;
        }

        static P3 Joint(int finger, int number) { return number < Each ? sAt[finger * Each + number] : sTips[finger]; }
        static float Smooth(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        // How far a point is from the nearest finger, from this one, and from one of its bones.
        static float Off(P3 p) { var least = float.MaxValue; for (var f = 0; f < sTips.Length; f++) least = Math.Min(least, Off(p, f)); return least; }
        static float Off(P3 p, int finger) { var least = float.MaxValue; var from = new P3(); for (var k = 0; k <= Each; k++) { var to = Joint(finger, k); least = Math.Min(least, Off(p, from, to)); from = to; } return least; }
        static float Off(P3 p, P3 a, P3 b) { var d = b - a; return (p - a - d * Math.Max(0, Math.Min(1, P3.Dot(p - a, d) / P3.Dot(d, d)))).Length; }

        // Shares out anew what a part of the suit has of a hand and its fingers. Elbows keep theirs, so a sleeve goes over into a glove as before.
        public static void Weigh(BodyShape part, Fabric f, Skeleton body)
        {
            // Points at one place must get the same, or the mesh comes apart there: also where each has its own idea of outward.
            var outward = new P3[f.Count]; for (var i = 0; i < part.At.Length; i++) outward[f.Id[i]] += part.Out[i];
            var skin = part.Skin; var shares = new float[f.Count][]; var held = new float[f.Count]; var hands = new int[f.Count]; var from = new P3[f.Count]; var near = new float[f.Count * sTips.Length]; var any = false;
            for (var n = 0; n < f.Count; n++)
            {
                var o = f.First[n] * 4; for (var k = o; k < o + 4; k++) if (skin.Weight[k] > 0 && Hand(skin.Bone[k]) > 0) { held[n] += skin.Weight[k]; hands[n] = Hand(skin.Bone[k]); }
                if (held[n] <= 0) continue;
                var hand = hands[n]; var back = body.SkinTurned[hand].Back; var right = hand == Bones.RightHand;
                from[n] = Under(Side(back * (f.At[f.First[n]] - body.SkinAt[hand]), right), Side(back * outward[n].Unit, right)); Nearest(from[n], near, n * sTips.Length); shares[n] = Along(from[n], near, n * sTips.Length); any = true;
            }
            if (!any) return;
            var stiff = part.Parts[0].Kind == SuitPart.Gloves ? Plates(f, shares) : new bool[f.Count];
            f.Smooth(ref near, sTips.Length, Web, null);
            for (var n = 0; n < f.Count; n++) if (stiff[n]) { Array.Clear(shares[n], 0, shares[n].Length); shares[n][0] = 1; } else if (shares[n] != null) shares[n] = Along(from[n], near, n * sTips.Length);
            var sum = new float[Bones.All]; var made = new bool[f.Count];
            for (var i = 0; i < part.At.Length; i++)
            {
                var n = f.Id[i]; if (shares[n] == null) continue; var first = f.First[n];
                if (!made[n])
                {
                    made[n] = true; Array.Clear(sum, 0, sum.Length); var room = 4; for (var k = first * 4; k < first * 4 + 4; k++) if (skin.Weight[k] > 0 && Hand(skin.Bone[k]) == 0) { sum[skin.Bone[k]] += skin.Weight[k]; room--; }
                    Strongest(shares[n], room); for (var b = 0; b < shares[n].Length; b++) sum[hands[n] + b] += held[n] * shares[n][b];
                    skin.Pack(first, sum, 0, Bones.All, null);
                }
                if (i != first) { Array.Copy(skin.Bone, first * 4, skin.Bone, i * 4, 4); Array.Copy(skin.Weight, first * 4, skin.Weight, i * 4, 4); }
            }
        }

        // A point has room for four bones. What finds none goes to the others of the hand, not to the forearm as well.
        static void Strongest(float[] much, int room)
        {
            var sum = 0f;
            for (var had = much.Count(w => w > 0); had > room; had--) { var least = -1; for (var b = 0; b < much.Length; b++) if (much[b] > 0 && (least < 0 || much[b] < much[least])) least = b; much[least] = 0; }
            foreach (var w in much) sum += w; for (var b = 0; b < much.Length; b++) much[b] /= sum;
        }

        // The hand that a bone belongs to, or 0.
        static int Hand(int bone) { bone = bone < Bones.Count && Bones.IsFinger(bone) ? Bones.Worked(bone) : bone; return bone == Bones.LeftHand || bone == Bones.RightHand ? bone : 0; }

        // The plate on the back of the hand lies over the knuckles and doesn't bend with them. It is the loose piece that lies across several fingers and goes no further than their first bones.
        static bool[] Plates(Fabric f, float[][] shares)
        {
            var stiff = new bool[f.Count]; var piece = f.Pieces(); var fingers = new Dictionary<int, HashSet<int>>(); var bends = new HashSet<int>();
            for (var n = 0; n < f.Count; n++)
            {
                if (shares[n] == null) continue; var of = piece[f.First[n]]; if (!fingers.TryGetValue(of, out var on)) fingers[of] = on = new HashSet<int>();
                for (var b = 1; b <= Bones.Fingers; b++) if (shares[n][b] > 0.25f) { on.Add((b - 1) / Each); if ((b - 1) % Each == 2) bends.Add(of); }
            }
            for (var n = 0; n < f.Count; n++) { var of = piece[f.First[n]]; stiff[n] = shares[n] != null && !bends.Contains(of) && fingers[of].Count > 2; }
            return stiff;
        }
    }
}
