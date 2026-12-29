// The first cut in a session can freeze the game, because the graphics driver then sees the cutter's effects for the first
// time. Preparing every shader in the game at once was far too much for the driver. This shows only the cutter's few effects,
// one at a time with a pause between them, as tiny specks in front of the player just after the ship has loaded.
//
// If the game goes down meanwhile, twice in a row, it stays off (Core\Attempt.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using Carbon.Core.Unity;
using UnityEngine;

namespace ShipCoop
{
    public sealed class Warmup
    {
        const float Before = 5, Show = 0.5f, Pause = 1;   // seconds
        const float TooSlow = 2;                           // stop after a frame as long as this
        const int MostDown = 2;                            // so often in a row may the game go down meanwhile

        public static bool On;
        public static bool Finished { get; private set; }  // all of them were shown
        static Attempt sAttempt;

        // Whether the game went down so often while this was under way that it has to stay off.
        public static bool TooRisky(string folder, Journal log)
        {
            sAttempt = new Attempt(Path.Combine(folder, "preparing-cutter.txt"));
            var times = sAttempt.Down(out var now);
            if (times >= MostDown) { sAttempt.Forget(); return true; }
            if (now) log.LogWarning("The game closed while the cutter's effects were being prepared. That can have any cause, so it is tried once more");
            return false;
        }

        public static void End() { try { sAttempt?.End(); } catch (IOException) { } }

        readonly Coop mCoop;
        readonly Journal mLog;
        Steps mSteps;
        bool mDone;

        public Warmup(Coop coop) { mCoop = coop; mLog = coop.Log; }

        public void Update(bool ready)
        {
            if (!On || mDone || !ready) return;
            if (mSteps == null) mSteps = new Steps(Work());
            try { if (!mSteps.Run()) { mDone = true; End(); } }
            catch (Exception e) { mDone = true; End(); mLog.LogWarning("Preparing the cutter's effects stopped: " + e); }
        }

        static IEnumerable<KeyValuePair<string, FXElement>> Effects()
        {
            LineRenderer line; int hits;
            var stinger = OwnCutter.StingerLooks(out line);
            if (stinger != null) { yield return Pair("stinger hit", stinger.HitFX); yield return Pair("stinger on something hard", stinger.UncuttableHitFX); }
            OwnCutter.SawLooks(out line, out hits);
            var saw = OwnCutter.Own<CuttingController>();
            var data = saw == null ? null : new Private<CuttingController, ICutterData>("mData").Of(saw);
            if (data == null && saw != null)   // the game only fills that in once the splitsaw has been selected
            {
                var asset = new Private<CuttingController, CutterAsset>("m_CutterAsset").Of(saw);
                if (asset != null) data = asset.Data;
            }
            if (data == null) yield break;
            yield return Pair("splitsaw charge", data.BarrelChargeFX);
            yield return Pair("splitsaw miss", data.MissedCutFX);
            yield return Pair("splitsaw miss flash", data.MissedMuzzleFlashFX);
            if (data.CutExecutionAsset == null || data.CutExecutionAsset.Data == null) yield break;
            ICutExecutionData shot = data.CutExecutionAsset.Data;
            yield return Pair("splitsaw shot", shot.GunDischargeFX);
            yield return Pair("splitsaw hit", shot.CuttingBeamImpactFX);
            yield return Pair("splitsaw on something too strong", shot.UnderPoweredImpactFX);
            yield return Pair("splitsaw on something hard", shot.UncuttableImpactFX);
            foreach (var cut in shot.CutLines ?? new List<CutLineAsset>())
            {
                if (cut == null || cut.Data == null) continue;
                ICutLineData at = cut.Data;
                yield return Pair("splitsaw cut flash", at.MuzzleFlashFX);
                yield return Pair("splitsaw cut", at.CutFX);
            }
        }

        static KeyValuePair<string, FXElement> Pair(string name, FXElement effect) { return new KeyValuePair<string, FXElement>(name, effect); }

        IEnumerator Work()
        {
            yield return Steps.Seconds(Before);
            var found = Effects().ToArray();
            mLog.LogInfo("Effects of the cutter: " + string.Join(", ", found.Select(e => e.Key + " " + (e.Value == null ? "none" : e.Value.name)).ToArray()));
            var all = found.Where(e => e.Value != null).GroupBy(e => e.Value).Select(g => g.First()).ToArray();
            if (all.Length == 0) { mLog.LogInfo("No effects of the cutter to prepare"); yield break; }
            sAttempt?.Begin();
            mLog.LogInfo("Preparing " + all.Length + " effects of the cutter");
            foreach (var effect in all)
            {
                var eyes = LynxCameraController.MainCameraTransform;
                if (eyes == null || GameSession.SpawnPoolManager == null) yield break;
                var made = GameSession.SpawnPoolManager.SpawnObject<FXElement>(effect.Value, eyes.position + eyes.forward * 3, eyes.rotation, null, null);
                if (made == null) continue;
                var size = made.transform.localScale;
                made.transform.localScale = size * 0.01f;
                var longest = 0f;
                for (var until = Time.realtimeSinceStartup + Show; Time.realtimeSinceStartup < until; ) { yield return null; longest = Mathf.Max(longest, Time.unscaledDeltaTime); }
                if (made != null) { made.transform.localScale = size; made.DetachElement(); }   // it goes back to the game's pool
                mLog.LogInfo("Prepared " + effect.Key + ", slowest frame " + (longest * 1000).ToString("F0") + " ms");
                if (longest > TooSlow) { mLog.LogWarning("That took too long, so the rest is left alone"); yield break; }
                yield return Steps.Seconds(Pause);
            }
            Finished = true;
            mLog.LogInfo("The cutter's effects are prepared");
        }
    }
}
