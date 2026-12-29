// Tries the suit on the shapes of this PC's own copy of the game, without starting it: how long the weights take, how much cloth still comes
// through the pads, what the own view leaves out, how long cuts take, and pictures of it all.
//   Bench.exe <folder with the extracted shapes> <folder for the pictures>        With a folder of clips after that, it tries those instead: Moves.cs. With the word inside: what cuts lay open, Inside.cs.
// The shapes are made by the rig session's scripts and stay in local\, as they are the game's. So do the pictures.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static partial class Bench
    {
        static readonly string[] sSuit = { "Bodysuit", "Accesories", "Chestplate", "Gloves", "Helmet" };
        static readonly P3 sEyes = new P3(-0.003f, 1.716f, 0.006f);   // between them in the resting suit: where the suit lies in its prefab, less Wardrobe.SuitPlace
        static string sIn, sOut;
        static Skeleton sBody, sArms;       // sArms: the same bones as the game has bound its own arms to them
        static BodyShape sOwn;              // those arms

        static int Main(string[] args)
        {
            if (args.Length < 2 || args.Length > 5) { Console.WriteLine("Bench.exe <folder with the shapes> <folder for the pictures> [<folder with clips> [<folder with stand-ins> [<part of a scene's name>]]]"); return 2; }
            sIn = args[0]; sOut = args[1]; Directory.CreateDirectory(sOut);
            var game = Rig();
            var parts = sSuit.Select(Part).ToArray();
            var clock = Stopwatch.StartNew(); SuitFit.Weigh(parts, game, sBody); Say("weights", clock);
            BodyShape loose = BodyShape.Join(parts), suit = BodyShape.Join(parts);
            clock.Restart(); SuitFit.Tuck(suit); Say("cloth under pads", clock);
            if (args.Length == 3 && args[2] == "inside") { Sections(suit); Console.WriteLine("Pictures: " + sOut); return 0; }
            if (args.Length > 2) { Moves(suit, args[2], args.Length > 3 ? args[3] : null, args.Length > 4 ? args[4] : null); Console.WriteLine("Pictures: " + sOut); return 0; }
            clock.Restart(); OwnView.Take(suit, sEyes, out var seen, out var cast); Say("own view", clock);
            foreach (var m in suit.Whole()) Console.WriteLine("  for others: " + m.Name + ", " + m.At.Length + " points, " + m.Tri.Length / 3 + " triangles");
            foreach (var m in seen) Console.WriteLine("  own, seen: " + m.Name + ", " + m.At.Length + " points, " + m.Tri.Length / 3 + " triangles");
            foreach (var m in cast) Console.WriteLine("  own, shadow only: " + m.Name + ", " + m.At.Length + " points");
            Write(parts);
            Hands(suit);
            Layers(loose, suit);
            Figures(suit);
            Own(seen);
            Cuts(suit);
            StandIns(suit);
            Limbs(suit);
            Patches(suit);
            Console.WriteLine("Pictures: " + sOut);
            return 0;
        }

        static void Say(string what, Stopwatch clock) { Console.WriteLine(what + ": " + clock.ElapsedMilliseconds + " ms"); }

        // ---- The extracted shapes

        sealed class Matrix
        {
            public readonly float[] V;   // three rows of four
            public Matrix(float[] rows) { V = rows; }
            public P3 At => new P3(V[3], V[7], V[11]);
            public P3 Way(P3 p) { return new P3(V[0] * p.X + V[1] * p.Y + V[2] * p.Z, V[4] * p.X + V[5] * p.Y + V[6] * p.Z, V[8] * p.X + V[9] * p.Y + V[10] * p.Z); }
            public Q4 Turn
            {
                get
                {
                    float x = V[0], y = V[5], z = V[10];
                    if (x + y + z > 0) { var s = 2 * (float)Math.Sqrt(1 + x + y + z); return new Q4((V[9] - V[6]) / s, (V[2] - V[8]) / s, (V[4] - V[1]) / s, s / 4).Unit; }
                    if (x > y && x > z) { var s = 2 * (float)Math.Sqrt(1 + x - y - z); return new Q4(s / 4, (V[1] + V[4]) / s, (V[2] + V[8]) / s, (V[9] - V[6]) / s).Unit; }
                    if (y > z) { var s = 2 * (float)Math.Sqrt(1 + y - x - z); return new Q4((V[1] + V[4]) / s, s / 4, (V[6] + V[9]) / s, (V[2] - V[8]) / s).Unit; }
                    { var s = 2 * (float)Math.Sqrt(1 + z - x - y); return new Q4((V[2] + V[8]) / s, (V[6] + V[9]) / s, s / 4, (V[4] - V[1]) / s).Unit; }
                }
            }
        }

        // The skeleton, as BodyKit makes it in the game, and the game's two meshes standing as the suit does.
        static GameBody[] Rig()
        {
            string[] names; int[] up; Matrix[] bind, rest;
            using (var r = new BinaryReader(File.OpenRead(Path.Combine(sIn, "rig.bin"))))
            {
                var n = r.ReadInt32(); names = new string[n]; up = new int[n]; bind = new Matrix[n]; rest = new Matrix[n];
                for (var i = 0; i < n; i++) { up[i] = r.ReadInt32(); names[i] = Encoding.ASCII.GetString(r.ReadBytes(r.ReadInt32())); bind[i] = Read(r); rest[i] = Read(r); }
            }
            var straight = File.ReadLines(Path.Combine(sIn, "tpose.txt")).Select(l => l.Split(' ')).ToDictionary(w => w[0], w => new Matrix(w.Skip(1).Take(12).Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray()));

            // Lowered into the sleeves here as in the game. The file has them as well, but from when the left arm was taken for a mirror image of the right one: only the right one can be compared.
            SuitFit.Lower(names, up, bind.Select(m => m.At).ToArray(), bind.Select(m => m.Turn).ToArray(), out var places, out var turns);
            foreach (var side in new[] { "_left_", "_right_" })
            {
                var arm = Enumerable.Range(0, names.Length).Where(i => names[i].Contains(side)).ToArray();
                Console.WriteLine("  the" + side.Replace('_', ' ') + "bones, against how they stood before: " + (arm.Max(i => (places[i] - rest[i].At).Length) * 1000).ToString("F1") + " mm and " + arm.Max(i => Q4.Apart(turns[i], rest[i].Turn)).ToString("F1") + " degrees at the most");
            }
            var joints = new P3[Bones.All]; var stood = new P3[Bones.All]; var stands = new Q4[Bones.All]; var held = Enumerable.Range(0, Bones.All).Select(b => Bones.Names[Bones.InGame(b)]).ToArray();
            for (var b = 0; b < Bones.All; b++)
            {
                var i = Array.IndexOf(names, held[b]); joints[b] = straight[held[b]].At; stood[b] = places[i]; stands[b] = (turns[i] * straight[held[b]].Turn.Back).Unit;
            }
            sBody = Skeleton.Fitted(joints, stood, stands, sEyes);
            var j = new Joints(sBody); j.Set(sBody.Standing); j.All(out var at, out var turned); var off = Enumerable.Range(0, Bones.All).Max(b => (at[b] - sBody.SkinAt[b]).Length); var wrung = Enumerable.Range(0, Bones.All).Max(b => Q4.Apart(turned[b], sBody.SkinTurned[b]));
            Console.WriteLine("skeleton: standing puts every bone within " + (off * 1000).ToString("F1") + " mm and " + wrung.ToString("F2") + " degrees of where the skin was fitted");

            var map = SuitFit.Map(names, up); var made = new List<GameBody>();
            var ours = held.Select(n => bind[Array.IndexOf(names, n)]).ToArray(); sArms = new Skeleton(joints, sEyes, sBody.Standing, ours.Select(m => m.At).ToArray(), ours.Select((m, b) => (m.Turn * straight[held[b]].Turn.Back).Unit).ToArray());
            sOwn = Part("geo_arms", 0); sOwn.Parts[0].Kind = SuitPart.Gloves; Shape("geo_arms", out var skinned); sOwn.Skin = SuitFit.Fixed(skinned, map); sOwn.Piece = new int[sOwn.At.Length]; sOwn.Pieces = 1; sOwn.Under = Enumerable.Repeat(-1, sOwn.At.Length).ToArray();
            foreach (var name in new[] { "geo_arms", "geo_suit" })
            {
                var s = Shape(name, out var skin); var g = new GameBody { Arms = name == "geo_arms", At = new P3[s.At.Length], Out = new P3[s.At.Length] };
                var turn = bind.Select((m, i) => turns[i] * m.Turn.Back).ToArray(); var move = bind.Select((m, i) => places[i] - turn[i] * m.At).ToArray();
                for (var i = 0; i < s.At.Length; i++)
                {
                    for (var k = i * 4; k < i * 4 + 4; k++) { var w = skin.Weight[k]; if (w <= 0) continue; var b = skin.Bone[k]; g.At[i] += (turn[b] * s.At[i] + move[b]) * w; g.Out[i] += turn[b] * s.Out[i] * w; }
                    g.Out[i] = g.Out[i].Unit;
                }
                g.Skin = SuitFit.Fixed(skin, map); made.Add(g);
            }
            return made.ToArray();
        }

        static Matrix Read(BinaryReader r) { var m = Enumerable.Range(0, 16).Select(i => r.ReadSingle()).ToArray(); return new Matrix(m); }

        static BodyShape Shape(string name, out Skin skin)
        {
            using (var r = new BinaryReader(new BufferedStream(File.OpenRead(Path.Combine(sIn, name + ".bin")), 1 << 20)))
            {
                int n = r.ReadInt32(), tri = r.ReadInt32(), weights = r.ReadInt32(); skin = null; Func<P3[]> points = () => { var p = new P3[n]; for (var i = 0; i < n; i++) p[i] = new P3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return p; };
                var s = new BodyShape { At = points(), Out = points(), Side = new float[n * 4], Uv = new float[n * 2], Tri = new int[tri * 3] };
                for (var i = 0; i < s.Tri.Length; i++) s.Tri[i] = r.ReadInt32();
                if (weights == 0) return s;
                skin = new Skin(n); for (var i = 0; i < n * 4; i++) skin.Weight[i] = r.ReadSingle(); for (var i = 0; i < n * 4; i++) skin.Bone[i] = r.ReadInt32();
                return s;
            }
        }

        static BodyShape Part(string name, int number)
        {
            var s = Shape(name, out _); s.Parts = new[] { new ShapePart { Name = name, Kind = SuitFit.Kind(name), Material = number, First = 0, Count = s.Tri.Length } };
            Relief.Find(s.At, s.Out, s.Uv, s.Tri, s.Side);
            return s;
        }

        // ---- Poses

        static Joints Pose(string name)
        {
            var j = new Joints(sBody); j.Set(sBody.Standing); Action<int, P3, P3> to = (first, goal, bend) => j.Reach(first, j.At(first) + goal, bend);
            switch (name)
            {
                case "arms up": to(Bones.RightShoulder, new P3(0.05f, 0.6f, 0), P3.Right); to(Bones.LeftShoulder, new P3(-0.05f, 0.6f, 0), -P3.Right); break;
                case "arm across": to(Bones.RightShoulder, new P3(-0.3f, 0, 0.3f), new P3(0.5f, -1, 0.3f)); break;
                case "reach": to(Bones.RightShoulder, new P3(0, 0.05f, 0.6f), -P3.Up); to(Bones.LeftShoulder, new P3(0, 0.05f, 0.6f), -P3.Up); break;
                case "knees up":
                    foreach (var hip in new[] { Bones.RightHip, Bones.LeftHip }) { var a = hip == Bones.RightHip ? 105 : 80; j.Turn(hip, Q4.About(P3.Right, -a)); j.Turn(hip + 1, Q4.About(P3.Right, a + 10)); }
                    j.Turn(Bones.Spine1, Q4.About(P3.Right, 12)); j.Turn(Bones.Spine2, Q4.About(P3.Right, 12)); break;
                case "hanging": { var p = new BodyPose(); p.Copy(sBody.Standing); Legs.Hang(new BodyFeel(), p); j.Set(p); break; }
            }
            return j;
        }
        static readonly string[] sPoses = { "standing", "arms up", "arm across", "reach", "knees up", "hanging" };

        // One part of a figure, posed.
        static void Posed(Joints pose, PartMesh m, out P3[] at, out P3[] outward) { new Bend(pose).Skin(new BodyShape { At = m.At, Out = m.Out, Skin = m.Skin }, out at, out outward); }

        // ---- Cloth over pads: from the middle of each pad's triangle outwards, is there cloth within 3 cm?

        static void Layers(BodyShape loose, BodyShape suit)
        {
            Console.WriteLine("cm2 of pads with cloth over them (as the game run had it, and with the cloth below them pushed in and left out):");
            foreach (var name in sPoses)
            {
                var clock = Stopwatch.StartNew(); double before = Over(loose, Pose(name), out var where), after = Over(suit, Pose(name), out var still);
                Console.WriteLine("  " + name + ": " + before.ToString("F0") + " and " + after.ToString("F0") + "; most of it around " + where + " and " + still + "  (" + clock.ElapsedMilliseconds + " ms)");
            }
        }

        static double Over(BodyShape suit, Joints pose, out P3 where)
        {
            const float Far = 0.03f, Cell = 0.04f; var cells = new Dictionary<long, List<int>>(); var corner = new List<P3>(); Func<float, int> c = v => (int)Math.Floor(v / Cell); Func<int, int, int, long> key = (x, y, z) => ((long)(x + 4096) << 40) + ((long)(y + 4096) << 20) + (z + 4096);
            foreach (var m in suit.Whole().Where(m => m.Kind == SuitPart.Cloth))
            {
                Posed(pose, m, out var at, out _);
                for (var t = 0; t < m.Tri.Length; t += 3)
                {
                    P3 p = at[m.Tri[t]], q = at[m.Tri[t + 1]], r = at[m.Tri[t + 2]]; var n = corner.Count; corner.Add(p); corner.Add(q); corner.Add(r);
                    for (var x = c(Math.Min(p.X, Math.Min(q.X, r.X))); x <= c(Math.Max(p.X, Math.Max(q.X, r.X))); x++) for (var y = c(Math.Min(p.Y, Math.Min(q.Y, r.Y))); y <= c(Math.Max(p.Y, Math.Max(q.Y, r.Y))); y++) for (var z = c(Math.Min(p.Z, Math.Min(q.Z, r.Z))); z <= c(Math.Max(p.Z, Math.Max(q.Z, r.Z))); z++)
                    { var k = key(x, y, z); if (!cells.TryGetValue(k, out var list)) cells[k] = list = new List<int>(); list.Add(n); }
                }
            }
            double sum = 0; var middle = new P3();
            foreach (var m in suit.Whole().Where(m => m.Kind == SuitPart.Pads))
            {
                Posed(pose, m, out var at, out _);
                for (var t = 0; t < m.Tri.Length; t += 3)
                {
                    P3 p = at[m.Tri[t]], q = at[m.Tri[t + 1]], r = at[m.Tri[t + 2]], n = P3.Cross(q - p, r - p); var size = n.Length / 2; if (size < 1e-9f) continue; n = n.Unit; var from = (p + q + r) * (1 / 3f); var to = from + n * Far; var hit = false;
                    for (var x = c(Math.Min(from.X, to.X)); x <= c(Math.Max(from.X, to.X)) && !hit; x++) for (var y = c(Math.Min(from.Y, to.Y)); y <= c(Math.Max(from.Y, to.Y)) && !hit; y++) for (var z = c(Math.Min(from.Z, to.Z)); z <= c(Math.Max(from.Z, to.Z)) && !hit; z++)
                        if (cells.TryGetValue(key(x, y, z), out var list)) hit = list.Any(i => Meets(from, n, Far, corner[i], corner[i + 1], corner[i + 2]));
                    if (hit) { sum += size; middle += from * size; }
                }
            }
            where = sum > 0 ? middle * (float)(1 / sum) : new P3(); return sum * 10000;
        }

        // Does the line meet the outside of this triangle?
        static bool Meets(P3 from, P3 way, float far, P3 a, P3 b, P3 c)
        {
            P3 u = b - a, v = c - a, n = P3.Cross(u, v); var facing = P3.Dot(n, way); if (facing <= 1e-12f) return false;
            var d = from - a; var away = -P3.Dot(d, n) / facing; if (away < 0.0005f || away > far) return false;
            var x = P3.Cross(d, way); float s = P3.Dot(v, x) / -facing, r = P3.Dot(u, x) / facing; return s >= 0 && r >= 0 && s + r <= 1;
        }

        // ---- Pictures

        static void Figures(BodyShape suit)
        {
            var sheet = new Picture(sPoses.Length * 300, 1500); var close = new Picture(3 * 600, 1200); var whole = suit.Whole();
            for (var i = 0; i < sPoses.Length; i++)
            {
                var pose = Pose(sPoses[i]); var side = 0;
                foreach (var eye in new[] { new P3(0.9f, 1.2f, 2.6f), new P3(-0.9f, 1.2f, -2.6f), new P3(2.8f, 1.1f, 0.2f) }) Draw(sheet, i * 300, side++ * 500, 300, 500, eye, new P3(0, 1.05f, 0), 48, whole, pose);
            }
            sheet.Save(Path.Combine(sOut, "figures.png"));
            Draw(close, 0, 0, 600, 600, new P3(0.55f, 0.75f, 0.9f), new P3(0.12f, 0.75f, 0.2f), 45, whole, Pose("knees up"));          // the top of the leg guards
            Draw(close, 600, 0, 600, 600, new P3(0.35f, 1.55f, 0.9f), new P3(0.12f, 1.35f, 0.05f), 45, whole, Pose("arm across"));     // the straps
            Draw(close, 1200, 0, 600, 600, new P3(0.62f, 1.28f, 0.85f), new P3(0.17f, 1.42f, 0), 42, whole, Pose("arms up"));          // the shoulder
            Draw(close, 0, 600, 600, 600, new P3(0.62f, 1.28f, -0.85f), new P3(0.17f, 1.42f, 0), 42, whole, Pose("arms up"));
            Draw(close, 600, 600, 600, 600, new P3(0.5f, 0.6f, 1), new P3(0.12f, 0.6f, 0), 45, whole, Pose("hanging"));
            Draw(close, 1200, 600, 600, 600, new P3(0.4f, 1.3f, 1), new P3(0.05f, 1.2f, 0), 45, whole, Pose("reach"));
            close.Save(Path.Combine(sOut, "close.png"));
        }

        // What the player sees looking down by 30 to 89 degrees, with the hips where the rules leave them. Below: after the thrusters pulled them back under the view.
        static void Own(List<PartMesh> seen)
        {
            var feel = new BodyFeel(); var clips = new BodyClips(new ClipStore(), sBody); var sheet = new Picture(5 * 480, 2 * 270); var down = new[] { 30, 50, 65, 80, 89 };
            for (var i = 0; i < down.Length; i++) for (var used = 0; used < 2; used++)
            {
                var m = new BodyMotion(sBody); clips.Step(feel, 1 / 60f, Push.None, Tool.None); var now = new BodyInput { Seconds = 1 / 60f, Eyes = new P3(0, 1.7f, 0), View = Q4.None, Exact = true };
                for (var f = 0; f < 120; f++) { now.View = Q4.About(P3.Right, down[i] * Math.Min(1, f / 60f)); now.Used = used == 1 && f > 60 && f < 75; m.Step(feel, now, clips.Pose); }
                foreach (var part in seen)
                {
                    Posed(m.Joints, part, out var at, out var o); for (var k = 0; k < at.Length; k++) { at[k] = m.Place + m.Turned * at[k]; o[k] = m.Turned * o[k]; }
                    var view = now.View; sheet.Draw(i * 480, used * 270, 480, 270, now.Eyes, view, 72, at, o, part.Tri, Colour(part.Kind));
                }
            }
            sheet.Save(Path.Combine(sOut, "own.png"));
        }

        static void Cuts(BodyShape suit)
        {
            var sheet = new Picture(6 * 400, 600); var number = 0; var clock = new Stopwatch(); var standing = Pose("hanging");
            Action<string, Func<Wounded[]>, P3> show = (what, cut, apart) =>
            {
                clock.Restart(); var made = cut(); var ms = clock.ElapsedMilliseconds; if (made == null) { Console.WriteLine("  " + what + ": MISSED"); return; }
                clock.Restart(); var meshes = made.Select(m => m.Shape.Whole(m.Same)).ToArray();
                Console.WriteLine("  " + what + ": " + ms + " ms and " + clock.ElapsedMilliseconds + " ms for " + meshes.Sum(m => m.Count) + " new meshes, the largest " + meshes.SelectMany(m => m).Max(m => m.At.Length) + " points");
                for (var h = 0; h < made.Length; h++) Draw(sheet, number * 400, 0, 400, 600, new P3(1.2f, 1.5f, 2.4f), new P3(0, 1, 0), 50, made[h].Shape.Whole(), standing, h == 0 ? new P3() : apart);
                number++;
            };
            Console.WriteLine("cuts, on one thread:"); var pose = standing.Pose; Func<P3, P3, Wounded[]> two = (at, normal) => Wound.InTwo(sBody, suit, pose, normal.Unit, P3.Dot(at, normal.Unit));
            show("waist", () => two(standing.At(Bones.Spine1) + P3.Up * 0.1f, new P3(0.2f, 1, 0)), -P3.Up * 0.25f); show("neck", () => two(standing.At(Bones.Neck2), P3.Up), -P3.Up * 0.25f);
            show("thighs", () => two(P3.Mix(standing.At(Bones.RightHip), standing.At(Bones.RightKnee), 0.5f), new P3(0, 1, 0.8f)), -P3.Up * 0.25f); show("lengthways", () => two(standing.At(Bones.Spine2) + P3.Right * 0.03f, P3.Right), -P3.Right * 0.3f);
            show("two holes", () =>
            {
                var chest = Wound.Hole(sBody, suit, Bones.Spine2, new P3(0.08f, 0.02f, 0.6f), -P3.Ahead, 0.025f); if (chest == null) return null;
                var leg = Wound.Hole(sBody, chest.Shape, Bones.RightHip, new P3(0, -0.22f, 0.6f), -P3.Ahead, 0.025f); return leg == null ? null : new[] { leg };
            }, new P3());
            clock.Restart(); var torn = Wound.Torn(sBody, suit, Wound.Tears); Console.WriteLine("  torn at every joint: " + (torn == null ? "MISSED" : torn.Count + " pieces in " + clock.ElapsedMilliseconds + " ms"));
            // Drawn apart, each away from the belt.
            if (torn != null) foreach (var one in torn) { var bones = Enumerable.Range(0, Bones.Count).Where(one.Shape.Has).ToArray(); var middle = new P3(); foreach (var b in bones) middle += standing.At(b) * (1f / bones.Length); Draw(sheet, number * 400, 0, 400, 600, new P3(1.6f, 1.9f, 3.2f), new P3(0, 1, 0), 50, one.Shape.Whole(), standing, (middle - new P3(0, 1, 0)) * 0.45f); }
            sheet.Save(Path.Combine(sOut, "cuts.png"));
        }

        // When cutting has failed: above the pieces of a cut suit, below the same ones shown with the whole suit. Drawn apart by the same way.
        static void StandIns(BodyShape suit)
        {
            var sheet = new Picture(8 * 400, 1200); var number = 0; var standing = Pose("hanging"); var pose = standing.Pose; var whole = new BodyPiece(sBody); var parts = suit.Whole(); var clock = new Stopwatch();
            Action<string, IList<Wounded>, IList<BodyPiece>> show = (what, made, said) =>
            {
                if (made == null || said == null || made.Count != said.Count) { Console.WriteLine("  " + what + ": DIFFERENT PIECES"); number++; return; }
                var beyond = 0f; clock.Restart(); var lumps = 0;
                for (var h = 0; h < made.Count; h++)
                {
                    for (var b = 0; b < Bones.Count; b++) if (made[h].Shape.Has(b) != said[h].Has(b)) Console.WriteLine("  " + what + ": piece " + h + " DISAGREES about " + Bones.Names[b]);
                    var own = Enumerable.Range(0, Bones.Count).Where(said[h].Has).ToArray(); var middle = new P3(); foreach (var b in own) middle += standing.At(b) * (1f / own.Length); var move = (middle - new P3(0, 1, 0)) * 0.35f;
                    Draw(sheet, number * 400, 0, 400, 600, new P3(1.4f, 1.6f, 2.9f), new P3(0, 1, 0), 50, made[h].Shape.Whole(), standing, move);
                    foreach (var lump in said[h].Lumps().Where(l => l >= 0).Distinct())
                    {
                        var bend = new Bend(standing, said[h].Draw(lump, whole)); lumps++;
                        foreach (var p in parts)
                        {
                            bend.Skin(new BodyShape { At = p.At, Out = p.Out, Skin = p.Skin }, out var at, out var o); for (var i = 0; i < at.Length; i++) { beyond = Math.Max(beyond, own.Min(b => (at[i] - standing.At(b)).Length)); at[i] += move; }
                            sheet.Draw(number * 400, 600, 400, 600, new P3(1.4f, 1.6f, 2.9f), LookAt(new P3(1.4f, 1.6f, 2.9f), new P3(0, 1, 0)), 50, at, o, p.Tri, Colour(p.Kind));
                        }
                    }
                }
                Console.WriteLine("  " + what + ": " + made.Count + " pieces, " + lumps + " lumps, no skin further than " + (beyond * 100).ToString("F0") + " cm from a joint of its own"); number++;
            };
            Console.WriteLine("when cutting fails:"); Action<string, P3, P3> two = (what, at, normal) => { normal = normal.Unit; var away = P3.Dot(at, normal); show(what, Wound.InTwo(sBody, suit, pose, normal, away), whole.InTwo(pose, normal, away)); };
            two("waist", standing.At(Bones.Spine1) + P3.Up * 0.1f, new P3(0.2f, 1, 0)); two("neck", standing.At(Bones.Neck2), P3.Up); two("thighs", P3.Mix(standing.At(Bones.RightHip), standing.At(Bones.RightKnee), 0.5f), new P3(0, 1, 0.8f)); two("lengthways", standing.At(Bones.Spine2) + P3.Right * 0.03f, P3.Right);
            Action<string, int, float> off = (what, bone, along) => { var way = (sBody.SkinTurned[bone].Back * (sBody.SkinAt[bone + 1] - sBody.SkinAt[bone])).Unit; show(what, Wound.Off(sBody, suit, bone, way, along), whole.Off(bone, way, along)); };
            off("upper arm", Bones.RightShoulder, 0.16f); off("forearm", Bones.LeftElbow, 0.1f); off("shin", Bones.RightKnee, 0.2f);
            show("torn at every joint", Wound.Torn(sBody, suit, Wound.Tears), whole.Torn(Wound.Tears)); sheet.Save(Path.Combine(sOut, "instead.png"));
        }

        static Q4 LookAt(P3 eye, P3 look)
        {
            var way = (look - eye).Unit; var right = P3.Cross(P3.Up, way).Unit; var up = P3.Cross(way, right);
            return new Matrix(new[] { right.X, up.X, way.X, 0, right.Y, up.Y, way.Y, 0, right.Z, up.Z, way.Z, 0 }).Turn;
        }

        // One limb off someone who lives on: at any place and slanted, as Across makes it from a saw's plane. Below it the same on the arms that the game shows of oneself, and both ends from near by.
        static void Limbs(BodyShape suit)
        {
            var sheet = new Picture(9 * 400, 1800); var number = 0; var clock = new Stopwatch(); var standing = Pose("hanging"); var spots = new HashSet<long>(suit.At.Select(Slicer.Spot)); var arms = new Joints(sArms); arms.Set(standing.Pose);
            var holes = new Picture(9 * 400, 800); var whole = suit.Whole();
            Console.WriteLine("limbs, on one thread:");
            foreach (var cut in new[] { new[] { Bones.RightShoulder, 9, 30 }, new[] { Bones.RightShoulder, 20, 40 }, new[] { Bones.LeftElbow, 12, 90 }, new[] { Bones.RightHand, 3, 0 }, new[] { Bones.LeftHip, 14, 80 }, new[] { Bones.RightKnee, 30, 45 }, new[] { Bones.RightKnee, 30, -45 }, new[] { Bones.LeftFoot, 9, 45 }, new[] { Bones.RightShoulder, 14, 0 } })
            {
                var bone = cut[0]; var along = sBody.SkinTurned[bone].Back * (sBody.SkinAt[bone == Bones.RightHand ? bone + 4 : bone + 1] - sBody.SkinAt[bone]).Unit; var normal = Q4.About(P3.Cross(along, P3.Ahead).Unit, cut[2]) * along; var what = Bones.Names[bone] + " at " + cut[1] + " cm, " + cut[2] + " degrees";
                if (!Wound.Across(sBody, suit, ref bone, along * (cut[1] / 100f), ref normal, out var away)) { Console.WriteLine("  " + what + ": DEADLY"); number++; continue; }
                clock.Restart(); var two = Wound.Off(sBody, suit, bone, normal, away); var ms = clock.ElapsedMilliseconds; if (two == null) { Console.WriteLine("  " + what + ": MISSED"); number++; continue; }
                clock.Restart(); var meshes = two.Select(m => m.Shape.Whole(m.Same)).ToArray(); var points = meshes.SelectMany(m => m).Max(m => m.At.Length); var second = clock.ElapsedMilliseconds;
                for (var h = 0; h < 2; h++) Draw(sheet, number * 400, 0, 400, 600, new P3(Bones.Limb(bone) % 2 == 0 ? 1.4f : -1.4f, 1.2f, 2f), new P3(0, 1, 0), 50, two[h].Shape.Whole(), standing, h == 1 ? new P3() : new P3(0, -0.15f, 0.1f));
                // The stump and the loose end, from near by and from where one can see into them.
                Wound.Stump(sBody, bone, normal, away, out var stump); var end = standing.At(bone) + standing.Turned(bone) * stump; var faces = standing.Turned(bone) * normal; var beside = P3.Cross(faces, P3.Ahead).Unit * (Bones.Limb(bone) % 2 == 0 ? 1 : -1);
                for (var h = 0; h < 2; h++) Draw(sheet, number * 400, 1000 + h * 400, 400, 400, end + (faces * (h == 1 ? 0.4f : -0.4f) + P3.Ahead * 0.3f + beside * 0.25f), end, 50, two[h].Shape.Whole(), standing);
                // Whether one can look into the body anywhere around the cut: from 14 sides, with the inside of cloth and flesh in a loud colour. Not from where the whole suit shows it too, as the eye is in the body there.
                var open = "";
                for (var h = 0; h < 2; h++)
                {
                    var parts = two[h].Shape.Whole(); var most = -1; var worst = new P3(); var good = 0;
                    for (var i = 0; i < 27; i++)
                    {
                        var way = new P3(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1); if (way.Length < 0.5f || (way.Length > 1.1f && way.Length < 1.5f)) continue; var eye = end + way.Unit * 0.35f;
                        var before = new Picture(150, 150); Draw(before, 0, 0, 150, 150, eye, end, 60, whole, standing, new P3(), true); if (before.Inside() > 40) continue;
                        var now = new Picture(150, 150); Draw(now, 0, 0, 150, 150, eye, end, 60, parts, standing, new P3(), true); good++; if (now.Inside() > most) { most = now.Inside(); worst = eye; }
                    }
                    if (good > 0) Draw(holes, number * 400, h * 400, 400, 400, worst, end, 60, parts, standing, new P3(), true); open += (h == 0 ? ", insides seen of what comes off: " : ", of the rest: ") + Math.Max(0, most) + " dots of 22500";
                }
                // How much was parted beside the plane.
                var split = ""; foreach (var kind in new[] { SuitPart.Cloth, SuitPart.Pads, SuitPart.Gloves })
                {
                    var most = 0f; var places = new HashSet<long>(); foreach (var q in two[1].Shape.Parts.Where(q => q.Kind == kind)) for (var t = q.First; t < q.First + q.Count; t++) { var place = two[1].Shape.At[two[1].Shape.Tri[t]]; if (spots.Contains(Slicer.Spot(place))) continue; var off = Math.Abs(P3.Dot(place - sBody.SkinAt[bone], sBody.SkinTurned[bone] * normal) - away); if (off > 0.001f) { places.Add(Slicer.Spot(place)); most = Math.Max(most, off); } }
                    if (places.Count > 0) split += ", " + kind + " parted beside the plane at " + places.Count + " places, up to " + (most * 100).ToString("F0") + " cm from it";
                }
                var own = "";
                if (Bones.IsArm(bone))
                {
                    clock.Restart(); var mine = Wound.Off(sArms, sOwn, bone, normal, away); own = mine == null ? "; own arms: MISSED" : "; own arms: " + clock.ElapsedMilliseconds + " ms";
                    var right = Bones.Limb(bone) == 4; var at = arms.At(right ? Bones.RightElbow : Bones.LeftElbow); if (mine != null) for (var h = 0; h < 2; h++) Draw(sheet, number * 400, 600, 400, 400, at + new P3(right ? 0.7f : -0.7f, 0.3f, 0.6f), at, 50, mine[h].Shape.Whole(), arms, h == 1 ? new P3() : new P3(0, -0.12f, 0.08f));
                }
                Console.WriteLine("  " + what + ": " + ms + " ms and " + second + " ms for " + meshes.Sum(m => m.Count) + " new meshes, the largest " + points + " points, leaning " + Math.Round(Math.Acos(Math.Min(1, P3.Dot(normal, along))) * Q4.Degrees) + " degrees" + split + open + own);
                number++;
            }
            sheet.Save(Path.Combine(sOut, "limbs.png")); holes.Save(Path.Combine(sOut, "holes.png"));
        }

        static void Draw(Picture into, int x, int y, int w, int h, P3 eye, P3 look, float fov, List<PartMesh> parts, Joints pose, P3 move = new P3(), bool inside = false)
        {
            var view = LookAt(eye, look);
            foreach (var p in parts) { Posed(pose, p, out var at, out var o); for (var i = 0; i < at.Length; i++) at[i] += move; into.Draw(x, y, w, h, eye, view, fov, at, o, p.Tri, Colour(p.Kind), inside && (p.Kind == SuitPart.Cloth || p.Kind == SuitPart.Gloves || p.Kind == SuitPart.Flesh)); }
        }

        // Cloth in blue and pads in yellow, so that one coming through the other shows.
        static P3 Colour(SuitPart kind)
        {
            switch (kind)
            {
                case SuitPart.Cloth: return new P3(0.25f, 0.45f, 0.85f);
                case SuitPart.Pads: return new P3(0.95f, 0.75f, 0.2f);
                case SuitPart.Plate: return new P3(0.85f, 0.85f, 0.85f);
                case SuitPart.Gloves: return new P3(0.3f, 0.75f, 0.4f);
                case SuitPart.Flesh: return new P3(0.85f, 0.12f, 0.12f);
                case SuitPart.Patch: return new P3(0.56f, 0.57f, 0.59f);   // as BodyCuts.Grey
                default: return new P3(0.6f, 0.6f, 0.65f);
            }
        }

        // Triangles with a depth for each dot, lit from the eye and a little above. Several can share a picture, each in its own field.
        sealed class Picture
        {
            readonly int mWide, mHigh; readonly byte[] mDots; readonly float[] mDepth;
            public Picture(int wide, int high) { mWide = wide; mHigh = high; mDots = Enumerable.Repeat((byte)16, wide * high * 3).ToArray(); mDepth = Enumerable.Repeat(float.MaxValue, wide * high).ToArray(); }

            public void Draw(int left, int top, int wide, int high, P3 eye, Q4 view, float fov, P3[] at, P3[] outward, int[] tri, P3 colour, bool inside = false)
            {
                const float Near = 0.06f; var size = high / 2f / (float)Math.Tan(fov / 2 / Q4.Degrees); var light = view * new P3(-0.3f, 0.5f, -0.8f).Unit; var p = at.Select(a => view.Back * (a - eye)).ToArray();
                for (var t = 0; t < tri.Length; t += 3)
                {
                    int i = tri[t], j = tri[t + 1], k = tri[t + 2]; if (p[i].Z < Near || p[j].Z < Near || p[k].Z < Near) continue;
                    float x0 = wide / 2f + p[i].X / p[i].Z * size, y0 = high / 2f - p[i].Y / p[i].Z * size, x1 = wide / 2f + p[j].X / p[j].Z * size, y1 = high / 2f - p[j].Y / p[j].Z * size, x2 = wide / 2f + p[k].X / p[k].Z * size, y2 = high / 2f - p[k].Y / p[k].Z * size;
                    var area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0); var behind = area < 0; if (Math.Abs(area) <= 1e-6f || (behind && !inside)) continue;   // clockwise is the outside, and here y goes down
                    for (var y = Math.Max(0, (int)Math.Min(y0, Math.Min(y1, y2))); y <= Math.Min(high - 1, (int)Math.Max(y0, Math.Max(y1, y2))); y++) for (var x = Math.Max(0, (int)Math.Min(x0, Math.Min(x1, x2))); x <= Math.Min(wide - 1, (int)Math.Max(x0, Math.Max(x1, x2))); x++)
                    {
                        float a = ((x1 - x) * (y2 - y) - (x2 - x) * (y1 - y)) / area, b = ((x2 - x) * (y0 - y) - (x0 - x) * (y2 - y)) / area, c = 1 - a - b; if (a < -0.001f || b < -0.001f || c < -0.001f) continue;
                        var depth = 1 / (a / p[i].Z + b / p[j].Z + c / p[k].Z); var o = (top + y) * mWide + left + x; if (depth >= mDepth[o]) continue;
                        mDepth[o] = depth; if (behind) { mDots[o * 3] = 255; mDots[o * 3 + 1] = 0; mDots[o * 3 + 2] = 255; continue; } var lit = 0.2f + 0.8f * Math.Max(0, P3.Dot((outward[i] * a + outward[j] * b + outward[k] * c).Unit, light));
                        mDots[o * 3] = (byte)(colour.X * lit * 255); mDots[o * 3 + 1] = (byte)(colour.Y * lit * 255); mDots[o * 3 + 2] = (byte)(colour.Z * lit * 255);
                    }
                }
            }

            public void Put(int x, int y, byte r, byte g, byte b) { var o = (y * mWide + x) * 3; mDots[o] = r; mDots[o + 1] = g; mDots[o + 2] = b; }

            // Dots that show the inside of something closed.
            public int Inside() { var n = 0; for (var i = 0; i < mDots.Length; i += 3) if (mDots[i] == 255 && mDots[i + 1] == 0 && mDots[i + 2] == 255) n++; return n; }

            // Dots that show flesh.
            public int Red() { var n = 0; for (var i = 0; i < mDots.Length; i += 3) if (mDots[i] > 40 && mDots[i] > mDots[i + 1] * 4 && mDots[i + 2] < mDots[i] / 2) n++; return n; }

            public void Save(string file)
            {
                using (var f = File.Create(file))
                {
                    f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
                    var head = new MemoryStream(); foreach (var n in new[] { mWide, mHigh }) for (var s = 24; s >= 0; s -= 8) head.WriteByte((byte)(n >> s)); foreach (byte b in new byte[] { 8, 2, 0, 0, 0 }) head.WriteByte(b); Chunk(f, "IHDR", head.ToArray());
                    var body = new MemoryStream(); body.WriteByte(0x78); body.WriteByte(1); uint a1 = 1, a2 = 0; var row = new byte[mWide * 3 + 1];
                    using (var z = new DeflateStream(body, CompressionLevel.Fastest, true)) for (var y = 0; y < mHigh; y++) { Array.Copy(mDots, y * mWide * 3, row, 1, mWide * 3); z.Write(row, 0, row.Length); foreach (var b in row) { a1 = (a1 + b) % 65521; a2 = (a2 + a1) % 65521; } }
                    var sum = a2 << 16 | a1; for (var s = 24; s >= 0; s -= 8) body.WriteByte((byte)(sum >> s)); Chunk(f, "IDAT", body.ToArray()); Chunk(f, "IEND", new byte[0]);
                }
            }

            static readonly uint[] sTable = Enumerable.Range(0, 256).Select(n => { var c = (uint)n; for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c; }).ToArray();
            static void Chunk(Stream f, string name, byte[] data)
            {
                var all = Encoding.ASCII.GetBytes(name).Concat(data).ToArray(); var c = 0xFFFFFFFF; foreach (var b in all) c = sTable[(c ^ b) & 255] ^ (c >> 8); c ^= 0xFFFFFFFF;
                Action<uint> write = v => { for (var s = 24; s >= 0; s -= 8) f.WriteByte((byte)(v >> s)); };
                write((uint)data.Length); f.Write(all, 0, all.Length); write(c);
            }
        }
    }
}
