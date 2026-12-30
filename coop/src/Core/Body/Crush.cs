// What a suit looks like where two things have crushed somebody: plates cracked into pieces that sit crooked, cloth torn open, and dark lining under both. No blood in it, so it shows at every gore level.
// From one resting suit to another one, as with a hole (Wound.cs): the body goes on as any other, and can be cut later. The dice are thrown by the place itself, so it is the same on every PC. No Unity, any thread.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // Where one of the two things met the body, as the bone there sees it, and which way it pressed, about one long.
    public struct Met
    {
        public int Bone; public P3 At, Way;

        // ---- In a message: 10 bytes. Millimetres, and hundredths of the way
        const float Fine = 1000, Ways = 100;
        public void Write(BinaryWriter w)
        {
            w.Write((byte)Bone); foreach (var x in new[] { At.X, At.Y, At.Z }) w.Write((short)Math.Round(Math.Max(-Far, Math.Min(Far, x)) * Fine));
            foreach (var x in new[] { Way.X, Way.Y, Way.Z }) w.Write((sbyte)Math.Round(Math.Max(-1, Math.Min(1, x)) * Ways));
        }
        public static Met Read(BinaryReader r)
        {
            var met = new Met { Bone = r.ReadByte(), At = new P3(r.ReadInt16() / Fine, r.ReadInt16() / Fine, r.ReadInt16() / Fine), Way = new P3(r.ReadSByte() / Ways, r.ReadSByte() / Ways, r.ReadSByte() / Ways) };
            if (met.Bone >= Bones.Count || met.At.Length > Far * 2 || !(met.Way.Length > 0.5f && met.Way.Length < 1.5f)) throw new InvalidDataException("Bad place");
            return met;   // its way isn't made one long: said once more it has to be the same bytes, as they throw the dice
        }
        const float Far = 2;   // metres from the bone

        public override string ToString() => Bones.Names[Bone];
    }

    public static partial class Crush
    {
        public const int Most = 2;          // places: one for each of the two things
        const float Under = 0.012f, Lip = 0.03f, Curls = 0.014f;   // metres: how deep the lining lies, how much of the cloth beside a tear curls up, and how far
        const float Deep = 0.06f;           // a tear stays on its side of a limb
        const float Inside = 0.1f;          // so far around a tear one can see the cloth from within, past the lining, where a limb turns away
        const float Rim = 0.01f, Frays = 0.005f;   // how thick a plate is where it broke, and the cloth
        const float Small = 0.13f;          // from corner to corner: a buckle, a lamp or a hose doesn't crack, and is only knocked crooked
        const int Plates = 3, Loose = 6;    // pieces of the suit that crack at one place, and that are knocked crooked

        // The place on a body, as it stands in this pose, that is nearest to a point in the pose's space.
        public static Met? Where(BodyShape suit, Joints pose, P3 point, P3 way)
        {
            if (!(way.Length > 0.5f)) return null; new Bend(pose).Skin(suit, out var at, out _); var best = -1; var least = float.MaxValue;
            foreach (var i in suit.Tri) { if (suit.Under[i] != -1) continue; var off = at[i] - point; var far = P3.Dot(off, off); if (far < least) { least = far; best = i; } }
            if (best < 0) return null;
            var on = 0; for (var k = 1; k < 4; k++) if (suit.Skin.Weight[best * 4 + k] > suit.Skin.Weight[best * 4 + on]) on = k;
            var bone = Bones.Worked(suit.Skin.Bone[best * 4 + on]); return new Met { Bone = bone, At = pose.Turned(bone).Back * (at[best] - pose.At(bone)), Way = (pose.Turned(bone).Back * way).Unit };
        }

        // wide: how long the longest tear is, in metres. Null when nothing of it is on this suit.
        public static Wounded Break(Skeleton body, BodyShape suit, IList<Met> places, float wide)
        {
            if (!(wide > 0.02f)) return null; var work = new Work(suit); var pane = VisorGlass.Pane(suit); var did = false;
            foreach (var met in places) if (suit.Has(met.Bone)) did |= Break(work, body, met, wide, pane);
            return did ? work.Done() : null;
        }

        static bool Break(Work work, Skeleton body, Met met, float wide, int pane)
        {
            var turned = body.SkinTurned[met.Bone]; var place = body.SkinAt[met.Bone] + turned * met.At; var way = (turned * met.Way).Unit; var limb = Bones.Limb(met.Bone); var dice = new Random(Seed(met)); work.Touch(limb);
            // Everything here goes by the place alone, and never by a point's number: a seam in the picture has two points at the same place, and both have to go the same way.
            int cracked = 0, loose = 0; var along = limb == 0 ? new P3() : Along(body, met.Bone);
            foreach (var piece in work.Near(place, wide * 0.6f, pane))
                if (piece.Size > Small) { if (cracked < Plates && Crack(work, piece.Is, piece.At, way, dice)) cracked++; } else if (piece.Far < wide * 0.4f && loose++ < Loose) work.Knock(piece.Is, way * -1, Any(dice, 0.002f, 0.01f), Q4.About(new P3(Any(dice, -1, 1), Any(dice, -1, 1), Any(dice, -1, 1)).Unit, Any(dice, 6, 18)));
            // Under a plate nobody would see a tear: then it is in the cloth beside that. And a second one further on.
            P3? one = work.Cloth(place, wide + 0.05f), two = one == null ? null : work.Cloth(place, wide * 1.5f, one, wide * 0.7f); var torn = one != null && Tear(work, one.Value, way, along, wide, dice); if (two != null) torn |= Tear(work, two.Value, way, along, wide * 0.6f, dice);
            return torn || cracked > 0;
        }

        static int Seed(Met met) { using (var s = new MemoryStream()) using (var w = new BinaryWriter(s)) { met.Write(w); w.Flush(); var seed = 17; foreach (var b in s.ToArray()) seed = unchecked(seed * 31 + b); return seed & int.MaxValue; } }

        // Which way the limb goes at this bone.
        static P3 Along(Skeleton body, int bone) { for (var i = 0; i < Bones.Count; i++) if (Bones.Up[i] == bone && !Bones.IsFinger(i)) return (body.SkinAt[i] - body.SkinAt[bone]).Unit; return bone > 0 ? (body.SkinAt[bone] - body.SkinAt[Bones.Up[bone]]).Unit : new P3(); }

        static float Any(Random dice, float low, float high) => low + (high - low) * (float)dice.NextDouble();

        // A jagged line: from -1 to 1 and back, in uneven teeth.
        static float Jags(float at, float tooth, float shift) { float Saw(float x) { x -= (float)Math.Floor(x); return Math.Abs(x * 4 - 2) - 1; } return 0.65f * Saw(at / tooth + shift) + 0.35f * Saw(at / tooth * 2.7f + shift * 3); }

        static void Axes(P3 facing, P3 like, float turn, out P3 u, out P3 v)
        {
            u = like.Across(facing).Unit; if (u.Length < 0.5f) u = P3.Up.Across(facing).Unit; if (u.Length < 0.5f) u = P3.Right.Across(facing).Unit;
            u = Q4.About(facing, turn) * u; v = P3.Cross(facing, u);
        }

        // ---- What is hard

        static bool Crack(Work work, int piece, P3 middle, P3 way, Random dice)
        {
            var facing = work.Facing(middle, 0.08f, i => work.Piece[i] == piece); if (facing.Length < 0.5f) facing = way * -1; Axes(facing, P3.Up, Any(dice, 0, 180), out var u, out var v);
            Func<P3, float> Line(P3 across, P3 along) { float tooth = Any(dice, 0.03f, 0.05f), shift = Any(dice, 0, 1); return p => P3.Dot(p - middle, across) + 0.007f * Jags(P3.Dot(p - middle, along), tooth, shift); }
            var made = new List<int> { piece }; var line = Line(v, u); var turn = Any(dice, 60, 120); var second = Line(Q4.About(facing, turn) * v, Q4.About(facing, turn) * u);
            var first = work.Split(piece, line); if (first >= 0) made.Add(first);
            var next = work.Split(first >= 0 && dice.Next(2) == 0 ? first : piece, second); if (next >= 0) made.Add(next);
            if (made.Count == 1) return false;
            // One stands off, one hardly, and one in between: with the same height nobody would see the crack between two.
            work.Edges(made); var high = new[] { Any(dice, 0.022f, 0.036f), Any(dice, 0, 0.004f), Any(dice, 0.01f, 0.018f) }; var from = dice.Next(3); for (var i = 0; i < made.Count; i++) work.Lift(made[i], middle, facing, high[(from + i) % 3], Any(dice, 0.005f, 0.012f), Any(dice, 3, 8) * (dice.Next(2) * 2 - 1));
            work.Bare(piece); return true;
        }

        // ---- What is soft

        static bool Tear(Work work, P3 middle, P3 way, P3 along, float wide, Random dice)
        {
            var facing = work.Facing(middle, 0.04f, work.Soft); if (facing.Length < 0.5f) facing = way * -1;
            var limb = along.Length > 0.5f; var length = limb ? Math.Min(wide, 0.2f) : wide; Axes(facing, along, limb ? Any(dice, -35, 35) : Any(dice, 0, 180), out var u, out var v);
            var open = 0.15f * length; float tooth = Any(dice, 0.02f, 0.035f), shift = Any(dice, 0, 1), turn = Any(dice, 55, 115), from = Any(dice, -0.2f, 0.2f) * length; P3 u2 = Q4.About(facing, turn) * u, v2 = Q4.About(facing, turn) * v, start = middle + u * from;
            // How far inside the opening a place is, in metres: more than 0 is open.
            float Slit(P3 p, P3 on, P3 ahead, P3 aside, float half, float wide_)
            {
                float s = P3.Dot(p - on, ahead), l = P3.Dot(p - on, aside); if (Math.Abs(s) >= half) return half - Math.Abs(s) - Math.Abs(l);
                var room = 1 - s * s / half / half; return wide_ * room * (1 + 0.35f * Jags(s, tooth, shift)) - Math.Abs(l + 0.3f * wide_ * room * Jags(s, tooth * 1.7f, shift + 0.4f));
            }
            float Open(P3 p) => Math.Min(P3.Dot(p - middle, facing) + Deep, Math.Max(Slit(p, middle, u, v, length / 2, open / 2), Slit(p, start, u2, v2, length * 0.3f, open * 0.35f)));
            return work.Open(Open, middle, length);
        }

        // ---- The suit while it is worked on

        sealed partial class Work
        {
            readonly BodyShape mSuit; int mPieces; readonly bool[] mChanged; readonly List<int>[] mTri; readonly List<int> mTorn = new List<int>(), mEdge = new List<int>();
            readonly List<P3> mAt, mOut; readonly List<float> mSide, mUv, mWeight; readonly List<int> mBone, mUnder; readonly List<bool> mMay = new List<bool>(), mSoft, mCut;   // mCut: on the line of a crack
            public readonly List<int> Piece;

            public Work(BodyShape suit)
            {
                mSuit = suit; mPieces = suit.Pieces; mAt = new List<P3>(suit.At); mOut = new List<P3>(suit.Out); mSide = new List<float>(suit.Side); mUv = new List<float>(suit.Uv); mBone = new List<int>(suit.Skin.Bone); mWeight = new List<float>(suit.Skin.Weight);
                Piece = new List<int>(suit.Piece); mUnder = new List<int>(suit.Under); mChanged = new bool[suit.Parts.Length]; mTri = suit.Parts.Select(p => new List<int>(new ArraySegment<int>(suit.Tri, p.First, p.Count))).ToArray();
                var soft = new bool[suit.At.Length]; for (var p = 0; p < mTri.Length; p++) if (IsSoft(p)) foreach (var i in mTri[p]) soft[i] = suit.Under[i] != BodyShape.Inner; mSoft = new List<bool>(soft); mCut = new List<bool>(new bool[soft.Length]);
            }

            bool IsSoft(int part) => mSuit.Parts[part].Kind == SuitPart.Cloth || mSuit.Parts[part].Kind == SuitPart.Gloves;
            bool IsHard(int part) { var kind = mSuit.Parts[part].Kind; return kind == SuitPart.Plate || kind == SuitPart.Pads || kind == SuitPart.Pack || kind == SuitPart.Helmet; }

            // Only what follows this limb can break now: the arms hang beside the trunk on the resting suit, wherever they were.
            public void Touch(int limb)
            {
                mMay.Clear(); for (var i = 0; i < mAt.Count; i++) { var may = false; for (var k = i * 4; k < i * 4 + 4; k++) may |= mWeight[k] > 0.3f && Bones.Limb(mBone[k]) == limb; mMay.Add(may); }
            }

            public bool Soft(int i) => mSoft[i] && mMay[i];

            // The hard pieces that reach this near to a place, the nearest first: how large each is, how far it is, and where it comes nearest. pane: the visor, which bursts in its own way.
            public List<(int Is, float Size, float Far, P3 At)> Near(P3 place, float reach, int pane)
            {
                var fars = new float[mPieces]; for (var p = 0; p < fars.Length; p++) fars[p] = float.MaxValue; var ats = new P3[mPieces]; var least = new P3[mPieces]; var most = new P3[mPieces];
                var seen = new bool[mAt.Count];   // each point once: six triangles meet at one, and there are 100000 corners
                for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) foreach (var i in mTri[p])
                {
                    if (seen[i]) continue; seen[i] = true; var piece = Piece[i]; if (piece == pane || !mMay[i]) continue; var at = mAt[i]; var far = (at - place).Length; var first = fars[piece] == float.MaxValue; if (far < fars[piece]) { fars[piece] = far; ats[piece] = at; }
                    if (first) { least[piece] = most[piece] = at; continue; }
                    P3 low = least[piece], high = most[piece]; least[piece] = new P3(Math.Min(low.X, at.X), Math.Min(low.Y, at.Y), Math.Min(low.Z, at.Z)); most[piece] = new P3(Math.Max(high.X, at.X), Math.Max(high.Y, at.Y), Math.Max(high.Z, at.Z));
                }
                return Enumerable.Range(0, fars.Length).Where(p => fars[p] < reach).OrderBy(p => fars[p]).ThenBy(p => p).Select(p => (p, (most[p] - least[p]).Length, fars[p], P3.Mix(ats[p], (least[p] + most[p]) * 0.5f, 0.3f))).ToList();   // a little towards its middle, or only a corner would break off
            }

            // Which way the suit faces around a place, or nothing.
            public P3 Facing(P3 place, float around, Func<int, bool> which) { var sum = new P3(); for (var i = 0; i < mAt.Count; i++) if (which(i) && (mAt[i] - place).Length < around) sum += mOut[i]; return sum.Unit; }

            // The cloth nearest to a place that one can see. past: not that near to this one.
            public P3? Cloth(P3 place, float reach, P3? past = null, float apart = 0)
            {
                P3? best = null; for (var p = 0; p < mTri.Length; p++) if (IsSoft(p)) foreach (var i in mTri[p]) { if (!Soft(i) || mUnder[i] != -1 || (past != null && (mAt[i] - past.Value).Length < apart)) continue; var far = (mAt[i] - place).Length; if (far < reach) { reach = far; best = mAt[i]; } }
                return best;
            }

            // ---- New points

            int Copy(int i, int piece)
            {
                mAt.Add(mAt[i]); mOut.Add(mOut[i]); for (var k = 0; k < 4; k++) { mSide.Add(mSide[i * 4 + k]); mBone.Add(mBone[i * 4 + k]); mWeight.Add(mWeight[i * 4 + k]); } mUv.Add(mUv[i * 2]); mUv.Add(mUv[i * 2 + 1]);
                Piece.Add(piece); mUnder.Add(mUnder[i]); mMay.Add(mMay[i]); mSoft.Add(mSoft[i]); mCut.Add(mCut[i]); return mAt.Count - 1;
            }

            readonly Dictionary<int, float> mSum = new Dictionary<int, float>();
            int Between(int a, int b, float t)
            {
                if (a > b) { var c = a; a = b; b = c; t = 1 - t; }   // the same from both sides
                var n = Copy(a, Piece[a]); mAt[n] = P3.Mix(mAt[a], mAt[b], t); mOut[n] = P3.Mix(mOut[a], mOut[b], t).Unit; if (mOut[n].Length < 0.5f) mOut[n] = mOut[a];
                for (var k = 0; k < 2; k++) mUv[n * 2 + k] = mUv[a * 2 + k] + (mUv[b * 2 + k] - mUv[a * 2 + k]) * t;
                var side = P3.Mix(new P3(mSide[a * 4], mSide[a * 4 + 1], mSide[a * 4 + 2]), new P3(mSide[b * 4], mSide[b * 4 + 1], mSide[b * 4 + 2]), t).Across(mOut[n]).Unit; if (side.Length > 0.5f) { mSide[n * 4] = side.X; mSide[n * 4 + 1] = side.Y; mSide[n * 4 + 2] = side.Z; }
                mUnder[n] = mUnder[a] == mUnder[b] ? mUnder[a] : -1; mMay[n] = mMay[a] || mMay[b]; mSoft[n] = mSoft[a] && mSoft[b]; mCut[n] = mCut[a] && mCut[b];
                mSum.Clear(); for (var k = 0; k < 4; k++) { Add(mBone[a * 4 + k], mWeight[a * 4 + k] * (1 - t)); Add(mBone[b * 4 + k], mWeight[b * 4 + k] * t); }
                var four = mSum.OrderByDescending(s => s.Value).ThenBy(s => s.Key).Take(4).ToArray(); var all = four.Sum(s => s.Value);
                for (var k = 0; k < 4; k++) { mBone[n * 4 + k] = k < four.Length ? four[k].Key : 0; mWeight[n * 4 + k] = k < four.Length ? four[k].Value / all : 0; }
                return n;
            }
            void Add(int bone, float weight) { if (weight > 0) mSum[bone] = (mSum.TryGetValue(bone, out var had) ? had : 0) + weight; }

            // Not both in one long: of two neighbours in a mesh that has nearly always the same few hashes, and 20 s went into it.
            static (int, int) Pair(int a, int b) => a < b ? (a, b) : (b, a);

            // Divides triangles until no edge has to be divided any more. By the places of its two ends alone, so both triangles at an edge do the same, and no crack opens.
            void Finer(int part, Func<int, int, bool> divide)
            {
                for (var pass = 0; pass < 9; pass++)
                {
                    var was = mTri[part]; var now = new List<int>(was.Count); var middles = new Dictionary<(int, int), int>(); var did = false;
                    int Middle(int a, int b) { if (!divide(a, b)) return -1; var key = Pair(a, b); if (!middles.TryGetValue(key, out var m)) middles[key] = m = Between(a, b, 0.5f); return m; }
                    for (var t = 0; t < was.Count; t += 3)
                    {
                        int a = was[t], b = was[t + 1], c = was[t + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                        for (var k = 0; k < 2 && ab < 0; k++) { int x = a, y = ab; a = b; b = c; c = x; ab = bc; bc = ca; ca = y; }   // so that a to b is one that is divided
                        if (ab < 0) { now.Add(a); now.Add(b); now.Add(c); continue; }
                        did = true;
                        if (bc >= 0 && ca >= 0) now.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
                        else if (bc >= 0) now.AddRange(new[] { ab, b, bc, a, ab, bc, a, bc, c });
                        else if (ca >= 0) now.AddRange(new[] { a, ab, ca, ab, b, c, ab, c, ca });
                        else now.AddRange(new[] { a, ab, c, ab, b, c });
                    }
                    if (!did) return; mTri[part] = now; mChanged[part] = true;
                }
            }

            // Parts the triangles along the line where the number of their corners goes through 0: what is over it goes. rim: gets the new edges, as they go around what stays.
            void Part(List<int> was, Func<int, float> much, Dictionary<(int, int), int> cuts, List<int> stays, List<int> goes, List<int> rim = null)
            {
                int On(int a, int b, float x, float y) { var key = Pair(a, b); if (!cuts.TryGetValue(key, out var m)) { cuts[key] = m = Between(a, b, x / (x - y)); mCut[m] = true; } return m; }
                for (var t = 0; t < was.Count; t += 3)
                {
                    int a = was[t], b = was[t + 1], c = was[t + 2]; float x = much(a), y = much(b), z = much(c); var over = (x > 0 ? 1 : 0) + (y > 0 ? 1 : 0) + (z > 0 ? 1 : 0);
                    if (over == 0 || over == 3) { var into = over == 0 ? stays : goes; into.Add(a); into.Add(b); into.Add(c); continue; }
                    while ((x > 0) == (y > 0) || (x > 0) == (z > 0)) { int s = a; a = b; b = c; c = s; var f = x; x = y; y = z; z = f; }   // a alone on its side
                    int ab = On(a, b, x, y), ac = On(a, c, x, z); var alone = x > 0 ? goes : stays; var others = x > 0 ? stays : goes; alone.AddRange(new[] { a, ab, ac }); others.AddRange(new[] { ab, b, c, ab, c, ac });
                    rim?.AddRange(x > 0 ? new[] { ac, ab } : new[] { ab, ac });
                }
            }

            // The side of what broke, as thick as it is. Cloth is dark there. Something hard is bare and pale, and its paint has come off along the front as well, or nobody would see a crack that they look at straight.
            void Side(List<int> rim, float thick, bool hard)
            {
                var into = hard ? mEdge : mTorn;
                for (var t = 0; t < rim.Count; t += 2)
                {
                    int a = rim[t], b = rim[t + 1]; var faces = P3.Cross(mAt[b] - mAt[a], mOut[a] + mOut[b]).Unit; if (faces.Length < 0.5f) continue;   // out of what stays, into the gap
                    int from = Copy(a, Piece[a]), to = Copy(b, Piece[b]), low = Copy(a, Piece[a]), high = Copy(b, Piece[b]); mAt[low] = mAt[a] - mOut[a] * thick; mAt[high] = mAt[b] - mOut[b] * thick;
                    foreach (var i in new[] { from, to, low, high }) { mOut[i] = faces; mUnder[i] = -1; } into.AddRange(new[] { to, from, low, to, low, high }); if (!hard) continue;
                    int near = Copy(a, Piece[a]), next = Copy(b, Piece[b]), off = Copy(a, Piece[a]), last = Copy(b, Piece[b]); mAt[near] += mOut[a] * Over; mAt[next] += mOut[b] * Over; mAt[off] += mOut[a] * Over - faces * Chipped(mAt[a]); mAt[last] += mOut[b] * Over - faces * Chipped(mAt[b]);
                    foreach (var i in new[] { near, next, off, last }) mUnder[i] = -1; into.AddRange(new[] { near, next, off, next, last, off });
                }
            }

            const float Over = 0.0008f;   // metres: so far above the paint, or the two would flicker
            static float Chipped(P3 at) => 0.005f + 0.003f * Jags(at.X + at.Y + at.Z, 0.023f, 0.3f);   // how wide a strip lost its paint: by the place, so it is the same on both sides of a corner and on every PC

            // All edges along the cracks in these pieces, once every line has gone through them: an edge that no second triangle has.
            public void Edges(List<int> pieces)
            {
                var rim = new List<int>(); var all = new HashSet<(int, int)>();
                for (var pass = 0; pass < 2; pass++) for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) for (var t = 0; t < mTri[p].Count; t += 3)
                {
                    if (!pieces.Contains(Piece[mTri[p][t]])) continue;
                    for (var k = 0; k < 3; k++) { int a = mTri[p][t + k], b = mTri[p][t + (k + 1) % 3]; if (!mCut[a] || !mCut[b]) continue; if (pass == 0) all.Add((a, b)); else if (!all.Contains((b, a))) { rim.Add(a); rim.Add(b); } }
                }
                Side(rim, Rim, true);
            }

            // The points of a hard piece that a triangle still has: those that went over to another piece stay behind in the list.
            HashSet<int> Its(int piece) { var its = new HashSet<int>(); for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) foreach (var i in mTri[p]) if (Piece[i] == piece) its.Add(i); return its; }

            // One hard piece becomes two. Returns the new one, or -1 when the line goes past it.
            public int Split(int piece, Func<P3, float> line)
            {
                float low = 0, high = 0; foreach (var i in Its(piece)) { var f = line(mAt[i]); low = Math.Min(low, f); high = Math.Max(high, f); } if (low > -0.015f || high < 0.015f) return -1;
                var fresh = mPieces++; var cuts = new Dictionary<(int, int), int>(); var other = new Dictionary<int, int>(); int Other(int i) { if (!other.TryGetValue(i, out var n)) other[i] = n = Copy(i, fresh); return n; }
                for (var p = 0; p < mTri.Length; p++)
                {
                    if (!IsHard(p) || !mTri[p].Any(i => Piece[i] == piece)) continue;
                    Finer(p, (a, b) => { if (Piece[a] != piece || (mAt[a] - mAt[b]).Length < 0.02f) return false; float x = line(mAt[a]), y = line(mAt[b]); return x * y <= 0 || Math.Min(Math.Abs(x), Math.Abs(y)) < 0.02f; });
                    List<int> its = new List<int>(), rest = new List<int>(), stays = new List<int>(), goes = new List<int>(); for (var t = 0; t < mTri[p].Count; t += 3) Put(Piece[mTri[p][t]] == piece ? its : rest, mTri[p], t);
                    Part(its, i => line(mAt[i]), cuts, stays, goes); rest.AddRange(stays); rest.AddRange(goes.Select(Other)); mTri[p] = rest; mChanged[p] = true;
                }
                return fresh;
            }
            static void Put(List<int> into, List<int> from, int t) { into.Add(from[t]); into.Add(from[t + 1]); into.Add(from[t + 2]); }

            // A piece that broke off sits crooked: its far end stays where it was, and it stands off by so much where it broke.
            public void Lift(int piece, P3 middle, P3 facing, float high, float apart, float turn)
            {
                var sum = new P3(); var many = 0; for (var i = 0; i < mAt.Count; i++) if (Piece[i] == piece) { sum += mAt[i]; many++; } if (many == 0) return;
                var way = (sum * (1f / many) - middle).Across(facing).Unit; if (way.Length < 0.5f) return; var far = 0.01f; for (var i = 0; i < mAt.Count; i++) if (Piece[i] == piece) far = Math.Max(far, P3.Dot(mAt[i] - middle, way));
                var on = middle + way * far; var by = Q4.About(P3.Cross(facing, way), (float)Math.Min(14, Math.Atan(high / far) * Q4.Degrees)) * Q4.About(facing, Math.Sign(turn) * Math.Min(Math.Abs(turn), 0.01f / far * Q4.Degrees));
                Turn(piece, on, by, way * apart);
            }

            // One that is too small to crack.
            public void Knock(int piece, P3 facing, float high, Q4 by)
            {
                var sum = new P3(); var many = 0; for (var i = 0; i < mAt.Count; i++) if (Piece[i] == piece) { sum += mAt[i]; many++; } if (many == 0) return;
                for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) foreach (var i in mTri[p]) if (Piece[i] == piece) { mChanged[p] = true; break; }
                Turn(piece, sum * (1f / many), by, facing * high); Bare(piece);
            }

            void Turn(int piece, P3 on, Q4 by, P3 off)
            {
                for (var i = 0; i < mAt.Count; i++) if (Piece[i] == piece) { mAt[i] = on + by * (mAt[i] - on) + off; mOut[i] = by * mOut[i]; var side = by * new P3(mSide[i * 4], mSide[i * 4 + 1], mSide[i * 4 + 2]); mSide[i * 4] = side.X; mSide[i * 4 + 1] = side.Y; mSide[i * 4 + 2] = side.Z; }
            }

            // The cloth under a pad isn't drawn, until somebody can look between its pieces.
            public void Bare(int piece) { for (var p = 0; p < mTri.Length; p++) foreach (var i in mTri[p]) if (mUnder[i] == piece) mChanged[p] = true; for (var i = 0; i < mUnder.Count; i++) if (mUnder[i] == piece) mUnder[i] = Bared; }
            const int Bared = -3;   // drawn, but no place for a tear: nobody would see much of that

            // Takes the cloth away wherever open is more than 0, with lining behind it and lips that curl up around it.
            public bool Open(Func<P3, float> open, P3 middle, float length)
            {
                var did = false; float Much(int i) => Soft(i) ? open(mAt[i]) : -1; var lining = mPieces++; var under = new Dictionary<int, int>(); var rim = new List<int>(); var cuts = new Dictionary<(int, int), int>();
                for (var p = 0; p < mTri.Length; p++)
                {
                    if (!IsSoft(p) || !mTri[p].Any(i => Soft(i) && (mAt[i] - middle).Length < length * 1.5f)) continue;
                    Finer(p, (a, b) =>
                    {
                        if (!Soft(a) && !Soft(b)) return false; var long_ = (mAt[a] - mAt[b]).Length; var half = (mAt[a] + mAt[b]) * 0.5f; if (long_ > 0.05f && (half - middle).Length < length) return true;
                        return long_ > 0.012f && Math.Max(open(half), Math.Max(open(mAt[a]), open(mAt[b]))) > -Lip;
                    });
                    var behind = new List<int>(); for (var t = 0; t < mTri[p].Count; t += 3) if (Much(mTri[p][t]) > -Lip || Much(mTri[p][t + 1]) > -Lip || Much(mTri[p][t + 2]) > -Lip) Put(behind, mTri[p], t);
                    List<int> stays = new List<int>(), goes = new List<int>(); Part(mTri[p], Much, cuts, stays, goes, rim); if (goes.Count == 0) continue; did = true; mTri[p] = stays; mChanged[p] = true;
                    foreach (var i in behind) { if (!under.TryGetValue(i, out var n)) { under[i] = n = Copy(i, lining); mAt[n] = mAt[i] - mOut[i] * Under; mUnder[n] = -1; mSoft[n] = false; } mTorn.Add(n); }
                }
                if (!did) return false; var facing = new P3(); foreach (var i in rim) facing += mOut[i]; facing = facing.Unit; var curled = new HashSet<int>();
                for (var p = 0; p < mTri.Length; p++) if (IsSoft(p)) foreach (var i in mTri[p]) if (Soft(i) && curled.Add(i)) { var much = Math.Min(0, open(mAt[i])); if (much <= -Lip) continue; var near = 1 + much / Lip; mLifts.Add(new KeyValuePair<int, P3>(i, facing * (Curls * near * near))); mChanged[p] = true; }
                foreach (var lift in mLifts) mAt[lift.Key] += lift.Value; mLifts.Clear(); Side(rim, Frays, false); Within(open, lining); return true;
            }

            // The inner side of the cloth around a tear. The game draws cloth only from outside, so at the edge of an arm one would look right through it.
            void Within(Func<P3, float> open, int piece)
            {
                var inner = new Dictionary<int, int>(); bool Near(int i) => Soft(i) && open(mAt[i]) > -Inside;
                for (var p = 0; p < mTri.Length; p++) if (IsSoft(p)) for (var t = 0; t < mTri[p].Count; t += 3)
                {
                    if (!Near(mTri[p][t]) && !Near(mTri[p][t + 1]) && !Near(mTri[p][t + 2])) continue;
                    for (var k = 2; k >= 0; k--) { var i = mTri[p][t + k]; if (!inner.TryGetValue(i, out var n)) { inner[i] = n = Copy(i, piece); mAt[n] = mAt[i] - mOut[i] * 0.001f; mOut[n] = mOut[i] * -1; mUnder[n] = -1; mSoft[n] = false; } mTorn.Add(n); }
                }
            }
            readonly List<KeyValuePair<int, P3>> mLifts = new List<KeyValuePair<int, P3>>();   // all at once: how far each goes depends on where it was

            public Wounded Done()
            {
                var n = mAt.Count; var skin = new Skin(n); mBone.CopyTo(skin.Bone); mWeight.CopyTo(skin.Weight); var tri = new List<int>(); var parts = new List<ShapePart>();
                for (var p = 0; p < mTri.Length; p++) { parts.Add(mSuit.Parts[p].At(tri.Count, mTri[p].Count)); if (mChanged[p]) parts[p].Plane = null; tri.AddRange(mTri[p]); }
                foreach (var (all, material) in new[] { (mTorn, ShapePart.Torn), (mEdge, ShapePart.Edge) }) if (all.Count > 0) { parts.Add(new ShapePart { Name = "broken", Kind = SuitPart.Broken, Material = material, First = tri.Count, Count = all.Count }); tri.AddRange(all); }
                return new Wounded { Same = mChanged.Select(c => !c).ToArray(), Shape = new BodyShape { At = mAt.ToArray(), Out = mOut.ToArray(), Side = mSide.ToArray(), Uv = mUv.ToArray(), Skin = skin, Tri = tri.ToArray(), Parts = parts.ToArray(), Piece = Piece.ToArray(), Under = mUnder.Select(u => u == Bared ? -1 : u).ToArray(), Pieces = mPieces, Lump = mSuit.Lump } };
            }
        }
    }
}
