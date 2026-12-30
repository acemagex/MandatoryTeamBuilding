// How far out the suit goes: for the trunk and each part of an arm or leg, how far its outermost layer is from the line through its middle, by how far along that line and which way round.
// Made once for a suit, from all of its triangles. Then asking how deep a point is in the suit takes next to nothing, so a hand can try many places before it goes to one. No game code here.
using System;
using System.Linq;

namespace ShipCoop
{
    public sealed class Girth
    {
        const float Row = 0.015f;      // metres along the line
        const int Round = 48;          // steps around it, of 7.5 degrees
        const float Fine = 0.01f;      // a triangle larger than this is looked at in several places

        // The parts: the trunk, from the hips up to the neck, and the two halves of each arm and leg. Each by the bone at its beginning.
        public static readonly int[] Parts = { Bones.Pelvis, Bones.LeftHip, Bones.LeftKnee, Bones.RightHip, Bones.RightKnee, Bones.LeftShoulder, Bones.LeftElbow, Bones.RightShoulder, Bones.RightElbow };
        static readonly int[] sTrunk = { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3 };

        // From: where the line begins, and Along its way: for the trunk in the resting suit, otherwise as the part's bone sees them. Low: where the first row is, along it.
        sealed class Part { public int Bone; public P3 From, Along, Ahead, Side; public float Low; public int Rows; public float[] Out; }
        readonly Part[] mParts = new Part[Bones.Count]; readonly Skeleton mBody;
        readonly Part mPlate;   // the upper chest once more, for itself: its plate stays as it is when the trunk bends, and tips over the belly

        public Girth(Skeleton body, BodyShape suit)
        {
            mBody = body;
            foreach (var bone in Parts)
            {
                var p = new Part { Bone = bone }; float length;
                if (bone == Bones.Pelvis) { p.From = new P3(0, 0, body.SkinAt[Bones.Spine1].Z); p.Along = P3.Up; p.Low = body.SkinAt[bone].Y - 0.2f; length = body.SkinAt[Bones.Neck1].Y + 0.05f - p.Low; }
                else { p.Along = body.From[bone + 1].Unit; p.Low = -0.05f; length = body.From[bone + 1].Length + 0.1f; }
                p.Ahead = P3.Ahead.Across(p.Along).Unit; p.Side = P3.Cross(p.Along, p.Ahead); p.Rows = (int)(length / Row) + 2; p.Out = new float[p.Rows * Round]; mParts[bone] = p;
            }
            // The helmet, about an upright line through its middle.
            {
                float left = 0, right = 0, back = 0, ahead = 0, low = 0, high = 0; var any = false;
                for (var i = 0; i < suit.At.Length; i++)
                {
                    if (Heaviest(suit.Skin, i) != Bones.Head) continue; var at = Local(Bones.Head, suit.At[i]); if (!any) { left = right = at.X; back = ahead = at.Z; low = high = at.Y; any = true; }
                    left = Math.Min(left, at.X); right = Math.Max(right, at.X); back = Math.Min(back, at.Z); ahead = Math.Max(ahead, at.Z); low = Math.Min(low, at.Y); high = Math.Max(high, at.Y);
                }
                if (any) { var p = new Part { Bone = Bones.Head, From = new P3((left + right) / 2, 0, (back + ahead) / 2), Along = P3.Up, Ahead = P3.Ahead, Side = P3.Right, Low = low, Rows = (int)((high - low) / Row) + 2 }; p.Out = new float[p.Rows * Round]; mParts[Bones.Head] = p; }
            }
            var trunk = mParts[Bones.Pelvis]; mPlate = new Part { Bone = Bones.Spine3, From = trunk.From, Along = trunk.Along, Ahead = trunk.Ahead, Side = trunk.Side, Low = trunk.Low, Rows = trunk.Rows, Out = new float[trunk.Out.Length] };
            for (var t = 0; t < suit.Tri.Length; t += 3)
            {
                int a = suit.Tri[t], b = suit.Tri[t + 1], c = suit.Tri[t + 2]; var bone = Heaviest(suit.Skin, a); var part = Map(bone); if (part < 0 || Map(Heaviest(suit.Skin, b)) != part || Map(Heaviest(suit.Skin, c)) != part) continue;
                P3 pa = Local(part, suit.At[a]), pb = Local(part, suit.At[b]), pc = Local(part, suit.At[c]); var p = mParts[part];
                var steps = 1 + (int)(Math.Max((pb - pa).Length, Math.Max((pc - pa).Length, (pc - pb).Length)) / Fine);
                for (var i = 0; i <= steps; i++) for (var j = 0; j <= steps - i; j++) 
                {
                    var at = pa + (pb - pa) * (i / (float)steps) + (pc - pa) * (j / (float)steps); Reaches(p, at); if (bone == Bones.Spine3) Reaches(mPlate, at);
                }
            }
            foreach (var p in mParts) if (p != null) Fill(p);
            for (var k = 0; k < Shares.Length; k++)
            {
                var sum = 0f; foreach (var elbow in new[] { Bones.LeftElbow, Bones.RightElbow }) { var p = mParts[elbow]; var row = Math.Max(0, Math.Min(p.Rows - 1, (int)Math.Round((body.From[elbow + 1].Length * Shares[k] - p.Low) / Row))); for (var i = 0; i < Round; i++) sum += p.Out[row * Round + i]; }
                Sleeve[k] = Math.Max(0.045f, sum / (2 * Round));
            }
        }

