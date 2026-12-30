// A guest's own Hab once more, over an empty bay, when the host's loads again for the story (Core\HabAgain.cs has when, and why).
//
// The game has no such loading. It adds a Hab as a shift ends, and takes it away as the next one starts. This puts the second into the first, in the
// place of its one step that mustn't come again: the one that makes this player's own job offers a shift older. All else is what comes after every shift:
// their career is saved as it is, and the host's ship stays out of that (Campaign.BeforeShipSave). No shift is counted, and nothing is paid twice.
using System;
using System.Reflection;
using System.Threading.Tasks;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class HabReload
    {
        const float LookEvery = 0.5f;
        const float Shown = 1;      // so long the new Hab is there before its loading screen is pressed on
        const float Gives = 90;     // a loading that takes longer than that went wrong, and then no key is pressed later on

        static readonly HabWait sWait = new HabWait(); static float sNext;
        static bool sOurs;          // the loading that begins now is this one
        static float sBegan = -1, sThere = -1;   // our loading, until its screen is gone
        public static int Loaded, Pressed;       // for tests

        static class Its
        {
            public static readonly MethodInfo TakeAway = AccessTools.Method(typeof(SceneLoader), "UnloadHabAndResumeShiftAsync_Step1_UnloadHabScene") ?? throw new MissingMethodException("SceneLoader", "UnloadHabAndResumeShiftAsync_Step1_UnloadHabScene");
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(SceneLoader), "LoadHabForPostShiftAsync_Step1_RefreshJobBoard", before: "BeforeOffers");
        }

        static bool BeforeOffers(SceneLoader __instance, ref Task __result)
        {
            if (!sOurs) return true;
            sOurs = false;
            __result = (Task)Its.TakeAway.Invoke(__instance, null);
            return false;
        }

        public static void Soon() { sWait.Begin(Time.realtimeSinceStartup); }
        public static void End() { sWait.End(); sOurs = false; }

        // The loading screen is there for the loading only. Nobody asked for this one, and in run 296 the screen that waits for a key was black. So its key is
        // pressed for the player. Also after a session: the Hab still comes then, and would wait.
        static void PressOn(Coop coop)
        {
            if (sBegan < 0) return;
            var now = Time.realtimeSinceStartup;
            var waits = GameSession.CurrentGameState == GameSession.GameState.LoadingComplete && Game.Scene == SceneLoader.SceneType.Hab;
            if (waits && sThere < 0) sThere = now;
            if (waits && now - sThere < Shown) return;
            if (!waits && sThere < 0 && now - sBegan < Gives) return;   // it still loads
            sBegan = sThere = -1;                                       // pressed on, by the player or here, or it never came
            if (!waits) return;
            Pressed++; coop.Log.LogInfo("Story: the Hab is there again; pressing on from its loading screen");
            Game.PressAnyKey();
        }

        public static void Update(Coop coop)
        {
            PressOn(coop);
            if (!sWait.On || Time.realtimeSinceStartup < sNext) return;
            sNext = Time.realtimeSinceStartup + LookEvery;
            var flow = coop.Flow; var loads = Game.Loading || flow.Cover.On || flow.Loading;
            if (flow.Level == null) coop.Untell("The host left the bay");   // it was empty before too, and this says what comes now
            if (!sWait.Now(coop.Connected && Story.Away && Campaign.InHab, flow.Level == null ? 0 : flow.Level.Visit, flow.Visit, loads, !loads && HabScene.On, Time.realtimeSinceStartup)) return;
            coop.Log.LogInfo("Story: loading the Hab again, as the host does");
            Game.ClearHab(coop.Log);
            try { HabScene.Cut(); } catch (Exception e) { coop.Log.LogWarning("Story: couldn't end the evening's scene: " + e); }   // one that takes longer than we wait
            // With the game's loading screen, as after every shift. Without it one would look into the bay until the new Hab is there.
            sOurs = true; Loaded++; sBegan = Time.realtimeSinceStartup; sThere = -1;
            SceneLoader.Instance.LoadHabForPostShiftAsync();
            if (Game.Loading) try { HabScene.Gone(); } catch (Exception e) { coop.Log.LogWarning("Story: couldn't take the evening's scene out: " + e); }
        }
    }
}
