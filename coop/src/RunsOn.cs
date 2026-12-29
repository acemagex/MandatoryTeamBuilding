// The ship runs on for everyone, whatever this player's window or menu does. The owner, 2026-12-25: "I'd rather have a more robust system that doesn't rely on my screen settings to determine game state."
//
// The game stops the time in its pause menu and for some messages, and it pauses by itself when another window comes to the front. With others in the ship that would stop it for them too: on the host's PC
// nothing would move any more, and a joining player would fall behind. So with others in the ship
//  - the time goes on in the menu, and so does the shift's clock, there and on the death screen;
//  - leaving the window pauses nothing: the state stays as it is. The game has a switch of its own (off, as it comes) that takes all keys away meanwhile and tells every tool that its key was let go: that is on then;
//  - the mouse stays free for the other window, also when the state changes behind it.
// Alone all is as the game does it. Steam's overlay counts as another window, for the game too.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class RunsOn
    {
        static class Its
        {
            public static readonly Private<PauseMenuController, bool> ByWindow = new Private<PauseMenuController, bool>("mPausedWithLostFocus");
            public static readonly System.Reflection.MethodInfo Show = AccessTools.Method(typeof(PauseMenuController), "ShowPauseMenu");
        }
        static class Page
        {
            public static readonly Private<GameOverMessageController, bool> Last = new Private<GameOverMessageController, bool>("mIsLastDeath");
            public static readonly Private<GameOverMessageController, bool> Failed = new Private<GameOverMessageController, bool>("mIsInObjectiveFailState");
        }

        const float Margin = 0.5f;   // seconds before the clock is at its end. The game lets no frame count for more than a third of one

        static Coop Coop { get { return Coop.Instance; } }
        static readonly PauseHeld sHeld = new PauseHeld();
        static bool sKept, sToldWindow, sWasAway, sNoKeys, sKnowsPages;
        static readonly GameOverMessageController[] sNoPages = new GameOverMessageController[0];
        static GameOverMessageController[] sPages; static float sDeadAt = -1;   // the game's death screen, and since when it is up
        static float sMenuAt = -1;          // since when the pause menu is open while the game goes on

        public static bool Fits;            // the patches are in
        public static bool TestSteers;      // for tests: they play, although their window is behind others
        public static bool ToldMenu { get; private set; }   // also for tests: a message had to say that the game goes on in the menu
        public static int Held, Left, Entered, Clocks, Spares;   // for tests: pauses kept back, left and made up for, how often the clock was started again, and death screens closed for it

        // Another window is in front, so this player steers nothing.
        public static bool Away { get { return !TestSteers && LynxControls.Instance != null && !LynxControls.Instance.IsGameFocused; } }
        public static bool Together { get { return Coop != null && Coop.WithOthers && Coop.InShipNow; } }

        // Where the game pauses for that: while playing, and at a message window or in the shop.
        static bool Pausable { get { return GameSession.CurrentGameState == GameSession.GameState.Gameplay || GameSession.CurrentGameState == GameSession.GameState.NIS; } }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            sKnowsPages = patches.Has(typeof(Page));   // without it the clock stands still on the death screen, as in the game
            patches.Add(typeof(PauseMenuController), "SystemFocusChangeEvent", before: "BeforeFocus", rewrite: "AskUs");
            patches.Add(typeof(LynxControls), "OnFocusChange", rewrite: "AskUs");
            patches.Add(typeof(LynxControls), "RefreshApplicationFocusSettings", rewrite: "AskUs");
            patches.Add(typeof(LynxControls), "AdjustCursorForGameState", after: "AfterKeys");
        }

        // False: the game doesn't pause. The event itself is the game's own and can't be named here, but it always says what IsGameFocused does.
        static bool BeforeFocus(PauseMenuController __instance)
        {
            try
            {
                if (LynxControls.Instance.IsGameFocused || __instance.IsShowing || !Pausable || !sHeld.Keeps(Together)) return true;
                Held++;
                DropTether();
                Coop.Log.LogInfo("Another window is in front. The game goes on, without this player's keys");
                return false;
            }
            catch (Exception e) { Coop.Log.LogWarning("Leaving the window pauses the game this time: " + e); return true; }
        }

        // A tether that is being placed is given up, as at a pause. Told that the key was let go, the game would place it wherever the player looks now.
        static void DropTether()
        {
            if (Coop.Catch != null) Coop.Catch.Tethers.Cancel();
            var tool = UnityEngine.Object.FindObjectOfType<TetherController>();
            if (tool != null && tool.State == TetherController.TetherState.Placing) tool.EquipmentChanged();
        }

        // The game's own switch, which is on for as long as this player is away.
        static bool NoKeys() { return (Away && Together) || LynxGameUserOptions.DisableInputOnFocusLost; }

        // Wherever the game asks for that switch, it asks us. The switch itself can't be patched: its class reads the options as soon as it is used, and at our start the game has none yet. It stays broken
        // then, and the game never comes to its main menu. Another number of places means another version of the game.
        static IEnumerable<CodeInstruction> AskUs(IEnumerable<CodeInstruction> code)
        {
            var all = code.ToList(); var theirs = AccessTools.PropertyGetter(typeof(LynxGameUserOptions), "DisableInputOnFocusLost"); var found = all.Where(c => c.Calls(theirs)).ToArray();
            if (found.Length != 1) throw new InvalidOperationException("the game asks in " + found.Length + " places there whether the keys stay on, not in 1");
            found[0].opcode = OpCodes.Call; found[0].operand = AccessTools.Method(typeof(RunsOn), "NoKeys");
            return all;
        }

        // The game has just given out the keys and the mouse for a state, and doesn't ask whether its window is in front, or whether the F8 menu or a text box holds them.
        // The first call can't come back here: without the focus it goes another way.
        static void AfterKeys(LynxControls __instance)
        {
            try { if (Away && Together) __instance.RefreshApplicationFocusSettings(); else Controls.Keep(); }
            catch (Exception e) { Coop.Log.LogWarning("The keys may be on although another window is in front: " + e); }
        }

        // Every frame, also when playing alone.
        public static void Update()
        {
            var together = Together; var away = Away;
            if (Fits) Window(together, away);
            Runs(together);
            var dead = Dead();
            if (together && (dead || GameSession.CurrentGameState == GameSession.GameState.Paused)) Clock(dead);
        }

        // The game's death screen while it is up, or none. Also for whoever died in the pause menu: it comes as they close that.
        static GameOverMessageController[] Pages()
        {
            var state = GameSession.CurrentGameState; var up = state == GameSession.GameState.GameOver;
            if (!up) sDeadAt = -1; else if (sDeadAt < 0) sDeadAt = Time.realtimeSinceStartup;
            if (!sKnowsPages || Campaign.InHab || (!up && (state != GameSession.GameState.Paused || Injury.Living()))) { sPages = null; return sNoPages; }
            return sPages ??= Resources.FindObjectsOfTypeAll<GameOverMessageController>().Where(p => p.gameObject.scene.IsValid()).ToArray();   // looked for once for each death
        }

        // On the death screen, with another spare to come. Not on the last life, and not when a work order failed, as the ship is loaded anew from there.
        static bool Dead()
        {
            var pages = Pages();
            return GameSession.CurrentGameState == GameSession.GameState.GameOver && pages.Length > 0 && !Array.Exists(pages, p => Page.Last.Of(p) || Page.Failed.Of(p));
        }

        // Dead for good: the game has deleted this player's career, and only that screen's button is left, which leads to the main menu. No shift may end for them and no other ship may be loaded, as the game
        // would save the career again on the way home.
        public static bool LastLife => Array.Exists(Pages(), p => Page.Last.Of(p));

        // The death screen has only just come, so it can't be closed yet.
        public static bool DeathComing => Dead() && Time.realtimeSinceStartup - sDeadAt < PauseHeld.Settle;

        // Before the shift ends for a player who is still on the death screen: the next spare comes now, as with the screen's own button.
        public static void LeaveDeath(string because)
        {
            if (!Dead()) return;
            try
            {
                var page = sPages.OrderByDescending(p => p.isActiveAndEnabled).First();
                sPages = null;
                page.AcknowledgeGameOver();
                Spares++;
                Coop.Log.LogInfo("Closed the death screen, as " + because + ": now " + GameSession.CurrentGameState);
            }
            catch (Exception e) { Coop.Log.LogWarning("Couldn't close the death screen, as " + because + ": " + e); }
        }

        static void Window(bool together, bool away)
        {
            var menu = PauseMenuController.Instance; if (menu == null) return;
            var step = sHeld.Next(away, together, !Coop.WithOthers, Pausable, GameSession.CurrentGameState == GameSession.GameState.Paused && menu.IsShowing && Its.ByWindow.Of(menu));
            if (step == PauseStep.Leave) { PausePages.CloseMenu(menu); Left++; Coop.Log.LogInfo("Somebody is in the ship, so it goes on, though another window is in front: now " + GameSession.CurrentGameState); }
            else if (step == PauseStep.Enter) { Entered++; Coop.Log.LogInfo("Alone in the ship with another window in front, so the game pauses"); Its.Show.Invoke(menu, new object[] { false, false }); Its.ByWindow.Set(menu, true); }   // as the game does it
            if (sWasAway && !away && together && !sToldWindow) { sToldWindow = true; Coop.Tell("The game kept running for everyone while you were in another window."); }
            sWasAway = away;
            // Also when the ship came to be shared only now, as for somebody who loaded it behind another window.
            var no = away && together; if (no && !sNoKeys) LynxControls.Instance.RefreshApplicationFocusSettings();
            sNoKeys = no;
        }

        static void Runs(bool together)
        {
            var state = GameSession.CurrentGameState; var paused = state == GameSession.GameState.Paused;
            if (together && Time.timeScale < 0.01f && (paused || state == GameSession.GameState.Gameplay || state == GameSession.GameState.NIS))
            {
                Time.timeScale = 1;
                sKept = true;
            }
            else if (sKept && !together) { sKept = false; if (paused) Time.timeScale = 0; }   // alone again: a normal pause
            else if (sKept && !paused) sKept = false;
            InMenu(sKept && paused);
        }

        // The pause menu says it itself, with "SITE REMAINS ACTIVE" (Menu\MenuPlace.cs). Where that line doesn't stand, for whatever reason, a message says it, once.
        static void InMenu(bool open)
        {
            if (!open) { sMenuAt = -1; return; }
            if (sMenuAt < 0) sMenuAt = Time.realtimeSinceStartup;
            if (!PauseHeld.Says(Time.realtimeSinceStartup - sMenuAt, CoopScreens.SaysGoesOn, ToldMenu)) return;
            ToldMenu = true;
            Coop.Tell("The game keeps running for everyone while you're in the menu.");
        }

        // The game stops the shift's clock as it pauses. A guest's is set by the host's every second (Campaign.SetClock), so only the one that counts is started again.
        // When it runs out in the menu, the game would end the shift from there, and closing the menu afterwards would lead back into the pause: so the menu is closed first. The same goes for the death screen.
        static void Clock(bool dead)
        {
            if (Campaign.Following || !Campaign.Clock(out var holder, out var clock) || !clock.Enabled) return;
            if (dead && PauseHeld.Waits(Time.realtimeSinceStartup - sDeadAt, clock.TimerCountsUp, clock.CurrentTime, clock.MaxTime, Margin)) return;
            if (!clock.IsActive) { clock.StartTimer(); Unity.Entities.World.DefaultGameObjectInjectionWorld.EntityManager.SetComponentData(holder, clock); Clocks++; }
            if (clock.HasBeenTriggered || !PauseHeld.Ends(clock.TimerCountsUp, clock.CurrentTime, clock.MaxTime, Margin)) return;
            if (dead) LeaveDeath("the time is up"); else Game.LeavePause(Coop.Log, "the time is up");
        }
    }
}