        // How thick a forearm is in its sleeve, from the middle, at each of these places between the elbow and the wrist: the mean all the way round.
        public static readonly float[] Shares = { 0.1f, 0.235f, 0.37f, 0.505f, 0.64f, 0.775f, 0.91f }; public readonly float[] Sleeve = new float[Shares.Length];

        public bool HasHelmet => mParts[Bones.Head] != null;   // then Depth knows the head as well. It isn't one of the parts, as no hand of one's own goes there
        int Map(int bone) => bone == Bones.Head && HasHelmet ? bone : Of(bone);

        // The part that a bone belongs to, or -1: hands, feet and the head have none.
        public static int Of(int bone)
        {
            bone = Bones.Worked(bone); if (Array.IndexOf(sTrunk, bone) >= 0 || bone == Bones.LeftCollar || bone == Bones.RightCollar) return Bones.Pelvis;
            return Array.IndexOf(Parts, bone) >= 0 ? bone : -1;
        }

        static int Heaviest(Skin skin, int point) { var most = point * 4; for (var k = most + 1; k < point * 4 + 4; k++) if (skin.Weight[k] > skin.Weight[most]) most = k; return skin.Bone[most]; }
        P3 Local(int part, P3 resting) => part == Bones.Pelvis ? resting : mBody.SkinTurned[part].Back * (resting - mBody.SkinAt[part]);

        static void Cylinder(Part p, P3 at, out float along, out float round, out float far)
        {
            var off = at - p.From; along = P3.Dot(off, p.Along); float x = P3.Dot(off, p.Side), z = P3.Dot(off, p.Ahead); far = (float)Math.Sqrt(x * x + z * z); round = (float)(Math.Atan2(x, z) / (2 * Math.PI)); if (round < 0) round++;
        }

        static void Reaches(Part p, P3 at)
        {
            Cylinder(p, at, out var along, out var round, out var far); var row = (int)Math.Round((along - p.Low) / Row); if (row < 0 || row >= p.Rows) return;
            var i = row * Round + (int)Math.Round(round * Round) % Round; if (far > p.Out[i]) p.Out[i] = far;
        }

        // A place that no triangle came to gets the mean of its neighbours, those beyond the ends of the part stay empty.
        static void Fill(Part p)
        {
            for (var time = 0; time < Round / 2; time++)
            {
                var was = (float[])p.Out.Clone(); var open = false;
                for (var i = 0; i < was.Length; i++)
                {
                    if (was[i] > 0) continue; int row = i / Round, at = i % Round; float sum = 0; var n = 0;
                    foreach (var k in new[] { row * Round + (at + 1) % Round, row * Round + (at + Round - 1) % Round }) if (was[k] > 0) { sum += was[k]; n++; }
                    if (n > 0) p.Out[i] = sum / n; else open = true;
                }
                if (!open) return;
            }
        }

