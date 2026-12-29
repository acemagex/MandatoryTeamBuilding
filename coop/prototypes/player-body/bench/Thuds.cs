// How a living body gives way to a blow, on the real suit, for the video: a push against chest, back and side, the hull against chest and back, and a loose part against the side, each at 5, 10 and 20 m/s. Each as a clip, and beside it where the eyes go, what struck him, and all that flies off, frame by frame.
// With pictures, with how deep hands and forearms go into the suit, and with how far any of it goes into what struck him.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static partial class Bench
    {
        const float Rests = 4.8f, Springs = 0.05f, Ball = 0.3f;   // seconds after the blow; how much of the speed the hull gives back (measured in play: nearly nothing); how far from the eyes the game's own shape for a player ends
        const float Size = 0.7f;   // metres: a loose part of 300 kg, as a box. The game's ball round the eyes meets it, so it touches at the height of the head: with the middle of its upper edge, and all of it is below that

        // To: towards what struck him. Weighs: kg of the loose part.
        sealed class Knock { public string Name; public P3 To; public bool Push; public float Weighs; }
        static readonly Knock[] sKnocks = { new Knock { Name = "push", To = P3.Ahead, Push = true }, new Knock { Name = "push-behind", To = -P3.Ahead, Push = true }, new Knock { Name = "push-flank", To = P3.Right, Push = true }, new Knock { Name = "hull", To = P3.Ahead }, new Knock { Name = "part-in-the-flank", To = P3.Right, Weighs = 300 }, new Knock { Name = "hull-behind", To = -P3.Ahead } };
        static readonly float[] sSpeeds = { 5, 10, 20 };

        static Vec Of(P3 p) { return new Vec(p.X, p.Y, p.Z); }

        static void Thuds(BodyShape suit, string some)
        {
            var whole = suit.Whole(); whole.Add(Thrusters()); var calm = new Player(); Do(Calm)(calm); calm.Looks = Q4.About(P3.Right, -50); Do(1)(calm); Helmets(" of somebody who only looks up by 50 degrees", calm.Film, (int)(Calm / Frame), whole);
            var times = new[] { 0.03f, 0.1f, 0.25f, 0.6f, 1.2f, 2.2f, 3.4f }; const int Wide = 250, High = 350;
            foreach (var knock in sKnocks.Where(k => some == "" || k.Name.Contains(some)))
            {
                var sheet = new Picture(times.Length * Wide, sSpeeds.Length * High);
                for (var s = 0; s < sSpeeds.Length; s++)
                {
                    // He flies into the hull. A push and a loose part meet him at rest.
                    var speed = sSpeeds[s]; bool solid = !knock.Push, hull = solid && knock.Weighs == 0, loose = solid && !hull;
                    // How fast both go on, away from what struck him. A loose part stays right behind him: with so little spring they part by a twentieth of the speed.
                    float his = hull ? speed * Springs : knock.Push ? speed : speed * knock.Weighs * (1 + Springs) / (knock.Weighs + 50), its = loose ? speed * (knock.Weighs - 50 * Springs) / (knock.Weighs + 50) : 0; var after = knock.To * -his;
                    var p = new Player { Thuds = new Thud(sBody), Fastest = 100 }; if (hull) { p.Speed = knock.To * speed; p.Hull = p.Eyes + knock.To * (Ball + speed * (float)Math.Round(Calm / Frame) * Frame); p.Out = -knock.To; } Do(Calm)(p); var hit = p.Film.Count; var feet = p.Motion.Turned * -P3.Up * 1.2f; P3 at = p.Eyes + knock.To * Ball, out_ = -knock.To; p.Meets(knock.To, speed, knock.Push, loose); p.Speed = after;
                    P3 Face(int f) { if (!loose) return at; var since = (f - hit + 1) * Frame; return at - knock.To * ((since > 0 ? its : speed) * since); }   // where the place that touches him is in that frame, also before it does
                    bool Wall(Vec from, Vec to, out Contact what)
                    {
                        what = default; float a = P3.Dot(new P3(from.X, from.Y, from.Z) - at, out_), b = P3.Dot(new P3(to.X, to.Y, to.Z) - at, out_); if (!hull || a < 0 || b >= 0) return false;
                        var t = a / (a - b); what = new Contact { At = new Vec(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t, from.Z + (to.Z - from.Z) * t), Normal = Of(out_), On = sSpeeds }; return true;
                    }
                    var blood = new Blood { Level = Gore.Full }; var hard = Blood.Hard(speed); int bits = 0, drops = 0;   // as OurBlood.Hit does it, where there is no air
                    if (solid) { if (Blood.TearsSuit(speed, 0, false)) bits = blood.Make(Spill.Torn, Of(at), Of(out_), hard, false, 7, Of(after), down: Of(feet)); if (Blood.DrawsBlood(speed, 0, false)) drops = blood.Make(Spill.Impact, Of(at), Of(out_), hard, false, 8, Of(after), meets: Wall, down: Of(feet)); }
                    var flies = new List<string>(); for (var f = 0; f < hit; f++) flies.Add("");
                    for (var i = (int)Math.Round(Rests / Frame); i > 0; i--) { Do(Frame)(p); blood.Step(Frame, Wall); flies.Add(Flying(blood)); }
                    var name = "thud-" + knock.Name + "-" + speed.ToString("F0", CultureInfo.InvariantCulture); Console.WriteLine("  " + name + ": " + bits + " bits, " + drops + " globules"); Measure(p.Film, hit, whole); Helmets("", p.Film, hit, whole);
                    var down = p.Film.Skip(hit).Max(f => f.Slid.Length); if (down > 0.0005f) Console.WriteLine("     the pack slides down by " + (down * 100).ToString("F1") + " cm"); if (s == sSpeeds.Length - 1 && knock.To.Z > 0) Behind(knock, p.Film, hit, whole);
                    // Whoever looks elsewhere takes the head back while the chest is still folded.
                    if (speed == 10 && knock.To.Z > 0) foreach (var look in new[] { ("aside", Q4.About(P3.Up, 30)), ("up", Q4.About(P3.Right, -25)), ("down", Q4.About(P3.Right, 25)) })
                    {
                        var o = new Player { Thuds = new Thud(sBody), Fastest = 100 }; Do(Calm)(o); var from = o.Film.Count; o.Meets(knock.To, speed, knock.Push, loose); o.Looks = look.Item2; Do(1.5f)(o);
                        Helmets(", looking " + look.Item1 + " with the pack " + (o.Film.Skip(from).Max(f => f.Slid.Length) * 100).ToString("F1") + " cm down,", o.Film, from, whole);
                    }
                    if (s == sSpeeds.Length - 1) Closely(knock, speed, loose, p.Film, hit, whole);

                    // A push has nothing solid. Into a box it is as far as to its nearest side.
                    if (solid)
                    {
                        var side = P3.Cross(P3.Up, knock.To);
                        var into = new Dictionary<string, KeyValuePair<float, float>>();
                        for (var f = hit - (hull ? 3 : 0); f < p.Film.Count; f += f < hit + 12 ? 1 : 6)   // hit - 1 is when he is there
                        {
                            var j = Standing(p.Film[f]); foreach (var m in Slid(whole, p.Film[f]))
                            {
                                Posed(j, m, out var corner, out _); for (var i = 0; i < corner.Length; i++)
                                {
                                    var from = Face(f) - (p.Film[f].Turned * (corner[i] - j.At(Bones.Pelvis)) + p.Film[f].Hips + p.Film[f].Eyes); var deep = P3.Dot(from, out_); if (loose) deep = Math.Min(Math.Min(deep, Size - deep), Math.Min(Math.Min(from.Y, Size - from.Y), Size / 2 - Math.Abs(P3.Dot(from, side)))); if (deep <= 0.01f) continue;
                                    var most = i * 4; for (var k = most + 1; k < i * 4 + 4; k++) if (m.Skin.Weight[k] > m.Skin.Weight[most]) most = k;
                                    var part = (m.Kind == SuitPart.Pack ? "the pack" : Bones.Names[Bones.Worked(m.Skin.Bone[most])].Substring(4)) + (f < hit + 0.35f / Frame ? " at first" : ""); into.TryGetValue(part, out var was); if (deep > was.Key) into[part] = new KeyValuePair<float, float>(deep, (f - hit) * Frame);
                                }
                            }
                        }
                        Console.WriteLine((hull ? "     in the hull: " : "     in the part: ") + (into.Count == 0 ? "nothing" : string.Join("; ", into.OrderByDescending(e => e.Value.Key).Select(e => e.Key + " " + (e.Value.Key * 100).ToString("F1") + " cm at " + e.Value.Value.ToString("F1") + " s"))));
                    }
                    for (var t = 0; t < times.Length; t++) { var pose = new Joints(sBody); pose.Set(Whole(p.Film[hit + (int)(times[t] / Frame)])); var middle = new P3(0, 1.15f, 0); Draw(sheet, t * Wide, s * High, Wide, High, middle + (knock.To.X != 0 ? new P3(0, 0.1f, 3) : new P3(3, 0.1f, 0)), middle, 45, Slid(whole, p.Film[hit + (int)(times[t] / Frame)]), pose); }
                    Out(name, p.Film); Beside(name, knock, speed, p.Film, at, out_, loose ? Face : (Func<int, P3>)null, flies);
                }
                sheet.Save(Path.Combine(sOut, "thuds-" + knock.Name + ".png"));
            }
            if (some == "") OwnEyes(suit);
        }

        // How deep the helmet is in the pack or in the chest plate, ten times a second, and before the blow, as it lies against both in the resting suit already.
        static void Helmets(string when, List<Snap> film, int hit, List<PartMesh> whole)
        {
            var found = new Dictionary<string, KeyValuePair<float, float>>(); var helmet = whole.Where(m => m.Kind == SuitPart.Helmet).ToList();
            System.Threading.Tasks.Parallel.ForEach(Enumerable.Range(0, (film.Count - hit) / 6 + 1).Select(i => hit - 6 + i * 6), f =>
            {
                var j = Standing(film[f]); var points = new List<P3>(); foreach (var m in helmet) { Posed(j, m, out var at, out _); points.AddRange(at); }
                foreach (var kind in new[] { SuitPart.Pack, SuitPart.Plate })
                {
                    var corner = new List<P3>(); foreach (var m in Slid(whole, film[f]).Where(w => w.Kind == kind)) { Posed(j, m, out var at, out _); corner.AddRange(m.Tri.Select(t => at[t])); }
                    var deep = new List<P3>(); Within(points, corner, deep, 300); var name = (kind == SuitPart.Pack ? "the pack" : "the chest plate") + (f <= hit ? " before" : "");
                    foreach (var q in deep) { var near = corner.Min(c => (c - q).Length); lock (found) { found.TryGetValue(name, out var most); if (near > most.Key) found[name] = new KeyValuePair<float, float>(near, (f - hit) * Frame); } }
                }
            });
            Console.WriteLine("     the helmet" + when + " in " + (found.Count == 0 ? "nothing" : string.Join("; ", found.OrderByDescending(e => e.Value.Key).Select(e => e.Key + " " + (e.Value.Key * 100).ToString("F1") + " cm at " + e.Value.Value.ToString("F1") + " s"))));
        }

        // What the player sees of the own body meanwhile: how near it comes to the own eyes at 20 m/s, with the lean and without. The camera cuts open what is nearer than 6 cm ahead, and the corners of that window are 11 cm from the eye:
        // nothing further away than that can be cut. thuds-own.png: from the own eyes, looking ahead and down, with the lean and below that without.
        static void OwnEyes(BodyShape suit)
        {
            OwnView.Take(suit, sEyes, out var seen, out _); var times = new[] { 0f, 0.1f, 0.25f, 0.6f, 1.2f }; var downs = new[] { 0f, 40, 75 }; const int Wide = 384, High = 216; var sheet = new Picture(times.Length * Wide, 3 * downs.Length * 2 * High); var row = 0; var usual = new BodyFeel().BlowLean;
            foreach (var knock in sKnocks.Where(k => !k.Push)) foreach (var down in downs) foreach (var lean in new[] { usual, 0 })
            {
                Dials.List.Pretend(Dials.Body.BlowLean, lean); var loose = knock.Weighs > 0; var view = Q4.About(P3.Right, down);
                var p = new Player { Thuds = new Thud(sBody), Fastest = 100, Own = true, Looks = view }; Do(Calm)(p); var hit = p.Film.Count; p.Meets(knock.To, 20, false, loose); Do(3)(p); var most = float.MaxValue; var when = 0f; var what = ""; var before = float.MaxValue; var one = new object();
                System.Threading.Tasks.Parallel.ForEach(Enumerable.Range(0, (p.Film.Count - hit) / 3 + 1).Select(i => hit - 1 + i * 3).Where(f => f < p.Film.Count), f =>
                {
                    var j = Standing(p.Film[f]); var eyes = j.Eyes; var looks = p.Film[f].Turned.Back * view;
                    foreach (var m in seen)
                    {
                        Posed(j, m, out var at, out _);
                        for (var c = 0; c < m.Tri.Length; c += 3)
                        {
                            P3 x = at[m.Tri[c]] - eyes, y = at[m.Tri[c + 1]] - eyes, z = at[m.Tri[c + 2]] - eyes; if (Math.Min(x.Length, Math.Min(y.Length, z.Length)) > 0.4f) continue;
                            // Close enough: seven by seven places on it, of those that the camera can have in its picture.
                            for (var u = 0; u <= 6; u++) for (var v = 0; v <= 6 - u; v++)
                            {
                                var q = x + (y - x) * (u / 6f) + (z - x) * (v / 6f); var s = looks.Back * q; if (s.Z <= 0 || Math.Abs(s.Y) > s.Z * 0.727f || Math.Abs(s.X) > s.Z * 1.292f) continue;   // 72 degrees from top to bottom, 16 to 9
                                var near = q.Length; lock (one) { if (f < hit) before = Math.Min(before, near); else if (near < most) { most = near; when = (f - hit) * Frame; what = m.Name; } }
                            }
                        }
                    }
                });
                Func<float, string> cm = d => d > 1 ? "nothing within 40 cm" : (d * 100).ToString("F1") + " cm";
                Console.WriteLine("  own eyes, " + knock.Name + " at 20 m/s, looking " + down.ToString("F0") + " degrees down, lean " + lean.ToString("F0") + ": nearest " + cm(most) + (most > 1 ? "" : " (" + what + " at " + when.ToString("F2") + " s)") + ", before the blow " + cm(before) + (most < 0.107f ? "  LOOK" : ""));
                for (var t = 0; t < times.Length; t++) { var f = hit - 1 + (int)Math.Round(times[t] / Frame); var j = Standing(p.Film[f]); var eyes = j.Eyes; Draw(sheet, t * Wide, row * High, Wide, High, eyes, eyes + p.Film[f].Turned.Back * (view * P3.Ahead), 72, seen, j); }
                row++;
            }
            Dials.List.Pretend(Dials.Body.BlowLean, usual); sheet.Save(Path.Combine(sOut, "thuds-own.png"));
        }

        // The neck from near by, at the hardest blow: as it is, and for a player who looks up or down meanwhile. Then the head doesn't go on, and it is the furthest from the chest.
        static void Closely(Knock knock, float speed, bool loose, List<Snap> film, int hit, List<PartMesh> whole)
        {
            var sheet = new Picture(4 * 480, 3 * 480);
            for (var row = 0; row < 3; row++)
            {
                if (row > 0)
                {
                    var p = new Player { Thuds = new Thud(sBody), Fastest = 100 }; Do(Calm)(p); hit = p.Film.Count; p.Meets(knock.To, speed, knock.Push, loose); p.Looks = Q4.About(P3.Right, row == 1 ? -25 : 25); Do(1.5f)(p); film = p.Film; Helmets(row == 1 ? ", looking up," : ", looking down,", film, hit, whole);
                }
                var at = 0; foreach (var time in new[] { 0.25f, 0.6f }) foreach (var from in new[] { new P3(1.6f, 0.25f, 0), new P3(0.8f, 0.2f, 1.4f) }) { var now = film[hit + (int)(time / Frame)]; var pose = Standing(now); var middle = pose.At(Bones.Neck1) + new P3(0, 0.05f, 0); Draw(sheet, at++ * 480, row * 480, 480, 480, middle + from, middle, 32, Slid(whole, now), pose); }
            }
            sheet.Save(Path.Combine(sOut, "thuds-near-" + knock.Name + ".png"));
        }

        // The pack may have slid down the back in that frame.
        static List<PartMesh> Slid(List<PartMesh> whole, Snap at)
        {
            if (at.Slid.Length < 1e-5f) return whole; var off = sBody.SkinTurned[Bones.Spine3] * at.Slid;
            return whole.Select(m => m.Kind != SuitPart.Pack ? m : new PartMesh { Name = m.Name, Kind = m.Kind, At = m.At.Select(p => p + off).ToArray(), Out = m.Out, Side = m.Side, Uv = m.Uv, Skin = m.Skin, Tri = m.Tri }).ToList();
        }

        // Its back at the hardest blow, for straps and pads that the pack goes over: from behind on both sides, from below, and from the side. Above as it slides, below as if it stayed.
        static void Behind(Knock knock, List<Snap> film, int hit, List<PartMesh> whole)
        {
            const int Size = 420; var from = new[] { new P3(0.5f, 0.35f, -1.5f), new P3(-0.9f, 0.1f, -1.3f), new P3(0.5f, -0.9f, -1.2f), new P3(1.6f, 0, -0.1f) }; var times = new[] { 0.1f, 0.4f }; var sheet = new Picture(from.Length * times.Length * Size, 2 * Size);
            for (var t = 0; t < times.Length; t++) for (var k = 0; k < from.Length; k++) for (var row = 0; row < 2; row++)
            {
                var now = film[hit + (int)(times[t] / Frame)]; var pose = Standing(now); var chest = pose.Turned(Bones.Spine3); var middle = pose.At(Bones.Spine3) + chest * new P3(0, 0.05f, -0.2f); Draw(sheet, (t * from.Length + k) * Size, row * Size, Size, Size, middle + chest * from[k], middle, 38, row == 0 ? Slid(whole, now) : whole, pose);
            }
            sheet.Save(Path.Combine(sOut, "thuds-pack-" + knock.Name + ".png"));
        }

        // The suit has none of its own, and without it everything looks as if it stayed out of the hull. So there is no measuring without it.
        static PartMesh Thrusters() { var pack = Shape("ThrusterPack", out _); return new PartMesh { Name = "ThrusterPack", Kind = SuitPart.Pack, At = pack.At, Out = pack.Out, Side = pack.Side, Uv = pack.Uv, Skin = Skin.Stiff(pack.At.Length, Bones.Spine3), Tri = pack.Tri }; }

        static string N(float x) { return x.ToString("F3", CultureInfo.InvariantCulture); }
        static string N(P3 p) { return "[" + N(p.X) + ", " + N(p.Y) + ", " + N(p.Z) + "]"; }

        // All that is there now. A bit: its number, place, turn in degrees and size. A globule: number, place, half its width. A stain: place, which way it faces, and how wide.
        static string Flying(Blood b)
        {
            var s = new StringBuilder("\"bits\": ["); var first = true; void Next(string what) { if (!first) s.Append(", "); first = false; s.Append('[').Append(what).Append(']'); } string V(Vec v) => N(v.X) + ", " + N(v.Y) + ", " + N(v.Z);
            foreach (var g in b.Bits) if (g.There) Next(g.Number + ", " + V(g.At) + ", " + V(g.Turn) + ", " + N(g.Size)); s.Append("], \"drops\": ["); first = true;
            foreach (var g in b.Globules) if (g.There) Next(g.Number + ", " + V(g.At) + ", " + N(Blood.Now(g) / 2)); s.Append("], \"stains\": ["); first = true;
            foreach (var w in b.Stains) if (w.There) Next(V(w.At) + ", " + V(w.Normal) + ", " + N(w.Now)); return s.Append(']').ToString();
        }

        // For film.py, 30 times a second: metres in the world, right, up and ahead. In the clip the eyes stay at "standing", so the figure has to be moved by "eyes" less "standing". Everything else is where it is.
        // "pack": metres that the pack has slid down the back in that frame, straight down in the resting suit. Left out where it hasn't.
        // "wall" at the top: where he was struck, and which way is away from it. A loose part has its "size" there too, and in each frame a "wall" of its own: the middle of the upper edge of the side that meets him.
        static void Beside(string name, Knock knock, float speed, List<Snap> film, P3 at, P3 out_, Func<int, P3> face, List<string> flies)
        {
            var each = (int)Math.Round(1 / Frame / Rate); var s = new StringBuilder("{\"hit\": " + N(Calm) + ", \"speed\": " + N(speed) + ", \"rate\": " + Rate + ", \"push\": " + (knock.Push ? "true" : "false") + ", \"weighs\": " + N(knock.Weighs) + ", \"standing\": " + N(sBody.Eyes) + (face == null ? "" : ", \"size\": " + N(Size)) + ",\n");
            if (!knock.Push) s.Append("\"wall\": {\"at\": " + N(at) + ", \"out\": " + N(out_) + "},\n"); s.Append("\"frames\": [\n");
            for (var f = 0; f < film.Count; f += each) s.Append(f == 0 ? "" : ",\n").Append("{\"eyes\": " + N(film[f].Eyes) + (face == null ? "" : ", \"wall\": " + N(face(f))) + (film[f].Slid.Length < 0.0005f ? "" : ", \"pack\": " + N(film[f].Slid.Length)) + (flies[f] == "" ? "" : ", " + flies[f]) + "}"); File.WriteAllText(Path.Combine(sOut, "scenes", name + ".json"), s.Append("\n]}\n").ToString());
        }
    }
}
