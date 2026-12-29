// Test only (share=6, with a stand-in that can be hurt): the reticle turns red on another player and latches to them (RedAim.cs). The stand-in drifts past 3.5 m away, and this player
// aims beside them, at them and away again: with the grapple, the stinger and the splitsaw. Red has to say what the tool does, so the grapple is pressed too. How it looks is for a person to see, in bodies-reticle-*.png.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class ReticleTest
    {
        const float Apart = 3.5f, Lower = 0.45f;   // metres: from the eyes, as in PastTest, and of the chest below the eyes
        const int GrappleButton = 10;

        static Coop sCoop; static Action<string> sSay; static Rigidbody sMe; static int sOther; static string sFolder; static Vector3 sFrom, sLook;
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static PlayerBody Them => sCoop.FigureOf(sOther);
        static Vector3 Chest => Them == null ? sFrom + Eyes.forward : Them.Bone(Bones.Spine2).position;
        static Vector3 Beside(float metres) => Chest + Eyes.right * metres;
        static void Check(string what, bool good, string seen) => sSay("RETICLE " + what + ": " + seen + ". RESULT " + (good ? "PASS" : "FAIL"));
        static bool IsRed => Mathf.Abs(sShade.r - 1) + Mathf.Abs(sShade.g - 0.424f) + Mathf.Abs(sShade.b - 0.424f) < 0.1f;   // ours. The game may have a red of its own for what can't be grappled
        static string Now => "on " + RedAim.Now.On + ", colour " + sShade.ToString("F2") + ", wedges " + (RedAim.Shown != null);

        // Right before the picture is drawn. The game moves and colours its reticle a little back in every frame, and the mod then puts it right again, so in between it is neither.
        static Color sShade; static int sFrames, sRight; static float sWorst, sLeast; static bool sFollows;
        static void BeforePicture()
        {
            sShade = RedAim.Shade; if (!sFollows || !RedAim.Now.Moves || sCoop.Catch == null) return;
            sFrames++; sWorst = Mathf.Max(sWorst, RedAim.Off(sCoop.SpotsOf(RedAim.Now.On)[RedAim.Now.Spot])); sLeast = Mathf.Min(sLeast, RedAim.Off(Eyes.position + Eyes.forward * Apart));
            if (sCoop.Catch.Aims(out var spot) == RedAim.Now.On && spot == RedAim.Now.Spot) sRight++;
        }

        static IEnumerator Aim(Func<Vector3> at, float seconds) { for (var end = Time.time + seconds; Time.time < end;) { BeamTest.Aim(sMe, sFrom, at()); yield return null; } }

        static IEnumerator Take(EquipmentController.Equipment what)
        {
            var tools = UnityEngine.Object.FindObjectOfType<EquipmentController>();
            if (tools.CurrentEquipment != what) AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(tools, new object[] { what });
            yield return Aim(() => Beside(2), 2); if (tools.CurrentEquipment != what) sSay("RETICLE: " + what + " isn't in the hand, but " + tools.CurrentEquipment + ". RESULT FAIL");
        }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = BeamTest.Body(); sOther = coop.Visible().FirstOrDefault(); BeamTest.Ready();
            for (var end = Time.time + 60; Them == null && Time.time < end;) yield return null;
            if (Them == null) { say("RETICLE: the stand-in has no figure. RESULT FAIL"); yield break; }
            if (!PastTest.Room(out sFrom, out sLook)) { say("RETICLE: no free place for it. RESULT FAIL"); yield break; }
            yield return Aim(() => sFrom + sLook * Apart, 0.7f);
            HazardTest.Order(coop, 24, sFrom + sLook * Apart + Eyes.up * Lower, 0.3f);   // it waits for two seconds, and is on its way for sixteen
            Application.onBeforeRender += BeforePicture; try { yield return All(); } finally { Application.onBeforeRender -= BeforePicture; }
        }

        static IEnumerator All()
        {
            yield return Take(EquipmentController.Equipment.GrappleHook); yield return Grapple(); yield return Press(); yield return Tether();
            yield return Take(EquipmentController.Equipment.CuttingTool); var tool = UnityEngine.Object.FindObjectOfType<CuttingToolController>();
            if (tool == null) { sSay("RETICLE: no cutter. RESULT FAIL"); yield break; }
            tool.SetCutterMode(CuttingToolController.CutterMode.Scalpel); yield return Middle("the stinger", "stinger");
            tool.SetCutterMode(CuttingToolController.CutterMode.Cutter); yield return Middle("the splitsaw", "saw");
            tool.SetCutterMode(CuttingToolController.CutterMode.Scalpel); yield return Aim(() => sFrom + sLook * Apart, 0.7f); yield return OnSuitTest.Run(sCoop, sFolder, sSay, sMe, sOther, sFrom, sLook);
            yield return Cost();
        }

        // It is on nobody 2 m beside them, on them a hand's width beside the chest, follows them, and lets go.
        static IEnumerator Grapple()
        {
            Check("grapple, 2 m beside them", RedAim.Now.On < 0 && RedAim.Shown == null && !IsRed, Now);
            yield return Aim(() => Beside(0.25f), 0.7f); Check("grapple, 25 cm beside their chest", RedAim.Now.On == sOther && RedAim.Now.Moves && IsRed && RedAim.Shown != null, Now);
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-reticle-grapple.png"));

            var began = Chest; sFrames = sRight = 0; sWorst = 0; sLeast = float.MaxValue; sFollows = true; yield return Aim(() => Beside(0.25f), 2.5f); sFollows = false;
            Check("it follows them, and it is where the hook would go", sFrames > 20 && sWorst < 0.3f && sRight >= sFrames * 0.95f, "off the place by at most " + sWorst.ToString("F2") + " of its width, off the middle by at least " + sLeast.ToString("F2") + ", as the grapple says in " + sRight + " of " + sFrames + " frames; they went " + Vector3.Distance(began, Chest).ToString("F2") + " m");

            var left = Time.time; float gone = -1; for (var end = Time.time + 1.5f; Time.time < end;) { BeamTest.Aim(sMe, sFrom, Beside(2)); yield return null; if (gone < 0 && RedAim.Now.On < 0) gone = Time.time - left; }
            var off = RedAim.Off(Eyes.position + Eyes.forward * Apart);
            Check("it lets go, and the game has it back", gone >= Dials.Reticle.Sticks - 0.05f && gone < Dials.Reticle.Sticks + 0.4f && !IsRed && RedAim.Shown == null, "after " + gone.ToString("F2") + " s; " + Now + ", off the middle by " + off.ToString("F2"));   // that last one is only said: a part may be there, and then it goes to that
        }

        // Whom it is on is whom a press catches.
        static IEnumerator Press()
        {
            yield return Aim(() => Beside(0.25f), 0.5f); var on = RedAim.Now.On; BeamTest.Press(GrappleButton); yield return Aim(() => Beside(0.25f), 0.3f);
            var caught = sCoop.Catch.Victim; yield return Aim(() => Beside(0), 0.3f); var held = Now; var moves = RedAim.Now.Moves; BeamTest.Release(); yield return Aim(() => Beside(2), 0.5f);
            Check("the press catches the one it is on", on == sOther && caught == on && !moves, "on " + on + ", caught " + caught + "; while held " + held + ", goes to a place " + moves);
        }

        // With grappling off it goes where a tether would, and with both off it only turns red, in the middle.
        static IEnumerator Tether()
        {
            sCoop.Turn(Dials.Grapple.Allowed, 0); yield return Aim(() => Beside(0.25f), 0.7f); var says = sCoop.Catch.Tethers.Aims(out var spot);
            Check("without the grapple it is where a tether would go", RedAim.Now.On == sOther && RedAim.Now.Moves && says == sOther && RedAim.Now.Spot == spot && IsRed, Now + ", the tether says " + says);
            sCoop.Turn(Dials.Tether.Allowed, 0); yield return Aim(() => Beside(0), 0.7f); Check("without both, at their chest", RedAim.Now.On == sOther && !RedAim.Now.Moves && IsRed, Now + ", goes to a place " + RedAim.Now.Moves);
            sCoop.Turn(Dials.Grapple.Allowed, 1); sCoop.Turn(Dials.Tether.Allowed, 1); yield return Aim(() => Beside(2), 0.5f);
        }

        static IEnumerator Middle(string what, string picture)
        {
            yield return Aim(() => Beside(2), 1.5f); Check(what + ", 2 m beside them", RedAim.Now.On < 0 && !IsRed && RedAim.Shown == null, Now);
            yield return Aim(() => Beside(0), 0.7f); Check(what + ", at their chest", RedAim.Now.On == sOther && !RedAim.Now.Moves && IsRed && RedAim.Shown != null, Now);
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-reticle-" + picture + ".png")); yield return Aim(() => Beside(0), 0.2f);
            yield return Aim(() => Beside(2), 1.5f); Check(what + ", away again", RedAim.Now.On < 0 && !IsRed && RedAim.Shown == null, Now);
        }

        // Only said, as the PC may be doing something else.
        static IEnumerator Cost()
        {
            foreach (var what in new[] { EquipmentController.Equipment.CuttingTool, EquipmentController.Equipment.GrappleHook })
            {
                yield return Take(what); yield return Aim(() => Beside(0), 0.5f); var best = double.MaxValue;
                for (var n = 0; n < 60; n++) { var clock = System.Diagnostics.Stopwatch.StartNew(); RedAim.Late(sCoop); best = Math.Min(best, clock.Elapsed.TotalMilliseconds); yield return Aim(() => Beside(0), 0.01f); }
                sSay("RETICLE takes " + best.ToString("F3") + " ms of a frame with " + what + " at the least, on " + RedAim.Now.On);
            }
        }
    }
}
