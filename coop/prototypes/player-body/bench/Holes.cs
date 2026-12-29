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
            return new[] { flank, thigh, pushes, looks, new Shot { Name = "e-right hand", Bone = Bones.RightHand, At = sBody.SkinAt[Bones.RightHand], From = P3.Ahead }, new Shot { Name = "f-right forearm with a tool", Bone = Bones.RightElbow, At = Along(Bones.RightElbow, 0.5f), From = P3.Ahead, Tool = Tool.Cutter } };
        }

        static void Holes(BodyShape suit, string some)
        {
            sGirth = new Girth(sBody, suit); var file = Path.Combine(sOut, "..", "poses", Flinch.Poses + ".clip"); sSix = Clip.Read(Flinch.Poses, File.ReadAllBytes(file)); var whole = suit.Whole(); var shots = Shots().Concat(some == "" ? new Shot[0] : Others()).Where(s => some == "" || some.Split('+').Any(n => s.Name.StartsWith(n))).ToArray(); var times = new[] { 0.06f, 0.5f, 1.2f, 2.2f, 3.6f, 5, 7 };
            const int Wide = 250, High = 350; var sheets = Enumerable.Range(0, (shots.Length + 2) / 3).Select(i => new Picture(times.Length * Wide, Math.Min(3, shots.Length - i * 3) * 2 * High)).ToArray();
            for (var s = 0; s < shots.Length; s++)
            {
                var shot = shots[s]; var p = new Player { Flinches = new Flinch(sBody, sSix) }; Do(Calm, tool: shot.Tool)(p); var blow = Hit(shot);
                var clock = System.Diagnostics.Stopwatch.StartNew(); p.Struck(blow, shot.Tool != Tool.None); var took = clock.Elapsed.TotalMilliseconds; var hands = p.Hands; var hit = p.Film.Count; var left = After;
                if (shot.Then != null) { Do(shot.Later, tool: shot.Tool)(p); p.Struck(Hit(shot.Then), shot.Tool != Tool.None); left -= shot.Later; } else if (shot.Pushes != Push.None || Q4.Apart(shot.Looks, Q4.None) > 1) { Do(1, tool: shot.Tool)(p); p.Looks = shot.Looks; Do(2, shot.Pushes, tool: shot.Tool)(p); left -= 3; }
                Do(left, tool: shot.Tool)(p);
                Console.WriteLine("  " + shot.Name + ": the search took " + took.ToString("F0") + " ms; right hand " + Told(hands[0]) + "; left hand " + Told(hands[1]) + (shot.Then == null ? "" : "; then right hand " + Told(p.Hands[0]) + "; left hand " + Told(p.Hands[1])));

                Measure(p.Film, hit, whole);
                for (var t = 0; t < times.Length; t++)
                {
                    var snap = p.Film[hit + (int)(times[t] / Frame)]; var pose = new Joints(sBody); pose.Set(Whole(snap)); var middle = new P3(0, 1.15f, 0.1f); var side = shot.From.X > 0.1f || shot.Name.Contains("right") ? 1 : -1; var sheet = sheets[s / 3]; var row = s % 3 * 2;
                    Draw(sheet, t * Wide, row * High, Wide, High, middle + (shot.Name.Contains("back") ? new P3(1.2f, 0.2f, -2.6f) : new P3(0, 0.1f, 2.9f)), middle, 42, whole, pose); Draw(sheet, t * Wide, (row + 1) * High, Wide, High, middle + new P3(2.9f * side, 0.1f, 0.3f), middle, 42, whole, pose);
                }
                Out(shot.Name, p.Film); Beside(shot, blow, p.Film[hit]);
            }
            for (var i = 0; i < sheets.Length; i++) sheets[i].Save(Path.Combine(sOut, "holes-" + (some == "" ? "" : "some-") + (i + 1) + ".png"));
        }

        // How deep hands and forearms are in the suit after a blow at that frame, and how fast everything turns.
        static void Measure(List<Snap> film, int hit, List<PartMesh> whole)
        {
            // Ten times a second by the suit itself, and in the clip as it was before the hit too: what was in the suit already isn't the reaction's. By the part it is in, how many centimetres and when.
            var found = new Dictionary<string, KeyValuePair<float, float>>(); var frames = Enumerable.Range(0, (film.Count - hit) / 6 + 1).Select(i => hit - 6 + i * 6).ToArray();
            System.Threading.Tasks.Parallel.ForEach(frames, f =>
            {
                var j = Standing(film[f]); for (var h = 0; h < 2; h++)
                {
                    Surface(j, whole, h == 0, out var hand, out var fore, out var corner, out var bones);
                    for (var w = 0; w < 2; w++)
                    {
                        var deep = new List<P3>(); Within(w == 0 ? hand : fore, corner, deep, 24);
                        foreach (var q in deep)
                        {
                            var near = float.MaxValue; var on = 0; for (var i = 0; i < corner.Count; i++) { var far = (corner[i] - q).Length; if (far < near) { near = far; on = bones[i]; } }
                            var name = (h == 0 ? "right " : "left ") + (w == 0 ? "hand" : "forearm") + " in " + Bones.Names[on].Substring(4) + (f <= hit ? " before the hit" : ""); lock (found) { found.TryGetValue(name, out var most); if (near > most.Key) found[name] = new KeyValuePair<float, float>(near, (f - hit) * Frame); }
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
            Console.WriteLine("     in the suit: " + (found.Count == 0 ? "nothing" : string.Join("; ", found.OrderByDescending(e => e.Value.Key).Select(e => e.Key + " " + (e.Value.Key * 100).ToString("F1") + " cm at " + e.Value.Value.ToString("F1") + " s"))));
            Console.WriteLine("     hands at most " + fast.ToString("F1") + " m/s, chest " + turn.ToString("F0") + " and head " + head.ToString("F0") + " degrees a second, any joint " + joint + " (" + which + ")");
        }

        // Where the beam meets the outermost layer, from outside in.
        static Blow Hit(Shot shot)
        {
            var bone = shot.Bone; P3 Seen(P3 v) => sBody.SkinTurned[bone].Back * v; var part = Girth.Of(bone); var at = shot.At + shot.From * (part < 0 ? 0.03f : 0.5f); var rest = new Joints(sBody); rest.Set(sBody.Standing);
            while (part >= 0 && sGirth.Depth(rest, part, at) < 0 && P3.Dot(at - shot.At, shot.From) > 0) at -= shot.From * 0.002f;
            var on = Seen(at - sBody.SkinAt[bone]); if (!sGirth.Surface(bone, on, out _, out var faces)) faces = Seen(shot.From); return new Blow { Bone = bone, At = on, Out = faces, Way = -Seen(shot.From) };
        }

        static string Told(Press p) { return p == null ? "stays" : p.Loose ? "is held in front" : "to " + Bones.Names[p.Bone].Substring(4) + ", " + (p.Off * 100).ToString("F0") + " cm from the hole, " + (p.Deep * 100).ToString("F1") + " cm in, " + p.Score.ToString("F1") + " bad"; }

        // The beam and the hole, for film.py: metres, right, up and ahead, as in the clip.
        static void Beside(Shot shot, Blow blow, Snap at)
        {
            var j = new Joints(sBody); j.Set(Whole(at)); var turned = j.Turned(blow.Bone); P3 hole = j.At(blow.Bone) + turned * blow.At, way = (turned * blow.Way).Unit; string Say3(P3 v) => "[" + string.Join(", ", new[] { v.X, v.Y, v.Z }.Select(x => x.ToString("F4", CultureInfo.InvariantCulture))) + "]";
            File.WriteAllText(Path.Combine(sOut, "scenes", shot.Name + ".json"), "{\"hit\": " + Calm.ToString("F2", CultureInfo.InvariantCulture) + ", \"beam\": [" + Say3(hole - way * 2.5f) + ", " + Say3(hole + way * 2.5f) + "], \"seconds\": 0.15, \"hole\": {\"bone\": \"" + Bones.Names[blow.Bone] + "\", \"at\": " + Say3(blow.At) + ", \"out\": " + Say3(blow.Out) + "}, \"tool\": " + (shot.Tool != Tool.None ? "true" : "false") + "}\n");
        }
    }
}