        // edges: where the suit steps up by more than Step from one place to the next, as at a pouch, all of the way between them counts as high.
        const float Step = 0.02f;
        static float Reach(Part p, float along, float round, bool edges = false)
        {
            var r = (along - p.Low) / Row; if (r < 0 || r >= p.Rows - 1) return 0; var a = round * Round; int row = (int)r, at = (int)a; r -= row; a -= at; at %= Round; var next = (at + 1) % Round;
            float one = p.Out[row * Round + at], two = p.Out[row * Round + next], three = p.Out[(row + 1) * Round + at], four = p.Out[(row + 1) * Round + next];
            if (edges) { var most = Math.Max(Math.Max(one, two), Math.Max(three, four)); if (most - Math.Min(Math.Min(one, two), Math.Min(three, four)) > Step) return most; }
            float low = one * (1 - a) + two * a, high = three * (1 - a) + four * a; return low * (1 - r) + high * r;
        }

        // The same suit with a limb off. There is nothing beyond the cut, and just before it the way out can be shorter through there.
        public Girth Without(Stump cut) { var rest = (Girth)MemberwiseClone(); rest.mCuts = mCuts.Append(cut).ToArray(); return rest; }
        Stump[] mCuts = new Stump[0];
        float Cut(int part, P3 at, float deep)
        {
            foreach (var cut in mCuts) if (Bones.Limb(part) == Bones.Limb(cut.Bone) && part >= cut.Bone) deep = part > cut.Bone ? -1 : Math.Min(deep, P3.Dot(cut.At - at, cut.Normal.Unit));
            return deep;
        }

        // How many metres a point is inside a part, less than nothing outside. at: in the body's space, as body stands now. edges: as in Reach, on an arm or a leg only.
        public float Depth(Joints body, int part, P3 at, bool edges = false)
        {
            var resting = Resting(body, part, at); var deep = Depth(mParts[part], resting, edges && part != Bones.Pelvis && part != Bones.Head); if (part != Bones.Pelvis) return Cut(part, resting, deep);
            var stiff = Skin(body, Bones.Spine3, at); return Math.Max(Math.Max(deep, Depth(mPlate, stiff)), Pack(stiff));
        }
        // The pack on the back is a mesh of its own. A box is near enough: metres in the resting suit.
        static float Pack(P3 at) { return Math.Max(-1, Math.Min(0.23f - Math.Abs(at.X), Math.Min(Math.Min(at.Y - 0.97f, 1.66f - at.Y), Math.Min(-0.17f - at.Z, at.Z + 0.41f)))); }
        // How deep a forearm in its sleeve is in one of the others, all the way round: at the elbow's pad and at the cuff a sleeve is 2 cm thicker on one side than Sleeve says. What the map says there is the way straight out from a part's middle,
        // and the nearest way out is shorter: measured on the suit, by about a third.
        public float Sleeved(Joints body, int elbow, int[] others)
        {
            const int Ways = 12; const float Nearest = 0.65f; var p = mParts[elbow]; var deep = -1f; var length = mBody.From[elbow + 1].Length;
            foreach (var share in Shares) for (var i = 0; i < Ways; i++)
            {
                var angle = i * 2 * Math.PI / Ways; var thick = Reach(p, length * share, i / (float)Ways); if (thick <= 0) continue;
                var at = body.At(elbow) + body.Turned(elbow) * (p.From + p.Along * (length * share) + (p.Side * (float)Math.Sin(angle) + p.Ahead * (float)Math.Cos(angle)) * thick);
                foreach (var part in others) if (part != elbow && part != elbow - 1) deep = Math.Max(deep, Depth(body, part, at));
            }
            return deep > 0 ? deep * Nearest : deep;
        }
        static float Depth(Part p, P3 at, bool edges = false) { Cylinder(p, at, out var along, out var round, out var far); var reach = Reach(p, along, round, edges); return reach <= 0 ? -1 : reach - far; }

