// Test only: ready-up in the Hab before the second shift (HabCrew.cs), on the game's own screens (CrewScreens.cs), with pictures. The stand-in player gets ready 5 s after the host
// comes home and votes for a ship, takes it back in the first countdown that began by itself, and is ready again 5 s later.
using System;
using System.Collections;
using System.Linq;
using BBI.Unity.Game;
using Doozy.Engine.UI;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    static class CrewTest
    {
        public static bool On;   // crew=1 in the plan (-Crew)
        const int Pictures = 20, More = 40, Mornings = 60;   // CareerTest and SlowTest have the numbers between them, and each morning has one of its own

        static void Say(Action<string> say, string what, bool ok) { say(what + ". RESULT " + (ok ? "PASS" : "FAIL")); }
        static bool Going { get { return !Campaign.InHab || Game.Loading || CareerTest.Working; } }
        static double Left { get { return HabCrew.Now == null ? -1 : HabCrew.Now.Left; } }
        static bool Soon { get { return Left > 0 && Left <= ReadyUp.Soon; } }
        // Until one more than these was heard: looked at right away, as 3 s don't leave room for waiting.
        static IEnumerator Counting(int heard) { return CareerTest.Until(() => (Left >= 0 && HabCrew.Counted > heard) || Going, 10, "the countdown"); }

        internal static T InScene<T>() where T : Component { return Resources.FindObjectsOfTypeAll<T>().FirstOrDefault(c => c.gameObject.scene.IsValid()); }

        // As a player does it: the job board's button, then the prompt's. -ChooseOld with -Crew: without the protection from the black Hab.
        internal static IEnumerator Press(string button, Action<string> say)
        {
            var bay = ModuleService.Instance.CurrentShipPreview;
            var free = button == "ClaimNewShipButtonClicked" && (bay == null || bay.bIsTutorialShip);
            Push(button);
            yield return Confirm(button, say, free);
        }

        // Only the button, for one that asks nothing.
        internal static void Push(string button) { AccessTools.Method(typeof(JobBoardScreenController), button).Invoke(InScene<JobBoardScreenController>(), null); }

        // The question that is open, whoever asks it. The game uses its boxes again, and one that it puts away while its screen is off stays switched on. So being on says nothing.
        internal static PromptPopup Prompt() { return Resources.FindObjectsOfTypeAll<PromptPopup>().FirstOrDefault(p => p.gameObject.scene.IsValid() && p.IsSpawned); }
        static string Question() { var prompt = Prompt(); return prompt == null ? "nothing" : prompt.name; }   // the game names the box after what it asks

        // free: the bay has no ship that a new one would push out. Then the game takes the new one without a question, unless it is one of a lower hazard.
        internal static IEnumerator Confirm(string after, Action<string> say, bool free = false)
        {
            yield return Steps.Seconds(1.5f);
            var prompt = Prompt();
            if (prompt == null) { say(free ? "No question after " + after + ": the bay was empty, so the game takes the ship at once" : "No prompt after " + after + ". RESULT FAIL"); yield break; }
            prompt.Confirm();
        }

        // ---- To the job board as a player goes: wake up, the costs, the terminal's screen, its Start Shift button. Only there do the Hab's
        // screens listen; in the room the game has them switched off.

        // Looked up when a test first asks for the screens: their library may not be loaded yet when the mod starts.
        static class HabScreen
        {
            public static readonly Type View = AccessTools.TypeByName("Doozy.Engine.UI.UIView");
            public static readonly Private<string> Name = new Private<string>(View, "ViewName");
            public static readonly System.Reflection.PropertyInfo Visible = AccessTools.Property(View, "IsVisible"), Showing = AccessTools.Property(View, "IsShowing");
        }

        internal static string[] Views()
        {
            return Resources.FindObjectsOfTypeAll(HabScreen.View).Cast<Component>().Where(v => v.gameObject.scene.IsValid() && v.gameObject.activeInHierarchy && ((bool)HabScreen.Visible.GetValue(v, null) || (bool)HabScreen.Showing.GetValue(v, null)))
                .Select(v => HabScreen.Name.Of(v)).Distinct().OrderBy(n => n).ToArray();
        }

        static bool Shows(string view) { return Array.IndexOf(Views(), view) >= 0; }

        static void Send(string what) { AccessTools.Method(AccessTools.TypeByName("Doozy.Engine.GameEventMessage"), "SendEvent", new[] { typeof(string) }).Invoke(null, new object[] { what }); }

        static void Go(string place, string to) { Go(place, w => w.GoTo != null && w.GoTo.GameEvent == to); }

        static void Go(string place, Func<NavigationOption, bool> to)
        {
            var spot = Resources.FindObjectsOfTypeAll<Hab3DLocationNavigation>().First(l => l.gameObject.scene.IsValid() && l.name == place);
            var ways = (System.Collections.Generic.List<NavigationOption>)AccessTools.Field(typeof(Hab3DLocationNavigation), "m_NavigationOptions").GetValue(spot);
            var way = ways.First(to);
            if (spot.gameObject.activeInHierarchy) AccessTools.Method(typeof(Hab3DLocationNavigation), "Navigate").Invoke(spot, new object[] { way });
            else InScene<Hab3DController>().BlendToCamera(way, true);   // from elsewhere in the room, without the stops on the way
        }

        // A button of the Hab's screens that is in sight.
        static UIButton HabKey(string category, string name) { return Resources.FindObjectsOfTypeAll<UIButton>().FirstOrDefault(b => b.gameObject.scene.IsValid() && b.isActiveAndEnabled && b.ButtonCategory == category && b.ButtonName == name); }

        // From the room to one of the terminal's screens, as a player goes: to the terminal, and there the button of its menu.
        internal static IEnumerator ToTheTerminal(string button, string screen, Action<string> say)
        {
            // Whoever walks there leaves each place behind them, and it puts its signs away. This jump doesn't, and they lay over every screen that came after.
            var here = Resources.FindObjectsOfTypeAll<Hab3DLocationNavigation>().Where(l => l.gameObject.scene.IsValid() && l.gameObject.activeInHierarchy && l.name != "Comms_UI").ToArray();
            Go("Comms_UI", "GoToEquipmentScreen");
            foreach (var place in here) place.gameObject.SetActive(false);
            for (var end = Time.realtimeSinceStartup + 20; Time.realtimeSinceStartup < end && HabKey("Hab Menu", button) == null; ) yield return null;
            yield return Steps.Seconds(2);
            var menu = Views(); var key = HabKey("Hab Menu", button); var takes = key != null && key.Interactable;
            if (key != null) key.ExecuteClick(false);
            for (var end = Time.realtimeSinceStartup + 10; Time.realtimeSinceStartup < end && !Shows(screen); ) yield return null;
            Say(say, "AT THE TERMINAL, screens: " + string.Join(", ", menu) + "; its button " + button + " is there " + (key != null) + " and takes a press " + takes + ", then: " + string.Join(", ", Views()), Shows(screen));
        }

        // And back into the room, to the bed, where the game's line for START SHIFT is.
        internal static IEnumerator BackToTheBed(Action<string> say)
        {
            // The key itself: nearly every button in the Hab is called Back, the arrows of the room too.
            Func<bool> there = () => Shows("Space Truck") || Shows("CommsTerminal Menu");
            var presses = 0; var refused = 0;
            for (var tries = 0; tries < 8 && there(); tries++)
            {
                if (BackButtonService.Instance.Enabled) { BackButtonService.Instance.GoBack(); presses++; } else refused++;
                yield return Steps.Seconds(4);
            }
            var room = Views(); var left = !there();
            Go("Comms_UI", w => { var camera = (UnityEngine.Object)AccessTools.Field(typeof(NavigationOption), "m_CameraToGoTo").GetValue(w); return camera != null && camera.name == "Bed_Virtual_Camera"; });
            yield return Steps.Seconds(6);
            Say(say, "BACK FROM THE TERMINAL after " + presses + " presses, " + refused + " times the key was off, screens: " + string.Join(", ", room) + ", and at the bed: " + string.Join(", ", Views()) + ". " + Held.Line(), left);
        }

        // The message that greets the player in a box of its own, and waits for its button.
        static HabCustomGreetingController Greeting() { return Resources.FindObjectsOfTypeAll<HabCustomGreetingController>().FirstOrDefault(p => p.gameObject.scene.IsValid() && p.gameObject.activeInHierarchy); }

        // Its name, for the log: in the list of screens a message that stays looks the same as the next one.
        static string MessageOf(HabCustomGreetingController mail)
        {
            var asset = (NarrativeMessageAsset)AccessTools.Field(typeof(HabCustomGreetingController), "mNarrativeAsset").GetValue(mail);
            return asset == null ? "without a name" : asset.name;
        }

        // What keeps the room from answering. While the game moves the camera it takes every key and every button away, and gives them back when the camera has arrived.
        static class Held
        {
            static readonly System.Reflection.FieldInfo sLevel = AccessTools.Field(AccessTools.TypeByName("Doozy.Engine.UI.UIButton"), "s_uiInteractionsDisableLevel");
            static readonly Type sBrain = AccessTools.TypeByName("Cinemachine.CinemachineBrain");
            static readonly Private<bool> sReal = new Private<bool>(sBrain, "m_IgnoreTimeScale");
            static readonly System.Reflection.PropertyInfo sMoves = AccessTools.Property(sBrain, "IsBlending");
            static readonly Private<int> sBlocks = new Private<int>(typeof(ActionBlockerService), "BlockAllInputsCounter");
            static readonly Private<System.Collections.Generic.HashSet<LynxControls.ActionSetAndId>> sKeys = new Private<System.Collections.Generic.HashSet<LynxControls.ActionSetAndId>>(typeof(ActionBlockerService), "mSavedBlockedBindings");
            static readonly Private<object> sTo = new Private<object>(typeof(Hab3DController), "mGoTo"), sFrom = new Private<object>(typeof(Hab3DController), "mFromCamera");
            static readonly Private<bool> sPaused = new Private<bool>(typeof(Hab3DController), "mIsHabPaused");

            public static bool Buttons { get { return (int)sLevel.GetValue(null) > 0; } }

            // Whether this one takes a press. A talk can hold it, and then it is grey until the talk is over.
            public static bool Answers(UIButton button) { return button.gameObject.activeInHierarchy && button.Button.IsInteractable() && !Buttons; }

            // Single keys, which the count of all keys leaves out: 10 of FrontEnd confirms.
            static string Keys() { var keys = sKeys.Of(ActionBlockerService.Instance).Select(k => k.PlayerActionSetType + " " + k.ActionId).ToArray(); return keys.Length == 0 ? "none" : string.Join(" and ", keys); }

            public static void GiveBack() { ActionBlockerService.Instance.UnBlockAnyAndAllActions(true); sLevel.SetValue(null, 0); }

            public static string Line()
            {
                var hab = InScene<Hab3DController>(); if (hab == null) return "no room";
                var camera = (Behaviour)AccessTools.Property(typeof(Hab3DController), "CinemachineBrain").GetValue(hab, null);
                return "Keys taken away " + sBlocks.Of(ActionBlockerService.Instance) + " times, single ones " + Keys() + ", buttons " + sLevel.GetValue(null) + ", camera on " + camera.isActiveAndEnabled + ", under way " + sMoves.GetValue(camera, null) +
                    ", from somewhere " + (sFrom.Of(hab) != null) + ", to somewhere " + (sTo.Of(hab) != null) + ", in real time " + sReal.Of(camera) + ", the game's time " + Time.timeScale +
                    ", room paused " + sPaused.Of(hab) + ", state " + GameSession.CurrentGameState + ", in front " + Application.isFocused;
            }
        }

        static int sMornings;

        // Only out of bed and into the room. There the talks of the morning begin.
        internal static IEnumerator GetUp(string folder, Action<string> say)
        {
            var morning = ++sMornings;
            say("Morning " + morning + ", still in bed. " + Held.Line());
            Go("Entry_UI", "GoToGreetingScreen");
            yield return Steps.Seconds(6);
            say("Woke up. Screens: " + string.Join(", ", Views()) + ". Costs due " + PlayerProfileService.Instance.Profile.HasPendingShiftExpenses + ". " + Held.Line());
            CareerTest.Shot(folder, Mornings + morning);
            yield return Steps.Seconds(1);
            var hab = InScene<HabScreenController>();
            // Each greeting screen's own button: the new messages, the costs, what is unread. A message that is still there after three presses doesn't go away by more of them.
            string message = null; int messages = 0, presses = 0; var stuck = false;
            for (var i = 0; i < 40; i++)
            {
                var mail = Greeting(); var pressed = "";
                if (mail != null)
                {
                    var name = MessageOf(mail);
                    if (name == message) presses++; else { message = name; presses = 1; messages++; }
                    if (presses > 3)
                    {
                        if (stuck || !Held.Buttons) break;
                        // No button takes a press then, not from a player either. The morning has failed, but what comes after it can still be looked at.
                        stuck = true; presses = 0;
                        say("NO BUTTON ANSWERS on morning " + morning + ", so the test gives them back. " + Held.Line());
                        Held.GiveBack();
                        continue;
                    }
                    var button = (UIButton)AccessTools.Field(typeof(HabCustomGreetingController), "m_ContinueButton").GetValue(mail);
                    // Its button is grey while a scene plays in the box. One press of N ends that scene. If it doesn't, the scene's own end is waited for, so that the rest can still be seen.
                    if (presses == 1 && !Held.Answers(button))
                    {
                        var talks = false;
                        for (var wait = 0; wait < 10 && !talks; wait++) { talks = SkipTalk.Speaks(); if (!talks) yield return Steps.Seconds(1); }
                        say("THE BUTTON IS GREY on message " + messages + ", " + name + ", somebody talks " + talks + ". Now N, once. " + Held.Line());
                        SkipTalk.TestPress = true; var since = Time.realtimeSinceStartup;
                        while (mail != null && mail.gameObject.activeInHierarchy && !Held.Answers(button) && Time.realtimeSinceStartup - since < 300) yield return Steps.Seconds(1);
                        var after = Time.realtimeSinceStartup - since; var answers = mail != null && Held.Answers(button);
                        CareerTest.Shot(folder, Mornings + 20 + morning);
                        yield return Steps.Seconds(3);
                        Say(say, "THE BUTTON AGAIN " + after.ToString("0") + " s after N (at most 15): it answers " + answers + ", somebody still talks " + SkipTalk.Speaks() + ". " + Held.Line(), answers && after <= 15 && !SkipTalk.Speaks());
                    }
                    pressed = ", press " + presses + " on message " + messages + ", " + name + ", its button in sight " + button.gameObject.activeInHierarchy + " and answers " + Held.Answers(button);
                    button.ExecuteClick(false);
                }
                else if (Shows("Expenses")) { CareerTest.Shot(folder, Pictures + 6); yield return Steps.Seconds(1); hab.TriggerNextGreetingFlow(); }
                else if (Shows("UnreadMessages") || Shows("New Sticker Popup")) ((DoozyEventSender)AccessTools.Field(typeof(HabScreenController), "m_GoToHabMenu").GetValue(hab)).SendEvent();
                else if (Shows("Initial Popup")) Send("ContinueToHab");
                else break;
                yield return Steps.Seconds(3);
                say("After the greeting's next step" + pressed + ": " + string.Join(", ", Views()));
            }
            var left = Greeting(); var waits = left == null ? null : MessageOf(left);   // the box is out of sight once the view goes on, and then nothing at the terminal answers
            Go("WakeUpMonitor_UI", "ExitGoodMorningScreen");
            yield return Steps.Seconds(4);
            var due = PlayerProfileService.Instance.Profile.HasPendingShiftExpenses;   // the countdown never begins by itself while this stays on
            Say(say, "Got up, costs still due " + due + (waits == null ? "" : ", and message " + messages + ", " + waits + ", still waited for its button") + (stuck ? ", and no button had answered" : "") + ". Screens: " + string.Join(", ", Views()) + ". " + Held.Line(), !due && waits == null && !stuck);
        }

        internal static IEnumerator ToTheBoard(string folder, Action<string> say)
        {
            yield return GetUp(folder, say);
            if (On && !ChoosingTest.Old) yield return Room(folder, say);
            yield return BoardTest.Hold(say);
            yield return Steps.Seconds(6);
            var views = Views();
            Say(say, "Held Start Shift in the room, and at the job board. Screens: " + string.Join(", ", views) + "; the view of the room is away " + BoardTest.RoomGone, Shows("Job Board"));
            CareerTest.Shot(folder, Pictures + 7);
            yield return Steps.Seconds(1);
        }

        // Closes the board's screen and opens it again, as a player who walks about in the Hab with a ship chosen. The game fills its cards anew then.
        internal static IEnumerator Reopen(ShipPreview ship, Action<string> say)
        {
            var view = (Component)InScene<JobBoardScreenController>().GetComponentInParent(HabScreen.View);
            AccessTools.Method(HabScreen.View, "Hide", new[] { typeof(bool) }).Invoke(view, new object[] { false });
            yield return Steps.Seconds(3);
            var closed = !Shows("Job Board");
            AccessTools.Method(HabScreen.View, "Show", new[] { typeof(bool) }).Invoke(view, new object[] { false });
            Push("ShowJobBoard");
            yield return Steps.Seconds(2);
            Say(say, "Closed the board (" + closed + ") and opened it again (" + Shows("Job Board") + ") with " + ship.ShipName + " chosen: the tab is on " + (CrewScreens.Votes.Next == "" ? "none" : CrewScreens.Votes.Next) + ", " + Now(),
                closed && Shows("Job Board") && HostReady && Left < 0 && HabCrew.Now.Ship == ship.ShipName && CrewScreens.Votes.Next == ship.ShipName && !Going);
        }

        // Is the game's black over the Hab?
        internal static bool Black() { return Shows("HabGeneralFade"); }

        // Does the job board take the confirm key?
        static bool Selecting() { return Convert.ToInt32(AccessTools.Field(typeof(JobBoardScreenController), "mJobBoardScreenState").GetValue(InScene<JobBoardScreenController>())) == 0; }

        // The confirm key when the bay is empty: the board asks nothing, and then waits for the prompt it thinks it opened.
        static void KeyWithoutPrompt()
        {
            var board = InScene<JobBoardScreenController>(); var sender = AccessTools.Field(typeof(JobBoardScreenController), "m_ClaimShipPopup").GetValue(board);
            AccessTools.Method(typeof(PromptPopupSender), "TriggerConfirm").Invoke(sender, null);
            var state = AccessTools.Field(typeof(JobBoardScreenController), "mJobBoardScreenState");
            state.SetValue(board, Enum.Parse(state.FieldType, "Popup"));
        }

        // The same while no ship is selected, only for that moment.
        static void KeyWithNoShip()
        {
            var board = InScene<JobBoardScreenController>(); var picked = AccessTools.Field(typeof(JobBoardScreenController), "mCurrentlySelectedShip"); var was = picked.GetValue(board);
            picked.SetValue(board, null);
            try { KeyWithoutPrompt(); } finally { picked.SetValue(board, was); }
        }

        static string Bay()
        {
            var bay = ModuleService.Instance;
            return "in the bay " + (bay.CurrentShipPreview == null ? "nothing" : bay.CurrentShipPreview.ShipName + (bay.CurrentShipPreview.IsManifestValid ? "" : " (gone)")) + ", next " + (bay.NextShipPreview == null ? "nothing" : bay.NextShipPreview.ShipName);
        }

        static System.Collections.Generic.List<ShipCardController> AllCards() { return (System.Collections.Generic.List<ShipCardController>)AccessTools.Field(typeof(JobBoardScreenController), "m_AvailableShipsCardControllers").GetValue(InScene<JobBoardScreenController>()); }

        // The ships on the cards that can be seen, by name.
        static string Cards() { return string.Join(", ", AllCards().Where(c => c.gameObject.activeSelf && c.ShipPreview != null).Select(c => c.ShipPreview.ShipName).OrderBy(n => n).ToArray()); }

        // What this player's career has on its board. Only this is saved. Nothing of the host's may ever be in it.
        static string Career()
        {
            var profile = PlayerProfileService.Instance.Profile;
            return string.Join("; ", new[] { profile.ShipClassToAvailablePreviewsMap, profile.ShipClassToLowerHazardLevelPreviewsMap }.SelectMany(map => map.OrderBy(m => m.Key.name))
                .Select(m => m.Key.name + ": " + string.Join(",", m.Value.Select(v => v == null ? "-" : v.ShipName + " " + v.Seed).ToArray())).ToArray());
        }

        // As by a click on this card of the board. One that is selected already takes none.
        static void Select(ShipCardController card)
        {
            var board = InScene<JobBoardScreenController>(); var picked = AccessTools.Field(typeof(JobBoardScreenController), "mCurrentlySelectedShip");
            AccessTools.Method(typeof(ShipCardController), "OnClick").Invoke(card, null);
            if (!ReferenceEquals(picked.GetValue(board), card)) picked.SetValue(board, card);
        }

        // Takes this ship off the player's board, as the game does when it changes its ships, and says how to put it there again. Another one has its place meanwhile,
        // as the game counts on a ship in each.
        static Action TakeOff(ShipPreview ship)
        {
            var profile = PlayerProfileService.Instance.Profile;
            var lists = profile.ShipClassToAvailablePreviewsMap.Values.Concat(profile.ShipClassToLowerHazardLevelPreviewsMap.Values).Where(l => l != null).ToArray();
            var other = lists.SelectMany(l => l).First(s => s != null && s != ship);
            var ships = lists.First(l => Array.IndexOf(l, ship) >= 0); var place = Array.IndexOf(ships, ship);
            ships[place] = other;
            return () => ships[place] = ship;
        }

        static ShipCardController InBay() { return (ShipCardController)AccessTools.Field(typeof(JobBoardScreenController), "m_CurrentShipCardController").GetValue(InScene<JobBoardScreenController>()); }

        // The first ship on the board, whoever's it is. besides: the first one that isn't this, on the board as it is, or null when there is none.
        internal static ShipPreview Pick(ShipPreview besides = null)
        {
            if (besides == null) Push("ShowJobBoard");
            var card = besides == null ? AllCards().First(c => c.ShipPreview != null && !c.LowerHazardShip) : AllCards().FirstOrDefault(c => c.gameObject.activeSelf && c.ShipPreview != null && c.ShipPreview != besides);
            if (card == null) return null;
            Select(card);
            return card.ShipPreview;
        }

        // The story's own ship, which has a card of its own. Null when the board doesn't show it.
        internal static ShipPreview PickStory()
        {
            Push("ShowJobBoard");
            var cards = (System.Collections.Generic.List<ShipCardController>)AccessTools.Field(typeof(JobBoardScreenController), "m_IndustrialActionShipCardControllers").GetValue(InScene<JobBoardScreenController>());
            var card = cards.FirstOrDefault(c => c.gameObject.activeSelf && c.ShipPreview != null);
            if (card == null) return null;
            Select(card);
            return card.ShipPreview;
        }

        static string Now()
        {
            var c = HabCrew.Now;
            if (c == null) return "nothing";
            return "ship " + c.Ship + ", ready " + string.Join(",", c.Ready.Select(i => i.ToString()).ToArray()) + ", votes " + string.Join(",", c.Votes.Select(v => v.Key + " for " + v.Value).ToArray()) + ", left " + c.Left.ToString("F1") + (c.Auto ? " by itself" : "") + ", ships offered " + c.Offers.Length;
        }

        // ---- The crew on the game's own screens (CrewScreens.cs)

        // Texts of ours that say something and can't be seen: none of their letters was drawn, or their box is lower than a line of them. "nothing": all can be seen.
        internal static string Unseen()
        {
            var ours = Resources.FindObjectsOfTypeAll<TextMeshProUGUI>().Where(t => t.gameObject.scene.IsValid() && t.isActiveAndEnabled && t.text.Trim() != "" && t.GetComponentsInParent<Transform>(true).Any(p => p.name.StartsWith("Ship Co-op ")));
            var unseen = ours.Where(t => Drawn(t) == 0 || (!t.enableAutoSizing && t.overflowMode != TextOverflowModes.Overflow && t.preferredHeight > t.rectTransform.rect.height - t.margin.y - t.margin.w + 0.1f));
            var said = string.Join(", ", unseen.Select(t => t.text + " (" + Drawn(t) + " letters drawn, " + t.preferredHeight.ToString("F1") + " high in " + t.rectTransform.rect.height.ToString("F1") + ")").ToArray());
            return said == "" ? "nothing" : said;
        }

        internal static int Drawn(TextMeshProUGUI text) { var info = text.textInfo; return info == null || info.characterInfo == null ? 0 : info.characterInfo.Take(info.characterCount).Count(c => c.isVisible); }

        // What the big button says on the page that is open.
        internal static string Button()
        {
            var board = InScene<JobBoardScreenController>();
            foreach (var one in new[] { AccessTools.Field(typeof(JobBoardScreenController), "m_ContinueShipButton"), AccessTools.Field(typeof(JobBoardScreenController), "m_SelectShipButton") })
            {
                var button = ((Component)one.GetValue(board)).gameObject;
                if (button.activeInHierarchy) return GameLabels.In(button).TMProText.text;
            }
            return "";
        }

        static bool HostReady { get { return HabCrew.Now != null && Array.IndexOf(HabCrew.Now.Ready, 0) >= 0; } }

        // Four players with names as long as they can be, for pictures and to see whether they fit, as no run has so many. Everybody but the host would like
        // the ship with this key. like: what there is, or null in the main menu. left: the seconds of a countdown.
        internal static CrewSeen Four(CrewSeen like, int key = 0, int left = -1)
        {
            var names = new[] { "XX_VOIDWALKER_SUPREME_XX", "Captain Longbeard the II", "Sam", new string('W', 24) }; var hosting = like != null && like.Hosting;
            var crew = new Crew { Round = 1, Left = left, Ship = like == null ? "" : like.Crew.Ship, Offers = like == null ? new Offer[0] : like.Crew.Offers, Ready = new[] { 0, 2 }, Away = new[] { 3 } };
            var seen = new CrewSeen { Crew = crew, Hosting = hosting, Me = hosting ? 0 : 1, Ready = hosting, Vote = key, Left = left, Next = like == null ? 0 : like.Next };
            for (var i = 0; i < names.Length; i++) { seen.Names[i] = names[i]; if (i > 0 && key != 0) crew.Votes[i] = key; }
            return seen;
        }

        // The green line while standing in the room, and a countdown there.
        static IEnumerator Room(string folder, Action<string> say)
        {
            var says = CrewScreens.Line.Says;
            Say(say, "In the room the line says " + says + ", our panel " + HabCrew.Panel, CrewScreens.Shown && !HabCrew.Panel && says.StartsWith(" [Game] START SHIFT, ") && says.EndsWith(" READY"));
            CareerTest.Shot(folder, More);
            yield return Steps.Seconds(1);
            CrewScreens.TestSeen = Four(CrewScreens.Seen, 0, 8);
            yield return Steps.Seconds(1);
            Say(say, "A countdown in the room: " + CrewScreens.Line.Says, CrewScreens.Line.Says.StartsWith("SHIFT STARTS IN 8 ["));
            CareerTest.Shot(folder, More + 1);
            yield return Steps.Seconds(1);
            CrewScreens.TestSeen = null;
            yield return Steps.Seconds(1);
        }

        // On the board, with the ship in the bay selected and this player not ready. Nothing is pressed. Afterwards everything is as it was.
        static IEnumerator Screens(string folder, Action<string> say)
        {
            var missing = CrewScreens.Missing(); var players = HabCrew.Look().Players.Length;
            Say(say, "The crew's own screens: missing in this game " + (missing == "" ? "nothing" : missing), missing == "");
            Say(say, "On the job board: the button " + CrewScreens.Board.Says + " (it says " + Button() + "), the line " + CrewScreens.Line.Says + ", the cards " + CrewScreens.Cards.Says + ", room for them " + CrewScreens.Cards.Fits + ", our panel " + HabCrew.Panel,
                CrewScreens.Shown && !HabCrew.Panel && CrewScreens.Board.Says == "READY" && Button() == "READY" && CrewScreens.Line.Says.EndsWith(" READY") && CrewScreens.Line.Says.Contains("[Start]") == HabCrew.Hosting && CrewScreens.Cards.Says.Split(';').Length == players && CrewScreens.Cards.Fits);
            var unseen = Unseen();
            CareerTest.Shot(folder, Pictures + 9);
            yield return Steps.Seconds(1);
            yield return Truck(folder, More + 6, players, say);

            CrewScreens.TestSeen = Four(CrewScreens.Seen, CrewScreens.Board.Key);
            yield return Steps.Seconds(1);
            Say(say, "Four players with long names: " + CrewScreens.Cards.Says + ", room for them " + CrewScreens.Cards.Fits + ", votes " + CrewScreens.Votes.Says, CrewScreens.Cards.Says.Split(';').Length == 4 && CrewScreens.Cards.Fits && CrewScreens.Votes.Says.Split(',').Length == 3);
            unseen += "; with four players " + Unseen();
            CareerTest.Shot(folder, More + 2);
            yield return Steps.Seconds(1);

            Say(say, "Texts of ours that can't be seen: " + unseen, unseen == "nothing; with four players nothing");
            yield return Truck(folder, More + 3, 4, say);

            Push("ShowEmptyBay");
            Select(InBay());
            yield return Steps.Seconds(1);
            Say(say, "With nothing in the bay: the button " + (Button() == "" ? "isn't there" : "says " + Button()) + ", the cards " + CrewScreens.Cards.Says, Button() == (HabCrew.Hosting ? "" : "READY") && CrewScreens.Cards.Says.Split(';').Length == 4);
            CareerTest.Shot(folder, More + 4);
            yield return Steps.Seconds(1);
            CrewScreens.TestSeen = null;
            Push("ShowJobBoard");
            Select(InBay());
            yield return Steps.Seconds(1);
            Say(say, "The ship again: the button says " + Button() + ", the cards " + CrewScreens.Cards.Says, CrewScreens.Shown && Button() == "READY" && CrewScreens.Cards.Says.Split(';').Length == players);
        }

        // The list of the story's truck below the crew, as most careers don't have it yet, with as many missing parts as it has room for. Nothing of the
        // game's own moves for it: neither the name on the ship's page nor the card of the ship in the bay. Afterwards everything is as it was.
        static IEnumerator Truck(string folder, int picture, int players, Action<string> say)
        {
            var board = InScene<JobBoardScreenController>(); var widget = (SpaceTruckHabJobBoardWidgetController)AccessTools.Field(typeof(JobBoardScreenController), "m_SpaceTruckWidget").GetValue(board); var had = widget.gameObject.activeSelf;
            var hide = (UnityEvent)AccessTools.Field(typeof(JobBoardScreenController), "m_SpaceTruckHideEvents").GetValue(board);
            var view = board.GetComponentInParent(HabScreen.View).transform; var name = ((Component)AccessTools.Field(typeof(JobBoardScreenController), "m_ShipNameField").GetValue(board)).transform; var card = InBay().transform;
            hide.Invoke();
            yield return Steps.Seconds(1);
            var nameWas = view.InverseTransformPoint(name.position).y; var cardWas = view.InverseTransformPoint(card.position).y; var parts = 0;
            ((UnityEvent)AccessTools.Field(typeof(JobBoardScreenController), "m_SpaceTruckDisplayEvents").GetValue(board)).Invoke();
            ((GameObject)AccessTools.Field(typeof(SpaceTruckHabJobBoardWidgetController), "m_RegularContent").GetValue(widget)).SetActive(true);
            ((GameObject)AccessTools.Field(typeof(SpaceTruckHabJobBoardWidgetController), "m_PatientMissingContent").GetValue(widget)).SetActive(false);
            foreach (Component part in (IEnumerable)AccessTools.Field(typeof(SpaceTruckHabJobBoardWidgetController), "m_OwnedSpaceTruckPartsIcons").GetValue(widget)) part.gameObject.SetActive(parts++ < 4);
            yield return Steps.Seconds(1);
            var nameBy = view.InverseTransformPoint(name.position).y - nameWas; var cardBy = view.InverseTransformPoint(card.position).y - cardWas; var unseen = Unseen();
            Say(say, "The truck's list below " + players + " players: " + CrewScreens.Cards.Says + ", the list at " + widget.transform.localScale.x.ToString("F2") + " of its size, room for them " + CrewScreens.Cards.Fits
                + ", the ship's name moved by " + nameBy.ToString("F0") + " and its card by " + cardBy.ToString("F0") + ", texts of ours that can't be seen: " + unseen,
                widget.gameObject.activeInHierarchy && CrewScreens.Cards.Says.Split(';').Length == players && CrewScreens.Cards.Fits && Mathf.Abs(nameBy) < 2 && Mathf.Abs(cardBy) < 2 && unseen == "nothing");
            CareerTest.Shot(folder, picture);
            yield return Steps.Seconds(1);
            if (!had) hide.Invoke();
            Push("DisplayShipSpaceTruckPartContents");   // and what the game itself has on it
            yield return Steps.Seconds(1);
        }

        public static IEnumerator Host(Coop coop, string folder, Action<string> say)
        {
            var began = HabCrew.Started; var heard = HabCrew.Counted;   // the first shift may have had a countdown too
            yield return CareerTest.Until(() => HabCrew.Shown, 30, "the crew display");
            var others = coop.OtherIds().OrderBy(i => i).ToArray();
            yield return CareerTest.Until(() => HabCrew.Now.Ready.Length >= others.Length && HabCrew.Now.Votes.Count >= others.Length, 30, "the other players being ready");
            yield return Steps.Seconds(1);
            foreach (var o in HabCrew.Now.Offers) say("On the board: " + o.Name + " | " + o.Kind + " | " + HabCrew.Word(o.Kind.Split('|')[0]) + " | " + o.Value.ToString("N0"));
            Say(say, "The other player is ready and has voted: " + Now(), HabCrew.Now.Ready.OrderBy(i => i).SequenceEqual(others) && HabCrew.Now.Votes.Values.All(v => HabCrew.Now.Offers.Any(o => o.Key == v)) && Left < 0);
            CareerTest.Shot(folder, Pictures);
            yield return Steps.Seconds(1);
            yield return ToTheBoard(folder, say);
            var votes = string.Join("; ", HabCrew.Now.Offers.Where(o => HabCrew.Now.Votes.ContainsValue(o.Key)).Select(o => o.Name + " by " + string.Join(",", HabCrew.Now.Votes.Where(v => v.Value == o.Key).Select(v => v.Key).OrderBy(i => i).Select(i => i.ToString()).ToArray())).ToArray());
            Say(say, "Votes marked on the job board: " + HabCrew.Marked + "; voted: " + votes, HabCrew.Marked.Split(';').Select(m => m.Trim()).OrderBy(m => m).SequenceEqual(votes.Split(';').Select(m => m.Trim()).OrderBy(m => m)));
            var old = ChoosingTest.Old;
            if (!old) yield return Screens(folder, say);

            HabCrew.TestOld = old;
            // All the others are ready, so it is only 3 s. Whether the Hab goes black takes longer to see: that is looked at once it was stopped.
            if (old) yield return Press("ContinueShipButtonClicked", say); else CrewScreens.Line.Hold();
            yield return Counting(heard);
            Say(say, (old ? "Pressed Start: " : "Held Start Shift: ") + Now() + ", still in the Hab " + Campaign.InHab, !Going && Soon && !HabCrew.Now.Auto && HabCrew.Counted == heard + 1);
            CareerTest.Shot(folder, Pictures + 1);
            yield return null; yield return null;
            var line = CrewScreens.Line.Says;
            if (old) HabCrew.Set(false); else CrewScreens.Line.Hold();
            yield return Steps.Seconds(8);
            Say(say, "Stopped the countdown" + (old ? ", without the protection" : ", where the line said " + line) + ": " + Now() + ", black " + Black() + ", screens " + string.Join(", ", Views()), !Going && Left < 0 && !HostReady && HabCrew.Started == began && Black() == old && (old || line.EndsWith(" [Stop] STOP")));
            CareerTest.Shot(folder, Pictures + 2);
            yield return Steps.Seconds(1);
            HabCrew.TestOld = false;

            // As if the host were still in bed: the costs are due until they wake up, and nothing counts until then.
            var profile = PlayerProfileService.Instance.Profile;
            profile.HasPendingShiftExpenses = true;
            if (old) HabCrew.Set(true);
            else
            {
                var bay = Bay(); var ship = Pick();
                yield return Steps.Seconds(1);
                var offered = Button();
                KeyWithoutPrompt();
                yield return Steps.Seconds(3);
                Say(say, "Chose " + ship.ShipName + " with the confirm key: the button said " + offered + " and says " + Button() + ", the tab is on " + CrewScreens.Votes.Next + "; " + Now() + "; " + Bay(),
                    !Going && Left < 0 && HostReady && HabCrew.Now.Ship == ship.ShipName && CrewScreens.Votes.Next == ship.ShipName && Button() == "UNREADY" && offered != "UNREADY" && Bay() == bay && !Black() && Selecting());
                CareerTest.Shot(folder, Pictures + 4);
                yield return Steps.Seconds(1);
                Push("ClaimNewShipButtonClicked");
                yield return Steps.Seconds(2);
                Say(say, "Took it back there: the button says " + Button() + ", the tab is on " + (CrewScreens.Votes.Next == "" ? "none" : CrewScreens.Votes.Next) + ", asked " + Question() + "; " + Now() + "; " + Bay(),
                    !Going && Left < 0 && !HostReady && HabCrew.Now.Ship != ship.ShipName && CrewScreens.Votes.Next == "" && Button() == offered && Prompt() == null && Bay() == bay && !Black() && Selecting());
                KeyWithNoShip();
                yield return Steps.Seconds(1);
                Say(say, "Confirmed with no ship selected: the host was told " + coop.TellingOf("Choose a ship on the job board first") + "; " + Now() + "; " + Bay(),
                    coop.TellingOf("Choose a ship on the job board first") && !Going && Left < 0 && !HostReady && Bay() == bay && !Black() && Selecting());
                KeyWithoutPrompt();
                yield return Steps.Seconds(1);
                var chosen = HostReady && HabCrew.Now.Ship == ship.ShipName; var back = TakeOff(ship);
                yield return Steps.Seconds(2.5f);
                back();
                Say(say, "Chose it once more " + chosen + ", and it was taken off the board: the tab is on " + (CrewScreens.Votes.Next == "" ? "none" : CrewScreens.Votes.Next) + ", the host was told " + coop.TellingOf("isn't on the job board any more") + "; " + Now() + "; " + Bay(),
                    chosen && !Going && Left < 0 && !HostReady && HabCrew.Now.Ship != ship.ShipName && CrewScreens.Votes.Next == "" && coop.TellingOf("isn't on the job board any more") && Bay() == bay && !Black() && Selecting());
                yield return Steps.Seconds(1.5f);   // the ship is offered again
                Select(InBay());
                yield return Steps.Seconds(1);
                Push("ContinueShipButtonClicked");
            }
            yield return Steps.Seconds(3);
            Say(say, "Everyone ready with costs due (" + profile.HasPendingShiftExpenses + "): " + Now() + (old ? "" : ", the button says " + Button() + ", asked " + Question()),
                !Going && Left < 0 && profile.HasPendingShiftExpenses && HabCrew.Now.Ready.Length == others.Length + 1 && (old || (Button() == "UNREADY" && Prompt() == null && Selecting())));
            CareerTest.Shot(folder, Pictures + 5);
            yield return Steps.Seconds(1);
            var silent = HabCrew.Counted;
            profile.HasPendingShiftExpenses = false;
            yield return Counting(silent);
            Say(say, "Everyone ready: " + Now(), !Going && Soon && HabCrew.Now.Auto);
            yield return CareerTest.Until(() => Left < 0 || Going, 12, "the other player taking it back");
            Say(say, "The other player took it back: " + Now(), !Going && HabCrew.Now.Ready.OrderBy(i => i).SequenceEqual(new[] { 0 }.Concat(others.Where(i => i != 1))) && HabCrew.Started == began);
            if (!old)
            {
                // Nobody may be kept from the shift by it: the rest of this stay in the Hab is with our panel and the game's own words.
                coop.Features.TestFail = FeatureId.CrewScreens;
                yield return Steps.Seconds(1);
                Say(say, "The crew's screens broke: our panel " + HabCrew.Panel + ", the button says " + Button() + ", the line " + CrewScreens.Line.Says + ", cards " + CrewScreens.Cards.Says + "; " + Now(),
                    !CrewScreens.Able && HabCrew.Panel && Button() != "READY" && Button() != "UNREADY" && CrewScreens.Line.Says == "the game's" && CrewScreens.Cards.Says == "" && HostReady && !Going);
                CareerTest.Shot(folder, More + 5);
            }
            yield return CareerTest.Until(() => Left >= 0 || Going, 20, "the other player being ready again");
            CareerTest.Shot(folder, Pictures + 3);
            yield return CareerTest.Until(() => Going, 20, "the shift starting by itself");
            Say(say, "The shift started by itself: " + (HabCrew.Started - began) + " time, countdowns heard " + HabCrew.Counted, HabCrew.Started == began + 1 && HabCrew.Counted == heard + 3);
        }

        // The stand-in host plays back what a real host sent during the test above, so the marks and the countdown are the recorded ones. It waits with
        // its first countdown until order 26 says that all is done that needs the Hab.
        public static IEnumerator Guest(Coop coop, string folder, Action<string> say)
        {
            yield return CareerTest.Until(() => HabCrew.Shown, 60, "the crew display");
            yield return Steps.Seconds(1);
            Say(say, "The host's crew list: " + Now(), HabCrew.Now.Ship != "" && HabCrew.Now.Offers.Length > 0);
            CareerTest.Shot(folder, Pictures);
            yield return Steps.Seconds(1);
            var career = Career();
            yield return ToTheBoard(folder, say);
            yield return CareerTest.Until(() => ShipBoard.Shown || Going, 30, "the host's ships on the job board");
            yield return Steps.Seconds(1);
            var theirs = string.Join(", ", HabCrew.Now.Offers.Select(o => o.Name).OrderBy(n => n).ToArray());
            Say(say, "This guest's job board has " + ShipBoard.Ships + " ships: " + Cards() + "; the host's: " + theirs, ShipBoard.Shown && Cards() == theirs);
            CareerTest.Shot(folder, Pictures + 4);
            yield return Steps.Seconds(1);
            yield return Screens(folder, say);
            Push("ContinueShipButtonClicked");
            yield return Steps.Seconds(3);
            var ready = HabCrew.SaysReady; var said = Button(); var quiet = Prompt() == null && Selecting() && !Black() && !Going;
            CareerTest.Shot(folder, More + 5);
            yield return Steps.Seconds(1);
            Push("ContinueShipButtonClicked");
            yield return Steps.Seconds(1);
            Say(say, "Ready " + ready + " without a question " + quiet + ", the button said " + said + ", then not after all " + !HabCrew.SaysReady + ", it says " + Button(), ready && quiet && said == "UNREADY" && !HabCrew.SaysReady && Button() == "READY" && !Campaign.StartsWithHost);
            var bay = Bay(); var ship = Pick(); var board = InScene<JobBoardScreenController>();
            var claim = AccessTools.Method(typeof(JobBoardScreenController), "ClaimNewShipButtonClicked");
            claim.Invoke(board, null);
            yield return Steps.Seconds(2);
            Say(say, "Picked " + ship.ShipName + " as a guest: voted for " + HabCrew.Voted + ", marks " + HabCrew.Marked + ", votes on its page " + CrewScreens.Votes.Says + ", the button says " + Button() + ", " + Bay() + ", waiting for the host " + Campaign.StartsWithHost + ", black " + Black(),
                HabCrew.Voted == HabCrew.KeyOf(ship) && HabCrew.Marked.Contains(ship.ShipName) && CrewScreens.Votes.Says.Contains(coop.MyName.ToUpperInvariant()) && Button() == "TAKE VOTE BACK" && Bay() == bay && !Campaign.StartsWithHost && !Black() && !Going && Selecting());
            CareerTest.Shot(folder, Pictures + 1);
            yield return Steps.Seconds(1);
            claim.Invoke(board, null);
            yield return Steps.Seconds(1);
            Say(say, "Picked it once more: voted for " + HabCrew.Voted + ", the button says " + Button(), HabCrew.Voted == 0 && Button() == "VOTE FOR SHIP");
            AccessTools.Method(typeof(JobBoardScreenController), "SetupCurrentlySelectedShipForSpawn").Invoke(board, null);   // what the game does once a claim is confirmed
            yield return Steps.Seconds(1);
            Say(say, "Claimed it all the same: " + Bay() + ". This player's career has the same ships as before " + (Career() == career), Bay() == bay && Career() == career);
            // The game's own question, as when the crew's screens are off.
            ((PromptPopupSender)AccessTools.Field(typeof(JobBoardScreenController), "m_ContinueShipPopup").GetValue(board)).Show();
            yield return Confirm("the game's own question", say);
            yield return Steps.Seconds(3);
            Say(say, "Said yes to the game's own question: black " + Black() + ", ready " + HabCrew.SaysReady + ", waiting for the host " + Campaign.StartsWithHost, HabCrew.SaysReady && Campaign.StartsWithHost && !Going && !Black());
            HabCrew.Set(false);
            yield return Steps.Seconds(3);
            Say(say, "Took it back: ready " + HabCrew.SaysReady + ", waiting for the host " + Campaign.StartsWithHost, !HabCrew.SaysReady && !Campaign.StartsWithHost && !Going);
            CareerTest.Shot(folder, Pictures + 2);
            var before = Cards();
            ShipBoard.LetGo();   // as when it breaks
            yield return Steps.Seconds(1);
            Say(say, "This player's own board again: " + Cards() + "; before: " + before + "; the career is the same " + (Career() == career), !ShipBoard.Shown && Cards() != "" && Career() == career);
            CareerTest.Shot(folder, Pictures + 5);
            yield return Steps.Seconds(1);
            var stopped = Choosing.Stopped; var own = Pick();
            claim.Invoke(board, null);
            yield return Steps.Seconds(2);
            Say(say, "Claimed " + own.ShipName + " of the own career while the host is in theirs: stopped " + (Choosing.Stopped - stopped) + ", " + Bay() + ", the career is the same " + (Career() == career), Choosing.Stopped == stopped + 1 && Bay() == bay && Career() == career && HabCrew.Voted == 0 && Selecting() && !Black());
            // The game sells the ship in the bay for its own card too, so the lock has to hold for that one as well.
            var picked = AccessTools.Field(typeof(JobBoardScreenController), "mCurrentlySelectedShip"); var was = picked.GetValue(board); stopped = Choosing.Stopped;
            picked.SetValue(board, AccessTools.Field(typeof(JobBoardScreenController), "m_CurrentShipCardController").GetValue(board));
            try { AccessTools.Method(typeof(JobBoardScreenController), "SetupCurrentlySelectedShipForSpawn").Invoke(board, null); }
            finally { picked.SetValue(board, was); }
            yield return null;
            Say(say, "The same with the card of the ship in the bay: stopped " + (Choosing.Stopped - stopped) + ", " + Bay() + ", the career is the same " + (Career() == career), Choosing.Stopped == stopped + 1 && Bay() == bay && Career() == career);
            var heard = HabCrew.Counted;
            HazardTest.Order(coop, 26, Vector3.zero, 0);
            yield return CareerTest.Until(() => HabCrew.Counted > heard || Going, 60, "the host's countdown");
            Say(say, "The host's countdown: " + Now() + ", countdowns heard " + HabCrew.Counted + ", before it " + heard, HabCrew.Counted > heard && !Going);
            CareerTest.Shot(folder, Pictures + 3);
            yield return Steps.Seconds(1);
        }
    }
}
