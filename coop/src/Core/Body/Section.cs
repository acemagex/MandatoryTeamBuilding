// The end of a cut, divided into what a human has there: rings of bone, marrow, muscle, organs. No Unity, any thread.
// No picture is made for it. Each field of one tissue lies on that tissue's own tile in the picture that all cuts share (Tissues.cs), so edges are as sharp as triangles are, and an
// end that is cut once more stays right.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // An end after it was divided.
    public sealed class Divided
    {
        // The points. The first ones are those of the lid itself, in its order. Each new one lies on the way From one To another one before it, this Part of it, so all else about it follows by the same mix.
        public readonly List<P3> At = new List<P3>(); public readonly List<int> From = new List<int>(), To = new List<int>(); public readonly List<float> Part = new List<float>();
        // The corners of the triangles: which point, and where on the picture. A point between two tissues has a corner for each.
        public readonly List<int> Point = new List<int>(); public readonly List<float> Uv = new List<float>();
        public readonly List<int> Tri = new List<int>();             // three corners each
        public readonly List<Tissue> Is = new List<Tissue>();        // one for each triangle
    }

    // The plane of a cut, and how the body stood when it went through. Both halves have the same one, so the second takes over what was worked out for the first.
    public sealed class CutPlane
    {
        readonly P3 mNormal; readonly float mAway; readonly P3[] mBones; readonly Q4[] mTurned; readonly Bend mBend; Section mBy;

        // normal: one metre long. bones, turned: as Section wants them. bend: how the suit stood then, or null when it was at rest.
        public CutPlane(P3 normal, float away, P3[] bones, Q4[] turned, Bend bend) { mNormal = normal; mAway = away; mBones = bones; mTurned = turned; mBend = bend; }

        // The suit with its true inside in that part. limb: as for Section.
        public BodyShape Into(Anatomy body, BodyShape suit, int part, int limb = 0) { return (mBy ?? (mBy = new Section(body, mBones, mTurned, true, limb))).Into(suit, part, mNormal, mAway, mBend); }
    }

    public sealed class Section
    {
        const float Coarse = 0.03f;            // metres: no side of a triangle is longer than this, so that skin that bends takes its end along evenly
        const float Suit = 0.014f, Thinner = 0.16f;   // how thick the suit's lining is: that much, and in a thin limb this part of its half
        const float Bled = 0.0028f, Fatty = 0.008f;   // under it a rim of blood, then fat
        const float Empty = 0.016f;            // further than this from the body, and from the suit's skin, there is nothing: in a helmet, or in a pouch
        const float Far = 0.045f;              // from here on it doesn't matter how far the edge is
        const float Off = 0.0003f;             // how far an edge may lie beside its true place, where it is round
        const float Square = 0.03f;            // for each square this wide a list is made of the shapes that can be met in it
        const float Around = 0.02f;            // and those are all that come as near as this. No side that an edge goes through is longer
        const float Long = 0.045f;             // no point is left out if that made a side longer than this
        const int Rims = 4;                    // the layers that have to do with the edge: nothing, lining, blood, fat
        static readonly float[] sFine = { 0.016f, 0.012f, 0.010f, 0.010f };   // metres: how long the sides of triangles along their edges may be

        readonly Anatomy mBody; readonly P3[] mBones; readonly Q4[] mBack; readonly bool mOrgans; readonly int mLimb;

        // bones, turned: how the body stood when it was cut, all 55 of them. limb: only what is in that one (Bones.Limb), for arms without a body around them. 0 for everything.
        public Section(Anatomy body, P3[] bones, Q4[] turned, bool organs = true, int limb = 0)
        {
            mLimb = limb; mBody = body; mBones = bones; mOrgans = organs; mBack = new Q4[turned.Length]; for (var i = 0; i < turned.Length; i++) mBack[i] = turned[i].Back;
        }

        // lid, tri: one end. normal: what they lie across, one metre long.
        public Divided End(IList<P3> lid, IList<int> tri, P3 normal) { return new Work(this, lid, tri, normal).Made; }

        // A key for a table, made from two numbers in one. .NET makes the hash of a long by XOR of its halves, and two points that share a side were mostly made one after the other. So thousands
        // of sides had the same few hundred hashes, and a cut along both thighs took nearly a second until its inside was there (run 133, 30 December 2026).
        public static long Spread(long key) { return unchecked(key * -7046029254386353131L); }   // an odd number, so no two keys become the same

        // ---- One end. Everything about it is in here, so that several threads can ask the same Section.

        sealed class Work
        {
            public readonly Divided Made = new Divided();
            readonly Section mBy; readonly P3 mU, mV, mMiddle; readonly float mLining, mLarge;    // mLarge: the muscles of a trunk are larger than those of an arm
            readonly P3[] mPlace; readonly bool[] mNear;            // of each form: where its middle is, and whether this end can meet it
            readonly bool[] mSeen = new bool[Bones.All]; readonly P3[] mLocal = new P3[Bones.All]; readonly float[] mAway;
            readonly List<Layer> mLayers = new List<Layer>(); readonly Dictionary<long, Near> mSquares = new Dictionary<long, Near>();
            readonly int mCount;                                    // of all layers. For each point there are as many values
            float[] mValue = new float[1 << 16], mFine = new float[1 << 16]; int mPut;           // of each point: how far it is to each layer, and how long a side may be there
            readonly List<float> mClose = new List<float>();        // and how far to the nearest edge of any layer
            readonly P3[] mRim;                                     // the edge, in pairs
            readonly Dictionary<long, int> mOn = new Dictionary<long, int>();                    // the point on the way between two others. Everybody who has that side is divided there, or cracks open

            public Work(Section by, IList<P3> lid, IList<int> corners, P3 normal)
            {
                // Points that lie in the same place are one, or an end would have edges in its middle.
                var spot = new Dictionary<long, int>(); var tri = new List<int>(corners.Count); Func<int, int> one = i => { var place = Slicer.Spot(lid[i]); if (!spot.TryGetValue(place, out var first)) spot[place] = first = i; return first; };
                for (var t = 0; t < corners.Count; t += 3) { int a = one(corners[t]), b = one(corners[t + 1]), c = one(corners[t + 2]); if (a != b && b != c && c != a) { tri.Add(a); tri.Add(b); tri.Add(c); } }
                mBy = by;
                var used = new Dictionary<long, int>(); for (var t = 0; t < tri.Count; t += 3) for (var k = 0; k < 3; k++) { var key = Pair(tri[t + k], tri[t + (k + 1) % 3]); used.TryGetValue(key, out var n); used[key] = n + 1; }
                var rim = new List<P3>(); foreach (var e in used) if (e.Value == 1) { rim.Add(lid[(int)(e.Key >> 32)]); rim.Add(lid[(int)(uint)e.Key]); } mRim = rim.ToArray();
                var low = new P3(float.MaxValue, float.MaxValue, float.MaxValue); var high = -low; foreach (var i in tri) { var p = lid[i]; low = new P3(Math.Min(low.X, p.X), Math.Min(low.Y, p.Y), Math.Min(low.Z, p.Z)); high = new P3(Math.Max(high.X, p.X), Math.Max(high.Y, p.Y), Math.Max(high.Z, p.Z)); }
                mMiddle = tri.Count == 0 ? new P3() : (low + high) * 0.5f; var reach = tri.Count == 0 ? 0 : (high - low).Length * 0.5f;
                // The picture lies turned by some way that depends on the place. So its mirrors never match the body's own, and an arm doesn't look like the other one.
                P3 u = P3.Cross(Math.Abs(normal.Y) < 0.9f ? P3.Up : P3.Right, normal).Unit, v = P3.Cross(normal, u); var turn = 0.45f + mMiddle.X * 7 + mMiddle.Y * 5 + mMiddle.Z * 3; mU = u * (float)Math.Cos(turn) + v * (float)Math.Sin(turn); mV = P3.Cross(normal, mU);

                // Only what the plane goes through, and near this end.
                mAway = new float[by.mBody.Forms.Count]; mPlace = new P3[mAway.Length]; mNear = new bool[mAway.Length];
                for (var i = 0; i < mNear.Length; i++) { var f = by.mBody.Forms[i]; mPlace[i] = by.mBones[f.Bone] + by.mBack[f.Bone].Back * f.Middle; var d = mPlace[i] - mMiddle; mNear[i] = (by.mLimb == 0 || Bones.Limb(f.Bone) == by.mLimb) && Math.Abs(P3.Dot(d, normal)) < f.Reach + 0.004f && d.Length < f.Reach + reach + 0.004f; }
                foreach (var layer in by.mBody.Layers) if (layer.Form.Any(i => mNear[i]) && (!layer.Organ || by.mOrgans || Hollowed(layer.Is))) mLayers.Add(layer);
                mCount = Rims + mLayers.Count;

                // The lining is as thick as the end allows. The widest place of it is looked for among its triangles' middles and corners.
                var half = 0f; for (var t = 0; t < tri.Count; t += 3) { P3 a = lid[tri[t]], b = lid[tri[t + 1]], c = lid[tri[t + 2]]; if (P3.Cross(b - a, c - a).Length < 1e-5f) continue; half = Math.Max(half, Rim(mRim, (a + b + c) * (1 / 3f))); half = Math.Max(half, Rim(mRim, P3.Mix(a, b, 0.5f))); half = Math.Max(half, Rim(mRim, P3.Mix(b, c, 0.5f))); half = Math.Max(half, Rim(mRim, P3.Mix(c, a, 0.5f))); }
                mLining = Math.Min(Suit, half * Thinner); mLarge = Math.Max(1, Math.Min(2.4f, half / 0.075f));

                for (var i = 0; i < lid.Count; i++) New(lid[i], i, i, 0);
                var all = Finer(tri); all = Closed(all, null); var what = new List<Tissue>(); all = Sorted(all, what); all = Closed(all, what);
                all = Thinned(all, what, lid.Count); mOn.Clear(); all = Folded(all, what); all = Closed(all, what); Lay(all, what); Keep(lid.Count);
            }

            // What there is instead of an organ when only bones are wanted: brain, lungs and heart leave a hollow, the rest is muscle.
            static bool Hollowed(Tissue what) { return what == Tissue.Brain || what == Tissue.Lung || what == Tissue.Heart; }
            Tissue Is(int layer) { if (layer < Rims) return layer == 0 ? Tissue.Hollow : layer == 1 ? Tissue.Lining : Tissue.Muscle; var l = mLayers[layer - Rims]; return l.Organ && !mBy.mOrgans ? Tissue.Hollow : l.Is; }

            static long Pair(int a, int b) { return a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a; }
            static long Side(int a, int b) { return Spread(Pair(a, b)); }

            // ---- What is where

            // What can be met in one square, seen from anywhere in it. All else is further away than Around, and the body itself than Far.
            sealed class Near { public int[] Live, Skin; public int[][] Form; public float[][] More, Shell, Fine; public P3[] Rim; }

            Near Here(P3 p)
            {
                var off = p - mMiddle; float x = P3.Dot(off, mU) / Square, y = P3.Dot(off, mV) / Square; int i = (int)Math.Floor(x), j = (int)Math.Floor(y); var key = Spread((long)i << 32 | (uint)j); if (mSquares.TryGetValue(key, out var there)) return there;
                var middle = p + mU * ((i + 0.5f - x) * Square) + mV * ((j + 0.5f - y) * Square); var reach = Square * 0.7072f; var live = new List<int>(); var on = new bool[mNear.Length]; Func<int, float, bool> within = (f, more) => mNear[f] && (mPlace[f] - middle).Length < mBy.mBody.Forms[f].Reach + reach + more;
                for (var f = 0; f < on.Length; f++) on[f] = within(f, Around + 0.004f);
                var near = new Near { Form = new int[mLayers.Count][], More = new float[mLayers.Count][], Shell = new float[mLayers.Count][], Fine = new float[mLayers.Count][], Skin = mBy.mBody.Body.Where(f => within(f, Far)).ToArray() }; var wanted = new bool[on.Length]; foreach (var f in near.Skin) wanted[f] = true;
                for (var l = 0; l < mLayers.Count; l++)
                {
                    var layer = mLayers[l]; var mine = new List<int>(); for (var k = 0; k < layer.Form.Count; k++) if (on[layer.Form[k]]) { mine.Add(k); wanted[layer.Form[k]] = true; }
                    near.Form[l] = mine.Select(k => layer.Form[k]).ToArray(); near.More[l] = mine.Select(k => layer.More[k]).ToArray(); near.Shell[l] = mine.Select(k => layer.Shell[k]).ToArray();
                    // A side this long strays from a curve that tight by Off.
                    near.Fine[l] = mine.Select(k => Math.Max(0.0035f, 2 * (float)Math.Sqrt(2 * Off * Math.Max(0.0015f, mBy.mBody.Forms[layer.Form[k]].Round - layer.More[k])))).ToArray();
                }
                for (var f = 0; f < wanted.Length; f++) if (wanted[f]) live.Add(f);
                var rim = new List<P3>(); for (var r = 0; r < mRim.Length; r += 2) if (Rim(new[] { mRim[r], mRim[r + 1] }, middle) < reach + Far) { rim.Add(mRim[r]); rim.Add(mRim[r + 1]); }
                near.Live = live.ToArray(); near.Rim = rim.ToArray(); return mSquares[key] = near;
            }

            static float Rim(P3[] rim, P3 p)
            {
                var least = float.MaxValue;
                for (var i = 0; i < rim.Length; i += 2) { P3 d = p - rim[i], w = rim[i + 1] - rim[i]; var size = P3.Dot(w, w); var t = size < 1e-12f ? 0 : Math.Max(0, Math.Min(1, P3.Dot(d, w) / size)); d -= w * t; var dd = P3.Dot(d, d); if (dd < least) least = dd; }
                return least == float.MaxValue ? Far : (float)Math.Sqrt(least);
            }

            int New(P3 p, int from, int to, float part)
            {
                var number = Made.At.Count; Made.At.Add(p); Made.From.Add(from); Made.To.Add(to); Made.Part.Add(part);
                var near = Here(p); var edge = Math.Min(Far, Rim(near.Rim, p)); Array.Clear(mSeen, 0, mSeen.Length);
                foreach (var i in near.Live) { var f = mBy.mBody.Forms[i]; if (!mSeen[f.Bone]) { mSeen[f.Bone] = true; mLocal[f.Bone] = mBy.mBack[f.Bone] * (p - mBy.mBones[f.Bone]); } mAway[i] = f.Away(mLocal[f.Bone]); }
                if (mPut + mCount > mValue.Length) { Array.Resize(ref mValue, mValue.Length * 2); Array.Resize(ref mFine, mFine.Length * 2); } mClose.Add(float.MaxValue);
                var skin = Far; foreach (var i in near.Skin) skin = Math.Min(skin, mAway[i]);
                var beyond = Math.Max(skin, mLining - edge);       // more than 0 where the suit begins
                Put(-Math.Min(edge - Empty, skin - Empty), sFine[0]); Put(-beyond, sFine[1]); Put(-beyond - Bled, sFine[2]); Put(-beyond - Bled - Math.Min(Fatty, mLining), sFine[3]);
                for (var l = 0; l < mLayers.Count; l++)
                {
                    float least = Around, fine = Coarse; int[] form = near.Form[l]; float[] more = near.More[l], shell = near.Shell[l];
                    for (var k = 0; k < form.Length; k++) { var d = mAway[form[k]]; d = shell[k] > 0 ? Math.Max(-d, d - shell[k]) : d + more[k]; if (d < least) { least = d; fine = near.Fine[l][k]; } }
                    Put(least, fine);
                }
                return number;
            }
            void Put(float value, float fine) { var size = Math.Abs(value); mValue[mPut] = size < 1e-6f ? 1e-6f : value; mFine[mPut++] = fine; var last = mClose.Count - 1; if (size < mClose[last]) mClose[last] = size; }

            // The order in which the layers are asked: what is outside first, then the bones and what is in them, then the rim of blood and fat, then the organs.
            IEnumerable<int> Order()
            {
                yield return 0; yield return 1;
                for (var l = 0; l < mLayers.Count; l++) if (!mLayers[l].Organ || mLayers[l].Is == Tissue.Brain) yield return Rims + l;
                yield return 2; yield return 3;
                for (var l = 0; l < mLayers.Count; l++) if (mLayers[l].Organ && mLayers[l].Is != Tissue.Brain) yield return Rims + l;
            }

            // ---- Dividing. A list of triangles goes in, and one that covers the same comes out

            int Between(int a, int b, float part)
            {
                var key = Side(a, b); if (mOn.TryGetValue(key, out var there)) return there;
                if (a > b) { var s = a; a = b; b = s; part = 1 - part; }
                return mOn[key] = New(P3.Mix(Made.At[a], Made.At[b], part), a, b, part);
            }

            // Until no side is longer than the finest thing near it allows. What can't have an edge of any tissue in it stays as it is.
            List<int> Finer(List<int> tri)
            {
                var into = new List<int>(); var todo = new Stack<int>(); var order = new List<int>(Order());
                for (var t = 0; t < tri.Count; t += 3)
                {
                    Push(todo, tri[t], tri[t + 1], tri[t + 2]);
                    while (todo.Count > 0)
                    {
                        int a = todo.Pop(), b = todo.Pop(), c = todo.Pop(); float ab = (Made.At[b] - Made.At[a]).Length, bc = (Made.At[c] - Made.At[b]).Length, ca = (Made.At[a] - Made.At[c]).Length, most = Math.Max(ab, Math.Max(bc, ca)); var divide = most > Coarse;
                        if (!divide && Math.Min(mClose[a], Math.Min(mClose[b], mClose[c])) < most * 0.58f) foreach (var l in order)
                        {
                            if (divide) break;
                            float x = mValue[a * mCount + l], y = mValue[b * mCount + l], z = mValue[c * mCount + l]; var near = Math.Min(Math.Abs(x), Math.Min(Math.Abs(y), Math.Abs(z))) < most * 0.58f;   // no point of a triangle is further than that from its nearest corner
                            if (!near && x < 0 && y < 0 && z < 0) break;   // all of it is this
                            divide = near && most > Math.Min(mFine[a * mCount + l], Math.Min(mFine[b * mCount + l], mFine[c * mCount + l]));
                        }
                        if (!divide) { into.Add(a); into.Add(b); into.Add(c); continue; }
                        if (most == bc) { var s = a; a = b; b = c; c = s; } else if (most == ca) { var s = c; c = b; b = a; a = s; }
                        var m = Between(a, b, 0.5f); Push(todo, m, b, c); Push(todo, a, m, c);
                    }
                }
                return into;
            }
            static void Push(Stack<int> todo, int a, int b, int c) { todo.Push(c); todo.Push(b); todo.Push(a); }

            // Whoever shares a side that was divided is divided there too.
            List<int> Closed(List<int> tri, List<Tissue> what)
            {
                var into = new List<int>(tri.Count); var todo = new Stack<int>(); var kinds = what == null ? null : new List<Tissue>(what.Count);
                for (var t = 0; t < tri.Count; t += 3)
                {
                    Push(todo, tri[t], tri[t + 1], tri[t + 2]);
                    while (todo.Count > 0)
                    {
                        int a = todo.Pop(), b = todo.Pop(), c = todo.Pop(); var cut = false;
                        for (var k = 0; k < 3 && !cut; k++)
                        {
                            if (mOn.TryGetValue(Side(a, b), out var m)) { Push(todo, m, b, c); Push(todo, a, m, c); cut = true; }
                            else { var s = a; a = b; b = c; c = s; }
                        }
                        if (!cut) { into.Add(a); into.Add(b); into.Add(c); kinds?.Add(what[t / 3]); }
                    }
                }
                if (kinds != null) { what.Clear(); what.AddRange(kinds); }
                return into;
            }

            // Splits along the edge of each layer, one layer after the other. What lies in it is done. tri is used up.
            List<int> Sorted(List<int> tri, List<Tissue> what)
            {
                List<int> done = new List<int>(tri.Count * 2), rest = new List<int>(tri.Count * 2);   // one pair for all layers, as each can be large
                foreach (var l in Order())
                {
                    rest.Clear(); var kind = l == 2 ? Tissue.Blood : l == 3 ? Tissue.Fat : Is(l);
                    Func<int, float> value = i => mValue[i * mCount + l]; Action<bool, int, int, int> sort = (inside, a, b, c) => { var to = inside ? done : rest; to.Add(a); to.Add(b); to.Add(c); if (inside) what.Add(kind); };
                    for (var t = 0; t < tri.Count; t += 3)
                    {
                        int a = tri[t], b = tri[t + 1], c = tri[t + 2]; bool p = value(a) < 0, q = value(b) < 0, r = value(c) < 0;
                        if (p == q && q == r) { var to = p ? done : rest; to.Add(a); to.Add(b); to.Add(c); if (p) what.Add(kind); } else Split(a, b, c, value, sort);
                    }
                    var last = tri; tri = rest; rest = last;
                }
                for (var t = 0; t < tri.Count; t += 3) what.Add(Tissue.Muscle);
                done.AddRange(tri); return done;
            }

            // One triangle where value goes through 0. to gets the pieces, and whether they lie where it is less than 0.
            void Split(int a, int b, int c, Func<int, float> value, Action<bool, int, int, int> to)
            {
                float x = value(a), y = value(b), z = value(c); bool p = x < 0, q = y < 0, r = z < 0; if (p == q && q == r) { to(p, a, b, c); return; }
                if (p == r) { var s = a; a = b; b = c; c = s; var v = x; x = y; y = z; z = v; p = q; } else if (p == q) { var s = c; c = b; b = a; a = s; var v = z; z = y; y = x; x = v; p = r; }   // now a is alone on its side
                int ab = Between(a, b, x / (x - y)), ac = Between(a, c, x / (x - z)); to(p, a, ab, ac); to(!p, ab, b, c); to(!p, ab, c, ac);
            }

            // ---- Fewer points: finding an edge takes many that aren't needed once it is found

            readonly int[] mAround = new int[40], mTimes = new int[40], mKind = new int[40]; int mMany;   // a point's neighbours, how many triangles lie along the side to each, and what those are. -1: two different things

            void See(int point, int kind)
            {
                for (var i = Math.Min(mMany, mAround.Length) - 1; i >= 0; i--) if (mAround[i] == point) { mTimes[i]++; if (mKind[i] != kind) mKind[i] = -1; return; }
                if (mMany < mAround.Length) { mAround[mMany] = point; mTimes[mMany] = 1; mKind[mMany] = kind; } mMany++;
            }
            static int Next(int corner) { return corner % 3 == 2 ? corner - 2 : corner + 1; }

            float[] mX, mY;   // where each point lies on the plane
            float Area(int a, int b, int c) { return (mX[b] - mX[a]) * (mY[c] - mY[a]) - (mX[c] - mX[a]) * (mY[b] - mY[a]); }   // twice that
            float Apart(int a, int b) { float x = mX[a] - mX[b], y = mY[a] - mY[b]; return x * x + y * y; }                      // squared

            // Draws each point that no edge needs onto a neighbour. No edge moves by more than Off, no triangle turns over, and where three things meet the point stays. So do the first ones, kept of them, as the
            // skin hangs on those.
            List<int> Thinned(List<int> tri, List<Tissue> what, int kept)
            {
                var points = Made.At.Count; float[] x = mX = new float[points], y = mY = new float[points], off = new float[points]; var again = new bool[points]; int[] first = new int[points], next = new int[tri.Count], at = tri.ToArray(), mark = new int[points]; var gone = new bool[tri.Count / 3];
                for (var i = 0; i < points; i++) { var d = Made.At[i] - mMiddle; x[i] = P3.Dot(d, mU); y[i] = P3.Dot(d, mV); first[i] = -1; again[i] = true; }
                for (var c = 0; c < at.Length; c++) { next[c] = first[at[c]]; first[at[c]] = c; }   // all corners of a point, one after the other
                var stamp = 0;
                for (var round = 0; round < 5; round++)
                {
                    int left = 0, fewer = 0;
                    for (var v = points - 1; v >= kept; v--)
                    {
                        if (!again[v]) continue; again[v] = false;   // nothing around it has changed since it was looked at
                        mMany = 0; float way = 0; var sound = true;
                        for (var c = first[v]; c >= 0; c = next[c])
                        {
                            if (gone[c / 3]) continue; int p = at[Next(c)], q = at[Next(Next(c))]; var kind = (int)what[c / 3]; See(p, kind); See(q, kind);
                            var size = Area(v, p, q); if (Math.Abs(size) < 1e-11f || size * way < 0) sound = false; way = size;
                        }
                        if (mMany == 0) continue; left++; if (!sound || mMany > mAround.Length) continue;
                        int edges = 0, rims = 0, one = -1, two = -1; for (var i = 0; i < mMany; i++) { if (mTimes[i] > 2) sound = false; if (mTimes[i] == 1) rims++; if (mTimes[i] == 1 || mKind[i] < 0) { edges++; two = one; one = mAround[i]; } }
                        if (!sound || edges != 0 && edges != 2 || rims == 1) continue;
                        float strays = 0;
                        if (edges == 2)
                        {
                            var straight = (float)Math.Sqrt(Apart(one, two)); if (straight < 1e-6f || (x[one] - x[v]) * (x[two] - x[v]) + (y[one] - y[v]) * (y[two] - y[v]) >= 0) continue;
                            strays = off[v] + Math.Abs(Area(v, one, two)) / straight; if (strays > (rims == 2 ? 1e-5f : Off)) continue;
                        }

                        // The neighbour that leaves the best triangles.
                        var best = -1; var good = edges == 2 ? 0.01f : 0.04f;
                        for (var i = 0; i < mMany; i++)
                        {
                            var u = mAround[i]; if (edges == 2 && u != one && u != two) continue; var worst = 9f;
                            for (var c = first[v]; c >= 0 && worst > good; c = next[c])
                            {
                                if (gone[c / 3]) continue; int p = at[Next(c)], q = at[Next(Next(c))]; if (p == u || q == u) continue;
                                float up = Apart(u, p), uq = Apart(u, q), size = Area(u, p, q); worst = up > Long * Long || uq > Long * Long || size * way <= 0 ? 0 : Math.Min(worst, Math.Abs(size) / Math.Max(Apart(p, q), Math.Max(up, uq)));
                            }
                            if (worst > good) { good = worst; best = u; }
                        }
                        if (best < 0) continue;

                        // The two may only share the neighbours that lie beside the side between them, or two layers would come to lie on each other.
                        stamp += 2; for (var i = 0; i < mMany; i++) mark[mAround[i]] = stamp;
                        for (var c = first[v]; c >= 0; c = next[c]) { if (gone[c / 3]) continue; int p = at[Next(c)], q = at[Next(Next(c))]; if (p == best) mark[q] = stamp + 1; else if (q == best) mark[p] = stamp + 1; }
                        for (var c = first[best]; c >= 0; c = next[c]) { if (gone[c / 3]) continue; int p = at[Next(c)], q = at[Next(Next(c))]; if (p != v && q != v && (mark[p] == stamp || mark[q] == stamp)) sound = false; }
                        if (!sound) continue;

                        for (int c = first[v], then; c >= 0; c = then)
                        {
                            then = next[c]; if (gone[c / 3]) continue; if (at[Next(c)] == best || at[Next(Next(c))] == best) { gone[c / 3] = true; continue; }
                            at[c] = best; next[c] = first[best]; first[best] = c;
                        }
                        for (var i = 0; i < mMany; i++) again[mAround[i]] = true;
                        first[v] = -1; fewer++; if (edges == 2) { off[one] = Math.Max(off[one], strays); off[two] = Math.Max(off[two], strays); }
                    }
                    if (fewer * 50 < left) break;
                }
                var into = new List<int>(); var kinds = new List<Tissue>(); for (var t = 0; t < gone.Length; t++) if (!gone[t]) { for (var k = 0; k < 3; k++) into.Add(at[t * 3 + k]); kinds.Add(what[t]); }
                what.Clear(); what.AddRange(kinds); return into;
            }

            // Leaves out the points that nothing hangs on any more. One that another one was mixed from stays.
            void Keep(int kept)
            {
                var all = Made.At.Count; var needed = new bool[all]; foreach (var p in Made.Point) needed[p] = true; for (var i = 0; i < kept; i++) needed[i] = true;
                for (var i = all - 1; i >= kept; i--) if (needed[i]) { needed[Made.From[i]] = true; needed[Made.To[i]] = true; }
                var now = new int[all]; var n = 0; for (var i = 0; i < all; i++) if (needed[i]) { now[i] = n; Made.At[n] = Made.At[i]; Made.Part[n] = Made.Part[i]; Made.From[n] = now[Made.From[i]]; Made.To[n] = now[Made.To[i]]; n++; }
                Made.At.RemoveRange(n, all - n); Made.Part.RemoveRange(n, all - n); Made.From.RemoveRange(n, all - n); Made.To.RemoveRange(n, all - n); for (var i = 0; i < Made.Point.Count; i++) Made.Point[i] = now[Made.Point[i]];
            }

            // ---- On the picture

            // Each tissue's tile is as large as in life, and its middle lies in the middle. Beyond its edge it goes on as in a mirror, so triangles are split there.
            float On(int point, bool high, Tissue what) { return P3.Dot(Made.At[point] - mMiddle, high ? mV : mU) / (Tissues.Size(what) * (what == Tissue.Muscle ? mLarge : 1)) + 0.5f; }

            List<int> Folded(List<int> tri, List<Tissue> what)
            {
                var into = new List<int>(tri.Count); var kinds = new List<Tissue>(what.Count); var todo = new Stack<int>();
                for (var t = 0; t < tri.Count; t += 3)
                {
                    var kind = what[t / 3]; Push(todo, tri[t], tri[t + 1], tri[t + 2]);
                    while (todo.Count > 0)
                    {
                        int a = todo.Pop(), b = todo.Pop(), c = todo.Pop(); var whole = true;
                        for (var k = 0; k < 2 && whole; k++)
                        {
                            var high = k == 1; float x = On(a, high, kind), y = On(b, high, kind), z = On(c, high, kind), least = Math.Min(x, Math.Min(y, z)), most = Math.Max(x, Math.Max(y, z)); var line = (float)Math.Floor(least + Hair) + 1; if (line >= most - Hair) continue;
                            whole = false; Split(a, b, c, i => { var v = On(i, high, kind) - line; return Math.Abs(v) < Hair ? Hair : v; }, (inside, p, q, r) => Push(todo, p, q, r));
                        }
                        if (whole) { into.Add(a); into.Add(b); into.Add(c); kinds.Add(kind); }
                    }
                }
                what.Clear(); what.AddRange(kinds); return into;
            }
            const float Hair = 1e-3f;

            void Lay(List<int> tri, List<Tissue> what)
            {
                var corner = new Dictionary<long, int>();
                for (var t = 0; t < tri.Count; t += 3)
                {
                    var kind = what[t / 3]; int x = Cell(tri, t, false, kind), y = Cell(tri, t, true, kind);
                    for (var k = 0; k < 3; k++)
                    {
                        var point = tri[t + k]; var key = (long)point << 24 | (long)(int)kind << 16 | (long)(x & 255) << 8 | (long)(y & 255);
                        if (!corner.TryGetValue(key, out var number))
                        {
                            corner[key] = number = Made.Point.Count; Made.Point.Add(point); Tissues.Place(kind, Mirrored(On(point, false, kind), x), Mirrored(On(point, true, kind), y), out var u, out var v); Made.Uv.Add(u); Made.Uv.Add(v);
                        }
                        Made.Tri.Add(number);
                    }
                    Made.Is.Add(kind);
                }
            }
            int Cell(List<int> tri, int t, bool high, Tissue what) { return (int)Math.Floor((On(tri[t], high, what) + On(tri[t + 1], high, what) + On(tri[t + 2], high, what)) / 3); }
            static float Mirrored(float at, int cell) { var part = Math.Max(0, Math.Min(1, at - cell)); return (cell & 1) == 0 ? part : 1 - part; }
        }

        // ---- On a suit that has been cut

        const float Flat = 0.0015f;

        // The last ends that were divided. The other half of a cut has the same ones, seen from behind, and most of the time goes into dividing them. This only saves time: whoever finds nothing here divides anew.
        // As many as one plane can lay open: lengthwise through a suit it is 18, and with only 8 kept the first half's were all gone when the second one asked.
        const int Kept = 64;
        sealed class Last { public P3[] At; public Divided Made; public P3 Normal, Faces; }
        volatile Last[] mLast = new Last[0]; public int Anew { get; private set; }   // for tests: how many were divided, and not taken over

        // points: which points of the suit the end's first ones are.
        Divided Find(List<int> lid, P3[] stood, List<int> from, P3 normal, out int[] points)
        {
            var number = new Dictionary<long, int>(); var own = new List<int>(); foreach (var i in lid) { var spot = Slicer.Spot(stood[i]); if (!number.ContainsKey(spot)) { number[spot] = own.Count; own.Add(i); } }
            var faces = Faces(lid, stood); var last = mLast;
            foreach (var one in last)
            {
                if (one.At.Length != own.Count || (one.Normal - normal).Length > 1e-5f) continue;
                // Bent there and back, a point comes home some thousandths of a millimetre beside its place.
                var same = new int[own.Count]; var n = 0; while (n < same.Length) { var at = one.At[n]; var k = own.FindIndex(i => (stood[i] - at).Length < 5e-5f); if (k < 0) break; same[n++] = from[own[k]]; }
                if (n < same.Length) continue; points = same; if (P3.Dot(one.Faces, faces) > 0) return one.Made;
                var turned = new Divided(); turned.At.AddRange(one.Made.At); turned.From.AddRange(one.Made.From); turned.To.AddRange(one.Made.To); turned.Part.AddRange(one.Made.Part); turned.Point.AddRange(one.Made.Point); turned.Uv.AddRange(one.Made.Uv); turned.Is.AddRange(one.Made.Is);
                for (var t = 0; t < one.Made.Tri.Count; t += 3) { turned.Tri.Add(one.Made.Tri[t]); turned.Tri.Add(one.Made.Tri[t + 2]); turned.Tri.Add(one.Made.Tri[t + 1]); }
                return turned;
            }
            var places = own.Select(i => stood[i]).ToArray(); var made = End(places, lid.Select(i => number[Slicer.Spot(stood[i])]).ToArray(), normal);
            Anew++; mLast = last.Skip(Math.Max(0, last.Length - Kept + 1)).Concat(new[] { new Last { At = places, Made = made, Normal = normal, Faces = faces } }).ToArray(); points = own.Select(i => from[i]).ToArray(); return made;
        }

        // Which way most of an end looks, as long as twice its size.
        static P3 Faces(List<int> lid, P3[] at) { var sum = new P3(); for (var t = 0; t < lid.Count; t += 3) sum += P3.Cross(at[lid[t + 1]] - at[lid[t]], at[lid[t + 2]] - at[lid[t]]); return sum; }

        // All ends of a suit that still show the plain picture get their true inside. The suit itself comes back when there is none. limb: as for Section.
        public static BodyShape Fill(BodyShape suit, Anatomy body, int limb = 0)
        {
            for (var p = 0; p < suit.Parts.Length; p++) if (suit.Parts[p].Plane != null) suit = suit.Parts[p].Plane.Into(body, suit, p, limb);
            return suit;
        }

        // Gives the ends of the cuts in one part of a suit their true look. The rest of that part, walls and linings, only moves to its tiles of the picture. bend: how the suit stood when it was cut, or null when it was at rest.
        // normal, away: the plane of the cut, there.
        public BodyShape Into(BodyShape suit, int part, P3 normal, float away, Bend bend)
        {
            var was = suit.Parts[part]; var place = new Dictionary<int, int>(); var from = new List<int>(); for (var t = was.First; t < was.First + was.Count; t++) if (!place.ContainsKey(suit.Tri[t])) { place[suit.Tri[t]] = from.Count; from.Add(suit.Tri[t]); }
            var stood = Stands(suit, from, bend); var lid = new List<int>(); var rest = new List<int>();
            for (var t = was.First; t < was.First + was.Count; t += 3)
            {
                P3 a = stood[place[suit.Tri[t]]], b = stood[place[suit.Tri[t + 1]]], c = stood[place[suit.Tri[t + 2]]]; Func<P3, bool> on = p => Math.Abs(P3.Dot(p, normal) - away) < Flat;
                var flat = on(a) && on(b) && on(c) && suit.Under[suit.Tri[t]] != BodyShape.Inner; for (var k = 0; k < 3; k++) if (flat) lid.Add(place[suit.Tri[t + k]]); else rest.Add(suit.Tri[t + k]);
            }
            var ends = new List<Divided>(); var own = new List<int[]>(); foreach (var one in Apart(lid, from.Count)) { ends.Add(Find(one, stood, from, normal, out var points)); own.Add(points); }

            int n = suit.At.Length, all = n + ends.Sum(e => e.Point.Count), corner = n; var s = new BodyShape { At = Longer(suit.At, all), Out = Longer(suit.Out, all), Side = Longer(suit.Side, all * 4), Uv = Longer(suit.Uv, all * 2), Skin = new Skin(all), Piece = Longer(suit.Piece, all), Under = Longer(suit.Under, all), Pieces = suit.Pieces, Lump = suit.Lump };
            Array.Copy(suit.Skin.Bone, s.Skin.Bone, n * 4); Array.Copy(suit.Skin.Weight, s.Skin.Weight, n * 4); var sum = new float[Bones.All]; foreach (var i in rest) Tissues.Around(suit.Under[i] == BodyShape.Inner ? Tissue.Lining : Tissue.Muscle, suit.At[i], s.Uv, i);
            var faces = P3.Dot(Faces(lid, stood), normal) < 0 ? -normal : normal;
            for (var e = 0; e < ends.Count; e++)
            {
                // Weights for each point: the same mix as its place.
                var made = ends[e]; var old = own[e]; var skin = new Skin(made.At.Count);
                for (var i = 0; i < made.At.Count; i++)
                {
                    if (i < old.Length) { Array.Copy(suit.Skin.Bone, old[i] * 4, skin.Bone, i * 4, 4); Array.Copy(suit.Skin.Weight, old[i] * 4, skin.Weight, i * 4, 4); continue; }
                    Array.Clear(sum, 0, sum.Length); int a = made.From[i] * 4, b = made.To[i] * 4; var much = made.Part[i]; for (var k = 0; k < 4; k++) { sum[skin.Bone[a + k]] += skin.Weight[a + k] * (1 - much); sum[skin.Bone[b + k]] += skin.Weight[b + k] * much; }
                    skin.Pack(i, sum, 0, Bones.All, null);
                }
                for (var c = 0; c < made.Point.Count; c++, corner++)
                {
                    var i = made.Point[c]; Array.Copy(skin.Bone, i * 4, s.Skin.Bone, corner * 4, 4); Array.Copy(skin.Weight, i * 4, s.Skin.Weight, corner * 4, 4);
                    if (i < old.Length) { s.At[corner] = suit.At[old[i]]; s.Out[corner] = suit.Out[old[i]]; } else if (bend == null) { s.At[corner] = made.At[i]; s.Out[corner] = faces; } else bend.Back(s.Skin, corner, made.At[i], faces, P3.Right, out s.At[corner], out s.Out[corner], out _);
                    Relief.Put(s.Side, corner, s.Out[corner], P3.Right, 1); s.Uv[corner * 2] = made.Uv[c * 2]; s.Uv[corner * 2 + 1] = made.Uv[c * 2 + 1]; s.Piece[corner] = suit.Piece[old[0]]; s.Under[corner] = -1;
                }
            }

            var tri = new List<int>(suit.Tri.Length + ends.Sum(e => e.Tri.Count)); s.Parts = new ShapePart[suit.Parts.Length];
            for (var p = 0; p < s.Parts.Length; p++)
            {
                var one = suit.Parts[p]; var first = tri.Count;
                if (p != part) for (var t = one.First; t < one.First + one.Count; t++) tri.Add(suit.Tri[t]); else { tri.AddRange(rest); var on = n; foreach (var e in ends) { foreach (var c in e.Tri) tri.Add(on + c); on += e.Point.Count; } }
                s.Parts[p] = one.At(first, tri.Count - first);
            }
            s.Tri = tri.ToArray(); s.Parts[part].Plane = null; return s;
        }

        // The ends in one plane that don't hang together: trunk and arms get a lining each, as thick as each allows.
        static List<List<int>> Apart(List<int> tri, int points)
        {
            var up = new int[points]; for (var i = 0; i < points; i++) up[i] = i; Func<int, int> root = i => { while (up[i] != i) i = up[i] = up[up[i]]; return i; };
            for (var t = 0; t < tri.Count; t += 3) { up[root(tri[t])] = root(tri[t + 1]); up[root(tri[t + 1])] = root(tri[t + 2]); }
            var made = new Dictionary<int, List<int>>(); for (var t = 0; t < tri.Count; t += 3) { var r = root(tri[t]); if (!made.TryGetValue(r, out var one)) made[r] = one = new List<int>(); for (var k = 0; k < 3; k++) one.Add(tri[t + k]); }
            return made.Values.ToList();
        }

        static P3[] Stands(BodyShape suit, List<int> points, Bend bend)
        {
            var few = new BodyShape { At = new P3[points.Count], Out = new P3[points.Count], Skin = new Skin(points.Count) };
            for (var i = 0; i < points.Count; i++) { few.At[i] = suit.At[points[i]]; few.Out[i] = suit.Out[points[i]]; Array.Copy(suit.Skin.Bone, points[i] * 4, few.Skin.Bone, i * 4, 4); Array.Copy(suit.Skin.Weight, points[i] * 4, few.Skin.Weight, i * 4, 4); }
            if (bend == null) return few.At;
            bend.Skin(few, out var at, out _); return at;
        }

        static T[] Longer<T>(T[] from, int length) { var into = new T[length]; Array.Copy(from, into, from.Length); return into; }
    }
}
