// Tests what the PCs tell each other of the dead, without the game: the messages, the names of the pieces, who moves one, where it is between two messages, and the order of the cuts.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("dead")]
        static void DeadTests()
        {
            Test("how a body begins arrives as it was", DeadFalls);
            Test("a cut arrives as it was, and makes the same pieces everywhere", DeadCuts);
            Test("no two pieces of a body have the same name, however it was cut", DeadNames);
            Test("where a piece is arrives to a few millimetres", DeadMoves);
            Test("whoever took hold last moves it, and of two the lower one", DeadMovers);
            Test("between two messages a piece goes on evenly, and then it rests", DeadGoes);
            Test("cuts stay in their order, and wait for their body", DeadOrders);
        }

        static BodyPose DeadPose(Random random)
        {
            var pose = new BodyPose { Move = new P3(0.1f, -0.2f, 0.05f) };
            for (var b = 0; b < Bones.Count; b++) if (!Bones.IsFinger(b)) pose.Turn[b] = Q4.About(new P3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f).Unit, (float)random.NextDouble() * 80);
            return pose;
        }

        static void DeadSame(BodyPose a, BodyPose b, string what) { Check(b != null && b.Far(a) < 0.05f && (a.Move - b.Move).Length < 1e-5f, what + ": the pose is off by " + (b == null ? "all" : b.Far(a) + " degrees")); }

        static void DeadFalls()
        {
            var random = new Random(4);
            for (var i = 0; i < 50; i++)
            {
                var was = new Fallen { Visit = 7, Number = -i * 1000, Mover = (byte)(i % 4), Cause = HurtCause.StingerHead, Bone = Bones.Head, At = new P3(0.1f, 0.2f, -0.3f), Way = P3.Ahead, Speed = new P3(1, 2, 3), Spin = new P3(-1, 0, 4), Place = new P3(120, -8, 33), Facing = Q4.About(P3.Up, i * 7), Pose = DeadPose(random) };
                var now = Fallen.From(was.ToBytes()); DeadSame(was.Pose, now.Pose, "death " + i);
                Check(now.Visit == 7 && now.Number == was.Number && !now.Back && now.Mover == was.Mover && now.Cause == was.Cause && now.Bone == was.Bone && (now.At - was.At).Length == 0 && (now.Way - was.Way).Length == 0 && (now.Speed - was.Speed).Length == 0
                    && (now.Spin - was.Spin).Length == 0 && (now.Place - was.Place).Length == 0 && Q4.Apart(now.Facing, was.Facing) < 0.05f, "death " + i + " came as another one");
            }
            var limp = Fallen.From(new Fallen { Visit = 7, Number = 3, Cause = HurtCause.Impact }.ToBytes()); Check(limp.Pose == null && limp.Bone == Fallen.NoBone, "a death without a body of its own");
            Check(Fallen.From(new Fallen { Visit = 7, Number = 3, Back = true }.ToBytes()).Back, "whoever is back"); Check(!limp.Fate.Any, "and with nothing on it");
            foreach (var fate in new[] { new Fate(Coat.Charred), new Fate(Coat.Frosted, true), new Fate(broken: 1 << Limbs.Head | 1 << Limbs.LeftShin), new Fate(flat: 0.33f, press: new P3(1, 2, 0)) })
            {
                var was = new Fallen { Visit = 7, Number = 3, Cause = HurtCause.Cold, Fate = fate, Place = new P3(1, 2, 3), Pose = DeadPose(random) }; var now = Fallen.From(was.ToBytes());
                Check(now.Fate.ToString() == fate.ToString() && now.Fate.Broken == fate.Broken && now.Place.Z == 3, fate + " came as " + now.Fate); Close(now.Fate.Press, fate.Press, 1e-5, "pressed from the same side"); DeadSame(was.Pose, now.Pose, "the pose behind it");
            }
        }

        // The host reads its own message too, so a pose that is rounded once has to stay the same when it is sent on.
        static void DeadCuts()
        {
            var random = new Random(5); var body = Person();
            for (var i = 0; i < 300; i++)
            {
                var was = new BodyCut { Visit = 7, Number = 5, Player = 2, Is = CutKind.InTwo, Same = i % 2 == 0, Bone = Bones.Spine2, At = new P3(0, 0.1f, 0.1f), Way = new P3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, 0.3f).Unit, Away = (float)random.NextDouble() * 1.8f, Pose = DeadPose(random) };
                var asked = BodyCut.From(was.ToBytes()); var told = BodyCut.From(asked.ToBytes()); DeadSame(was.Pose, told.Pose, "cut " + i);
                Check(told.Same == was.Same && told.Is == was.Is && told.Player == 2 && told.Number == 5 && told.Bone == was.Bone && told.Away == was.Away, "cut " + i + " came as another one");
                BodyPiece[] here = new BodyPiece(body).InTwo(asked.Pose, asked.Way, asked.Away), there = new BodyPiece(body).InTwo(told.Pose, told.Way, told.Away); Check(here == null == (there == null), "cut " + i + " only grazes on one PC"); if (here == null) continue;
                for (var k = 0; k < 2; k++) for (var b = 0; b < Bones.All; b++) Check(here[k].Has(b) == there[k].Has(b), "cut " + i + ": " + Bones.Names[b] + " is on another piece there");
            }
            var torn = BodyCut.From(new BodyCut { Is = CutKind.Torn, Way = P3.Up, Joints = 1 << 2 | 1 << 9 }.ToBytes()).Torn; Check(torn.SequenceEqual(new[] { Wound.Tears[2], Wound.Tears[9] }), "torn at " + string.Join(", ", torn));
            foreach (var by in new[] { CutKind.Furnace, CutKind.Processor })
            {
                var gone = BodyCut.From(new BodyCut { Visit = 7, Number = 5, Player = 3, Is = by, Bone = Bones.Spine2, At = new P3(0, 0.1f, 0), Way = P3.Up }.ToBytes()); Check(gone.Is == by && !gone.Same && gone.Player == 3 && gone.Bone == Bones.Spine2, "gone in the " + by);
                Check(BodyCut.From(new BodyCut { Is = by, Same = true, Way = P3.Up }.ToBytes()).Same, "the bit beside it");
            }
            var thaws = BodyCut.From(new BodyCut { Visit = 7, Number = 5, Player = 3, Is = CutKind.Thawed, Bone = Bones.Spine2, At = new P3(0, 0.1f, 0), Way = P3.Up }.ToBytes()); Check(thaws.Is == CutKind.Thawed && !thaws.ByMachine && !thaws.Same && thaws.Bone == Bones.Spine2, "a frozen piece thaws");
            Throws(() => BodyCut.From(new BodyCut { Is = CutKind.Thawed + 1, Way = P3.Up }.ToBytes()), "a kind that there isn't");
            Check(BodyCut.Loose(0) < 0 && BodyCut.Loose(1) != BodyCut.Loose(2), "the number of a loose limb is never that of a death");
        }

        static void DeadNames()
        {
            var random = new Random(6); var body = Person(); var most = 0;
            for (var i = 0; i < 400; i++)
            {
                var pieces = new List<BodyPiece> { new BodyPiece(body) };
                for (var cut = 0; cut < 6; cut++)
                {
                    var at = random.Next(pieces.Count); IList<BodyPiece> into; var how = random.Next(3);
                    if (how == 0) { var bone = new[] { Bones.LeftShoulder, Bones.LeftElbow, Bones.RightShoulder, Bones.LeftHip, Bones.RightKnee }[random.Next(5)]; var axis = body.SkinTurned[bone].Back * Wound.Axis(body, bone, out var length); into = pieces[at].Off(bone, axis, (0.2f + 0.7f * (float)random.NextDouble()) * length); }
                    else if (how == 1) into = pieces[at].InTwo(DeadPose(random), new P3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, 0.2f).Unit, (float)random.NextDouble() * 1.5f);
                    else into = pieces[at].Torn(new[] { Wound.Tears[random.Next(Wound.Tears.Length)] });
                    if (into == null) continue;
                    pieces.RemoveAt(at); pieces.AddRange(into); most = Math.Max(most, pieces.Count);
                    var names = pieces.Select(p => PieceName.Of(1, 9, p)).ToArray(); Check(names.Distinct().Count() == names.Length, "body " + i + ": " + string.Join(", ", names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key.ToString())) + " twice");
                }
            }
            Check(most >= 6, "nothing came apart in more than " + most);
            var one = new PieceName { Player = 1, Number = 9, Bone = Bones.Spine1, From = 80 }; var other = one; other.From = 81; Check(one.Is(other) && !one.Equals(other), "rounded to the next number, it is still the same piece"); other.From = 82; Check(!one.Is(other), "two further, it is another one");
        }

        // One limb, or as many as asked for, x metres along and turned by as many degrees as that times ten.
        static BodyMoves DeadSaid(double when, float x, int turn = 0, bool rests = false, int limbs = 1, float speed = 0)
        {
            return new BodyMoves { Visit = 7, Turn = (ushort)turn, When = when, Rests = rests, Limbs = limbs, Piece = new PieceName { Number = 1 }, At = Enumerable.Range(0, Enumerable.Range(0, Limbs.Count).Count(i => Limbs.Has(limbs, i))).Select(i => new Brief { At = new Vec(x + i, 0, 0), Turn = PackedPose.R(Q4.About(P3.Up, x * 10)), Speed = new Vec(speed, 0, 0) }).ToArray() };
        }

        static void DeadMoves()
        {
            foreach (var limbs in new[] { 1, 1 << 10, 3, Limbs.All })
            {
                var was = DeadSaid(12.5, 1.234f, 65535, true, limbs, 2); was.Piece = new PieceName { Number = -44, Player = 3, Bone = Bones.LeftElbow, From = 120 }; var now = BodyMoves.From(was.ToBytes());
                Check(now.Piece.Equals(was.Piece) && now.Turn == 65535 && now.Rests && now.Limbs == limbs && now.When == 12.5 && now.At.Length == was.At.Length, limbs + " came as another one");
                for (var i = 0; i < was.At.Length; i++) Check(now.At[i].At.Minus(was.At[i].At).Size() < 0.004 && was.At[i].Turn.To(now.At[i].Turn).Size() < 0.001 && Math.Abs(now.At[i].Speed.X - 2) < 0.01, limbs + ", limb " + i + " is off");
            }
            Check(DeadSaid(1, 1, 0, false, Limbs.All).ToBytes().Length < 300, "a whole body fits in one packet");
        }

        static void DeadMovers()
        {
            var t = new BodyTrack(2); Check(!t.Known && t.Hear(2, DeadSaid(1, 0), 1) && t.Known, "its first mover counts");
            Check(!t.Hear(3, DeadSaid(1.1, 5), 1) && t.Mover == 2, "somebody who didn't take it doesn't");
            Check(t.Hear(3, DeadSaid(1.2, 5, 1), 1) && t.Mover == 3 && t.Turn == 1, "whoever took hold of it does"); Check(!t.Hear(2, DeadSaid(1.3, 0), 1) && t.Mover == 3, "and the one before no more");
            t.Take(1); Check(t.Mover == 1 && t.Turn == 2 && !t.Known, "this player took hold of it");
            Check(!t.Hear(3, DeadSaid(1.4, 5, 2), 1) && t.Mover == 1, "both at once: the lower one keeps it"); Check(t.Hear(0, DeadSaid(1.5, 6, 2), 1) && t.Mover == 0, "or gets it");
            // On another PC the two arrive the other way round, and it comes out the same.
            var o = new BodyTrack(3, 1); o.Hear(0, DeadSaid(1.5, 6, 2), 1); o.Hear(3, DeadSaid(1.4, 5, 2), 1); o.Hear(1, DeadSaid(1.4, 5, 2), 1); Check(o.Mover == 0 && o.Turn == 2, "the same on the third PC, and not " + o.Mover);
            Check(!t.Hear(0, DeadSaid(1.6, 7, 2, false, 3), 1), "with other limbs than here it doesn't count yet"); Check(t.Hear(1, DeadSaid(1.7, 7, 3, false, 3), 1) == false && t.Mover == 1, "but it says who has it");
            var less = new BodyTrack(0); var stand = new Brief[Limbs.Count]; Check(less.Hear(0, DeadSaid(1, 0, limbs: 3), 3) && less.Hear(0, DeadSaid(1.1, 5, limbs: 1), 1) && less.At(1.05, stand, out _), "it has lost a limb, and nobody said so"); Near(stand[0].At.X, 5, 1e-6, "only what was said since counts");
            var round = new BodyTrack(0, 65535); Check(round.Hear(2, DeadSaid(1, 0, 0), 1) && round.Mover == 2, "after the highest number comes 0");
        }

        static void DeadGoes()
        {
            var t = new BodyTrack(0); var at = new Brief[Limbs.Count]; Check(!t.At(1, at, out _), "nobody has said anything");
            t.Hear(0, DeadSaid(1.08, 0.08f, speed: 1), 1); t.Hear(0, DeadSaid(1, 0, speed: 1), 1); Check(!t.Hear(0, DeadSaid(1, 3), 1), "the same moment twice");   // the first two come the wrong way round
            t.At(0.5, at, out _); Near(at[0].At.X, 0, 1e-6, "before the first one"); t.At(1.04, at, out var rests); Near(at[0].At.X, 0.04, 1e-5, "half way"); Near(at[0].Speed.X, 1, 1e-4, "its speed"); Check(!rests, "it moves");
            Near(Sums.Straight.To(at[0].Turn).Y * Q4.Degrees, 0.4, 0.01, "half way round"); Near(at[0].Spin.Y * Q4.Degrees, 10, 0.1, "its spin");
            t.At(1.18, at, out _); Near(at[0].At.X, 0.18, 1e-5, "a tenth of a second without news"); t.At(9, at, out _); Near(at[0].At.X, 0.28, 1e-5, "it doesn't go on for ever");
            t.Hear(0, DeadSaid(1.24, 0.3f, 0, true), 1); t.At(1.24, at, out rests); Check(rests, "it has come to rest"); t.At(50, at, out rests); Check(rests, "and stays"); Near(at[0].At.X, 0.3, 1e-6, "there"); Near(at[0].Speed.X, 0, 1e-6, "without a speed");
            t.Hear(0, DeadSaid(60, 0.5f), 1); t.At(55, at, out rests); Near(at[0].At.X, 0.3, 1e-5, "moved again much later: still there until then"); Near(at[0].Speed.X, 0, 1e-6, "and at rest"); t.At(59.95, at, out _); Near(at[0].At.X, 0.4, 1e-4, "it sets off a moment before the news");
            for (var i = 0; i < 100; i++) t.Hear(0, DeadSaid(61 + i, i), 1); t.At(161, at, out _); Near(at[0].At.X, 99, 1e-4, "a hundred that nobody looked at");
            t.Cut(); Check(!t.Known && t.Mover == 0, "after a cut everything is said anew, by the same one");
        }

        static void DeadOrders()
        {
            var all = new CutsToCome(); Func<int, byte, BodyCut> cut = (number, bone) => new BodyCut { Number = number, Bone = bone }; Func<BodyCut, bool> first = c => c.Number == 1, both = c => c.Number < 3;
            all.Add(0, cut(2, 1)); all.Add(0, cut(1, 2)); all.Add(0.1, cut(2, 3)); all.Add(0.1, cut(1, 4));
            Check(all.Next(0.2, first).Bone == 2 && all.Next(0.2, first).Bone == 4 && all.Next(0.2, first) == null && all.Count == 2, "those of the body that is here");
            Check(all.Next(0.3, both).Bone == 1 && all.Next(0.3, both).Bone == 3 && all.Count == 0, "and the others in their order, once it is");
            all.Add(1, cut(9, 1)); Check(all.Next(2, both) == null && all.Count == 1, "it waits"); all.Add(4.5, cut(1, 7)); Check(all.Next(4.5, both).Bone == 7 && all.Count == 0, "and is forgotten when its body never comes");
        }
    }
}
