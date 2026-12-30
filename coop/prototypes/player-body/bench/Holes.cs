// How a living player reacts to a hole, on the real suit: nine hits as the owner wanted to see them, each as a clip with its beam, with pictures and with how deep hands and forearms go into the suit.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        static Girth sGirth; static IBodyMove sSix;
        static IBodyMove Six() => Clip.Read(Flinch.Poses, File.ReadAllBytes(Path.Combine(sOut, "..", "..", "..", "assets", "clips", Flinch.Poses + ".clip")));   // as in the mod
        const float Calm = 1, After = 8.5f;   // seconds before the hit and after it

        // From: the side the beam comes from, in the resting suit. At: a place on its line there. Then, Later: a second one so many seconds after it. Pushes, Looks: what the player does a second after it.
        sealed class Shot { public string Name; public int Bone; public P3 At, From; public Tool Tool; public Shot Then; public float Later; public Push Pushes; public Q4 Looks = Q4.None; }

        static P3 Along(int bone, float share) { return P3.Mix(sBody.SkinAt[bone], sBody.SkinAt[bone + 1], share); }
        static Shot[] Shots() => new[]
        {
            new Shot { Name = "1-belly", Bone = Bones.Spine1, At = new P3(0, 1.08f, 0), From = P3.Ahead }, new Shot { Name = "2-belly-tool", Bone = Bones.Spine1, At = new P3(0, 1.08f, 0), From = P3.Ahead, Tool = Tool.Cutter },
            new Shot { Name = "3-left-flank", Bone = Bones.Spine1, At = new P3(0, 1.16f, -0.03f), From = -P3.Right }, new Shot { Name = "4-right-flank-tool", Bone = Bones.Spine1, At = new P3(0, 1.16f, -0.03f), From = P3.Right, Tool = Tool.Cutter },
            new Shot { Name = "5-back", Bone = Bones.Spine2, At = new P3(0.03f, 1.3f, 0), From = -P3.Ahead }, new Shot { Name = "6-chest-beside-the-plate", Bone = Bones.Spine3, At = new P3(-0.17f, 1.4f, 0), From = P3.Ahead },
            new Shot { Name = "7-left-upper-arm", Bone = Bones.LeftShoulder, At = Along(Bones.LeftShoulder, 0.55f), From = new P3(-0.7f, 0, 0.7f) }, new Shot { Name = "8-left-thigh", Bone = Bones.LeftHip, At = Along(Bones.LeftHip, 0.4f), From = P3.Ahead },
            new Shot { Name = "9-right-shin", Bone = Bones.RightKnee, At = Along(Bones.RightKnee, 0.4f), From = P3.Ahead }
        };

        // Not for the video: what else can come together.
        static Shot[] Others()
        {
            var all = Shots(); Shot Of(int i, string name) { var s = all[i]; return new Shot { Name = name, Bone = s.Bone, At = s.At, From = s.From, Tool = s.Tool }; }
            Shot flank = Of(0, "a-belly, then the left flank"), thigh = Of(6, "b-left upper arm, then the left thigh"), pushes = Of(0, "c-belly, and pushes forward"), looks = Of(0, "d-belly, and looks to the right"); flank.Then = all[2]; flank.Later = 1.2f; thigh.Then = all[7]; thigh.Later = 2; pushes.Pushes = Push.Forward; looks.Looks = Q4.About(P3.Up, 60);
            return new[] { flank, thigh, pushes, looks, new Shot { Name = "e-right hand", Bone = Bones.RightHand, At = sBody.SkinAt[Bones.RightHand], From = P3.Ahead }, new Shot { Name = "f-right forearm with a tool", Bone = Bones.RightElbow, At = Along(Bones.RightElbow, 0.5f), From = P3.Ahead, Tool = Tool.Cutter }, new Shot { Name = "g-left upper arm with a tool", Bone = all[6].Bone, At = all[6].At, From = all[6].From, Tool = Tool.Cutter } };
        }

        static void Holes(BodyShape suit, string some)
        {
            sGirth = new Girth(sBody, suit); sSix = Six(); var whole = suit.Whole(); whole.Add(Thrusters()); var shots = Shots().Concat(some == "" ? new Shot[0] : Others()).Where(s => some == "" || some.Split('+').Any(n => s.Name.StartsWith(n))).ToArray(); var times = new[] { 0.06f, 0.5f, 1.2f, 2.2f, 3.6f, 5, 7 };
            const int Wide = 250, High = 350; var sheets = Enumerable.Range(0, (shots.Length + 2) / 3).Select(i => new Picture(times.Length * Wide, Math.Min(3, shots.Length - i * 3) * 2 * High)).ToArray();
            for (var s = 0; s < shots.Length; s++)
            {
                var shot = shots[s]; var p = new Player { Flinches = new Flinch(sBody, sSix) }; Do(Calm, tool: shot.Tool)(p); var blow = Hit(shot);
                var clock = System.Diagnostics.Stopwatch.StartNew(); p.Struck(blow, shot.Tool != Tool.None); var took = clock.Elapsed.TotalMilliseconds; var hands = p.Hands; var hit = p.Film.Count; var left = After;
                var air = new SuitAir(); p.Air = () => { air.Step(Frame, Dials.Wounds.AirLasts); var push = Gust.Push(p.Motion.Turned * p.Motion.Joints.Turned(blow.Bone) * -blow.Way, false, air.Now); return Gust.Together(push, push.Length); };   // as Gusts.cs has it where there is no air around
                if (shot.Then != null) { Do(shot.Later, tool: shot.Tool)(p); p.Struck(Hit(shot.Then), shot.Tool != Tool.None); left -= shot.Later; } else if (shot.Pushes != Push.None || Q4.Apart(shot.Looks, Q4.None) > 1) { Do(1, tool: shot.Tool)(p); p.Looks = shot.Looks; Do(2, shot.Pushes, tool: shot.Tool)(p); left -= 3; }
                Do(left, tool: shot.Tool)(p);
                Console.WriteLine("  " + shot.Name + ": the search took " + took.ToString("F0") + " ms; right hand " + Told(hands[0]) + "; left hand " + Told(hands[1]) + (shot.Then == null ? "" : "; then right hand " + Told(p.Hands[0]) + "; left hand " + Told(p.Hands[1])));
                if (shot.Then == null) Console.WriteLine("     3 s after the hit the middle of the palm is from the hole: " + string.Join(", ", new[] { true, false }.Select(right => (right ? "right " : "left ") + (Far(p.Film[hit + (int)(3 / Frame)], blow, right) * 100).ToString("F0") + " cm")));

                Measure(p.Film, hit, whole);
                for (var t = 0; t < times.Length; t++)
                {
                    var snap = p.Film[hit + (int)(times[t] / Frame)]; var pose = new Joints(sBody); pose.Set(Whole(snap)); var middle = new P3(0, 1.15f, 0.1f); var side = shot.From.X > 0.1f || shot.Name.Contains("right") ? 1 : -1; var sheet = sheets[s / 3]; var row = s % 3 * 2;
                    Draw(sheet, t * Wide, row * High, Wide, High, middle + (shot.Name.Contains("back") ? new P3(1.2f, 0.2f, -2.6f) : new P3(0, 0.1f, 2.9f)), middle, 42, whole, pose); Draw(sheet, t * Wide, (row + 1) * High, Wide, High, middle + new P3(2.9f * side, 0.1f, 0.3f), middle, 42, whole, pose);
                }
                Out(shot.Name, p.Film); Beside(shot, blow, p.Film, hit); Console.WriteLine("     the air pushes him " + (p.Film[p.Film.Count - 1].Eyes - p.Film[hit].Eyes).Length.ToString("F1") + " m away, at last with " + p.Speed.Length.ToString("F2") + " m/s");
            }
            for (var i = 0; i < sheets.Length; i++) sheets[i].Save(Path.Combine(sOut, "holes-" + (some == "" ? "" : "some-") + (i + 1) + ".png"));
        }

        // How deep hands and forearms are in the suit after a blow at that frame, and how fast everything turns.
        // quick: ten times a second only.
        static void Measure(List<Snap> film, int hit, List<PartMesh> whole, bool quick = false)
        {
            // By the suit itself, in every frame where the map of it says that something is near (sGirth), and ten times a second everything. And in the clip as it was before the hit too: what was in the suit already isn't the reaction's. By the part it is in, how many centimetres and when, and how many while the hands lie still.
            var found = new Dictionary<string, KeyValuePair<float, float>>(); var still = new Dictionary<string, float>(); var often = sGirth != null; var frames = (often && !quick ? Enumerable.Range(hit - 6, film.Count - hit + 6) : Enumerable.Range(0, (film.Count - hit) / 6 + 1).Select(i => hit - 6 + i * 6)).ToArray(); var frequent = new Dictionary<string, HashSet<int>>();
            System.Threading.Tasks.Parallel.ForEach(frames, f =>
            {
                var j = Standing(film[f]); for (var h = 0; h < 2; h++)
                {
                    var all = (f - hit) % 6 == 0; if (!all && !Close(j, h == 0)) continue; Surface(j, whole, h == 0, out var hand, out var fore, out var corner, out var bones);
                    if (!all) { hand = Near(j, h == 0, hand); fore = Near(j, h == 0, fore); }
                    for (var w = 0; w < 2; w++)
                    {
                        var deep = new List<P3>(); Within(w == 0 ? hand : fore, corner, deep, often ? Math.Min(60, (w == 0 ? hand : fore).Count) : 24);
                        foreach (var q in deep)
                        {
                            var near = Off(q, corner, out var nearest); var on = bones[nearest];
                            var name = (h == 0 ? "right " : "left ") + (w == 1 ? "forearm" : Which(j, h == 0, q)) + " in " + Bones.Names[Bones.Worked(on)].Substring(4) + (f <= hit ? " before the hit" : ""); lock (found) { found.TryGetValue(name, out var most); if (near > most.Key) found[name] = new KeyValuePair<float, float>(near, (f - hit) * Frame); if ((f - hit) * Frame > 1.4f && (f - hit) * Frame < 4.6f) { still.TryGetValue(name, out var lies); still[name] = Math.Max(lies, near); } if (near > 0.01f) { if (!frequent.TryGetValue(name, out var when)) frequent[name] = when = new HashSet<int>(); when.Add(f); } }
                        }
                    }
                }
            });
            float fast = 0, turn = 0, head = 0; var joint = 0; var which = "";
            for (var f = hit + 1; f < film.Count; f++)
            {
                Snap a = film[f - 1], b = film[f]; foreach (var wrist in new[] { Bones.LeftHand, Bones.RightHand }) { var i = Array.IndexOf(sJoints, wrist); fast = Math.Max(fast, (b.At[i] - a.At[i]).Length / Frame); }
                Joints x = Standing(a), y = Standing(b); if (f - hit > 0.35f / Frame) { turn = Math.Max(turn, Q4.Apart(x.Turned(Bones.Spine3), y.Turned(Bones.Spine3)) / Frame); head = Math.Max(head, Q4.Apart(x.Turned(Bones.Head), y.Turned(Bones.Head)) / Frame); }
                foreach (var i in sJoints) { var by = Q4.Apart(a.Pose.Turn[i], b.Pose.Turn[i]) / Frame; if (by > joint) { joint = (int)by; which = Bones.Names[i].Substring(4) + " at " + ((f - hit) * Frame).ToString("F1") + " s"; } }
            }
            Console.WriteLine("     in the suit: " + (found.Count == 0 ? "nothing" : string.Join("; ", found.OrderByDescending(e => e.Value.Key).Select(e => e.Key + " " + (e.Value.Key * 100).ToString("F1") + " cm at " + e.Value.Value.ToString("F1") + " s" + (still.TryGetValue(e.Key, out var lies) ? ", " + (lies * 100).ToString("F1") + " lying still" : "") + (often && !quick && frequent.TryGetValue(e.Key, out var when) ? " (" + (when.Count * Frame).ToString("F1") + " s over 1 cm)" : "")))));
            if (often && !quick) Outline(film, hit, whole);
            Console.WriteLine("     hands at most " + fast.ToString("F1") + " m/s, chest " + turn.ToString("F0") + " and head " + head.ToString("F0") + " degrees a second, any joint " + joint + " (" + which + ")");
        }

        // Which part of a hand a point of it is.
        static string Which(Joints j, bool right, P3 at) { var hand = right ? Bones.RightHand : Bones.LeftHand; j.All(out var all, out _); var near = float.MaxValue; var on = 0; for (var i = 0; i < 16; i++) { var far = (all[hand + i] - at).Length; if (far < near) { near = far; on = i; } } return on > 12 ? "thumb" : on > 0 && on % 3 != 1 ? "fingers" : "palm"; }

        // Is any of an arm less than 3 cm from another part of the suit, as the map has them? And which of these points are? Not everything is on that map, such as the hands.
        static bool Close(Joints j, bool right) { var first = right ? Bones.RightShoulder : Bones.LeftShoulder; P3 elbow = j.At(first + 1), wrist = j.At(first + 2), tips = wrist + j.Turned(first + 2) * P3.Right * (right ? 0.19f : -0.19f); return Enumerable.Range(0, 6).Any(i => Deep(j, right, P3.Mix(elbow, wrist, i / 5f)) > -0.09f) || Deep(j, right, P3.Mix(wrist, tips, 0.5f)) > -0.09f || Deep(j, right, tips) > -0.09f; }
        static List<P3> Near(Joints j, bool right, List<P3> points) { return points.Where(p => Deep(j, right, p) > -0.01f).ToList(); }
        // How much deeper hands and arms are in the trunk than at the clip's beginning, by the outside of the suit. The nearest triangle can be a strap or the belt, so Measure said 1.7 cm for a forearm that was 4.7 in the belly.
        static void Outline(List<Snap> film, int hit, List<PartMesh> whole)
        {
            var says = new List<string>();
            for (var h = 0; h < 2; h++) for (var w = 0; w < 3; w++)
            {
                List<float> Now(int f) { var j = Standing(film[f]); Surface(j, whole, h == 0, out var hand, out var fore, out _, out _); return (w == 0 ? hand : w == 1 ? fore : Upper(j, whole, h == 0)).Select(q => Math.Max(0, sGirth.Depth(j, Bones.Pelvis, q))).ToList(); }
                var first = Now(0); if (first.Count == 0) continue; var each = Enumerable.Range(0, film.Count / 6).AsParallel().AsOrdered().Select(i => { var now = Now(i * 6); return now.Count != first.Count ? 0 : now.Select((d, k) => d - first[k]).Max(); }).ToArray();
                var most = Array.IndexOf(each, each.Max()); if (each[most] < 0.01f) continue; var over = Enumerable.Range(0, each.Length).Where(i => each[i] > 0.01f).ToArray();
                says.Add((h == 0 ? "right " : "left ") + (w == 0 ? "hand " : w == 1 ? "forearm " : "upper arm ") + (each[most] * 100).ToString("F1") + " cm at " + ((most * 6 - hit) * Frame).ToString("F1") + " s, over 1 cm from " + ((over[0] * 6 - hit) * Frame).ToString("F1") + " to " + ((over[over.Length - 1] * 6 - hit) * Frame).ToString("F1") + " s: " + string.Join(" ", each.Where((d, i) => i % 5 == 0).Select(d => (d * 100).ToString("F0"))));
            }
            Console.WriteLine("     by the outside of the trunk, more than at the beginning: " + (says.Count == 0 ? "nothing over 1 cm" : string.Join("; ", says)));
        }
        static List<P3> Upper(Joints j, List<PartMesh> whole, bool right)
        {
            var found = new List<P3>(); var on = right ? Bones.RightShoulder : Bones.LeftShoulder; foreach (var m in whole) { Posed(j, m, out var at, out _); for (var i = 0; i < at.Length; i++) { var most = i * 4; for (var k = most + 1; k < i * 4 + 4; k++) if (m.Skin.Weight[k] > m.Skin.Weight[most]) most = k; if (Bones.Worked(m.Skin.Bone[most]) == on) found.Add(at[i]); } } return found;
        }
        static float Deep(Joints j, bool right, P3 at) { var most = -1f; foreach (var part in Girth.Parts) if (Bones.Limb(part) != (right ? 4 : 3)) most = Math.Max(most, sGirth.Depth(j, part, at)); return most; }

        // Where the beam meets the outermost layer, from outside in.
        static Blow Hit(Shot shot)
        {
            var bone = shot.Bone; P3 Seen(P3 v) => sBody.SkinTurned[bone].Back * v; var part = Girth.Of(bone); var at = shot.At + shot.From * (part < 0 ? 0.03f : 0.5f); var rest = new Joints(sBody); rest.Set(sBody.Standing);
            while (part >= 0 && sGirth.Depth(rest, part, at) < 0 && P3.Dot(at - shot.At, shot.From) > 0) at -= shot.From * 0.002f;
            var on = Seen(at - sBody.SkinAt[bone]); if (!sGirth.Surface(bone, on, out _, out var faces)) faces = Seen(shot.From); return new Blow { Bone = bone, At = on, Out = faces, Way = -Seen(shot.From) };
        }

        // As it is drawn, whatever place the search has said.
        static float Far(Snap snap, Blow blow, bool right)
        {
            var j = new Joints(sBody); j.Set(Whole(snap)); var hand = right ? Bones.RightHand : Bones.LeftHand; return (j.At(hand) + j.Turned(hand) * new P3(right ? 0.085f : -0.085f, -0.036f, 0) - j.At(blow.Bone) - j.Turned(blow.Bone) * blow.At).Length;
        }

        static string Told(Press p) { return p == null ? "stays" : p.Loose ? "is held in front" : "to " + Bones.Names[p.Bone].Substring(4) + ", " + (p.Off * 100).ToString("F0") + " cm from the place it was looked for, " + (p.Deep * 100).ToString("F1") + " cm in, " + p.Score.ToString("F1") + " bad"; }

        // The beam and the hole, for film.py: metres, right, up and ahead, as in the clip. And where the eyes go, as for the blows (Thuds.cs): the air that leaves pushes him away. In the clip they stay at "standing".
        static void Beside(Shot shot, Blow blow, List<Snap> film, int hit)
        {
            var at = film[hit]; var each = (int)Math.Round(1 / Frame / Rate); var path = string.Join(",\n", film.Where((s, i) => i % each == 0).Select(s => "{\"eyes\": " + N(s.Eyes - film[0].Eyes + sBody.Eyes) + "}")); var j = new Joints(sBody); j.Set(Whole(at)); var turned = j.Turned(blow.Bone); P3 hole = j.At(blow.Bone) + turned * blow.At, way = (turned * blow.Way).Unit; string Say3(P3 v) => "[" + string.Join(", ", new[] { v.X, v.Y, v.Z }.Select(x => x.ToString("F4", CultureInfo.InvariantCulture))) + "]";
            File.WriteAllText(Path.Combine(sOut, "scenes", shot.Name + ".json"), "{\"hit\": " + Calm.ToString("F2", CultureInfo.InvariantCulture) + ", \"beam\": [" + Say3(hole - way * 2.5f) + ", " + Say3(hole + way * 2.5f) + "], \"seconds\": 0.15, \"hole\": {\"bone\": \"" + Bones.Names[blow.Bone] + "\", \"at\": " + Say3(blow.At) + ", \"out\": " + Say3(blow.Out) + "}, \"tool\": " + (shot.Tool != Tool.None ? "true" : "false") + ", \"rate\": " + Rate + ", \"standing\": " + N(sBody.Eyes) + ",\n\"frames\": [\n" + path + "\n]}\n");
        }
    }
}
