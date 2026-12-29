// Test only: the dead go into the furnace and the processor, by themselves over the last metres, in as many pieces as they are in. This PC moves them, and the host brings the order in which they go.
// DeadTest (-Share 4) has it in Free Play, hosting and joining. HazardTest (-Hazards) has it in a career, where there is a notice, and where the furnace pays the host's team.
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class MachineTest
    {
        const float Off = 5;     // metres from the middle of the mouth, where it is let go
        const float Most = 25;   // seconds

        static Vector3 Speed(LimpBody piece) { var sum = Vector3.zero; var mass = 0f; for (var i = 0; i < Limbs.Count; i++) { var limb = piece.Limb(i); if (limb != null) { sum += limb.velocity * limb.mass; mass += limb.mass; } } return sum / mass; }

        internal static void Put(LimpBody piece, Vector3 at)
        {
            var off = at - piece.Middle(); piece.Stir();
            for (var i = 0; i < Limbs.Count; i++) { var limb = piece.Limb(i); if (limb != null) { limb.position += off; limb.velocity = limb.angularVelocity = Vector3.zero; } }
        }

        // What the host counts of bodies in this shift. Nothing on another PC, as the stand-in host doesn't count, and nothing alone or in Free Play.
        static ShiftNews Counted(Coop coop) => !Harm.FreePlay && coop.Session != null && coop.Session.IsHost ? Campaign.Told() : null;

        public static IEnumerator Into(Coop coop, DeadBody dead, CutKind by, string picture, Action<string> say)
        {
            var what = "A BODY INTO THE " + by.ToString().ToUpperInvariant();
            if (!Machines.Front(by, out var mouth, out var way)) { say(what + ": there is none here. RESULT FAIL"); yield break; }
            var pieces = dead.Pieces.ToArray(); var before = Counted(coop); int took = Machines.Took, whole = Machines.Whole; Machines.LastNotice = "";
            var me = BeamTest.Body(); var was = me.position; var turned = me.rotation; var aside = Vector3.Cross(way, Vector3.up).normalized; var from = mouth - way * (Off + 4) + Vector3.up * 1.5f;
            for (var i = 0; i < pieces.Length; i++) Put(pieces[i], mouth - way * Off + aside * (i - (pieces.Length - 1) / 2f) * 1.2f);

            float fastest = 0, slowest = 0, first = -1; var start = Time.time; var shot = false;
            while (dead.Pieces.Count > 0 && Time.time - start < Most)
            {
                BeamTest.Aim(me, from, mouth); yield return null;
                foreach (var piece in dead.Pieces) if (!piece.Figure.Gone) fastest = Mathf.Max(fastest, Vector3.Dot(Speed(piece), way));
                if (Machines.Took == took) continue;
                if (first < 0) first = Time.time - start; else slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
                if (!shot && Time.time - start > first + 0.15f) { shot = true; ScreenCapture.CaptureScreenshot(picture + "-1.png"); }
            }
            var gone = Time.time - start; if (!shot) for (var end = Time.time + 0.15f; Time.time < end; ) { BeamTest.Aim(me, from, mouth); yield return null; slowest = Mathf.Max(slowest, Time.unscaledDeltaTime); }
            ScreenCapture.CaptureScreenshot(picture + (shot ? "-2.png" : "-1.png"));
            for (var end = Time.time + 1; Time.time < end; ) { BeamTest.Aim(me, from, mouth); yield return null; slowest = Mathf.Max(slowest, Time.unscaledDeltaTime); }
            ScreenCapture.CaptureScreenshot(picture + "-3.png"); yield return null; yield return null;

            var after = Counted(coop); var name = dead.Player == coop.MyNumber ? coop.MyName : coop.NameOf(dead.Player);
            var says = Harm.FreePlay ? "" : "REMAINS OF " + name.ToUpperInvariant() + (by == CutKind.Processor ? ": PROCESSED $8.14" : " $" + Dials.Deaths.Scrap.Now.ToString("0"));
            var pays = by == CutKind.Furnace ? 1 : 0; var paid = before == null || after == null || (after.Remains == before.Remains + pays && Math.Abs(after.RemainsPaid - before.RemainsPaid - pays * Dials.Deaths.Scrap) < 0.01);
            say(what + ", in " + pieces.Length + " pieces: at most " + fastest.ToString("F2") + " m/s on its way, the first was gone after " + first.ToString("F1") + " s and the last after " + gone.ToString("F1") + ", " + dead.Pieces.Count + " are left; taken " + (Machines.Took - took) + ", more than half of it "
                + (Machines.Whole - whole) + " times; the notice \"" + Machines.LastNotice + "\"; the host's count " + (after == null ? "isn't here" : before.Remains + " then " + after.Remains + ", $" + before.RemainsPaid + " then $" + after.RemainsPaid) + "; the slowest frame " + (slowest * 1000).ToString("F0") + " ms. RESULT "
                + (dead.Pieces.Count == 0 && Machines.Took - took == pieces.Length && Machines.Whole - whole == 1 && fastest > 0.3f && fastest < 5 && Machines.LastNotice == says && paid ? "PASS" : "FAIL"));
            me.position = was; me.rotation = turned; me.velocity = me.angularVelocity = Vector3.zero; yield return null;
        }
    }
}
