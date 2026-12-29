// What a patch kit leaves on a suit (the owner, 2026-12-25): a grey patch stuck over each hole, on both ends of it, and a grey cap over a stump, so that no opening is left to see. No Unity, any thread.
// It is made on the resting suit, as the hole was, and follows the bones that the cloth under it follows. So it is a part of the suit like any other: it bends with it, is seen from inside, and is cut with it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // What a kit closes, as that bone sees it. A hole: where the beam went in, which way, and how wide it is (the radius, in metres). A stump: its middle, and the cut's normal as in Wound.Stump. Wide is 0 there.
    public struct Opening { public int Number, Bone; public P3 At, Way; public float Wide; }

    public static class SuitPatch
    {
        const int Around = 24;            // points in each ring
        const float Edge = 0.012f;        // metres: how far a patch goes beyond the edge of its hole
        const float Thick = 0.003f;       // metres. Two patches of the same kit that lie on each other differ a little, or they would flicker
        const float Sunk = 0.001f;        // metres: its rim ends this far under the cloth
        const float Beside = 0.001f;      // metres: the edge of a hole is felt for this far outside of it. On the edge itself a line could go by
        const float Steep = 4;            // metres down for each metre to the side: what falls away faster is another surface
        const float Before = 0.5f;        // metres: a hole begins this far before where the beam went in, as for Wound.Hole
        const float Behind = 2.5f;        // metres: and has gone through everything by there
        const int Layers = 4;             // things that lie on each other, at most
        const float High = 0.03f;         // metres: how far a cap goes up the limb
        const float Proud = 0.002f;       // metres: how much wider than the sleeve a cap is at the limb's end
        const float Out = 0.2f;           // metres: a limb is felt for from this far around its bone
        const float Aside = 0.04f;        // metres: what stands off further than this from the limb's end isn't its sleeve

        // number: as BodyCuts gives it to what a wound has laid open. Null when there is nothing to close: with gore off no hole is made, and a limb may have gone with its holes.
        public static Wounded Make(Skeleton body, BodyShape suit, IEnumerable<Opening> closes)
        {
            var to = new Sheet(); var n = 0;
            foreach (var one in closes)
            {
                if (!suit.Parts.Any(p => p.Kind == SuitPart.Flesh && p.Wound == one.Number && p.Count > 0)) continue;
                var bone = Bones.Worked(one.Bone); var turned = body.SkinTurned[bone]; P3 middle = body.SkinAt[bone] + turned * one.At, way = (turned * one.Way).Unit; if (way.Length < 0.5f) continue;
                to.Thick = Thick + n++ % 3 * 0.0007f; var limb = Bones.Limb(bone);
                if (one.Wide > 0) Hole(suit, one.Number, limb, new Ways(middle, way), one.Wide, to); else Stump(suit, one.Number, limb, new Ways(middle, way), to);
            }
            return to.Tri.Count == 0 ? null : to.On(suit);
        }

        // ---- A hole

        // Along is the beam's way. Side(0), Side(1) and so on go around it.
        sealed class Ways
        {
            public readonly P3 Middle, Along; readonly P3[] mSide = new P3[Around];
            public Ways(P3 middle, P3 along)
            {
                Middle = middle; Along = along; P3 u = P3.Cross(along, Math.Abs(along.X) < 0.9f ? P3.Right : P3.Up).Unit, v = P3.Cross(along, u);
                for (var k = 0; k < Around; k++) { var turn = 2 * Math.PI * k / Around; mSide[k] = u * (float)Math.Cos(turn) + v * (float)Math.Sin(turn); }
            }
            public P3 Side(int k) => mSide[k % Around];
        }

        static void Hole(BodyShape suit, int number, int limb, Ways ways, float wide, Sheet to)
        {
            var near = new Near(suit, number, limb, p => (p - ways.Middle).Across(ways.Along).Length, wide + 2 * Edge);
            var front = End(near, ways, wide, true, to); var back = End(near, ways, wide, false, to); if (front == null || back == null) return;
            // At the side of a limb a hole is a notch, open along its whole way. There the two patches hang together, like a strip of tape around the edge.
            Func<int, bool> open = k => !front.On[k % Around] && !back.On[k % Around];
            for (var k = 0; k < Around; k++) if (open(k) || open(k + 1)) to.Strip(front.Rim + k, front.Rim + (k + 1) % Around, back.Rim + (k + 1) % Around, back.Rim + k, ways.Side(k), ways.Side(k + 1));
        }

        sealed class Found { public int Rim; public bool[] On; }   // Rim: its first point around the hole. On: where there is a surface beside the hole

        // One end of a hole. front: where the beam went in. What it lies on is felt for along the beam, so the patch covers the hole from wherever the beam came.
        // pack: only that of the pack, which stands off the back. A slanted beam leaves it below or beside, and goes on into the body from there.
        static Found End(Near near, Ways ways, float wide, bool front, Sheet to, bool pack = false)
        {
            var suit = near.Suit; var into = front ? ways.Along : -ways.Along; var start = ways.Middle - into * (front ? Before : Behind); var shown = pack ? (bool[])near.Pack.Clone() : Enumerable.Repeat(true, suit.Pieces).ToArray(); Found outer = null; var over = -1;
            Func<int, float, P3> line = (k, aside) => start + ways.Side(k) * aside;
            for (var layer = 0; layer < Layers; layer++)
            {
                var rim = new Hit[Around]; for (var k = 0; k < Around; k++) rim[k] = near.First(line(k, wide + Beside), into, 0, Before + Behind, shown);
                var fars = rim.Where(h => h.On).Select(h => h.Far).OrderBy(f => f).ToArray(); if (fars.Length == 0) return outer;
                // Whatever else of that limb the beam grazed on its way, a chin above a chest, isn't what the hole is in.
                var usual = fars[fars.Length / 2]; var most = (wide + Beside) * Steep; for (var k = 0; k < Around; k++) if (rim[k].On && Math.Abs(rim[k].Far - usual) > most) rim[k] = near.First(line(k, wide + Beside), into, usual - most, usual + most, shown);
                var on = rim.Select(h => h.On).ToArray(); var by = rim.Select(h => h.On ? near.Follows(h) : null).ToArray(); var far = Between(rim.Select(h => h.Far).ToArray(), on); by = Between(by, on);

                // Over the hole it is stretched like a skin on a drum.
                var at = Enumerable.Range(0, Around).Select(k => line(k, wide + Beside) + into * far[k]).ToArray(); var rings = new List<P3[]>(); var follow = new List<float[][]>();
                rings.Add(Enumerable.Range(0, Around).Select(k => line(k, (wide + Beside) * Half) + into * Drum(far, k)).ToArray()); follow.Add(Enumerable.Range(0, Around).Select(k => Drum(by, k)).ToArray()); rings.Add(at); follow.Add(by);
                P3[] mid = (P3[])at.Clone(), edge = (P3[])at.Clone(); float[][] midBy = (float[][])by.Clone(), edgeBy = (float[][])by.Clone();
                for (var k = 0; k < Around; k++) if (on[k]) foreach (var more in new[] { Edge, Edge / 2, Edge / 4 })
                {
                    float reach = wide + Beside + more, falls = more * Steep + Beside; var far1 = far[k]; var there = near.First(line(k, reach), into, far1 - falls, far1 + falls, shown); if (!there.On) continue;
                    edge[k] = line(k, reach) + into * there.Far; edgeBy[k] = near.Follows(there);
                    var half = near.First(line(k, reach - more / 2), into, far1 - falls, far1 + falls, shown);
                    mid[k] = half.On ? line(k, reach - more / 2) + into * half.Far : P3.Mix(at[k], edge[k], 0.5f); midBy[k] = half.On ? near.Follows(half) : Mix(by[k], edgeBy[k], 0.5f); break;
                }
                rings.Add(mid); follow.Add(midBy); rings.Add(edge); follow.Add(edgeBy);
                var first = to.Round(start + into * far.Average(), Mean(by), rings, follow, front, near.Piece(rim), over); if (outer == null) outer = new Found { Rim = first + 1 + Around, On = on };

                // One's own view leaves out plates, the pack and pads near the eyes, and shows what lies under them. So that gets a patch as well. Where all is drawn it is left out, like the cloth there (BodyShape.Hidden).
                var lies = rim.Where(h => h.On && near.Lies[near.Piece(h)]).ToArray(); if (lies.Length == 0 || pack) return outer;   // by the piece, as an old patch can lie on it
                // Below the pack the cloth is always drawn, and so is its patch. Its pieces go all at once, as more of them than there are layers can stand behind each other.
                var packed = lies.Any(h => near.Pack[near.Piece(h)]); over = packed ? -1 : near.Piece(lies); foreach (var h in lies) shown[near.Piece(h)] = false;
                if (packed) { for (var p = 0; p < shown.Length; p++) if (near.Pack[p]) shown[p] = false; End(near, ways, wide, !front, to, true); }
            }
            return outer;
        }

        // ---- A stump

        // Like a cup over the end. ways.Along points away from the body.
        static void Stump(BodyShape suit, int number, int limb, Ways ways, Sheet to)
        {
            var near = new Near(suit, number, limb, p => Math.Abs(P3.Dot(p - ways.Middle, ways.Along) + High / 2), High); var shown = Enumerable.Repeat(true, suit.Pieces).ToArray();
            Func<float, float, Hit[]> feel = (up, next) => Enumerable.Range(0, Around).Select(k => { var side = P3.Mix(ways.Side(k), ways.Side(k + 1), next).Unit; return near.First(ways.Middle - ways.Along * up + side * Out, -side, 0, Out, shown); }).ToArray();
            var rim = feel(High / 8, 0); var on = rim.Select(h => h.On).ToArray(); if (on.Count(yes => yes) < Around / 4) return;
            var by = Between(rim.Select(h => h.On ? near.Follows(h) : null).ToArray(), on); var wide = Between(rim.Select(h => Out - h.Far).ToArray(), on); Func<int, float, float, P3> put = (k, up, aside) => ways.Middle - ways.Along * up + ways.Side(k) * aside;
            // Between these points the sleeve has folds, and they would stick out where the cup turns over the end. There it is as wide as the widest place beside each point, and a little more.
            var folds = new[] { feel(High / 8, 0.5f), feel(High / 3, 0.5f), feel(High / 3, 0) }; Func<int, float> over = k => folds.SelectMany((f, i) => i < 2 ? new[] { f[k], f[(k + Around - 1) % Around] } : new[] { f[k] }).Where(h => h.On && Out - h.Far < wide[k] + Aside).Select(h => Out - h.Far).Append(wide[k]).Max() + Proud;
            var all = Enumerable.Range(0, Around); var rings = new List<P3[]> { all.Select(k => put(k, -Thick / 2, wide[k] * Half)).ToArray(), all.Select(k => put(k, 0, over(k))).ToArray() }; var follow = new List<float[][]> { all.Select(k => Drum(by, k)).ToArray(), by };
            foreach (var up in new[] { High / 2, High })
            {
                var there = feel(up, 0); P3[] last = rings[rings.Count - 1], at = new P3[Around]; float[][] lastBy = follow[follow.Count - 1], its = new float[Around][];
                for (var k = 0; k < Around; k++) { var good = on[k] && there[k].On && Math.Abs(Out - there[k].Far - wide[k]) < Aside; at[k] = good ? put(k, up, Out - there[k].Far) : last[k]; its[k] = good ? near.Follows(there[k]) : lastBy[k]; }
                rings.Add(at); follow.Add(its);
            }
            to.Round(ways.Middle + ways.Along * (Thick / 2), Mean(by), rings, follow, false, near.Piece(rim), -1);
        }

        // ---- What is felt for

        struct Hit { public bool On; public int Tri; public float Far, U, V; }

        // The triangles around a wound, of the limb that has it. Not what the wound has laid open, nor the lining that a cut leaves inside the cloth.
        sealed class Near
        {
            public readonly BodyShape Suit; readonly List<int> mTri = new List<int>();
            public readonly bool[] Lies, Pack;   // the pieces that lie on the cloth, and those of them that are the pack

            // off: how far a place is from the wound. most: what is further than this doesn't matter.
            public Near(BodyShape suit, int number, int limb, Func<P3, float> off, float most)
            {
                Suit = suit; var touches = Wound.Touches(suit, limb); Lies = new bool[suit.Pieces]; Pack = new bool[suit.Pieces];
                foreach (var p in suit.Parts)
                {
                    if (p.Kind == SuitPart.Flesh && p.Wound == number) continue;
                    if (p.Kind == SuitPart.Plate || p.Kind == SuitPart.Pack || p.Kind == SuitPart.Pads) for (var t = p.First; t < p.First + p.Count; t++) { var piece = suit.Piece[suit.Tri[t]]; Lies[piece] = true; Pack[piece] |= p.Kind == SuitPart.Pack; }
                    for (var t = p.First; t < p.First + p.Count; t += 3)
                    {
                        int a = suit.Tri[t], b = suit.Tri[t + 1], c = suit.Tri[t + 2]; if (!(touches[a] || touches[b] || touches[c]) || suit.Under[a] == BodyShape.Inner || suit.Under[b] == BodyShape.Inner || suit.Under[c] == BodyShape.Inner) continue;
                        P3 x = suit.At[a], y = suit.At[b], z = suit.At[c], middle = (x + y + z) * (1 / 3f); var size = Math.Max((x - middle).Length, Math.Max((y - middle).Length, (z - middle).Length));
                        if (off(middle) <= most + size) mTri.Add(t);
                    }
                }
            }

            // The first surface that faces the line, from one place on it to another one. shown: the pieces that are there; what lies deep under one of them isn't.
            public Hit First(P3 from, P3 way, float begin, float end, bool[] shown)
            {
                var best = new Hit { Far = end };
                for (var n = 0; n < mTri.Count; n++)
                {
                    var t = mTri[n]; int a = Suit.Tri[t], b = Suit.Tri[t + 1], c = Suit.Tri[t + 2]; if (!shown[Suit.Piece[a]]) continue;
                    if (!SuitAim.Crosses(from, way, Suit.At[a], Suit.At[b], Suit.At[c], false, out var far, out var u, out var v) || far < begin || far >= best.Far || Suit.Hidden(t, shown)) continue;
                    best = new Hit { On = true, Tri = t, Far = far, U = u, V = v };
                }
                return best;
            }

            // How much each bone moves the suit at that place.
            public float[] Follows(Hit hit)
            {
                var sum = new float[Bones.All];
                for (var c = 0; c < 3; c++) { var much = Math.Max(0, c == 0 ? 1 - hit.U - hit.V : c == 1 ? hit.U : hit.V); for (int k = Suit.Tri[hit.Tri + c] * 4, end = k + 4; k < end; k++) sum[Suit.Skin.Bone[k]] += Suit.Skin.Weight[k] * much; }
                return sum;
            }

            public int Piece(Hit hit) => Suit.Piece[Suit.Tri[hit.Tri]];
            // The one that most of these are on. A patch counts as a bit of that, so whoever leaves out the piece leaves out the patch.
            public int Piece(IEnumerable<Hit> hits) => hits.Where(h => h.On).GroupBy(h => Piece(h)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
        }

        // ---- Around a ring

        // Where nothing was found: from the last one that was to the next one.
        static T[] Between<T>(T[] of, bool[] on, Func<T, T, float, T> mix)
        {
            var all = (T[])of.Clone();
            for (var k = 0; k < Around; k++)
            {
                if (on[k]) continue; int back = 1, ahead = 1; while (!on[(k - back + Around) % Around]) back++; while (!on[(k + ahead) % Around]) ahead++;
                all[k] = mix(of[(k - back + Around) % Around], of[(k + ahead) % Around], back / (float)(back + ahead));
            }
            return all;
        }
        static float[] Between(float[] of, bool[] on) => Between(of, on, (a, b, t) => a + (b - a) * t);
        static float[][] Between(float[][] of, bool[] on) => Between(of, on, Mix);
        static float[] Mix(float[] a, float[] b, float t) => a.Select((x, i) => x + (b[i] - x) * t).ToArray();

        // Halfway to the middle of a drum's skin: what each place of its rim has to say there. All of them together are 1.
        const float Half = 0.5f;
        static readonly float[] sDrum = Enumerable.Range(0, Around).Select(k => (float)((1 - Half * Half) / (1 - 2 * Half * Math.Cos(2 * Math.PI * k / Around) + Half * Half))).ToArray(); static readonly float sAll = sDrum.Sum();
        static float Drum(float[] rim, int k) { var sum = 0f; for (var i = 0; i < Around; i++) sum += rim[i] * sDrum[(i - k + Around) % Around]; return sum / sAll; }
        static float[] Drum(float[][] rim, int k) { var sum = new float[rim[0].Length]; for (var i = 0; i < Around; i++) for (var b = 0; b < sum.Length; b++) sum[b] += rim[i][b] * sDrum[(i - k + Around) % Around] / sAll; return sum; }
        static float[] Mean(float[][] rim) { var sum = new float[rim[0].Length]; foreach (var one in rim) for (var b = 0; b < sum.Length; b++) sum[b] += one[b] / rim.Length; return sum; }

        // ---- The patches themselves

        // All that one kit leaves, in one part of the suit.
        sealed class Sheet
        {
            readonly List<P3> mAt = new List<P3>(), mOut = new List<P3>(); readonly List<float[]> mBy = new List<float[]>(); readonly List<int> mPiece = new List<int>(), mUnder = new List<int>();
            public readonly List<int> Tri = new List<int>(); public float Thick;

            // A round piece: a middle and rings around it, as they lie on the suit. It is lifted off by its thickness, and gets one more ring as its rim, which goes down again. turned: it faces against the way that its rings
            // go around. Gives the number of the middle: the rings follow it, each in its order.
            public int Round(P3 middle, float[] follows, List<P3[]> rings, List<float[][]> by, bool turned, int piece, int under)
            {
                var first = mAt.Count; Func<int, int, int> of = (ring, k) => first + 1 + ring * Around + k % Around; var last = rings.Count;
                mAt.Add(middle); mBy.Add(follows); for (var r = 0; r <= last; r++) for (var k = 0; k < Around; k++) { mAt.Add(rings[Math.Min(r, last - 1)][k]); mBy.Add(by[Math.Min(r, last - 1)][k]); }
                var begin = Tri.Count; Action<int, int, int> add = (a, b, c) => { Tri.Add(a); Tri.Add(turned ? c : b); Tri.Add(turned ? b : c); };
                for (var k = 0; k < Around; k++) { add(first, of(0, k), of(0, k + 1)); for (var r = 0; r < last; r++) { add(of(r, k), of(r + 1, k), of(r + 1, k + 1)); add(of(r, k), of(r + 1, k + 1), of(r, k + 1)); } }

                var faces = new P3[mAt.Count - first]; for (var t = begin; t < Tri.Count; t += 3) { P3 a = mAt[Tri[t]], n = P3.Cross(mAt[Tri[t + 1]] - a, mAt[Tri[t + 2]] - a); for (var c = 0; c < 3; c++) faces[Tri[t + c] - first] += n; }
                for (var i = 0; i < faces.Length; i++) { faces[i] = faces[i].Unit; if (faces[i].Length < 0.5f) faces[i] = faces[Math.Max(0, i - Around)]; }   // where a ring lies on the one before it
                for (var i = 0; i < faces.Length; i++)
                {
                    var rim = i > last * Around; mAt[first + i] += faces[i] * (rim ? -Sunk : Thick); mPiece.Add(piece); mUnder.Add(under);
                    // Its edge is round: the light says so, and no more points.
                    var k = (i - 1) % Around; var aside = i > (last - 1) * Around ? (rings[last - 1][k] - rings[last - 2][k]).Unit : new P3(); mOut.Add((faces[i] + aside * (rim ? 2 : 0.5f)).Unit);
                }
                return first;
            }

            // From one patch to the other one, over the side of a limb. a, b: points on the first, c, d: on the second, beside b and a.
            public void Strip(int a, int b, int c, int d, P3 side, P3 next)
            {
                var first = mAt.Count; foreach (var (from, faces) in new[] { (a, side), (b, next), (c, next), (d, side) }) { mAt.Add(mAt[from]); mBy.Add(mBy[from]); mPiece.Add(mPiece[a]); mUnder.Add(-1); mOut.Add(faces); }
                Tri.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            // The suit with these on it. All of its own parts stay as they are.
            public Wounded On(BodyShape suit)
            {
                int n = suit.At.Length, more = mAt.Count, all = n + more; var s = new BodyShape { At = suit.At.Concat(mAt).ToArray(), Out = suit.Out.Concat(mOut).ToArray(), Side = new float[all * 4], Uv = new float[all * 2], Skin = new Skin(all), Piece = suit.Piece.Concat(mPiece).ToArray(), Under = suit.Under.Concat(mUnder).ToArray(),
                    Tri = suit.Tri.Concat(Tri.Select(i => i + n)).ToArray(), Pieces = suit.Pieces, Lump = suit.Lump, Parts = suit.Parts.Concat(new[] { new ShapePart { Name = "patch", Kind = SuitPart.Patch, Material = ShapePart.Grey, First = suit.Tri.Length, Count = Tri.Count } }).ToArray() };
                Array.Copy(suit.Side, s.Side, n * 4); Array.Copy(suit.Uv, s.Uv, n * 2); Array.Copy(suit.Skin.Bone, s.Skin.Bone, n * 4); Array.Copy(suit.Skin.Weight, s.Skin.Weight, n * 4);
                for (var i = 0; i < more; i++) { Flesh.Inside(mAt[i], s.Uv, n + i); Relief.Put(s.Side, n + i, mOut[i], P3.Right, 1); s.Skin.Pack(n + i, mBy[i], 0, Bones.All, null); }
                return new Wounded { Shape = s, Same = Enumerable.Repeat(true, suit.Parts.Length).ToArray() };
            }
        }
    }
}
