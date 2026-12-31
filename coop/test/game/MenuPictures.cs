// Test only: pictures of the game's own menus, to hold ours against them (docs/design/co-op-menu.md). They are only taken, and nothing here is judged:
// what goes wrong is said, and the run goes on. CoopPageTest.cs judges ours in between. For -Board, as that run has a career of its own.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using BBI.Unity.Game.UI.Config.Controllers;
using Doozy.Engine.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    static class MenuPictures
    {
        static readonly Private<FrontEndProfileUIController, DoozyEventSender> sToMain = new Private<FrontEndProfileUIController, DoozyEventSender>("m_GoToMainMenu");

        static void Try(Action<string> say, string what, Action step)
        {
            try { step(); }
            catch (Exception e) { say("PICTURES, not taken: " + what + ": " + (e.InnerException ?? e).Message); }
        }

        static IEnumerator Shot(string folder, string name)
        {
            yield return Steps.Seconds(2);   // the menus slide in
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "menus-" + name + ".png"));
            yield return null; yield return null;
        }

        static UIButton Button(string name) { return Resources.FindObjectsOfTypeAll<UIButton>().First(b => b.name == name && b.isActiveAndEnabled); }

        // On from the page with the careers, as the game itself does once a career is chosen, and by itself after a ship when one was. Here it goes on with whatever career is loaded, also none: no save is read.
        public static IEnumerator FromCareers(Action<string> say)
        {
            var menu = CrewTest.InScene<FrontEndProfileUIController>();
            Try(say, "the career's texts in the main menu", () => AccessTools.Method(typeof(FrontEndProfileUIController), "RefreshMainMenuText").Invoke(menu, null));
            Try(say, "the main menu", () => sToMain.Of(menu).SendEvent());
            yield return Steps.Seconds(2);
        }

        // At the main menu, with the test's career loaded.
        public static IEnumerator Front(Coop coop, string folder, Action<string> say)
        {
            yield return FromCareers(say);
            yield return Shot(folder, "main");
            yield return CoopPageTest.Main(coop, folder, say);   // these are judged
            yield return CoopClickTest.Front(coop, say);
            Try(say, "the options", () => Button("Button - OPTIONS").ExecuteClick(false));
            yield return Shot(folder, "main-options");
            yield return CoopPageTest.Beside(say);   // this is judged too
            yield return CloseOptions("the main menu", say);
            CoopPageTest.Again(say);
            Try(say, "the options once more", () => Button("Button - OPTIONS").ExecuteClick(false));
            yield return Steps.Seconds(1);
            Try(say, "the options' next page", NextTab);
            yield return Shot(folder, "main-sliders");
            yield return CloseOptions("the main menu, from the page with sliders", say);   // once the game has shown those, its options count as changed
            say("PICTURES of the main menu: menus-main, -main-options, -main-sliders");
        }

        static UnifiedOptionsScreen Options() { return Resources.FindObjectsOfTypeAll<UnifiedOptionsScreen>().FirstOrDefault(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled); }

        // As a player leaves them: the game's key for going back, and no if it asks whether to save. It asks when one of its pages counts as changed, and on
        // some accounts they do though nobody has touched a thing. Left open, they would still be there in the Hab, and none of its buttons could be pressed.
        static IEnumerator CloseOptions(string where, Action<string> say)
        {
            var asked = 0;
            for (var go = 0; go < 3 && Options() != null; go++)
            {
                Try(say, "closing the options", () => AccessTools.Method(typeof(UnifiedOptionsScreen), "TryGoBack").Invoke(Options(), null));
                yield return Steps.Seconds(1);
                var prompt = CrewTest.Prompt(); if (prompt == null) continue;
                asked++; Try(say, "no to saving the options", prompt.Decline); yield return Steps.Seconds(1);
            }
            yield return Steps.Seconds(0.5f); var open = Options() != null;
            say("THE GAME'S OPTIONS in " + where + ", closed " + !open + ", asked whether to save " + asked + " times. RESULT " + (open ? "FAIL" : "PASS"));
        }

        static void NextTab() { AccessTools.Method(typeof(UnifiedOptionsScreen), "NextOptionTab").Invoke(Resources.FindObjectsOfTypeAll<UnifiedOptionsScreen>().First(s => s.isActiveAndEnabled), null); }

        // In a shift: the pause menu, and its options.
        public static IEnumerator Pause(Coop coop, string folder, Action<string> say)
        {
            Try(say, "the pause menu", () => AccessTools.Method(typeof(PauseMenuController), "ShowPauseMenu").Invoke(PauseMenuController.Instance, new object[] { false, true }));
            yield return Shot(folder, "pause");
            yield return CoopPageTest.Pause(coop, folder, say);   // these are judged
            yield return CoopClickTest.Menu(coop, "pause menu", true, say);
            Try(say, "the pause menu's options", () =>
            {
                var click = AccessTools.Method(typeof(PauseMenuController), "OnButtonClick");
                click.Invoke(PauseMenuController.Instance, new[] { Enum.ToObject(click.GetParameters()[0].ParameterType, 4) });   // the game's own number for Options
            });
            yield return Shot(folder, "pause-options");
            yield return CoopPageTest.Options(coop, say);   // so are these
            yield return CloseOptions("the pause menu", say);
            yield return CoopPageTest.After(coop, say);
            Try(say, "closing the pause menu", () => PauseMenuController.Instance.HidePauseMenu());
            yield return Steps.Seconds(1);
            say("PICTURES of the pause menu: menus-pause, -pause-options. The game is in " + GameSession.CurrentGameState);
        }

        // In the Hab, as on Esc in the room. The last thing of a run, as it leaves the menu open.
        public static IEnumerator Hab(Coop coop, string folder, Action<string> say)
        {
            Try(say, "the Hab's pause menu", () =>
            {
                Main.EventSystem.Post(HabPauseEvent.GetEvent(true));
                AccessTools.Method(typeof(Hab3DController), "ToggleHabPaused").Invoke(CrewTest.InScene<Hab3DController>(), new object[] { true });
            });
            yield return Shot(folder, "hab");
            yield return CoopPageTest.Hab(coop, folder, say);   // this is judged
            yield return CoopClickTest.Menu(coop, "Hab's pause menu", false, say);
            say("PICTURES of the Hab's pause menu: menus-hab");
        }
    }
}
