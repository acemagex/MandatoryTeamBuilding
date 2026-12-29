// Offline tests of what is under the crosshair: where a straight line first meets a suit that stands in some way. The doll and its poses are those of CutTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("onsuit")]
        static void OnSuitGroup()
        {
            Test("a line ends on the first triangle that one sees, however the body stands", OnSuitFirst);
            Test("only the few triangles near the line are looked at", OnSuitFew);
            Test("the edge of an arm counts as much as its middle, and beside it nothing does", OnSuitEdge);
            Test("every PC finds the spot again, on a body that stands in another way", OnSuitAgain);
            Test("the hole comes where the beam was, on every PC", OnSuitHole);
            Test("a line goes through a hole, and not beside it", OnSuitThrough);
            Test("cloth under a pad isn't there, and what faces away isn't either", OnSuitHidden);
            Test("a spot names the hand for a finger and the foot for a toe", OnSuitNames);
        }

        static Moved[] MovedBy(BodyPose pose, out Q4[] turned)
        {
            var body = Person(); var joints = new Joints(body); joints.Set(pose); joints.All(out var at, out turned); var moved = new Moved[Bones.All];
            for (var b = 0; b < moved.Length; b++)
            {
                var turn = turned[b] * body.SkinTurned[b].Back; moved[b] = new Moved { Right = turn * P3.Right, Up = turn * P3.Up, Ahead = turn * P3.Ahead, At = at[b] - turn * body.SkinAt[b] };
            }
            return moved;
        }

        static Bend BentBy(BodyPose pose) { var joints = new Joints(Person()); joints.Set(pose); return new Bend(joints); }

        // Lines from 2 to 4 m away to somewhere in the body.
        static IEnumerable<KeyValuePair<P3, P3>> Lines(IList<P3> at, int count, int seed)
        {
            var random = new Random(seed);
            for (var n = 0; n < count; n++)
            {
                var way = Any(random); if (way.Length < 0.1f) continue;
                way = way.Unit; var to = at[random.Next(at.Count)] + Any(random) * 0.1f; yield return new KeyValuePair<P3, P3>(to - way * (2 + 2 * (float)random.NextDouble()), way);
            }
        }

        // The slow way, for all triangles of a suit that has been bent as a whole. inside: how far from the triangle's edges, as a share.
        static bool SlowMeets(P3 from, P3 way, P3 a, P3 b, P3 c, out double far, out double inside)
        {
            double abx = b.X - a.X, aby = b.Y - a.Y, abz = b.Z - a.Z, acx = c.X - a.X, acy = c.Y - a.Y, acz = c.Z - a.Z, px = (double)way.Y * acz - way.Z * acy, py = way.Z * acx - way.X * acz, pz = way.X * acy - way.Y * acx;
            var det = abx * px + aby * py + abz * pz; far = inside = 0; if (Math.Abs(det) < 1e-14) return false;
            double sx = from.X - a.X, sy = from.Y - a.Y, sz = from.Z - a.Z, u = (sx * px + sy * py + sz * pz) / det, qx = sy * abz - sz * aby, qy = sz * abx - sx * abz, qz = sx * aby - sy * abx, v = (way.X * qx + way.Y * qy + way.Z * qz) / det;
            far = (acx * qx + acy * qy + acz * qz) / det; inside = Math.Min(Math.Min(u, v), 1 - u - v); return inside >= -0.001;
        }

        // A trunk with triangles about as small as the real suit's. The doll's are so long that all runs of them are large.
        static BodyShape sFine;
        static BodyShape Fine()
        {
            var bones = new[] { Bones.Pelvis, Bones.Spine1, Bones.Spine2, Bones.Spine3 }; var at = Person().SkinAt;
            return sFine ?? (sFine = Tube(SuitPart.Cloth, bones.Select(b => at[b]).ToArray(), 0.14f, Along(at, bones), 128));
        }

        // Every frame in which a stinger is beside somebody gets longer when this goes up: in run 180 it was 4 to 6 ms.
        static void OnSuitFew()
        {
            var suit = Fine(); var aim = new SuitAim(suit, Person()); int looked = 0, lines = 0, most = 0;
            foreach (var pose in new[] { Person().Standing, Bending() })
            {
                var moved = MovedBy(pose, out _); BentBy(pose).Skin(suit, out var at, out _);
                foreach (var line in Lines(at, 100, 11)) { aim.Meets(moved, line.Key, line.Value, 10, out _); looked += aim.Looked; most = Math.Max(most, aim.Looked); lines++; }
            }
            Check(looked / lines < 200, "of " + suit.Tri.Length / 3 + " triangles a line is held against " + looked / lines + ", and at the most against " + most);
        }

        static void OnSuitFirst()
        {
            int hits = 0, misses = 0; var seed = 0;
            foreach (var suit in new[] { Doll(), Fine() }) foreach (var pose in new[] { Person().Standing, Hanging(), Bending() })
            {
                var aim = new SuitAim(suit, Person());
                var moved = MovedBy(pose, out _); BentBy(pose).Skin(suit, out var at, out _);
                foreach (var line in Lines(at, 150, ++seed))
                {
                    P3 from = line.Key, way = line.Value; var met = aim.Meets(moved, from, way, 10, out var spot); var there = false;
                    if (met) { hits++; Check((from + way * spot.Far - spot.Place).Length < 1e-4f, "the place isn't on the line"); } else misses++;
                    for (var t = 0; t < suit.Tri.Length; t += 3)
                    {
                        int a = suit.Tri[t], b = suit.Tri[t + 1], c = suit.Tri[t + 2]; if (!SlowMeets(from, way, at[a], at[b], at[c], out var far, out var inside)) continue;
                        if (met && Math.Abs(far - spot.Far) < 0.001) there = true;
                        if (inside > 0.001 && P3.Dot(P3.Cross(at[b] - at[a], at[c] - at[a]).Unit, way) < -0.02f) Check(met && far > spot.Far - 0.001, "the line meets a triangle after " + far.ToString("F3") + " m, and " + (met ? "ends after " + spot.Far.ToString("F3") : "goes by"));
                    }
                    Check(there == met, "it ends " + spot.Far.ToString("F3") + " m away, and there is nothing");
                }
            }
            Check(hits > 400 && misses > 40, hits + " hits and " + misses + " misses"); var doll = new SuitAim(Doll(), Person());
            Check(!doll.Meets(MovedBy(Person().Standing, out _), new P3(0, 1.3f, 3), P3.Ahead, 10, out _), "somebody behind the eyes is met"); Check(!doll.Meets(MovedBy(Person().Standing, out _), new P3(0, 1.3f, 3), -P3.Ahead, 2, out _), "out of reach is met");
        }

        static void OnSuitEdge()
        {
            // Across the middle of the left forearm, 5 cm thick on the doll. The shapes of a limp body count up to 60% of the way to the edge.
            var body = Person(); var aim = new SuitAim(Doll(), body); var moved = MovedBy(Hanging(), out _); P3 a = moved[Bones.LeftElbow].Put(body.SkinAt[Bones.LeftElbow]), b = moved[Bones.LeftHand].Put(body.SkinAt[Bones.LeftHand]);
            var along = (b - a).Unit; var way = P3.Cross(along, Math.Abs(along.X) < 0.8f ? P3.Right : P3.Up).Unit; var aside = P3.Cross(way, along).Unit; var middle = P3.Mix(a, b, 0.5f);
            foreach (var side in new[] { -1, 1 }) foreach (var share in new[] { 0, 0.5f, 0.7f, 0.9f })
            {
                Check(aim.Meets(moved, middle + aside * (0.05f * share * side) - way * 0.4f, way, 1, out var spot), "at " + share + " of the way to its edge the line goes by"); var off = spot.Place - middle; off = off.Across(along);
                Check(Math.Abs(off.Length - 0.05f) < 0.002f && P3.Dot(off, way) < 0, "at " + share + " it isn't on the near side of the arm, but " + off.Length.ToString("F3") + " m from its middle"); Check(Bones.Limb(spot.Bone) == Bones.Limb(Bones.LeftElbow), "it is on " + Bones.Names[spot.Bone]);
            }
            Check(!aim.Meets(moved, middle + aside * 0.052f - way * 0.4f, way, 0.6f, out _), "2 mm beside the arm something is met");
        }

        // How much of the second and the third corner a place on a triangle has.
        static void Shares(P3 p, P3 a, P3 b, P3 c, out float second, out float third)
        {
            P3 ab = b - a, ac = c - a, ap = p - a, whole = P3.Cross(ab, ac); var size = P3.Dot(whole, whole); second = P3.Dot(P3.Cross(ap, ac), whole) / size; third = P3.Dot(P3.Cross(ab, ap), whole) / size;
        }

        static void OnSuitAgain()
        {
            var suit = Doll(); var aim = new SuitAim(suit, Person()); Moved[] here = MovedBy(Hanging(), out _), there = MovedBy(Bending(), out _); BentBy(Hanging()).Skin(suit, out var at, out _); BentBy(Bending()).Skin(suit, out var other, out _); var count = 0; var worst = new Dictionary<int, float>();
            foreach (var line in Lines(at, 200, 7))
            {
                if (!aim.Meets(here, line.Key, line.Value, 10, out var spot)) continue;
                count++; Check((aim.Place(here, spot.Bone, spot.At) - spot.Place).Length < 0.003f, "on the same body it is somewhere else, on " + Bones.Names[spot.Bone]);
                // The slow way: the triangle that the line ends on here. On the other body the spot has the same share of its three corners, wherever those are by then. How far it is from the nearest corner says
                // nothing: the triangles that close the doll's trunk at the neck are 14 cm long, so a right spot can be 7 cm away from all of them.
                var expected = new P3(); var least = 0.001;
                for (var t = 0; t < suit.Tri.Length; t += 3)
                {
                    int a = suit.Tri[t], b = suit.Tri[t + 1], c = suit.Tri[t + 2]; if (!SlowMeets(line.Key, line.Value, at[a], at[b], at[c], out var far, out _) || Math.Abs(far - spot.Far) >= least || P3.Dot(P3.Cross(at[b] - at[a], at[c] - at[a]), line.Value) >= 0) continue;
                    least = Math.Abs(far - spot.Far); Shares(spot.Place, at[a], at[b], at[c], out var second, out var third); expected = other[a] * (1 - second - third) + other[b] * second + other[c] * third;
                }
                Check(least < 0.001, "the slow way finds no triangle there, on " + Bones.Names[spot.Bone]); var off = (aim.Place(there, spot.Bone, spot.At) - expected).Length; worst[spot.Bone] = Math.Max(off, worst.TryGetValue(spot.Bone, out var most) ? most : 0);
            }
            Check(count > 100, "only " + count + " lines met it"); Check(worst.Values.All(off => off < 0.003f), "metres from the same place of the suit, at most: " + string.Join(", ", worst.OrderByDescending(w => w.Value).Select(w => Bones.Names[w.Key] + " " + w.Value.ToString("F4"))));
        }

        static void OnSuitHole()
        {
            var suit = Doll(); var body = Person(); var aim = new SuitAim(suit, body); var moved = MovedBy(Bending(), out var turned); BentBy(Bending()).Skin(suit, out var at, out _); int count = 0, lost = 0;
            foreach (var line in Lines(at, 300, 9))
            {
                if (!aim.Meets(moved, line.Key, line.Value, 10, out var spot)) continue;
                var way = turned[spot.Bone].Back * line.Value; Check(HitRules.Near(new Vec(spot.At.X, spot.At.Y, spot.At.Z)), "the host would refuse it: " + spot.At.Length.ToString("F2") + " m from " + Bones.Names[spot.Bone]);
                Check(HitRules.Fits(HitTool.Stinger, HitDoes.Hole, spot.Bone) && Bones.Worked(spot.Bone) == spot.Bone, "no hole on " + Bones.Names[spot.Bone]); count++;
                if (!SuitAim.Enters(suit, body, spot.Bone, HitRules.Before(spot.At, way), way, 0.5f, out var hole) || (hole - spot.At).Length > 0.006f) lost++;   // where the resting suit lies along the beam there is no telling
                if (SuitAim.Enters(suit, body, spot.Bone, spot.At, way, 0, out var dead) && (dead - spot.At).Length > 0.006f) lost++;                             // the dead say the spot itself
            }
            Check(count > 150, "only " + count + " lines met it"); Check(lost <= count / 50, lost + " of " + count + " holes are somewhere else");
            Check(!SuitAim.Enters(suit, body, Bones.Head, new P3(3, 0, -3), P3.Ahead, 0.5f, out _), "a beam beside all of it goes in");
        }

        static void OnSuitThrough()
        {
            // Straight through the chest, from the front to the back.
            var suit = Doll(); var body = Person(); var moved = MovedBy(Person().Standing, out _); P3 from = body.SkinAt[Bones.Spine2] + new P3(0.02f, 0, 2), way = -P3.Ahead; const float Wide = 0.03f; var tri = new List<int>();
            Check(new SuitAim(suit, body).Meets(moved, from, way, 4, out var whole) && Bones.Limb(whole.Bone) == 0, "a whole chest");
            for (var t = 0; t < suit.Tri.Length; t += 3) if (Enumerable.Range(t, 3).All(k => (suit.At[suit.Tri[k]] - from).Across(way).Length > Wide)) tri.AddRange(new[] { suit.Tri[t], suit.Tri[t + 1], suit.Tri[t + 2] });
            var cut = new SuitAim(new BodyShape { At = suit.At, Out = suit.Out, Skin = suit.Skin, Tri = tri.ToArray() }, body);
            Check(!cut.Meets(moved, from, way, 4, out _), "it doesn't go through the hole"); Check(cut.Meets(moved, from + P3.Up * 0.07f, way, 4, out var beside) && Math.Abs(beside.Far - whole.Far) < 0.04f, "beside the hole there is no suit");
            Check((cut.Place(moved, whole.Bone, whole.At) - whole.Place).Length < 0.02f, "a beam that is still on the hole ends somewhere else");
        }

        static void OnSuitHidden()
        {
            var body = Person(); var moved = MovedBy(Person().Standing, out _); var middle = body.SkinAt[Bones.Spine2]; P3 u = P3.Right * 0.2f, v = P3.Up * 0.2f, from = middle + new P3(0.01f, 0.02f, 2);
            // A pad in front, cloth 3 cm behind it, both facing the line, and behind them a sheet that faces away.
            BodyShape pad = Sheet(SuitPart.Pads, middle + new P3(-0.1f, -0.1f, 0.13f), u, v, 6, 6), cloth = Sheet(SuitPart.Cloth, middle + new P3(-0.1f, -0.1f, 0.1f), u, v, 6, 6), back = Sheet(SuitPart.Cloth, middle + new P3(-0.1f, -0.1f, 0.2f), v, u, 6, 6);
            var all = BodyShape.Join(new List<BodyShape> { back, pad, cloth }); all.Under = Enumerable.Repeat(-1, all.At.Length).ToArray();
            Check(new SuitAim(all, body).Meets(moved, from, -P3.Ahead, 4, out var spot) && Math.Abs(spot.Far - 1.87f) < 0.001f, "it ends " + spot.Far.ToString("F3") + " m away, and not on the pad");
            for (var i = back.At.Length; i < back.At.Length + pad.At.Length; i++) all.Under[i] = 0;   // now the pad is what isn't drawn
            Check(new SuitAim(all, body).Meets(moved, from, -P3.Ahead, 4, out spot) && Math.Abs(spot.Far - 1.9f) < 0.001f, "it ends " + spot.Far.ToString("F3") + " m away, on what isn't drawn");
        }

        static void OnSuitNames()
        {
            var body = Person(); var moved = MovedBy(Person().Standing, out _); var finger = Bones.LeftHand + 1;
            foreach (var pair in new[] { new[] { finger, Bones.LeftHand }, new[] { Bones.LeftToe, Bones.LeftFoot }, new[] { Bones.RightTwist, Bones.RightElbow }, new[] { Bones.Head, Bones.Head } })
            {
                var sheet = Sheet(SuitPart.Cloth, new P3(-0.1f, 1, 0), P3.Right * 0.2f, P3.Up * 0.2f, 4, 4); sheet.Skin = Skin.Stiff(sheet.At.Length, pair[0]);
                var from = moved[pair[0]].Put(new P3(0.01f, 1.09f, 1)); var to = moved[pair[0]].Put(new P3(0.01f, 1.09f, 0)); Check(new SuitAim(sheet, body).Meets(moved, from, (to - from).Unit, 2, out var spot), Bones.Names[pair[0]] + ": it goes by");
                Check(spot.Bone == pair[1], Bones.Names[pair[0]] + " is called " + Bones.Names[spot.Bone]);
            }
        }
    }
}
