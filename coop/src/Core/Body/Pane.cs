// The visor of a helmet that is crushed (Crush.cs). It goes in with its frame (Flat.cs), and stays in it: all along its rim it lies as the frame there does. In between it is cracked from edge to edge into a few big
// pieces, as the glass of a car: they still hang together, lie a little deeper and at a slant to each other, and fold inwards where the helmet got shorter. Only a hard one has pieces missing, at the rim.
// It is still the same glass and mirrors. The visor that bursts from within is another one (VisorGlass.cs).
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public static partial class Crush
    {
        sealed partial class Work
        {
            sealed class Pane
            {
                public const float Fine = 0.014f;            // how long an edge may be: the glass is round, and folds
                const int Ways = 60;                         // places along the rim
                const float Holds = 0.03f;                   // metres from the rim: so far in it lies as the frame does, more and more loosely
                const float Behind = 0.045f, Fold = 0.075f;  // how far behind the glass it is dark, and how far on either side of a fold the glass goes in

                // A piece of it: how far in it lies, by where one is on the glass
                sealed class Facet { public Bit Bit; public float Is, X, Y, AtX, AtY; public float In(float x, float y) => Math.Max(0, Math.Min(0.02f, Is + X * (x - AtX) + Y * (y - AtY))); }

                readonly Work mOf; readonly Box mBox; readonly List<Facet> mFacets = new List<Facet>(); readonly List<int> mDark = new List<int>(); readonly Slab mHeld = new Slab();
                readonly P3 mMiddle, mIn, mX, mY; readonly float[] mFar = new float[Ways]; readonly P3[] mRim = new P3[Ways]; readonly (float Down, float A, float B)[] mFrame = new (float, float, float)[Ways]; Line mFold; float mFolds;

                public IEnumerable<Bit> Bits => mFacets.Select(f => f.Bit);
                // Pressed from the side, what lies behind the glass doesn't lie behind the shell beside it, and has to be put there (Sinks)
                public bool Sideways => Math.Abs(P3.Dot(mOf.mOutward, mX)) > 0.65f; public int Dark => mDark.Count;

                // Null when the face doesn't touch the glass.
                public static Pane Of(Work work, Box box, float might, Random dice)
                {
                    var its = box.Bits.Where(b => b.Pane && b.Tri.Count > 0).ToList(); if (its.Count == 0) return null; var deep = 0f;
                    foreach (var bit in its) { bit.Tri = work.Finer(bit.Tri, (a, b) => (work.mAt[a] - work.mAt[b]).Length > Fine); foreach (var i in work.Points(bit.Tri)) { work.Know(box, sStill, i); if (work.mZ[i] > work.mLevel - 0.05f) deep = Math.Max(deep, work.mFront[i] - work.mLevel); } }
                    return deep > 0.003f ? new Pane(work, box, its, deep, might, dice) : null;
                }

                Pane(Work work, Box box, List<Bit> its, float deep, float might, Random dice)
                {
                    mOf = work; mBox = box; P3 least = new P3(9, 9, 9), most = new P3(-9, -9, -9), sum = new P3();
                    foreach (var bit in its) foreach (var i in work.Points(bit.Tri)) { var p = work.mAt[i]; least = new P3(Math.Min(least.X, p.X), Math.Min(least.Y, p.Y), Math.Min(least.Z, p.Z)); most = new P3(Math.Max(most.X, p.X), Math.Max(most.Y, p.Y), Math.Max(most.Z, p.Z)); }
                    mMiddle = (least + most) * 0.5f; mIn = P3.Ahead * -1; mY = P3.Up; mX = P3.Right; foreach (var bit in its) for (var t = 0; t < bit.Tri.Count; t += 3) if (Outer(bit.Tri, t)) sum += P3.Cross(work.mAt[bit.Tri[t + 1]] - work.mAt[bit.Tri[t]], work.mAt[bit.Tri[t + 2]] - work.mAt[bit.Tri[t]]);
                    if (sum.Length > 1e-6f) { mIn = sum.Unit * -1; mY = P3.Up.Across(mIn).Unit; mX = P3.Cross(mY, mIn * -1); }
                    foreach (var bit in its) { for (var t = 0; t < bit.Tri.Count; t += 3) if (Outer(bit.Tri, t)) Put(mDark, bit.Tri[t], bit.Tri[t + 1], bit.Tri[t + 2]); mFacets.Add(new Facet { Bit = bit }); }
                    Rims(its); if (its.Count == 1) Cracks(deep, might, dice);
                }

                bool Outer(List<int> tri, int t) => P3.Dot(mOf.mOut[tri[t]] + mOf.mOut[tri[t + 1]] + mOf.mOut[tri[t + 2]], mIn) < 0.3f;
                (float X, float Y) On(int i) { var off = mOf.mAt[i] - mMiddle; return (P3.Dot(off, mX), P3.Dot(off, mY)); }

                // Where the rim is, and how the frame lies there
                void Rims(List<Bit> its)
                {
                    foreach (var bit in its) for (var t = 0; t < bit.Tri.Count; t++)
                    {
                        int a = bit.Tri[t], b = bit.Tri[t % 3 == 2 ? t - 2 : t + 1]; for (var k = 0; k < 4; k++) { var p = P3.Mix(mOf.mAt[a], mOf.mAt[b], k / 4f); var off = p - mMiddle; float x = P3.Dot(off, mX), y = P3.Dot(off, mY), far = (float)Math.Sqrt(x * x + y * y); var way = Way(x, y) % Ways; if (far > mFar[way]) { mFar[way] = far; mRim[way] = p; } }
                    }
                    var near = new float[Ways]; for (var w = 0; w < Ways; w++) near[w] = 9;
                    foreach (var bit in mBox.Bits) if (!bit.Pane && bit.Size >= Rigid) foreach (var i in mOf.Points(bit.Tri)) { var p = mOf.mAt[i]; for (var w = 0; w < Ways; w++) { var off = p - mRim[w]; var far = P3.Dot(off, off); if (far < near[w]) { near[w] = far; mFrame[w] = (bit.Slab.Down(P3.Dot(p, mOf.mU), P3.Dot(p, mOf.mV)), bit.Slab.ShoveA, bit.Slab.ShoveB); } } }
                }
                // What the glass mirrors is in its picture and in the way it faces. A piece that lies askew mirrors something else than the next one, so both jump at a crack (the picture: Goes). After the points have moved.
                public void Mirrors()
                {
                    foreach (var f in mFacets)
                    {
                        var all = mOf.Points(f.Bit.Tri); P3 sum = new P3(); foreach (var i in all) if (P3.Dot(mOf.mOut[i], mIn) < 0.1f) sum += mOf.mOut[i]; sum = sum.Unit; if (sum.Length < 0.5f) continue;
                        foreach (var i in all) { if (P3.Dot(mOf.mOut[i], mIn) >= 0.1f) continue; mOf.mOut[i] = P3.Mix(mOf.mOut[i], sum, 0.4f).Unit; }
                    }
                }
                static int Way(float x, float y) => (int)((Math.Atan2(y, x) / (2 * Math.PI) + 1) * Ways + 0.5f);
                float Loose(float x, float y)   // 0 at the rim, 1 where nothing holds it any more
                {
                    var way = (float)((Math.Atan2(y, x) / (2 * Math.PI) + 1) * Ways); int w = (int)way; var far = mFar[w % Ways] + (mFar[(w + 1) % Ways] - mFar[w % Ways]) * (way - w); return Soft01((far - (float)Math.Sqrt(x * x + y * y) - 0.004f) / Holds);
                }

                // ---- Its pieces

                void Cracks(float deep, float might, Random dice)
                {
                    // Pressed from above or from the side the glass gets shorter: there the first crack runs across that way, and the glass folds in along it
                    var along = mOf.mOutward.Across(mIn); float ax = P3.Dot(along, mX), ay = P3.Dot(along, mY), much = (float)Math.Sqrt(ax * ax + ay * ay); var first = true;
                    if (much > 0.5f)
                    {
                        var at = (mOf.mLevel - 0.035f - P3.Dot(mMiddle, mOf.mOutward)) / much; var slant = Any(dice, 4, 11) * (dice.Next(2) * 2 - 1) / Q4.Degrees; float x = ax / much, y = ay / much, c = (float)Math.Cos(slant), s = (float)Math.Sin(slant);
                        mFold = new Line { A = x * at, B = y * at, X = x * c - y * s, Y = x * s + y * c, Off = new Ragged(dice, 0.005f) }; mFolds = Math.Min(0.034f, 0.4f * deep) * Math.Min(1, much); first = !Crack(mFacets[0], mFold, 1);
                    }
                    // From the front it is a dome that is pushed in, so there is more glass than room for it
                    else if (deep > 0.006f) { mFold = Through(mFacets[0], dice, Any(dice, 10, 32)); mFolds = Math.Min(0.03f, 0.008f + 0.6f * deep); first = !Crack(mFacets[0], mFold, 1); }
                    var many = 2 + (int)(might * 2.01f) + (much > 0.5f && might > 0.3f ? 1 : 0); for (var n = first ? 0 : 1; n < many; n++) { var from = Largest(); if (from != null) Crack(from, Through(from, dice, Any(dice, 10, 32)), 1); }
                    foreach (var f in mFacets)
                    {
                        Middle(f); var way = Any(dice, 0, 6.283f); var tip = (float)Math.Tan(Mix(2.4f, 6.5f, might) * Any(dice, 0.6f, 1) / Q4.Degrees); f.Is = Any(dice, 0.001f, Mix(0.004f, 0.01f, might)); f.X = tip * (float)Math.Cos(way); f.Y = tip * (float)Math.Sin(way);
                    }
                    Missing(might, dice);
                    // Finer ones, each through one of the pieces. The two halves are still nearly one
                    for (var n = 2 + (int)(might * 4.01f); n > 0; n--)
                    {
                        var from = Largest(); if (from == null) break; var had = mFacets.Count; if (!Crack(from, Through(from, dice, Any(dice, 20, 50)), 2)) continue; var half = mFacets[had]; float x = half.X, y = half.Y; var was = from.In(from.AtX, from.AtY); Middle(half);
                        half.Is = was + x * (half.AtX - from.AtX) + y * (half.AtY - from.AtY); half.X = x + Any(dice, -0.03f, 0.03f); half.Y = y + Any(dice, -0.03f, 0.03f);
                    }
                }

                // At a hard one some bits at the rim are gone, each between two short cracks
                void Missing(float might, Random dice)
                {
                    var turn = Any(dice, 0, 6.283f); for (var n = (int)((might - 0.4f) * 3.4f); n > 0; n--, turn += Any(dice, 1.8f, 3))
                    {
                        float x = (float)Math.Cos(turn), y = (float)Math.Sin(turn), far = mFar[Way(x, y) % Ways], tip = far - Any(dice, 0.034f, 0.05f); Facet its = null; var least = 9f;
                        foreach (var f in mFacets) foreach (var i in mOf.Points(f.Bit.Tri)) { var on = On(i); float dx = on.X - x * (far - 0.02f), dy = on.Y - y * (far - 0.02f), off = dx * dx + dy * dy; if (off < least) { least = off; its = f; } }
                        Line Side(float by) { var a = turn + by; return new Line { A = x * tip, B = y * tip, X = (float)Math.Cos(a), Y = (float)Math.Sin(a), Off = new Ragged(dice, 0.003f) }; }
                        var had = mFacets.Count; if (its == null || !Crack(its, Side(Any(dice, 0.5f, 0.8f)), 1)) continue; var part = mFacets[had]; had = mFacets.Count; if (!Crack(part, Side(-Any(dice, 0.5f, 0.8f)), 1)) continue; var gone = mFacets[had]; mFacets.RemoveAt(had); mBox.Bits.Remove(gone.Bit);
                    }
                }

                bool Crack(Facet from, Line line, byte kind)
                {
                    mOf.mKind = kind; var its = mOf.Split(from.Bit, i => { var on = On(i); return line.At(on.X, on.Y); }, 0.009f); mOf.mKind = 1; if (its == null) return false;
                    mBox.Bits.Add(its); mFacets.Add(new Facet { Bit = its, Is = from.Is, X = from.X, Y = from.Y, AtX = from.AtX, AtY = from.AtY }); return true;
                }

                // Across the longer side of a piece, a bit askew
                Line Through(Facet f, Random dice, float askew)
                {
                    Range(f, out var x0, out var x1, out var y0, out var y1); var a = (x1 - x0 > y1 - y0 ? 0 : 1.5708f) + askew * (dice.Next(2) * 2 - 1) / Q4.Degrees; return new Line { A = Mix(x0, x1, Any(dice, 0.34f, 0.66f)), B = Mix(y0, y1, Any(dice, 0.34f, 0.66f)), X = (float)Math.Cos(a), Y = (float)Math.Sin(a), Off = new Ragged(dice, 0.005f) };
                }
                Facet Largest() { Facet best = null; var most = 0f; foreach (var f in mFacets) { var area = 0f; var tri = f.Bit.Tri; for (var t = 0; t < tri.Count; t += 3) area += P3.Cross(mOf.mAt[tri[t + 1]] - mOf.mAt[tri[t]], mOf.mAt[tri[t + 2]] - mOf.mAt[tri[t]]).Length; if (area > most) { most = area; best = f; } } return best; }
                void Middle(Facet f) { Range(f, out var x0, out var x1, out var y0, out var y1); f.AtX = (x0 + x1) / 2; f.AtY = (y0 + y1) / 2; }
                void Range(Facet f, out float x0, out float x1, out float y0, out float y1) { x0 = y0 = 9; x1 = y1 = -9; foreach (var i in f.Bit.Tri) { var on = On(i); x0 = Math.Min(x0, on.X); x1 = Math.Max(x1, on.X); y0 = Math.Min(y0, on.Y); y1 = Math.Max(y1, on.Y); } }

                // ---- Where it goes

                P3 Place(int i, out float loose, out float folds)
                {
                    mOf.Know(mBox, sStill, i); var p = mOf.mAt[i]; float all = 0, down = 0, a = 0, b = 0; for (var w = 0; w < Ways; w++) { var off = p - mRim[w]; var far = P3.Dot(off, off) + 2e-5f; var much = 1 / (far * far); all += much; down += much * mFrame[w].Down; a += much * mFrame[w].A; b += much * mFrame[w].B; }
                    mHeld.ShoveA = a / all; mHeld.ShoveB = b / all; var on = On(i); loose = Loose(on.X, on.Y); folds = mFold == null ? 0 : loose * mFolds * Math.Max(0, 1 - Math.Abs(mFold.At(on.X, on.Y)) / Fold);
                    return mOf.Back(mOf.Goes(new P3(mOf.mA[i], mOf.mB[i], mOf.mZ[i]), mOf.mFront[i], mOf.mLevel - down / all, mBox, mHeld, 0));
                }

                public void Goes()
                {
                    foreach (var f in mFacets) foreach (var i in mOf.Points(f.Bit.Tri)) { var on = On(i); mOf.To(i, Place(i, out var loose, out var folds) + mIn * (folds + loose * f.In(on.X, on.Y))); mOf.mUv[i * 2] += loose * f.X * 0.22f; mOf.mUv[i * 2 + 1] += loose * f.Y * 0.22f; }   // the picture on it too: see Mirrors
                    // What one sees where a piece is missing, and between two of them
                    var under = new Dictionary<int, int>(); foreach (var i in mDark) { if (!under.TryGetValue(i, out var n)) { var place = Place(i, out var loose, out var folds) + mIn * (0.005f + folds + loose * Behind); under[i] = n = mOf.Laid(i, mOf.mPieces); mOf.mAt[n] = place; } mOf.mHollow.Add(n); }
                    // And the back of the glass, or somebody who looks in at a slant sees out through it
                    under.Clear(); int Back(int i) { if (!under.TryGetValue(i, out var n)) { under[i] = n = mOf.Laid(i, mOf.mPieces); mOf.mAt[n] = mOf.mTo[i] + mIn * 0.0015f; mOf.mOut[n] = mOf.mOut[i] * -1; } return n; }
                    foreach (var f in mFacets) for (var t = 0; t < f.Bit.Tri.Count; t += 3) if (Outer(f.Bit.Tri, t)) Put(mOf.mHollow, Back(f.Bit.Tri[t]), Back(f.Bit.Tri[t + 2]), Back(f.Bit.Tri[t + 1])); mOf.mPieces++;
                }
            }
        }
    }
}
