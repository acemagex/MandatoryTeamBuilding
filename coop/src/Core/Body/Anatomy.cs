// What a human has inside: bones and organs as simple shapes of our own, each on a bone of the rig, so they bend with the pose. No Unity, any thread.
// Nothing is copied from a model. The measures are those of a grown human, fitted to the rig's joints; the bones of arms and legs are about 1.3 times as thick, as the
// suit's sleeves are far wider than a human's arm and true ones would look like sticks (docs/design/skeleton-inside.md).
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // What one can see in the end of a cut. Muscle is what is left where nothing else is.
    public enum Tissue { Muscle, Lining, Hollow, Blood, Fat, Bone, Marrow, Spongy, Cartilage, Nerve, Brain, Lung, Heart, Organ, Gut }

    // One shape. All its places are seen from its bone's joint, in the body's axes, as in the T-pose.
    public abstract class Form
    {
        public int Bone;
        public P3 Middle; public float Reach;      // a ball around it, to leave it out where a cut doesn't come near
        public float Round;                        // metres: how tight its tightest curve is. A tight one needs shorter sides to look round
        public abstract float Away(P3 p);          // about how many metres from its surface, less than 0 inside, and exactly 0 on it
    }

    // Round, from one ball to another one.
    public sealed class Rod : Form
    {
        readonly P3 mFrom, mWay; readonly float mA, mMore, mSize;
        public Rod(int bone, P3 a, P3 b, float ra, float rb) { Bone = bone; mFrom = a; mWay = b - a; mA = ra; mMore = rb - ra; mSize = Math.Max(1e-9f, P3.Dot(mWay, mWay)); Middle = (a + b) * 0.5f; Reach = mWay.Length * 0.5f + Math.Max(ra, rb); Round = Math.Min(ra, rb); }
        public override float Away(P3 p) { var d = p - mFrom; var t = Math.Max(0, Math.Min(1, P3.Dot(d, mWay) / mSize)); return (d - mWay * t).Length - mA - mMore * t; }
    }

    // An egg, or one that is drawn out from a to b. size: half its width, height and depth, before it is turned.
    public sealed class Egg : Form
    {
        readonly P3 mFrom, mWay, mSize; readonly Q4 mBack; readonly float mLong, mLeast;
        public Egg(int bone, P3 a, P3 b, P3 size, Q4 turned)
        {
            Bone = bone; mFrom = a; mWay = b - a; mSize = size; mBack = turned.Back; mLong = Math.Max(1e-9f, P3.Dot(mWay, mWay)); mLeast = Math.Min(size.X, Math.Min(size.Y, size.Z));
            var most = Math.Max(size.X, Math.Max(size.Y, size.Z)); Middle = (a + b) * 0.5f; Reach = mWay.Length * 0.5f + most; Round = mLeast * mLeast / most;
        }
        public override float Away(P3 p)
        {
            var d = p - mFrom; d = mBack * (d - mWay * Math.Max(0, Math.Min(1, P3.Dot(d, mWay) / mLong)));
            P3 one = new P3(d.X / mSize.X, d.Y / mSize.Y, d.Z / mSize.Z), two = new P3(one.X / mSize.X, one.Y / mSize.Y, one.Z / mSize.Z); float k = one.Length, slope = two.Length;
            return slope < 1e-6f ? -mLeast : k * (k - 1) / slope;
        }
    }

    // A short round block: the body of a vertebra, and the disc between two.
    public sealed class Drum : Form
    {
        readonly P3 mAt, mAxis; readonly float mWide, mHigh;   // half of its height
        const float Edge = 0.002f;
        public Drum(int bone, P3 at, P3 axis, float wide, float high) { Bone = bone; Middle = mAt = at; mAxis = axis.Unit; mWide = wide; mHigh = high; Reach = wide + high; Round = 0.012f; }
        public override float Away(P3 p)
        {
            var d = p - mAt; var up = P3.Dot(d, mAxis); float x = (d - mAxis * up).Length - mWide + Edge, y = Math.Abs(up) - mHigh + Edge;
            float ox = Math.Max(0, x), oy = Math.Max(0, y); return Math.Min(0, Math.Max(x, y)) + (float)Math.Sqrt(ox * ox + oy * oy) - Edge;
        }
    }

    // A thin plate with three corners: shoulder blade, wing of the pelvis. half: of how thick it is.
    public sealed class Plate : Form
    {
        readonly P3 mA, mB, mC, mN; readonly float mHalf;
        public Plate(int bone, P3 a, P3 b, P3 c, float half) { Bone = bone; mA = a; mB = b; mC = c; mN = P3.Cross(b - a, c - a).Unit; mHalf = half; Middle = (a + b + c) * (1 / 3f); Reach = Math.Max((a - Middle).Length, Math.Max((b - Middle).Length, (c - Middle).Length)) + half; Round = 0.010f; }
        public override float Away(P3 p)
        {
            var inside = P3.Dot(P3.Cross(mB - mA, p - mA), mN) >= 0 && P3.Dot(P3.Cross(mC - mB, p - mB), mN) >= 0 && P3.Dot(P3.Cross(mA - mC, p - mC), mN) >= 0;
            return (inside ? Math.Abs(P3.Dot(p - mA, mN)) : Math.Min(Side(p, mA, mB), Math.Min(Side(p, mB, mC), Side(p, mC, mA)))) - mHalf;
        }
        static float Side(P3 p, P3 a, P3 b) { P3 d = p - a, w = b - a; return (d - w * Math.Max(0, Math.Min(1, P3.Dot(d, w) / Math.Max(1e-9f, P3.Dot(w, w))))).Length; }
    }

    // One kind of tissue: it is wherever one of its forms says less than 0. The first layer that says so has the place.
    public sealed class Layer
    {
        public readonly Tissue Is; public readonly bool Organ;    // Organ: left out when only bones are wanted
        public readonly List<int> Form = new List<int>(); public readonly List<float> More = new List<float>(), Shell = new List<float>();   // More is added to what the form says. Shell: only a skin on it, this thick; 0 for all of it
        public Layer(Tissue what, bool organ = false) { Is = what; Organ = organ; }
        public void Add(int form, float more = 0, float shell = 0) { Form.Add(form); More.Add(more); Shell.Add(shell); }
    }

    public sealed class Anatomy
    {
        public readonly List<Form> Forms = new List<Form>();
        public readonly List<int> Body = new List<int>();         // the forms that say how far the body itself goes. Beyond is the suit
        public readonly List<Layer> Layers = new List<Layer>();   // in the order in which they are asked

        const float Line = 0.0012f, Large = 0.009f;   // Line: blood around a bone, if it is Large. Around a rib nobody sees it
        readonly Layer mWhite = new Layer(Tissue.Cartilage), mNerve = new Layer(Tissue.Nerve), mSocket = new Layer(Tissue.Fat), mBrain = new Layer(Tissue.Brain, true), mAir = new Layer(Tissue.Hollow), mInner = new Layer(Tissue.Bone), mShell = new Layer(Tissue.Cartilage),
            mMarrow = new Layer(Tissue.Marrow), mSpongy = new Layer(Tissue.Spongy), mBone = new Layer(Tissue.Bone), mLine = new Layer(Tissue.Blood), mSoft = new Layer(Tissue.Cartilage),
            mVessel = new Layer(Tissue.Blood, true), mWall = new Layer(Tissue.Cartilage, true), mHeart = new Layer(Tissue.Heart, true), mBetween = new Layer(Tissue.Fat, true), mLung = new Layer(Tissue.Lung, true), mOrgan = new Layer(Tissue.Organ, true), mGut = new Layer(Tissue.Gut, true);

        static readonly P3 Up = P3.Up, Ahead = P3.Ahead;
        readonly P3[] mRest; readonly Skeleton mSkeleton;

        public Anatomy(Skeleton body)
        {
            mSkeleton = body; mRest = body.Rest;
            Spine(); Pelvis(); Skull(); Organs();
            foreach (var side in new[] { -1, 1 }) { Shoulder(side); Arm(side); Hand(side); Leg(side); Foot(side); }
            Layers.AddRange(new[] { mAir, mWhite, mNerve, mSocket, mBrain, mInner, mShell, mMarrow, mSpongy, mBone, mLine, mSoft, mVessel, mWall, mHeart, mBetween, mLung, mOrgan, mGut });
        }

        // ---- Making them

        static P3 V(float x, float y, float z) { return new P3(x, y, z); }
        int Add(Form form) { Forms.Add(form); return Forms.Count - 1; }

        // A bone with a hard wall. core: what is inside of it.
        int Hard(Form form, float wall, Tissue core = Tissue.Spongy) { var i = Add(form); mBone.Add(i); if (form.Round > Large) mLine.Add(i, -Line); (core == Tissue.Marrow ? mMarrow : mSpongy).Add(i, wall); return i; }
        void Rod(int bone, P3 a, P3 b, float ra, float rb, float wall, Tissue core = Tissue.Spongy) { Hard(new Rod(bone, a, b, ra, rb), wall, core); }
        void Egg(int bone, P3 at, P3 size, float wall) { Hard(new Egg(bone, at, at, size, Q4.None), wall); }
        void Put(Layer layer, int bone, P3 a, P3 b, float ra, float rb) { layer.Add(Add(new Rod(bone, a, b, ra, rb))); }
        void Put(Layer layer, int bone, P3 at, P3 size) { layer.Add(Add(new Egg(bone, at, at, size, Q4.None))); }
        void Skin(Form form) { Body.Add(Add(form)); }

        // A bone in several stretches. Its places and how thick it is there, one after the other.
        void Shaft(int bone, float wall, Tissue core, params (P3 At, float Thick)[] row) { for (var i = 1; i < row.Length; i++) Rod(bone, row[i - 1].At, row[i].At, row[i - 1].Thick, row[i].Thick, wall, core); }

        // ---- The spine, with the ribs that hang on it

        static readonly int[] sRow = { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3, Bones.Neck1, Bones.Neck2, Bones.Head };
        const int Lumbar = 5, Thoracic = 12, Cervical = 7;

        // Half the width of the ribcage at each pair, how far ahead of the second spine joint its front end is, and how far that hangs down.
        static readonly float[] sWide = { 0.060f, 0.088f, 0.112f, 0.127f, 0.138f, 0.146f, 0.152f, 0.155f, 0.154f, 0.147f, 0.132f, 0.110f },
            sFront = { 0.104f, 0.120f, 0.137f, 0.152f, 0.165f, 0.175f, 0.182f, 0.186f, 0.186f, 0.176f, 0.152f, 0.118f }, sDrop = { 0.028f, 0.040f, 0.050f, 0.058f, 0.064f, 0.068f, 0.070f, 0.070f, 0.068f, 0.062f, 0.045f, 0.035f };

        // Where the spine is at a height. It goes through the rig's own joints, and ends below the skull.
        P3 Along(float y)
        {
            P3 low = mRest[Bones.Pelvis] + V(0, 0.078f, -0.042f), high = mRest[Bones.Head] + V(0, -0.095f, -0.020f); var from = low;
            for (var i = 1; i < sRow.Length; i++) { var to = i == sRow.Length - 1 ? high : mRest[sRow[i]]; if (y <= to.Y || i == sRow.Length - 1) return P3.Mix(from, to, Math.Abs(to.Y - from.Y) < 1e-5f ? 0 : (y - from.Y) / (to.Y - from.Y)); from = to; }
            return high;
        }
        int Carries(float y) { var on = Bones.Pelvis; foreach (var b in sRow) if (b != Bones.Head && mRest[b].Y <= y) on = b; return on; }

        void Spine()
        {
            // All heights as on somebody whose spine is 61.8 cm long from the pelvis to the skull.
            float low = mRest[Bones.Pelvis].Y + 0.078f, scale = (mRest[Bones.Head].Y - 0.095f - low) / 0.618f, last = 0; var at = new List<P3>(); var on = new List<int>();
            for (var i = 0; i < Lumbar + Thoracic + Cervical; i++)
            {
                int kind = i < Lumbar ? 0 : i < Lumbar + Thoracic ? 1 : 2, k = i - (kind == 0 ? 0 : kind == 1 ? Lumbar : Lumbar + Thoracic); var y = low + scale * (kind == 0 ? 0.015f + 0.034f * k : kind == 1 ? 0.181f + 0.0255f * k : 0.484f + 0.019f * k);
                var c = Along(y); var axis = (Along(y + 0.02f) - Along(y - 0.02f)).Unit; var b = Carries(y); var half = scale * (kind == 0 ? 0.0138f : kind == 1 ? 0.0100f : 0.0070f); var wide = kind == 0 ? 0.027f : kind == 1 ? 0.0205f : 0.0135f;
                Func<P3, P3> own = p => p - mRest[b]; var hind = c - Ahead * (wide + 0.007f);   // where the cord runs
                Hard(new Drum(b, own(c), axis, wide, half), 0.0022f);
                Hard(new Egg(b, own(hind), own(hind), V(0.017f, half * 0.85f, 0.013f), Q4.None), 0.0020f);
                var down = kind == 0 ? 0.008f : kind == 1 ? 0.024f : 0.008f; Rod(b, own(hind - Ahead * 0.010f), own(hind - Ahead * (kind == 0 ? 0.044f : kind == 1 ? 0.040f : 0.030f) - Up * down), 0.0055f, 0.0050f, 0.0016f);
                foreach (var side in new[] { -1, 1 }) { var tip = kind == 0 ? V(0.040f, 0, 0.004f) : kind == 1 ? V(0.031f, 0.002f, -0.012f) : V(0.023f, 0, 0.006f); Rod(b, own(hind + V(0.011f * side, 0, 0)), own(hind + V(tip.X * side, tip.Y, tip.Z)), 0.0055f, 0.0048f, 0.0016f); }
                if (i > 0)
                {
                    var before = at[i - 1]; int below = on[i - 1]; Func<P3, P3> lower = p => p - mRest[below]; var gap = ((c - before).Length - half - last) * 0.5f;
                    mSoft.Add(Add(new Drum(below, lower(before + axis * (last + gap)), axis, wide * 0.96f, gap + 0.003f)));
                }
                if (i >= 3) { var next = Along(y + 0.03f) - Ahead * (wide + 0.007f); Put(mNerve, b, own(hind - Up * 0.004f), own(next), 0.0062f, 0.0062f); }
                if (kind == 1) Ribs(Thoracic - 1 - k, c, b);
                at.Add(c); on.Add(b); last = half;
            }
            // The breastbone: flat, and further ahead below than above.
            Hard(new Egg(Bones.Spine2, V(0, 0.128f, 0.101f), V(0, 0.090f, 0.122f), V(0.024f, 0.012f, 0.0085f), Q4.None), 0.0018f); Hard(new Egg(Bones.Spine2, V(0, 0.090f, 0.122f), V(0, 0.000f, 0.172f), V(0.018f, 0.010f, 0.0075f), Q4.None), 0.0018f);

            // How far the trunk goes. It fills the suit's cloth up to a lining.
            Skin(new Egg(Bones.Spine1, V(0, 0, 0.055f), V(0, 0.22f, 0.070f), V(0.190f, 0.080f, 0.160f), Q4.None)); Skin(new Egg(Bones.Spine2, V(0, 0, 0.066f), V(0, 0.110f, 0.045f), V(0.190f, 0.090f, 0.155f), Q4.None));
            Skin(new Rod(Bones.Neck1, V(0, -0.090f, 0), V(0, 0.075f, 0.008f), 0.075f, 0.062f)); Skin(new Rod(Bones.Neck2, V(0, 0, -0.004f), V(0, 0.050f, -0.004f), 0.062f, 0.060f));
        }

        // number: 0 for the uppermost pair. c: the vertebra they are on.
        void Ribs(int number, P3 c, int b)
        {
            const float Wall = 0.0018f, Thick = 0.0065f; var end = number == 11 ? 70 : number == 10 ? 95 : 140; float back = c.Z - 0.037f, front = mRest[Bones.Spine2].Z + sFront[number], middle = (back + front) / 2, deep = (front - back) / 2;
            foreach (var side in new[] { -1, 1 })
            {
                Func<P3, P3> own = p => new P3(p.X * side, p.Y, p.Z) - mRest[b]; var row = new List<P3> { V(0.020f, c.Y, c.Z - 0.013f), V(0.033f, c.Y, c.Z - 0.030f) };
                for (var a = 40; a <= end; a += 20) { var turn = a / Q4.Degrees; row.Add(V(sWide[number] * (float)Math.Sin(turn), c.Y - sDrop[number] * (1 - (float)Math.Cos(turn)) / 2, middle - deep * (float)Math.Cos(turn))); }
                for (var i = 1; i < row.Count; i++) Rod(b, own(row[i - 1]), own(row[i]), Thick, Thick, Wall);
                if (number > 9) continue;
                // From there to the breastbone it is cartilage. The lowest three pairs meet below it.
                var to = mRest[Bones.Spine2] + (number < 7 ? V(0.016f, 0.130f - 0.0215f * number, 0.100f + 0.0122f * number) : V(0.016f + 0.014f * (number - 6), -0.010f - 0.016f * (number - 6), 0.170f)); var tip = row[row.Count - 1];
                var bow = P3.Mix(tip, to, 0.5f) + V(0.004f, -0.006f, 0.006f); Put(mSoft, b, own(tip), own(bow), Thick, 0.0062f); Put(mSoft, b, own(bow), own(to), 0.0062f, 0.0058f);
            }
        }

        // ---- The rest of the trunk, and the head

        void Pelvis()
        {
            const int B = Bones.Pelvis; const float Half = 0.0050f, Wall = 0.0018f;
            Hard(new Egg(B, V(0, 0.058f, -0.052f), V(0, 0.020f, -0.070f), V(0.050f, 0.022f, 0.021f), Q4.None), 0.0022f); Rod(B, V(0, -0.005f, -0.077f), V(0, -0.042f, -0.066f), 0.010f, 0.005f, 0.0018f);
            for (var side = -1; side <= 1; side += 2)
            {
                Func<float, float, float, P3> p = (x, y, z) => V(x * side, y, z); var hip = mRest[side < 0 ? Bones.LeftHip : Bones.RightHip] - mRest[B]; P3 joint = p(0.040f, 0.063f, -0.062f), point = p(0.125f, 0.093f, 0.068f), crest = p(0.132f, 0.128f, -0.007f), rear = p(0.045f, 0.098f, -0.077f), socket = hip + p(-0.012f, 0.006f, 0);
                Hard(new Plate(B, socket, point, crest, Half), Wall); Hard(new Plate(B, socket, crest, joint, Half), Wall); Hard(new Plate(B, joint, crest, rear, Half), Wall);
                Shaft(B, 0.0020f, Tissue.Spongy, (rear, 0.0095f), (P3.Mix(rear, crest, 0.5f) + p(0.006f, 0.010f, 0), 0.0080f), (crest, 0.0085f), (point, 0.0085f));
                Hard(new Egg(B, socket, socket, V(0.034f, 0.036f, 0.036f), Q4.None), 0.0025f);
                P3 before = p(0.012f, -0.050f, 0.075f), below = p(0.015f, -0.066f, 0.070f), sit = p(0.062f, -0.092f, -0.012f);
                Shaft(B, 0.0020f, Tissue.Spongy, (socket + p(-0.010f, 0.006f, 0.026f), 0.0120f), (before, 0.0105f)); Shaft(B, 0.0020f, Tissue.Spongy, (below, 0.0095f), (P3.Mix(below, sit, 0.5f), 0.0075f), (sit, 0.0150f)); Rod(B, sit, socket + p(-0.004f, -0.016f, -0.022f), 0.0150f, 0.0160f, 0.0024f);
            }
            Put(mSoft, B, V(0, -0.050f, 0.075f), V(0, -0.066f, 0.070f), 0.008f, 0.007f);
            Skin(new Egg(B, V(0, -0.030f, 0), V(0, 0.160f, 0.004f), V(0.195f, 0.100f, 0.170f), Q4.None));
        }

        void Skull()
        {
            const int B = Bones.Head; const float Thin = 0.0026f;
            // Its top is one shell around the brain, with a spongy layer between its two hard ones, as real ones have.
            Hard(new Egg(B, V(0, 0.039f, -0.043f), V(0, 0.039f, -0.043f), V(0.075f, 0.069f, 0.093f), Q4.None), Thin); var brain = Add(new Egg(B, V(0, 0.041f, -0.043f), V(0, 0.041f, -0.043f), V(0.0665f, 0.0605f, 0.0845f), Q4.None)); mBrain.Add(brain); mInner.Add(brain, -0.0018f);
            Egg(B, V(0, -0.022f, -0.033f), V(0.050f, 0.016f, 0.048f), 0.0030f); Put(mNerve, B, V(0, -0.028f, -0.050f), V(0, -0.060f, -0.052f), 0.0110f, 0.0080f);
            Egg(B, V(0, -0.046f, 0.030f), V(0.034f, 0.024f, 0.026f), Thin); Egg(B, V(0, -0.062f, 0.024f), V(0.026f, 0.009f, 0.024f), 0.0030f);
            for (var side = -1; side <= 1; side += 2)
            {
                Func<float, float, float, P3> p = (x, y, z) => V(x * side, y, z);
                Egg(B, p(0.032f, 0.003f, 0.022f), V(0.0215f, 0.0200f, 0.0220f), Thin); Put(mSocket, B, p(0.032f, 0.003f, 0.026f), V(0.0175f, 0.0160f, 0.0250f)); Put(mWhite, B, p(0.032f, 0.003f, 0.033f), V(0.0125f, 0.0125f, 0.0125f)); Put(mAir, B, p(0.032f, 0.003f, 0.033f), V(0.0100f, 0.0100f, 0.0100f));
                Shaft(B, 0.0020f, Tissue.Spongy, (p(0.068f, -0.014f, -0.040f), 0.0045f), (p(0.063f, -0.015f, 0.002f), 0.0055f), (p(0.043f, -0.024f, 0.036f), 0.0080f));
                Put(mAir, B, p(0.0072f, -0.024f, 0.030f), V(0.0055f, 0.0220f, 0.0290f));
                Shaft(B, 0.0024f, Tissue.Spongy, (p(0.054f, -0.018f, -0.030f), 0.0070f), (p(0.050f, -0.074f, -0.022f), 0.0085f), (p(0.030f, -0.095f, 0.020f), 0.0090f), (V(0, -0.100f, 0.036f), 0.0100f));
                // Teeth, a row above and one below: hard all through.
                foreach (var row in new[] { -0.069f, -0.082f }) Shaft(B, 0.0200f, Tissue.Spongy, (p(0.024f, row, 0.006f), 0.0055f), (p(0.019f, row, 0.030f), 0.0050f), (V(0, row, 0.043f), 0.0045f));
            }
            Put(mAir, B, V(0, -0.066f, 0.014f), V(0.0170f, 0.0035f, 0.0200f)); Put(mAir, B, V(0, -0.040f, -0.008f), V(0, -0.088f, -0.010f), 0.0080f, 0.0085f);
            Skin(new Egg(B, V(0, 0.039f, -0.043f), V(0, 0.039f, -0.043f), V(0.084f, 0.078f, 0.102f), Q4.None)); Skin(new Egg(B, V(0, -0.036f, 0.006f), V(0, -0.052f, 0.002f), V(0.068f, 0.062f, 0.060f), Q4.None)); Skin(new Egg(B, V(0, 0, 0), V(0, 0, 0), V(0.070f, 0.046f, 0.064f), Q4.None));
        }

        void Organs()
        {
            foreach (var side in new[] { -1, 1 })
            {
                Put(mOrgan, Bones.Spine1, V(0.064f * side, 0.053f, -0.010f), V(0.026f, 0.052f, 0.020f));
                // The two halves of the heart, and what is in them.
                Put(mVessel, Bones.Spine2, V(side < 0 ? -0.030f : 0.004f, side < 0 ? 0.008f : 0.016f, 0.112f), side < 0 ? V(0.0130f, 0.0240f, 0.0140f) : V(0.0120f, 0.0220f, 0.0110f));
            }
            // Both lungs are one shape inside the ribs, and what lies between them divides it.
            Put(mLung, Bones.Spine2, V(0, 0.045f, 0.066f), V(0.128f, 0.120f, 0.093f)); Put(mBetween, Bones.Spine2, V(0, 0.045f, 0.066f), V(0.020f, 0.121f, 0.097f));
            Put(mHeart, Bones.Spine2, V(-0.015f, 0.020f, 0.110f), V(0.049f, 0.057f, 0.043f));
            Put(mOrgan, Bones.Spine1, V(0.054f, 0.133f, 0.080f), V(0.092f, 0.056f, 0.088f)); Put(mGut, Bones.Spine1, V(-0.066f, 0.113f, 0.095f), V(0.060f, 0.056f, 0.058f)); mGut.Add(Add(new Egg(Bones.Spine1, V(0, -0.095f, 0.104f), V(0, 0.045f, 0.112f), V(0.142f, 0.055f, 0.098f), Q4.None)));
            // The two great vessels before the spine. Their walls are pale.
            foreach (var v in new[] { V(-0.012f, 0, 0.0105f), V(0.016f, 0, 0.0115f) }) { P3 a = V(v.X, -0.040f, 0.040f), b = V(v.X, 0.230f, 0.018f); Put(mVessel, Bones.Spine1, a, b, v.Z - 0.0022f, v.Z - 0.0022f); Put(mWall, Bones.Spine1, a, b, v.Z, v.Z); }
            // The windpipe, with its rings.
            foreach (var (bone, a, b) in new[] { (Bones.Neck2, V(0, 0, 0.034f), V(0, -0.075f, 0.030f)), (Bones.Neck1, V(0, 0, 0.041f), V(0, -0.081f, 0.049f)), (Bones.Spine2, V(0, 0.179f, 0.058f), V(0, 0.105f, 0.050f)) }) { Put(mAir, bone, a, b, 0.0080f, 0.0080f); Put(mSoft, bone, a, b, 0.0112f, 0.0112f); }
        }

        // ---- Arms and legs. side: -1 left, 1 right

        void Shoulder(int side)
        {
            var b = side < 0 ? Bones.LeftCollar : Bones.RightCollar; Func<float, float, float, P3> p = (x, y, z) => V(x * side, y, z); var joint = mRest[b + 1] - mRest[b];
            Shaft(b, 0.0022f, Tissue.Spongy, (p(-0.026f, -0.002f, -0.006f), 0.0105f), (P3.Mix(new P3(), joint, 0.35f) + V(0, 0.010f, 0.016f), 0.0075f), (P3.Mix(new P3(), joint, 0.75f) + V(0, 0.020f, 0.004f), 0.0072f), (joint + p(-0.016f, 0.032f, 0.008f), 0.0090f));
            P3 upper = joint + p(-0.110f, 0.018f, -0.050f), lower = joint + p(-0.105f, -0.128f, -0.058f), socket = joint + p(-0.034f, -0.006f, -0.008f), spine = joint + p(-0.118f, -0.018f, -0.060f), tip = joint + p(0.004f, 0.034f, -0.014f);
            Hard(new Plate(b, upper, lower, socket, 0.0035f), 0.0016f); Rod(b, lower, socket, 0.0065f, 0.0095f, 0.0020f); Rod(b, upper, lower, 0.0045f, 0.0055f, 0.0018f); Shaft(b, 0.0020f, Tissue.Spongy, (spine, 0.0050f), (joint + p(-0.040f, 0.026f, -0.048f), 0.0080f), (tip, 0.0085f));
            Hard(new Egg(b, socket, socket, V(0.011f, 0.021f, 0.017f), Q4.None), 0.0024f);
            Skin(new Rod(b, p(-0.020f, 0.005f, -0.070f), joint, 0.090f, 0.105f));
        }

        void Arm(int side)
        {
            int b = side < 0 ? Bones.LeftShoulder : Bones.RightShoulder, f = b + 1; P3 v = mRest[f] - mRest[b], e = v.Unit, w = mRest[b + 2] - mRest[f];
            mShell.Add(Hard(new Egg(b, e * 0.002f, e * 0.002f, V(0.0265f, 0.0265f, 0.0265f), Q4.None), 0.0026f), 0, 0.0028f); Egg(b, e * 0.018f + Up * 0.014f, V(0.019f, 0.017f, 0.019f), 0.0026f);
            Rod(b, e * 0.010f, v * 0.14f, 0.0215f, 0.0185f, 0.0035f); Shaft(b, 0.0055f, Tissue.Marrow, (v * 0.13f, 0.0185f), (v * 0.30f, 0.0148f), (v * 0.65f, 0.0142f), (v * 0.88f, 0.0165f)); Rod(b, v * 0.87f, v * 0.955f, 0.0160f, 0.0170f, 0.0032f);
            Rod(b, v - e * 0.008f + Up * 0.027f, v - e * 0.008f - Up * 0.027f, 0.0135f, 0.0145f, 0.0026f);
            Skin(new Rod(b, new P3(), v, 0.112f, 0.096f));

            // The thumb is ahead and the palm down. The bone on its side turns around the other one, from above it at the elbow to ahead of it at the wrist.
            Egg(f, -Ahead * 0.018f, V(0.016f, 0.015f, 0.015f), 0.0030f);
            Shaft(f, 0.0036f, Tissue.Marrow, (w * 0.04f + V(0, -0.009f, -0.010f), 0.0165f), (w * 0.20f + V(0, -0.009f, -0.012f), 0.0125f), (w * 0.50f + V(0, -0.006f, -0.015f), 0.0102f), (w * 0.85f + V(0, 0, -0.017f), 0.0082f), (w * 0.97f + V(0, 0, -0.018f), 0.0095f));
            Shaft(f, 0.0034f, Tissue.Marrow, (w * 0.06f + V(0, 0.017f, 0.006f), 0.0135f), (w * 0.15f + V(0, 0.017f, 0.007f), 0.0092f), (w * 0.50f + V(0, 0.011f, 0.016f), 0.0108f), (w * 0.82f + V(0, 0.002f, 0.017f), 0.0135f), (w * 0.95f + V(0, 0, 0.011f), 0.0185f));
            Skin(new Rod(f, new P3(), w, 0.098f, 0.066f));
        }

        void Hand(int side)
        {
            var b = side < 0 ? Bones.LeftHand : Bones.RightHand; var first = b + 1; Func<int, P3> from = i => mSkeleton.From[i]; var palm = (from(first) + from(first + 3) + from(first + 6) + from(first + 9)) * 0.25f;
            foreach (var part in new[] { 0.10f, 0.24f }) for (var k = -1; k <= 1; k++) Egg(b, palm * part + Ahead * (0.014f * k), V(0.0095f, 0.0085f, 0.0085f), 0.0020f);
            Skin(new Rod(b, new P3(), palm, 0.060f, 0.055f));
            for (var finger = 0; finger < 5; finger++)
            {
                var root = first + finger * 3; if (finger < 4) Shaft(b, 0.0020f, Tissue.Spongy, (from(root) * 0.34f, 0.0075f), (from(root) * 0.65f, 0.0058f), (from(root) * 0.97f, 0.0085f));
                for (var k = 0; k < 3; k++)
                {
                    var to = k < 2 ? from(root + k + 1) : Glove.Tip(side > 0, finger) - Glove.At(root + 2); var thick = finger == 4 ? 0.0085f : 0.0075f;
                    Shaft(root + k, 0.0020f, Tissue.Spongy, (to * 0.05f, thick), (to * 0.5f, thick - 0.0018f), (to * 0.9f, thick - 0.0010f)); Skin(new Rod(root + k, new P3(), to, 0.020f, 0.018f));
                }
            }
        }

        void Leg(int side)
        {
            int b = side < 0 ? Bones.LeftHip : Bones.RightHip, k = b + 1; P3 v = mRest[k] - mRest[b], e = v.Unit, w = mRest[k + 1] - mRest[k], outside = P3.Right * side;
            mShell.Add(Hard(new Egg(b, new P3(), new P3(), V(0.0275f, 0.0275f, 0.0275f), Q4.None), 0.0026f), 0, 0.0030f); Rod(b, outside * 0.010f - Up * 0.006f, outside * 0.045f - Up * 0.028f, 0.0180f, 0.0200f, 0.0035f); Egg(b, outside * 0.053f - Up * 0.020f - Ahead * 0.006f, V(0.021f, 0.024f, 0.023f), 0.0030f);
            var top = outside * 0.046f - Up * 0.050f; Rod(b, outside * 0.045f - Up * 0.028f, top, 0.0220f, 0.0225f, 0.0045f);
            Shaft(b, 0.0075f, Tissue.Marrow, (top, 0.0225f), (v * 0.28f + outside * 0.022f, 0.0190f), (v * 0.60f + outside * 0.008f + Ahead * 0.006f, 0.0180f), (v * 0.82f, 0.0205f)); Rod(b, v * 0.81f, v * 0.93f, 0.0210f, 0.0290f, 0.0035f);
            Rod(b, v - e * 0.006f + P3.Right * 0.025f - Ahead * 0.006f, v - e * 0.006f - P3.Right * 0.025f - Ahead * 0.006f, 0.0275f, 0.0275f, 0.0028f);
            Skin(new Rod(b, new P3(), v, 0.155f, 0.112f));

            // The kneecap, the pads between, and the two bones of the shin: the thin one outside.
            var inside = -outside; Egg(k, V(0, 0.010f, 0.046f), V(0.022f, 0.023f, 0.0115f), 0.0026f); mSoft.Add(Add(new Egg(k, w * 0.068f, w * 0.068f, V(0.047f, 0.0055f, 0.031f), Q4.None)));
            Rod(k, w * 0.142f + P3.Right * 0.020f, w * 0.142f - P3.Right * 0.020f, 0.0255f, 0.0255f, 0.0030f); Rod(k, w * 0.15f, w * 0.27f + inside * 0.005f + Ahead * 0.006f, 0.0270f, 0.0205f, 0.0040f);
            Shaft(k, 0.0068f, Tissue.Marrow, (w * 0.26f + inside * 0.005f + Ahead * 0.006f, 0.0210f), (w * 0.42f + inside * 0.008f + Ahead * 0.010f, 0.0178f), (w * 0.72f + inside * 0.008f + Ahead * 0.007f, 0.0150f), (w * 0.86f + inside * 0.004f, 0.0180f)); Rod(k, w * 0.85f + inside * 0.004f, w * 0.945f, 0.0180f, 0.0235f, 0.0032f);
            Rod(k, w * 0.93f + inside * 0.024f, w * 0.99f + inside * 0.026f, 0.0095f, 0.0085f, 0.0022f);
            Shaft(k, 0.0032f, Tissue.Marrow, (w * 0.17f + outside * 0.038f - Ahead * 0.016f, 0.0135f), (w * 0.26f + outside * 0.034f - Ahead * 0.015f, 0.0088f), (w * 0.60f + outside * 0.030f - Ahead * 0.011f, 0.0082f), (w * 0.88f + outside * 0.028f - Ahead * 0.006f, 0.0095f), (w * 1.02f + outside * 0.030f - Ahead * 0.004f, 0.0120f));
            Skin(new Rod(k, new P3(), w, 0.112f, 0.092f));
        }

        void Foot(int side)
        {
            int b = side < 0 ? Bones.LeftFoot : Bones.RightFoot, t = b + 1; var toe = mRest[t] - mRest[b];
            Egg(b, V(0, -0.013f, 0.010f), V(0.023f, 0.018f, 0.030f), 0.0024f); Hard(new Egg(b, V(0, -0.047f, -0.042f), V(0, -0.047f, 0.004f), V(0.021f, 0.022f, 0.020f), Q4.None), 0.0024f); Egg(b, toe * 0.42f + Up * 0.006f, V(0.034f, 0.016f, 0.026f), 0.0022f);
            Skin(new Rod(b, V(0, -0.040f, -0.045f), V(0, -0.040f, 0.010f), 0.070f, 0.075f)); Skin(new Rod(b, V(0, -0.030f, 0.010f), toe, 0.075f, 0.062f)); Skin(new Rod(t, new P3(), Ahead * 0.060f, 0.062f, 0.055f));
            for (var k = -2; k <= 2; k++)
            {
                var great = k * side == -2; var thick = great ? 0.0095f : 0.0068f;   // the great toe is on the inside
                Shaft(b, 0.0020f, Tissue.Spongy, (toe * 0.56f + V(0.012f * k, 0.002f, 0), thick), (toe * 0.78f + V(0.014f * k, 0, 0), thick - 0.0012f), (toe * 0.97f + V(0.016f * k, 0, 0), thick + 0.0010f)); Shaft(t, 0.0018f, Tissue.Spongy, (V(0.017f * k, 0, 0.006f), thick), (V(0.017f * k, -0.004f, great ? 0.048f : 0.040f), thick - 0.0015f));
            }
        }
    }
}
