// Test only (-Career -Evening): the story's scenes in the evening, ended with the key that skips dialog (src/Evening.cs), and the key in the comms box (src/SkipHint.cs).
//   -Role solo: one of each of the game's three kinds, one after the other in the same Hab. Then a way to bed that got lost.
//   -Role join: the one that has held up a guest, for one who is at home after the host's first shift. Whoever joins this career comes straight into the ship, so there
//     is no earlier moment in the Hab. The host's next shift begins a minute and a half later, and has to take them along.
// A career gets to these scenes only after some shifts, so the test does what the Hab does when one is due. All that comes after the key is the game's own: the bed, the career
// saved, the scene counted as seen, and the next morning.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class EveningTest
    {
        public static bool On;       // evening=1 in the plan (-Evening)
        public static int Scenes;    // so many were asked for
        const float AtOnce = 1.5f;   // seconds from the press to bed. By itself the game waits 3 s after the end of the shortest

        static readonly Private<Hab3DController, bool> sBegun = new Private<Hab3DController, bool>("mIsInAfterShiftHab"), sOver = new Private<Hab3DController, bool>("mHasFinsishedAfterShiftSequence");
        static readonly Private<Hab3DController, HabAfterShiftAsset> sScene = new Private<Hab3DController, HabAfterShiftAsset>("mCurrentAfterShiftData");   // as long as there is one, no screen opens
        static readonly Private<Hab3DController, float> sWaited = new Private<Hab3DController, float>("mWaitTimeForFade");
        static readonly Private<Hab3DController, List<string>> sSigns = new Private<Hab3DController, List<string>>("mSavedLocStrings");   // what the signs said before they showed the way to the terminal
        static readonly Private<Hab3DController, List<GameObject>> sStart = new Private<Hab3DController, List<GameObject>>("m_GlobalStartShiftObjects");

        static float Now => Time.realtimeSinceStartup;
        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static IEnumerator Until(float seconds, Func<bool> done) { for (var end = Now + seconds; Now < end && !done(); ) yield return null; }
        static DateTime Saved() { return File.GetLastWriteTimeUtc(SaveFile.MakePlayerProfileFilePath(CareerTest.Profile.ProfileName)); }
        internal static GameObject[] Terminal() { return Resources.FindObjectsOfTypeAll<Transform>().Where(t => t.name == "Comms Interact Button" && t.gameObject.scene.IsValid()).Select(t => t.gameObject).ToArray(); }
        internal static bool Morning(Hab3DController hab) { return !sBegun.Of(hab) && sScene.Of(hab) == null && sStart.Of(hab).Any(s => s != null && s.activeSelf); }
        static IEnumerator Shot(string folder, string name) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "evening-" + name + ".png")); yield return null; yield return null; }

        // The scenes that wait for the end of their line count by that end, and have nothing else.
        static int Seen(HabAfterShiftAsset scene)
        {
            var by = scene.SceneWatchedPAT != null ? scene.SceneWatchedPAT : scene.EndScenePAT; int times;
            return by != null && CareerTest.Profile.PlayerActionTrackerHistory.TryGetValue(by, out times) ? times : 0;
        }

        public static IEnumerator Alone(Coop coop, string folder, Action<string> say)
        {
            yield return CareerTest.Load(true, 0, say);   // as Continue on the main menu
            yield return CareerTest.Until(() => Campaign.InHab && !Game.Loading, 60, "the Hab");
            yield return Steps.Seconds(8);
            yield return One("AfterShift_CMP_04_01_LouHopes", "line", true, coop, folder, say);
            yield return One("AfterShift_CMP_13_01_CrewCommiserates", "timeline", false, coop, folder, say);
            yield return One("AfterShift_CMP_NonSeq_Rank_05_08", "event", false, coop, folder, say);
            yield return Lost(say);
        }

        // In CareerTest.Run, before the host's second shift.
        public static IEnumerator WithHost(Coop coop, string folder, Action<string> say)
        {
            yield return Steps.Seconds(4);
            yield return One("AfterShift_CMP_04_01_LouHopes", "guest", true, coop, folder, say);
        }

        // announced: the key has to start it as well, as when somebody has skipped "you have a message". Else the button at the terminal does.
        static IEnumerator One(string name, string shot, bool announced, Coop coop, string folder, Action<string> say)
        {
            Scenes++;
            yield return Until(40, () => !SkipTalk.Speaks());   // the Hab's own good morning
            yield return Steps.Seconds(1);
            var hab = CrewTest.InScene<Hab3DController>(); var scene = Resources.FindObjectsOfTypeAll<HabAfterShiftAsset>().FirstOrDefault(s => s.name == name);
            if (hab == null || scene == null) { say("EVENING " + name + ": the Hab " + (hab != null) + ", the scene " + (scene != null) + Passed(false)); yield break; }
            sOver.Set(hab, false); sWaited.Set(hab, 0); hab.GoToSleepBlock = false; sSigns.Of(hab).Clear();   // as in a Hab that has just been loaded
            hab.SetAfterShiftHabMode(scene); hab.EnableGlobalStartShiftButton(false);
            var terminal = Terminal(); foreach (var button in terminal) button.SetActive(true);
            yield return Steps.Seconds(1);
            var held = !Morning(hab) && Evening.Scene == null;
            if (announced)
            {
                SkipTalk.TestPress = true; var asked = Now;
                yield return Until(5, () => SkipTalk.Speaks());
                say("EVENING " + name + ": announced, nothing to start a shift with " + held + ". The key starts it: they speak after " + (Now - asked).ToString("F1") + " s, the terminal's button is away " + terminal.All(b => !b.activeSelf)
                    + Passed(held && Evening.Scene == scene && SkipTalk.Speaks() && terminal.Length > 0 && terminal.All(b => !b.activeSelf)));
            }
            else hab.TryStartAfterShiftSequence();

            var seen = Seen(scene); var saved = Saved(); var again = Evening.SentAgain;
            yield return Until(8, () => SkipTalk.Speaks());
            yield return Steps.Seconds(1);
            var spoke = SkipTalk.Speaks(); var hint = SkipHint.Showing; var running = Evening.Scene == scene;
            yield return Shot(folder, shot + "-key");
            coop.PanelOpen = true; yield return Steps.Seconds(0.3f); var shut = SkipHint.Showing;
            coop.PanelOpen = false; yield return Steps.Seconds(0.3f);
            say("EVENING " + name + ": while they speak the comms box shows the key " + hint + " time(s), with our menu open " + shut + ", closed again " + SkipHint.Showing + Passed(hint == 1 && shut == 0 && SkipHint.Showing == 1));

            SkipTalk.TestPress = true; var pressed = Now; var talked = false;
            yield return Until(10, () => Evening.Scene != scene);
            var bed = Now - pressed; var over = Evening.Scene != scene;
            yield return Steps.Seconds(0.2f);   // who speaks is looked at ten times a second
            var left = SkipHint.Showing;
            yield return Until(2, () => talked |= SkipTalk.Speaks());
            yield return Until(40, () => Morning(hab));
            var till = Now - pressed; var morning = Morning(hab);
            say("EVENING " + name + " (" + scene.SceneType + "): running " + running + ", spoken " + spoke + ". One press: in bed after " + (over ? bed.ToString("F2") + " s" : "never") + ", the key gone " + (left == 0) + ", somebody spoke on " + talked
                + ", counted as seen " + (Seen(scene) - seen) + " time(s)" + (Story.Away ? ", and none is right in the host's Hab" : "") + ", career saved " + (Saved() > saved) + ", sent to bed again " + (Evening.SentAgain - again) + " time(s), the next morning with START SHIFT " + (morning ? "after " + till.ToString("F1") + " s" : "never")
                + Passed(running && spoke && over && bed < AtOnce && left == 0 && !talked && Seen(scene) == seen + (Story.Away ? 0 : 1) && Saved() > saved && Evening.SentAgain == again && morning));
            yield return Steps.Seconds(2);
            yield return Shot(folder, shot + "-morning");
        }

        // As when the Hab's menus were somewhere else at that moment: the scene is over, and nobody goes to bed.
        static IEnumerator Lost(Action<string> say)
        {
            var hab = CrewTest.InScene<Hab3DController>(); var again = Evening.SentAgain; var began = Now;
            hab.EnableGlobalStartShiftButton(false); hab.GoToSleepBlock = true; sBegun.Set(hab, true);
            yield return Until(40, () => Morning(hab));
            say("EVENING the way to bed got lost: sent again " + (Evening.SentAgain - again) + " time(s), the next morning " + (Morning(hab) ? "after " + (Now - began).ToString("F1") + " s" : "never") + Passed(Evening.SentAgain == again + 1 && Morning(hab)));
        }
    }
}
