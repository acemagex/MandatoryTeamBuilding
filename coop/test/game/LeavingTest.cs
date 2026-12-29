// Test only (-Career -Leaving): the way out of a shift while others are in the session (src/Menu/SiteLead.cs), at the game's own door in the bay and with the game's own keys.
//   -Role host: the door asks for the whole crew. Yes is held for a moment, with the key and with the mouse, which does nothing, and No goes back to work. ABANDON SHIFT asks too, with the key for Yes still
//     down from the menu, which mustn't count. At the end Yes is held to its end, and the shift is over, for the others too.
//   -Role join: the door is grey, says why, and a press there only makes a sound. ABANDON SHIFT asks what it always asks. When the host is gone the door is as it was.
// The player is held in front of the door with their eyes on it, as the game's prompt only comes for what they look at.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using Doozy.Engine.UI;
using HarmonyLib;
using UnityEngine;
using Act = BBI.Unity.Game.GameplayActions.GameplayActionSet;
using State = BBI.Unity.Game.GameSession.GameState;

namespace ShipCoop
{
    static class LeavingTest
    {
        public static bool On;   // leaving=1 in the plan

        static readonly Private<InteractionUIController, LocalizedTextMeshProUGUI> sWhat = new Private<InteractionUIController, LocalizedTextMeshProUGUI>("m_ActionLabel");
        static readonly Private<InteractionUIController, LocalizedTextMeshProUGUI> sName = new Private<InteractionUIController, LocalizedTextMeshProUGUI>("m_NameLabel");
        static readonly Private<InteractionUIController, LocalizedTextMeshProUGUI> sAbout = new Private<InteractionUIController, LocalizedTextMeshProUGUI>("m_DescriptionLabel");
        static readonly Private<PauseMenuController, GameObject> sAbandon = new Private<PauseMenuController, GameObject>("m_AbandonShiftButton");
        static readonly Private<LynxPopup, IPopupData> sAsks = new Private<LynxPopup, IPopupData>("mData");
        static readonly Private<PromptPopupData, bool> sHolds = new Private<PromptPopupData, bool>("m_UsePressAndHoldConfirmation");

        static Coop sCoop; static string sFolder; static Action<string> sSay;

