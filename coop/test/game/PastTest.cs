// Test only (share=5, with a stand-in that can be hurt): somebody drifts past at 0.5, 1 and 2 m/s, 3.5 m away, and this player's own stinger is kept on them by its trigger.
// Can a second on one spot be had? First with the aim right on them, which has to do it. Then with one that wanders like the hand in the table "How steady a hand has to be"
// (docs\design\damage-and-death.md, D3): by 5 cm it has to do it at 0.5 and 1 m/s, and the rest only says how it went. How much a real hand wanders, no test can tell.
// Each pass leaves past-<number>.csv: where the beam was in every frame. From that it can be worked out how the pass would have gone with other values.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class PastTest
    {
        const float Apart = 3.5f, Half = 2.5f, Lower = 0.45f, Stays = 0.2f, Wide = 1.2f;   // metres: from the shooter's eyes, of the path to each side (as Dummy.Past), and of the chest below the eyes. Stays: seconds, in which half of a wander is forgotten. Wide: metres, how far beside their chest is surely beside them

        static Coop sCoop; static Action<string> sSay; static Rigidbody sMe; static int sOther; static string sFolder;
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static PlayerBody Them => sCoop.FigureOf(sOther);
        static EquipmentController Tools => UnityEngine.Object.FindObjectOfType<EquipmentController>();

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = BeamTest.Body(); sOther = coop.Visible().FirstOrDefault(); BeamTest.Ready();
            for (var end = Time.time + 60; Them == null && Time.time < end; ) yield return null;
            if (Them == null || !Harm.FreePlay) { say("DRIFTING PAST: the stand-in's figure " + (Them != null) + ", Free Play " + Harm.FreePlay + ". RESULT FAIL"); yield break; }
            if (Tools.CurrentEquipment != EquipmentController.Equipment.CuttingTool) AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(Tools, new object[] { EquipmentController.Equipment.CuttingTool });
            yield return Steps.Seconds(2); var tool = UnityEngine.Object.FindObjectOfType<CuttingToolController>();
            if (tool == null || Tools.CurrentEquipment != EquipmentController.Equipment.CuttingTool) { say("DRIFTING PAST: no cutter in the hand, but " + Tools.CurrentEquipment + ". RESULT FAIL"); yield break; }
            tool.SetCutterMode(CuttingToolController.CutterMode.Scalpel);
            if (!Room(out var from, out var look)) { say("DRIFTING PAST: no free place for it. RESULT FAIL"); yield break; }

            yield return Beside(from, look); var seed = 0; var all = new List<string>();
            foreach (var off in new[] { 0f, 0.05f, 0.1f })
            {
                int through = 0, tries = 0;
                foreach (var speed in new[] { 0.5f, 1f, 2f }) for (var again = off == 0 ? 1 : 2; again > 0; again--) { tries++; yield return Pass(from, look, speed, off, ++seed); if (sThrough) through++; }
                all.Add(Says(off) + " " + through + " of " + tries);
            }
            say("DRIFTING PAST, burnt through in all: " + string.Join("; ", all));
            say("OUT OF RANGE under the sight: in " + sWarned[0] + " of " + sFrames[0] + " frames with the beam on them, in " + sWarned[1] + " of " + sFrames[1] + " with it held beside them (they were there: " + sThere + "), and in " + sWarned[2] + " of " + sFrames[2] + " in which it missed them on the way. RESULT " + (sWarned[0] == 0 && sFrames[0] > 0 && sThere && sFrames[1] > 0 && sWarned[1] >= 0.8f * sFrames[1] ? "PASS" : "FAIL"));
        }

        // The game's own text there has to stay away while the beam works on them, and has to come when it goes by. Told from the third frame on, as both sides look once in each frame.
        // where: 0 on them, 1 held beside them, 2 beside them by chance, in a pass. There something of the ship may be behind them, and then the game rightly says nothing.
        static CutWarningUIController sWarning; static readonly int[] sWarned = new int[3], sFrames = new int[3]; static int sSame, sWas; static bool sThere;
        static void Warned(int where)
        {
            sSame = where == sWas ? sSame + 1 : 0; sWas = where; if (sSame < 3) return;
            sFrames[where]++; if (sWarning != null && sWarning.gameObject.activeInHierarchy) sWarned[where]++;
        }

        // A second with the beam held beside them, on the side where nothing of the ship is within its reach. The passes can't show that: with an aim that is 10 cm off it still was on them in 98% of all frames.
        static IEnumerator Beside(Vector3 from, Vector3 look)
        {
            var middle = from + look * Apart; Func<Vector3> chest = () => Them == null ? middle : Them.Bone(Bones.Spine2).position; var stinger = OwnCutter.Own<ScalpelController>(); Vector3? aside = null;
            for (var tries = 0; tries < 5 && aside == null; tries++)
            {
                if (tries > 0) { if (!Room(out from, out look)) break; middle = from + look * Apart; }   // the passes keep theirs
                for (var end = Time.time + 0.7f; Time.time < end; ) { BeamTest.Aim(sMe, from, middle); yield return null; }
                HazardTest.Order(sCoop, 24, middle + Eyes.up * Lower, 0.5f);
                for (var end = Time.time + 0.9f; Time.time < end; ) { BeamTest.Aim(sMe, from, chest()); yield return null; }   // it stands at the start of its path for two seconds
                for (var i = 0; i < 12 && aside == null; i++)
                {
                    var off = Quaternion.AngleAxis(i * 30, (chest() - from).normalized) * Eyes.up * Wide; var way = (chest() + off - from).normalized;
                    if (!Physics.SphereCast(from + way, 0.5f, way, out _, stinger.Data.Range, stinger.Data.LayerMask)) aside = off;   // wide enough for when they move on meanwhile
                }
            }
            if (aside == null) { sSay("BESIDE THEM: something of the ship is within the stinger's " + stinger.Data.Range.ToString("F0") + " m on every side, in five places. RESULT FAIL"); yield break; }
            sWarning = OwnCutter.Own<CutWarningUIController>(); sSame = 0; BeamTest.Press(380);
            for (var end = Time.time + 1; Time.time < end; )
            {
                BeamTest.Aim(sMe, from, chest() + aside.Value); yield return null;
                if (OwnCutter.StingerAims(out _, out _)) Warned(Touches(out _, out _) ? 0 : 1); else sSame = 0;
            }
            BeamTest.LetGo(); sThere = Them != null; yield return Steps.Seconds(1);
        }

        static string Says(float off) => off == 0 ? "aim right on them" : "aim off by about " + (off * 100).ToString("F0") + " cm each way";

        // A place that can be reached from here, from which such a path is free, and all between.
        internal static bool Room(out Vector3 from, out Vector3 look)
        {
            var eyes = Eyes; from = look = Vector3.zero;
            for (var i = 0; i < 3000; i++)
            {
                var step = UnityEngine.Random.onUnitSphere; var far = 3 + i * 0.01f; from = eyes.position + step * far; look = UnityEngine.Random.onUnitSphere;
                if (Physics.SphereCast(eyes.position + step, 0.5f, step, out _, far, ~0, QueryTriggerInteraction.Ignore)) continue;
                var turn = Quaternion.FromToRotation(eyes.forward, look) * eyes.rotation; Vector3 middle = from + look * Apart, side = turn * Vector3.right * (Half + 0.5f);
                if (!Physics.CheckCapsule(middle - side, middle + side, 1.3f, ~0, QueryTriggerInteraction.Ignore) && !Physics.CheckCapsule(from, middle, 1.3f, ~0, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        static bool sThrough;   // the last one was burnt through, and the host let it count

        // Where this player's beam is on them now, on a suit that stands as it was made (Heating.cs), for the trace. Burns says the last place for a frame longer than the beam is there: then it is exactly the same.
        static Vec sLast;
        static bool Touches(out int limb, out P3 rest)
        {
            var pose = new Pose(); limb = -1; rest = new P3(); if (!sCoop.Burns.Says(ref pose)) return false;
            var at = pose.OnAt; if (at.X == sLast.X && at.Y == sLast.Y && at.Z == sLast.Z) return false;
            sLast = at; var bone = BodySpot.From(pose.On).Bone; var body = sCoop.Kit.Body; limb = Bones.Limb(bone); rest = body.SkinAt[bone] + body.SkinTurned[bone] * new P3(at.X, at.Y, at.Z); return true;
        }

        static IEnumerator Pass(Vector3 from, Vector3 look, float speed, float off, int seed)
        {
            // It looks at the middle of the path first, so that the stand-in knows which way is past.
            for (var end = Time.time + 0.7f; Time.time < end; ) { BeamTest.Aim(sMe, from, from + look * Apart); yield return null; }
            var middle = from + look * Apart; var start = middle - Eyes.right * Half; HazardTest.Order(sCoop, 24, middle + Eyes.up * Lower, speed);
            var hand = new Hand(off, seed); Func<Vector3> chest = () => Them == null ? start : Them.Bone(Bones.Spine2).position;
            // It waits at the start for two seconds. The trigger is pulled once it moves.
            for (var end = Time.time + 1.6f; Time.time < end; ) { BeamTest.Aim(sMe, from, hand.At(chest(), Eyes)); yield return null; }
            var rest = chest(); for (var end = Time.time + 3; Time.time < end && Vector3.Distance(chest(), rest) < 0.05f; ) { BeamTest.Aim(sMe, from, hand.At(chest(), Eyes)); yield return null; }

            var trace = new List<string> { "time,right,up,limb,x,y,z,hottest" }; float touched = -1, hottest = 0, went = 0, missed = 0; int claimed = Hitting.Claimed, counted = Hitting.Counted, frames = 0, on = 0, lit = 0, last = -1, swaps = -1; float came = 0; var spots = new HashSet<int>(); var was = chest(); var shot = off > 0 || speed != 1;
            sWarning = OwnCutter.Own<CutWarningUIController>(); sSame = 0; BeamTest.Press(380); var began = Time.time;
            while (Hitting.Claimed == claimed && Time.time - began < 2 * Half / speed)
            {
                BeamTest.Aim(sMe, from, hand.At(chest(), Eyes)); yield return null;
                frames++; missed += hand.Off; went = Vector3.Distance(was, chest()); var beam = OwnCutter.StingerAims(out _, out _); if (beam) lit++;
                foreach (var s in sCoop.Burns.Spots) if (s.By == sCoop.MyNumber) { spots.Add(s.Id); hottest = Mathf.Max(hottest, s.Share); }
                var now = Time.time - began; var touches = Touches(out var limb, out var rested); if (touches) { on++; if (touched < 0) touched = now; if (limb != last) { last = limb; came = now; swaps++; } }
                if (beam) Warned(touches ? 0 : 2); else sSame = 0;
                trace.Add(string.Join(",", new[] { now, hand.X, hand.Y, limb, rested.X, rested.Y, rested.Z, hottest }.Select(n => n.ToString("F4", CultureInfo.InvariantCulture))));
                if (!shot && hottest > 0.5f) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-living-past.png")); }
            }
            var took = Time.time - began; BeamTest.LetGo(); File.WriteAllLines(Path.Combine(sFolder, "past-" + seed + ".csv"), trace); var hit = Hitting.Claimed == claimed + 1;
            for (var end = Time.time + 2.5f; hit && Hitting.Counted == counted && Time.time < end; ) yield return null;
            sThrough = hit && Hitting.Counted == counted + 1; float since = took - Mathf.Max(0, touched), stayed = took - came;   // stayed: since the beam last came to the limb that it burns through. An arm before the chest takes it, and each spot has to be heated by itself
            var has = off == 0 || (off < 0.06f && speed < 1.5f); var real = went / took; frames = Math.Max(1, frames);
            sSay("DRIFTING PAST " + seed + ", at " + speed.ToString("F1") + " m/s (seen " + real.ToString("F2") + "), " + Says(off) + (off == 0 ? "" : ", " + (missed / frames * 100).ToString("F0") + " cm from the middle") + ": "
                + (sThrough ? "burnt through " + since.ToString("F2") + " s after the first touch, " + stayed.ToString("F2") + " after it last came to that limb (" + swaps + " times from one limb to another), " + took.ToString("F2") + " after the trigger" : hit ? "claimed after " + took.ToString("F2") + " s, but it didn't count" : "not burnt through in " + took.ToString("F1") + " s")
                + "; hottest " + (hottest * 100).ToString("F0") + "%, spots " + spots.Count + ", first touch after " + touched.ToString("F2") + " s, on them in " + on * 100 / frames + "% of " + frames + " frames, beam out in " + lit * 100 / frames + "%"
                + (!has ? "" : ". RESULT " + (sThrough && (off > 0 || stayed < Dials.Cutters.Burn + 0.5f) && Mathf.Abs(real - speed) < 0.25f * speed ? "PASS" : "FAIL")));
            yield return Steps.Seconds(1);
        }

        // Where a hand points that isn't quite steady: off by about so much each way, and somewhere else after a few tenths of a second. The same for the same seed.
        sealed class Hand
        {
            readonly float mOff; readonly System.Random mRandom; float mX, mY; public float X => mX; public float Y => mY; public float Off => Mathf.Sqrt(mX * mX + mY * mY);   // metres from the middle
            public Hand(float off, int seed) { mOff = off; mRandom = new System.Random(seed); mX = off * Bell(); mY = off * Bell(); }
            float Bell() => (float)(Math.Sqrt(-2 * Math.Log(1 - mRandom.NextDouble())) * Math.Cos(2 * Math.PI * mRandom.NextDouble()));
            public Vector3 At(Vector3 middle, Transform eyes)
            {
                var keep = Mathf.Pow(0.5f, Time.deltaTime / Stays); var fresh = mOff * Mathf.Sqrt(1 - keep * keep); mX = mX * keep + fresh * Bell(); mY = mY * keep + fresh * Bell();
                return middle + eyes.right * mX + eyes.up * mY;
            }
        }
    }
}
