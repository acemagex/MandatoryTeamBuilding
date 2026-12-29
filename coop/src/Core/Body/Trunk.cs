// Keeps a blow from pushing hands into the suit. A blow is made over the idle: on top of another move, the same turns of an arm would take a hand that
// is in front of the chest right into it, and a chest that bends down takes a hand that lies on a leg into that. Hands that a clip needs on a leg go along with it; the rest is pushed out.
using System;

namespace ShipCoop
{
    public static class Trunk
    {
        // The trunk as three blocks with round corners, that go with the upper spine, the lowest and the hips. Middle: seen from that joint, in the T-pose. Measured on the
        // game's suit with its chest plate, and as much larger as a hand or a sleeve is thick from its bones to its skin.
        sealed class Block { public int Bone; public P3 Middle, Half; }
        static readonly Block[] sBlocks =
        {
            new Block { Bone = Bones.Spine3, Middle = new P3(0, -0.14f, 0.087f), Half = new P3(0.22f, 0.21f, 0.25f) },
            new Block { Bone = Bones.Spine1, Middle = new P3(0, 0, 0.07f), Half = new P3(0.24f, 0.21f, 0.24f) },
            new Block { Bone = Bones.Pelvis, Middle = new P3(0, -0.03f, 0.01f), Half = new P3(0.27f, 0.21f, 0.235f) }
        };
        const float Palm = 0.085f, Fingers = 0.19f;   // metres from the wrist: the middle of the palm, and the tips of half bent fingers
        const float Leg = 0.165f;    // metres from the line between hip and knee to a hand that lies on the thigh. The clips have 14 to 18 cm where they pat it
        const float Near = 0.5f;     // and from here on, a hand that is needed there goes along with that leg

        // What a hand can be in, the trunk and either thigh, and the bone it goes with.
        static readonly int[] sParts = { Bones.Spine3, Bones.LeftHip, Bones.RightHip };

        // How many metres a point is inside, less than nothing outside, and which way it is from the middle: ahead, back or to a side, never up or down, or a hand between two blocks would
        // be thrown from one to the other.
        public static float Depth(Joints body, P3 at, out P3 way)
        {
            var most = float.MinValue; way = P3.Ahead;
            foreach (var b in sBlocks)
            {
                var turned = body.Turned(b.Bone); var p = turned.Back * (at - body.At(b.Bone)) - b.Middle; float x = p.X / b.Half.X, y = p.Y / b.Half.Y, z = p.Z / b.Half.Z;
                y *= y; x *= x * x; z *= z * z;
                var edge = y < 1 ? (float)Math.Sqrt(Math.Sqrt(1 - y * y)) : 0; var here = (float)Math.Sqrt(Math.Sqrt(x * p.X / b.Half.X + z * p.Z / b.Half.Z));   // the fourth power makes a circle nearly a square
                if (here < 0.01f) here = 0.01f;
                var grows = new P3(x / b.Half.X, 0, z / b.Half.Z) * (1 / (here * here * here)); var steep = grows.Length; if (steep < 0.01f) { grows = P3.Ahead; steep = 1 / b.Half.Z; }
                var deep = y < 1 ? (edge - here) / steep : -y; if (deep <= most) continue;
                most = deep; way = turned * grows.Unit;
            }
            return most;
        }

        // The same for a thigh, round and as thick everywhere. The way out is straight away from its middle line.
        public static float InThigh(Joints body, int hip, P3 at, out P3 way)
        {
            P3 from = body.At(hip), along = body.At(hip + 1) - from; var off = at - from - along * Math.Max(0, Math.Min(1, P3.Dot(at - from, along) / Math.Max(1e-6f, P3.Dot(along, along)))); var far = off.Length;
            way = far > 1e-4f ? off * (1 / far) : body.Turned(hip) * P3.Ahead; return Leg - far;
        }

        static float Inside(Joints body, int part, P3 at, out P3 way) { return part == Bones.Spine3 ? Depth(body, at, out way) : InThigh(body, part, at, out way); }

        // A hand on a leg, or on its way there, goes along with that leg: it stands to it as it would without the blow. How near it is changes smoothly, so nothing starts with a jerk, as when
        // a hand is pushed out at the moment it touches. much: how far the clip needs the hands somewhere.
        public static void Along(Joints calm, Joints struck, int shoulder, float much)
        {
            var hand = shoulder + 2; var palm = Point(calm, shoulder, 0); float left = Nearness(calm, Bones.LeftHip, palm), right = Nearness(calm, Bones.RightHip, palm); much *= Math.Max(left, right); if (much <= 0) return;
            Carried(calm, struck, Bones.LeftHip, hand, out var atLeft, out var turnLeft); Carried(calm, struck, Bones.RightHip, hand, out var atRight, out var turnRight); var share = right / (left + right);
            var turn = Q4.Mix(struck.Turned(hand), Q4.Mix(turnLeft, turnRight, share), much);
            struck.Reach(shoulder, P3.Mix(struck.At(hand), P3.Mix(atLeft, atRight, share), much), struck.At(shoulder + 1) - struck.At(shoulder)); struck.Put(hand, turn);
        }

        static float Nearness(Joints body, int hip, P3 at) { var x = Math.Max(0, Math.Min(1, 1 + InThigh(body, hip, at, out _) / (Near - Leg))); return x * x * (3 - 2 * x); }

        static void Carried(Joints calm, Joints struck, int by, int bone, out P3 at, out Q4 turn)
        {
            var moved = struck.Turned(by) * calm.Turned(by).Back; at = struck.At(by) + moved * (calm.At(bone) - calm.At(by)); turn = (moved * calm.Turned(bone)).Unit;
        }

        // Moves a hand out again, to the side where it was without the blow, if the blow has pushed it or its forearm in. What was inside before may stay: that is how the clip has it.
        public static void Spare(Joints calm, Joints struck, int shoulder)
        {
            for (var time = 0; time < 3; time++)
            {
                var by = new P3(); var most = 0.0005f;
                for (var i = 0; i < 4; i++)
                    foreach (var part in sParts)
                    {
                        if (i == 3 && part == Bones.Spine3) continue;   // at the chest the palm is enough: holding the tips off there too makes the arm jump
                        var from = Point(struck, shoulder, i); var deep = Inside(struck, part, from, out _); if (deep <= 0) continue;
                        var allowed = Math.Max(0, Inside(calm, part, Point(calm, shoulder, i), out var way)); if (deep <= allowed) continue;
                        way = struck.Turned(part) * (calm.Turned(part).Back * way);
                        float inside = 0, outside = 0.7f; for (var half = 0; half < 11; half++) { var middle = (inside + outside) / 2; if (Inside(struck, part, from + way * middle, out _) > allowed) inside = middle; else outside = middle; }
                        if (outside > most) { most = outside; by = way * outside; }
                    }
                if (by.Length <= 0) return;
                var stands = struck.Turned(shoulder + 2); struck.Reach(shoulder, struck.At(shoulder + 2) + by, struck.At(shoulder + 1) - struck.At(shoulder)); struck.Put(shoulder + 2, stands);
            }
        }

        // The palm, the wrist, the middle of the forearm, and the fingertips.
        static P3 Point(Joints body, int shoulder, int which)
        {
            var hand = body.At(shoulder + 2);
            return which == 0 || which == 3 ? hand + body.Turned(shoulder + 2) * P3.Right * ((shoulder == Bones.RightShoulder ? 1 : -1) * (which == 0 ? Palm : Fingers)) : which == 1 ? hand : P3.Mix(body.At(shoulder + 1), hand, 0.5f);
        }
    }
}
