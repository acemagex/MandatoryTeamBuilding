// Test only. The spot that a stinger heats on a suit, alone in a ship. Where it lies on the suit is proved without the game (test\HotSpotTests.cs). This is about what is drawn: that it glows
// at every gore level, more with more heat, on somebody else and on the player's own arm, that the edge of the hole goes on until it has cooled, and that nothing is left then.
// And that whoever is heated is warned: a sizzle, the edges of the view, and a sign.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Set = ShipCoop.Dials.HotSpots;

namespace ShipCoop
{
    static class HotSpotTest
    {
        static Action<string> sSay; static string sFolder; static int sHot;
        static PlayerBody sBody; static List<Spot> sSpots; static int[] sEach = new int[0];   // the bright points around each spot, as they are seen

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sSay = say; sFolder = folder; var level = Ends.Level;
            foreach (var m in coop.Kit.Materials ?? new Material[0]) if (m != null)
                say("HOT SPOT the suit has " + m.name + ", " + m.shader.name + ", " + string.Join(" ", m.shaderKeywords) + (m.HasProperty("_EmissiveColor") ? ", light " + m.GetColor("_EmissiveColor") + ", exposure " + m.GetFloat("_EmissiveExposureWeight") : ""));
            for (var end = Time.realtimeSinceStartup + 60; coop.Own.Body == null && Time.realtimeSinceStartup < end;) yield return null;
            var kind = HotSpots.Kind(coop.Kit); Check("a material of the suit can glow", kind != null, kind == null ? "" : kind.name); if (kind == null) yield break;

            // A little to the right: the game's crosshair has the colour of something hot, and lay just on the chest
            var eyes = LynxCameraController.MainCameraTransform; var at = eyes.position + eyes.forward * 1.5f + eyes.up * 0.35f + eyes.right * 0.2f; var view = Quaternion.LookRotation(-eyes.forward, eyes.up);
            yield return OurBloodTest.Stands(coop, at, view); var figure = OurBloodTest.sFigure;
            Check("a body to heat", figure != null && coop.Own.Body != null, "a figure " + (figure != null) + ", the player's own " + (coop.Own.Body != null));
            if (figure == null || coop.Own.Body == null) { if (figure != null) figure.Destroy(); yield break; }
            var dead = coop.Dead.Add(figure, 1, Vector3.zero, Vector3.zero, false); var piece = dead.Pieces[0]; yield return Steps.Seconds(0.3f);
            for (var until = Time.realtimeSinceStartup + 10; Time.realtimeSinceStartup < until;) { UnderAim.First(coop, eyes.position, figure.Bone(Bones.Spine2).position, out _); if (UnderAim.Wrong == null) break; yield return null; }   // the suit is got ready on another thread

            // Off, as nothing here has to do with blood. Four places, from cold to hot
            Ends.Level = Gore.Off; var spots = new[] { Bones.Spine2, Bones.LeftElbow, Bones.RightHip, Bones.Head }.Select((bone, i) => Aim(coop, figure, bone, i)).ToList();
            Check("the beam meets the suit at each of them", spots.All(s => s.Met), string.Join(", ", spots.Select(s => Bones.Names[s.Bone] + (s.Met ? "" : " not"))) + (UnderAim.Wrong == null ? "" : ", " + UnderAim.Wrong));
            HotSpots.Longest = 0; yield return Look(coop, figure, spots, 0, "none"); var none = sHot; Check("nothing glows when it is cold", HotSpots.Shown == 0, HotSpots.Shown + " spots, " + none + " bright points"); var cold = sEach;
            var last = none;
            foreach (var heat in new[] { 0.3f, 0.6f, 1 })
            {
                yield return Look(coop, figure, spots, heat, (heat * 100).ToString("F0"));
                Check("it glows at " + heat.ToString("F1") + ", at gore level Off", HotSpots.Shown == spots.Count && sHot > last, HotSpots.Shown + " spots, " + sHot + " bright points, " + HotSpots.Says); last = sHot;
                // Each by itself: the one on the chest was under its plate once (run 170, 25 December), and here the others would have made up for it
                if (heat > 0.5f) Check("and each of them can be seen", sEach.Length == spots.Count && !sEach.Where((n, i) => n < cold[i] + 50).Any(), string.Join(", ", sEach.Select((n, i) => Bones.Names[spots[i].Bone] + " " + n)) + " bright points, cold " + string.Join(", ", cold));
            }
            say("HOT SPOT the last one: " + HotSpots.Says); Longest("somebody else's suit");
            foreach (var bright in new[] { 25, 400 }) { Dials.List.Turn(Set.Bright, bright); yield return Look(coop, figure, spots, 1, "bright-" + bright); say("HOT SPOT with " + bright + "%: " + sHot + " bright points"); }
            Dials.List.Turn(Set.Bright, Set.Bright.Usual);
            var lamp = OurBloodTest.Lamp(); yield return Steps.Seconds(0.3f); yield return Look(coop, figure, spots, 1, "lamp"); if (lamp != null) UnityEngine.Object.Destroy(lamp);
            for (var f = 0; f < 3; f++) yield return null; Check("it is gone when nothing heats it", HotSpots.Shown == 0, HotSpots.Shown + " spots");

