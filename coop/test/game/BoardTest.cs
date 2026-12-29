// Test only: the green line as a player uses it (src/CrewLine.cs). Its key is held down, and the game counts how long, fills the ring and then does all that its button
// does. From the room that is more than the way to the job board: the button also puts away the view that the player stood in, with its signs.
// Hold: for every test that goes from the room to the board (CrewTest.ToTheBoard).
//   -Board with -Career, as host: only that way, after a short shift. The key is held on for longer than needed, and that must do nothing on the board. Pressed there anew, it
//   starts the countdown and stops it. The stand-in never gets ready, so the host starts early: 10 s, and the only start that needs the line. With everybody ready the shift
//   starts by itself. At the end the line goes off and on again, and must come back to its place.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using Doozy.Engine.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ShipCoop
{
    static class BoardTest
    {
        public static bool On;   // board=1 in the plan (-Board)

        const string Theirs = "PRF_Button_Hold_HAB_GlobalStartShift", Ours = "Ship Co-op start line";
        static readonly Private<PressAndHoldButton, UIButton> sButton = new Private<PressAndHoldButton, UIButton>("m_Button");
        static readonly Private<PressAndHoldButton, FrontEndActions.FrontEndActionSet> sKey = new Private<PressAndHoldButton, FrontEndActions.FrontEndActionSet>("m_ButtonOption");
        static GameObject sRoom;   // the view in which the game's line was held last
        static float sHeldOn;      // for so many seconds more, after the ring was full

        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static bool Going { get { return !Campaign.InHab || Game.Loading || CareerTest.Working; } }
        static double Left { get { return HabCrew.Now == null ? -1 : HabCrew.Now.Left; } }
        static string Now { get { return "the line says " + CrewScreens.Line.Says + ", left " + Left.ToString("F1") + (HabCrew.Now != null && HabCrew.Now.Auto ? " by itself" : "") + ", still in the Hab " + !Going; } }
        static IEnumerator Shot(string folder, string name) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "board-" + name + ".png")); yield return null; yield return null; }

        // The lines that are there to be held. There should be one: the game's, or our copy where the game has none.
        static PressAndHoldButton[] Lines() { return Resources.FindObjectsOfTypeAll<PressAndHoldButton>().Where(l => l.gameObject.scene.IsValid() && l.isActiveAndEnabled && (l.name == Theirs || l.name == Ours)).ToArray(); }

        // Whether the view that the player left with the line is away.
        public static bool RoomGone { get { return sRoom != null && !sRoom.activeInHierarchy; } }

        // Holds the key of the line that is there until the ring is full and a little longer, as a player does, and lets go. half: for a picture while the ring fills.
        public static IEnumerator Hold(Action<string> say, string folder = null, string half = null)
        {
            var lines = Lines();
            if (lines.Length != 1) say("Lines to hold: " + lines.Length + (lines.Length == 0 ? Passed(false) : ", the first is held"));
            if (lines.Length == 0) yield break;
            var line = lines[0]; var button = sButton.Of(line); var needs = button.LongClickRegisterInterval;
            if (line.name == Theirs) sRoom = line.transform.parent.gameObject;
            if (!button.Interactable) say("The line in " + line.transform.parent.name + " takes no key now: the story has switched it off" + Passed(false));
            BeamTest.Ready();
            BeamTest.Press(sKey.Of(line));
            yield return Steps.Seconds(needs / 2);
            if (half != null) yield return Shot(folder, half);
            yield return Steps.Seconds(needs / 2 + 0.3f + sHeldOn);
            BeamTest.Release();
            yield return null; yield return null; yield return null;
        }

        // Whose line stands on the board, where on the screen, and whether anything keeps it from being seen.
        static void Look(Action<string> say)
        {
            var lines = Lines(); var line = lines.FirstOrDefault();
            if (line == null) { say("NO LINE on the job board, though it says " + CrewScreens.Line.Says + Passed(false)); return; }
            var box = (RectTransform)line.transform; var canvas = line.GetComponentInParent<Canvas>(); var root = canvas.rootCanvas; var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            var corners = new Vector3[4]; box.GetWorldCorners(corners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]), high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            var inside = low.x >= 0 && low.y >= 0 && high.x <= Screen.width && high.y <= Screen.height && high.x - low.x > 50 && high.y - low.y > 10;
            var clear = 1f; foreach (var group in line.GetComponentsInParent<CanvasGroup>()) clear *= group.alpha;
            var texts = line.GetComponentsInChildren<TextMeshProUGUI>().Where(t => t.isActiveAndEnabled && t.text.Trim() != "").ToArray();
            say("The line on the job board: " + lines.Length + ", " + (line.name == Ours ? "our copy" : "the game's in " + line.transform.parent.name) + ", at " + box.anchoredPosition.y.ToString("F0") + " and " + box.localScale.x.ToString("F2") + " of its size, on the screen from "
                + low.ToString("F0") + " to " + high.ToString("F0") + " of " + Screen.width + "x" + Screen.height + ", seen " + clear.ToString("F2") + ", takes its key " + sButton.Of(line).Interactable + ", letters drawn: "
                + string.Join(", ", texts.Select(t => t.text.Trim() + " " + CrewTest.Drawn(t)).ToArray()) + "; " + Now
                + Passed(lines.Length == 1 && line.name == Ours && Mathf.Abs(box.anchoredPosition.y + 15) < 1 && inside && canvas.isActiveAndEnabled && clear > 0.99f && sButton.Of(line).Interactable && texts.Length >= 2 && texts.All(t => CrewTest.Drawn(t) > 0)
                    && CrewScreens.Line.Says.StartsWith(" [Start] START SHIFT, ") && CrewScreens.Line.Says.EndsWith(" READY")));
            // Not judged: nobody knows yet what the game itself leaves there.
            var others = canvas.GetComponentsInChildren<TextMeshProUGUI>().Where(t => t.isActiveAndEnabled && t.text.Trim() != "" && !t.transform.IsChildOf(line.transform)).Select(t => t.text.Trim()).ToArray();
            say("Other texts beside the line, in the view of the room: " + (others.Length == 0 ? "none" : string.Join(", ", others)));
        }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            // A shift first, as the story switches the line off in a new career's first stay in the Hab.
            yield return CareerTest.Salvage(coop, 2, say);
            yield return Steps.Seconds(3);
            yield return MenuPictures.Pause(coop, folder, say);
            Main.EventSystem.Post(LevelCompleteEvent.GetEvent());
            yield return CareerTest.Until(() => GameSession.CurrentGameState == GameSession.GameState.GameComplete, 30, "the end of the shift");
            yield return Steps.Seconds(8);
            AccessTools.Method(typeof(PostMissionScreen), "ContinueAndClosePostMission").Invoke(CrewTest.InScene<PostMissionScreen>(), null);
            yield return CareerTest.Until(() => { if (!Game.Loading) Game.PressAnyKey(); return Campaign.InHab && !Game.Loading; }, 120, "going home");
            yield return CareerTest.Until(() => HabCrew.Shown, 30, "the crew display");
            yield return Steps.Seconds(5);

            var began = HabCrew.Started; var heard = HabCrew.Counted;
            sHeldOn = 6;   // the board comes after about 2 s, and there 1 s would be enough
            yield return CrewTest.ToTheBoard(folder, say);
            sHeldOn = 0;
            say("The view of the room is away " + RoomGone + Passed(RoomGone));
            say("HELD ON from the room for 6 s more: " + Now + ", countdowns heard " + (HabCrew.Counted - heard) + Passed(!Going && Left < 0 && HabCrew.Counted == heard && HabCrew.Started == began));
            Look(say);
            yield return Shot(folder, "line");

            heard = HabCrew.Counted;
            yield return Hold(say, folder, "holding");
            yield return Steps.Seconds(0.5f);
            say("HELD on the job board, with the other player not ready: " + Now + ", countdowns heard " + (HabCrew.Counted - heard)
                + Passed(!Going && Left > 5 && Left <= ReadyUp.Seconds && !HabCrew.Now.Auto && CrewScreens.Line.Says.StartsWith("SHIFT STARTS IN ") && CrewScreens.Line.Says.EndsWith(" [Stop] STOP")));
            yield return Shot(folder, "counting");

            yield return Hold(say);
            yield return Steps.Seconds(0.5f);
            say("HELD once more: " + Now + Passed(!Going && Left < 0 && CrewScreens.Line.Says.StartsWith(" [Start] START SHIFT, ")));
            yield return Shot(folder, "stopped");
            yield return Steps.Seconds((float)ReadyUp.Seconds + 2);
            say("Longer than the countdown was: " + Now + ", black " + CrewTest.Black() + ", shifts started by it " + (HabCrew.Started - began) + Passed(!Going && Left < 0 && HabCrew.Started == began && !CrewTest.Black()));

            // As if our copy had first come on in the room, during a countdown: the game's button puts itself back there whenever it goes off.
            var line = Lines().FirstOrDefault(l => l.name == Ours);
            if (line == null) { say("NO COPY of ours to put off and on again" + Passed(false)); yield break; }
            var button = sButton.Of(line);
            button.StartPosition = new Vector3(0, -32, 0); button.StartScale = Vector3.one;
            line.gameObject.SetActive(false);
            var back = ((RectTransform)line.transform).anchoredPosition.y;
            yield return Steps.Seconds(1);
            say("Put the line off and on again. The game put it back to " + back.ToString("F0") + Passed(Mathf.Abs(back + 32) < 1));
            Look(say);
            yield return Shot(folder, "again");
            yield return MenuPictures.Hab(coop, folder, say);
        }
    }
}
