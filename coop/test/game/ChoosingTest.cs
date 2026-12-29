// Test only. A guest in the Hab claims a ship on their own job board, as the game does it once they confirm. -ChooseOld: without the
// protection, to see what happens.
using System;
using System.Collections;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class ChoosingTest
    {
        public static bool Old;
        static int sBefore;

        static string State_()
        {
            var bay = ModuleService.Instance;
            return Cutting.All().Count() + " parts, the bay's ship " + (bay.CurrentShipPreview == null ? "none" : bay.CurrentShipPreview.ShipName + (bay.CurrentShipPreview.IsManifestValid ? "" : " (gone)")) + ", chosen next " + (bay.NextShipPreview == null ? "none" : bay.NextShipPreview.ShipName);
        }

        public static IEnumerator Run(Coop coop, Action<string> say)
        {
            yield return Steps.Seconds(2);
            var board = Resources.FindObjectsOfTypeAll<JobBoardScreenController>().FirstOrDefault(b => b.gameObject.scene.IsValid());
            var offer = PlayerProfileService.Instance.Profile.ShipClassToAvailablePreviewsMap.Values.SelectMany(v => v).FirstOrDefault(p => p != null);
            if (board == null || offer == null) { say("Claiming a ship as a guest: job board " + (board != null) + ", a ship on it " + (offer != null) + ". RESULT FAIL"); yield break; }
            var picked = AccessTools.Field(typeof(JobBoardScreenController), "mCurrentlySelectedShip"); var was = picked.GetValue(board);
            var card = Resources.FindObjectsOfTypeAll<ShipCardController>().First(c => c.gameObject.scene.IsValid());
            var preview = AccessTools.Property(typeof(ShipCardController), "ShipPreview"); var kept = preview.GetValue(card, null);
            sBefore = Cutting.All().Count(); var stopped = Choosing.Stopped;
            say("Claiming " + offer.ShipName + " as a guest" + (Old ? ", as before B-024" : "") + ". Before: " + State_());
            preview.SetValue(card, offer, null); picked.SetValue(board, card);
            Choosing.TestOld = Old;
            try { AccessTools.Method(typeof(JobBoardScreenController), "SetupCurrentlySelectedShipForSpawn").Invoke(board, null); }
            finally { Choosing.TestOld = false; preview.SetValue(card, kept, null); picked.SetValue(board, was); }
            yield return Steps.Seconds(5);
            var now = Cutting.All().Count();
            say("After: " + State_() + ", stopped " + (Choosing.Stopped - stopped) + (Old ? "" : ". RESULT " + (sBefore > 0 && now == sBefore && Choosing.Stopped == stopped + 1 && ModuleService.Instance.NextShipPreview == null ? "PASS" : "FAIL")));
        }

        // Once the next shift has begun.
        public static void After(Action<string> say) { say("In the next shift: " + State_() + ". Before the claim there were " + sBefore + " parts"); }
    }
}
