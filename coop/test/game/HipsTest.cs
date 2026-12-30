// Test only (at the beginning of role=wounds, run 133): whether the hips are under the view again after a roll. The key is held for four seconds, and then the game's own roll runs out by itself.
// Twice: first with the hips as they were until 28 December 2026, then with their mend. So one run says whether the fault is there in the game, and whether it is gone.
// It looks at the own body, and at a figure that gets the view and the pushes of this PC in every frame, as the others would.
using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    public static class HipsTest
    {
        const float Held = 4, After = 4, Crooked = 5, Straight = 2;   // seconds: the key is held, and what follows. Degrees: from here on it is to be seen, and up to here nobody sees it
        static bool sHeld;
        static void FakeKey(ref InControl.KeyInfo __instance, ref bool __result) { if (sHeld && __instance.Key.ToString() == "Q") __result = true; }

        // How far the view is rolled against the hips.
        static float Off(PlayerBody body) { Hips.Split(body.Motion.Hips.Away, out _, out _, out var roll); return Mathf.Abs(roll); }

        public static IEnumerator Run(Coop coop, Avatar other, Rigidbody me, Action<string> say)
        {
            var own = coop.Own.Body; if (own == null || other.Body == null) { say("HIPS: own body there " + (own != null) + ", the figure's " + (other.Body != null) + ". RESULT FAIL"); yield break; }
            new Harmony("local.shipcoop.hipstest").Patch(AccessTools.PropertyGetter(typeof(InControl.KeyInfo), "IsPressed"), null, new HarmonyMethod(typeof(HipsTest), nameof(FakeKey)));
            var eyes = LynxCameraController.MainCameraTransform; var stood = me.rotation; var place = eyes.position + eyes.forward * 3; var mended = Hips.RollsOn;
            try
            {
                foreach (var mend in new[] { false, true })
                {
                    Hips.RollsOn = mend ? mended : float.MaxValue; me.velocity = me.angularVelocity = Vector3.zero; me.rotation = stood; me.transform.rotation = stood; yield return Steps.Seconds(0.2f);   // the camera turns back only after this frame
                    var last = eyes.rotation; float turned = 0, time = -1, most = 0, mostOther = 0;
                    while (time < Held + After)
                    {
                        yield return null; time += Time.deltaTime; sHeld = time > 0 && time < Held; if (coop.Own.Body != own) { say("HIPS: the own body went away. RESULT FAIL"); yield break; }
                        var view = eyes.rotation; if (time > 0) turned += Mathf.DeltaAngle(0, (Quaternion.Inverse(last) * view).eulerAngles.z); last = view;
                        other.Root.SetActive(true); other.Root.transform.SetPositionAndRotation(place, view);
                        other.Move(new Pose { X = place.x, Y = place.y, Z = place.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = Tool.None, Push = Doing.Push(), Time = Time.time }, Time.time, null, 0);
                        if (time > 0) { most = Mathf.Max(most, Off(own)); mostOther = Mathf.Max(mostOther, Off(other.Body)); }
                    }
                    float left = Off(own), leftOther = Off(other.Body); var right = Mathf.Abs(turned) > 90 && most > Crooked && mostOther > Crooked && (mend ? left < Straight && leftOther < Straight : left > Crooked && leftOther > Crooked);
                    say("HIPS " + (mend ? "with the mend" : "as they were") + ": the view rolled by " + turned.ToString("F0") + " degrees, with the key held for " + Held + " s. While it rolled the hips were off by up to " + most.ToString("F1") + " for oneself and " + mostOther.ToString("F1") + " for the others, and " + After + " s after the key by " + left.ToString("F1") + " and " + leftOther.ToString("F1") + ". RESULT " + (right ? "PASS" : "FAIL"));
                }
            }
            finally { sHeld = false; Hips.RollsOn = mended; me.velocity = me.angularVelocity = Vector3.zero; me.rotation = stood; me.transform.rotation = stood; }
            yield return Steps.Seconds(0.5f);   // whoever comes next places their figures by the camera
        }
    }
}