            // How long the making takes. This is one frame, and the best of three, as the PC may be doing something else
            var best = double.MaxValue;
            for (var n = 0; n < 3; n++) { var clock = System.Diagnostics.Stopwatch.StartNew(); foreach (var s in spots) Show(figure, s, 1); HotSpots.Late(coop); best = Math.Min(best, clock.Elapsed.TotalMilliseconds); for (var f = 0; f < 3; f++) yield return null; }
            Check("four copies are made within a frame", best < 12, best.ToString("F1") + " ms for all of them");   // 80 ms before 25 December

            // It creeps while the beam wanders: 4 cm in a second, and the light with it
            var creeps = spots[0]; var began = creeps.At; var side = figure.Bone(creeps.Bone).InverseTransformDirection(eyes.right) * 0.04f; var made = HotSpots.Made;
            for (var since = Time.time; Time.time < since + 1;) { var part = Time.time - since; creeps.At = began + side * part; Show(figure, creeps, 0.2f + 0.8f * part); yield return null; }
            creeps.At = began + side; yield return Look(coop, figure, new List<Spot> { creeps }, 1, "crept"); creeps.At = began;
            Check("a spot that creeps goes on glowing, with few copies", HotSpots.Shown == 1 && HotSpots.Made > made && HotSpots.Made <= made + 4, (HotSpots.Made - made) + " copies, " + sHot + " bright points"); yield return null; yield return null;

            // Burned through: the edge of the hole glows on, and cools
            Ends.Level = Gore.Full; var chest = spots[0]; for (var end = Time.time + 0.5f; Time.time < end;) { Show(figure, chest, 1); yield return null; }
            coop.Dead.Hole(dead, piece, chest.Bone, chest.Start, chest.Along); yield return Steps.Seconds(0.6f); OurBlood.Now.Clear(); yield return Picture(coop, "edge", figure, chest); var ring = sEach[0];
            Check("the hole's edge glows", HotSpots.Shown == 1, HotSpots.Says + ", " + sHot + " bright points");
            yield return Steps.Seconds(1); OurBlood.Now.Clear(); yield return Picture(coop, "edge-later"); yield return Steps.Seconds(Set.Cools);
            Check("until it has cooled", HotSpots.Shown == 0, HotSpots.Shown + " spots");
            OurBlood.Now.Clear(); yield return Picture(coop, "edge-cold", figure, chest); Check("and that edge can be seen", ring >= sEach[0] + 50, ring + " bright points, cold " + sEach[0]);   // 160 more on 26 December, and none in run 152 of 30 December, where it was under the plate

            Longest("one that creeps, and the edge of a hole");

            // The game's own arms
            while (coop.Dead.All.Count > 0) coop.Dead.Remove(coop.Dead.All[0]);
            Ends.Level = Gore.Off; var mine = new List<Spot> { Aim(coop, coop.Own.Body, Bones.RightElbow, 10), Aim(coop, coop.Own.Body, Bones.LeftElbow, 11) }; foreach (var s in mine) s.Own = true;
            using (var up = new HoldUp(coop, mine))
            {
                yield return Look(coop, coop.Own.Body, mine, 0, "own-arm-cold"); var before = sHot; yield return Look(coop, coop.Own.Body, mine, 1, "own-arm");
                Check("the player's own arms glow", HotSpots.Shown == 2 && sHot > before + 100, HotSpots.Says + ", " + sHot + " bright points, cold " + before + "; held up " + up.Held);
            }
            Longest("the game's arms");
            var search = System.Diagnostics.Stopwatch.StartNew(); UnityEngine.Object.FindObjectOfType<BBI.Unity.Game.GrabController>(); search.Stop();
            Check("the arms are found without a search", HotSpots.ArmsAtHand, "going through the whole scene takes " + search.Elapsed.TotalMilliseconds.ToString("F1") + " ms");

