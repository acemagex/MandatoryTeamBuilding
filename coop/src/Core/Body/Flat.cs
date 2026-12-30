// The plates of a suit pressed into one level (Crush.cs). The front of a box keeps its size and goes in as a whole. So its side walls are too long now, and fold outwards along creases, and its outline gets dents.
// The front breaks into a few slabs that reach from edge to edge, fold, and lie as steps. There is no middle to any of it.
// Only the triangles of the plates are worked on, sorted by the loose piece that they belong to: the rest of a suit is five times as many.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public static partial class Crush
    {
        sealed partial class Work
        {
            const float Small = 0.13f;       // metres from corner to corner: a buckle or a bolt doesn't break, and gets no creases
            const float Rigid = 0.23f;       // the same on a helmet, for its lamp and what holds that
            const float Fine = 0.026f;       // how long an edge may be where something folds
            const float Edge = 0.006f, Over = 0.0008f;   // how thick a plate is where it broke, and how far its bare strip lies over the paint, or the two would flicker

            // ---- The suit while it is worked on

            readonly BodyShape mSuit; int mPieces, mCount; readonly bool[] mChanged; readonly List<int>[] mTri;   // for each part that isn't a box: its triangles
            P3[] mAt, mOut; float[] mSide, mUv, mWeight; int[] mBone, mUnder, mPiece; byte[] mCut; byte mKind = 1;   // mCut: on the line of a break. 2: of a fine crack in glass
            readonly List<int> mTorn = new List<int>(), mEdge = new List<int>(), mPale = new List<int>(), mHollow = new List<int>();   // the dark behind plates, bare edges, creases in glass, and the dark in a helmet
            readonly Dictionary<SuitPart, Box> mBoxes = new Dictionary<SuitPart, Box>();

            // A loose piece of something hard, or what it broke into.
            sealed class Bit { public int Part, Is; public List<int> Tri = new List<int>(); public float Size; public Slab Slab; public bool Shell, Pane, Front; }   // Front: it is a Shell or was one, before it broke

            // Things that go in together: the chest plate, the pack, the helmet.
            sealed class Box
            {
                public SuitPart Kind; public readonly List<Bit> Bits = new List<Bit>(); public readonly List<Slab> Slabs = new List<Slab>();
                public float Low, High, A0, A1, B0, B1; public Field Out, Front, Soft; public float Thick => High - Low; public bool Folds => Kind != SuitPart.Helmet;
                public float Deepest(float a, float b) { var most = 0f; foreach (var one in Slabs) if (one.Near(a, b)) most = Math.Max(most, one.Down(a, b)); return most; }
            }

            // A break, as seen along the way it is pressed. How far away it is, on either side.
            sealed class Line { public float A, B, X, Y; public Ragged Off; public float At(float a, float b) => (a - A) * X + (b - B) * Y + Off.At((b - B) * X - (a - A) * Y); }

            // A part of a front that stays in one piece: how much deeper it lies, how it is tipped and shoved, how far the wall below it folds out, and at which height.
            sealed class Slab
            {
                public float A0, A1, B0, B1, Step, Least, Flat, TipA, TipB, ShoveA, ShoveB, A, B, Folds = 1; public float[] Creases = { 0.5f }; public List<Line> Lines = new List<Line>();   // the breaks around it
                public readonly List<(float A, float B, float At, float Slope)> Bends = new List<(float, float, float, float)>();   // straight ridges from edge to edge: which way is across one, where it is, and how steep both its sides go down
                public float Bend(int which, float a, float b) { var its = Bends[which]; return (a - A) * its.A + (b - B) * its.B - its.At; }
                public bool Near(float a, float b) => a > A0 - 0.03f && a < A1 + 0.03f && b > B0 - 0.03f && b < B1 + 0.03f;
                public float Down(float a, float b) { var down = Step + Math.Max(0, Free(a, b) - Flat); foreach (var line in Lines) down = Math.Min(down, 0.015f + 0.6f * Math.Abs(line.At(a, b))); return down; }   // what would stand out over the face is pressed off, and nothing gapes at a break
                public float Free(float a, float b) { var down = -Least + TipA * (a - A) + TipB * (b - B); for (var i = 0; i < Bends.Count; i++) down += Bends[i].Slope * Math.Abs(Bend(i, a, b)); return down; }
                // How far out a wall is at this height of it, 0 to 1: in and out along the creases
                public float Out(float t)
                {
                    float from = 0, was = 0; for (var i = 0; i <= Creases.Length; i++) { float to = i < Creases.Length ? Creases[i] : 1, now = i < Creases.Length ? i == 0 ? 1 : i == 1 ? 0.3f : 0.6f : 0; if (t <= to) return was + (now - was) * (t - from) / (to - from); from = to; was = now; } return 0;
                }
            }
            static readonly Slab sStill = new Slab();

            public Work(BodyShape suit)
            {
                mSuit = suit; mPieces = suit.Pieces; mCount = suit.At.Length; var room = mCount + mCount / 2 + 1000; mChanged = new bool[suit.Parts.Length]; mTri = new List<int>[suit.Parts.Length];
                T[] Of<T>(T[] from, int each) { var all = new T[room * each]; Array.Copy(from, all, mCount * each); return all; }
                mAt = Of(suit.At, 1); mOut = Of(suit.Out, 1); mSide = Of(suit.Side, 4); mUv = Of(suit.Uv, 2); mWeight = Of(suit.Skin.Weight, 4); mBone = Of(suit.Skin.Bone, 4); mUnder = Of(suit.Under, 1); mPiece = Of(suit.Piece, 1); mCut = new byte[room];
                mMark = new int[room]; mValue = new float[room]; mKnown = new int[room]; mA = new float[room]; mB = new float[room]; mZ = new float[room]; mFront = new float[room]; mRest = new float[room]; mTo = new P3[room]; mMoved = new int[room]; mFirst = new int[room]; mFirstAt = new int[room];
                var pane = VisorGlass.Pane(suit);
                for (var p = 0; p < suit.Parts.Length; p++)
                {
                    var part = suit.Parts[p]; var kind = part.Kind; if (kind != SuitPart.Plate && kind != SuitPart.Pack && kind != SuitPart.Helmet) { mTri[p] = new List<int>(new ArraySegment<int>(suit.Tri, part.First, part.Count)); continue; }
                    if (!mBoxes.TryGetValue(kind, out var box)) mBoxes[kind] = box = new Box { Kind = kind }; var bits = new Dictionary<int, Bit>(); Bit last = null;
                    for (var t = part.First; t < part.First + part.Count; t += 3)
                    {
                        var its = suit.Piece[suit.Tri[t]]; if (last == null || last.Is != its) { if (!bits.TryGetValue(its, out last)) { bits[its] = last = new Bit { Part = p, Is = its, Pane = its == pane }; box.Bits.Add(last); } }
                        last.Tri.Add(suit.Tri[t]); last.Tri.Add(suit.Tri[t + 1]); last.Tri.Add(suit.Tri[t + 2]);
                    }
                    foreach (var bit in bits.Values) { var size = Across(bit, out _); bit.Size = size.Length; }
                }
            }

            P3 Across(Bit bit, out P3 middle) { P3 least = new P3(9, 9, 9), most = new P3(-9, -9, -9); foreach (var i in bit.Tri) { var p = mAt[i]; if (p.X < least.X) least.X = p.X; if (p.Y < least.Y) least.Y = p.Y; if (p.Z < least.Z) least.Z = p.Z; if (p.X > most.X) most.X = p.X; if (p.Y > most.Y) most.Y = p.Y; if (p.Z > most.Z) most.Z = p.Z; } middle = (least + most) * 0.5f; return bit.Tri.Count == 0 ? new P3() : most - least; }

            // Each point of these triangles once
            int[] mMark; int mStamp;
            List<int> Points(List<int> tri) { mStamp++; var all = new List<int>(tri.Count / 3); foreach (var i in tri) if (mMark[i] != mStamp) { mMark[i] = mStamp; all.Add(i); } return all; }

            // ---- What is known about a point while one face presses

            int mPress; int[] mKnown; float[] mA, mB, mZ, mFront, mRest, mValue; P3 mU, mV, mOutward; float mLevel, mShift, mGives;
            P3[] mTo; int[] mMoved;   // where it goes

            float Rests(Box box, Slab its, float a, float b) => mLevel - its.Down(a, b) - (box.Folds ? mGives * (box.Kind == SuitPart.Plate ? 1.6f : 1) * Soft01((0.97f - box.Soft.At(a, b)) / 0.3f) * Buckles(a, b) : 0);
            float Buckles(float a, float b) => 0.5f + 0.5f * Jags(a + b * 0.83f, 0.17f, mShift);
            void Know(Box box, Slab its, int i)
            {
                if (mKnown[i] == mPress) return; mKnown[i] = mPress; var p = mAt[i]; float a = P3.Dot(p, mU), b = P3.Dot(p, mV); mA[i] = a; mB[i] = b; mZ[i] = P3.Dot(p, mOutward); mFront[i] = box.Front.At(a, b); mRest[i] = Rests(box, its, a, b);
            }

            // level: how far out the face lies, along outward. head: it is the helmet that it met, and otherwise the plates of the trunk
            public bool Press(bool head, P3 outward, float level, float might, Random dice)
            {
                mPress++; var laid = mLaid.Count; mOutward = outward; mLevel = level; mV = (Math.Abs(outward.Y) > 0.8f ? P3.Ahead : P3.Up).Across(outward).Unit; mU = P3.Cross(outward, mV); mShift = Any(dice, 0, 1); mGives = Mix(0.012f, 0.034f, might);
                var boxes = new List<Box>(); foreach (var kind in head ? new[] { SuitPart.Helmet } : new[] { SuitPart.Plate, SuitPart.Pack }) if (mBoxes.TryGetValue(kind, out var box) && Measure(box) && box.High > level + (head ? -Near - 0.005f : 0.002f)) boxes.Add(box); if (boxes.Count == 0) return false; if (head) mLevel = Math.Min(level, boxes[0].High - 0.004f);
                foreach (var box in boxes)
                {
                    box.Out = new Field(box.A0, box.B0, box.A1, box.B1); var least = box.Low + 0.2f * box.Thick; foreach (var bit in box.Bits) if (bit.Size >= Large) for (var t = 0; t < bit.Tri.Count; t += 3) { P3 one = Seen(bit.Tri[t]), two = Seen(bit.Tri[t + 1]), three = Seen(bit.Tri[t + 2]); if (one.Z > least || two.Z > least || three.Z > least) box.Out.Lay(one, two, three); }
                    box.Front = box.Out.Wider(box.Folds ? 0.036f : 0.006f); if (!box.Folds) box.Front = box.Front.Even(0.012f); box.Soft = box.Out.Soft(0.045f);
                }
                var broke = new List<(Box Box, Bit Bit)>(); Pane pane = null;
                foreach (var box in boxes) { Breaks(box, might, dice, broke); if (head) pane = Pane.Of(this, box, might, dice); }

                foreach (var box in boxes)
                {
                    mChanged[box.Bits[0].Part] = true; foreach (var bit in box.Bits)
                    {
                        mChanged[bit.Part] = true; if (Stands(box, bit)) continue; var its = bit.Slab; bool Moves(int i) { Know(box, its, i); return mFront[i] > mRest[i] && mZ[i] > box.Low; }
                        bit.Tri = Finer(bit.Tri, (a, b) => (mAt[a] - mAt[b]).Length > (bit.Pane ? Pane.Fine : Fine) && (bit.Pane || Moves(a) || Moves(b))); if (bit.Size < Small) continue;
                        if (!box.Folds) { Crease(bit, i => { Know(box, its, i); return mZ[i] - mLevel; }); continue; }
                        foreach (var crease in its.Creases) Crease(bit, i => { Know(box, its, i); return mFront[i] <= mRest[i] ? -1 : (mZ[i] - box.Low) / (mFront[i] - box.Low) - crease; });
                        for (var n = 0; n < its.Bends.Count; n++) { var which = n; Crease(bit, i => { Know(box, its, i); return its.Bend(which, mA[i], mB[i]); }); }
                        if (bit.Shell) Crease(bit, i => { Know(box, its, i); return its.Free(mA[i], mB[i]) - its.Flat; });
                    }
                }
                int dark = mTorn.Count, hollow = mHollow.Count; foreach (var box in boxes) Behind(box);
                if (!head) { Covered(boxes); Hangs(boxes); }
                foreach (var box in boxes) { foreach (var bit in box.Bits) if (!Stands(box, bit) && (pane == null || !bit.Pane)) Goes(box, bit); foreach (var some in Together(box)) Stand(box, some); }
                pane?.Goes(); var open = new List<(List<int> Tri, int At)>(); foreach (var (_, bit) in broke) Open(bit, open); var glass = new List<(List<int> Tri, int At)>(); if (pane != null) foreach (var bit in pane.Bits) Open(bit, glass); var thin = glass.Where(e => mCut[e.Tri[e.At]] == 2 || mCut[e.Tri[e.At % 3 == 2 ? e.At - 2 : e.At + 1]] == 2).ToList(); glass = glass.Except(thin).ToList();
                var all = new List<List<int>>(); foreach (var box in boxes) foreach (var bit in box.Bits) all.Add(bit.Tri); for (var p = 0; p < mTri.Length; p++) if (mTri[p] != null && mChanged[p]) all.Add(mTri[p]); Follow(laid); Move(all); mDarks.Add((mU, mV, mOutward, boxes, mTorn, dark, mTorn.Count)); if (pane != null && pane.Sideways) mDarks.Add((mU, mV, mOutward, boxes, mHollow, hollow, hollow + pane.Dark)); pane?.Mirrors();
                Sides(open, mEdge, 0.0015f, 0.0013f); Sides(glass, mPale, 0.0014f, 0.0009f); Sides(thin, mPale, 0.0008f, 0.0003f); foreach (var (_, bit) in broke) Bare(bit.Is); return true;
            }

            P3 Seen(int i) { var p = mAt[i]; return new P3(P3.Dot(p, mU), P3.Dot(p, mV), P3.Dot(p, mOutward)); }

            bool Measure(Box box)
            {
                box.Slabs.Clear(); box.Low = box.A0 = box.B0 = 9; box.High = box.A1 = box.B1 = -9;
                foreach (var bit in box.Bits) if (bit.Size >= Large) foreach (var i in bit.Tri) { var s = Seen(i); if (s.Z < box.Low) box.Low = s.Z; if (s.Z > box.High) box.High = s.Z; if (s.X < box.A0) box.A0 = s.X; if (s.X > box.A1) box.A1 = s.X; if (s.Y < box.B0) box.B0 = s.Y; if (s.Y > box.B1) box.B1 = s.Y; }
                if (box.Kind == SuitPart.Plate) box.Low = Math.Max(box.Low, box.High - Plate); return box.High > box.Low;
            }

            // Lines from edge to edge, and each further one only through one of the slabs, so that no three meet at a place that looks like a middle. Then how each slab lies.
            void Breaks(Box box, float might, Random dice, List<(Box, Bit)> broke)
            {
                var whole = new Slab { A = (box.A0 + box.A1) / 2, B = (box.B0 + box.B1) / 2 }; box.Slabs.Add(whole); foreach (var bit in box.Bits) { bit.Slab = bit.Pane ? sStill : whole; if (bit.Size < Large) continue; Range(new[] { bit }, out var a0, out var a1, out var b0, out var b1); bit.Shell = a1 - a0 > 0.2f && b1 - b0 > 0.2f && !bit.Pane; bit.Front |= bit.Shell; }
                if (!box.Folds && box.High - mLevel < 0.045f) return;   // a helmet that is only just met keeps its shell whole
                var many = 1 + (int)(box.Kind == SuitPart.Plate ? might * 1.2f : might * 1.6f + 0.5f);
                for (var n = 0; n < many; n++)
                {
                    Slab from = null; var largest = 0f; foreach (var s in box.Slabs) { Range(box.Bits.Where(b => b.Slab == s), out var c0, out var c1, out var d0, out var d1); if ((c1 - c0) * (d1 - d0) > largest) { largest = (c1 - c0) * (d1 - d0); from = s; } } if (from == null) break;
                    Range(box.Bits.Where(b => b.Slab == from), out var a0, out var a1, out var b0, out var b1); var flat = (b1 - b0) * (n == 0 ? 1.15f : 1) >= a1 - a0;   // across its longer side
                    float A = Mix(a0, a1, Any(dice, 0.36f, 0.64f)), B = Mix(b0, b1, Any(dice, 0.34f, 0.66f)), slant = Any(dice, 8, 24) * (dice.Next(2) * 2 - 1) / Q4.Degrees; var line = new Line { A = A, B = B, X = flat ? (float)Math.Sin(slant) : (float)Math.Cos(slant), Y = flat ? (float)Math.Cos(slant) : (float)Math.Sin(slant), Off = new Ragged(dice) };
                    var fresh = new Slab(); var did = false; foreach (var bit in box.Bits.Where(b => b.Slab == from).ToArray())
                    {
                        if (bit.Size > Small) { var its = Split(bit, i => { var s = Seen(i); return line.At(s.X, s.Y); }, 0.02f); if (its == null) continue; did = true; its.Slab = fresh; box.Bits.Add(its); if (!broke.Contains((box, bit))) broke.Add((box, bit)); broke.Add((box, its)); continue; }
                        Across(bit, out var middle); if (line.At(P3.Dot(middle, mU), P3.Dot(middle, mV)) > 0) bit.Slab = fresh;
                    }
                    // What the line goes past is on one side of it as a whole
                    foreach (var bit in box.Bits) if (bit.Slab == from && bit.Size > Small && !broke.Contains((box, bit))) { Across(bit, out var middle); if (line.At(P3.Dot(middle, mU), P3.Dot(middle, mV)) > 0) bit.Slab = fresh; }
                    if (did) { from.Lines.Add(line); fresh.Lines = from.Lines.ToList(); box.Slabs.Add(fresh); }
                }
                // How each lies now: the one is a step deeper than its neighbour, and shoved a little under or over it
                var steps = Enumerable.Range(0, box.Slabs.Count).Select(i => i == 0 ? 0 : Any(dice, 0.002f, Mix(0.004f, 0.009f, might))).OrderBy(_ => dice.Next()).ToArray(); var tips = Mix(3, 6, might) / Q4.Degrees * (box.Folds ? 1 : 0.5f); var tall = box.Thick > 0.16f;
                for (var n = 0; n < box.Slabs.Count; n++)
                {
                    var s = box.Slabs[n]; Range(box.Bits.Where(b => b.Slab == s), out s.A0, out s.A1, out s.B0, out s.B1); s.A = (s.A0 + s.A1) / 2; s.B = (s.B0 + s.B1) / 2; var turned = Any(dice, 0, 6.283f); var much = tips * Any(dice, 0.6f, 1); s.TipA = much * (float)Math.Cos(turned); s.TipB = much * (float)Math.Sin(turned); turned = Any(dice, 0, 3.14f);
                    for (var j = 0; j < (box.Folds ? 3 : 1); j++)
                    {
                        var across = turned + j * Any(dice, 0.8f, 1.3f); float x = (float)Math.Cos(across), y = (float)Math.Sin(across), room = ((s.A1 - s.A0) * Math.Abs(x) + (s.B1 - s.B0) * Math.Abs(y)) / 2;
                        s.Bends.Add((x, y, room * Any(dice, -0.5f, 0.5f), (float)Math.Tan(Mix(9, 19, might) * (box.Kind == SuitPart.Plate ? Mix(1.9f, 1.3f, might) : 1) * Any(dice, 0.7f, 1.1f) / Q4.Degrees) * (j == 1 ? -0.9f : 1)));
                    }
                    float least = 9, most = -9; for (var j = 0; j <= 8; j++) for (var k = 0; k <= 8; k++) { var free = s.Free(Mix(s.A0, s.A1, j / 8f), Mix(s.B0, s.B1, k / 8f)); least = Math.Min(least, free); most = Math.Max(most, free); } s.Least = least; s.Flat = (most - least) * 0.3f; s.Step = steps[n];
                    float toA = whole.A - s.A, toB = whole.B - s.B, far = Math.Max(0.02f, (float)Math.Sqrt(toA * toA + toB * toB)); var shove = Mix(0.006f, 0.014f, might) * Any(dice, 0.7f, 1.2f); s.ShoveA = toA / far * shove; s.ShoveB = toB / far * shove; s.Folds = Any(dice, 0.65f, 1.15f);
                    s.Creases = tall ? new[] { Any(dice, 0.3f, 0.42f), Any(dice, 0.55f, 0.64f), Any(dice, 0.74f, 0.84f) } : new[] { Any(dice, 0.42f, 0.66f) };
                }
            }
            void Range(IEnumerable<Bit> bits, out float a0, out float a1, out float b0, out float b1) { a0 = b0 = 9; a1 = b1 = -9; foreach (var bit in bits) foreach (var i in bit.Tri) { var p = mAt[i]; float a = P3.Dot(p, mU), b = P3.Dot(p, mV); if (a < a0) a0 = a; if (a > a1) a1 = a; if (b < b0) b0 = b; if (b > b1) b1 = b; } }

            // Too small to be pressed flat: it goes in as it is, until it stands out no more.
            static bool Stands(Box box, Bit bit) => bit.Size < (box.Folds ? Small : Rigid) && !bit.Pane;

            // Where a place goes, given by what one sees along the way it is pressed.
            P3 Goes(P3 s, float front, float to, Box box, Slab its, float under)
            {
                float a = s.X, b = s.Y; front = Math.Max(front, s.Z); var low = box.Folds ? box.Low : to - 0.05f; if (s.Z <= low) return new P3(a, b, s.Z);
                if (front <= to + 0.001f) { var on = Soft01((s.Z - low) / Math.Max(0.01f, front - low) * 1.4f - 0.2f); return new P3(a + its.ShoveA * on, b + its.ShoveB * on, s.Z); }
                var high = front - low; var k = Math.Max(0.05f, (to - low) / high); var t = (s.Z - low) / high; var z = low + Math.Min(t, 1) * high * k; var lie = box.Folds ? Soft01(t * 1.4f - 0.2f) : Soft01((s.Z - low) / 0.045f);
                var edge = box.Folds ? Soft01((0.97f - box.Soft.At(a, b)) / 0.22f) : 0;
                if (edge > 0)
                {
                    // The wall is longer than there is room for it now, so it folds out
                    float half = high / (box.Thick > 0.16f ? 3 : 2), folds = (0.35f + 1.1f * Buckles(a, b)) * Math.Min(0.06f, 0.95f * half * (float)Math.Sqrt(Math.Max(0, 1 - k * k))) * its.Folds * its.Out(t);
                    const float Near = 0.012f; float x = box.Soft.At(a - Near, b) - box.Soft.At(a + Near, b), y = box.Soft.At(a, b - Near) - box.Soft.At(a, b + Near), g = (float)Math.Sqrt(x * x + y * y); if (g > 1e-4f) { a += x / g * folds * edge; b += y / g * folds * edge; }
                }
                return new P3(a + its.ShoveA * lie, b + its.ShoveB * lie, z - under);
            }
            P3 Back(P3 s) => mU * s.X + mV * s.Y + mOutward * s.Z;
            void To(int i, P3 place) { mTo[i] = place; mMoved[i] = mPress; }

            void Goes(Box box, Bit bit)
            {
                foreach (var i in Points(bit.Tri)) { Know(box, bit.Slab, i); To(i, Back(Goes(new P3(mA[i], mB[i], mZ[i]), mFront[i], mRest[i], box, bit.Slab, 0))); }
            }

            // What is too small for that, by what belongs together: the lamp of a helmet is ten pieces that touch each other, and each on its own would come through the next one.
            List<List<Bit>> Together(Box box)
            {
                var all = new List<List<Bit>>(); var room = new List<(P3 Middle, P3 Half)>();
                foreach (var bit in box.Bits)
                {
                    if (!Stands(box, bit) || bit.Tri.Count == 0) continue; var half = Across(bit, out var middle) * 0.5f; var mine = new List<Bit> { bit }; if (!box.Folds) for (var n = all.Count - 1; n >= 0; n--)
                    {
                        P3 off = middle - room[n].Middle, both = half + room[n].Half; if (Math.Abs(off.X) > both.X || Math.Abs(off.Y) > both.Y || Math.Abs(off.Z) > both.Z) continue;
                        P3 a = middle - half, b = middle + half, c = room[n].Middle - room[n].Half, d = room[n].Middle + room[n].Half; a = new P3(Math.Min(a.X, c.X), Math.Min(a.Y, c.Y), Math.Min(a.Z, c.Z)); b = new P3(Math.Max(b.X, d.X), Math.Max(b.Y, d.Y), Math.Max(b.Z, d.Z)); if ((b - a).Length > 0.3f) continue; middle = (a + b) * 0.5f; half = (b - a) * 0.5f; mine.AddRange(all[n]); all.RemoveAt(n); room.RemoveAt(n);
                    }
                    all.Add(mine); room.Add((middle, half));
                }
                return all;
            }
            void Stand(Box box, List<Bit> some)
            {
                P3 least = new P3(9, 9, 9), most = new P3(-9, -9, -9); foreach (var one in some) { var half = Across(one, out var its) * 0.5f; P3 a = its - half, b = its + half; least = new P3(Math.Min(least.X, a.X), Math.Min(least.Y, a.Y), Math.Min(least.Z, a.Z)); most = new P3(Math.Max(most.X, b.X), Math.Max(most.Y, b.Y), Math.Max(most.Z, b.Z)); }
                var middle = (least + most) * 0.5f; var bit = some[0]; var all = Points(some.SelectMany(one => one.Tri).ToList()); var s = new P3(P3.Dot(middle, mU), P3.Dot(middle, mV), P3.Dot(middle, mOutward)); var by = Goes(s, box.Front.At(s.X, s.Y), Rests(box, bit.Slab, s.X, s.Y), box, bit.Slab, 0) - s; var top = float.MinValue; foreach (var i in all) top = Math.Max(top, P3.Dot(mAt[i], mOutward));
                if (top + by.Z > mLevel) by.Z = mLevel - top; if (by.Length < 1e-5f) return; var move = Back(by); foreach (var i in all) To(i, mAt[i] + move);
            }

            // What one sees between the slabs: the same front, deeper and dark. Behind the cracks that the other face made too, as those go right through, and one would look out on the other side.
            const float Hides = 0.012f, Wide = 0.065f;   // metres behind the front, at least, and on either side of a crack: as far as a wall folds out
            void Behind(Box box)
            {
                var cracks = new Field(box.A0, box.B0, box.A1, box.B1); var any = false; foreach (var bit in box.Bits) if (!bit.Pane) foreach (var i in Points(bit.Tri)) if (mCut[i] > 0) { cracks.Corner(Seen(i)); any = true; } if (!any) return; cracks = cracks.Wider(Wide);
                var under = new Dictionary<int, int>(); foreach (var bit in box.Bits) if (bit.Front) for (var t = 0; t < bit.Tri.Count; t += 3)
                {
                    var close = false; for (var k = 0; k < 3; k++) { var i = bit.Tri[t + k]; Know(box, bit.Slab, i); close |= cracks.At(mA[i], mB[i]) > Field.None; } for (var k = 0; k < 3 && close; k++) { var i = bit.Tri[t + k]; close = mZ[i] > mFront[i] - 0.09f && P3.Dot(mOut[i], mOutward) > 0.4f; } if (!close) continue;
                    for (var k = 0; k < 3; k++) { var i = bit.Tri[t + k]; if (!under.TryGetValue(i, out var n)) { under[i] = n = Laid(i, mPieces); var s = new P3(mA[i], mB[i], mZ[i]); var deep = Hides + mGives + box.Deepest(s.X, s.Y); var to = Goes(s, mFront[i], mLevel, box, sStill, deep); to.Z = Math.Min(Math.Min(to.Z, mLevel - deep), Goes(s, mFront[i], mRest[i], box, bit.Slab, 0).Z - Hides); mAt[n] = Back(to) - mOut[i].Across(mOutward) * 0.012f; } mTorn.Add(n); }
                }
                mPieces++;
            }

            // What lies on or behind the plates by its own points goes along with the point it was made from, when the next face presses the same plates: a bare edge that stayed was a wire in the air.
            readonly List<(int Its, int Of)> mLaid = new List<(int, int)>();
            int Laid(int i, int piece) { var n = Copy(i, piece); mUnder[n] = -1; mLaid.Add((n, i)); return n; }
            void Follow(int until) { for (var n = 0; n < until; n++) { var (its, of) = mLaid[n]; if (mMoved[of] == mPress) mAt[its] += mTo[of] - mAt[of]; } }

            // Each slab is shoved another way, and the next face moves the plates once more, so the dark behind one can still come to lie before its neighbour. Once every face has pressed, each triangle of the dark sinks until it lies behind all that is hard, as seen from the face that pressed there.
            // What is far below stays below: there one looks into a crack. What has folded over goes, as it would be seen from the other side, and so does what lies before a plate as seen from anywhere else: that has come out through a wall. Not behind glass, where one looks in from anywhere.
            readonly List<(P3 U, P3 V, P3 Outward, List<Box> Boxes, List<int> Tri, int First, int End)> mDarks = new List<(P3, P3, P3, List<Box>, List<int>, int, int)>();   // by the face that pressed there
            void Sinks()
            {
                foreach (var (u, v, outward, boxes, dark, first, end) in mDarks) if (end > first)
                {
                    var front = Front(outward, boxes).Least(); for (var pass = 0; pass < 8; pass++)
                    {
                        var sank = false; for (var t = first; t < end; t += 3)
                        {
                            var by = front.Over(Seen(dark[t]), Seen(dark[t + 1]), Seen(dark[t + 2]), Near) + Hides; if (by < Hides * 0.4f) continue; sank = true; for (var k = 0; k < 3; k++) mAt[dark[t + k]] -= outward * by;
                        }
                        if (!sank) break;
                    }
                    for (var t = first; t < end; t += 3) if (P3.Dot(Facing(dark, t), outward) <= 0) dark[t] = -1;
                    if (dark == mTorn) for (var n = 0; n < 27; n++)
                    {
                        int x = n % 3 - 1, y = n / 3 % 3 - 1, z = n / 9 - 1; if (Math.Abs(x) + Math.Abs(y) + Math.Abs(z) is 0 or 2 || (x == 0 && y == 0)) continue; var from = (u * x + v * y + outward * z).Unit; front = Front(from, boxes);
                        for (var t = first; t < end; t += 3) if (dark[t] >= 0 && P3.Dot(Facing(dark, t), from) > 0 && front.Over(Seen(dark[t]), Seen(dark[t + 1]), Seen(dark[t + 2]), Near) > 0.002f) dark[t] = -1;
                    }
                }
                foreach (var dark in new[] { mTorn, mHollow }) { var to = 0; for (var t = 0; t < dark.Count; t += 3) if (dark[t] >= 0) for (var k = 0; k < 3; k++) dark[to++] = dark[t + k]; dark.RemoveRange(to, dark.Count - to); }
            }
            P3 Facing(List<int> tri, int t) => P3.Cross(mAt[tri[t + 1]] - mAt[tri[t]], mAt[tri[t + 2]] - mAt[tri[t]]);
            // All that is hard, as seen from there
            const float Near = 0.06f;
            Field Front(P3 from, List<Box> boxes)
            {
                mOutward = from; mV = (Math.Abs(from.Y) > 0.8f ? P3.Ahead : P3.Up).Across(from).Unit; mU = P3.Cross(from, mV); Range(boxes.SelectMany(b => b.Bits), out var a0, out var a1, out var b0, out var b1); var front = new Field(a0, b0, a1, b1);
                foreach (var box in boxes) foreach (var bit in box.Bits) for (var t = 0; t < bit.Tri.Count; t += 3) if (P3.Dot(Facing(bit.Tri, t), from) > 0) front.Lay(Seen(bit.Tri[t]), Seen(bit.Tri[t + 1]), Seen(bit.Tri[t + 2])); return front;
            }

            // The cloth right under a plate goes along, or it would come through
            float Below(Box box, float a, float b) => mLevel - Math.Max(0.055f, box.Deepest(a, b) + mGives * 1.6f + 0.015f);
            void Covered(List<Box> boxes)
            {
                for (var p = 0; p < mTri.Length; p++)
                {
                    if (mTri[p] == null || (mSuit.Parts[p].Kind != SuitPart.Cloth && mSuit.Parts[p].Kind != SuitPart.Gloves)) continue;
                    foreach (var i in Points(mTri[p])) foreach (var box in boxes)
                    {
                        var s = Seen(i); if (s.X < box.A0 - 0.06f || s.X > box.A1 + 0.06f || s.Y < box.B0 - 0.06f || s.Y > box.B1 + 0.06f || s.Z < mLevel - 0.2f) continue; var front = box.Out.At(s.X, s.Y); if (front <= Field.None || s.Z > front + 0.004f) continue; var to = Below(box, s.X, s.Y); if (front <= to || s.Z <= to) continue;
                        To(i, mAt[i] + mOutward * (to - s.Z)); mChanged[p] = true; break;
                    }
                }
            }

            // What only lies on the trunk goes in where the plate under it does: straps bend, and a buckle goes as it is
            void Hangs(List<Box> boxes)
            {
                P3 On(P3 was)
                {
                    float a = P3.Dot(was, mU), b = P3.Dot(was, mV), z = P3.Dot(was, mOutward), from = z;
                    foreach (var box in boxes) { if (z > box.Low && box.Out.At(a, b) > z + 0.002f && box.Front.At(a, b) > mLevel) { var below = Below(box, a, b); if (z > below) return was + mOutward * (below - from); } }   // it lies behind the plate
                    var by = 0f; foreach (var box in boxes) if (from > box.Low) { var front = box.Front.At(a, b); if (front > mLevel) by = Math.Max(by, Soft01(box.Soft.At(a, b) * 1.6f - 0.3f) * Soft01((0.24f - front + from) / 0.1f) * Math.Min(front - mLevel + 0.01f, (from - box.Low) * 0.7f)); }   // far behind the front nothing pushes it
                    z -= by; foreach (var box in boxes) if (z > mLevel && box.Front.At(a, b) > mLevel) z = Mix(z, mLevel + Math.Min(0.012f, (z - mLevel) * 0.25f), Soft01(box.Soft.At(a, b) * 3)); return was + mOutward * (z - from);
                }
                for (var p = 0; p < mTri.Length; p++)
                {
                    if (mTri[p] == null || mSuit.Parts[p].Kind != SuitPart.Pads) continue; var pieces = new Dictionary<int, (P3 Least, P3 Most)>(); var all = Points(mTri[p]).Where(i => Bones.Limb(mBone[i * 4]) == 0).ToList();
                    foreach (var i in all) { var at = mAt[i]; pieces[mPiece[i]] = pieces.TryGetValue(mPiece[i], out var its) ? (new P3(Math.Min(its.Least.X, at.X), Math.Min(its.Least.Y, at.Y), Math.Min(its.Least.Z, at.Z)), new P3(Math.Max(its.Most.X, at.X), Math.Max(its.Most.Y, at.Y), Math.Max(its.Most.Z, at.Z))) : (at, at); }
                    var by = new Dictionary<int, P3>(); foreach (var one in pieces) if ((one.Value.Most - one.Value.Least).Length < Small) { var middle = (one.Value.Least + one.Value.Most) * 0.5f; by[one.Key] = On(middle) - middle; }
                    foreach (var i in all) { var to = by.TryGetValue(mPiece[i], out var off) ? mAt[i] + off : On(mAt[i]); if ((to - mAt[i]).Length < 1e-4f) continue; To(i, to); mChanged[p] = true; }
                }
            }

            // ---- New points

            int Copy(int i, int piece)
            {
                if (mCount == mAt.Length)
                {
                    void More<T>(ref T[] all, int each) => Array.Resize(ref all, mCount * 2 * each);
                    More(ref mAt, 1); More(ref mOut, 1); More(ref mSide, 4); More(ref mUv, 2); More(ref mWeight, 4); More(ref mBone, 4); More(ref mUnder, 1); More(ref mPiece, 1); More(ref mCut, 1); More(ref mMark, 1); More(ref mValue, 1); More(ref mKnown, 1); More(ref mA, 1); More(ref mB, 1); More(ref mZ, 1); More(ref mFront, 1); More(ref mRest, 1); More(ref mTo, 1); More(ref mMoved, 1); More(ref mFirst, 1); More(ref mFirstAt, 1);
                }
                var n = mCount++; mAt[n] = mAt[i]; mOut[n] = mOut[i]; for (var k = 0; k < 4; k++) { mSide[n * 4 + k] = mSide[i * 4 + k]; mBone[n * 4 + k] = mBone[i * 4 + k]; mWeight[n * 4 + k] = mWeight[i * 4 + k]; } mUv[n * 2] = mUv[i * 2]; mUv[n * 2 + 1] = mUv[i * 2 + 1];
                mPiece[n] = piece; mUnder[n] = mUnder[i]; mCut[n] = mCut[i]; return n;
            }

            readonly int[] mFour = new int[8]; readonly float[] mMuch = new float[8];
            int Between(int a, int b, float t)
            {
                if (a > b) { var c = a; a = b; b = c; t = 1 - t; }   // the same from both sides
                var n = Copy(a, mPiece[a]); mAt[n] = P3.Mix(mAt[a], mAt[b], t); mOut[n] = P3.Mix(mOut[a], mOut[b], t).Unit; if (mOut[n].Length < 0.5f) mOut[n] = mOut[a];
                for (var k = 0; k < 2; k++) mUv[n * 2 + k] = mUv[a * 2 + k] + (mUv[b * 2 + k] - mUv[a * 2 + k]) * t;
                var side = P3.Mix(new P3(mSide[a * 4], mSide[a * 4 + 1], mSide[a * 4 + 2]), new P3(mSide[b * 4], mSide[b * 4 + 1], mSide[b * 4 + 2]), t).Across(mOut[n]).Unit; if (side.Length > 0.5f) { mSide[n * 4] = side.X; mSide[n * 4 + 1] = side.Y; mSide[n * 4 + 2] = side.Z; }
                mUnder[n] = mUnder[a] == mUnder[b] ? mUnder[a] : -1; mCut[n] = mCut[a] > 0 && mCut[b] > 0 ? Math.Max(mCut[a], mCut[b]) : (byte)0; if (mBone[a * 4] == mBone[b * 4] && mWeight[a * 4] > 0.999f && mWeight[b * 4] > 0.999f) return n;
                // The four strongest of the two
                var many = 0; for (var from = 0; from < 2; from++) for (var k = 0; k < 4; k++) { int i = (from == 0 ? a : b) * 4 + k; var w = mWeight[i] * (from == 0 ? 1 - t : t); if (w <= 0) continue; var at = 0; while (at < many && mFour[at] != mBone[i]) at++; if (at == many) { mFour[many] = mBone[i]; mMuch[many++] = 0; } mMuch[at] += w; }
                var sum = 0f; for (var k = 0; k < 4; k++) { var best = -1; for (var i = 0; i < many; i++) if (mMuch[i] > 0 && (best < 0 || mMuch[i] > mMuch[best] || (mMuch[i] == mMuch[best] && mFour[i] < mFour[best]))) best = i; mBone[n * 4 + k] = best < 0 ? 0 : mFour[best]; mWeight[n * 4 + k] = best < 0 ? 0 : mMuch[best]; if (best >= 0) { sum += mMuch[best]; mMuch[best] = 0; } }
                for (var k = 0; k < 4; k++) mWeight[n * 4 + k] /= sum; return n;
            }

            // The middles of edges, by their two ends. A Dictionary of both in one long has nearly always the same few hashes in a mesh, and 20 s went into it.
            sealed class Edges
            {
                long[] mKeys = new long[4096]; int[] mIs = new int[4096]; int mMany;
                static long Key(int a, int b) => a < b ? ((long)a << 32 | (uint)b) + 1 : ((long)b << 32 | (uint)a) + 1;
                int At(long key) { var i = (int)(unchecked((ulong)key * 0x9E3779B97F4A7C15UL) >> 40) & (mKeys.Length - 1); while (mKeys[i] != 0 && mKeys[i] != key) i = (i + 1) & (mKeys.Length - 1); return i; }
                public bool Has(int a, int b, out int its) { var i = At(Key(a, b)); its = mIs[i]; return mKeys[i] != 0; }
                public void Put(int a, int b, int its)
                {
                    if (mMany * 2 > mKeys.Length) { var keys = mKeys; var was = mIs; mKeys = new long[keys.Length * 2]; mIs = new int[keys.Length * 2]; for (var n = 0; n < keys.Length; n++) if (keys[n] != 0) { var to = At(keys[n]); mKeys[to] = keys[n]; mIs[to] = was[n]; } }
                    var i = At(Key(a, b)); if (mKeys[i] == 0) mMany++; mKeys[i] = Key(a, b); mIs[i] = its;
                }
                public void Clear() { if (mMany > 0) Array.Clear(mKeys, 0, mKeys.Length); mMany = 0; }
            }
            readonly Edges mEdges = new Edges();

            // Divides triangles until no edge has to be divided any more. By its two ends alone, so both triangles at an edge do the same, and no crack opens.
            List<int> Finer(List<int> was, Func<int, int, bool> divide)
            {
                var done = new List<int>(was.Count * 2); const int No = -1;
                int Middle(int a, int b) { if (mEdges.Has(a, b, out var its)) return its; its = divide(a, b) ? Between(a, b, 0.5f) : No; mEdges.Put(a, b, its); return its; }
                for (var pass = 0; pass < 9 && was.Count > 0; pass++)
                {
                    mEdges.Clear(); var now = new List<int>();
                    for (var t = 0; t < was.Count; t += 3)
                    {
                        int a = was[t], b = was[t + 1], c = was[t + 2], ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                        for (var k = 0; k < 2 && ab < 0; k++) { int x = a, y = ab; a = b; b = c; c = x; ab = bc; bc = ca; ca = y; }   // so that a to b is one that is divided
                        if (ab < 0) { Put(done, a, b, c); continue; }
                        if (bc >= 0 && ca >= 0) { Put(now, a, ab, ca); Put(now, ab, b, bc); Put(now, ca, bc, c); Put(now, ab, bc, ca); }
                        else if (bc >= 0) { Put(now, ab, b, bc); Put(now, a, ab, bc); Put(now, a, bc, c); }
                        else if (ca >= 0) { Put(now, a, ab, ca); Put(now, ab, b, c); Put(now, ab, c, ca); }
                        else { Put(now, a, ab, c); Put(now, ab, b, c); }
                    }
                    was = now;
                }
                done.AddRange(was); return done;
            }
            static void Put(List<int> into, int a, int b, int c) { into.Add(a); into.Add(b); into.Add(c); }

            // Parts the triangles along the line where the number of their corners (mValue) goes through 0: what is over it goes.
            void Part(List<int> was, List<int> stays, List<int> goes)
            {
                mEdges.Clear(); int On(int a, int b) { if (mEdges.Has(a, b, out var m)) return m; m = Between(a, b, mValue[a] / (mValue[a] - mValue[b])); if (mKind > 0) mCut[m] = mKind; mEdges.Put(a, b, m); return m; }
                for (var t = 0; t < was.Count; t += 3)
                {
                    int a = was[t], b = was[t + 1], c = was[t + 2]; bool x = mValue[a] > 0, y = mValue[b] > 0, z = mValue[c] > 0; if (x == y && y == z) { Put(x ? goes : stays, a, b, c); continue; }
                    while (x == y || x == z) { int s = a; a = b; b = c; c = s; var f = x; x = y; y = z; z = f; }   // a alone on its side
                    int ab = On(a, b), ac = On(a, c); Put(x ? goes : stays, a, ab, ac); var others = x ? stays : goes; Put(others, ab, b, c); Put(others, ab, c, ac);
                }
            }

            // An edge right through the triangles of a piece, where the number of its points goes through 0
            void Crease(Bit bit, Func<int, float> height)
            {
                bool over = false, under = false; foreach (var i in Points(bit.Tri)) { var h = height(i); mValue[i] = h; if (h > 0) over = true; else under = true; } if (!over || !under) return;
                var all = new List<int>(bit.Tri.Count + 600); mKind = 0; Part(bit.Tri, all, all); mKind = 1; bit.Tri = all;
            }

            // One hard piece becomes two. Returns the new one, or null when the line goes past it.
            Bit Split(Bit bit, Func<int, float> line, float fine)
            {
                float low = 0, high = 0; foreach (var i in Points(bit.Tri)) { var f = mValue[i] = line(i); low = Math.Min(low, f); high = Math.Max(high, f); } if (low > -0.015f || high < 0.015f) return null;
                float Its(int i, int until) { if (i >= until) mValue[i] = line(i); return mValue[i]; } var were = mCount; var known = mCount;
                bit.Tri = Finer(bit.Tri, (a, b) => { if ((mAt[a] - mAt[b]).Length < fine) return false; float x = Its(a, were), y = Its(b, were); return x * y <= 0 || Math.Min(Math.Abs(x), Math.Abs(y)) < 0.02f; }); for (var i = known; i < mCount; i++) mValue[i] = line(i);
                var fresh = new Bit { Part = bit.Part, Is = mPieces++, Size = bit.Size, Slab = bit.Slab, Shell = bit.Shell, Pane = bit.Pane, Front = bit.Front }; var stays = new List<int>(bit.Tri.Count); var goes = new List<int>(bit.Tri.Count); Part(bit.Tri, stays, goes);
                // The points on the line are in both now
                var other = new Dictionary<int, int>(); foreach (var i in Points(stays)) { } var mark = mStamp; for (var t = 0; t < goes.Count; t++) { var i = goes[t]; if (mMark[i] == mark) { if (!other.TryGetValue(i, out var n)) other[i] = n = Copy(i, fresh.Is); goes[t] = n; } else mPiece[i] = fresh.Is; }
                bit.Tri = stays; fresh.Tri = goes; return fresh;
            }

            // The cloth under a plate isn't drawn, until somebody can look between its pieces.
            void Bare(int piece) { for (var i = 0; i < mCount; i++) if (mUnder[i] == piece) { mUnder[i] = -1; mBared = true; } }
            bool mBared;

            // ---- Where something broke

            // The edges along the breaks, by the place of their triangle: the numbers of the points change once the points have moved.
            void Open(Bit bit, List<(List<int>, int)> open)
            {
                var all = new HashSet<(int, int)>(); var tri = bit.Tri;
                for (var pass = 0; pass < 2; pass++) for (var t = 0; t < tri.Count; t++) { int a = tri[t], b = tri[t % 3 == 2 ? t - 2 : t + 1]; if (mCut[a] == 0 || mCut[b] == 0) continue; if (pass == 0) all.Add((a, b)); else if (!all.Contains((b, a))) open.Add((tri, t)); }
            }

            // The side of what broke, and a strip along it where the paint has chipped off: as wide at a corner as the two that meet there say together, or it would be all spikes.
            void Sides(List<(List<int> Tri, int At)> open, List<int> side, float wide, float more)
            {
                long Key(int i) { var p = mAt[i]; return (((long)Math.Round(p.X * 5000) + 50000) * 100000L * 100000L + ((long)Math.Round(p.Y * 5000) + 50000) * 100000L + (long)Math.Round(p.Z * 5000) + 50000) * 4096L + mPiece[i]; }   // by piece: the two sides of a crack may lie at the same place
                var into = new Dictionary<long, (P3 Away, P3 Out)>();
                P3 Faces(int a, int b) => P3.Cross(mAt[b] - mAt[a], mOut[a] + mOut[b]).Unit; var rim = new List<(int A, int B)>(); foreach (var (tri, t) in open) rim.Add((tri[t], tri[t % 3 == 2 ? t - 2 : t + 1]));
                foreach (var (a, b) in rim) { var f = Faces(a, b); foreach (var i in new[] { a, b }) { into.TryGetValue(Key(i), out var sum); into[Key(i)] = (sum.Away + f, sum.Out + mOut[i]); } }
                foreach (var (a, b) in rim)
                {
                    var faces = Faces(a, b); if (faces.Length < 0.5f) continue; int from = Laid(a, mPiece[a]), to = Laid(b, mPiece[b]), low = Laid(a, mPiece[a]), high = Laid(b, mPiece[b]); P3 outA = into[Key(a)].Out.Unit, outB = into[Key(b)].Out.Unit; mAt[low] = mAt[a] - outA * Edge; mAt[high] = mAt[b] - outB * Edge; foreach (var i in new[] { from, to, low, high }) mOut[i] = faces; Put(side, to, from, low); Put(side, to, low, high);
                    P3 Off(int i) { var p = mAt[i]; return into[Key(i)].Away.Unit * Math.Max(0.0008f, wide + more * Jags(p.X + p.Y * 0.8f + p.Z * 1.2f, 0.057f, 0.3f)); }
                    int near = Laid(a, mPiece[a]), next = Laid(b, mPiece[b]), off = Laid(a, mPiece[a]), last = Laid(b, mPiece[b]); mAt[near] += outA * Over; mAt[next] += outB * Over; mAt[off] += outA * Over - Off(a); mAt[last] += outB * Over - Off(b); Put(side, near, next, off); Put(side, next, last, off);
                }
            }

            // ---- To their new places

            struct Face { public P3 Sum; public int Is, Next; }   // one way that the surface goes on at a point
            int[] mFirst, mFirstAt; readonly List<Face> mFaces = new List<Face>();

            // Turns the way that points face as each triangle has turned. Where two triangles face more apart than before, there is an edge now, and each gets its own point.
            void Move(List<List<int>> all)
            {
                mFaces.Clear(); P3 New(int i) => mMoved[i] == mPress ? mTo[i] : mAt[i];
                foreach (var tri in all) for (var t = 0; t < tri.Count; t += 3)
                {
                    int a = tri[t], b = tri[t + 1], c = tri[t + 2]; if (mMoved[a] != mPress && mMoved[b] != mPress && mMoved[c] != mPress) continue; P3 p = New(a), was = P3.Cross(mAt[b] - mAt[a], mAt[c] - mAt[a]), now = P3.Cross(New(b) - p, New(c) - p); var by = was.Length > 1e-10f && now.Length > 1e-10f ? Q4.Between(was.Unit, now.Unit) : Q4.None; var much = Math.Max(1e-8f, now.Length);
                    for (var k = 0; k < 3; k++)
                    {
                        var i = tri[t + k]; var way = (by * mOut[i]).Unit; if (mFirstAt[i] != mPress) { mFirstAt[i] = mPress; mFirst[i] = -1; } var its = mFirst[i]; while (its >= 0 && P3.Dot(mFaces[its].Sum.Unit, way) <= 0.94f) its = mFaces[its].Next;
                        if (its >= 0) { var face = mFaces[its]; face.Sum += way * much; mFaces[its] = face; tri[t + k] = face.Is; continue; }
                        var n = i; if (mFirst[i] >= 0) { n = Copy(i, mPiece[i]); if (mMoved[i] == mPress) To(n, mTo[i]); } mFaces.Add(new Face { Sum = way * much, Is = n, Next = mFirst[i] }); mFirst[i] = mFaces.Count - 1; tri[t + k] = n;
                    }
                }
                foreach (var face in mFaces)
                {
                    var i = face.Is; var o = mOut[i] = face.Sum.Unit; if (mMoved[i] == mPress) mAt[i] = mTo[i];
                    var side = new P3(mSide[i * 4], mSide[i * 4 + 1], mSide[i * 4 + 2]).Across(o).Unit; if (side.Length > 0.5f) { mSide[i * 4] = side.X; mSide[i * 4 + 1] = side.Y; mSide[i * 4 + 2] = side.Z; }
                }
            }

            public Wounded Done()
            {
                Sinks();
                var n = mCount; var skin = new Skin(n); Array.Copy(mBone, skin.Bone, n * 4); Array.Copy(mWeight, skin.Weight, n * 4); var tri = new List<int>(mSuit.Tri.Length * 3 / 2); var parts = new List<ShapePart>();
                for (var p = 0; p < mTri.Length; p++)
                {
                    var from = tri.Count; if (mTri[p] != null) tri.AddRange(mTri[p]); else foreach (var box in mBoxes.Values) foreach (var bit in box.Bits) if (bit.Part == p) tri.AddRange(bit.Tri);
                    if (mBared && !mChanged[p] && mTri[p].Any(i => mSuit.Under[i] != mUnder[i])) mChanged[p] = true; parts.Add(mSuit.Parts[p].At(from, tri.Count - from)); if (mChanged[p]) parts[p].Plane = null;
                }
                foreach (var (all, material) in new[] { (mTorn, ShapePart.Torn), (mEdge, ShapePart.Edge), (mPale, ShapePart.Crease), (mHollow, ShapePart.Hollow) }) if (all.Count > 0) { parts.Add(new ShapePart { Name = "broken", Kind = SuitPart.Broken, Material = material, First = tri.Count, Count = all.Count }); tri.AddRange(all); }
                T[] Of<T>(T[] from, int each) { var all = new T[n * each]; Array.Copy(from, all, n * each); return all; }
                return new Wounded { Same = mChanged.Select(c => !c).ToArray(), Shape = new BodyShape { At = Of(mAt, 1), Out = Of(mOut, 1), Side = Of(mSide, 4), Uv = Of(mUv, 2), Skin = skin, Tri = tri.ToArray(), Parts = parts.ToArray(), Piece = Of(mPiece, 1), Under = Of(mUnder, 1), Pieces = mPieces, Lump = mSuit.Lump } };
            }

            // How far out the hard things reach over a plane, in squares of 6 mm.
            sealed class Field
            {
                public const float Step = 0.006f, None = -9; readonly int mW, mH; readonly float mA, mB; public readonly float[] Is;
                public Field(float a, float b, float a1, float b1) { mA = a - 0.06f; mB = b - 0.06f; mW = (int)((a1 - a + 0.12f) / Step) + 2; mH = (int)((b1 - b + 0.12f) / Step) + 2; Is = new float[mW * mH]; for (var i = 0; i < Is.Length; i++) Is[i] = None; }
                Field(Field like) { mA = like.mA; mB = like.mB; mW = like.mW; mH = like.mH; Is = new float[mW * mH]; }

                public void Lay(P3 p, P3 q, P3 r)   // X, Y: across. Z: how far out
                {
                    int x0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.X, Math.Min(q.X, r.X)) - mA) / Step)), x1 = Math.Min(mW - 1, (int)((Math.Max(p.X, Math.Max(q.X, r.X)) - mA) / Step)), y0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.Y, Math.Min(q.Y, r.Y)) - mB) / Step)), y1 = Math.Min(mH - 1, (int)((Math.Max(p.Y, Math.Max(q.Y, r.Y)) - mB) / Step));
                    var area = (q.X - p.X) * (r.Y - p.Y) - (r.X - p.X) * (q.Y - p.Y); if (Math.Abs(area) > 1e-9f)
                        for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++) { float X = mA + x * Step, Y = mB + y * Step, u = ((q.X - X) * (r.Y - Y) - (r.X - X) * (q.Y - Y)) / area, v = ((r.X - X) * (p.Y - Y) - (p.X - X) * (r.Y - Y)) / area, w = 1 - u - v; if (u >= -0.01f && v >= -0.01f && w >= -0.01f) Put(x, y, u * p.Z + v * q.Z + w * r.Z); }
                    Corner(p); Corner(q); Corner(r);
                }
                public void Corner(P3 p) => Put((int)Math.Round((p.X - mA) / Step), (int)Math.Round((p.Y - mB) / Step), p.Z);
                void Put(int x, int y, float z) { if (x < 0 || y < 0 || x >= mW || y >= mH) return; var i = y * mW + x; if (z > Is[i]) Is[i] = z; }

                // How far this triangle lies over what there is, where it lies less than so far over it: below 0 when it lies under it everywhere.
                public float Over(P3 p, P3 q, P3 r, float near)
                {
                    var most = -9f; void Look(int x, int y, float z) { if (x < 0 || y < 0 || x >= mW || y >= mH) return; var its = Is[y * mW + x]; if (its > None && z - its < near) most = Math.Max(most, z - its); }
                    int x0 = (int)Math.Ceiling((Math.Min(p.X, Math.Min(q.X, r.X)) - mA) / Step), x1 = (int)((Math.Max(p.X, Math.Max(q.X, r.X)) - mA) / Step), y0 = (int)Math.Ceiling((Math.Min(p.Y, Math.Min(q.Y, r.Y)) - mB) / Step), y1 = (int)((Math.Max(p.Y, Math.Max(q.Y, r.Y)) - mB) / Step);
                    var area = (q.X - p.X) * (r.Y - p.Y) - (r.X - p.X) * (q.Y - p.Y); if (Math.Abs(area) > 1e-9f)
                        for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++) { float X = mA + x * Step, Y = mB + y * Step, u = ((q.X - X) * (r.Y - Y) - (r.X - X) * (q.Y - Y)) / area, v = ((r.X - X) * (p.Y - Y) - (p.X - X) * (r.Y - Y)) / area, w = 1 - u - v; if (u >= 0 && v >= 0 && w >= 0) Look(x, y, u * p.Z + v * q.Z + w * r.Z); }
                    foreach (var one in new[] { p, q, r }) Look((int)Math.Round((one.X - mA) / Step), (int)Math.Round((one.Y - mB) / Step), one.Z); return most;
                }

                // The furthest within a square of so many metres around: first along one way, then along the other.
                public Field Wider(float by)
                {
                    var n = (int)Math.Round(by / Step); Field one = new Field(this), two = new Field(this);
                    for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { var most = None; for (var k = Math.Max(0, x - n); k <= Math.Min(mW - 1, x + n); k++) { var z = Is[y * mW + k]; if (z > most) most = z; } one.Is[y * mW + x] = most; }
                    for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { var most = None; for (var k = Math.Max(0, y - n); k <= Math.Min(mH - 1, y + n); k++) { var z = one.Is[k * mW + x]; if (z > most) most = z; } two.Is[y * mW + x] = most; }
                    return two;
                }

                // The lowest of each square and those around it, of what there is: within one of them a wall drops by centimetres.
                public Field Least()
                {
                    var made = new Field(this); for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { var least = 9f; if (Is[y * mW + x] > None) for (var j = Math.Max(0, y - 1); j <= Math.Min(mH - 1, y + 1); j++) for (var i = Math.Max(0, x - 1); i <= Math.Min(mW - 1, x + 1); i++) if (Is[j * mW + i] > None) least = Math.Min(least, Is[j * mW + i]); made.Is[y * mW + x] = least < 9 ? least : None; }
                    return made;
                }

                // The mean around each square, of what there is.
                public Field Even(float by)
                {
                    var n = (int)Math.Round(by / Step); var made = new Field(this); for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { if (Is[y * mW + x] <= None) { made.Is[y * mW + x] = None; continue; } var sum = 0f; var all = 0; for (var j = Math.Max(0, y - n); j <= Math.Min(mH - 1, y + n); j++) for (var i = Math.Max(0, x - n); i <= Math.Min(mW - 1, x + n); i++) if (Is[j * mW + i] > None) { sum += Is[j * mW + i]; all++; } made.Is[y * mW + x] = sum / all; }
                    return made;
                }

                // 1 where there is something, 0 where not, and soft in between.
                public Field Soft(float by)
                {
                    var n = (int)Math.Round(by / Step); Field one = new Field(this), two = new Field(this); for (var i = 0; i < Is.Length; i++) two.Is[i] = Is[i] > None ? 1 : 0;
                    for (var pass = 0; pass < 2; pass++)
                    {
                        for (var y = 0; y < mH; y++) { var sum = 0f; for (var x = -n; x < mW; x++) { if (x + n < mW) sum += two.Is[y * mW + x + n]; if (x - n - 1 >= 0) sum -= two.Is[y * mW + x - n - 1]; if (x >= 0) one.Is[y * mW + x] = sum / (2 * n + 1); } }
                        for (var x = 0; x < mW; x++) { var sum = 0f; for (var y = -n; y < mH; y++) { if (y + n < mH) sum += one.Is[(y + n) * mW + x]; if (y - n - 1 >= 0) sum -= one.Is[(y - n - 1) * mW + x]; if (y >= 0) two.Is[y * mW + x] = sum / (2 * n + 1); } }
                    }
                    return two;
                }

                public float At(float a, float b)
                {
                    float x = (a - mA) / Step, y = (b - mB) / Step; int i = (int)Math.Floor(x), j = (int)Math.Floor(y); if (i < 0 || j < 0 || i >= mW - 1 || j >= mH - 1) return None; x -= i; y -= j;
                    float p = Is[j * mW + i], q = Is[j * mW + i + 1], r = Is[(j + 1) * mW + i], s = Is[(j + 1) * mW + i + 1]; if (Math.Min(Math.Min(p, q), Math.Min(r, s)) <= None) return Math.Max(Math.Max(p, q), Math.Max(r, s));
                    return (p * (1 - x) + q * x) * (1 - y) + (r * (1 - x) + s * x) * y;
                }
            }
        }
    }
}
