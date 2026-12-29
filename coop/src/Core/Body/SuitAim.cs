// Where a straight line first meets a suit as it stands right now: where the crosshair is on somebody, and where a stinger's beam ends. The rounded shapes of a limp body (Limbs.cs, Struck.cs)
// are for touching, and lie up to 20 cm beside what one sees. No game code here.
//
// The graphics card bends the suit, so nobody has its 125,000 triangles as they stand. The few along the line are bent here too, in the same way. They lie in runs that are close together: large ones, in
// each of those smaller ones, and in those the smallest. For each run it is known which bones move it, how much, and how far it
// reaches, so most of the suit is left out without a look at a triangle.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    // What a bone has done to its part of the resting suit: where the suit's three directions point by now, and where its origin is.
    public struct Moved
    {
        public P3 Right, Up, Ahead, At;

        public P3 Put(P3 p) => new P3(Right.X * p.X + Up.X * p.Y + Ahead.X * p.Z + At.X, Right.Y * p.X + Up.Y * p.Y + Ahead.Y * p.Z + At.Y, Right.Z * p.X + Up.Z * p.Y + Ahead.Z * p.Z + At.Z);
        public P3 Back(P3 way) => new P3(P3.Dot(Right, way), P3.Dot(Up, way), P3.Dot(Ahead, way));   // a direction, as the resting suit has it
    }

    // Bone, At: the spot on the resting suit, as that bone sees it. That is the same on every PC, however the body stands there. Place: where it is now. Far: how far along the line, in metres.
    public struct SuitSpot { public int Bone; public P3 At, Place; public float Far; }

    public sealed class SuitAim
    {
        static readonly int[] sMany = { 512 * 3, 64 * 3, 8 * 3 };   // corners in a run. In each of the first ones are Times of the next
        const int Times = 8;
        const float Rounding = 0.0005f;    // metres
        const float Nearby = 0.3f;         // metres: a claimed spot is looked for this far around the place where it is said to be
        const float Exact = 0.005f;        // metres: this near to it, it is the spot itself
        const float Beside = 0.01f;        // metres: a spot is the middle of where the beam has been, so it can lie a little under a round surface

        struct Run { public P3 Middle; public float Reach; public int First, Bones; }   // of its bones the first one in mMoves, and how many
        struct Move { public int Bone; public float Share, Vary; }                      // the weights of one bone in one run lie between Share - Vary and Share + Vary

        readonly BodyShape mSuit; readonly Skeleton mBody; readonly Run[][] mRuns; readonly Move[] mMoves;   // mRuns: as in sMany
        readonly float[] mSum = new float[Bones.All];

        // What is being looked for, so this is for one thread at a time.
        Moved[] mMoved; P3 mFrom, mWay, mRest; float mFar, mBeside, mAbove; int mBest, mLast = -1;   // mFar: how far the best triangle is, mBest. mLast: the small run that a line ended on the last time
        public int Looked { get; private set; }   // for tests: how many triangles the last line was held against

        // Takes milliseconds, once for a suit, and may be done on another thread.
        public SuitAim(BodyShape suit, Skeleton body)
        {
            mSuit = suit; mBody = body; mRuns = new Run[sMany.Length][]; var moves = new List<Move>(); for (var n = 0; n < sMany.Length; n++) mRuns[n] = Runs(suit, sMany[n], moves);
            mMoves = moves.ToArray();
        }

        static Run[] Runs(BodyShape suit, int many, List<Move> moves)
        {
            var runs = new Run[(suit.Tri.Length + many - 1) / many]; int[] tri = suit.Tri, bone = suit.Skin.Bone, had = new int[Bones.All], points = new int[Bones.All]; var weight = suit.Skin.Weight; float[] sum = new float[Bones.All], low = new float[Bones.All], high = new float[Bones.All];
            for (var r = 0; r < runs.Length; r++)
            {
                int from = r * many, to = Math.Min(tri.Length, from + many), first = moves.Count; float x0 = float.MaxValue, y0 = x0, z0 = x0, x1 = float.MinValue, y1 = x1, z1 = x1;
                for (var i = from; i < to; i++)
                {
                    ref var p = ref suit.At[tri[i]]; int k0 = tri[i] * 4, end = k0 + 4;
                    if (p.X < x0) x0 = p.X;
                    if (p.X > x1) x1 = p.X;
                    if (p.Y < y0) y0 = p.Y;
                    if (p.Y > y1) y1 = p.Y;
                    if (p.Z < z0) z0 = p.Z;
                    if (p.Z > z1) z1 = p.Z;
                    for (var k = k0; k < end; k++) if (weight[k] > 0) sum[bone[k]] += weight[k];
                    for (var k = k0; k < end; k++)
                    {
                        var b = bone[k]; var much = sum[b]; if (much <= 0) continue;
                        sum[b] = 0; if (had[b] <= r) { had[b] = r + 1; moves.Add(new Move { Bone = b }); points[b] = 0; low[b] = high[b] = much; }   // had: the last run that this bone moves, plus one
                        points[b]++; if (much < low[b]) low[b] = much;
                        if (much > high[b]) high[b] = much;
                    }
                }
                for (var m = first; m < moves.Count; m++) { var b = moves[m].Bone; var least = points[b] < to - from ? 0 : low[b]; moves[m] = new Move { Bone = b, Share = (high[b] + least) / 2, Vary = (high[b] - least) / 2 }; }   // it doesn't move all of them
                var middle = new P3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2); var most = 0f;
                for (var i = from; i < to; i++) { var off = suit.At[tri[i]] - middle; most = Math.Max(most, P3.Dot(off, off)); }
                runs[r] = new Run { Middle = middle, Reach = (float)Math.Sqrt(most) + Rounding, First = first, Bones = moves.Count - first };
            }
            return runs;
        }

        // way: one metre long. reach: how far the line goes, in metres. What faces away isn't drawn, so the line goes through that, as the eye does. False: it goes by, or through a hole.
        public bool Meets(Moved[] moved, P3 from, P3 way, float reach, out SuitSpot spot)
        {
            mMoved = moved; mFrom = from; mWay = way; mFar = reach; mBest = -1; Looked = 0;
            if (mLast >= 0) Crossed(mLast);   // most likely it is there again, and then nothing behind it is worth a look
            Through(0, 0, mRuns[0].Length); spot = new SuitSpot(); if (mBest < 0) return false;
            mLast = mBest / sMany[sMany.Length - 1]; int[] tri = mSuit.Tri; var at = mSuit.At;
            var rest = at[tri[mBest]] * (1 - mBeside - mAbove) + at[tri[mBest + 1]] * mBeside + at[tri[mBest + 2]] * mAbove;
            var on = Carries(mBest, mBeside, mAbove); spot = new SuitSpot { Bone = on, At = mBody.SkinTurned[on].Back * (rest - mBody.SkinAt[on]), Place = from + way * mFar, Far = mFar };
            return true;
        }

        // Some runs of one size, and in those that the line may go through the smaller ones.
        void Through(int size, int first, int end)
        {
            var runs = mRuns[size]; if (end > runs.Length) end = runs.Length;
            for (var r = first; r < end; r++)
            {
                if (!Passes(ref runs[r])) continue;
                if (size + 1 < mRuns.Length) Through(size + 1, r * Times, (r + 1) * Times); else Crossed(r);
            }
        }

        // Whether the line may go through a run, before the best that there is so far: whether it comes into a ball that has all of the run in it, however the bones stand. In plain numbers, as the game's Mono is slow with small
        // structs, and this is done some hundred times in a frame.
        //
        // The ball: a bone moves every point of the run by itself as it moves the middle, so these are never further from there than the run reaches. A second bone would have the middle elsewhere, and draws each point that way by
        // its weight. In a small run these weights are nearly the same for all points, so the ball goes along by their Share, and only gets larger by how much they Vary. In a large one with many bones that can be more than
        // the simple answer: each point lies between the places where its bones alone would have it, so no bone draws it further than to its own.
        bool Passes(ref Run run)
        {
            if (run.Bones == 0) return false;
            float x = run.Middle.X, y = run.Middle.Y, z = run.Middle.Z, cx = 0, cy = 0, cz = 0, more = 0, most = 0; ref var one = ref mMoved[mMoves[run.First].Bone];
            float mx = one.Right.X * x + one.Up.X * y + one.Ahead.X * z + one.At.X, my = one.Right.Y * x + one.Up.Y * y + one.Ahead.Y * z + one.At.Y, mz = one.Right.Z * x + one.Up.Z * y + one.Ahead.Z * z + one.At.Z;
            for (int k = run.First + 1, end = run.First + run.Bones; k < end; k++)
            {
                ref var move = ref mMoves[k]; ref var other = ref mMoved[move.Bone];
                float dx = other.Right.X * x + other.Up.X * y + other.Ahead.X * z + other.At.X - mx, dy = other.Right.Y * x + other.Up.Y * y + other.Ahead.Y * z + other.At.Y - my, dz = other.Right.Z * x + other.Up.Z * y + other.Ahead.Z * z + other.At.Z - mz;
                var far = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz); cx += dx * move.Share; cy += dy * move.Share; cz += dz * move.Share; more += far * move.Vary; if (far > most) most = far;
            }
            if (more < most) { mx += cx; my += cy; mz += cz; } else more = most;
            var wide = run.Reach + more; mx -= mFrom.X; my -= mFrom.Y; mz -= mFrom.Z;
            var along = mx * mWay.X + my * mWay.Y + mz * mWay.Z; if (along < -wide || along - wide > mFar) return false;
            mx -= mWay.X * along; my -= mWay.Y * along; mz -= mWay.Z * along; return mx * mx + my * my + mz * mz <= wide * wide;
        }

        // The triangles of one small run.
        void Crossed(int r)
        {
            ref var run = ref mRuns[mRuns.Length - 1][r]; ref var one = ref mMoved[mMoves[run.First].Bone]; var tri = mSuit.Tri; var at = mSuit.At; var many = sMany[sMany.Length - 1];
            // What hangs on a single bone, as all plates do, doesn't bend. There the line is moved, and not the suit.
            var stiff = run.Bones == 1; P3 begin = stiff ? one.Back(mFrom - one.At) : mFrom, goes = stiff ? one.Back(mWay) : mWay;
            for (int t = r * many, end = Math.Min(tri.Length, t + many); t < end; t += 3)
            {
                Looked++; float here, u, v; int a = tri[t], b = tri[t + 1], c = tri[t + 2];
                if (!(stiff ? Crosses(begin, goes, at[a], at[b], at[c], false, out here, out u, out v) : Crosses(begin, goes, Bent(mMoved, a), Bent(mMoved, b), Bent(mMoved, c), false, out here, out u, out v))) continue;
                if (here < 0 || here >= mFar || !Drawn(t)) continue;
                mBest = t; mFar = here; mBeside = u; mAbove = v;
            }
        }

        // Where such a spot is by now, on a body that may stand in another way than where it was found: on the triangle that it lies in.
        public P3 Place(Moved[] moved, int bone, P3 at)
        {
            mRest = mBody.SkinAt[bone] + mBody.SkinTurned[bone] * at; mFar = Beside; mBest = -1; Around(0, 0, mRuns[0].Length); var tri = mSuit.Tri;
            if (mBest < 0) return moved[bone].Put(mRest);   // this suit has nothing there, as after a hole
            return Bent(moved, tri[mBest]) * (1 - mBeside - mAbove) + Bent(moved, tri[mBest + 1]) * mBeside + Bent(moved, tri[mBest + 2]) * mAbove;
        }

        // The same as Through, but on the resting suit, for the triangle that is the nearest to the spot.
        void Around(int size, int first, int end)
        {
            var runs = mRuns[size]; if (end > runs.Length) end = runs.Length;
            for (var r = first; r < end; r++)
            {
                ref var run = ref runs[r]; if (run.Bones == 0) continue;
                float x = run.Middle.X - mRest.X, y = run.Middle.Y - mRest.Y, z = run.Middle.Z - mRest.Z, wide = run.Reach + mFar; if (x * x + y * y + z * z > wide * wide) continue;
                if (size + 1 < mRuns.Length) { Around(size + 1, r * Times, (r + 1) * Times); continue; }
                var tri = mSuit.Tri; var many = sMany[size];
                for (int t = r * many, last = Math.Min(tri.Length, t + many); t < last; t += 3)
                    if (Lies(mRest, mSuit.At[tri[t]], mSuit.At[tri[t + 1]], mSuit.At[tri[t + 2]], out var off, out var u, out var v) && off < mFar && Drawn(t)) { mBest = t; mFar = off; mBeside = u; mAbove = v; }
            }
        }

        // Where a claimed beam goes in, so that the hole is at the same spot on every PC: on the resting suit, whatever the body does there. bone, start, along: as Wound.Seen gives them. ahead: how far along the
        // beam the spot is said to be, in metres. Where nothing is right there, as when that PC has another suit, it is on the surface of that limb which faces the beam and is the nearest to that. False: there is none.
        // It looks through the whole suit, so it is for once in a hole.
        public static bool Enters(BodyShape suit, Skeleton body, int bone, P3 start, P3 along, float ahead, out P3 at)
        {
            bone = Bones.Worked(bone); var turn = body.SkinTurned[bone]; P3 way = (turn * along).Unit, said = body.SkinAt[bone] + turn * start + way * ahead; var limb = Bones.Limb(bone); var tri = suit.Tri; var least = Nearby; at = new P3(); var found = false;
            for (var t = 0; t < tri.Length; t += 3)
            {
                var off = suit.At[tri[t]] - said; if (P3.Dot(off, off) > 4 * Nearby * Nearby) continue;
                if (!Crosses(said, way, suit.At[tri[t]], suit.At[tri[t + 1]], suit.At[tri[t + 2]], true, out var far, out _, out _) || Math.Abs(far) >= least || Hidden(suit, t)) continue;
                // At a shoulder or a hip a triangle hangs on two limbs, and may face elsewhere in the resting suit than it did there.
                if (Math.Abs(far) > Exact && (P3.Dot(P3.Cross(suit.At[tri[t + 1]] - suit.At[tri[t]], suit.At[tri[t + 2]] - suit.At[tri[t]]), way) >= 0 || Bones.Limb(Heaviest(suit.Skin, tri[t])) != limb)) continue;
                least = Math.Abs(far); at = turn.Back * (said + way * far - body.SkinAt[bone]); found = true;
            }
            return found;
        }

        // ---- One triangle

        // Cloth deep under a pad isn't drawn.
        static bool Hidden(BodyShape suit, int triangle) => suit.Under != null && suit.Hidden(triangle, null);
        bool Drawn(int triangle) => !Hidden(mSuit, triangle);

        // Where one point of the suit is by now, as the graphics card puts it.
        P3 Bent(Moved[] moved, int point)
        {
            float x = 0, y = 0, z = 0; ref var rest = ref mSuit.At[point]; int[] bone = mSuit.Skin.Bone; var weight = mSuit.Skin.Weight;
            for (int k = point * 4, end = k + 4; k < end; k++)
            {
                var much = weight[k]; if (much <= 0) continue;
                ref var by = ref moved[bone[k]];
                x += (by.Right.X * rest.X + by.Up.X * rest.Y + by.Ahead.X * rest.Z + by.At.X) * much; y += (by.Right.Y * rest.X + by.Up.Y * rest.Y + by.Ahead.Y * rest.Z + by.At.Y) * much; z += (by.Right.Z * rest.X + by.Up.Z * rest.Y + by.Ahead.Z * rest.Z + by.At.Z) * much;
            }
            return new P3(x, y, z);
        }

        // The bone to name for a spot in a triangle: the one that moves it the most, of those that this piece of a body has. beside, above: how much of the spot is the second corner's and the third's.
        int Carries(int t, float beside, float above)
        {
            var sum = mSum; Array.Clear(sum, 0, sum.Length); var best = -1;
            for (var c = 0; c < 3; c++) for (int k = mSuit.Tri[t + c] * 4, end = k + 4; k < end; k++) sum[Named(mSuit.Skin.Bone[k])] += mSuit.Skin.Weight[k] * (c == 0 ? 1 - beside - above : c == 1 ? beside : above);
            for (var b = 0; b < sum.Length; b++) if (sum[b] > 0 && mSuit.Has(b) && (best < 0 || sum[b] > sum[best])) best = b;
            return best < 0 ? Named(Heaviest(mSuit.Tri[t])) : best;
        }

        // The hand for its fingers, the foot for its toes, the elbow for the skin of the forearm: what the shapes of a limp body name as well.
        static int Named(int bone) { bone = Bones.Worked(bone); return bone == Bones.LeftToe || bone == Bones.RightToe ? Bones.Up[bone] : bone; }

        int Heaviest(int point) => Heaviest(mSuit.Skin, point);
        static int Heaviest(Skin skin, int point) { var most = point * 4; for (int k = most + 1, end = most + 4; k < end; k++) if (skin.Weight[k] > skin.Weight[most]) most = k; return skin.Bone[most]; }

        // Where a line goes through a triangle. behind: also through one that faces away. As on the graphics card, the order of the corners says where it faces, and not the suit's Out, which only shades it.
        // far: how far along it, less than 0 behind its beginning. u, v: how much of the place is b's and c's. A little over the edge counts, so that it can't slip through between two.
        internal static bool Crosses(P3 from, P3 way, P3 a, P3 b, P3 c, bool behind, out float far, out float u, out float v)
        {
            const float Over = -1e-4f; far = u = v = 0;
            P3 ab = b - a, ac = c - a, p = P3.Cross(way, ac); var det = P3.Dot(ab, p); if (det < 1e-12f && (!behind || det > -1e-12f)) return false;
            var s = from - a; u = P3.Dot(s, p) / det; if (u < Over || u > 1 - Over) return false;
            var q = P3.Cross(s, ab); v = P3.Dot(way, q) / det; if (v < Over || u + v > 1 - Over) return false;
            far = P3.Dot(ac, q) / det; return true;
        }

        // Whether a place lies over a triangle, or under it. off: how far from it. u, v: as above.
        static bool Lies(P3 p, P3 a, P3 b, P3 c, out float off, out float u, out float v)
        {
            const float Over = -1e-3f; off = u = v = 0;
            P3 ab = b - a, ac = c - a, ap = p - a, normal = P3.Cross(ab, ac); var size = P3.Dot(normal, normal); if (size < 1e-18f) return false;
            u = P3.Dot(P3.Cross(ap, ac), normal) / size; v = P3.Dot(P3.Cross(ab, ap), normal) / size; if (u < Over || v < Over || u + v > 1 - Over) return false;
            off = Math.Abs(P3.Dot(ap, normal)) / (float)Math.Sqrt(size); return true;
        }
    }
}
