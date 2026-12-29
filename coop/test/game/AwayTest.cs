// Test only: the ship runs on for everyone, whatever this player's menu, shop or window does, and also when this PC hangs (docs\design\menus-and-windows.md).
//   share=7, with a stand-in that can be hurt (-Hurts): in the menu, in the shop and in another window this player is thrown, a blast goes off and they are killed. Then the PC hangs for 1, 3 and 10 s.
//   -Away with -Career: five shifts end by the clock, or by the host, while this player is in the menu, in another window, in the shop, on the options page and on the death screen.
//     Between them the next one starts from the Hab with something still open there: the pause menu, its options, or a question of the game's (Game.ClearHab).
//     In each shift the game's pause key has to open the menu again, with none of its pages open (PausePages).
//   -Away with -Checks: the host changes the ship meanwhile.
// Another window is tried by telling the game's controls that theirs lost the focus, as Unity does: from there on all goes the game's own way. Whether the test's own window is behind others doesn't count then.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using BBI.Unity.Game.UI.Config.Controllers;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class AwayTest
    {
        enum Place { Menu, Window, Shop, Options, Dead }
        public static bool On;   // away=1 in the plan

        static Coop sCoop; static string sFolder; static Action<string> sSay;
        static Rigidbody sMe; static Vector3 sStand, sWay;

        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static GameSession.GameState State => GameSession.CurrentGameState;
        static float Now => Time.realtimeSinceStartup;
        static IEnumerator Until(float seconds, Func<bool> done) { for (var end = Now + seconds; Now < end && !done(); ) yield return null; }
        static IEnumerator Shot(string name) { yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "away-" + name + ".png")); yield return null; yield return null; }
        static void Start(Coop coop, string folder, Action<string> say) { sCoop = coop; sFolder = folder; sSay = say; }

        // ---- Going away and coming back

        static string Named(Place place) => place == Place.Menu ? "in the pause menu" : place == Place.Shop ? "in the shop" : place == Place.Options ? "on the options page" : place == Place.Dead ? "on the death screen" : "in another window";
        static GameSession.GameState Of(Place place) => place == Place.Window ? GameSession.GameState.Gameplay : place == Place.Shop ? GameSession.GameState.NIS : place == Place.Dead ? GameSession.GameState.GameOver : GameSession.GameState.Paused;
        static bool MenuOpen => PauseMenuController.Instance != null && PauseMenuController.Instance.IsShowing;
        static VendingMachineUIController Kiosk => Resources.FindObjectsOfTypeAll<VendingMachineUIController>().FirstOrDefault(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled);
        static bool Shopping { get { var kiosk = Kiosk; return kiosk != null && kiosk.IsVendingMachineUIControllerActive; } }
        static bool Keys => LynxControls.AllPlayerActionSetTypes.Any(t => LynxControls.Instance.GetPlayerActionSetIsLoaded(t));
        static bool MouseFree => Cursor.visible && Cursor.lockState == CursorLockMode.None;

        static void Go(GameSession.GameState state) { Main.EventSystem.Post(TriggerGameStateChangeEvent.GetEvent(state, false, GameSession.GameState.None)); }
        static void Focus(bool has) { AccessTools.Method(typeof(LynxControls), "OnApplicationFocus").Invoke(LynxControls.Instance, new object[] { has }); }

        static IEnumerator Enter(Place place)
        {
            if (place == Place.Window)
            {
                Focus(true); yield return null; yield return null;
                RunsOn.TestSteers = false; Focus(false); yield return Until(1, () => RunsOn.Away);
            }
            else if (place == Place.Shop)
            {
                var kiosk = Kiosk; if (kiosk != null) kiosk.Activate();   // a ship without one only gets the state that goes with it
                yield return Until(1, () => State == GameSession.GameState.NIS); if (State != GameSession.GameState.NIS) Go(GameSession.GameState.NIS);
            }
            else if (place == Place.Dead) { Injury.Take(Injury.Me(), "Impact", 1000); yield return Until(5, () => State == GameSession.GameState.GameOver); }   // in a career only: Free Play has no such screen
            else
            {
                if (Campaign.InHab)   // as the Hab does it on Esc, in the room
                {
                    Main.EventSystem.Post(HabPauseEvent.GetEvent(true)); AccessTools.Method(typeof(Hab3DController), "ToggleHabPaused").Invoke(CrewTest.InScene<Hab3DController>(), new object[] { true });
                }
                else Open();
                if (place == Place.Options)
                {
                    yield return Steps.Seconds(1); var click = AccessTools.Method(typeof(PauseMenuController), "OnButtonClick");
                    click.Invoke(PauseMenuController.Instance, new[] { Enum.ToObject(click.GetParameters()[0].ParameterType, 4) });   // the game's own number for Options
                }
            }
            yield return Steps.Seconds(0.5f);
        }

        static void Open() { AccessTools.Method(typeof(PauseMenuController), "ShowPauseMenu").Invoke(PauseMenuController.Instance, new object[] { false, true }); }
        static bool OptionsOpen => Resources.FindObjectsOfTypeAll<UnifiedOptionsScreen>().Any(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled);

        // The game's own key for the pause menu, as the player presses it.
        static IEnumerator PauseKey()
        {
            BeamTest.Ready(); BeamTest.Press((int)GameplayActions.GameplayActionSet.Pause); yield return Until(1, () => MenuOpen); BeamTest.LetGo(); yield return Steps.Seconds(0.5f);
        }

        static IEnumerator Key(int shift, string before)
        {
            var state = State; yield return PauseKey(); bool opens = MenuOpen, options = OptionsOpen; var there = State; yield return Shot("key-" + shift); yield return Leave(Place.Menu);
            sSay("THE PAUSE KEY in shift " + shift + ", " + before + ": state " + state + ", opens the menu " + opens + " (" + there + "), its options open too " + options + ", back in " + State +
                Passed(state == GameSession.GameState.Gameplay && opens && there == GameSession.GameState.Paused && !options && State == GameSession.GameState.Gameplay));
        }

        // Why PausePages is there: closed over its options by the game's own call, the menu doesn't open again. How that is without us is only said and not judged, as an update of the game may change it.
        static IEnumerator OverItsOptions()
        {
            yield return Enter(Place.Options); var there = OptionsOpen; PauseMenuController.Instance.HidePauseMenu(); yield return Steps.Seconds(1); yield return PauseKey(); var without = MenuOpen;
            if (!without) { Open(); yield return Steps.Seconds(0.5f); }
            if (!OptionsOpen) { yield return Leave(Place.Menu); yield return Enter(Place.Options); }
            var open = OptionsOpen; var left = PausePages.Left; PausePages.CloseMenu(PauseMenuController.Instance); yield return Steps.Seconds(1); var closed = State; yield return PauseKey(); bool opens = MenuOpen, options = OptionsOpen; yield return Leave(Place.Menu);
            sSay("THE MENU IS CLOSED OVER ITS OPTIONS (open " + there + " and " + open + "). Without us the pause key opens it again " + without + ". With us: pages closed " + (PausePages.Left - left) + ", state " + closed + ", the key opens it again " + opens + ", its options open too " + options +
                Passed(there && open && PausePages.Left == left + 1 && closed == GameSession.GameState.Gameplay && opens && !options && State == GameSession.GameState.Gameplay));
        }

        static IEnumerator Leave(Place place)
        {
            if (place == Place.Window) { Focus(true); yield return Until(1, () => !RunsOn.Away); yield return null; RunsOn.TestSteers = true; }
            else if (place == Place.Shop) { if (Shopping) Kiosk.Deactivate(); yield return null; if (State == GameSession.GameState.NIS) Go(GameSession.GameState.Gameplay); }
            else if (MenuOpen && State == GameSession.GameState.Paused) PauseMenuController.Instance.HidePauseMenu();
            yield return Steps.Seconds(0.5f);
        }

        // ---- In Free Play, with a stand-in that can be hurt and hurts

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            Start(coop, folder, say); sMe = BeamTest.Body(); var host = coop.Session.IsHost;
            yield return Until(60, () => coop.Own.Body != null && coop.Kit.Body != null);
            if (coop.Own.Body == null || coop.Kit.Body == null) { say("AWAY: no own body. RESULT FAIL"); yield break; }
            HazardTest.Order(coop, 19, BodyMeshes.V(Along(Bones.Spine2)), Bones.Spine2);   // it doesn't know the game's skeleton
            if (!host) yield return Until(60, () => coop.Share.Blasts > 0);   // the stand-in can only repeat an explosion that it has seen from the host
            if (!PlayTest.Open(sMe.position, out sStand, out sWay)) { sStand = sMe.position; sWay = Vector3.up; say("AWAY: no open place, so this player stays where they are"); }
            yield return Steps.Seconds(3);   // longer than whoever has just come can't be hit
            foreach (var place in new[] { Place.Menu, Place.Shop, Place.Window }) { yield return Runs(place); yield return Thrown(place); yield return Blast(place, host); yield return Killed(place); }
            yield return Both(Place.Menu); yield return Both(Place.Shop); yield return Message();
            foreach (var seconds in new[] { 1, 3, 10 }) yield return Hang(seconds);
        }

        static P3 Along(int bone) { var body = sCoop.Kit.Body; return body.SkinTurned[bone].Back * (body.SkinAt[bone + 1] - body.SkinAt[bone]) * 0.5f; }
        static void Kill() { HazardTest.Order(sCoop, 18, BodyMeshes.V(Along(Bones.Spine2)), Bones.Spine2); }
        static void Home() { if (!sMe.isKinematic) { sMe.velocity = Vector3.zero; sMe.angularVelocity = Vector3.zero; } sMe.position = sStand; }

        static IEnumerator Runs(Place place)
        {
            var kept = RunsOn.Held; yield return Enter(place); var there = State; float game = Time.time, real = Now; yield return Steps.Seconds(3);
            var ran = (Time.time - game) / (Now - real); bool keys = Keys, free = MouseFree, body = Doing.MyBody() != null, away = RunsOn.Away; yield return Shot(place.ToString().ToLowerInvariant());
            sSay("RUNS ON " + Named(place) + ": state " + there + " then " + State + ", time at " + (ran * 100).ToString("F0") + "%, others in the ship " + sCoop.VisibleCount + ", this player's body known " + body + ", keys loaded " + keys + ", mouse free " + free + ", pauses kept back " + (RunsOn.Held - kept) +
                Passed(there == Of(place) && State == there && ran > 0.9f && sCoop.VisibleCount > 0 && body && (place != Place.Window || (away && !keys && free && RunsOn.Held == kept + 1))));
        }

        // The stand-in holds them and throws them after 1.5 s. In the shop the game holds the body still, and that is all right.
        static IEnumerator Thrown(Place place)
        {
            Home(); yield return Steps.Seconds(0.5f); var before = sCoop.Catch.Thrown; var fastest = 0f; HazardTest.Order(sCoop, 8, sStand + sWay * 2.5f, 3);
            yield return Until(8, () => sCoop.Catch.Thrown > before); for (var end = Now + 1; Now < end; ) { fastest = Mathf.Max(fastest, sMe.velocity.magnitude); yield return null; }
            var times = sCoop.Catch.Thrown - before; var still = sMe.isKinematic; HazardTest.Order(sCoop, 1, sStand + sWay * 2.5f, 0); Home();
            sSay("THROWN " + Named(place) + ": " + times + " time(s), up to " + fastest.ToString("F1") + " m/s, held still by the game " + still + ", state " + State + Passed(State == Of(place) && (still ? place == Place.Shop && fastest < 0.5f : times == 1 && fastest > 1)));
        }

        static IEnumerator Blast(Place place, bool host)
        {
            var from = Now;
            if (host)
            {
                var all = World.DefaultGameObjectInjectionWorld.EntityManager;
                var bomb = Cutting.All().Select(p => p.Value).Where(p => p != null && EntityBlueprintComponent.IsValid(p.EntityBlueprintComponent) && all.HasComponent<ExplosiveComponent>(p.Entity)).OrderByDescending(p => Vector3.Distance(p.transform.position, sMe.position)).FirstOrDefault();
                if (bomb == null) { sSay("BLAST " + Named(place) + ": nothing left to explode. RESULT SKIP"); yield break; }
                var name = bomb.name; all.AddComponentData(bomb.Entity, new ExplodedComponent { Time = Time.time });
                yield return Until(4, () => bomb == null || !bomb.gameObject.activeInHierarchy); var gone = bomb == null || !bomb.gameObject.activeInHierarchy;
                sSay("BLAST " + Named(place) + ": " + name + " is gone " + gone + ", after " + (Now - from).ToString("F1") + " s, state " + State + Passed(gone && State == Of(place))); yield break;
            }
            Home(); if (!PlayTest.Clear(sMe.position, out var way)) { sSay("BLAST " + Named(place) + ": something in every direction. RESULT SKIP"); yield break; }
            int blasts = sCoop.Share.Blasts, pushed = sCoop.Share.Pushed; HazardTest.Order(sCoop, 4, sMe.position + way * 3, 0); yield return Until(3, () => sCoop.Share.Blasts > blasts); yield return Steps.Seconds(0.5f);
            sSay("BLAST " + Named(place) + ", 3 m away: shown " + (sCoop.Share.Blasts - blasts) + ", pushed " + (sCoop.Share.Pushed - pushed) + ", state " + State + Passed(sCoop.Share.Blasts > blasts && (sMe.isKinematic || sCoop.Share.Pushed > pushed) && State == Of(place)));
        }

        // The cut through their trunk: it counts at once, once, and they are back whether or not they look. Then they come back from there.
        static IEnumerator Killed(Place place)
        {
            yield return Until(10, () => Hitting.SafeLeft <= 0); var deaths = ShortDeath.Deaths; var from = Now; Kill();
            yield return Until(8, () => ShortDeath.Deaths > deaths); var died = ShortDeath.Deaths > deaths; var took = Now - from; yield return Until(1, () => sCoop.Dead.Watching); var watching = sCoop.Dead.Watching; yield return Shot(place.ToString().ToLowerInvariant() + "-dead");
            yield return Until(Dials.FreePlay.View + 5, () => !ShortDeath.Now && !sCoop.Dead.Watching); yield return Steps.Seconds(1); var back = Injury.Living() && !ShortDeath.Now && !sCoop.Dead.Watching; var meanwhile = State;
            yield return Leave(place); yield return Steps.Seconds(2);
            sSay("KILLED " + Named(place) + ": dead " + died + " after " + took.ToString("F1") + " s, seen from their body " + watching + ", back " + back + " in state " + meanwhile + "; afterwards " + (ShortDeath.Deaths - deaths) + " death(s) in all, state " + State + ", menu open " + MenuOpen + ", shop open " + Shopping + ", keys loaded " + Keys + ", time " + Time.timeScale +
                Passed(died && took < 3 && watching && back && ShortDeath.Deaths == deaths + 1 && State == GameSession.GameState.Gameplay && !MenuOpen && !Shopping && Keys && Time.timeScale == 1));
        }

        // In the menu or the shop, and then in another window too: that changes nothing there.
        static IEnumerator Both(Place place)
        {
            yield return Enter(place); var first = State; yield return Enter(Place.Window); yield return Steps.Seconds(1.5f); var away = State; var keys = Keys; yield return Leave(Place.Window); var back = State; yield return Leave(place);
            sSay("ANOTHER WINDOW from " + Named(place) + ": state " + first + ", there " + away + " with keys " + keys + ", back " + back + ", and out of it " + State + ", time " + Time.timeScale + Passed(first == Of(place) && away == first && !keys && back == first && State == GameSession.GameState.Gameplay && Time.timeScale == 1));
        }

        // One of the game's message windows, and another window while it is open. It used to be closed by the pause, and then there was no way back into the game.
        static IEnumerator Message()
        {
            var any = Resources.FindObjectsOfTypeAll<InfoPopup>().Where(p => !string.IsNullOrEmpty((string)AccessTools.Field(typeof(InfoPopup), "m_UIPopupName").GetValue(p))).OrderByDescending(p => p.gameObject.scene.IsValid() && p.isActiveAndEnabled).FirstOrDefault();
            if (any == null) { sSay("MESSAGE WINDOW: this ship has none. RESULT SKIP"); yield break; }
            var made = any.gameObject.scene.IsValid() && any.isActiveAndEnabled ? null : UnityEngine.Object.Instantiate(any.gameObject); var popup = made == null ? any : made.GetComponent<InfoPopup>(); if (made != null) made.SetActive(true);
            yield return null; popup.Show(); yield return Until(2, () => popup.PopupIsVisible); yield return Steps.Seconds(0.5f); bool shown = popup.PopupIsVisible; var there = State;
            if (!shown) sSay("MESSAGE WINDOW: it didn't open, state " + there + ". RESULT SKIP");
            else
            {
                yield return Enter(Place.Window); yield return Steps.Seconds(2); bool stays = popup.PopupIsVisible; var away = State; yield return Leave(Place.Window); bool still = popup.PopupIsVisible; var back = State; yield return Shot("message");
                AccessTools.Method(typeof(InfoPopup), "Continue").Invoke(popup, null); yield return Steps.Seconds(1.5f);
                sSay("MESSAGE WINDOW, and another window meanwhile: state " + there + ", there " + away + " and it is open " + stays + ", back " + back + " and open " + still + ", after Continue " + State + ", time " + Time.timeScale + Passed(away == there && stays && back == there && still && State == GameSession.GameState.Gameplay && Time.timeScale == 1));
            }
            if (made != null) UnityEngine.Object.Destroy(made);
            if (State == GameSession.GameState.NIS) Go(GameSession.GameState.Gameplay);
            yield return Steps.Seconds(0.5f);
        }

        // This PC stands still, and somebody kills this player right then. However late the answer comes, there is one death, and the others and the ship are still there.
        static IEnumerator Hang(int seconds)
        {
            yield return Until(10, () => Hitting.SafeLeft <= 0); Home(); var session = sCoop.Session; var visit = sCoop.Visit; var share = sCoop.Share; var deaths = ShortDeath.Deaths; var told = 0; Action<DeadBody, Death> hears = (dead, death) => told++; sCoop.Dead.Fell += hears;
            Kill(); System.Threading.Thread.Sleep(seconds * 1000); var from = Now;
            yield return Until(6, () => ShortDeath.Deaths > deaths); var took = Now - from; var died = ShortDeath.Deaths > deaths;
            yield return Until(Dials.FreePlay.View + 5, () => !ShortDeath.Now && !sCoop.Dead.Watching); yield return Steps.Seconds(3); sCoop.Dead.Fell -= hears;
            var same = sCoop.Session == session && session != null && session.State == Link.Connected && sCoop.Visit == visit && sCoop.Share == share; yield return Until(5, () => sCoop.VisibleCount > 0);
            sSay("HANGS for " + seconds + " s, and is killed as it begins: dead " + died + " " + took.ToString("F1") + " s after it, " + (ShortDeath.Deaths - deaths) + " death(s), " + told + " body or bodies, alive again " + Injury.Living() + "; the same connection, ship and sharing " + same + ", others in the ship " + sCoop.VisibleCount + ", state " + State +
                Passed(died && ShortDeath.Deaths == deaths + 1 && told == 1 && Injury.Living() && same && sCoop.VisibleCount > 0 && State == GameSession.GameState.Gameplay));
        }

        // ---- The host changes the ship meanwhile: -Checks, joining

        public static IEnumerator Ships(Coop coop, string folder, Action<string> say)
        {
            Start(coop, folder, say); while (coop.Checks < 1) yield return null;
            foreach (var place in new[] { Place.Menu, Place.Shop, Place.Window, Place.Options })
            {
                yield return Until(30, () => State == GameSession.GameState.Gameplay && !Game.Loading); var visit = coop.Visit; var checks = coop.Checks; var left = Game.PausesLeft; yield return Enter(place); var there = State; var early = !Game.Loading && coop.Visit == visit;
                yield return Until(180, () => coop.Checks > checks && coop.ShipReady && !Game.Loading); var came = coop.Checks > checks && coop.Visit != visit; yield return Until(10, () => State == GameSession.GameState.Gameplay); yield return Steps.Seconds(1);
                var after = State; bool keys = Keys, away = RunsOn.Away, open = MenuOpen, shop = Shopping; yield return Shot("ship-" + place.ToString().ToLowerInvariant()); if (place == Place.Window) yield return Leave(place); else if (place == Place.Options) yield return Steps.Seconds(0.5f);
                sSay("NEW SHIP while this player is " + Named(place) + (early ? "" : " (the ship was already loading: NOTHING)") + ": state " + there + ", in it " + came + " in state " + after + ", away " + away + " with keys " + keys + ", menu open " + open + " (closed for them " + (Game.PausesLeft - left) + " time(s)), shop open " + shop + "; back " + State + " with keys " + Keys + ", time " + Time.timeScale +
                    Passed(early && there == Of(place) && came && after == GameSession.GameState.Gameplay && !open && !shop && keys == (place != Place.Window) && away == (place == Place.Window) && State == GameSession.GameState.Gameplay && Keys && Time.timeScale == 1));
            }
        }

        // ---- The shift ends, and the next one starts: -Career

        static readonly Place[] sEnds = { Place.Menu, Place.Window, Place.Shop, Place.Options, Place.Dead };
        static int sTiers; static bool sCounts;
        static void OnTiers() { sTiers++; }

        // The shift's clock, so many seconds before its end. It is on afterwards, also in a career without a time limit.
        static void Soon(float seconds)
        {
            if (!Campaign.Clock(out var holder, out var clock)) { sSay("There is no clock. RESULT FAIL"); return; }
            clock.Enabled = true; clock.TimerCountsUp = false; clock.MaxTime = 900f; clock.CurrentTime = seconds; clock.HasBeenTriggered = false; clock.StartTimer();
            World.DefaultGameObjectInjectionWorld.EntityManager.SetComponentData(holder, clock);
        }

        public static IEnumerator Career(Coop coop, bool host, string folder, Action<string> say)
        {
            Start(coop, folder, say);
            if (!sCounts) { sCounts = true; new Harmony("local.shipcoop.awaytest").Patch(AccessTools.Method(typeof(PostMissionScreen), "GrantTierRewards"), new HarmonyMethod(typeof(AwayTest), nameof(OnTiers))); }
            yield return OverItsOptions();
            for (var shift = 1; shift <= sEnds.Length; shift++)
            {
                var place = sEnds[shift - 1]; var tiers = sTiers;
                if (host) yield return CareerTest.Salvage(coop, 4, say);
                yield return Steps.Seconds(host ? 15 : 3);   // the guest has to be there before the host's shift ends
                var had = CareerTest.Credits; yield return Ends(place, host);   // the pay is there as soon as the end screen is
                Drawn(shift, host);
                yield return CareerTest.EndAndGoHome(coop, folder, 2 * shift, shift, -1, say, had);
                say("REWARDS of shift " + shift + ", which ended while this player was " + Named(place) + ": given out " + (sTiers - tiers) + " time(s)" + Passed(sTiers == tiers + 1));
                if (shift == sEnds.Length) yield break;
                if (host) yield return Leads(coop, shift + 1, folder); else yield return Follows(coop, shift + 1, folder);
                yield return Key(shift + 1, "after one that ended while this player was " + Named(place));
            }
        }

        // A question that the game still asks, such as whether to claim a ship.
        static PromptPopup Asked => Resources.FindObjectsOfTypeAll<PromptPopup>().FirstOrDefault(p => p.gameObject.scene.IsValid() && p.IsSpawned);
        static bool Blocked => ActionBlockerService.Instance.IsBlockingAnyAndAllActions();

        // What a guest still has open in the Hab as the host starts the next shift: the pause menu, another window, both another window and a question, and the menu's options. The game takes a question away by itself, but not in another window.
        static IEnumerator Follows(Coop coop, int shift, string folder)
        {
            var place = shift == 2 ? Place.Menu : shift == 5 ? Place.Options : Place.Window; var what = Named(place); int left = Game.PausesLeft, hidden = Game.PromptsHidden; var asks = false;
            if (shift == 4)
            {
                var exit = CrewTest.InScene<ExitHabController>(); if (exit != null) ((PromptPopupSender)AccessTools.Field(typeof(ExitHabController), "m_ExitHabPopup").GetValue(exit)).Show();
                yield return Until(2, () => Asked != null); asks = Asked != null; what += asks ? ", asked whether to leave the Hab," : ", but asked nothing by the game,";
            }
            yield return Enter(place); var early = Campaign.InHab && !Game.Loading && Campaign.News != null && Campaign.News.State != ShiftState.Working; sSay("In the Hab " + what + " state " + State); yield return Shot("hab-" + shift);
            yield return CareerTest.NextShift(coop, false, shift, folder, sSay);
            yield return Steps.Seconds(1); var after = State; bool open = MenuOpen, asked = Asked != null; if (place == Place.Window) yield return Leave(place); yield return Shot("started-" + shift);
            sSay("THE NEXT SHIFT STARTS while this player is " + what + " in the Hab" + (early ? "" : " (it had already started: NOTHING)") + ": state " + after + ", menu open " + open + " (closed for them " + (Game.PausesLeft - left) + " time(s)), a question open " + asked + " (closed for them " + (Game.PromptsHidden - hidden) + "), back " + State + " with keys " + Keys + ", all blocked " + Blocked + ", time " + Time.timeScale +
                (shift == 4 && !asks ? ". RESULT SKIP" : Passed(early && after == GameSession.GameState.Gameplay && !open && !asked && (place == Place.Window || Game.PausesLeft == left + 1) && (shift != 4 || Game.PromptsHidden > hidden) && State == GameSession.GameState.Gameplay && Keys && !Blocked && Time.timeScale == 1)));
        }

        static readonly Dictionary<int, float> sScreen = new Dictionary<int, float>();   // by shift: seconds from the end of the countdown until the game's loading screen is there

        // What the host still has open in the Hab as the countdown ends: the pause menu; then the question about another ship than the one they claimed, in another window; then nothing, to compare with.
        static IEnumerator Leads(Coop coop, int shift, string folder)
        {
            yield return Steps.Seconds(10);   // the guest gets home too
            int left = Game.PausesLeft, hidden = Game.PromptsHidden, began = HabCrew.Started; ShipPreview ship = null, other = null; var what = "nothing open"; var asks = false; Func<bool> counts = () => HabCrew.Now != null && HabCrew.Now.Left > 0;
            if (shift == 3)
            {
                yield return CrewTest.ToTheBoard(folder, sSay); ship = CrewTest.Pick(); yield return CrewTest.Press("ClaimNewShipButtonClicked", sSay);
                yield return Steps.Seconds(1); yield return CrewTest.Reopen(ship, sSay); CrewScreens.Line.Hold();   // claiming it made the host ready, and START SHIFT starts without the guest
                yield return Until(3, () => counts() && Asked == null); other = CrewTest.Pick(ship);   // the board takes no second question before the first one is gone
                if (other != null) { AccessTools.Method(typeof(JobBoardScreenController), "ClaimNewShipButtonClicked").Invoke(CrewTest.InScene<JobBoardScreenController>(), null); yield return Until(2, () => Asked != null); asks = Asked != null; }
                what = ship.ShipName + " claimed, " + (other == null ? "no other ship there" : (asks ? "" : "not ") + "asked about " + other.ShipName) + ", and another window in front";
            }
            else { CareerTest.StartShift(); yield return Until(3, counts); }
            if (shift == 2) { what = "the pause menu open"; yield return Enter(Place.Menu); } else if (shift == 3) yield return Enter(Place.Window);
            var there = State; var counted = counts() && HabCrew.Started == began; var next = HabCrew.Now == null ? "" : HabCrew.Now.Ship; var money = CareerTest.Money(); yield return Shot("hab-" + shift);

            // What the player sees then. The other tests have the loading screen off, as nobody is there to press its key. So here it is on until it comes, and is taken away once the ship is loaded, as Game.Uncover does it.
            var loader = SceneLoader.Instance; loader.LoadScreenToggleEnabled = true; yield return Until(15, () => HabCrew.Started > began); var from = Now; float screen = -1, gone = -1, black = -1; var views = "";
            while (gone < 0 && !CareerTest.Working && Now - from < 30)
            {
                if (screen < 0 && loader.LoadScreenVisible) { screen = Now - from; loader.LoadScreenToggleEnabled = false; }
                if (CrewTest.InScene<HabScreenController>() == null) gone = Now - from;   // looked at last: both may come in one frame
                if (screen < 0 && black < 0 && CrewTest.Black()) black = Now - from;
                if (screen < 0 && views == "" && Now - from > 0.4f) { views = string.Join(", ", CrewTest.Views()); ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "away-left-" + shift + ".png")); }
                yield return null;
            }
            loader.LoadScreenToggleEnabled = false; yield return CareerTest.Until(() => CareerTest.Working, 120, "shift " + shift); if (loader.LoadScreenVisible) loader.HideLoadScreen(); yield return Steps.Seconds(2); sScreen[shift] = screen;
            var after = State; bool open = MenuOpen, asked = Asked != null; if (shift == 3) yield return Leave(Place.Window); yield return Shot("started-" + shift);
            var bay = ModuleService.Instance; Func<ShipPreview, ShipPreview, bool> same = (a, b) => a != null && b != null && HabCrew.KeyOf(a) == HabCrew.KeyOf(b);
            sSay("THE HOST'S COUNTDOWN ENDS with " + what + ": state " + there + ", for " + next + "; started " + (HabCrew.Started - began) + " time(s), the loading screen after " + screen.ToString("F1") + " s, the Hab gone after " + gone.ToString("F1") + " s, its black after " + black.ToString("F1") + " s" + (views == "" ? "" : " (screens then: " + views + ")") + "; then state " + after + ", menu open " + open + " (closed for them " + (Game.PausesLeft - left) + " time(s)), a question open " + asked + " (closed for them " +
                (Game.PromptsHidden - hidden) + "), in the bay " + (bay.CurrentShipPreview == null ? "nothing" : bay.CurrentShipPreview.ShipName) + ", next " + (bay.NextShipPreview == null ? "nothing" : bay.NextShipPreview.ShipName) + ", money " + money + " before and " + CareerTest.Money() + " after; back " + State + " with keys " + Keys + ", all blocked " + Blocked + ", time " + Time.timeScale +
                Passed(counted && HabCrew.Started == began + 1 && screen >= 0 && (gone < 0 || screen <= gone) && after == GameSession.GameState.Gameplay && !open && !asked && State == GameSession.GameState.Gameplay && Keys && !Blocked && Time.timeScale == 1 && (shift != 2 || (there == GameSession.GameState.Paused && Game.PausesLeft == left + 1)) &&
                    (shift != 3 || (asks && Game.PromptsHidden > hidden && same(bay.CurrentShipPreview, ship) && !same(bay.NextShipPreview, other)))));
            // For another ship the game puts up its loading screen at once. Back to the same ship it leaves its fade some time first, and that is to be as without the menu.
            if (shift == 4)
                sSay("THE LOADING SCREEN COMES for another ship, with a question open, after " + sScreen[3].ToString("F1") + " s; back to the same ship, with the menu open after " + sScreen[2].ToString("F1") + " s and with nothing open after " + sScreen[4].ToString("F1") + " s. The game leaves its fade " + (PauseMenuController.Instance == null ? -1 : PauseMenuController.Instance.QuitFromHabFadeTime).ToString("F1") + " s" +
                    Passed(sScreen[3] >= 0 && sScreen[3] < 1 && sScreen[2] >= 0 && sScreen[4] >= 0 && Mathf.Abs(sScreen[2] - sScreen[4]) < 0.5f));
            yield return CareerTest.Until(() => coop.VisibleCount > 0, 60, "the other player"); yield return Steps.Seconds(3);
        }

        // A guest has just lost their last life as the host ends the shift: they stay on that screen, and nothing saves the career that the game has deleted. Only the screen's mark is set here, so that
        // nothing really is deleted, and only after the game has done what it does a moment after a death, which goes by that mark too. Afterwards it is an ordinary death again, and the end of the shift is
        // heard once more.
        static IEnumerator LastLife()
        {
            var last = AccessTools.Field(typeof(GameOverMessageController), "mIsLastDeath"); var pages = Resources.FindObjectsOfTypeAll<GameOverMessageController>().Where(p => p.gameObject.scene.IsValid()).ToArray();
            var done = AccessTools.Field(typeof(GameOverMessageController), "mDeathEventsCalled"); yield return Until(12, () => pages.Any(p => (bool)done.GetValue(p)));
            if (!pages.Any(p => (bool)done.GetValue(p))) { sSay("THE LAST LIFE: the game didn't get as far with this death in 12 s, state " + State + ". RESULT SKIP"); yield break; }
            foreach (var page in pages) last.SetValue(page, true);
            var file = SaveFile.MakePlayerProfileFilePath(CareerTest.Profile.ProfileName); var there = File.Exists(file); var written = File.GetLastWriteTimeUtc(file);
            yield return Until(150, () => Campaign.News != null && Campaign.News.State == ShiftState.Ended); var ended = Campaign.News != null && Campaign.News.State == ShiftState.Ended; yield return Steps.Seconds(8);   // the end waits up to 5 s for what was salvaged last
            var stays = State; var known = RunsOn.LastLife; var saved = File.GetLastWriteTimeUtc(file) != written; var screen = Resources.FindObjectsOfTypeAll<PostMissionScreen>().Any(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled); yield return Shot("last-life");
            sSay("THE LAST LIFE is lost as the host ends the shift: ended " + ended + ", 8 s later state " + stays + ", known as the last one " + known + ", end screen there " + screen + ", the career's file there " + there + " and written meanwhile " + saved +
                Passed(ended && stays == GameSession.GameState.GameOver && known && !screen && there && !saved));
            foreach (var page in pages) last.SetValue(page, false);
            Campaign.EndOnceMore();
        }

        static class Page   // what the end screen shows above the breakdown
        {
            public static readonly Private<SalvageIndicatorController, SalvageIndicatorController.ContainingScreen> On = new("m_ContainingScreen");
            public static readonly Private<SalvageIndicatorController, TMPro.TextMeshProUGUI> Salvaged = new("m_SalvagedValueText"), Destroyed = new("m_DestroyedValueText");
            public static readonly Private<SalvageIndicatorController, SalvageBarController>[] SalvagedBars = { new("m_InnerBarSalvagedNew"), new("m_InnerBarSalvagedThisSession"), new("m_InnerBarSalvagedPreviously") };
            public static readonly Private<SalvageIndicatorController, SalvageBarController>[] DestroyedBars = { new("m_InnerBarDestroyedNew"), new("m_InnerBarDestroyedThisSession"), new("m_InnerBarDestroyedPreviously") };
            public static readonly Private<SalvageBarController, UnityEngine.UI.Image> Image = new("m_ImageToFill");
        }

        // The end screen says of the ship what the host has: the words and the bars that a player sees, as the number behind them was right when they weren't. A guest's are held against the news that ended the
        // shift, the host's own against their ship. The bars lie over each other, so the longest one is what shows.
        static void Drawn(int shift, bool host)
        {
            var bars = Resources.FindObjectsOfTypeAll<SalvageIndicatorController>().FirstOrDefault(b => b.gameObject.scene.IsValid() && b.isActiveAndEnabled && Page.On.Of(b) == SalvageIndicatorController.ContainingScreen.PostMission);
            var news = Campaign.Told(); var ship = World.DefaultGameObjectInjectionWorld.EntityManager.GetComponentData<ShipCurrentSalvageProgress>(ModuleService.Instance.CurrentManifest);
            if (bars == null || (!host && news == null)) { sSay("THE SHIP'S NUMBERS on the end screen of shift " + shift + ": the screen has its bar " + (bars != null) + ", news of the shift " + (news != null) + ". RESULT FAIL"); return; }
            Func<TMPro.TextMeshProUGUI, float> read = text => float.TryParse(new string(text.text.Where(char.IsDigit).ToArray()), out var number) ? number : -1;
            Func<Private<SalvageIndicatorController, SalvageBarController>[], float> length = all => all.Max(one => Page.Image.Of(one.Of(bars)).fillAmount);
            float salvaged = host ? ship.CurrentSalvagedCreditValue : news.Salvaged, destroyed = host ? ship.CurrentDestroyedCreditValue : news.Destroyed, green = length(Page.SalvagedBars), red = length(Page.DestroyedBars);
            Func<float, float, float, bool> same = (words, bar, right) => Mathf.Abs(words - right) <= 1 && Mathf.Abs(bar - right / ship.TotalCreditValue) < 0.002f;
            sSay("THE SHIP'S NUMBERS on the end screen of shift " + shift + ": salvaged " + Page.Salvaged.Of(bars).text + ", bar " + green.ToString("P2") + ", destroyed " + Page.Destroyed.Of(bars).text + ", bar " + red.ToString("P2") + ". The host's: " + salvaged.ToString("N0") + " and " + destroyed.ToString("N0") + " of " + ship.TotalCreditValue.ToString("N0") +
                Passed(ship.TotalCreditValue > 0 && same(read(Page.Salvaged.Of(bars)), green, salvaged) && same(read(Page.Destroyed.Of(bars)), red, destroyed)));
        }

        static IEnumerator Ends(Place place, bool host)
        {
            int left = Game.PausesLeft, clocks = RunsOn.Clocks, spares = RunsOn.Spares; if (host) Soon(10);
            yield return Enter(place); var there = State; var early = there != GameSession.GameState.GameComplete; if (place == Place.Dead && !host && early) yield return LastLife(); var from = Now;
            yield return Until(host ? 20 : 150, () => State == GameSession.GameState.GameComplete); var took = Now - from; var over = State; yield return Steps.Seconds(4); yield return Shot("end-" + place.ToString().ToLowerInvariant());
            var stays = State; if (place == Place.Window) { yield return Leave(place); yield return Steps.Seconds(4); }
            var screen = Resources.FindObjectsOfTypeAll<PostMissionScreen>().FirstOrDefault(s => s.gameObject.scene.IsValid());
            sSay("THE SHIFT ENDS while this player is " + Named(place) + (early ? "" : " (it was already over: NOTHING)") + ": state " + there + ", then " + over + " after " + took.ToString("F1") + " s, 4 s later " + stays + ", and back " + State + ". Menu open " + MenuOpen + " (closed for them " + (Game.PausesLeft - left) + " time(s)), shop open " + Shopping +
                ", clock started again " + (RunsOn.Clocks - clocks) + " time(s), death screen closed for them " + (RunsOn.Spares - spares) + " time(s), end screen there " + (screen != null && screen.isActiveAndEnabled) +
                Passed(early && there == Of(place) && over == GameSession.GameState.GameComplete && stays == over && State == over && !MenuOpen && screen != null && screen.isActiveAndEnabled && RunsOn.Spares == spares + (place == Place.Dead ? 1 : 0) && (!host || (took < 13 && ((Of(place) != GameSession.GameState.Paused && place != Place.Dead) || RunsOn.Clocks > clocks)))));
        }
    }
}
