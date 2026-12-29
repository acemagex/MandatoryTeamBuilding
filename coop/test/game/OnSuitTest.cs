// Test only, the second half of ReticleTest.cs: the stinger's beam sits exactly on the suit of whom it hits (UnderAim.cs). The stand-in drifts by slowly, and this player's stinger is on its chest, an arm and a thigh, from
// 1 m and from 3 m. What Unity itself says about the bent suit is compared with ours. Two pictures of each: bodies-beam-<what>-<how far>-after.png, and -before.png with the beam's end where the shapes of a limp body had it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShipCoop
{
    static class OnSuitTest
    {
        const int Fire = 380; const float Apart = 3.5f, Lower = 0.45f, Reach = 10;   // metres. Apart, Lower: as in ReticleTest

        static Coop sCoop; static Action<string> sSay; static Rigidbody sMe; static int sOther; static string sFolder;
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static PlayerBody Them => sCoop.FigureOf(sOther);
        static Vector3 Between(int one, int other) => Vector3.Lerp(Them.Bone(one).position, Them.Bone(other).position, 0.5f);
        static void Check(string what, bool good, string seen) => sSay("RETICLE " + what + ": " + seen + ". RESULT " + (good ? "PASS" : "FAIL"));

        static IEnumerator Aim(Func<Vector3> from, Func<Vector3> at, float seconds) { for (var end = Time.time + seconds; Time.time < end && Them != null;) { BeamTest.Aim(sMe, from(), at()); yield return null; } }

        // The stinger is in the hand already. from, look: a free place, and where the stand-in passes by.
        public static IEnumerator Run(Coop coop, string folder, Action<string> say, Rigidbody me, int other, Vector3 from, Vector3 look)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = me; sOther = other; if (UnderAim.Met == null) { say("RETICLE: the beam doesn't ask what is under the crosshair. RESULT FAIL"); yield break; }
            var both = coop.Kit.Materials.Where(m => m != null && m.IsKeywordEnabled("_DOUBLESIDED_ON")).Select(m => m.name).ToArray();
            say("RETICLE: of the suit's " + coop.Kit.Materials.Length + " materials, drawn from both sides: " + (both.Length == 0 ? "none" : string.Join(", ", both)) + ". A beam meets only the outside");
            yield return Aim(() => from, () => from + look * Apart, 0.7f); HazardTest.Order(coop, 24, from + look * Apart + Eyes.up * Lower, 0.2f); yield return Aim(() => from, () => Them.Bone(Bones.Spine2).position, 4);
            var spots = new[] { new KeyValuePair<string, Func<Vector3>>("chest", () => Them.Bone(Bones.Spine2).position), new KeyValuePair<string, Func<Vector3>>("arm", () => Between(Bones.LeftElbow, Bones.LeftHand)), new KeyValuePair<string, Func<Vector3>>("thigh", () => Between(Bones.RightHip, Bones.RightKnee)) };
            var level = coop.GoreLevel.Value; coop.GoreLevel.Value = Gore.Full;   // or the suit gets no hole
            Application.onBeforeRender += BeforePicture;
            try
            {
                foreach (var far in new[] { 3, 1 }) foreach (var spot in spots) { yield return Beam(spot.Key, far, () => far == 3 ? from + look * (Apart - 3) : spot.Value() - look, spot.Value); if (Them == null) { say("RETICLE: the stand-in is gone. RESULT FAIL"); yield break; } }
                yield return Hole(() => from + look * (Apart - 3), spots[2].Value);
            }
            finally { Application.onBeforeRender -= BeforePicture; coop.GoreLevel.Value = level; BeamTest.LetGo(); }
            sTook.Sort(); if (sTook.Count > 0) say("RETICLE: what is under the crosshair takes " + sTook[0].ToString("F3") + " ms at the least, " + sTook[sTook.Count / 2].ToString("F3") + " usually and " + sTook[sTook.Count - 1].ToString("F3") + " at the most, in " + sTook.Count + " frames; held against " + sLooked.Average().ToString("F0") + " triangles, and " + sLooked.Max() + " at the most");
        }

        // Right before the picture is drawn: whether the beam ends there, and whether that is in the middle of the view.
        static bool sLooks; static int sFrames, sOn; static float sOff, sAngle; static readonly List<double> sTook = new List<double>(); static readonly List<int> sLooked = new List<int>();
        // And whether it is on the suit. That has to be asked here too: later the steps of a test go on in the next frame, also after a WaitForEndOfFrame, and by then everybody has moved.
        static bool sAsks, sMet; static Under sUnder; static float sTruth, sShapes;
        static void BeforePicture()
        {
            if (sAsks && Them != null) { sAsks = false; sMet = UnderAim.Stinger(out sUnder); sTruth = Truth(Eyes.position, Eyes.forward); sShapes = Shapes(Eyes.position, Eyes.forward); }
            if (!sLooks) return;
            sFrames++; if (!UnderAim.Stinger(out var on) || on.Player != sOther || UnderAim.Wrong != null || OwnCutter.Stinger(out var end) == ShipCoop.Beam.None) return;
            sOn++; sTook.Add(UnderAim.Took); sLooked.Add(UnderAim.Looked); sOff = Mathf.Max(sOff, Vector3.Distance(Vectors.V(end), on.Place)); sAngle = Mathf.Max(sAngle, Vector3.Angle(Eyes.forward, on.Place - Eyes.position));
        }

        static IEnumerator Beam(string what, int far, Func<Vector3> from, Func<Vector3> at)
        {
            var name = "the beam on their " + what + " from " + far + " m"; yield return Aim(from, at, 0.5f); BeamTest.Press(Fire); yield return Aim(from, at, 0.1f);
            sFrames = sOn = 0; sOff = sAngle = 0; sLooks = true; yield return Aim(from, at, 0.2f); sLooks = false;
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-beam-" + what + "-" + far + "m-after.png")); yield return Aim(from, at, 0.05f);

            sMet = false; sAsks = true; yield return Aim(from, at, 0.05f); sAsks = false; var on = sUnder;
            var ours = UnderAim.Met; UnderAim.Met = place => { var old = Shapes(Eyes.position, Eyes.forward); ours(old < 0 ? place : Eyes.position + Eyes.forward * old); }; yield return Aim(from, at, 0.05f);
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-beam-" + what + "-" + far + "m-before.png")); yield return Aim(from, at, 0.05f); UnderAim.Met = ours; BeamTest.Release();

            Check(name, sMet && on.Player == sOther && Mathf.Abs(on.Far - sTruth) < 0.005f, sMet ? "on " + Bones.Names[on.Bone] + " " + on.Far.ToString("F4") + " m away, the suit is " + sTruth.ToString("F4") + " m away, and the shapes had it at " + sShapes.ToString("F3") : "on nobody: " + UnderAim.Wrong);
            Check(name + " ends there, in the middle of the view", sFrames > 3 && sOn == sFrames && sOff < 0.005f && sAngle < 0.3f, "in " + sOn + " of " + sFrames + " frames, off by at most " + sOff.ToString("F3") + " m and " + sAngle.ToString("F2") + " degrees");
        }

        // It burns through, and the hole is where it glowed: in the middle of where the beam has been in that second (Heating.Warm). The two of them move meanwhile, so the beam itself can be some centimetres beside it by then.
        static IEnumerator Hole(Func<Vector3> from, Func<Vector3> at)
        {
            yield return Aim(from, at, 1.2f); var was = Them.Look.Shape; int had = Them.Holes.Count, claimed = Hitting.Claimed; BeamTest.Press(Fire); var on = new Under(); var hot = new HotSpot();
            for (var end = Time.time + 3; Hitting.Claimed == claimed && Time.time < end && Them != null;)
            {
                if (UnderAim.Stinger(out var now)) on = now;
                foreach (var spot in sCoop.Burns.Spots) if (spot.By == sCoop.MyNumber && spot.Player == sOther && spot.Lit) hot = spot;
                BeamTest.Aim(sMe, from(), at()); yield return null;
            }
            // The beam stays there while the suit gets its hole, and doesn't jump to the rounded shapes for some frames.
            int frames = 0, rounded = 0, since = 0; string why = null;
            for (var end = Time.time + 2.5f; since < 20 && Them != null && Time.time < end;) { BeamTest.Aim(sMe, from(), at()); yield return null; if (Them == null) break; frames++; if (UnderAim.Wrong != null) { rounded++; why = UnderAim.Wrong; } if (Them.Look.Shape != was) since++; }
            BeamTest.Release(); Check("the beam stays on the suit while that gets its hole", since > 0 && rounded == 0, "by the shapes in " + rounded + " of " + frames + " frames" + (why == null ? "" : ", as " + why) + "; the suit with the hole was there for " + since);
            if (Them == null || Them.Holes.Count == had || on.Body == null || hot.Body == null) { Check("the hole", false, "there is none, " + (Hitting.Claimed - claimed) + " claimed, and it glowed " + (hot.Body != null)); yield break; }
            var hole = Them.Holes[Them.Holes.Count - 1]; var body = sCoop.Kit.Body; Func<int, P3, P3> rests = (bone, place) => body.SkinAt[bone] + body.SkinTurned[bone] * place;
            float off = (rests(hole.Bone, hole.In) - rests(hot.Bone, BodyMeshes.P(hot.At))).Length, wandered = (rests(hole.Bone, hole.In) - rests(on.Bone, on.At)).Length;
            Check("the hole is where it glowed", off < 0.02f && wandered < Dials.Cutters.Near / 100, off.ToString("F3") + " m from it, on " + Bones.Names[hole.Bone] + "; the beam was " + wandered.ToString("F3") + " m beside it by then");
        }

        // Metres to the first triangle that is drawn, of the suit as Unity bends it when a script asks. Slow, and without anything of ours in it.
        static float Truth(Vector3 from, Vector3 way)
        {
            var best = -1f; var mesh = new Mesh();
            foreach (var r in Them.Root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || Them.Look.Whole.All(p => p.Mesh != r.sharedMesh)) continue;
                r.BakeMesh(mesh); var at = mesh.vertices; var tri = mesh.triangles; var back = Quaternion.Inverse(r.transform.rotation); Vector3 begin = back * (from - r.transform.position), goes = back * way;
                for (var t = 0; t < tri.Length; t += 3)
                {
                    Vector3 a = at[tri[t]], ab = at[tri[t + 1]] - a, ac = at[tri[t + 2]] - a, p = Vector3.Cross(goes, ac); var det = Vector3.Dot(ab, p); if (det < 1e-12f) continue;
                    var s = begin - a; var u = Vector3.Dot(s, p) / det; if (u < 0 || u > 1) continue;
                    var q = Vector3.Cross(s, ab); var v = Vector3.Dot(goes, q) / det; if (v < 0 || u + v > 1) continue;
                    var far = Vector3.Dot(ac, q) / det; if (far > 0 && (best < 0 || far < best)) best = far;
                }
            }
            UnityEngine.Object.Destroy(mesh); return best;
        }

        // The same, by the shapes of a limp body: where the beam ended before. Less than 0: it goes by.
        static float Shapes(Vector3 from, Vector3 way) => Them.Meets(BodyMeshes.P(from), BodyMeshes.P(from + way * Reach), out var far) ? far * Reach : -1;
    }
}