        // How a point has to move to be so many metres outside of a part, or nothing when it is: straight away from a line behind its middle. Away from the middle itself, what goes through there would change sides at once.
        public P3 Away(Joints body, int part, P3 at, float clear)
        {
            var by = Depth(body, part, at) + clear; if (by <= 0) return new P3(); var p = mParts[part]; var off = Resting(body, part, at) - p.From; var along = P3.Dot(off, p.Along); off -= p.Along * along; off += P3.Ahead.Across(p.Along) * (part == Bones.Pelvis ? 0.08f : 0.04f);
            by *= Math.Max(0, Math.Min(1, Math.Min(along - p.Low, p.Low + (p.Rows - 2) * Row - along) / 0.05f));   // it begins and ends little by little, or what slides past the end of a part would jump
            var trunk = part == Bones.Pelvis; return (body.Turned(trunk ? Bones.Spine2 : part) * (trunk ? mBody.SkinTurned[Bones.Spine2].Back * off : off)).Unit * by;
        }

        // Where a point would be if the body stood as the map has it. The trunk bends, so there it goes with the two bones it lies between.
        public P3 Resting(Joints body, int part, P3 at)
        {
            if (part != Bones.Pelvis) return body.Turned(part).Back * (at - body.At(part));
            var sum = new P3(); var much = 0f;
            for (var i = 0; i < sTrunk.Length; i++)
            {
                var here = Skin(body, sTrunk[i], at); float from = i == 0 ? float.MinValue : mBody.SkinAt[sTrunk[i]].Y, to = i == sTrunk.Length - 1 ? float.MaxValue : mBody.SkinAt[sTrunk[i + 1]].Y;
                var off = Math.Max(0, Math.Max(from - here.Y, here.Y - to)); var counts = 1 / (0.0004f + off * off); sum += here * counts; much += counts;
            }
            return sum * (1 / much);
        }
        P3 Skin(Joints body, int bone, P3 at) => mBody.SkinAt[bone] + mBody.SkinTurned[bone] * (body.Turned(bone).Back * (at - body.At(bone)));

        // The same as Surface, for a place on the head.
        public bool Helmet(P3 at, out P3 there, out P3 faces) { there = at; faces = P3.Ahead; return HasHelmet && Surface(mParts[Bones.Head], Bones.Head, at, out there, out faces); }

        // The outermost layer above a place on a bone, and which way it faces: both as that bone sees them. False for a bone that has no part.
        public bool Surface(int bone, P3 at, out P3 there, out P3 faces)
        {
            there = at; faces = P3.Ahead; var part = Of(bone); return part >= 0 && Surface(mParts[part], Bones.Worked(bone), at, out there, out faces);
        }

        bool Surface(Part p, int bone, P3 at, out P3 there, out P3 faces)
        {
            var trunk = p.Bone == Bones.Pelvis;
            Cylinder(p, trunk ? mBody.SkinAt[bone] + mBody.SkinTurned[bone] * at : at, out var along, out var round, out _);
            // It faces the way that a palm on it would: by the places 4 cm around it, and not by a buckle.
            const float Near = 0.04f; along = Math.Max(p.Low + Row + Near, Math.Min(p.Low + (p.Rows - 3) * Row - Near, along)); var turn = Near / Math.Max(0.05f, Reach(p, along, round)) / (2 * (float)Math.PI);
            P3 On(float a, float r) { r -= (float)Math.Floor(r); var angle = r * 2 * Math.PI; return p.From + p.Along * a + (p.Side * (float)Math.Sin(angle) + p.Ahead * (float)Math.Cos(angle)) * Reach(p, a, r); }
            var middle = On(along, round); var up = On(along + Near, round) - On(along - Near, round); var around = On(along, round + turn) - On(along, round - turn); var way = P3.Cross(up, around).Unit;
            if (P3.Dot(way, middle - p.From - p.Along * along) < 0) way = -way;
            there = trunk ? mBody.SkinTurned[bone].Back * (middle - mBody.SkinAt[bone]) : middle; faces = trunk ? mBody.SkinTurned[bone].Back * way : way; return true;
        }
    }
}
