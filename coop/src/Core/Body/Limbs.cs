// A body that goes limp: its eleven limbs, what each weighs, how far its joint bends, and the shapes to touch. All from the message about a death or a cut and never from the
// suit, so that every PC has the same. The limbs' numbers are those of the messages (docs/design/netcode/n6-bodies.md), so they never change.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public static class Limbs
    {
        public const int Pelvis = 0, Chest = 1, Head = 2, LeftArm = 3, LeftForearm = 4, RightArm = 5, RightForearm = 6, LeftThigh = 7, LeftShin = 8, RightThigh = 9, RightShin = 10;
        public const int Count = 11, All = (1 << Count) - 1;

        public static readonly int[] Up = { -1, Pelvis, Chest, Chest, LeftArm, Chest, RightArm, Pelvis, LeftThigh, Pelvis, RightThigh };   // what each one hangs on, which always has a lower number
        public static readonly int[] Bone = { Bones.Pelvis, Bones.Spine2, Bones.Head, Bones.LeftShoulder, Bones.LeftElbow, Bones.RightShoulder, Bones.RightElbow, Bones.LeftHip, Bones.LeftKnee, Bones.RightHip, Bones.RightKnee };
        public static readonly float[] Mass = { 16, 30, 8, 4, 4, 4, 4, 12, 9, 12, 9 };   // kg, together a person in a suit

        // Metres per second lost, as a share of the speed: while something happens to it, and once nothing has touched it for a while. With the first alone a body never comes to rest.
        public const float Drag = 0.1f; public static float LateDrag => Dials.Bodies.DragLate;

        public static bool Has(int limbs, int limb) { return (limbs >> limb & 1) != 0; }

        // How a joint bends, in degrees from how the suit stands. Low, High: about the line from left to right; more than 0 tips what hangs on it backwards when it hangs down, and forwards when it
        // stands up, as the chest does. Side, Twist: to either side. Stiff: how hard the suit pulls it back, against the others.
        public struct Bend { public float Low, High, Side, Twist, Stiff; public Bend(float low, float high, float side, float twist, float stiff) { Low = low; High = high; Side = side; Twist = twist; Stiff = stiff; }
            // Once the joint is broken: half of all that it can bend further to either side. Twice as far each way would be only 5 degrees more for an elbow that is bent the wrong way.
            public Bend Broken { get { var more = (High - Low) / 2; return new Bend(Math.Max(-Furthest, Low - more), Math.Min(Furthest, High + more), Math.Min(Furthest, Side * 2), Math.Min(Furthest, Twist * 2), Stiff); } }

            // The same for one that a blow has bent to somewhere: it hangs loose around that, and can still go wherever it could before. Unity takes a turn apart into one about the first line and one to the side, and asks each
            // for itself; the two to the side together, as on an egg. Which of the two it counts first, nobody says: there is room for both.
            public Bend Around(P3 to)
            {
                var q = Q4.About(to.Unit, to.Length); double about = 2 * Math.Atan2(q.X, q.W), aside = 2 * Math.Atan2(Math.Sqrt(q.Y * q.Y + q.Z * q.Z), Math.Sqrt(q.X * q.X + q.W * q.W)) * Q4.Degrees, to_ = Math.Atan2(q.Z, q.Y), y = 0, z = 0;
                foreach (var first in new[] { about / 2, -about / 2 }) { y = Math.Max(y, Math.Abs(Math.Cos(to_ + first)) * aside); z = Math.Max(z, Math.Abs(Math.Sin(to_ + first)) * aside); }
                var x = (float)about * Q4.Degrees; var side = Math.Min(Furthest, Math.Max(Side, (float)y + Loose)); var left = Math.Sqrt(Math.Max(0.01, 1 - y * y / side / side));
                return new Bend(Math.Max(-Furthest, Math.Min(Low, x - Loose)), Math.Min(Furthest, Math.Max(High, x + Loose)), side, Math.Min(Furthest, Math.Max(Twist, (float)(z / left) + Loose)), Stiff);
            }
            const float Loose = 15;
        }
        public const float Furthest = 177;   // degrees: Unity's joints go no further
        static readonly Bend sArm = new Bend(-140, 40, 80, 45, 0.7f), sForearm = new Bend(-120, 5, 5, 40, 0.5f), sThigh = new Bend(-95, 20, 30, 20, 1), sShin = new Bend(-5, 110, 5, 10, 0.7f);
        public static readonly Bend[] Bends = { new Bend(), new Bend(-15, 45, 20, 25, 1.6f), new Bend(-25, 30, 20, 45, 0.6f), sArm, sForearm, sArm, sForearm, sThigh, sShin, sThigh, sShin };

        static readonly int[] sEnd = { -1, Bones.Neck1, -1, Bones.LeftElbow, Bones.LeftHand, Bones.RightElbow, Bones.RightHand, Bones.LeftKnee, Bones.LeftFoot, Bones.RightKnee, Bones.RightFoot };

        // Where a limb ends: at the next joint, and the head 20 cm above the neck.
        public static P3 End(Joints pose, int limb) => sEnd[limb] >= 0 ? pose.At(sEnd[limb]) : pose.At(Bone[limb]) + Turned(pose, limb) * P3.Up * 0.2f;

        // How far a limb has turned since the suit stood.
        public static Q4 Turned(Joints pose, int limb) => pose.Turned(Bone[limb]) * pose.Body.SkinTurned[Bone[limb]].Back;

        // How a joint is bent, in degrees about its own lines: X, the one from left to right, as in Bend; Y, the one to the front, and more than 0 is to the right for what hangs down; Z, about the limb.
        public static P3 Bent(Joints pose, int limb)
        {
            var by = (Turned(pose, Up[limb]).Back * Turned(pose, limb)).Unit; if (by.W < 0) by = new Q4(-by.X, -by.Y, -by.Z, -by.W);
            var much = 2 * (float)Math.Acos(Math.Min(1, by.W)) * Q4.Degrees; var about = new P3(by.X, by.Y, by.Z).Unit * much; return new P3(about.X, about.Z, -about.Y);
        }

        // Which limb each bone goes with in a whole body: the nearest one above it. The collarbones and the neck go with the chest.
        public static readonly int[] Of = Enumerable.Range(0, Bones.All).Select(b => { int limb; while ((limb = Array.IndexOf(Bone, b)) < 0) b = Bones.Up[b]; return limb; }).ToArray();
    }

    // A round shape to touch: a line and how thick it is, seen from the bone that carries the limb, while the suit stands.
    public sealed class LimpHull
    {
        public int Limb, Bone;   // Bone: whose shape it is. A forearm's limb has one for the forearm and one for the hand
        public P3 From, To; public float Radius;
        public bool Same(LimpHull other) { return Limb == other.Limb && Bone == other.Bone && Radius == other.Radius && (From - other.From).Length < 1e-5f && (To - other.To).Length < 1e-5f; }
    }

    // How a blow drives a joint that it breaks: hard and fast at first, and then ever more gently, until the loose hold of a broken joint is all that is left. That hold is far too weak to catch an arm. When the drive ended all at
    // once, after 0.15 s, an arm that was still on its way flew 44 degrees too far (run 260, 2026-12-29).
    public static class Snap
    {
        public const float Lasts = 0.6f; const float Hard = 0.2f, Quick = 40, Late = 6, Damps = 1.6f, Brakes = 4;   // seconds; how quick the joint is at first and at the end, in radians a second; how much it is braked, at first and at the end: 2 is without any swing

        // since: seconds since the blow. heavy: how hard it is to turn all that hangs on the joint, in kg m². In Nm for each radian, and for each radian a second.
        public static void Drive(float since, float heavy, out float spring, out float damper)
        {
            var fades = Math.Max(0, (since - Hard) / (Lasts - Hard)); float Down(float from, float to) => from * (float)Math.Pow(to / from, fades);
            var quick = since < Lasts ? Down(Quick, Late) : 0; spring = heavy * quick * quick; damper = heavy * quick * Down(Damps, Brakes);   // the brake fades later than the spring, or a limb that comes late flies on
        }
    }

    // What a piece of a body is as a limp one.
    public sealed class LimpPlan
    {
        public const float Lightest = 0.5f;                              // kg: anything lighter would be flung about by what it hangs on
        public readonly int Has, Joined;                                 // a bit for each limb that is here, and for each that hangs on the one above it
        public readonly int[] Limb = new int[Bones.All];                 // which limb each bone goes with, -1 for one that isn't here
        public readonly int[] Bone = new int[Limbs.Count];               // the bone that carries each limb, -1 for one that isn't here
        public readonly int[] Tied = new int[Limbs.Count];               // for a limb that hangs on nothing: another one that the suit's cloth still holds it to, or -1
        public readonly float[] Mass = new float[Limbs.Count];
        public readonly P3[] Middle = new P3[Limbs.Count];               // of its weight, seen from the bone that carries it
        public readonly List<LimpHull> Hulls = new List<LimpHull>();     // what is touched
        public readonly List<LimpHull> Lines = new List<LimpHull>();     // what a beam can go through: the same, and all that lies between them

        readonly Skeleton mBody; readonly BodyPiece mPiece;

        // held: which bones the suit holds together (BodyLook.Lump), or null. After a cut lengthways an arm and a leg can be left with the cloth of the trunk between them, and that would stretch if
        // they flew apart. This is the one thing that isn't in the message about a cut: whoever moves the body for the others has to say it.
        public LimpPlan(Skeleton body, BodyPiece piece, int[] held = null)
        {
            mBody = body; mPiece = piece;
            for (var b = 0; b < Bones.All; b++) Limb[b] = piece.Has(b) ? Goes(b, piece) : -1;
            var lump = piece.Lumps();
            for (var i = 0; i < Limbs.Count; i++)
            {
                Bone[i] = Limb[Limbs.Bone[i]] == i ? Limbs.Bone[i] : Array.IndexOf(Limb, i); if (Bone[i] < 0) continue;
                Has |= 1 << i; if (i > 0 && Limbs.Has(Has, Limbs.Up[i]) && lump[Bone[i]] == lump[Bone[Limbs.Up[i]]]) Joined |= 1 << i;
            }
            for (var i = 0; i < Limbs.Count; i++) Tied[i] = Bone[i] < 0 || Limbs.Has(Joined, i) || held == null ? -1 : Enumerable.Range(0, i).Where(j => Bone[j] >= 0 && lump[Bone[j]] != lump[Bone[i]] && held[Bone[j]] == held[Bone[i]]).DefaultIfEmpty(-1).First();
            Shapes();
        }

        // A bone between two limbs goes with the lower one when the one above was cut off right there: the lowest of the spine with the chest, a collarbone with its arm, the neck
        // with the head. Half a chest is still a chest, and a hand or a foot alone is what it was a part of.
        static int Goes(int bone, BodyPiece piece)
        {
            if (bone == Bones.Spine1 && !piece.Has(Bones.Pelvis) && piece.Has(Bones.Spine2)) return Limbs.Chest;
            if ((bone == Bones.LeftCollar || bone == Bones.RightCollar) && !piece.Has(Bones.Spine3) && piece.Has(bone + 1)) return Limbs.Of[bone + 1];
            if ((bone == Bones.Neck1 || bone == Bones.Neck2) && !piece.Has(Bones.Spine3) && piece.Has(Bones.Head)) return Limbs.Head;
            return Limbs.Of[bone];
        }

        // ---- The shapes, and with them the weights

        void Shapes()
        {
            var at = mBody.SkinAt; var sum = new P3[Limbs.Count]; var much = new float[Limbs.Count];
            // weight: which share of the limb's mass this is.
            Func<int, P3, P3, float, LimpHull> shape = (bone, from, to, radius) => new LimpHull { Limb = Limb[bone], Bone = bone, From = Seen(Limb[bone], from), To = Seen(Limb[bone], to), Radius = radius };
            Action<int, P3, P3, float, float> add = (bone, from, to, radius, weight) =>
            {
                var limb = Limb[bone]; var hull = shape(bone, from, to, radius); Hulls.Add(hull);
                sum[limb] += P3.Mix(hull.From, hull.To, 0.5f) * weight; much[limb] += weight;
            };
            if (Is(Bones.Pelvis)) add(Bones.Pelvis, at[Bones.Pelvis] + new P3(-0.09f, 0.02f, 0), at[Bones.Pelvis] + new P3(0.09f, 0.02f, 0), 0.15f, 1);
            if (Is(Bones.Spine2) && Is(Bones.Spine3))
            {
                add(Bones.Spine2, at[Bones.Spine2] + new P3(-0.06f, 0.05f, 0.03f), at[Bones.Spine2] + new P3(0.06f, 0.05f, 0.03f), 0.2f, 0.7f);
                add(Bones.Spine2, at[Bones.Spine2] + new P3(0, -0.1f, -0.2f), at[Bones.Spine2] + new P3(0, 0.2f, -0.2f), 0.13f, 0.3f);   // the pack
            }
            else foreach (var b in new[] { Bones.Spine2, Bones.Spine3 }) if (Is(b)) add(b, at[b] + new P3(-0.08f, 0, -0.03f), at[b] + new P3(0.08f, 0, -0.03f), 0.16f, 0.5f);   // cut through the chest
            if (Is(Bones.Head)) add(Bones.Head, at[Bones.Head] + new P3(0, 0.03f, 0.03f), at[Bones.Head] + new P3(0, 0.08f, 0.03f), 0.17f, 1);
            foreach (var right in new[] { false, true })
            {
                int arm = right ? Bones.RightShoulder : Bones.LeftShoulder, leg = right ? Bones.RightHip : Bones.LeftHip;
                Long(arm, 0.25f, 0.075f, 1, add); Long(arm + 1, 0.3f, 0.055f, 0.75f, add); Long(arm + 2, 0, 0.055f, 0.25f, add);
                Long(leg, 0.3f, 0.1f, 1, add); Long(leg + 1, 0.15f, 0.095f, 0.75f, add); Long(leg + 2, 0, 0.06f, 0.25f, add);
            }
            for (var i = 0; i < Limbs.Count; i++)
            {
                if (Bone[i] < 0) continue;
                // Whatever is here can be touched, also a piece of belly between two cuts.
                if (much[i] <= 0) { add(Bone[i], at[Bone[i]], at[Bone[i]], 0.05f, 0.05f); }
                Middle[i] = sum[i] * (1 / much[i]); Mass[i] = Math.Max(Lightest, Limbs.Mass[i] * Math.Min(1, much[i]));
            }

            // Belly, neck, shoulders and hips are covered by the thick shapes beside them, so they need none to be touched. But a beam counts only near a shape's middle (Struck.Middle), and would
            // go through there without a trace.
            Lines.AddRange(Hulls); Action<int, P3, P3, float, float> line = (bone, from, to, radius, _) => Lines.Add(shape(bone, from, to, radius));
            for (var i = 0; i < sTrunk.Length - 1; i++) if (Is(sTrunk[i])) line(sTrunk[i], at[sTrunk[i]], at[sTrunk[Is(sTrunk[i + 1]) ? i + 1 : i]], sTrunk[i] < Bones.Spine3 ? 0.15f : 0.09f, 0);
            foreach (var right in new[] { false, true })
            {
                int collar = right ? Bones.RightCollar : Bones.LeftCollar, arm = collar + 1, leg = right ? Bones.RightHip : Bones.LeftHip; if (Is(collar) && Is(arm)) line(collar, at[collar], at[arm], 0.075f, 0);
                Long(arm, 0, 0.075f, 0, line); Long(arm + 1, 0, 0.055f, 0, line); Long(leg, 0, 0.1f, 0, line); Long(leg + 1, 0, 0.095f, 0, line);
            }
        }

        static readonly int[] sTrunk = { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.Neck1, Bones.Neck2, Bones.Head };

        // One straight bone of an arm or a leg, as much of it as is here. begins: where its shape does in a whole one, as the joint above it is thicker than the limb.
        void Long(int bone, float begins, float radius, float weight, Action<int, P3, P3, float, float> add)
        {
            if (!mPiece.Has(bone)) return;
            float from = mPiece.From(bone), to = mPiece.To(bone); var axis = Wound.Axis(mBody, bone, out var length);
            var first = from > 0 ? from : Math.Min(begins, to / 2); if (to < first) first = to;   // a loose one begins where it was cut
            add(bone, mBody.SkinAt[bone] + axis * (first * length), mBody.SkinAt[bone] + axis * (to * length), radius, weight * Math.Max(0.02f, to - from));
        }

        bool Is(int bone) { return mPiece.Has(bone); }
        P3 Seen(int limb, P3 at) { var b = Bone[limb]; return mBody.SkinTurned[b].Back * (at - mBody.SkinAt[b]); }
        P3 Stood(int limb, P3 at) { var b = Bone[limb]; return mBody.SkinAt[b] + mBody.SkinTurned[b] * at; }

        // Shapes that must not push each other: those of one limb, of two that hang together, and those that are in each other when the suit just stands there.
        public bool Through(LimpHull a, LimpHull b)
        {
            if (a.Limb == b.Limb || (Limbs.Has(Joined, a.Limb) && Limbs.Up[a.Limb] == b.Limb) || (Limbs.Has(Joined, b.Limb) && Limbs.Up[b.Limb] == a.Limb)) return true;
            P3 a0 = Stood(a.Limb, a.From), a1 = Stood(a.Limb, a.To), b0 = Stood(b.Limb, b.From), b1 = Stood(b.Limb, b.To); var near = float.MaxValue;
            for (var i = 0; i <= 8; i++) { var p = P3.Mix(a0, a1, i / 8f); var way = b1 - b0; var t = Math.Max(0, Math.Min(1, P3.Dot(p - b0, way) / Math.Max(1e-6f, P3.Dot(way, way)))); near = Math.Min(near, (p - b0 - way * t).Length); }
            return near < a.Radius + b.Radius + 0.02f;
        }

        // ---- Back from the bones to a pose, to send it, to keep it, or to cut the body once more

        // at, turned: of each bone that is here, in the world. What isn't here goes straight on from what is. The body's own space is laid so that its first bone isn't turned in it.
        public static BodyPose Stands(Skeleton body, BodyPiece piece, P3[] at, Q4[] turned, out P3 place, out Q4 facing)
        {
            var known = Enumerable.Range(0, Bones.Count).Select(piece.Has).ToArray(); var where = (P3[])at.Clone(); var way = (Q4[])turned.Clone();
            for (var b = Bones.Count - 1; b > 0; b--) { var up = Bones.Up[b]; if (known[b] && !known[up]) { known[up] = true; way[up] = way[b]; where[up] = where[b] - way[b] * body.From[b]; } }
            var pose = new BodyPose();
            for (var b = 1; b < Bones.Count; b++) { var up = Bones.Up[b]; if (!known[b]) way[b] = way[up]; pose.Turn[b] = (way[up].Back * way[b]).Unit; }
            facing = way[Bones.Pelvis].Unit; place = where[Bones.Pelvis] - facing * body.Rest[Bones.Pelvis];
            return pose;
        }
    }

    // When a body comes to rest: nothing has touched it for a while, so its drag goes up, and in the end it is put to sleep. A look every second physics step.
    public sealed class Calming
    {
        const double Still = 0.2;                                             // seconds
        public const float SlowMove = 0.02f, SlowTurn = 0.1f, Knock = 0.1f;   // m/s, rad/s; and m/s that its middle is off from what the drag leaves of it since the last look. Its own limbs can't do that, so something touched it
        const double Step = 0.02;                                             // seconds, of the game's physics

        double mTouched, mMoved, mLast; P3 mSpeed; bool mLooked;
        public bool Calm { get; private set; }
        public bool Rests { get; private set; }

        // speed: of its middle. fastest, turns: of whichever limb moves most. held: anybody has a hand or a rope on it.
        public void Look(double now, P3 speed, float fastest, float turns, bool held)
        {
            var kept = (float)Math.Pow(1 - (Calm ? Limbs.LateDrag : Limbs.Drag) * Step, (now - mLast) / Step);
            if (!mLooked || held || (speed - mSpeed * kept).Length > Knock) mTouched = now;
            if (!mLooked || held || fastest > SlowMove || turns > SlowTurn) mMoved = now;
            mSpeed = speed; mLast = now; mLooked = true;
            Calm = now - mTouched > Dials.Bodies.DragAfter; Rests = now - mMoved > Still;
        }

        public void Again() { mLooked = Calm = Rests = false; }
    }

    // Which of the dead stay: the last eight. How many pieces one is in doesn't count.
    public static class Staying
    {
        public const int Fewest = 4, Most = 12;   // four, as all four players can die together. How many it is: Dials.Bodies.Kept
        public struct One { public bool Held, Watched, Goes; }   // Watched: its player looks out of it, until they are back. Goes: it is on its way already

        public static int Within(int most) { return Math.Max(Fewest, Math.Min(Most, most)); }   // for bodies. Loose limbs and pieces have other limits

        // The next one that has to go, or -1. all: the oldest first. If none may go, there is one more for a while.
        public static int Next(IList<One> all, int most)
        {
            if (all.Count(o => !o.Goes) <= most) return -1;
            for (var i = 0; i < all.Count; i++) if (!all[i].Goes && !all[i].Held && !all[i].Watched) return i;
            return -1;
        }
    }
}
