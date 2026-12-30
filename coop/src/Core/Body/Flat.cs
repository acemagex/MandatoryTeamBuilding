// What is hard on a suit after two big flat things have met on it. Each of the two is a face that is far larger than the suit, so everything hard that stands out on that side ends in one common level. The front
// of a box keeps its size and goes in as a whole, a bit crooked. So its side walls are too long now, and fold outwards along a crease. The front breaks into a few slabs that reach from edge to edge and lie as
// steps. There is no middle to any of it. The cloth and the body keep their size (the owner, 2026-12-28 to 30).
// No Unity, any thread.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // Where one of the two faces has stopped: a place on it, the way it faces the body from, and how far it went into what stood out furthest.
    public struct Stopped { public P3 On, Out; public float In; public string First; }

    public static partial class Crush
    {
        // out_: from the body to one of the two things; the other one comes from the opposite side. might: 0 to 1.
        public static Wounded Between(BodyShape suit, P3 out_, float might, int seed, List<Stopped> stopped = null, bool both = true)
        {
            var work = new Work(suit); var pane = VisorGlass.Pane(suit); var did = false; var dice = new Random(seed);
            foreach (var side in both ? new[] { out_.Unit, out_.Unit * -1 } : new[] { out_.Unit }) if (work.Press(side, might, dice, pane, out var at)) { did = true; stopped?.Add(at); }
            return did ? work.Done() : null;
        }

        static float Mix(float low, float high, float t) => low + (high - low) * t;
        static float Soft01(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

        sealed partial class Work
        {
            // How far out the hard things reach over a plane, in squares of 6 mm.
            sealed class Field
            {
                public const float Step = 0.006f, None = -9; readonly int mW, mH; readonly float mA, mB; public readonly float[] Is;
                public Field(float a, float b, float a1, float b1) { mA = a - 0.06f; mB = b - 0.06f; mW = (int)((a1 - a + 0.12f) / Step) + 2; mH = (int)((b1 - b + 0.12f) / Step) + 2; Is = Enumerable.Repeat(None, mW * mH).ToArray(); }
                Field(Field like) { mA = like.mA; mB = like.mB; mW = like.mW; mH = like.mH; Is = new float[mW * mH]; }

                public void Lay(P3 p, P3 q, P3 r)   // X, Y: across. Z: how far out
                {
                    int x0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.X, Math.Min(q.X, r.X)) - mA) / Step)), x1 = Math.Min(mW - 1, (int)((Math.Max(p.X, Math.Max(q.X, r.X)) - mA) / Step)), y0 = Math.Max(0, (int)Math.Ceiling((Math.Min(p.Y, Math.Min(q.Y, r.Y)) - mB) / Step)), y1 = Math.Min(mH - 1, (int)((Math.Max(p.Y, Math.Max(q.Y, r.Y)) - mB) / Step));
                    var area = (q.X - p.X) * (r.Y - p.Y) - (r.X - p.X) * (q.Y - p.Y); if (Math.Abs(area) > 1e-9f)
                        for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++) { float X = mA + x * Step, Y = mB + y * Step, u = ((q.X - X) * (r.Y - Y) - (r.X - X) * (q.Y - Y)) / area, v = ((r.X - X) * (p.Y - Y) - (p.X - X) * (r.Y - Y)) / area, w = 1 - u - v; if (u >= -0.01f && v >= -0.01f && w >= -0.01f) Put(x, y, u * p.Z + v * q.Z + w * r.Z); }
                    foreach (var one in new[] { p, q, r }) Put((int)Math.Round((one.X - mA) / Step), (int)Math.Round((one.Y - mB) / Step), one.Z);
                }
                void Put(int x, int y, float z) { if (x < 0 || y < 0 || x >= mW || y >= mH) return; var i = y * mW + x; if (z > Is[i]) Is[i] = z; }

                // The furthest within a square of so many metres around: first along one way, then along the other.
                public Field Wider(float by)
                {
                    var n = (int)Math.Round(by / Step); Field one = new Field(this), two = new Field(this);
                    for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { var most = None; for (var k = Math.Max(0, x - n); k <= Math.Min(mW - 1, x + n); k++) most = Math.Max(most, Is[y * mW + k]); one.Is[y * mW + x] = most; }
                    for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { var most = None; for (var k = Math.Max(0, y - n); k <= Math.Min(mH - 1, y + n); k++) most = Math.Max(most, one.Is[k * mW + x]); two.Is[y * mW + x] = most; }
                    return two;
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
                    var n = (int)Math.Round(by / Step); Field was = new Field(this), one = new Field(this), two = new Field(this); for (var i = 0; i < Is.Length; i++) was.Is[i] = Is[i] > None ? 1 : 0;
                    for (var pass = 0; pass < 2; pass++)
                    {
                        for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { var sum = 0f; for (var k = x - n; k <= x + n; k++) if (k >= 0 && k < mW) sum += was.Is[y * mW + k]; one.Is[y * mW + x] = sum / (2 * n + 1); }
                        for (var y = 0; y < mH; y++) for (var x = 0; x < mW; x++) { var sum = 0f; for (var k = y - n; k <= y + n; k++) if (k >= 0 && k < mH) sum += one.Is[k * mW + x]; two.Is[y * mW + x] = sum / (2 * n + 1); } Array.Copy(two.Is, was.Is, was.Is.Length);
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

            // Things that go in together: the chest plate, the pack, the helmet, and the pads of each limb.
            static bool Tall(Box box) => box.Thick > 0.16f;
            sealed class Box
            {
                public SuitPart Kind; public int Limb; public float Low = 9, High = -9, A0 = 9, A1 = -9, B0 = 9, B1 = -9; public Field Out, Front, Soft; public bool Deep; public readonly HashSet<int> Shell = new HashSet<int>(); public readonly HashSet<int> Pieces = new HashSet<int>(); public readonly List<Slab> Slabs = new List<Slab>();
                public float Thick => High - Low;
            }

            // A part of a front that stays in one piece: how much deeper it lies, how it is tipped and shoved, how far the wall below it folds out, and at which height.
            sealed class Slab
            {
                public float A0, A1, B0, B1, Step, Least, Flat, TipA, TipB, ShoveA, ShoveB, A, B, Folds = 1; public float[] Creases = { 0.5f };
                public readonly List<(float A, float B, float At, float Slope)> Bends = new List<(float, float, float, float)>();   // straight ridges from edge to edge: which way is across one, where it is, and how steep both its sides go down
                public float Bend(int which, float a, float b) => (a - A) * Bends[which].A + (b - B) * Bends[which].B - Bends[which].At;
                public bool Near(float a, float b) => a > A0 - 0.03f && a < A1 + 0.03f && b > B0 - 0.03f && b < B1 + 0.03f;
                public List<Func<float, float, float>> Lines = new List<Func<float, float, float>>();   // the breaks around it: how far away each is
                public float Down(float a, float b) { var down = Step + Math.Max(0, Free(a, b) - Flat); foreach (var line in Lines) down = Math.Min(down, 0.015f + 0.6f * Math.Abs(line(a, b))); return down; }   // what would stand out over the face is pressed off
                public float Free(float a, float b) { var down = -Least + TipA * (a - A) + TipB * (b - B); for (var i = 0; i < Bends.Count; i++) down += Bends[i].Slope * Math.Abs(Bend(i, a, b)); return down; }
                // How far out a wall is at this height of it, 0 to 1: in and out along the creases
                public float Out(float t)
                {
                    float from = 0, was = 0; for (var i = 0; i <= Creases.Length; i++) { float to = i < Creases.Length ? Creases[i] : 1, now = i < Creases.Length ? i == 0 ? 1 : i == 1 ? 0.3f : 0.6f : 0; if (t <= to) return was + (now - was) * (t - from) / (to - from); from = to; was = now; } return 0;
                }
            }

            public bool Press(P3 outward, float might, Random dice, int pane, out Stopped at)
            {
                mMay.Clear(); mMay.AddRange(new bool[mAt.Count]); at = default; var up = Math.Abs(outward.Y) > 0.8f ? P3.Ahead : P3.Up; var v = up.Across(outward).Unit; var u = P3.Cross(outward, v); P3 Seen(P3 p) => new P3(P3.Dot(p, u), P3.Dot(p, v), P3.Dot(p, outward));

                // What there is, and how far out it reaches
                var sizes = new P3[mPieces]; { var least = Enumerable.Repeat(new P3(9, 9, 9), mPieces).ToArray(); var most = Enumerable.Repeat(new P3(-9, -9, -9), mPieces).ToArray(); for (var i = 0; i < mAt.Count; i++) { var q = Piece[i]; var p = mAt[i]; least[q] = new P3(Math.Min(least[q].X, p.X), Math.Min(least[q].Y, p.Y), Math.Min(least[q].Z, p.Z)); most[q] = new P3(Math.Max(most[q].X, p.X), Math.Max(most[q].Y, p.Y), Math.Max(most[q].Z, p.Z)); } for (var q = 0; q < mPieces; q++) sizes[q] = most[q] - least[q]; }
                var boxes = new Dictionary<int, Box>(); var of = new int[mPieces]; for (var q = 0; q < of.Length; q++) of[q] = -1;
                for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) foreach (var i in mTri[p])
                {
                    var kind = mSuit.Parts[p].Kind; var limb = Bones.Limb(mBone[i * 4]); if (of[Piece[i]] < 0) of[Piece[i]] = kind == SuitPart.Pads ? 100 + limb : (int)kind; var key = of[Piece[i]];
                    if (!boxes.TryGetValue(key, out var box)) boxes[key] = box = new Box { Kind = kind, Limb = limb, Deep = kind != SuitPart.Pads }; box.Pieces.Add(Piece[i]); if (sizes[Piece[i]].Length < Large) continue;
                    var s = Seen(mAt[i]); box.Low = Math.Min(box.Low, s.Z); box.High = Math.Max(box.High, s.Z); box.A0 = Math.Min(box.A0, s.X); box.A1 = Math.Max(box.A1, s.X); box.B0 = Math.Min(box.B0, s.Y); box.B1 = Math.Max(box.B1, s.Y);
                }
                foreach (var key in boxes.Keys.Where(k => boxes[k].High < boxes[k].Low).ToArray()) boxes.Remove(key); if (boxes.TryGetValue((int)SuitPart.Plate, out var chest)) chest.Low = Math.Max(chest.Low, chest.High - 0.12f); if (boxes.Values.All(b => !b.Deep)) return false;

                // Where the face stops: it takes so much of the box that it meets first
                var first = boxes.Values.Where(b => b.Deep).OrderByDescending(b => b.High).First(); if (first.Kind == SuitPart.Helmet && boxes.Values.FirstOrDefault(b => b.Kind == SuitPart.Plate) is Box plate && plate.High > first.High - 0.06f) first = plate;
                var share = first.Kind == SuitPart.Plate ? Mix(0.3f, 0.55f, might) : first.Kind == SuitPart.Pack ? Mix(0.22f, 0.4f, might) : Mix(0.16f, 0.3f, might); var deep = first.Thick * share; var level = first.High - deep; at = new Stopped { Out = outward, In = deep, First = first.Kind.ToString() };
                float midA = (first.A0 + first.A1) / 2, midB = (first.B0 + first.B1) / 2, askew = (float)dice.NextDouble() * 6.283f, tip = (float)Math.Tan(Any(dice, 1.5f, 3) / Q4.Degrees), tipA = tip * (float)Math.Cos(askew), tipB = tip * (float)Math.Sin(askew);
                float Level(float a, float b) => level + Math.Max(-0.03f, Math.Min(0.03f, tipA * (a - midA) + tipB * (b - midB))); at.On = u * midA + v * midB + outward * level; at.Out = (outward - u * tipA - v * tipB).Unit;

                foreach (var box in boxes.Values)
                {
                    if (box.High < level - 0.03f || (!box.Deep && box.Limb == 0)) { box.Front = null; continue; }
                    box.Out = new Field(box.A0, box.B0, box.A1, box.B1); for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) for (var t = 0; t < mTri[p].Count; t += 3) { var i = mTri[p][t]; if (!box.Pieces.Contains(Piece[i]) || sizes[Piece[i]].Length < Large) continue; P3 one = Seen(mAt[i]), two = Seen(mAt[mTri[p][t + 1]]), three = Seen(mAt[mTri[p][t + 2]]); if (!box.Deep || Math.Max(one.Z, Math.Max(two.Z, three.Z)) > box.Low + 0.2f * box.Thick) box.Out.Lay(one, two, three); }
                    box.Front = box.Out.Wider(box.Kind == SuitPart.Plate || box.Kind == SuitPart.Pack ? 0.036f : 0.006f); if (box.Kind == SuitPart.Helmet) box.Front = box.Front.Even(0.012f); box.Soft = box.Out.Soft(0.045f); 
                }

                // Lines from edge to edge, and each further one only through one of the slabs, so that no three meet at a place that looks like a middle
                var slab = new Dictionary<int, Slab>(); var broke = new List<int>(); var lines = new List<(Box Box, Func<P3, float> Line, float Size)>();
                foreach (var box in boxes.Values.Where(b => b.Front != null && b.Deep).ToArray())
                {
                    var whole = new Slab(); foreach (var q in box.Pieces) { slab[q] = whole; var size = Seen(sizes[q]); if (Math.Abs(size.X) > 0.2f && Math.Abs(size.Y) > 0.2f) box.Shell.Add(q); } box.Slabs.Add(whole); whole.A = (box.A0 + box.A1) / 2; whole.B = (box.B0 + box.B1) / 2; if (box.Kind == SuitPart.Helmet && box != first) continue;
                    var many = 1 + (int)(box.Kind == SuitPart.Plate ? might * 1.2f : might * 1.6f + 0.5f); var wide = box.A1 - box.A0; var high = box.B1 - box.B0;
                    for (var n = 0; n < many; n++)
                    {
                        var from = box.Slabs.OrderByDescending(s => Extent(s, box, slab, Seen)).First(); Range(from, box, slab, sizes, Seen, out var a0, out var a1, out var b0, out var b1); var flat = (b1 - b0) * (n == 0 ? 1.15f : 1) >= a1 - a0;   // across its longer side
                        float A = Mix(a0, a1, Any(dice, 0.36f, 0.64f)), B = Mix(b0, b1, Any(dice, 0.34f, 0.66f)), slant = Any(dice, 8, 24) * (dice.Next(2) * 2 - 1) / Q4.Degrees, nx = flat ? (float)Math.Sin(slant) : (float)Math.Cos(slant), ny = flat ? (float)Math.Cos(slant) : (float)Math.Sin(slant); var ragged = Ragged(dice);
                        Func<float, float, float> far_ = (a, b) => { float across = (a - A) * nx + (b - B) * ny, along = (b - B) * nx - (a - A) * ny; return across + ragged(along); }; Func<P3, float> line = p => { var s = Seen(p); return far_(s.X, s.Y); };
                        var fresh = new Slab(); var did = false; foreach (var q in box.Pieces.Where(q => slab[q] == from).ToArray())
                        {
                            if (q == pane) continue; var its = -1; if (q >= sizes.Length || sizes[q].Length > Small) its = Split(q, line); if (its >= 0) { did = true; box.Pieces.Add(its); slab[its] = fresh; if (box.Shell.Contains(q)) box.Shell.Add(its); if (!broke.Contains(q)) broke.Add(q); broke.Add(its); continue; }
                            var sum = new P3(); var all = 0; for (var i = 0; i < mAt.Count; i++) if (Piece[i] == q) { sum += mAt[i]; all++; } if (all > 0 && line(sum * (1f / all)) > 0) slab[q] = fresh;
                        }
                        if (did) { from.Lines.Add(far_); fresh.Lines = from.Lines.ToList(); box.Slabs.Add(fresh); lines.Add((box, line, 0)); }
                    }
                    // How each lies now: the one is a step deeper than its neighbour, and shoved a little under or over it
                    var steps = Enumerable.Range(0, box.Slabs.Count).Select(i => i == 0 ? 0 : Any(dice, 0.002f, Mix(0.004f, 0.009f, might))).OrderBy(_ => dice.Next()).ToArray(); var tips = Mix(3, 6, might) / Q4.Degrees * (box.Kind == SuitPart.Helmet ? 0.5f : 1);
                    for (var n = 0; n < box.Slabs.Count; n++) { var s = box.Slabs[n]; Range(s, box, slab, sizes, Seen, out var a0, out var a1, out var b0, out var b1); s.A = (a0 + a1) / 2; s.B = (b0 + b1) / 2; var turned = Any(dice, 0, 6.283f); var much = tips * Any(dice, 0.6f, 1); s.TipA = much * (float)Math.Cos(turned); s.TipB = much * (float)Math.Sin(turned); turned = Any(dice, 0, 3.14f); var bends = box.Kind == SuitPart.Helmet ? 1 : 3; for (var j = 0; j < bends; j++) { var across = turned + j * Any(dice, 0.8f, 1.3f); var room = ((a1 - a0) * Math.Abs((float)Math.Cos(across)) + (b1 - b0) * Math.Abs((float)Math.Sin(across))) / 2; s.Bends.Add(((float)Math.Cos(across), (float)Math.Sin(across), room * Any(dice, -0.5f, 0.5f), (float)Math.Tan(Mix(9, 19, might) * (box.Kind == SuitPart.Plate ? Mix(1.9f, 1.3f, might) : 1) * Any(dice, 0.7f, 1.1f) / Q4.Degrees) * (j == 1 ? -0.9f : 1))); }
                        float least = 9, most = -9; for (var j = 0; j <= 8; j++) for (var k = 0; k <= 8; k++) { var free = s.Free(Mix(a0, a1, j / 8f), Mix(b0, b1, k / 8f)); least = Math.Min(least, free); most = Math.Max(most, free); } s.Least = least; s.Flat = (most - least) * 0.3f; s.Step = steps[n]; float toA = whole.A - s.A, toB = whole.B - s.B, far = Math.Max(0.02f, (float)Math.Sqrt(toA * toA + toB * toB)); var shove = Mix(0.006f, 0.014f, might) * Any(dice, 0.7f, 1.2f); s.ShoveA = toA / far * shove; s.ShoveB = toB / far * shove; s.Folds = Any(dice, 0.65f, 1.15f); s.Creases = Tall(box) ? new[] { Any(dice, 0.3f, 0.42f), Any(dice, 0.55f, 0.64f), Any(dice, 0.74f, 0.84f) } : new[] { Any(dice, 0.42f, 0.66f) }; }
                    foreach (var s in box.Slabs) Range(s, box, slab, sizes, Seen, out s.A0, out s.A1, out s.B0, out s.B1);
                }

                // What only lies on the trunk goes in where the plate under it does
                P3 Hangs(P3 was) { var s = Seen(was); var by = 0f; foreach (var box in boxes.Values) if (box.Front != null && box.Deep && box.Kind != SuitPart.Helmet && s.Z > box.Low) { var front = box.Front.At(s.X, s.Y); var to = Level(s.X, s.Y); if (front > to) by = Math.Max(by, Soft01(box.Soft.At(s.X, s.Y) * 1.6f - 0.3f) * Math.Min(front - to + 0.01f, (s.Z - box.Low) * 0.7f)); } 
                    var z = s.Z - by; foreach (var box in boxes.Values) if (box.Front != null && box.Deep && box.Kind != SuitPart.Helmet && box.Front.At(s.X, s.Y) > Level(s.X, s.Y)) { var to = Level(s.X, s.Y); if (z > to) z = Mix(z, to + Math.Min(0.012f, (z - to) * 0.25f), Soft01(box.Soft.At(s.X, s.Y) * 3)); }
                    return was + outward * (z - s.Z); }

                float shift = Any(dice, 0, 1), gives = Mix(0.012f, 0.034f, might); float Buckles(float a, float b) => 0.5f + 0.5f * Jags(a + b * 0.83f, 0.17f, shift); float Rim(Box box, float a, float b) => Soft01((0.97f - box.Soft.At(a, b)) / 0.3f);
                float Rests(Box box, Slab its, float a, float b) => Level(a, b) - (its == null ? 0 : its.Down(a, b) + (box.Deep && box.Kind != SuitPart.Helmet ? gives * (box.Kind == SuitPart.Plate ? 1.6f : 1) * Rim(box, a, b) * Buckles(a, b) : 0));

                // Where a point goes. Null as slab: without the steps, for what one sees between the slabs
                P3 Goes(P3 was, Box box, Slab its, float under, bool glass = false)
                {
                    var s = Seen(was); float a = s.X, b = s.Y, to = Rests(box, its, a, b) - (glass ? 0.03f : 0), front = box.Front.At(a, b); front = Math.Max(front, s.Z); var low = box.Deep ? box.Low : Math.Min(front, to) - 0.025f; if (!box.Deep) low = to - 0.025f; else if (box.Kind == SuitPart.Helmet) low = to - 0.05f; if (s.Z <= low) return was; if (front <= to + 0.001f) { var on = its == null ? 0 : Soft01((s.Z - low) / Math.Max(0.01f, front - low) * 1.4f - 0.2f); return was + (u * (its?.ShoveA ?? 0) + v * (its?.ShoveB ?? 0)) * on; }
                    var high = front - low; var k = Math.Max(0.05f, (to - low) / high); var t = (s.Z - low) / high; var z = low + Math.Min(t, 1) * high * k; if (t > 1) z += Math.Min(0.004f, (s.Z - front) * 0.15f); var lie = box.Kind == SuitPart.Helmet ? Soft01((s.Z - low) / 0.045f) : Soft01(t * 1.4f - 0.2f);
                    if (box.Deep && box.Kind != SuitPart.Helmet)
                    {
                        // The wall is longer than there is room for it now, so it folds out
                        var tall = Tall(box); float half = high / (tall ? 3 : 2), folds = (0.35f + 1.1f * Buckles(a, b)) * Math.Min(0.06f, 0.95f * half * (float)Math.Sqrt(Math.Max(0, 1 - k * k))) * (its?.Folds ?? 0.6f) * (its ?? sPlain).Out(t);
                        const float Near = 0.012f; float gx = box.Soft.At(a - Near, b) - box.Soft.At(a + Near, b), gy = box.Soft.At(a, b - Near) - box.Soft.At(a, b + Near), g = (float)Math.Sqrt(gx * gx + gy * gy); var edge = Soft01((0.97f - box.Soft.At(a, b)) / 0.22f);
                        if (g > 1e-4f) { a += gx / g * folds * edge; b += gy / g * folds * edge; }
                    }
                    if (its != null) { a += its.ShoveA * lie; b += its.ShoveB * lie; }
                    return u * a + v * b + outward * (z - under);
                }

                // Fine enough to fold, with an edge right along each crease
                var where = new Dictionary<int, Box>(); foreach (var box in boxes.Values) if (box.Front != null) foreach (var q in box.Pieces) where[q] = box;
                for (var p = 0; p < mTri.Length; p++)
                {
                    if (!IsHard(p) || !mTri[p].Any(i => where.ContainsKey(Piece[i]))) continue;
                    bool Moves(int i) { var box = where[Piece[i]]; var s = Seen(mAt[i]); var front = box.Front.At(s.X, s.Y); slab.TryGetValue(Piece[i], out var its); return front > Rests(box, its, s.X, s.Y) && s.Z > (box.Deep ? box.Low : Level(s.X, s.Y) - 0.03f); }
                    Finer(p, (a, b) => where.ContainsKey(Piece[a]) && sizes.Length > 0 && (mAt[a] - mAt[b]).Length > (where[Piece[a]].Deep ? 0.026f : 0.02f) && (Moves(a) || Moves(b)));
                    foreach (var its in new HashSet<int>(mTri[p].Select(i => Piece[i]).Where(where.ContainsKey)))
                    {
                        var box = where[its]; if (its < sizes.Length && sizes[its].Length < Small) continue; slab.TryGetValue(its, out var lies); var folds = box.Deep && box.Kind != SuitPart.Helmet;
                        if (!folds) { Crease(p, its, i => { var s = Seen(mAt[i]); return s.Z - Level(s.X, s.Y); }); continue; }
                        foreach (var crease in lies.Creases) Crease(p, its, i => { var s = Seen(mAt[i]); var front = box.Front.At(s.X, s.Y); return front <= Rests(box, lies, s.X, s.Y) ? -1 : (s.Z - box.Low) / (front - box.Low) - crease; });
                        for (var n = 0; n < lies.Bends.Count; n++) { var which = n; Crease(p, its, i => { var s = Seen(mAt[i]); return lies.Bend(which, s.X, s.Y); }); }
                        if (box.Shell.Contains(its)) { Crease(p, its, i => { var s = Seen(mAt[i]); return lies.Free(s.X, s.Y) - lies.Flat; }); }
                    }
                    mChanged[p] = true;
                }

                float Deepest(Box box, P3 s) { var most = 0f; foreach (var one in box.Slabs) if (one.Near(s.X, s.Y)) most = Math.Max(most, one.Down(s.X, s.Y)); return most; }

                // What one sees between the slabs: the same front, a little deeper and dark
                foreach (var (box, line, _) in lines)
                {
                    var under = new Dictionary<int, int>();
                    for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) for (var t = 0; t < mTri[p].Count; t += 3)
                    {
                        if (!where.TryGetValue(Piece[mTri[p][t]], out var its) || its != box || !box.Shell.Contains(Piece[mTri[p][t]])) continue; var close = false; for (var k = 0; k < 3; k++) close |= Math.Abs(line(mAt[mTri[p][t + k]])) < 0.03f; for (var k = 0; k < 3 && close; k++) { var i = mTri[p][t + k]; var s = Seen(mAt[i]); close = s.Z > box.Front.At(s.X, s.Y) - 0.03f && P3.Dot(mOut[i], outward) > 0.4f; } if (!close) continue;
                        for (var k = 0; k < 3; k++) { var i = mTri[p][t + k]; if (!under.TryGetValue(i, out var n)) { under[i] = n = Copy(i, mPieces); mDark.Add(new KeyValuePair<int, P3>(n, Goes(mAt[i], box, null, 0.012f + gives + Deepest(box, Seen(mAt[i]))) - mOut[i].Across(outward) * 0.012f)); mUnder[n] = -1; } mTorn.Add(n); }
                    }
                }
                mPieces++;

                // The cloth right under a pad or a plate goes along, or it would come through
                var cover = new Dictionary<int, P3>(); for (var p = 0; p < mTri.Length; p++) if (IsSoft(p)) foreach (var i in mTri[p])
                {
                    if (cover.ContainsKey(i)) continue; var s = Seen(mAt[i]); foreach (var box in boxes.Values) { if (box.Front == null || box.Kind == SuitPart.Helmet) continue; var front = box.Out.At(s.X, s.Y); if (front <= Field.None || s.Z > front + 0.004f) continue; var to = Level(s.X, s.Y) - (box.Deep ? Math.Max(0.055f, Deepest(box, s) + gives * 1.6f + 0.015f) : 0.02f); if (front > to && s.Z > to) { cover[i] = mAt[i] + outward * (to - s.Z); mChanged[p] = true; break; } }
                }

                var moved = new Dictionary<int, P3>(); foreach (var all in mTri.Where((_, p) => IsHard(p))) foreach (var i in all) if (!moved.ContainsKey(i) && where.TryGetValue(Piece[i], out var box)) { slab.TryGetValue(Piece[i], out var its); moved[i] = Goes(mAt[i], box, its, 0, Piece[i] == pane); }
                var rigid = new Dictionary<int, P3>(); var out_ = new Dictionary<int, float>(); float Over_(int i) { var s = Seen(moved[i]); return s.Z - Level(s.X, s.Y); } bool Stands(int i) => where.TryGetValue(Piece[i], out var box) && box.Deep && Piece[i] < sizes.Length && sizes[Piece[i]].Length < Large;
                foreach (var i in moved.Keys) if (Stands(i)) { out_.TryGetValue(Piece[i], out var most); out_[Piece[i]] = Math.Max(most, Over_(i)); } foreach (var i in moved.Keys.ToArray()) if (Stands(i) && out_[Piece[i]] > 0) moved[i] -= outward * out_[Piece[i]];
                foreach (var p in Enumerable.Range(0, mTri.Length)) if (mSuit.Parts[p].Kind == SuitPart.Pads) foreach (var i in mTri[p]) if (!moved.ContainsKey(i) && Bones.Limb(mBone[i * 4]) == 0) { var q = Piece[i]; if (q < sizes.Length && sizes[q].Length < 0.13f && !rigid.ContainsKey(q)) { var mid = new P3(); var its = Its(q); foreach (var j in its) mid += mAt[j]; mid *= 1f / its.Count; rigid[q] = Hangs(mid) - mid; } var to = rigid.TryGetValue(q, out var by) ? mAt[i] + by : Hangs(mAt[i]); if ((to - mAt[i]).Length > 1e-4f) { moved[i] = to; mChanged[p] = true; } }
                foreach (var c in cover) moved[c.Key] = c.Value; var open = Open(broke); Move(moved); foreach (var d in mDark) mAt[d.Key] = d.Value; mDark.Clear();
                Broke(open.SelectMany(o => new[] { mTri[o.Part][o.At + o.K], mTri[o.Part][o.At + (o.K + 1) % 3] }).ToList()); foreach (var q in broke) Bare(q);
                return true;
            }

            // The edges along the breaks, by the place of their triangle: the numbers of the points change once the points have moved.
            List<(int Part, int At, int K)> Open(List<int> pieces)
            {
                var all = new HashSet<(int, int)>(); var open = new List<(int, int, int)>(); var its = new HashSet<int>(pieces);
                for (var pass = 0; pass < 2; pass++) for (var p = 0; p < mTri.Length; p++) if (IsHard(p)) for (var t = 0; t < mTri[p].Count; t += 3)
                {
                    if (!its.Contains(Piece[mTri[p][t]])) continue;
                    for (var k = 0; k < 3; k++) { int a = mTri[p][t + k], b = mTri[p][t + (k + 1) % 3]; if (!mCut[a] || !mCut[b]) continue; if (pass == 0) all.Add((a, b)); else if (!all.Contains((b, a))) open.Add((p, t, k)); }
                }
                return open;
            }
            static readonly Slab sPlain = new Slab();

            // How something stiff breaks: straight for a while, then a corner. So many metres to the side, by how far along it is.
            static Func<float, float> Ragged(Random dice)
            {
                var at = new List<float> { -0.6f }; var off = new List<float> { 0 }; while (at[at.Count - 1] < 0.6f) { var last = at[at.Count - 1]; at.Add(last + (dice.Next(3) == 0 ? Any(dice, 0.008f, 0.02f) : Any(dice, 0.035f, 0.1f))); off.Add(Any(dice, -0.007f, 0.007f)); }
                return x => { for (var i = 1; i < at.Count; i++) if (x <= at[i]) return off[i - 1] + (off[i] - off[i - 1]) * Math.Max(0, (x - at[i - 1]) / (at[i] - at[i - 1])); return 0; };
            }

            // The side of what broke, and a strip along it where the paint has chipped off: as wide at a corner as the two that meet there say together, or it would be all spikes.
            void Broke(List<int> rim)
            {
                long Key(P3 p) => ((long)Math.Round(p.X * 5000) + 50000) * 200000L * 200000L + ((long)Math.Round(p.Y * 5000) + 50000) * 200000L + (long)Math.Round(p.Z * 5000) + 50000; var into = new Dictionary<long, P3>();
                P3 Faces(int a, int b) => P3.Cross(mAt[b] - mAt[a], mOut[a] + mOut[b]).Unit; for (var t = 0; t < rim.Count; t += 2) { var f = Faces(rim[t], rim[t + 1]); foreach (var i in new[] { rim[t], rim[t + 1] }) { into.TryGetValue(Key(mAt[i]), out var sum); into[Key(mAt[i])] = sum + f; } }
                for (var t = 0; t < rim.Count; t += 2)
                {
                    int a = rim[t], b = rim[t + 1]; var faces = Faces(a, b); if (faces.Length < 0.5f) continue; const float Thick = 0.006f;
                    int from = Copy(a, Piece[a]), to = Copy(b, Piece[b]), low = Copy(a, Piece[a]), high = Copy(b, Piece[b]); mAt[low] = mAt[a] - mOut[a] * Thick; mAt[high] = mAt[b] - mOut[b] * Thick; foreach (var i in new[] { from, to, low, high }) { mOut[i] = faces; mUnder[i] = -1; } mEdge.AddRange(new[] { to, from, low, to, low, high });
                    P3 Off(int i) { var p = mAt[i]; return into[Key(p)].Unit * Math.Max(0.0008f, 0.0024f + 0.0022f * Jags(p.X + p.Y * 0.8f + p.Z * 1.2f, 0.057f, 0.3f)); }
                    int near = Copy(a, Piece[a]), next = Copy(b, Piece[b]), off = Copy(a, Piece[a]), last = Copy(b, Piece[b]); mAt[near] += mOut[a] * Over; mAt[next] += mOut[b] * Over; mAt[off] += mOut[a] * Over - Off(a); mAt[last] += mOut[b] * Over - Off(b); foreach (var i in new[] { near, next, off, last }) mUnder[i] = -1; mEdge.AddRange(new[] { near, next, off, next, last, off });
                }
            }

            // An edge right through the triangles of a piece, where the number of its points goes through 0
            void Crease(int part, int piece, Func<int, float> height)
            {
                List<int> mine = new List<int>(), rest = new List<int>(), stays = new List<int>(), goes = new List<int>(); var cuts = new Dictionary<(int, int), int>(); for (var t = 0; t < mTri[part].Count; t += 3) Put(Piece[mTri[part][t]] == piece ? mine : rest, mTri[part], t);
                Part(mine, height, cuts, stays, goes); rest.AddRange(stays); rest.AddRange(goes); mTri[part] = rest;
            }

            readonly List<KeyValuePair<int, P3>> mDark = new List<KeyValuePair<int, P3>>();
            const float Large = 0.16f;   // metres from corner to corner: smaller things don't say where a front is

            float Extent(Slab s, Box box, Dictionary<int, Slab> slab, Func<P3, P3> seen) { Range(s, box, slab, null, seen, out var a0, out var a1, out var b0, out var b1); return (a1 - a0) * (b1 - b0); }
            void Range(Slab s, Box box, Dictionary<int, Slab> slab, P3[] sizes, Func<P3, P3> seen, out float a0, out float a1, out float b0, out float b1)
            {
                a0 = b0 = 9; a1 = b1 = -9; for (var q = 0; q < mTri.Length; q++) if (IsHard(q)) foreach (var i in mTri[q]) if (slab.TryGetValue(Piece[i], out var its) && its == s) { var p = seen(mAt[i]); a0 = Math.Min(a0, p.X); a1 = Math.Max(a1, p.X); b0 = Math.Min(b0, p.Y); b1 = Math.Max(b1, p.Y); }
            }

            // Puts points to their new places, and turns the way they face as each triangle has turned. Where two triangles face more apart than before, there is an edge now, and each gets its own point.
            void Move(Dictionary<int, P3> to)
            {
                P3 New(int i) => to.TryGetValue(i, out var p) ? p : mAt[i]; var kinds = new Dictionary<int, List<(P3 Sum, int Is)>>(); var places = new List<KeyValuePair<int, P3>>(); var faces = new List<(int, P3)>();
                for (var p = 0; p < mTri.Length; p++)
                {
                    var all = mTri[p]; for (var t = 0; t < all.Count; t += 3)
                    {
                        int a = all[t], b = all[t + 1], c = all[t + 2]; if (!to.ContainsKey(a) && !to.ContainsKey(b) && !to.ContainsKey(c)) continue; P3 was = P3.Cross(mAt[b] - mAt[a], mAt[c] - mAt[a]), now = P3.Cross(New(b) - New(a), New(c) - New(a)); var by = was.Length > 1e-10f && now.Length > 1e-10f ? Q4.Between(was.Unit, now.Unit) : Q4.None;
                        for (var k = 0; k < 3; k++)
                        {
                            var i = all[t + k]; var way = (by * mOut[i]).Unit; if (!kinds.TryGetValue(i, out var its)) kinds[i] = its = new List<(P3, int)>(); var found = -1; for (var n = 0; n < its.Count; n++) if (P3.Dot(its[n].Sum.Unit, way) > 0.94f) { found = n; break; }
                            if (found < 0) { var n = i; if (its.Count > 0) { n = Copy(i, Piece[i]); if (to.TryGetValue(i, out var place)) places.Add(new KeyValuePair<int, P3>(n, place)); } its.Add((way * Math.Max(1e-8f, now.Length), n)); found = its.Count - 1; } else its[found] = (its[found].Sum + way * Math.Max(1e-8f, now.Length), its[found].Is); all[t + k] = its[found].Is;
                        }
                    }
                }
                foreach (var its in kinds.Values) foreach (var one in its) mOut[one.Is] = one.Sum.Unit; foreach (var one in to) mAt[one.Key] = one.Value; foreach (var one in places) mAt[one.Key] = one.Value;
            }
        }
    }
}
