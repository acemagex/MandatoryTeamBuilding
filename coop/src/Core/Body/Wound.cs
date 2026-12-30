// What a hole or a cut does to a body: from one resting suit to another one, or to two. No Unity, any thread.
// The result is always a resting suit on the same bones. So a wounded body is a body like any other: it moves, is seen from inside, and can be cut again.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class Wounded
    {
        public BodyShape Shape;   // its Lump says which bones it has, and which of them hang together
        public bool[] Same;       // for each part that the suit had before: nothing about it has changed, so its mesh can stay
    }

    public static class Wound
    {
        const float Smallest = 0.005f;   // metres: the radius of a hole. Dividing the skin for a smaller one takes too long
        const float Bare = 0.05f;        // metres: this near to a cut, cloth that was hidden under a pad is drawn again, as one can now see under it

        // ---- A hole: on the resting suit, so it comes out the same on every PC, whatever pose each one shows.

        // The line is given as the bone sees it, in the body's axes and from the bone's joint; for a finger as the hand does. Seen works that out. It goes right through, but only through the limb with that bone:
        // the arms hang beside the trunk here, wherever they were when the shot fell. Null when it misses.
        public static Wounded Hole(Skeleton body, BodyShape suit, int bone, P3 start, P3 along, float radius)
        {
            bone = Bones.Worked(bone); if (!(radius >= Smallest) || !suit.Has(bone)) return null;   // as Seen has it
            var from = body.SkinAt[bone] + body.SkinTurned[bone] * start; var way = (body.SkinTurned[bone] * along).Unit; if (!(way.Length > 0.5f)) return null;
            suit = Finer(suit, from, way, radius, Bones.Limb(bone));
            var half = Slicer.Hole(suit.At, suit.Tri, from, way, radius, Touches(suit, Bones.Limb(bone)), Starts(suit), Inner(suit));
            return half.Cut ? Dress(suit, half, null, null, null, null, null) : null;
        }

        // Which points follow this limb, if only a little.
        internal static bool[] Touches(BodyShape suit, int limb)
        {
            var may = new bool[suit.At.Length];
            for (var i = 0; i < may.Length * 4; i++) if (suit.Skin.Weight[i] > 0.05f && Bones.Limb(suit.Skin.Bone[i]) == limb) may[i / 4] = true;
            return may;
        }

        // A hole begins where a corner of a triangle lies inside it. The plates have triangles larger than a hole, and it would miss them. So what is
        // near the line is divided first, until it is smaller than the hole. The surface stays the same.
        static BodyShape Finer(BodyShape suit, P3 from, P3 way, float radius, int limb)
        {
            var most = radius * 0.6f; var n = suit.At.Length; var at = new List<P3>(suit.At); var may = new List<bool>(Touches(suit, limb)); var mix = new List<KeyValuePair<int, int>>();
            // A seam in the picture has two points at the same place. Both sides of it have to be divided at the same places, or it opens when the joint bends. So
            // places are numbered too, and middles has every pair of places with a new one between them.
            var spots = new Dictionary<long, int>(n); var spot = new List<int>(n); foreach (var p in suit.At) { var key = Slicer.Spot(p); if (!spots.TryGetValue(key, out var number)) spots[key] = number = spots.Count; spot.Add(number); }
            var places = spots.Count; var middles = new Dictionary<long, int>(); var made = new Dictionary<long, int>(); var todo = new Stack<int>();
            Func<int, int, long> pair = (i, j) => (long)Math.Min(i, j) << 32 | (uint)Math.Max(i, j);
            Func<int, int, int> middle = (i, j) =>
            {
                var key = pair(i, j); if (made.TryGetValue(key, out var m)) return m;
                made[key] = m = at.Count; at.Add((at[i] + at[j]) * 0.5f); may.Add(may[i] || may[j]); mix.Add(new KeyValuePair<int, int>(Math.Min(i, j), Math.Max(i, j)));
                var place = pair(spot[i], spot[j]); if (!middles.TryGetValue(place, out var there)) middles[place] = there = places++;
                spot.Add(there); return m;
            };
            Action<int, int, int> push = (i, j, k) => { todo.Push(k); todo.Push(j); todo.Push(i); };

            var small = new List<int>[suit.Parts.Length];
            for (var p = 0; p < small.Length; p++)
            {
                var was = suit.Parts[p]; var into = small[p] = new List<int>(was.Count);
                for (var t = was.First; t < was.First + was.Count; t += 3)
                {
                    push(suit.Tri[t], suit.Tri[t + 1], suit.Tri[t + 2]);
                    while (todo.Count > 0)
                    {
                        int a = todo.Pop(), b = todo.Pop(), c = todo.Pop();
                        if (may[a] || may[b] || may[c])
                        {
                            P3 x = at[a], y = at[b], z = at[c]; float xy = (y - x).Length, yz = (z - y).Length, zx = (x - z).Length; var longest = Math.Max(xy, Math.Max(yz, zx));
                            if (longest > most)
                            {
                                var centre = (x + y + z) * (1 / 3f); var along = Math.Max(0, P3.Dot(centre - from, way));
                                var size = Math.Max((x - centre).Length, Math.Max((y - centre).Length, (z - centre).Length));
                                if ((centre - from - way * along).Length < radius + size)
                                {
                                    if (longest == yz) { var s = a; a = b; b = c; c = s; } else if (longest == zx) { var s = c; c = b; b = a; a = s; }   // now a to b is the longest
                                    var m = middle(a, b); push(m, b, c); push(a, m, c);
                                    continue;
                                }
                            }
                        }
                        into.Add(a); into.Add(b); into.Add(c);
                    }
                }
            }
            if (mix.Count == 0) return suit;

            // Whoever shares an edge that was divided is divided there too.
            var tri = new List<int>(suit.Tri.Length + 300); var parts = new ShapePart[suit.Parts.Length];
            for (var p = 0; p < parts.Length; p++)
            {
                var was = suit.Parts[p]; var first = tri.Count;
                for (var t = 0; t < small[p].Count; t += 3)
                {
                    push(small[p][t], small[p][t + 1], small[p][t + 2]);
                    while (todo.Count > 0)
                    {
                        int a = todo.Pop(), b = todo.Pop(), c = todo.Pop(); var cut = false;
                        for (var k = 0; k < 3 && !cut; k++)
                        {
                            if (middles.ContainsKey(pair(spot[a], spot[b]))) { var m = middle(a, b); push(m, b, c); push(a, m, c); cut = true; }
                            else { var s = a; a = b; b = c; c = s; }
                        }
                        if (!cut) { tri.Add(a); tri.Add(b); tri.Add(c); }
                    }
                }
                parts[p] = was.At(first, tri.Count - first);
            }

            var all = at.Count; var finer = new BodyShape { At = at.ToArray(), Out = new P3[all], Side = new float[all * 4], Uv = new float[all * 2], Skin = new Skin(all), Piece = new int[all], Under = new int[all], Pieces = suit.Pieces, Tri = tri.ToArray(), Parts = parts, Lump = suit.Lump };
            Array.Copy(suit.Out, finer.Out, n); Array.Copy(suit.Side, finer.Side, n * 4); Array.Copy(suit.Uv, finer.Uv, n * 2); Array.Copy(suit.Piece, finer.Piece, n); Array.Copy(suit.Under, finer.Under, n);
            Array.Copy(suit.Skin.Bone, finer.Skin.Bone, n * 4); Array.Copy(suit.Skin.Weight, finer.Skin.Weight, n * 4);
            var sum = new float[Bones.All];
            for (var i = n; i < all; i++)
            {
                int a = mix[i - n].Key, b = mix[i - n].Value;
                Between(finer, a, b, 0.5f, finer, i); Relief.Put(finer.Side, i, finer.Out[i], P3.Mix(Side(finer, a), Side(finer, b), 0.5f), finer.Side[a * 4 + 3]); Mixed(finer.Skin, a, b, 0.5f, sum); finer.Skin.Pack(i, sum, 0, Bones.All, null);
            }
            return finer;
        }

        // Everything about a point on the way from a to b but its place, its relief and what it follows.
        static void Between(BodyShape suit, int a, int b, float t, BodyShape into, int i)
        {
            into.Out[i] = P3.Mix(suit.Out[a], suit.Out[b], t).Unit;
            into.Uv[i * 2] = suit.Uv[a * 2] + (suit.Uv[b * 2] - suit.Uv[a * 2]) * t; into.Uv[i * 2 + 1] = suit.Uv[a * 2 + 1] + (suit.Uv[b * 2 + 1] - suit.Uv[a * 2 + 1]) * t;
            into.Piece[i] = suit.Piece[a]; into.Under[i] = suit.Under[a] == suit.Under[b] ? suit.Under[a] : -1;
        }
        static P3 Side(BodyShape s, int i) { return new P3(s.Side[i * 4], s.Side[i * 4 + 1], s.Side[i * 4 + 2]); }

        // The same line in the world, as a bone sees it at this moment. For whoever decides about the hit.
        public static void Seen(BodyMotion body, int bone, P3 start, P3 along, out P3 from, out P3 way)
        {
            bone = Bones.Worked(bone); var back = (body.Turned * body.Joints.Turned(bone)).Back;
            from = back * (start - body.At(bone)); way = back * along;
        }

        // ---- Cut in two: on the body as it stands at that moment. Every PC must be told the same pose for this.

        // The plane is in the body's own space, and goes through everything it meets, so also through an arm that hangs beside the hips. The first half is what lies
        // further along normal than away. first: which bones go with it, from whoever decides; null works that out from the plane. Null when it misses, and when
        // one side would get no bone: that is a graze.
        public static Wounded[] InTwo(Skeleton body, BodyShape suit, BodyPose pose, P3 normal, float away, bool[] first = null)
        {
            var length = normal.Length; if (!(length > 0.001f)) return null; normal *= 1 / length; away /= length;
            var joints = new Joints(body); joints.Set(pose); var bend = new Bend(joints);
            bend.Skin(suit, out var at, out var outward); var side = new float[at.Length]; for (var i = 0; i < side.Length; i++) side[i] = P3.Dot(at[i], normal) - away;
            joints.All(out var bones, out var turned);
            return Parted(suit, at, side, normal, away, Halves(joints, normal, away, first), bones, bend, outward, new CutPlane(normal, away, bones, turned, bend));
        }

        // Which bones go with the first half: those whose middle lies on that side.
        public static bool[] Sides(Joints pose, P3 normal, float away)
        {
            return Halves(pose, normal, away, Middles(pose).Select(at => P3.Dot(at, normal) > away).ToArray());
        }

        // The same, or as somebody else has decided: for the 53 bones that a message can name. The skin of a forearm always goes with it.
        internal static bool[] Halves(Joints pose, P3 normal, float away, bool[] first)
        {
            if (first == null) return Sides(pose, normal, away);
            var all = new bool[Bones.All]; Array.Copy(first, all, Bones.Count); all[Bones.LeftTwist] = first[Bones.LeftElbow]; all[Bones.RightTwist] = first[Bones.RightElbow]; return all;
        }

        internal static P3[] Middles(Joints pose)
        {
            pose.All(out var at, out _); var middle = new P3[Bones.All];
            for (var i = 0; i < Bones.All; i++)
            {
                var next = i == Bones.Spine3 ? Bones.Neck1 : Array.IndexOf(Bones.Up, i);   // the first that hangs on it
                // At the end of a limb there is none: then as far again as half of the last one. The head reaches above its joint too.
                middle[i] = i == Bones.Pelvis ? at[i] : i == Bones.Head ? pose.Eyes : next >= 0 ? P3.Mix(at[i], at[next], 0.5f) : at[i] + (at[i] - at[Bones.Up[i]]) * 0.5f;
            }
            return middle;
        }

        // ---- Torn off, at joints: on the resting suit, so the pieces can also be made before anyone needs them

        public static readonly int[] Tears = { Bones.Spine1, Bones.Neck1, Bones.LeftShoulder, Bones.RightShoulder, Bones.LeftElbow, Bones.RightElbow, Bones.LeftHip, Bones.RightHip, Bones.LeftKnee, Bones.RightKnee };

        // The first piece is the one with the pelvis, if this suit has it. A joint that isn't there any more is passed over. Null when nothing comes off.
        public static List<Wounded> Torn(Skeleton body, BodyShape suit, IEnumerable<int> joints)
        {
            var pieces = new List<Wounded> { new Wounded { Shape = suit, Same = suit.Parts.Select(p => true).ToArray() } };
            foreach (var joint in joints)
            {
                var k = Array.IndexOf(Tears, joint) < 0 ? -1 : pieces.FindIndex(p => p.Shape.Has(joint) && p.Shape.Has(Bones.Up[joint])); if (k < 0) continue;
                var two = Tear(body, pieces[k].Shape, joint); if (two == null) continue;
                foreach (var one in two) one.Same = pieces[k].Same.Select((same, p) => same && one.Same[p]).ToArray();
                pieces[k] = two[1]; pieces.Add(two[0]);
            }
            return pieces.Count > 1 ? pieces : null;
        }

        // The first half is what comes off. The plane goes through the joint, half way between how the two bones beside it lie: at the hip that is along the groin.
        static Wounded[] Tear(Skeleton body, BodyShape suit, int joint)
        {
            var at = body.SkinAt; var up = Bones.Up[joint]; var here = at[joint]; var normal = ((here - at[up]).Unit + (at[Array.IndexOf(Bones.Up, joint)] - here).Unit).Unit;
            var off = new bool[Bones.All]; for (var i = 1; i < off.Length; i++) off[i] = i == joint || off[Bones.Up[i]];
            // Only the skin of those two bones is cut, and only near the joint. All else goes where its bone goes: a plane through the elbow would meet the trunk too.
            var width = joint == Bones.Spine1 ? 1 : joint == Bones.LeftHip || joint == Bones.RightHip ? 0.18f : joint == Bones.LeftKnee || joint == Bones.RightKnee || joint == Bones.LeftElbow || joint == Bones.RightElbow ? 0.14f : 0.16f;
            var side = new float[suit.At.Length];
            for (var i = 0; i < side.Length; i++)
            {
                var bone = suit.Skin.Bone[i * 4]; if (bone >= Bones.Count) bone = Bones.Up[bone]; var d = suit.At[i] - here;
                side[i] = (bone == joint || bone == up) && d.Across(normal).Length < width ? P3.Dot(d, normal) : off[bone] ? 1 : -1;
            }
            return Parted(suit, suit.At, side, normal, P3.Dot(here, normal), off, at, null, null, new CutPlane(normal, P3.Dot(here, normal), at, body.SkinTurned, null));
        }

        // ---- A limb off, of someone who lives on: at any place from the hand to below the shoulder, and from the foot to below the hip. On the resting suit too.
        // The bone that the cut goes through is in both pieces: the skin goes on following it, on the stump and on what comes off. So the same limb can be cut again further up.

        public const float AtShoulder = 0.08f, AtHip = 0.10f;    // metres from the joint. Nearer to the body than this there is no limb to lose: that cut is deadly
        const float AtAnkle = 0.05f;                             // metres above that joint: further down, the whole foot comes off, with its heel and instep
        const float HalfArm = 0.07f, HalfLeg = 0.10f;            // metres from the middle of a limb to its skin, at its top
        public const float Steepest = 45;                        // degrees away from straight across. These three are how far the dials may go
        const float Even = 0.01f;                                // share: this near to half and half, skin stays with the body. An older cut's edge is exactly there, and mustn't come off once more
        const float Around = 0.2f;                               // metres: further from the cut than this, skin goes where its bone goes

        // For whoever decides about the hit: makes the plane of a saw into one that takes off a limb. bone: the one that was hit; reached: the place nearest to the
        // body that the saw got to; normal: of its plane. Both as that bone sees them (Seen). What comes out is to be sent, and goes into Off on every PC: another
        // bone, now and then, and the plane in its space, with normal pointing at what comes off. False when that isn't a limb, or is too near to the body.
        // suit: the whole one, or as it is by now. It says how far the plane can lean before it meets skin of another bone.
        public static bool Across(Skeleton body, BodyShape suit, ref int bone, P3 reached, ref P3 normal, out float away)
        {
            away = 0; bone = Bones.Worked(bone); var top = TopOf(bone); if (top < 0) return false;
            P3 at = body.SkinAt[bone] + body.SkinTurned[bone] * reached, way = (body.SkinTurned[bone] * normal).Unit; if (!(way.Length > 0.5f) || !(reached.Length < 3)) return false;
            if (bone == top + 3) bone--;                         // the toes count as the foot
            var axis = Axis(body, bone, out var length); var along = Along(body, bone, axis, at, way);
            if (bone == top + 2 && Bones.IsLeg(bone) && along < length / 3) { bone--; at = body.SkinAt[bone + 1]; axis = Axis(body, bone, out length); along = length; }   // through the ankle: the whole foot, with its heel
            float limit = (Bones.IsLeg(bone) ? Dials.Cutters.Hip : Dials.Cutters.Shoulder) / 100, steepest = Dials.Cutters.Slant; if (bone == top && along < limit) return false;
            // Neither half fingers nor half toes: those stay together.
            along = Math.Max(0, Math.Min(bone == top + 2 ? length / 2 : bone == top + 1 && Bones.IsLeg(bone) ? length - AtAnkle : length, along));

            // How far it may be slanted. At the top less and less, or it would run into the trunk or the other leg. And what lies beside the limb's own line has to stay on its side.
            if (P3.Dot(way, axis) < 0) way = -way;
            var most = bone != top ? steepest : Math.Min(steepest, (float)Math.Atan((along - limit) / (Bones.IsLeg(bone) ? HalfLeg : HalfArm)) * Q4.Degrees);
            var slant = Math.Min(most, (float)Math.Acos(Math.Max(-1, Math.Min(1, P3.Dot(way, axis)))) * Q4.Degrees); var aside = way.Across(axis).Unit; var middle = body.SkinAt[bone] + axis * along;
            var far = Far(suit, bone, middle);
            for (; ; slant = Math.Max(0, slant - 3))
            {
                way = axis * (float)Math.Cos(slant / Q4.Degrees) + aside * (float)Math.Sin(slant / Q4.Degrees);
                if (slant <= 0 || (Clear(body, bone, top, middle, way) && far.All(d => P3.Dot(d, way) > 0))) break;
            }
            normal = body.SkinTurned[bone].Back * way; away = P3.Dot(normal, body.SkinTurned[bone].Back * (middle - body.SkinAt[bone])); return true;
        }

        // The shoulder or the hip that a bone hangs on. -1 for the trunk and the head.
        static int TopOf(int bone) { var limb = Bones.Limb(bone); return limb == 1 ? Bones.LeftHip : limb == 2 ? Bones.RightHip : limb == 3 ? Bones.LeftShoulder : limb == 4 ? Bones.RightShoulder : -1; }

        // Where a bone of a limb points in the resting suit, and how long it is. A hand: to the knuckle of its middle finger.
        internal static P3 Axis(Skeleton body, int bone, out float length)
        {
            var way = body.SkinAt[bone == Bones.LeftHand || bone == Bones.RightHand ? bone + 4 : bone + 1] - body.SkinAt[bone]; length = way.Length; return way.Unit;
        }

        // How far along the bone a plane crosses its middle. One that runs along the limb doesn't: there it is the place that was reached.
        static float Along(Skeleton body, int bone, P3 axis, P3 at, P3 way)
        {
            var lean = P3.Dot(way, axis); var d = at - body.SkinAt[bone]; return Math.Abs(lean) > 0.7f ? P3.Dot(d, way) / lean : P3.Dot(d, axis);
        }

        // The toes stand out from a shin and the thumb from a hand: they have to come off with it. And a cut through the foot has to miss the shin above it.
        static bool Clear(Skeleton body, int bone, int top, P3 middle, P3 way)
        {
            Func<int, float> beyond = b => P3.Dot(body.SkinAt[b] - middle, way);
            if (Bones.IsLeg(bone)) return bone == top + 1 ? beyond(top + 3) > 0.03f : bone != top + 2 || beyond(top + 1) < -0.03f;
            return bone != top + 1 || (beyond(top + 2 + 13) > 0.01f && beyond(top + 2 + 7) > 0.01f);   // the thumb's root, and the little finger's knuckle
        }

        // The skin of the limb's other bones that is so far from the cut that Off sends it where its bone goes. It has to be on that side of the plane, or it is
        // parted beside it: a strip of the shin would come off with a foot. As seen from the middle, and turned around where it stays.
        static List<P3> Far(BodyShape suit, int bone, P3 middle)
        {
            var far = new List<P3>(); var goes = Goes(bone); var limb = Bones.Limb(bone);
            for (var i = 0; i < suit.At.Length; i++) { var b = suit.Skin.Bone[i * 4]; if (goes[b] == 0 || Bones.Limb(b) != limb) continue; var d = suit.At[i] - middle; if (d.Length > Around * 0.9f) far.Add(d * goes[b]); }
            return far;
        }

        // For each bone: 1 when it comes off whole with a cut through this one, -1 when it stays, 0 for the one that is cut and the one that turns its skin.
        internal static int[] Goes(int bone)
        {
            var goes = new int[Bones.All];
            for (var i = 0; i < goes.Length; i++) { var up = i == 0 ? -1 : Bones.Up[i]; goes[i] = i == bone || (up == bone && i >= Bones.Count) ? 0 : up == bone || (up >= 0 && goes[up] > 0) ? 1 : -1; }
            return goes;
        }

        // The first piece is what comes off, the second one who lives on. Null when nothing does: that limb is gone already, or it is no cut that Across would have made.
        public static Wounded[] Off(Skeleton body, BodyShape suit, int bone, P3 normal, float away)
        {
            if (!Stump(body, bone, normal, away, out var middle) || !suit.Has(bone)) return null;
            var way = (body.SkinTurned[bone] * normal).Unit; middle = body.SkinAt[bone] + body.SkinTurned[bone] * middle;
            var goes = Goes(bone); var limb = Bones.Limb(bone); float[] side = new float[suit.At.Length], also = new float[suit.At.Length];
            for (var i = 0; i < side.Length; i++)
            {
                // The arms hang beside the trunk here, and the legs beside each other: only the limb's own skin comes off. Where one cloth goes on from the limb to the body, that
                // ends where it follows both the same, also in the middle of a triangle. Whole triangles on either side would leave teeth, as they are large, and no lid fills those.
                var share = 0f; for (var k = i * 4; k < i * 4 + 4; k++) if (Bones.Limb(suit.Skin.Bone[k]) == limb) share += suit.Skin.Weight[k];
                also[i] = Math.Abs(share - 0.5f) < Even ? -1e-6f : share - 0.5f;
                var follows = suit.Skin.Bone[i * 4]; var d = suit.At[i] - middle; side[i] = goes[follows] == 0 || d.Length < Around || Bones.Limb(follows) != limb ? P3.Dot(d, way) : goes[follows];
            }
            var half = Slicer.Cut(suit.At, suit.Tri, side, way, P3.Dot(middle, way), null, Starts(suit), Closings(suit), also, Inner(suit)); if (!half[0].Cut || half[0].Skin.Count == 0 || half[1].Skin.Count == 0) return null;
            var plane = new CutPlane(way, P3.Dot(middle, way), body.SkinAt, body.SkinTurned, null);
            return half.Select((h, k) =>
            {
                var own = new bool[Bones.All]; for (var i = 0; i < own.Length; i++) own[i] = suit.Has(i) && goes[i] != (k == 0 ? -1 : 1);
                return Dress(suit, h, new Kin(own, body.SkinAt), null, null, own, plane);
            }).ToArray();
        }

        // The middle of the stump, as its bone sees it: blood and air come from there, along normal. On the piece that came off it is the same place, against normal.
        // False for a plane that doesn't go across that bone, and for a bone that isn't one of a limb: so it says whether a message can be right, before anything is done.
        public static bool Stump(Skeleton body, int bone, P3 normal, float away, out P3 at)
        {
            at = new P3(); if (bone < 0 || bone >= Bones.Count || Bones.IsFinger(bone)) return false; var top = TopOf(bone); if (top < 0 || bone > top + 2) return false;
            var axis = Axis(body, bone, out var length); axis = body.SkinTurned[bone].Back * axis; var size = normal.Length; var lean = P3.Dot(normal, axis);
            var along = lean > size * 0.6f && size > 0.001f ? away / lean : float.NaN; at = axis * along;
            return along >= (bone != top ? -0.01f : Bones.IsLeg(bone) ? AtHip - 0.01f : AtShoulder - 0.01f) && along <= length + 0.01f;
        }

        static int[] Starts(BodyShape s) { return s.Parts.Select(p => p.First).ToArray(); }
        static Closing[] Closings(BodyShape s) { return s.Parts.Select(p => p.Kind == SuitPart.Cloth || p.Kind == SuitPart.Gloves ? Closing.Lining : p.Kind == SuitPart.Flesh ? Closing.Wall : Closing.None).ToArray(); }
        static bool[] Inner(BodyShape s) { return s.Under.Contains(BodyShape.Inner) ? s.Under.Select(u => u == BodyShape.Inner).ToArray() : null; }

        // ---- The new suit

        // at: the suit as it stands. bones: where its joints are then. bend, outward: how that differs from resting, or null when it doesn't.
        static Wounded[] Parted(BodyShape suit, P3[] at, float[] side, P3 normal, float depth, bool[] first, P3[] bones, Bend bend, P3[] outward, CutPlane plane)
        {
            var own = new[] { new bool[Bones.All], new bool[Bones.All] };
            for (var i = 0; i < Bones.All; i++) if (suit.Has(i)) own[first[i] ? 0 : 1][i] = true;
            if (!own[0].Contains(true) || !own[1].Contains(true)) return null;
            var limb = new int[at.Length]; for (var i = 0; i < limb.Length; i++) limb[i] = Bones.Limb(suit.Skin.Bone[i * 4]);
            var half = Slicer.Cut(at, suit.Tri, side, normal, depth, limb, Starts(suit), Closings(suit), null, Inner(suit)); if (half[0].Skin.Count == 0 || half[1].Skin.Count == 0) return null;
            return new[] { Dress(suit, half[0], new Kin(own[0], bones), bend, outward, own[0], plane), Dress(suit, half[1], new Kin(own[1], bones), bend, outward, own[1], plane) };
        }

        // Which of a half's own bones hang together, and who takes over from a lost one. Skin that followed bones of two limbs, or of the other half, would
        // stretch between them like gum. So each point follows bones that hang together, or the nearest one along the body.
        internal sealed class Kin
        {
            const int Reach = 5;                               // bones along the body. What has none of its own that near is left out: fingertips without a finger, say
            public readonly int[] Group = new int[Bones.All];  // the same for bones that hang together, -1 for lost ones
            readonly int[][] mHeirs = new int[Bones.All][];    // for each lost bone the nearest own ones, all equally far along the body
            readonly P3[] mAt;

            public Kin(bool[] own, P3[] at)
            {
                mAt = at;
                for (var i = 0; i < Bones.All; i++) Group[i] = !own[i] ? -1 : i > 0 && own[Bones.Up[i]] ? Group[Bones.Up[i]] : i;
                for (var lost = 0; lost < Bones.All; lost++)
                {
                    if (own[lost]) continue;
                    var seen = new bool[Bones.All]; seen[lost] = true; var edge = new List<int> { lost }; mHeirs[lost] = new int[0];
                    for (var step = 0; step < Reach && mHeirs[lost].Length == 0 && edge.Count > 0; step++)
                    {
                        var next = new List<int>();
                        foreach (var from in edge) for (var i = 0; i < Bones.Count; i++) if (!seen[i] && (Bones.Up[i] == from || Bones.Up[from] == i)) { seen[i] = true; next.Add(i); }
                        mHeirs[lost] = next.Where(i => own[i]).ToArray(); edge = next;
                    }
                }
            }

            // Where a bone goes through a cut: of several, the one nearest to the middle of it. Null when none does, as beyond the hand.
            public P3? Through(P3 middle, P3 normal)
            {
                P3? best = null; var least = float.MaxValue;
                for (var i = 1; i < Bones.Count; i++)
                {
                    P3 from = mAt[Bones.Up[i]], way = mAt[i] - from; float a = P3.Dot(middle - from, normal), all = P3.Dot(way, normal); if (Math.Abs(all) < 1e-5f || a / all < 0 || a / all > 1) continue;
                    var p = from + way * (a / all); var d = (p - middle).Length; if (d < least) { least = d; best = p; }
                }
                return best;
            }

            // Of several, the one nearest to the point: the knees are equally far from the pelvis. -1 when there is none.
            public int Heir(int lost, P3 point)
            {
                var best = -1; var least = float.MaxValue;
                foreach (var i in mHeirs[lost]) { var d = (mAt[i] - point).Length; if (d < least) { least = d; best = i; } }
                return best;
            }
        }

        // kin, own: for a piece of a body, its bones. Null for a hole, where all of them stay. plane: for the inside of what the cut lays open, or null for a hole.
        static Wounded Dress(BodyShape suit, Half half, Kin kin, Bend bend, P3[] outward, bool[] own, CutPlane plane)
        {
            int n = half.At.Count, c = half.CapAt.Count, all = n + c;
            var s = new BodyShape { At = new P3[all], Out = new P3[all], Side = new float[all * 4], Uv = new float[all * 2], Skin = new Skin(all), Piece = new int[all], Under = new int[all], Pieces = suit.Pieces + 1, Lump = suit.Lump };
            float[] sum = new float[Bones.All], much = new float[Bones.All]; bool[] changed = new bool[n], gone = new bool[all]; var edge = new List<int>();
            for (var i = 0; i < n; i++)
            {
                int a = half.From[i], b = half.To[i]; var t = half.Part[i]; var fresh = a != b;
                Between(suit, a, b, t, s, i);
                var lost = Follow(suit.Skin, a, b, t, half.At[i], kin, sum, much, s.Skin, i, out gone[i]);
                if (half.Lid[i] >= 0 && !gone[i]) edge.Add(i);
                changed[i] = fresh || lost;
                // At rest a new point lies on its old edge. Cut in a pose, it lies on the edge as that was posed, and so does one that now follows other
                // bones than it did: those are put where the bones, as they stand, will bring them back to exactly there.
                if (bend == null || !changed[i]) { s.At[i] = P3.Mix(suit.At[a], suit.At[b], t); Relief.Put(s.Side, i, s.Out[i], P3.Mix(Side(suit, a), Side(suit, b), t), suit.Side[a * 4 + 3]); continue; }
                var relief = P3.Mix(bend.Turned(suit.Skin, a, Side(suit, a)), bend.Turned(suit.Skin, b, Side(suit, b)), t);
                bend.Back(s.Skin, i, half.At[i], P3.Mix(outward[a], outward[b], t), relief, out s.At[i], out s.Out[i], out relief);
                Relief.Put(s.Side, i, s.Out[i], relief, suit.Side[a * 4 + 3]);
            }

            // What closes it follows the nearest edge of the skin on the same lid. A lining follows the skin it lies under.
            for (var i = 0; i < c; i++)
            {
                var p = half.CapAt[i]; var best = -1; var least = float.MaxValue; var k = n + i;
                var lined = i - (c - half.LiningOf.Count); if (lined >= 0) best = gone[half.LiningOf[lined]] ? -1 : half.LiningOf[lined];
                else foreach (var e in edge) { if (half.Lid[e] != half.CapLid[i]) continue; var d = half.At[e] - p; var dd = P3.Dot(d, d); if (dd < least) { least = dd; best = e; } }
                s.Piece[k] = suit.Pieces; s.Under[k] = lined >= 0 ? BodyShape.Inner : -1; Flesh.Inside(p, s.Uv, k);
                if (best < 0) { gone[k] = true; s.Skin.Weight[k * 4] = 1; s.Skin.Bone[k * 4] = Array.IndexOf(own, true); }
                else { Array.Copy(s.Skin.Bone, best * 4, s.Skin.Bone, k * 4, 4); Array.Copy(s.Skin.Weight, best * 4, s.Skin.Weight, k * 4, 4); }
                if (bend == null) { s.At[k] = p; s.Out[k] = half.CapOut[i]; } else bend.Back(s.Skin, k, p, half.CapOut[i], P3.Right, out s.At[k], out s.Out[k], out _);
                Relief.Put(s.Side, k, s.Out[k], P3.Right, 1);
            }
            // Each end has its bone in the middle and its rim outside.
            if (kin != null) foreach (var lid in Enumerable.Range(0, c - half.LiningOf.Count).GroupBy(i => half.CapLid[i]))
            {
                var points = lid.Select(i => half.CapAt[i]).ToArray(); var total = new P3(); foreach (var p in points) total += p; var facing = half.CapOut[lid.First()];
                Flesh.OnEnd(points, facing, kin.Through(total * (1f / points.Length), facing), s.Uv, lid.Select(i => n + i).ToArray());
            }
            var bared = Bared(suit, half, gone);
            for (var i = 0; i < n; i++)
            {
                if (s.Under[i] < 0) continue;
                if (bared[i]) { s.Under[i] = -1; changed[i] = true; continue; }
                foreach (var e in edge) if ((half.At[e] - half.At[i]).Length < Bare) { s.Under[i] = -1; changed[i] = true; break; }
            }

            var tri = new List<int>(half.Skin.Count + half.Cap.Count); var parts = new List<ShapePart>(); var same = new bool[suit.Parts.Length]; var tied = kin == null ? null : (int[])kin.Group.Clone();
            for (var p = 0; p < suit.Parts.Length; p++)
            {
                var was = suit.Parts[p]; int first = tri.Count, end = p + 1 < half.Starts.Count ? half.Starts[p + 1] : half.Skin.Count; same[p] = true;
                for (var t = half.Starts[p]; t < end; t += 3)
                {
                    int x = half.Skin[t], y = half.Skin[t + 1], z = half.Skin[t + 2]; if (gone[x] || gone[y] || gone[z]) continue;
                    tri.Add(x); tri.Add(y); tri.Add(z); same[p] &= !changed[x] && !changed[y] && !changed[z];
                    if (tied != null) { Tie(tied, s.Skin.Bone[x * 4], s.Skin.Bone[y * 4]); Tie(tied, s.Skin.Bone[y * 4], s.Skin.Bone[z * 4]); }
                }
                same[p] &= tri.Count - first == was.Count;
                parts.Add(was.At(first, tri.Count - first)); if (!same[p]) parts[p].Plane = null;   // an end that was cut through before its inside was ready stays plain
            }
            var flesh = tri.Count;
            for (var t = 0; t < half.Cap.Count; t += 3) if (!gone[n + half.Cap[t]] && !gone[n + half.Cap[t + 1]] && !gone[n + half.Cap[t + 2]]) for (var k = 0; k < 3; k++) tri.Add(n + half.Cap[t + k]);
            if (tri.Count > flesh) parts.Add(new ShapePart { Name = "flesh", Kind = SuitPart.Flesh, Material = -1, Plane = plane, First = flesh, Count = tri.Count - flesh });
            s.Tri = tri.ToArray(); s.Parts = parts.ToArray();
            if (tied != null) { s.Lump = new int[Bones.All]; for (var i = 0; i < Bones.All; i++) s.Lump[i] = tied[i] < 0 ? -1 : Top(tied, i); }
            return new Wounded { Shape = s, Same = same };
        }

        // Cloth deep under a pad isn't drawn. Where the pad went with the other half it has to be, or there is a hole: a strap around the armpit stays with the body, and the
        // sleeve below it doesn't. For each point of this half: whether the nearest place of its pad is gone.
        static bool[] Bared(BodyShape suit, Half half, bool[] gone)
        {
            const int Enough = 1000;   // points of a pad that are looked at: the large ones have thousands
            var n = half.At.Count; var bared = new bool[n]; var stays = new bool[suit.At.Length]; for (var i = 0; i < n; i++) if (half.From[i] == half.To[i] && !gone[i]) stays[half.From[i]] = true;
            var pads = new Dictionary<int, List<int>>(); foreach (var u in suit.Under) if (u >= 0 && !pads.ContainsKey(u)) pads[u] = new List<int>();
            if (pads.Count == 0) return bared;
            for (var i = 0; i < suit.At.Length; i++) if (pads.TryGetValue(suit.Piece[i], out var points)) points.Add(i);
            foreach (var u in pads.Keys.ToArray()) if (pads[u].All(i => stays[i])) pads.Remove(u);
            for (var i = 0; i < n; i++)
            {
                var a = half.From[i]; if (suit.Under[a] < 0 || !pads.TryGetValue(suit.Under[a], out var points)) continue;
                var least = float.MaxValue; for (var k = 0; k < points.Count; k += 1 + points.Count / Enough) { var d = suit.At[points[k]] - suit.At[a]; var dd = P3.Dot(d, d); if (dd < least) { least = dd; bared[i] = !stays[points[k]]; } }
            }
            return bared;
        }

        // Two bones whose skin is still in one piece belong together, although the bones between them went with the other half. Group names a bone, so it can be climbed.
        static int Top(int[] tied, int bone) { while (tied[bone] != bone) bone = tied[bone]; return bone; }
        static void Tie(int[] tied, int a, int b) { a = Top(tied, a); b = Top(tied, b); if (a != b) tied[Math.Max(a, b)] = Math.Min(a, b); }

        static void Mixed(Skin skin, int a, int b, float t, float[] sum)
        {
            Array.Clear(sum, 0, sum.Length);
            for (var k = 0; k < 4; k++) { sum[skin.Bone[a * 4 + k]] += skin.Weight[a * 4 + k] * (1 - t); sum[skin.Bone[b * 4 + k]] += skin.Weight[b * 4 + k] * t; }
        }

        // What a point follows from now on. True when it had to give up a bone. gone: there is nobody it could follow.
        static bool Follow(Skin skin, int a, int b, float t, P3 at, Kin kin, float[] sum, float[] much, Skin into, int point, out bool gone)
        {
            gone = false; var lost = false; var group = kin == null ? null : kin.Group;
            if (group != null) for (var k = 0; k < 4; k++) { int x = a * 4 + k, y = b * 4 + k, own = group[skin.Bone[a * 4]]; lost |= (skin.Weight[x] > 0 && (own < 0 || group[skin.Bone[x]] != own)) || (skin.Weight[y] > 0 && (own < 0 || group[skin.Bone[y]] != own)); }
            if (a == b && !lost) { Array.Copy(skin.Bone, a * 4, into.Bone, point * 4, 4); Array.Copy(skin.Weight, a * 4, into.Weight, point * 4, 4); return false; }
            Mixed(skin, a, b, t, sum);
            if (!lost) { into.Pack(point, sum, 0, Bones.All, null); return false; }

            // What a lost bone had goes to its heir. If it were only dropped, a piece above the belt with a few percent of a thigh would follow that alone once the spine is gone.
            for (var i = 0; i < Bones.All; i++) if (group[i] < 0 && sum[i] > 0) { var heir = kin.Heir(i, at); if (heir >= 0) sum[heir] += sum[i]; }
            Array.Clear(much, 0, much.Length); var best = -1;
            for (var i = 0; i < Bones.All; i++) if (group[i] >= 0 && sum[i] > 0) { much[group[i]] += sum[i]; if (best < 0 || much[group[i]] > much[best]) best = group[i]; }
            gone = best < 0; if (gone) { into.Bone[point * 4] = Array.FindIndex(group, g => g >= 0); into.Weight[point * 4] = 1; return true; }
            for (var i = 0; i < Bones.All; i++) if (group[i] != best) sum[i] = 0;
            into.Pack(point, sum, 0, Bones.All, null); return true;
        }
    }

    // What the graphics card does with the skin, on the processor: for one pose, there and back.
    public sealed class Bend
    {
        const int N = 12;   // numbers for each bone: three rows of three, then where to
        readonly float[] mBone = new float[Bones.All * N];
        readonly float[] mOne = new float[N];

        // drawn: for a suit that stands in for a piece it wasn't cut to (BodyPiece.Draw). Otherwise null.
        public Bend(Joints pose, Drawn[] drawn = null)
        {
            var body = pose.Body; pose.All(out var at, out var turned);
            for (var i = 0; i < Bones.All; i++)
            {
                var back = body.SkinTurned[i].Back; var d = drawn?[i]; var on = d == null ? i : d.On; Func<P3, P3> turn = way => turned[on] * (d == null ? back * way : d.Turn(back * way));
                P3 x = turn(P3.Right), y = turn(P3.Up), z = turn(P3.Ahead), to = at[on] + (d == null ? new P3() : turned[on] * d.At) - turn(body.SkinAt[i]);
                var o = i * N;
                mBone[o] = x.X; mBone[o + 1] = y.X; mBone[o + 2] = z.X; mBone[o + 3] = x.Y; mBone[o + 4] = y.Y; mBone[o + 5] = z.Y; mBone[o + 6] = x.Z; mBone[o + 7] = y.Z; mBone[o + 8] = z.Z;
                mBone[o + 9] = to.X; mBone[o + 10] = to.Y; mBone[o + 11] = to.Z;
            }
        }

        void Blend(Skin skin, int point)
        {
            var m = mOne; for (var k = 0; k < N; k++) m[k] = 0;
            for (var j = point * 4; j < point * 4 + 4; j++)
            {
                var w = skin.Weight[j]; if (w <= 0) continue;
                var o = skin.Bone[j] * N; for (var k = 0; k < N; k++) m[k] += mBone[o + k] * w;
            }
        }

        static P3 Turn(float[] m, P3 p) { return new P3(m[0] * p.X + m[1] * p.Y + m[2] * p.Z, m[3] * p.X + m[4] * p.Y + m[5] * p.Z, m[6] * p.X + m[7] * p.Y + m[8] * p.Z); }

        // The whole suit as it stands in this pose.
        public void Skin(BodyShape suit, out P3[] at, out P3[] outward)
        {
            var n = suit.At.Length; at = new P3[n]; outward = new P3[n];
            for (var i = 0; i < n; i++)
            {
                Blend(suit.Skin, i);
                at[i] = Turn(mOne, suit.At[i]) + new P3(mOne[9], mOne[10], mOne[11]); outward[i] = Turn(mOne, suit.Out[i]).Unit;
            }
        }

        // A direction on the skin, as it points in this pose.
        public P3 Turned(Skin skin, int point, P3 way) { Blend(skin, point); return Turn(mOne, way).Unit; }

        // Where a point has to rest so that this pose brings it here, and how what faces outward and runs along the skin here lies there. When its bones cancel each
        // other out there is no such place: then it follows the strongest alone.
        public void Back(Skin skin, int point, P3 at, P3 outward, P3 along, out P3 rest, out P3 faces, out P3 way)
        {
            Blend(skin, point); var m = mOne;
            P3 a = new P3(m[0], m[1], m[2]), b = new P3(m[3], m[4], m[5]), c = new P3(m[6], m[7], m[8]);
            P3 bc = P3.Cross(b, c), ca = P3.Cross(c, a), ab = P3.Cross(a, b); var size = P3.Dot(a, bc);
            if (Math.Abs(size) < 0.1f)
            {
                for (var k = 1; k < 4; k++) skin.Weight[point * 4 + k] = 0;
                skin.Weight[point * 4] = 1; Blend(skin, point);
                a = new P3(m[0], m[1], m[2]); b = new P3(m[3], m[4], m[5]); c = new P3(m[6], m[7], m[8]); bc = P3.Cross(b, c); ca = P3.Cross(c, a); ab = P3.Cross(a, b); size = P3.Dot(a, bc);
            }
            var d = at - new P3(m[9], m[10], m[11]);
            rest = (bc * d.X + ca * d.Y + ab * d.Z) * (1 / size); faces = ((bc * outward.X + ca * outward.Y + ab * outward.Z) * (1 / size)).Unit;
            way = ((bc * along.X + ca * along.Y + ab * along.Z) * (1 / size)).Unit;
        }
    }
}
