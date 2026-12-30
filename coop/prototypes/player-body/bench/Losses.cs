// How a living player holds what is left of a limb, on the real suit as it is really cut: cuts all along each arm and leg, with pictures and with how deep hands and forearms go into the suit. Some of them also as clips.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        const float Holds = 12, Opens = 5;   // seconds that he holds it in a clip, and after somebody has closed it. What only gets measured is shorter

        // Cm: along the bone, from its joint. Slant: degrees that the cut is tilted. Film: it is written as a clip, for the owner's yes.
        sealed class Loss { public string Name; public int Bone; public float Cm, Slant; public Tool Tool; public bool Film; }

        static IEnumerable<Loss> AllLosses()
        {
            yield return new Loss { Name = "1-right-forearm", Bone = Bones.RightElbow, Cm = 12, Film = true }; yield return new Loss { Name = "2-right-upper-arm", Bone = Bones.RightShoulder, Cm = 17, Film = true };
            yield return new Loss { Name = "3-right-wrist", Bone = Bones.RightElbow, Cm = 21, Film = true }; yield return new Loss { Name = "4-left-forearm", Bone = Bones.LeftElbow, Cm = 12, Film = true };
            yield return new Loss { Name = "5-left-forearm-tool", Bone = Bones.LeftElbow, Cm = 12, Tool = Tool.Cutter, Film = true }; yield return new Loss { Name = "6-right-thigh-tool", Bone = Bones.RightHip, Cm = 24, Tool = Tool.Cutter, Film = true };
            yield return new Loss { Name = "7-left-thigh", Bone = Bones.LeftHip, Cm = 24, Film = true }; yield return new Loss { Name = "8-right-shin-tool", Bone = Bones.RightKnee, Cm = 12, Tool = Tool.Cutter, Film = true };
            yield return new Loss { Name = "9-left-shin", Bone = Bones.LeftKnee, Cm = 24, Film = true };
            foreach (var first in new[] { Bones.RightShoulder, Bones.LeftShoulder, Bones.RightHip, Bones.LeftHip }) foreach (var place in Bones.IsArm(first) ? new[] { 9, 17, 26, 104, 112, 121 } : new[] { 12, 22, 34, 108, 120, 132 }) foreach (var slant in new[] { 0, 45 })
                yield return new Loss { Name = Bones.Names[first + place / 100].Substring(4) + " at " + place % 100 + " cm, " + slant + " degrees", Bone = first + place / 100, Cm = place % 100, Slant = slant };
        }

        static void Losses(BodyShape suit, string some)
        {
            sGirth = new Girth(sBody, suit); sSix = Six(); var all = AllLosses().Where(l => some == "" ? true : some == "films" ? l.Film : some == "cuts" ? !l.Film : some.Split('+').Any(l.Name.Contains)).ToArray();
            float[] times = { 0.4f, 1, 2, 3.5f, 4.8f }; if (some.StartsWith("back+")) times = new[] { Holds + 0.8f, Holds + 1.6f, Holds + 2.4f, Holds + 3.2f, Holds + 4.2f };   // how he lets go of it
            const int Wide = 250, High = 350, Rows = 6; var sheets = Enumerable.Range(0, (all.Length + Rows - 1) / Rows).Select(i => new Picture(times.Length * Wide * 2, Math.Min(Rows, all.Length - i * Rows) * High)).ToArray(); int end_ = 0, above = 0, none = 0;
            if (some.StartsWith("back+")) foreach (var tool in new[] { Tool.None, Tool.Cutter }) { var still = new Player(); Do(Calm + 9, tool: tool)(still); var suited = suit.Whole(); suited.Add(Thrusters()); Console.WriteLine("  nothing happens, " + tool + ": the search took no time"); Outline(still.Film, (int)(Calm / Frame), suited); }
            for (var n = 0; n < all.Length; n++)
            {
                var loss = all[n]; var bone = loss.Bone; if (!Sawn(ref bone, loss.Cm, loss.Slant, out var normal, out var away, out var end)) { Console.WriteLine("  " + loss.Name + ": deadly"); continue; }
                var two = Wound.Off(sBody, suit, bone, normal, away); if (two == null) { Console.WriteLine("  " + loss.Name + ": MISSED"); continue; } var left = two[1].Shape.Whole(); left.Add(Thrusters());
                var p = new Player { Flinches = new Flinch(sBody, sSix) }; Do(Calm, tool: loss.Tool)(p); var clock = System.Diagnostics.Stopwatch.StartNew(); var held = p.Loses(bone, end, normal, loss.Tool != Tool.None); var took = clock.Elapsed.TotalMilliseconds; var hit = p.Film.Count; var right = p.Stumps.Last.Right;
                Do(loss.Film ? Holds : 5, tool: loss.Tool)(p); var until = p.Film.Count; if (loss.Film) { p.Closes(); Do(Opens, tool: loss.Tool)(p); }
                var hand = held.Hands[right ? 0 : 1]; if (hand == null) none++; else if (held.OnEnd) end_++; else above++;
                // As it is drawn: from the palm's skin to the middle of the end, and how far the palm doesn't face it, once the hand is there.
                float far = 0, near = float.MaxValue, tilted = 0; for (var f = hit + (int)(1.6f / Frame); f < until; f++)
                {
                    var j = Standing(p.Film[f]); var wrist = right ? Bones.RightHand : Bones.LeftHand; var stands = j.Turned(wrist); var off = (j.At(wrist) + stands * new P3(right ? 0.085f : -0.085f, -0.046f, 0) - j.At(bone) - j.Turned(bone) * end).Length;
                    far = Math.Max(far, off); near = Math.Min(near, off); tilted = Math.Max(tilted, Q4.Between(stands * -P3.Up, -(j.Turned(bone) * normal)).Angle);
                }
                Console.WriteLine("  " + loss.Name + ": the search took " + took.ToString("F0") + " ms; " + (hand == null ? "NO HAND" : (held.OnEnd ? "on the end" : "on the limb above it") + ", " + (hand.Deep * 100).ToString("F1") + " cm in, " + held.Score.ToString("F1") + " bad; the palm is " + (near * 100).ToString("F1") + " to " + (far * 100).ToString("F1") + " cm from the end and turned from it by " + tilted.ToString("F0") + " degrees at most"));
                Measure(p.Film, hit, left, !loss.Film);
                for (var t = 0; t < times.Length; t++)
                {
                    var pose = new Joints(sBody); pose.Set(Whole(p.Film[hit + (int)(times[t] / Frame)])); var middle = new P3(0, Bones.IsArm(bone) ? 1.2f : 1, 0.15f); var side = Bones.Limb(bone) == 1 || Bones.Limb(bone) == 3 ? -1 : 1; var sheet = sheets[n / Rows];
                    Draw(sheet, t * 2 * Wide, n % Rows * High, Wide, High, middle + new P3(0, 0.1f, 2.9f), middle, 40, left, pose); Draw(sheet, (t * 2 + 1) * Wide, n % Rows * High, Wide, High, middle + new P3(2.4f * side, 0.3f, 1.6f), middle, 40, left, pose);
                }
                if (loss.Film) { Out(loss.Name, p.Film); Beside(loss, bone, end, normal, p.Film); }
            }
            Console.WriteLine("  " + all.Length + " cuts: " + end_ + " times on the end, " + above + " times on the limb above it, " + none + " times no hand"); for (var i = 0; i < sheets.Length; i++) sheets[i].Save(Path.Combine(sOut, "losses-" + (some == "" ? "" : some == "films" || some == "cuts" ? some + "-" : "some-") + (i + 1) + ".png"));
        }

        // What film.py needs besides the clip: when it comes off and when somebody closes it, in seconds, and where it is cut, as that bone sees it, in metres. And the eyes, as for the holes.
        static void Beside(Loss loss, int bone, P3 end, P3 normal, List<Snap> film)
        {
            var each = (int)Math.Round(1 / Frame / Rate); var eyes = film.Where((s, i) => i % each == 0).Select(s => "{\"eyes\": " + N(s.Eyes - film[0].Eyes + sBody.Eyes) + "}");
            File.WriteAllText(Path.Combine(sOut, "scenes", loss.Name + ".json"), "{\"off\": " + N(Calm) + ", \"closed\": " + N(Calm + Holds) + ", \"cut\": {\"bone\": \"" + Bones.Names[bone] + "\", \"cm\": " + N(end.Length * 100) + ", \"at\": " + N(end) + ", \"normal\": " + N(normal.Unit) + "}, \"tool\": " + (loss.Tool != Tool.None ? "true" : "false") +
                ", \"rate\": " + Rate + ", \"standing\": " + N(sBody.Eyes) + ",\n\"frames\": [\n" + string.Join(",\n", eyes) + "\n]}\n");
        }
    }
}