        static State Now => GameSession.CurrentGameState;
        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static string Line(string text) { return (text ?? "nothing").Replace("\n", " / "); }
        static IEnumerator Until(float seconds, Func<bool> done) { for (var end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end && !done(); ) yield return null; }
        static IEnumerator Shot(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "leaving-" + name + ".png")); yield return null; yield return null; }
        static bool Over { get { var told = Campaign.Told(); return told != null && told.State == ShiftState.Ended; } }   // the shift, for everybody: as a host tells the others, or as a guest was told

        // The game's questions that are up, ours too.
        static PromptPopup[] Up() { return Resources.FindObjectsOfTypeAll<PromptPopup>().Where(p => p.IsSpawned && p.isActiveAndEnabled && sAsks.Of(p) != null).ToArray(); }
        static string Titles() { var up = Up(); return up.Length == 0 ? "none" : string.Join(", ", up.Select(p => sAsks.Of(p).Title).ToArray()); }

        static IEnumerator Tap(LynxControls.ActionSetAndId key) { BeamTest.Press(key); yield return Steps.Seconds(0.1f); BeamTest.Release(); yield return null; yield return null; }

        // Stands before the door and looks at it, until the game's prompt is about it and has come to rest.
        static IEnumerator ToTheDoor()
        {
            var door = SiteLead.Door;
            if (door == null) yield break;
            // A career that a test makes still has the game's first tasks open, and until they are done the game says HAB ACCESS RESTRICTED here and asks nothing. This is what it sends when they are.
            Main.EventSystem.Post(ChangeHabEntryStatusEvent.UnBlock());
            var at = door.GetComponentInChildren<Collider>(); var stand = door.transform.parent.Find("Interact Position");
            var middle = at == null ? door.transform.position : at.bounds.center; var from = stand == null ? middle + door.transform.forward * 1.3f : stand.position;
            var body = BeamTest.Body(); var shown = -1f;
            for (var end = Time.realtimeSinceStartup + 8; Time.realtimeSinceStartup < end && (shown < 0 || Time.realtimeSinceStartup - shown < 1); )
            {
                BeamTest.Aim(body, from, middle);
                if (!SiteLead.Shown) shown = -1; else if (shown < 0) shown = Time.realtimeSinceStartup;
                yield return null;
            }
        }

        static void Door(string who, bool grey)
        {
            var door = SiteLead.Door; var hud = CrewTest.InScene<InteractionUIController>();
            if (door == null || hud == null) { sSay("THE DOOR " + who + ": door " + (door != null) + ", the game's prompt " + (hud != null) + Passed(false)); return; }
            var about = sAbout.Of(hud).TMProText; var says = about.text;
            sSay("THE DOOR " + who + ": looked at " + SiteLead.Shown + ", it says " + sWhat.Of(hud).TMProText.text + ", " + sName.Of(hud).TMProText.text + ", \"" + says + "\", can be seen " + about.isActiveAndEnabled + ", can be used " + door.IsInteractable
                + Passed(SiteLead.Shown && door.IsInteractable != grey && SiteLead.Grey == grey && (says == CoopWords.LeadOnly) == grey && (!grey || about.isActiveAndEnabled)));
        }

        static void Asks(string where, CoopQuestion right, PromptPopup box)
        {
            if (box == null) { sSay("ASKED " + where + ": nothing of ours; up are " + Titles() + ", state " + Now + Passed(false)); return; }
            var data = (PromptPopupData)sAsks.Of(box); var texts = box.GetComponentsInChildren<TMPro.TextMeshProUGUI>().Where(t => t.isActiveAndEnabled && t.text.Trim() != "").ToArray();
            var cut = texts.Where(t => t.isTextTruncated || t.isTextOverflowing).Select(t => t.text).ToArray();
            sSay("ASKED " + where + ": " + string.Join(" | ", texts.Select(t => Line(t.text)).ToArray()) + ". Yes is held " + sHolds.Of(data) + ", filled " + SiteLead.Filled(box).ToString("F2") + ", cut off " + (cut.Length == 0 ? "nothing" : string.Join(", ", cut))
                + ", questions up " + Up().Length + ", over for everybody " + Over
                + Passed(data.Title == right.Title && data.Message == right.Text && new[] { right.Title, right.Text, right.Yes, right.No }.All(w => texts.Any(t => t.text == w)) && sHolds.Of(data) && SiteLead.Filled(box) == 0 && cut.Length == 0 && Up().Length == 1 && !Over));
        }

        static IEnumerator No(string where, State then)
        {
            yield return Tap(NISActions.NISActionSet.Decline);
            yield return Until(3, () => Up().Length == 0 && Now == then);
            sSay("NO " + where + ": questions up " + Titles() + ", the game is in " + Now + ", over for everybody " + Over + Passed(Up().Length == 0 && Now == then && !Over));
        }

        // The game's own click on it.
        static IEnumerator Abandon(bool keyDown)
        {
            AccessTools.Method(typeof(PauseMenuController), "ShowPauseMenu").Invoke(PauseMenuController.Instance, new object[] { false, true });
            yield return Steps.Seconds(1.5f);
            if (keyDown) BeamTest.Press(PausedActions.PausedActionSet.Confirm);
            sAbandon.Of(PauseMenuController.Instance).GetComponent<UIButton>().ExecuteClick(false);
            yield return Until(3, () => Up().Length > 0);
        }

        public static IEnumerator Run(Coop coop, bool host, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say;
            BeamTest.Ready();
            yield return Until(20, () => coop.Features.IsOn(FeatureId.SiteLead) && SiteLead.Door != null);
            say("LEAVING: the part is on " + coop.Features.IsOn(FeatureId.SiteLead) + ", others " + string.Join(", ", coop.CoopNow().Others) + Passed(coop.Features.IsOn(FeatureId.SiteLead) && SiteLead.Door != null));
            if (host) yield return Host(); else yield return Guest();
        }

        static IEnumerator Host()
        {
            var others = sCoop.CoopNow().Others; var end = CoopWords.EndShift(others);
            yield return ToTheDoor();
            Door("for the host", false);
            yield return Shot("host-door");

            yield return Tap(Act.Interact);
            yield return Until(3, () => SiteLead.Asking != null);
            yield return Steps.Seconds(1);
            var box = SiteLead.Asking;
            Asks("at the door", end, box);
            yield return Shot("end-question");
            if (box != null)
            {
                BeamTest.Press(NISActions.NISActionSet.Confirm);
                yield return Steps.Seconds(0.5f);
                var filled = SiteLead.Filled(box);
                yield return Shot("end-held");
                BeamTest.Release();
                yield return Steps.Seconds(0.5f);
                sSay("HELD for half a second: filled " + filled.ToString("F2") + ", then " + SiteLead.Filled(box).ToString("F2") + ", still asked " + (SiteLead.Asking != null) + ", over for everybody " + Over
                    + Passed(filled > 0.2f && filled < 1 && SiteLead.Filled(box) == 0 && SiteLead.Asking != null && !Over));

                // As with the mouse: what the game's button does when it goes down on it and up again.
                var yes = box.GetComponentsInChildren<UIButton>().FirstOrDefault(b => b.name == "Button - Yes"); filled = 0;
                if (yes != null)
                {
                    yes.ExecutePointerDown(false); yield return Steps.Seconds(0.5f);
                    filled = SiteLead.Filled(box);
                    yes.ExecutePointerUp(false); yield return Steps.Seconds(0.5f);
                }
                sSay("HELD with the mouse for half a second: button there " + (yes != null) + ", filled " + filled.ToString("F2") + ", then " + SiteLead.Filled(box).ToString("F2") + ", still asked " + (SiteLead.Asking != null) + ", over for everybody " + Over
                    + Passed(filled > 0.1f && filled < 1 && SiteLead.Filled(box) == 0 && SiteLead.Asking != null && !Over));
            }
            yield return No("at the door", State.Gameplay);

            // As with a gamepad, where one button chooses ABANDON SHIFT and is held for Yes.
            yield return Abandon(true);
            yield return Steps.Seconds(2);
            box = SiteLead.Asking;
            Asks("before leaving, with the key held on from the menu for 2 s", CoopWords.LeaveSite(others.Length), box);
            yield return Shot("site-question");
            BeamTest.Release();
            yield return Steps.Seconds(0.5f);
            yield return No("before leaving", State.Paused);
            PauseMenuController.Instance.HidePauseMenu();
            yield return Until(3, () => Now == State.Gameplay);

            yield return ToTheDoor();
            yield return Tap(Act.Interact);
            yield return Until(3, () => SiteLead.Asking != null);
            yield return Steps.Seconds(1);
            BeamTest.Press(NISActions.NISActionSet.Confirm);
            yield return Until(4, () => Now == State.GameComplete);
            BeamTest.Release();
            yield return Until(3, () => Over);
            sSay("HELD to its end: the game is in " + Now + ", over for everybody " + Over + Passed(Now == State.GameComplete && Over));
            yield return Steps.Seconds(3);   // the stand-in hears it
        }

        static IEnumerator Guest()
        {
            yield return Until(5, () => SiteLead.Grey);
            yield return ToTheDoor();
            Door("for a guest", true);
            yield return Shot("guest-door");
            var heard = SiteLead.Refused;
            yield return Tap(Act.Interact);
            yield return Steps.Seconds(1);
            sSay("PRESSED at the grey door: heard that it is blocked " + (SiteLead.Refused - heard) + " times, questions up " + Titles() + ", the game is in " + Now + Passed(SiteLead.Refused == heard + 1 && Up().Length == 0 && Now == State.Gameplay));

            yield return Abandon(false);
            yield return Steps.Seconds(1);
            var up = Up();
            sSay("ABANDON SHIFT for a guest: questions up " + Titles() + ", ours " + (SiteLead.Asking != null) + Passed(up.Length == 1 && SiteLead.Asking == null && !sHolds.Of((PromptPopupData)sAsks.Of(up[0]))));
            yield return Shot("guest-abandon");
            yield return No("for a guest", State.Paused);
            PauseMenuController.Instance.HidePauseMenu();
            yield return Until(3, () => Now == State.Gameplay);

            // From here on the shift is their own.
            sCoop.Disconnect();
            yield return Until(5, () => !sCoop.Features.IsOn(FeatureId.SiteLead));
            yield return ToTheDoor();
            Door("without the host", false);
            yield return Shot("alone-door");
            yield return Tap(Act.Interact);
            yield return Until(3, () => Up().Length > 0);
            yield return Steps.Seconds(1);
            sSay("PRESSED without the host: questions up " + Titles() + ", ours " + (SiteLead.Asking != null) + Passed(Up().Length == 1 && SiteLead.Asking == null));
            yield return No("without the host", State.Gameplay);
        }
    }
}
