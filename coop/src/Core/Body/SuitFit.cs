// The Hab suit on the game's skeleton: which part of it takes its weights from where, and what is done about cloth that would poke through.
// How the rules were found: docs/design/player-rig.md, section 2. No Unity.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // One of the two meshes of the game's own body, standing as the suit does, with its bones as fixed numbers.
    public sealed class GameBody { public bool Arms; public P3[] At, Out; public Skin Skin; }

    public static class SuitFit
    {
        const float Armpit = 1.27f;         // metres above the ground: below this the sleeves hang apart from the ribs
        const float Sleeve = 0.35f;         // a piece that goes further to the side than this belongs to an arm
        const float Pads = 1.2f;            // above this such a piece is a shoulder pad
        const float Belt = 1.05f;           // what is worn above this follows the spine and not the pelvis
        const float Beside = 0.05f;         // the cloth follows a shoulder pad up to this far beside its edge, less and less
        const float Helmet = 1.60f;         // the game's body has a helmet of its own from here up, which must not take part
        const float OnArm = 0.15f;          // ribs may follow an arm by this much
        const float Buckle = 0.45f;         // pads and pouches up to this size don't bend
        const float Band = 0.25f;           // unless they lie on the cloth and are longer than this
        const int Lying = 15;               // a piece that covers this many points of the cloth lies on it. Those that do cover 24 or more, a buckle on a strap 9 at the most
        const float ArmpitFrom = 0.18f;     // the cloth this near to the armpit stretches most, so there the change from arm to chest is spread wider
        const int ArmpitRounds = 30;

        public const float PadAbove = 0.04f;    // a pad lies at most this far above the cloth it covers
        public const float SinkMost = 0.015f;   // cloth under a pad is pushed in by this much, less towards the pad's edge
        const float Slide = 0.028f;             // the two slide apart by up to this much, so where a pad lies higher the cloth can stay where it is
        public const float LeaveOut = 0.035f;   // cloth is left out where the pad's edge is further away than that, and as much more as one can look in under the edge

        // ---- The game's arms in the suit's sleeves

        // How far they have to turn from how the skin is bound to them. The right ones were found by fitting the fingertips into the glove. The suit's left arm hangs a little differently, by
        // up to 11 degrees at the hand. Its meshes are mirror images of the right ones, so its turns follow exactly from how those lie: with them each glove lies in its hand like the other.
        static readonly KeyValuePair<int, Q4>[] sArms =
        {
            new KeyValuePair<int, Q4>(Bones.RightShoulder, new Q4(-0.0217f, 0.0132f, -0.2394f, 0.9706f)), new KeyValuePair<int, Q4>(Bones.RightElbow, new Q4(0.1281f, 0.0603f, -0.2981f, 0.9440f)), new KeyValuePair<int, Q4>(Bones.RightHand, new Q4(0.1193f, 0.0981f, -0.2978f, 0.9420f)),
            new KeyValuePair<int, Q4>(Bones.LeftShoulder, new Q4(-0.0167f, -0.0125f, 0.2246f, 0.9742f)), new KeyValuePair<int, Q4>(Bones.LeftElbow, new Q4(0.1598f, -0.0933f, 0.2713f, 0.9445f)), new KeyValuePair<int, Q4>(Bones.LeftHand, new Q4(0.1661f, -0.1588f, 0.2438f, 0.9422f))
        };

        // at, turned: how the skin is bound to the game's bones, each of which comes after the one it hangs on. stood, stands: the same with the arms in the sleeves.
        public static void Lower(string[] names, int[] up, P3[] at, Q4[] turned, out P3[] stood, out Q4[] stands)
        {
            stood = new P3[at.Length]; stands = new Q4[at.Length]; var by = new Q4[at.Length];
            for (var i = 0; i < at.Length; i++)
            {
                by[i] = up[i] < 0 ? Q4.None : by[up[i]]; foreach (var a in sArms) if (names[i] == Bones.Names[a.Key]) by[i] = a.Value.Unit;
                stood[i] = up[i] < 0 ? at[i] : stood[up[i]] + by[up[i]] * (at[i] - at[up[i]]); stands[i] = (by[i] * turned[i]).Unit;
            }
        }

        // ---- The game's bones as fixed numbers

        // Its helper bones, which its own clips steer, give their weight to the bones they sit between. Each bone of the game: one or two of ours.
        public static int[][] Map(string[] names, int[] up)
        {
            var map = new int[names.Length][];
            for (var i = 0; i < names.Length; i++)
            {
                string on = null;
                if (names[i].EndsWith("_elbow_stretchtracker", StringComparison.Ordinal)) on = names[i].Replace("_elbow_stretchtracker", "_elbow");
                if (names[i].EndsWith("_collar_shoulder_track", StringComparison.Ordinal)) on = names[i].Replace("_collar_shoulder_track", "_shoulder");
                var bone = Bones.Of(on ?? names[i]);
                if (on != null && bone > 0) { map[i] = new[] { bone, Bones.Up[bone] }; continue; }
                var k = i; while (bone < 0 && k >= 0) { k = up[k]; if (k >= 0) bone = Bones.Of(names[k]); }
                map[i] = new[] { Math.Max(0, bone) };
            }
            return map;
        }

        // skin: with the game's bones, by their place in map.
        public static Skin Fixed(Skin skin, int[][] map)
        {
            var made = new Skin(skin.Bone.Length / 4); var sum = new float[Bones.All];
            for (var i = 0; i < skin.Bone.Length / 4; i++)
            {
                Array.Clear(sum, 0, sum.Length);
                for (var k = i * 4; k < i * 4 + 4; k++) if (skin.Weight[k] > 0) foreach (var b in map[skin.Bone[k]]) sum[b] += skin.Weight[k] / map[skin.Bone[k]].Length;
                if (!made.Pack(i, sum, 0, Bones.All, null)) throw new InvalidOperationException("a point of the game's body follows no bone");
            }
            return made;
        }

        // ---- Weights

        public static SuitPart Kind(string name)
        {
            if (Has(name, "Helmet")) return SuitPart.Helmet;
            if (Has(name, "Gloves")) return SuitPart.Gloves;
            if (Has(name, "Chestplate")) return SuitPart.Plate;
            if (Has(name, "Accesories") || Has(name, "Accessories")) return SuitPart.Pads;
            return SuitPart.Cloth;
        }
        static bool Has(string name, string part) { return name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }

        // Fills in Skin, Piece and Pieces of each part of the suit. body: the skeleton that it will hang on.
        public static void Weigh(IList<BodyShape> suit, IList<GameBody> game, Skeleton body)
        {
            Func<GameBody, int, bool> all = (g, i) => g.Arms || g.At[i].Y < Helmet, ribs = (g, i) => !g.Arms && g.At[i].Y < Helmet && ArmShare(g.Skin, i) < OnArm;
            SkinSource hand = Source(game, (g, i) => g.Arms), whole = Source(game, all), chest = Source(game, ribs), shoulder = Source(game, all, Worn), straps = Source(game, ribs, b => Worn(b) && !Bones.IsArm(b));
            var cloth = new List<KeyValuePair<BodyShape, Fabric>>(); var pads = new List<OnTop>();
            foreach (var s in suit)
            {
                var f = new Fabric(s.At, s.Tri); var piece = f.Pieces(); s.Piece = new int[piece.Length]; var number = new Dictionary<int, int>();
                for (var i = 0; i < piece.Length; i++) { if (!number.TryGetValue(piece[i], out var n)) number[piece[i]] = n = number.Count; s.Piece[i] = n; }
                s.Pieces = number.Count;

                float[] reach;
                switch (s.Parts[0].Kind)
                {
                    case SuitPart.Helmet: s.Skin = Skin.Stiff(s.At.Length, Bones.Head); break;
                    case SuitPart.Pack: s.Skin = Skin.Stiff(s.At.Length, Bones.Spine3); break;
                    case SuitPart.Gloves: s.Skin = SkinFit.Make(f, s.Out, i => hand, 0, 1); break;
                    case SuitPart.Plate: s.Skin = SkinFit.Make(f, s.Out, i => chest, 9, 1); break;
                    case SuitPart.Pads:
                        // Straps lie on the chest over the shoulder. If they followed the arm even a little, a raised one would fold them.
                        reach = f.Reach(); var on = new bool[s.At.Length]; for (var i = 0; i < on.Length; i++) on[i] = reach[i] > Sleeve && s.At[i].Y > Pads;
                        s.Skin = SkinFit.Make(f, s.Out, i => on[i] ? shoulder : straps, Buckle, 7); pads.Add(new OnTop { Shape = s, Fabric = f, Shoulder = on }); break;
                    default:
                        reach = f.Reach(Armpit);
                        s.Skin = SkinFit.Make(f, s.Out, i => s.At[i].Y >= Armpit ? whole : reach[i] > Sleeve ? hand : chest, 0, 10, ArmpitRounds, NearArmpit(f)); cloth.Add(new KeyValuePair<BodyShape, Fabric>(s, f)); break;
                }
                Glove.Weigh(s, f, body);
            }
            foreach (var p in pads) foreach (var c in cloth) { Follow(c.Key, c.Value, p); Lie(p, c.Key, c.Value); }
        }

        // What is worn on the suit. Shoulder: the points of the shoulder pads.
        sealed class OnTop { public BodyShape Shape; public Fabric Fabric; public bool[] Shoulder; }

        // The game's body has a helmet and no straps: its skin beside the neck turns with the head. What the suit wears on its shoulders doesn't.
        static bool Worn(int bone) { return bone < Bones.Neck1 || bone > Bones.Head; }

        // Some points of a shape that has its weights, for others to take them from.
        static SkinSource Some(BodyShape s, int[] points)
        {
            var skin = new Skin(points.Length); for (var i = 0; i < points.Length; i++) { Array.Copy(s.Skin.Bone, points[i] * 4, skin.Bone, i * 4, 4); Array.Copy(s.Skin.Weight, points[i] * 4, skin.Weight, i * 4, 4); }
            return new SkinSource(points.Select(i => s.At[i]).ToArray(), points.Select(i => s.Out[i]).ToArray(), skin);
        }

        // Points at one place move as one.
        static void Copy(Skin skin, int from, int to) { if (from == to) return; Array.Copy(skin.Bone, from * 4, skin.Bone, to * 4, 4); Array.Copy(skin.Weight, from * 4, skin.Weight, to * 4, 4); }

        // The cloth under a shoulder pad takes its weights from the pad. When each found its own, they came out up to a fifth apart where the chest turns into the arm,
        // and an arm across the chest pushed the cloth through the pad.
        static void Follow(BodyShape cloth, Fabric f, OnTop pads)
        {
            var from = Enumerable.Range(0, pads.Shoulder.Length).Where(i => pads.Shoulder[i]).ToArray(); if (from.Length == 0) return;
            var source = Some(pads.Shape, from); var over = new Cover(pads.Shape, i => pads.Shoulder[i]); var outward = Outward(f, i => cloth.Out[i]); var bare = new bool[f.Count];
            for (var n = 0; n < f.Count; n++) bare[n] = over.Above(f.At[f.First[n]], outward[n], PadAbove, out _) < 0;
            var far = f.Depth(bare, Beside); var sum = new float[Bones.All];
            for (var n = 0; n < f.Count; n++)
            {
                var much = 1 - far[n] / Beside; if (much <= 0) continue;
                Array.Clear(sum, 0, sum.Length); if (!source.Take(f.At[f.First[n]], outward[n], sum, 0)) continue;
                much = much * much * (3 - 2 * much); for (var b = 0; b < sum.Length; b++) sum[b] *= much;
                var o = f.First[n] * 4; for (var k = o; k < o + 4; k++) sum[cloth.Skin.Bone[k]] += cloth.Skin.Weight[k] * (1 - much);
                cloth.Skin.Pack(f.First[n], sum, 0, sum.Length, null);
            }
            for (var i = 0; i < f.Id.Length; i++) Copy(cloth.Skin, f.First[f.Id[i]], i);
        }

        // Below the armpits it is the other way round: a small piece that lies on the cloth itself, and not on a strap, takes its weights from there. The two thigh straps, the band down the belly
        // and the four discs beside it are such pieces. With weights of their own, a thigh strap sank into its leg when the other one went up, and the band came off the belt.
        static void Lie(OnTop pads, BodyShape cloth, Fabric f)
        {
            var s = pads.Shape; var over = new Cover(s, i => s.At[i].Y < Armpit); var outward = Outward(f, i => cloth.Out[i]); var covers = new int[s.Pieces];
            for (var n = 0; n < f.Count; n++) if (f.At[f.First[n]].Y < Armpit) { var piece = over.Above(f.At[f.First[n]], outward[n], PadAbove, out _); if (piece >= 0) covers[piece]++; }
            var g = pads.Fabric; var facing = Outward(g, i => s.Out[i]); SkinSource source = null; var sum = new float[Bones.All];
            foreach (var on in Enumerable.Range(0, g.Count).Where(n => covers[s.Piece[g.First[n]]] >= Lying).GroupBy(n => s.Piece[g.First[n]]))
            {
                Func<Func<P3, float>, float> wide = of => on.Max(n => of(g.At[g.First[n]])) - on.Min(n => of(g.At[g.First[n]])); var size = new P3(wide(p => p.X), wide(p => p.Y), wide(p => p.Z)).Length;
                if (size > Buckle || on.Any(n => s.At[g.First[n]].Y >= Armpit)) continue;
                source ??= Some(cloth, f.First); Array.Clear(sum, 0, sum.Length);
                foreach (var n in on) { if (size > Band) Array.Clear(sum, 0, sum.Length); if (source.Take(s.At[g.First[n]], facing[n], sum, 0) && size > Band) s.Skin.Pack(g.First[n], sum, 0, sum.Length, null); }
                if (size <= Band) foreach (var n in on) s.Skin.Pack(g.First[n], sum, 0, sum.Length, null);
            }
            for (var i = 0; i < g.Id.Length; i++) Copy(s.Skin, g.First[g.Id[i]], i);
        }

        // Where several points lie at one place, each has its own idea of outward. This is what they have in common.
        static P3[] Outward(Fabric f, Func<int, P3> facing)
        {
            var o = new P3[f.Count]; for (var i = 0; i < f.Id.Length; i++) o[f.Id[i]] += facing(i);
            for (var n = 0; n < o.Length; n++) o[n] = o[n].Unit;
            return o;
        }

        static float ArmShare(Skin skin, int point)
        {
            var share = 0f; for (var k = point * 4; k < point * 4 + 4; k++) if (Bones.IsArm(skin.Bone[k])) share += skin.Weight[k];
            return share;
        }

        static float[] NearArmpit(Fabric f)
        {
            var much = new float[f.Count];
            for (var i = 0; i < f.Count; i++)
            {
                var p = f.At[f.First[i]]; var d = (new P3(Math.Abs(p.X), p.Y, p.Z) - new P3(0.2f, Armpit - 0.02f, -0.05f)).Length;
                var t = Math.Max(0, 1 - d / ArmpitFrom); much[i] = t * t * (3 - 2 * t);
            }
            return much;
        }

        // follows: the bones that what is worn on top of the suit may follow. Null for the suit itself: all of them.
        static SkinSource Source(IList<GameBody> game, Func<GameBody, int, bool> keep, Func<int, bool> follows = null)
        {
            var at = new List<P3>(); var o = new List<P3>(); var from = new List<KeyValuePair<Skin, int>>();
            foreach (var g in game) for (var i = 0; i < g.At.Length; i++)
            {
                if (!keep(g, i)) continue;
                if (follows != null && !Enumerable.Range(i * 4, 4).Any(k => g.Skin.Weight[k] > 0 && follows(g.Skin.Bone[k]))) continue;   // skin that only follows the others would leave a buckle beside it without any bone
                at.Add(g.At[i]); o.Add(g.Out[i]); from.Add(new KeyValuePair<Skin, int>(g.Skin, i));
            }
            if (at.Count == 0) throw new InvalidOperationException("the game's body isn't where it was expected");
            var skin = new Skin(at.Count);
            for (var i = 0; i < from.Count; i++)
            {
                Skin s = from[i].Key; int p = from[i].Value * 4; var total = 0f;
                for (var k = 0; k < 4; k++)
                {
                    var bone = s.Bone[p + k]; if (follows != null && !follows(bone)) continue;
                    // A strap on the chest would follow five bones with the pelvis, and only four fit: here one would be dropped and there another, which tore it.
                    if (follows != null && bone == Bones.Pelvis && at[i].Y > Belt) bone = Bones.Spine1;
                    skin.Bone[i * 4 + k] = bone; total += skin.Weight[i * 4 + k] = s.Weight[p + k];
                }
                for (var k = 0; k < 4 && total > 0; k++) skin.Weight[i * 4 + k] /= total;
            }
            return new SkinSource(at.ToArray(), o.ToArray(), skin);
        }

        // ---- Cloth under pads

        // Only at the shoulders the cloth moves like the pad. Elsewhere each layer finds its weights for itself, so they slide over each other when a knee bends, and the cloth comes through. It is pushed in under
        // the pads' edges, where nobody can see that, and marked where it lies so deep under one that it needn't be drawn. Call this on the whole suit.
        public static void Tuck(BodyShape body)
        {
            var over = new Cover(body);
            // The cloth's own points and triangles, from however many parts.
            var into = new Dictionary<int, int>(); var from = new List<int>(); var tri = new List<int>();
            foreach (var part in body.Parts.Where(p => p.Kind == SuitPart.Cloth)) for (var t = part.First; t < part.First + part.Count; t++)
            {
                if (!into.TryGetValue(body.Tri[t], out var n)) { into[body.Tri[t]] = n = from.Count; from.Add(body.Tri[t]); }
                tri.Add(n);
            }
            if (from.Count == 0) return;
            var f = new Fabric(from.Select(i => body.At[i]).ToArray(), tri.ToArray());
            var outward = Outward(f, i => body.Out[from[i]]);
            var pad = new int[f.Count]; var inside = new bool[f.Count]; var gap = new float[f.Count];
            for (var n = 0; n < f.Count; n++) { pad[n] = over.Above(f.At[f.First[n]], outward[n], PadAbove, out gap[n]); inside[n] = pad[n] >= 0; }
            var depth = f.Depth(inside, LeaveOut + PadAbove + SinkMost);
            for (var i = 0; i < from.Count; i++)
            {
                var n = f.Id[i]; if (!inside[n]) continue;
                var sink = Math.Min(Math.Min(SinkMost, depth[n] * 0.6f), Math.Max(0, Slide - gap[n]));
                body.At[from[i]] -= outward[n] * sink;
                if (depth[n] >= LeaveOut + gap[n] + sink) body.Under[from[i]] = pad[n];
            }
        }

        // Finds the pad that lies over a point.
        sealed class Cover
        {
            const float Cell = 0.03f;
            readonly BodyShape mBody; readonly Dictionary<long, List<int>> mCells = new Dictionary<long, List<int>>();

            // only: the points of the pads that count. Null for all of them.
            public Cover(BodyShape body, Func<int, bool> only = null)
            {
                mBody = body;
                foreach (var p in body.Parts)
                {
                    if (p.Kind != SuitPart.Pads && p.Kind != SuitPart.Plate) continue;
                    for (var t = p.First; t < p.First + p.Count; t += 3)
                    {
                        if (only != null && !only(body.Tri[t])) continue;
                        P3 a = body.At[body.Tri[t]], b = body.At[body.Tri[t + 1]], c = body.At[body.Tri[t + 2]];
                        for (var x = C(Least(a.X, b.X, c.X)); x <= C(Largest(a.X, b.X, c.X)); x++) for (var y = C(Least(a.Y, b.Y, c.Y)); y <= C(Largest(a.Y, b.Y, c.Y)); y++) for (var z = C(Least(a.Z, b.Z, c.Z)); z <= C(Largest(a.Z, b.Z, c.Z)); z++)
                        {
                            var k = Key(x, y, z);
                            if (!mCells.TryGetValue(k, out var list)) mCells[k] = list = new List<int>(8);
                            list.Add(t);
                        }
                    }
                }
            }

            static float Least(float a, float b, float c) { return Math.Min(a, Math.Min(b, c)); }
            static float Largest(float a, float b, float c) { return Math.Max(a, Math.Max(b, c)); }
            static int C(float v) { return (int)Math.Floor(v / Cell); }
            static long Key(int x, int y, int z) { return ((long)(x + 4096) << 40) + ((long)(y + 4096) << 20) + (z + 4096); }

            // The piece of the nearest pad's outside that a line from p outward meets, and how far away that is. -1 when there is none.
            public int Above(P3 p, P3 outward, float far, out float gap)
            {
                const float Behind = 0.004f;   // where the two already cut into each other, the pad begins a little below the cloth
                const float Edge = -0.0001f;   // a line through the edge between two triangles meets at least one of them
                var from = p - outward * Behind; var to = p + outward * far; var best = far + Behind; var piece = -1;
                for (var x = C(Math.Min(from.X, to.X)); x <= C(Math.Max(from.X, to.X)); x++) for (var y = C(Math.Min(from.Y, to.Y)); y <= C(Math.Max(from.Y, to.Y)); y++) for (var z = C(Math.Min(from.Z, to.Z)); z <= C(Math.Max(from.Z, to.Z)); z++)
                {
                    if (!mCells.TryGetValue(Key(x, y, z), out var list)) continue;
                    foreach (var t in list)
                    {
                        int i = mBody.Tri[t], j = mBody.Tri[t + 1], k = mBody.Tri[t + 2];
                        if (P3.Dot(mBody.Out[i] + mBody.Out[j] + mBody.Out[k], outward) <= 0) continue;   // the pad's inside
                        P3 a = mBody.At[i], u = mBody.At[j] - a, v = mBody.At[k] - a; var n = P3.Cross(u, v);
                        var facing = P3.Dot(n, outward); if (Math.Abs(facing) < 1e-12f) continue;         // seen edge on
                        var d = from - a; var away = -P3.Dot(d, n) / facing; if (away < 0 || away >= best) continue;
                        // Is the point where the line meets the triangle's plane inside the triangle?
                        var c = P3.Cross(d, outward); float s = P3.Dot(v, c) / -facing, r = P3.Dot(u, c) / facing;
                        if (s < Edge || r < Edge || s + r > 1 - Edge) continue;
                        best = away; piece = mBody.Piece[i];
                    }
                }
                gap = Math.Max(0, best - Behind); return piece;
            }
        }
    }
}