            // What a player sees of their own trunk and legs: all of that is read from meshes the first time, and that is one frame. Then once more, with nothing left to read
            var self = new List<Spot> { Aim(coop, coop.Own.Body, Bones.Spine1, 12), Aim(coop, coop.Own.Body, Bones.RightHip, 13) }; foreach (var s in self) s.Own = true;
            yield return Look(coop, coop.Own.Body, self, 1, "own-body"); Check("the player's own trunk and leg glow", HotSpots.Shown == 2, HotSpots.Says); Longest("the own trunk and leg");
            for (var f = 0; f < 3; f++) yield return null; yield return Look(coop, coop.Own.Body, self, 1, "own-body-again"); Longest("the own trunk and leg again");


            // The warning, from the right. At Off, too
            var played = OurSounds.Played; var from = Time.time; var seen = 0;
            while (Time.time < from + 1.2f)
            {
                var heat = Mathf.Clamp01(Time.time - from); if (heat > 0) HeatWarning.Feel(heat, true, eyes.right);
                if (seen == 0 && heat > 0.3f || seen == 1 && heat >= 1) ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "hot-warning-" + (seen++ == 0 ? "begins" : "strong") + ".png"));
                yield return null;
            }
            Check("whoever is heated is warned", HeatWarning.Now.Bright > 0.9f && OurSounds.Played == played + 1 && OurSounds.Last.StartsWith("shipcoop_burning"), HeatWarning.Now.Bright.ToString("F2") + " bright, " + (OurSounds.Played - played) + " sounds, " + OurSounds.Last);
            yield return null; yield return null; Check("and not any more once it is cold", !HeatWarning.Now.Shows);
            Ends.Level = level;
        }

        sealed class Spot { public int Id, Bone; public bool Own, Met; public Vector3 At, Out; public P3 Start, Along; }

        // From the player's eyes to a bit beyond that bone, as a beam would go. On somebody else it is what the stinger does (Damage\Hitting.cs): it takes what one sees there, whichever bone that hangs on, and its claim begins half a
        // metre before that. A claim that begins at the eyes finds no suit, and what it gets from the rounded shapes can lie on the cloth under the plate.
        static Spot Aim(Coop coop, PlayerBody body, int bone, int id)
        {
            var eyes = LynxCameraController.MainCameraTransform; var t = body.Bone(bone); var to = Bones.IsArm(bone) ? Vector3.Lerp(t.position, body.Bone(bone + 1).position, 0.5f) : t.position + eyes.up * 0.05f;
            if (!body.Own && UnderAim.First(coop, eyes.position, to + (to - eyes.position).normalized * 0.5f, out var on) && on.Body == body && UnderAim.Wrong == null)
            {
                var way = on.Along(on.Bone); return new Spot { Id = id, Bone = on.Bone, Met = true, Start = HitRules.Before(on.At, way), Along = way, At = BodyMeshes.V(on.At), Out = -BodyMeshes.V(way) };
            }
            var from = !body.Own ? eyes.position : Bones.IsArm(bone) ? to + eyes.up * 0.5f - eyes.forward * 0.2f : to + eyes.forward * 0.5f; var back = Quaternion.Inverse(t.rotation); P3 start = BodyMeshes.P(back * (from - t.position)), along = BodyMeshes.P(back * (to - from).normalized);
            return new Spot { Id = id, Bone = bone, Start = start, Along = along, At = BodyMeshes.V(coop.Wounds.Enters(body, bone, start, along)), Out = -BodyMeshes.V(along) };
        }

        // The game's arms are out of sight while a tool is held. So they are held up in front of the eyes, with the spots towards them: after the game's animation has moved them, in every frame.
        sealed class HoldUp : IDisposable
        {
            readonly SkinnedMeshRenderer mArms; readonly LateInFrame mLate; readonly bool mShown; readonly List<(Transform bone, Vector3 at, Quaternion turned)> mWas = new List<(Transform, Vector3, Quaternion)>();
            public int Held;

            public HoldUp(Coop coop, List<Spot> spots)
            {
                var on = UnityEngine.Object.FindObjectOfType<BBI.Unity.Game.GrabController>(); mArms = on == null ? null : on.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "geo_arms"); if (mArms == null) return;
                mShown = mArms.enabled; mLate = new GameObject("ShipCoop test arms").AddComponent<LateInFrame>(); var eyes = LynxCameraController.MainCameraTransform; Func<int, Transform> find = b => mArms.bones.FirstOrDefault(t => t != null && t.name == Bones.Names[b]);
                foreach (var s in spots)
                {
                    var upper = find(s.Bone - 1); var lower = find(s.Bone); if (upper == null || lower == null) continue;
                    var i = mWas.Count; mWas.Add((upper, upper.localPosition, upper.localRotation)); Held++; var aside = s.Bone > Bones.Neck1 ? 0.14f : -0.14f; var back = Quaternion.Inverse(BodyMeshes.V(coop.Kit.GameTurned[s.Bone]));
                    mLate.Then += () =>
                    {
                        mArms.enabled = true; upper.localPosition = mWas[i].at; upper.localRotation = mWas[i].turned;
                        upper.rotation = Quaternion.FromToRotation(lower.rotation * back * s.Out, -eyes.forward) * upper.rotation;
                        upper.position += eyes.position + eyes.forward * 0.45f + eyes.right * aside - (lower.position + lower.rotation * back * s.At);
                    };
                }
            }

            public void Dispose()
            {
                if (mLate != null) UnityEngine.Object.Destroy(mLate.gameObject); if (mArms != null) mArms.enabled = mShown;
                foreach (var w in mWas) if (w.bone != null) { w.bone.localPosition = w.at; w.bone.localRotation = w.turned; }
            }
        }

        // How long the slowest copy took since the last time that this was asked.
        static void Longest(string of) { sSay("HOT SPOT the longest that a frame had to do with one copy, for " + of + ": " + HotSpots.Longest.ToString("F1") + " ms"); HotSpots.Longest = 0; }

        static void Show(PlayerBody body, Spot s, float heat) { HotSpots.Show(s.Id, body, s.Own, s.Bone, s.At, s.Out, heat); }

        // A picture while they are hot.
        static IEnumerator Look(Coop coop, PlayerBody body, List<Spot> spots, float heat, string name)
        {
            // The first copy on a suit takes some frames, as the suit is read then
            for (var until = Time.time + 2; heat > 0 && HotSpots.Shown < spots.Count && Time.time < until;) { foreach (var s in spots) Show(body, s, heat); yield return null; }
            sBody = body; sSpots = spots; var job = Picture(coop, name); while (job.MoveNext()) { foreach (var s in spots) Show(body, s, heat); yield return null; }
            sSpots = null; foreach (var s in spots) Show(body, s, heat);   // whoever asks right after this asks about this frame
        }

        // The same of one spot that nothing heats any more.
        static IEnumerator Picture(Coop coop, string name, PlayerBody body, Spot of) { sBody = body; sSpots = new List<Spot> { of }; yield return Picture(coop, name); sSpots = null; }

        static IEnumerator Picture(Coop coop, string name)
        {
            for (var f = 0; f < 4; f++) yield return null;
            sHot = -1; coop.StartCoroutine(Count()); for (var until = Time.realtimeSinceStartup + 5; sHot < 0 && Time.realtimeSinceStartup < until;) yield return null;
            if (sHot < 0) throw new TimeoutException("no picture");
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "hot-" + name + ".png")); yield return null; yield return null;
        }

        static IEnumerator Count()
        {
            yield return new WaitForEndOfFrame(); var picture = ScreenCapture.CaptureScreenshotAsTexture(); var hot = 0; var all = picture.GetPixels32(); int wide = picture.width, high = picture.height;
            foreach (var p in all) if (Hot(p)) hot++;
            sEach = sSpots == null ? new int[0] : sSpots.Select(s => Around(all, wide, high, sBody.Bone(s.Bone).TransformPoint(s.At))).ToArray();
            UnityEngine.Object.Destroy(picture); sHot = hot;
        }

        static bool Hot(Color32 p) => p.r > 70 && p.r > 1.3f * p.g && p.r > 1.6f * p.b;

        // Within 5 cm of a place.
        static int Around(Color32[] all, int wide, int high, Vector3 at)
        {
            var camera = LynxCameraController.MainCamera; Vector2 on = camera.WorldToScreenPoint(at), beside = camera.WorldToScreenPoint(at + camera.transform.right * 0.05f); var far = Mathf.Max(6, (beside - on).magnitude); var hot = 0;
            for (var y = Mathf.Max(0, (int)(on.y - far)); y < Mathf.Min(high, on.y + far); y++) for (var x = Mathf.Max(0, (int)(on.x - far)); x < Mathf.Min(wide, on.x + far); x++) if (Hot(all[y * wide + x])) hot++;
            return hot;
        }

        static void Check(string what, bool good, string seen = "") { sSay("HOT SPOT " + what + ": " + (good ? "PASS" : "FAIL") + (seen == "" ? "" : ", " + seen)); }
    }
}
