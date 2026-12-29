// A hand of somebody who holds another player, on the real suit: as it was at first, and as it lies there now. Pictures from both sides, and how deep hand and forearm go into the other one's suit.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        // At: a place on a line in the resting suit, and From: which side of the suit it is on. Turned: which way the held one looks, 180 faces the holder. Far, Low: metres from the holder's eyes to the spot, ahead and down. Comes: so much further away the held one is at first, and is drawn near. Tool: the held one has one in the right hand.
        sealed class Grasped { public string Name; public int Bone; public P3 At, From; public float Turned = 180, Far = 0.9f, Low = 0.1f, Comes; public bool Left, Tool; }

        // And the same at each distance by itself: what the hand takes when it finds a place there for the first time.
        static Grasped[] Grasps() => Named().Concat(Enumerable.Range(0, 9).Select(i => new Grasped { Name = "225, at " + (90 + i * 5) + " cm", Bone = Bones.Spine3, At = new P3(0, 1.26f, 0), From = P3.Ahead, Low = 0.35f, Far = 0.9f + i * 0.05f, Left = true, Tool = true })).ToArray();
        static Grasped[] Named() => new[]
        {
            new Grasped { Name = "chest", Bone = Bones.Spine3, At = new P3(0, 1.4f, 0), From = P3.Ahead, Left = true }, new Grasped { Name = "chest, right", Bone = Bones.Spine3, At = new P3(0, 1.4f, 0), From = P3.Ahead },
            new Grasped { Name = "chest, close up", Bone = Bones.Spine3, At = new P3(0, 1.4f, 0), From = P3.Ahead, Far = 0.55f }, new Grasped { Name = "belly", Bone = Bones.Spine1, At = new P3(0, 1.1f, 0), From = P3.Ahead },
            new Grasped { Name = "flank", Bone = Bones.Spine2, At = new P3(0, 1.25f, 0), From = P3.Right, Turned = 90 }, new Grasped { Name = "upper arm", Bone = Bones.LeftShoulder, At = Along(Bones.LeftShoulder, 0.55f), From = -P3.Right, Turned = 230 },
            new Grasped { Name = "forearm", Bone = Bones.RightElbow, At = Along(Bones.RightElbow, 0.5f), From = P3.Ahead }, new Grasped { Name = "thigh", Bone = Bones.LeftHip, At = Along(Bones.LeftHip, 0.5f), From = P3.Ahead, Left = true },
            new Grasped { Name = "shin", Bone = Bones.RightKnee, At = Along(Bones.RightKnee, 0.4f), From = P3.Ahead }, new Grasped { Name = "pack", Bone = Bones.Spine3, At = new P3(0, 1.35f, 0), From = -P3.Ahead, Turned = 0 },
            new Grasped { Name = "helmet", Bone = Bones.Head, At = new P3(0, 1.72f, 0), From = P3.Ahead }, new Grasped { Name = "chest, turned away", Bone = Bones.Spine3, At = new P3(0, 1.4f, 0), From = P3.Ahead, Turned = 20 },
            // As the stand-in of run 225 holds this player, who has a tool in the right hand: its left hand, the spot 35 cm below its eyes, and drawn near from 2.25 m. Where exactly the spot is on the chest plate the log doesn't say.
            new Grasped { Name = "225, drawn near", Bone = Bones.Spine3, At = new P3(0, 1.26f, 0), From = P3.Ahead, Low = 0.35f, Comes = 1.25f, Left = true, Tool = true }, new Grasped { Name = "225, drawn near, higher", Bone = Bones.Spine3, At = new P3(0, 1.32f, 0), From = P3.Ahead, Low = 0.35f, Comes = 1.25f, Left = true, Tool = true }
        };

        static void Clasps(BodyShape suit, string some)
        {
            var whole = suit.Whole(); whole.Add(Thrusters()); var girth = new Girth(sBody, Packed(suit, Thrusters())); var calm = new Player(); Do(3)(calm); var clip = new BodyPose(); clip.Copy(calm.Clips.Pose); var busy = new Player(); Do(3, tool: Tool.Cutter)(busy); var works = new BodyPose(); works.Copy(busy.Clips.Pose); var feel = new BodyFeel();
            const int Wide = 420, High = 340; var all = Grasps().Where(g => some == "" || g.Name.Contains(some)).ToArray(); var sheets = Enumerable.Range(0, (all.Length + 2) / 3).Select(i => new Picture(4 * Wide, Math.Min(3, all.Length - i * 3) * High)).ToArray();
            for (var n = 0; n < all.Length; n++)
            {
                var g = all[n]; var right = !g.Left; P3 at = sBody.SkinTurned[g.Bone].Back * (g.At + g.From * 0.1f - sBody.SkinAt[g.Bone]); if (g.Bone == Bones.Head ? girth.Helmet(at, out var there, out _) : girth.Surface(g.Bone, at, out there, out _)) at = there;
                BodyInput Looks(P3 eyes, Q4 view) => new BodyInput { Seconds = Frame, Eyes = eyes, View = view }; BodyInput Held(P3 eyes, Q4 view) { var now = Looks(eyes, view); now.Tool = g.Tool; return now; } var theirClip = g.Tool ? works : clip; var turned = Q4.About(P3.Up, g.Turned); var held = new BodyMotion(sBody); P3 Spot() => held.At(g.Bone) + held.Turned * held.Joints.Turned(g.Bone) * at;
                held.Step(feel, Held(new P3(), turned), theirClip); var theirs = new P3(0, -g.Low, g.Far) - Spot(); held.Reset(); held.Step(feel, Held(theirs, turned), theirClip); var body = InWorld(held); var corner = new List<P3>(); var bones = new List<int>(); foreach (var m in whole) { Posed(body, m, out var p, out _); foreach (var t in m.Tri) { corner.Add(p[t]); var most = t * 4; for (var k = most + 1; k < t * 4 + 4; k++) if (m.Skin.Weight[k] > m.Skin.Weight[most]) most = k; bones.Add(m.Skin.Bone[most]); } }
                for (var way = 0; way < 2; way++)
                {
                    var holder = new BodyMotion(sBody); holder.Step(feel, Looks(new P3(), Q4.None), clip); var clasp = new Clasp(); var took = 0.0; int hand = right ? Bones.RightHand : Bones.LeftHand, shoulder = hand - 2;
                    for (var i = 0; i < (g.Comes > 0 ? (int)(4 / Frame) : 90); i++)
                    {
                        if (g.Comes > 0) held.Step(feel, Held(theirs + P3.Ahead * (g.Comes * (1 + 3 * i * Frame) * (float)Math.Exp(-3 * i * Frame)), turned), theirClip);
                        var now = Looks(new P3(), Q4.None); var back = holder.At(shoulder) - Spot(); var grip = new Grip { On = true, Number = 1, At = Spot() + back.Unit * 0.09f };   // at first, as on a part
                        if (way == 1) { var clock = System.Diagnostics.Stopwatch.StartNew(); if (!clasp.On(girth, held, holder, g.Bone, at, 1, right, null, Frame, out grip)) Console.WriteLine("  " + g.Name + ": NO WAY TO LIE THERE"); took = Math.Max(took, clock.Elapsed.TotalMilliseconds); }
                        if (right) now.RightHand = grip; else now.LeftHand = grip; holder.Step(feel, now, clip);
                    }
                    var one = InWorld(holder); Surface(one, whole, right, out var palm, out var fore, out _, out _); float Deep(List<P3> points) { var deep = new List<P3>(); Within(points, corner, deep, 60); return deep.Count == 0 ? 0 : deep.Max(d => Off(d, corner)); }
                    var near = palm.Where((p, i) => i % 20 == 0).Select(p => Off(p, corner)).OrderBy(d => d).ToArray(); var bent = (float)Math.Acos(Math.Max(-1, Math.Min(1, P3.Dot((one.At(hand) - one.At(hand - 1)).Unit, one.Turned(hand) * P3.Right * (right ? 1 : -1))))) * Q4.Degrees;
                    Console.WriteLine("  " + g.Name + (way == 0 ? ", before" : ", now") + ": hand " + (Deep(palm) * 100).ToString("F1") + " cm in, forearm " + (Deep(fore) * 100).ToString("F1") + "; half of the hand is within " + (near[near.Length / 2] * 100).ToString("F1") + " cm of the suit; the wrist bends by " + bent.ToString("F0") + " degrees" +
                        (way == 0 ? "" : "; " + took.ToString("F1") + " ms, looked " + clasp.Times + " times, " + (clasp.Is == null ? "nothing" : clasp.Is.Score.ToString("F0") + " bad, " + (clasp.Is.Off * 100).ToString("F0") + " cm beside the spot, " + clasp.Is.Wraps + " fingers grip, they bend by " + string.Join(" ", Enumerable.Range(0, 4).Select(f => string.Join("/", Enumerable.Range(0, 3).Select(k => clasp.Is.Fingers[f * 3 + k].Angle.ToString("F0"))))) + " degrees")));
                    // The same two numbers that run 225 prints.
                    one.All(out var all_, out _); var tip = all_[hand + 6] + (all_[hand + 6] - all_[hand + 5]) * 0.8f; Console.WriteLine("    the wrist is " + ((one.At(hand) - Spot()).Length * 100).ToString("F0") + " cm from the spot and the longest finger ends " + ((tip - Spot()).Length * 100).ToString("F0") + " cm from it; on the held one the palm looks to " + (held.Turned.Back * one.Turned(hand) * -P3.Up).ToString() + " and the fingers point to " + (held.Turned.Back * one.Turned(hand) * P3.Right * (right ? 1 : -1)).ToString());
                    if (way == 1)
                    {
                        // Which part of the hand is in what.
                        var deep = new List<P3>(); Within(palm, corner, deep, 200); one.All(out var joints, out _); var found = new Dictionary<string, float>();
                        foreach (var q in deep) { var part = Enumerable.Range(hand, 16).OrderBy(b => (joints[b] - q).Length).First(); var far = Off(q, corner, out var nearest); var name = Bones.Names[part].Substring(4) + " in " + Bones.Names[bones[nearest]].Substring(4); found.TryGetValue(name, out var was); found[name] = Math.Max(was, far); }
                        Console.WriteLine("    " + (found.Count == 0 ? "nothing is in" : string.Join(", ", found.OrderByDescending(e => e.Value).Take(7).Select(e => e.Key + " " + (e.Value * 100).ToString("F1")))));
                    }
                    var look = g.Turned < 90 && g.Turned > 0 ? held.At(Bones.Spine3) - P3.Ahead * 0.15f : Spot(); var sheet = sheets[n / 3];
                    for (var s = 0; s < 2; s++) { var eye = look + new P3(s == 0 ? 0.85f : -0.85f, 0.3f, -0.3f); Draw(sheet, (way * 2 + s) * Wide, n % 3 * High, Wide, High, eye, look, 42, whole, body); Draw(sheet, (way * 2 + s) * Wide, n % 3 * High, Wide, High, eye, look, 42, whole, one); }
                }
            }
            for (var i = 0; i < sheets.Length; i++) sheets[i].Save(Path.Combine(sOut, "clasps-" + (some == "" ? "" : "some-") + (i + 1) + ".png"));
        }

        // From a point to the nearest triangle: the corners of a flat plate are far apart.
        static float Off(P3 p, List<P3> corner) { return Off(p, corner, out _); }
        static float Off(P3 p, List<P3> corner, out int nearest)
        {
            var least = float.MaxValue; nearest = 0;
            for (var t = 0; t < corner.Count; t += 3)
            {
                P3 a = corner[t], b = corner[t + 1], c = corner[t + 2]; if (Math.Min(Math.Min((a - p).Length, (b - p).Length), (c - p).Length) - Math.Max((b - a).Length, Math.Max((c - a).Length, (c - b).Length)) > least) continue;
                var n = P3.Cross(b - a, c - a); if (n.Length > 1e-9f) { n = n.Unit; var on = p - n * P3.Dot(p - a, n); if (P3.Dot(P3.Cross(b - a, on - a), n) >= 0 && P3.Dot(P3.Cross(c - b, on - b), n) >= 0 && P3.Dot(P3.Cross(a - c, on - c), n) >= 0) { Is(ref nearest, (on - p).Length); continue; } }
                Is(ref nearest, Math.Min(Side(a, b), Math.Min(Side(b, c), Side(c, a))));
                void Is(ref int which, float far) { if (far < least) { least = far; which = t; } }
            }
            return least;

            float Side(P3 a, P3 b) { var along = b - a; var t = Math.Max(0, Math.Min(1, P3.Dot(p - a, along) / Math.Max(1e-9f, P3.Dot(along, along)))); return (a + along * t - p).Length; }
        }

        static Joints InWorld(BodyMotion m)
        {
            var j = new Joints(sBody); j.Pose.Copy(m.Pose); j.Pose.Turn[Bones.Pelvis] = (m.Turned * m.Pose.Turn[Bones.Pelvis]).Unit; j.Pose.Move = m.At(Bones.Pelvis) - sBody.Rest[Bones.Pelvis]; j.Update(Bones.Pelvis); return j;
        }

        // The suit with its pack, as the game's kit has it. Only what Girth reads.
        static BodyShape Packed(BodyShape suit, PartMesh pack)
        {
            var many = suit.At.Length; var skin = new Skin(many + pack.At.Length); suit.Skin.Bone.CopyTo(skin.Bone, 0); suit.Skin.Weight.CopyTo(skin.Weight, 0); pack.Skin.Bone.CopyTo(skin.Bone, many * 4); pack.Skin.Weight.CopyTo(skin.Weight, many * 4);
            return new BodyShape { At = suit.At.Concat(pack.At).ToArray(), Out = suit.Out.Concat(pack.Out).ToArray(), Tri = suit.Tri.Concat(pack.Tri.Select(t => t + many)).ToArray(), Skin = skin };
        }
    }
}
