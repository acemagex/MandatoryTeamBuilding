// Tests how the dead are kept without the game: for the next shift, for whoever comes later, and in the file beside the saves.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("stay")]
        static void KeptBodyTests()
        {
            Test("a body arrives as it was, with its wounds and its pieces", StayArrives);
            Test("the same pieces come out of its wounds again", StayPieces);
            Test("also when somebody held one of them while it was cut", StayHeld);
            Test("what has become of a piece goes along, each its own", StayFates);
            Test("a wound counts once, and when there are too many a hole goes and no cut", StayScars);
            Test("what no body can be is refused", StayRefused);
            Test("a cut waits for a body that is still being made again", StayWaits);
            Test("the file: there and back, for each career", StayFile);
            Test("a file that is broken, half written or of another save means a clean bay", StayClean);
            Test("a ship that is saved while nobody knows who lies in it keeps them, and a copy that is put back has a clean bay", StaySaved);
            Test("the files are left alone when they needn't be read, or can't be", StayAlone);
        }

        static KeptPiece StayPiece(byte player, int number, BodyPiece of, int mover = 0, bool rests = true, Fate fate = null)
        {
            var plan = new LimpPlan(Person(), of); var count = Enumerable.Range(0, Limbs.Count).Count(i => Limbs.Has(plan.Has, i));
            return new KeptPiece { Mover = (byte)mover, Fate = fate ?? Fate.Whole, Is = new BodyMoves { Piece = PieceName.Of(player, number, of), Turn = 3, Rests = rests, Limbs = plan.Has, At = Enumerable.Range(0, count).Select(i => new Brief { At = new Vec(i, 2, -3), Turn = Sums.Straight }).ToArray() } };
        }

        static BodyCut StayCut(CutKind kind, int bone, P3 at, P3 way, float away = 0, BodyPose pose = null, ushort joints = 0) => new BodyCut { Is = kind, Bone = (byte)bone, At = at, Way = way, Away = away, Pose = pose, Joints = joints };

        static KeptBody StayBody(byte player = 2, int number = 77)
        {
            var remains = new Remains(); remains.Takes(CutKind.Processor, 0.6f); remains.Takes(CutKind.Furnace, 0.1f);
            return new KeptBody
            {
                Player = player, Number = number, Old = true, Down = true, Cuts = 2, Holes = 5, Remains = remains, Pose = DeadPose(new Random(8)), Place = new P3(10, -20, 30.5f), Facing = Q4.About(P3.Up, 40),
                Scars = new[]
                {
                    new Scar { Wound = 1, Cut = StayCut(CutKind.Hole, Bones.Spine2, new P3(0.1f, 0, 0.1f), P3.Ahead) }, new Scar { Wound = 1 },
                    new Scar { Wound = 2, Cut = StayCut(CutKind.Limb, Bones.LeftElbow, new P3(), P3.Up, 0.1f) }, new Scar { Cut = StayCut(CutKind.InTwo, Bones.Spine1, new P3(), P3.Up, 0.9f, DeadPose(new Random(9))) },
                    new Scar { Cut = StayCut(CutKind.Torn, Bones.Spine3, new P3(), P3.Up, joints: 1 << 3) }, new Scar { Cut = StayCut(CutKind.Furnace, Bones.LeftHip, new P3(), P3.Up) }
                },
                Pieces = new[] { StayPiece(player, number, new BodyPiece(Person()), 3, fate: new Fate(Coat.Charred, true, 1 << Limbs.LeftShin)) }
            };
        }

        static void StayArrives()
        {
            var was = StayBody(); var all = BodiesHere.From(new BodiesHere { Visit = 7, All = new[] { was, StayBody(1, -5) } }.ToBytes()); Check(all.Visit == 7 && all.All.Length == 2 && all.All[1].Player == 1 && all.All[1].Number == -5, "which bodies"); var now = all.All[0];
            Check(now.Player == 2 && now.Number == 77 && !now.Limb && now.Old && now.Down && now.Cuts == 2 && now.Holes == 5, "what it is"); DeadSame(was.Pose, now.Pose, "how it stood"); Check((now.Place - was.Place).Length == 0 && Q4.Apart(now.Facing, was.Facing) < 0.05f, "and where");
            Check(now.Scars.Select(s => s.Wound + " " + s.Cut?.Is).SequenceEqual(was.Scars.Select(s => s.Wound + " " + s.Cut?.Is)), "its wounds: " + string.Join(", ", now.Scars.Select(s => s.Wound + " " + s.Cut?.Is))); DeadSame(was.Scars[3].Cut.Pose, now.Scars[3].Cut.Pose, "the pose of a cut in two");
            var piece = now.Pieces.Single(); Check(piece.Mover == 3 && piece.Is.Rests && piece.Is.Turn == 3 && piece.Is.Piece.Equals(was.Pieces[0].Is.Piece) && piece.Is.At.Length == Limbs.Count && piece.Is.At[5].At.Minus(new Vec(5, 2, -3)).Size() < 0.004, "its piece");
            Near(now.Remains.Gone(CutKind.Processor), 0.6, 1e-6, "the processor's share"); Near(now.Remains.Gone(CutKind.Furnace), 0.1, 1e-6, "the furnace's"); Check(!now.Remains.Takes(CutKind.Processor, 0.3f), "that body is paid for already"); Check(now.Remains.Takes(CutKind.Furnace, 0.5f), "and in the furnace it isn't yet");
            var none = BodiesHere.From(new BodiesHere { Visit = 7 }.ToBytes()); Check(none.All.Length == 0, "whoever asks says no more than the ship"); Check(was.Copy().Copy().Pieces.Length == 1, "a copy of a copy");
            var size = new BodiesHere { All = Enumerable.Range(0, 32).Select(i => StayBody(1, i)).ToArray() }.ToBytes().Length; Check(size < 100000, "as many as the dials allow take " + size + " bytes");
        }

        // As Bodies.Do and its like go about it: which piece a cut is about is asked each time. What is new goes to the end, and one half stays in its place: the one with the hips, or while playing the one
        // in a player's hand. holds: any of them.
        static void StayDoes(List<BodyPiece> pieces, BodyCut cut, Random holds = null)
        {
            var body = Person(); var at = cut.At; if (cut.Is == CutKind.Limb && !Wound.Stump(body, cut.Bone, cut.Way, cut.Away, out at)) return; var which = BodyPiece.Which(pieces, cut.Bone, at); if (which < 0) return;
            if (cut.ByMachine) { pieces.RemoveAt(which); return; }
            var into = cut.Is == CutKind.Limb ? pieces[which].Off(cut.Bone, cut.Way, cut.Away) : cut.Is == CutKind.InTwo ? pieces[which].InTwo(cut.Pose, cut.Way, cut.Away) : (IList<BodyPiece>)pieces[which].Torn(cut.Torn); if (into == null) return;
            var keep = holds != null ? holds.Next(into.Count) : Math.Max(0, into.ToList().FindIndex(p => p.Has(Bones.Pelvis))); pieces[which] = into[keep]; for (var i = 0; i < into.Count; i++) if (i != keep) pieces.Add(into[i]);
        }

        static void StayPieces() { var twice = StayAgain(300, null); Check(twice[0] > 0, "no body had two pieces of the same name, so this proves nothing about those"); }

        // Those who kept it had some half in their hand at each cut. So the order is another one, and only the limbs tell two pieces of the same name apart.
        static void StayHeld() { var twice = StayAgain(3000, new Random(5)); Check(twice[1] > 0, "the names alone would have done for all " + twice[0] + " with two of the same, so this proves nothing"); }

        // How many of the bodies had two pieces of the same name, and for how many of those the names alone aren't enough.
        static int[] StayAgain(int count, Random holds)
        {
            var random = new Random(12); var body = Person(); int most = 0, twice = 0, mixed = 0; int[] limbs = { Bones.LeftShoulder, Bones.LeftElbow, Bones.RightShoulder, Bones.LeftHip, Bones.RightKnee };
            Func<BodyPiece, int> has = p => new LimpPlan(body, p).Has; Func<BodyPiece, PieceName> name = p => PieceName.Of(0, 0, p);
            for (var i = 0; i < count; i++)
            {
                var pieces = new List<BodyPiece> { new BodyPiece(body) }; var scars = new List<Scar>();
                for (var k = 0; k < 6; k++)
                {
                    BodyCut cut; var how = random.Next(7); var bone = limbs[random.Next(limbs.Length)];
                    if (how < 3) { var axis = body.SkinTurned[bone].Back * Wound.Axis(body, bone, out var length); cut = StayCut(CutKind.Limb, bone, new P3(), axis, (0.2f + 0.7f * (float)random.NextDouble()) * length); }
                    else if (how < 5) cut = StayCut(CutKind.InTwo, random.Next(2) == 0 ? Bones.Spine2 : bone, new P3(), new P3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, 0.2f).Unit, (float)random.NextDouble() * 1.5f, DeadPose(random));
                    else if (how == 5) cut = StayCut(CutKind.Torn, bone, new P3(), P3.Up, joints: (ushort)(1 << random.Next(Wound.Tears.Length)));
                    else cut = StayCut(CutKind.Furnace, bone, new P3(), P3.Up);
                    StayDoes(pieces, cut, holds); Scar.Add(scars, new Scar { Cut = cut });
                }
                most = Math.Max(most, pieces.Count); var same = pieces.Select(name).Distinct().Count() < pieces.Count; if (same) twice++; else if (holds != null) continue;   // the others are what the first test is about
                pieces.RemoveAll(p => has(p) == 0); var kept = new KeptBody { Pose = new BodyPose(), Scars = scars.ToArray(), Pieces = pieces.Select(p => StayPiece(0, 0, p)).ToArray() }.Copy();
                var again = new List<BodyPiece> { new BodyPiece(body) }; foreach (var s in kept.Scars) StayDoes(again, s.Cut); again.RemoveAll(p => has(p) == 0);
                Check(again.Count == pieces.Count, "body " + i + " is in " + again.Count + " pieces and not in " + pieces.Count);
                var left = again.ToList(); var names = again.ToList(); var wrong = false;   // as Bodies.Lies does it, and as it would be by the names alone
                for (var p = 0; p < pieces.Count; p++)
                {
                    var said = kept.Pieces[p].Is; var it = KeptPiece.Find(left, name, has, said); Check(it != null, "body " + i + ": " + said.Piece + " isn't there again"); left.Remove(it);
                    var by = KeptPiece.Find(names, name, o => said.Limbs, said); names.Remove(by); wrong |= has(by) != said.Limbs;
                    if (again.Count(o => name(o).Is(said.Piece) && has(o) == said.Limbs) == 1 || holds == null) for (var b = 0; b < Bones.All; b++) Check(it.Has(b) == pieces[p].Has(b), "body " + i + ": " + Bones.Names[b] + " is on another piece");
                }
                if (wrong) mixed++;
            }
            Check(most >= 5, "nothing came apart in more than " + most); return new[] { twice, mixed };
        }

        static void StayFates()
        {
            var three = new BodyPiece(Person()).Torn(new[] { Bones.Spine1, Bones.LeftElbow }).ToArray(); var fates = new[] { new Fate(Coat.Frosted, true, 1 << Limbs.LeftShin), new Fate(Coat.Charred, broken: 1 << Limbs.RightThigh | 1 << Limbs.LeftShin), Fate.Whole };
            var was = new KeptBody { Player = 1, Pose = DeadPose(new Random(8)), Pieces = three.Select((p, i) => StayPiece(1, 0, p, mover: i, fate: fates[i])).ToArray() }; var now = was.Copy(); Check(three.Length == 3, "it is in " + three.Length);
            for (var i = 0; i < 3; i++)
            {
                Fate one = now.Pieces[i].Fate, of = fates[i]; Check(one.Coat == of.Coat && one.Stiff == of.Stiff && one.Broken == of.Broken && one.ToString() == of.ToString(), "piece " + i + " was " + of + " and is " + one);
                Check(now.Pieces[i].Mover == i && now.Pieces[i].Is.Limbs == was.Pieces[i].Is.Limbs, "what follows it is still read right");
            }
        }

        static void StayScars()
        {
            Func<int, CutKind, Scar> scar = (wound, kind) => new Scar { Wound = wound, Cut = StayCut(kind, Bones.Spine2, new P3(), P3.Up) }; var all = new List<Scar>();
            Scar.Add(all, scar(1, CutKind.Hole)); Scar.Add(all, scar(1, CutKind.Hole)); Scar.Add(all, new Scar { Wound = 1 }); Scar.Add(all, new Scar { Wound = 1 }); Scar.Add(all, scar(2, CutKind.Limb)); Check(all.Count == 3 && all[1].Cut == null && all[2].Cut.Is == CutKind.Limb, "said again to a new figure: " + all.Count);
            Scar.Add(all, scar(0, CutKind.Torn)); Scar.Add(all, scar(0, CutKind.Torn)); Check(all.Count == 5, "two cuts of the dead that are alike are two");
            for (var i = 0; i < 300; i++) Scar.Add(all, scar(i + 3, CutKind.Hole)); Check(all.Count == Scar.Most && all.Count(s => s.Cut != null && s.Cut.Is != CutKind.Hole) == 3 && all.Last().Wound == 302, "300 holes leave " + all.Count);
            all.Clear(); for (var i = 0; i < 300; i++) Scar.Add(all, scar(0, CutKind.Torn)); Check(all.Count == Scar.Most, "nothing but cuts: " + all.Count);
        }

        static void StayRefused()
        {
            Action<string, Action<KeptBody>> bad = (what, change) => { var body = StayBody(); change(body); Throws(() => body.Copy(), what); }; StayBody().Copy();
            bad("a player that there isn't", b => b.Player = 4); bad("a piece of somebody else", b => b.Pieces[0].Is.Piece.Player = 1); bad("a piece of another body", b => b.Pieces[0].Is.Piece.Number = 78); bad("moved by nobody", b => b.Pieces[0].Mover = 9); bad("a piece that a reactor left nothing of", b => b.Pieces[0].Fate = new Fate(gone: true));
            bad("nowhere", b => b.Place = new P3(float.NaN, 0, 0)); bad("too far", b => b.Place = new P3(0, 1e9f, 0)); bad("a bone that there isn't", b => b.Scars[0].Cut.Bone = Bones.Count); bad("a hole beside the body", b => b.Scars[0].Cut.At = new P3(0, 5, 0)); bad("a patch for nothing", b => b.Scars[1].Wound = 0); bad("a wound below 0", b => b.Scars[2].Wound = -1);
            bad("too many wounds", b => b.Scars = Enumerable.Repeat(b.Scars[0], Scar.Most + 1).ToArray()); Throws(() => BodiesHere.From(new BodiesHere { All = new[] { StayBody(), StayBody() } }.ToBytes()), "one body twice");
            Throws(() => BodiesHere.From(new BodiesHere { All = Enumerable.Range(0, BodiesHere.Most + 1).Select(i => StayBody(1, i)).ToArray() }.ToBytes()), "too many bodies"); var good = new BodiesHere { All = new[] { StayBody() } }.ToBytes(); Throws(() => BodiesHere.From(good.Concat(new byte[1]).ToArray()), "more than it says");
        }

        static void StayWaits()
        {
            var all = new CutsToCome(); Func<int, BodyCut> cut = number => new BodyCut { Number = number }; var comes = 1; Func<BodyCut, bool> here = c => c.Number == 3, coming = c => c.Number == comes;
            all.Add(0, cut(1)); all.Add(0, cut(2)); all.Add(0, cut(1)); Check(all.Next(20, here, coming) == null && all.Count == 2, "it waits for as long as that takes, and only for that one"); comes = 0; Check(all.Next(21, c => c.Number == 1, coming) != null && all.Next(21, c => c.Number == 1, coming) != null && all.Count == 0, "and then both come");
            all.Add(30, cut(1)); all.Add(30, cut(3)); all.Drop(c => c.Number == 1); Check(all.Count == 1 && all.Next(30, here).Number == 3, "what is in the list already is left out");
        }

        static void WithStay(Action<string, string> test)
        {
            var folder = Path.Combine(Path.GetTempPath(), "shipcoop-stay-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            try { test(Path.Combine(folder, KeptBodies.FileName), folder); } finally { Directory.Delete(folder, true); }
        }
        static readonly byte[] sStayShip = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray(), sStayOther = new byte[32];

        static void StayKeep(string file, string career, byte[] ship, KeptBody[] bodies, Action<string> say) { Check(KeptBodies.Keep(file, career, () => ship, bodies, say), "it can't be kept"); }

        static void StayFile()
        {
            WithStay((file, folder) =>
            {
                var said = new List<string>(); Func<string, byte[], int> has = (career, ship) => KeptBodies.Of(file, career, () => ship, said.Add).Length;
                Check(has("Ann", sStayShip) == 0, "without a file"); StayKeep(file, "Ann", sStayShip, new KeptBody[0], said.Add); Check(!File.Exists(file), "nobody has died, so there is no file");
                StayKeep(file, "Ann", sStayShip, new[] { StayBody(), StayBody(1, 77) }, said.Add); StayKeep(file, "Bo", sStayOther, new[] { StayBody() }, said.Add); Check(has("Ann", sStayShip) == 2 && has("Bo", sStayOther) == 1, "each career has its own");
                var one = KeptBodies.Of(file, "Ann", () => sStayShip, said.Add)[0]; Check(one.Player == 2 && one.Scars.Length == 6 && one.Pieces.Length == 1, "as it was"); Check(said.Count == 0, string.Join("; ", said));
                StayKeep(file, "Ann", sStayOther, new[] { StayBody() }, said.Add); Check(has("Ann", sStayOther) == 1 && has("Ann", sStayShip) == 0 && has("Bo", sStayOther) == 1, "saved again"); Check(said.Count == 1, "another save says why");
                StayKeep(file, "Ann", sStayOther, new KeptBody[0], said.Add); Check(has("Ann", sStayOther) == 0 && has("Bo", sStayOther) == 1, "a clean bay takes the entry away"); StayKeep(file, "Bo", sStayOther, new KeptBody[0], said.Add); Check(!File.Exists(file) && !File.Exists(file + ".tmp"), "and the last one the file");
                for (var i = 0; i < 30; i++) StayKeep(file, "career " + i, sStayShip, new[] { StayBody() }, said.Add); Check(has("career 29", sStayShip) == 1 && has("career 0", sStayShip) == 0 && Directory.GetFiles(folder).Length == 1, "it doesn't grow for ever");
                var ship = Path.Combine(folder, "ship"); File.WriteAllBytes(ship, new byte[5000]); var print = KeptBodies.PrintOf(ship); Check(print.Length == 32 && print.SequenceEqual(KeptBodies.PrintOf(ship)), "one ship"); using (File.Open(ship, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) KeptBodies.PrintOf(ship); File.AppendAllText(ship, "x"); Check(!print.SequenceEqual(KeptBodies.PrintOf(ship)), "and another");
            });
        }

        static void StayClean()
        {
            WithStay((file, folder) =>
            {
                StayKeep(file, "Ann", sStayShip, new[] { StayBody() }, s => { }); var good = File.ReadAllBytes(file); var said = 0; Func<byte[], int> has = bytes => { File.WriteAllBytes(file, bytes); return KeptBodies.Of(file, "Ann", () => sStayShip, s => said++).Length; }; Check(has(good) == 1 && said == 0, "the good one");
                var random = new Random(3); for (var i = 0; i < 200; i++) { var bytes = (byte[])good.Clone(); bytes[random.Next(bytes.Length)] ^= (byte)(1 << random.Next(8)); Check(has(bytes) == 0, "one bit is another one"); }
                for (var length = 0; length < good.Length; length += 7) Check(has(good.Take(length).ToArray()) == 0, length + " of its " + good.Length + " bytes"); Check(has(new byte[good.Length]) == 0 && has(System.Text.Encoding.UTF8.GetBytes("not one of ours, but long enough to have a sum at its end")) == 0, "something else"); Check(said > 200, "each time it says why");
                var old = good.Take(good.Length - 32).ToArray(); old[3]--; using (var sha = System.Security.Cryptography.SHA256.Create()) old = old.Concat(sha.ComputeHash(old)).ToArray(); said = 0; Check(has(old) == 0 && said == 1, "whole, but of an older version, whose bodies are written another way");
                StayKeep(file, "Bo", sStayShip, new[] { StayBody() }, s => { }); Check(KeptBodies.Of(file, "Bo", () => sStayShip, s => { }).Length == 1, "the next save makes a good one in its place");
            });
        }

        // As Ship\KeepBodies.cs goes about it for a ship of one's own that isn't shared: before the game writes it, whoever fits the file from before, and after that the same ones with the new file.
        static void StaySaved()
        {
            WithStay((file, folder) =>
            {
                var said = new List<string>(); var ship = Path.Combine(folder, "ship"); Func<byte[]> print = () => KeptBodies.PrintOf(ship); Func<KeptBody[]> lie = () => KeptBodies.Of(file, "Ann", print, said.Add);
                File.WriteAllText(ship, "after the first shift"); Check(KeptBodies.Keep(file, "Ann", print, new[] { StayBody(), StayBody(1, 5) }, said.Add), "kept"); var copy = File.ReadAllBytes(ship);
                for (var i = 0; i < 3; i++) { var before = lie(); Check(before.Length == 2, "before save " + i + ": " + before.Length); File.WriteAllText(ship, "saved again, " + i); Check(KeptBodies.Keep(file, "Ann", print, before, said.Add) && lie().Length == 2, "after save " + i); }
                Check(said.Count == 0, string.Join("; ", said)); File.WriteAllBytes(ship, copy); Check(lie().Length == 0 && said.Count == 1, "a copy that was put back is another save, and the log says so");
                var none = lie(); File.WriteAllText(ship, "and saved from there"); Check(KeptBodies.Keep(file, "Ann", print, none, said.Add) && lie().Length == 0 && !File.Exists(file), "and it stays clean");
            });
        }

        static void StayAlone()
        {
            WithStay((file, folder) =>
            {
                var said = new List<string>(); var asked = 0; Func<byte[]> print = () => { asked++; return sStayShip; }; var none = new KeptBody[0];
                KeptBodies.Of(file, "Ann", print, said.Add); KeptBodies.Keep(file, "Ann", print, none, said.Add); Check(asked == 0 && Directory.GetFiles(folder).Length == 0, "nobody has ever died: the ship's file isn't read");
                StayKeep(file, "Bo", sStayOther, new[] { StayBody() }, said.Add); var was = File.ReadAllBytes(file); KeptBodies.Of(file, "Ann", print, said.Add); KeptBodies.Keep(file, "Ann", print, none, said.Add); Check(asked == 0 && File.ReadAllBytes(file).SequenceEqual(was), "nor for somebody else's dead");
                Check(said.Count == 0, string.Join("; ", said));
                using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None)) Check(KeptBodies.Of(file, "Bo", () => sStayOther, said.Add).Length == 0 && !KeptBodies.Keep(file, "Ann", print, new[] { StayBody() }, said.Add) && said.Count == 2, "another program has it open: " + string.Join("; ", said));
                Check(File.ReadAllBytes(file).SequenceEqual(was) && KeptBodies.Of(file, "Bo", () => sStayOther, said.Add).Length == 1, "and then nobody's dead are lost by that");
                var ship = Path.Combine(folder, "ship"); File.WriteAllText(ship, "a ship"); KeptBodies.PrintOf(ship); using (File.Open(ship, FileMode.Create, FileAccess.Write, FileShare.None)) { }   // as the game opens it to write it: it throws while anybody has it open
            });
        }
    }
}
