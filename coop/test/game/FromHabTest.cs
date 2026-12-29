// Test only (-Career -Role join -Resume -Kept fromhab). This player sits in the Hab of their own career, with a half-finished ship of their own in the bay,
// and joins a host who is at work. Such a guest once saw nothing of the crew at all. The stand-in's part is in test\HostsHab.cs.
//   1. The job board shows the crew at once, also while the host is at work, and nobody is taken anywhere.
//   2. The host comes home: their ships are on the board. READY and UNREADY reach the host, and still nobody is taken anywhere.
//   3. READY again, and the host too: this player is in the host's shift when it begins.
//   4. They leave it over the main menu for their own career again. The host is at work, and READY takes them back at once.
//   5. The host is at home with that ship, and this player joins anew from the main menu, which puts them into its Hab: cards, READY and UNREADY there.
//   6. A scene of the story begins for them, put there as the Hab does it (SetAfterShiftHabMode). The host sees IN A CALL and starts anyway. They are
//      taken along out of the scene: it is over, it isn't counted as seen, and their keys work.
// Their own ship has to stay what it was the whole time. A guest was in 5 twice, and saw no crew there either.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.Playables;

namespace ShipCoop
{
    static class FromHabTest
    {
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        static void Check(bool ok, string what) { if (!ok) throw new Exception("Test from their own Hab: " + what); }
        static bool Home(Coop coop) { return Campaign.InHab && !Game.Loading && coop.Visit == 0; }
        static bool Theirs(Coop coop) { return Campaign.InHab && !Game.Loading && coop.Visit != 0 && coop.Level != null && coop.Level.Visit == coop.Visit; }   // the Hab of the host's ship
        static bool Heard(Coop coop, bool ready) { return HabCrew.Now != null && HabCrew.Now.Ready.Contains(coop.Session.Me) == ready; }

        static string Now(Coop coop)
        {
            var asked = CrewTest.Prompt();
            return "the button " + CrewTest.Button() + ", the line " + CrewScreens.Line.Says + ", the cards " + CrewScreens.Cards.Says + ", our panel " + HabCrew.Panel + ", the host's ships on the board " + ShipBoard.Ships
                + ", a question " + (asked == null ? "none" : asked.name) + ", in their own Hab " + Home(coop) + ", in the Hab of the host's ship " + Theirs(coop) + ", in a call " + HabCrew.InCall + ", READY said " + HabCrew.SaysReady + ", comes along " + HabCrew.Comes;
        }

        // On the game's own screens, whole, with nothing in the way. button: what the big one has to say.
        static bool Seen(Coop coop, string button, string host, string line, bool theirs = false, string mine = null)
        {
            return (theirs ? Theirs(coop) : Home(coop)) && CrewScreens.Shown && !HabCrew.Panel && CrewTest.Prompt() == null && CrewTest.Button() == button && CrewScreens.Line.Says.EndsWith(line)
                && CrewScreens.Cards.Says.Split(';').Length == 2 && CrewScreens.Cards.Says.Contains(" " + host + " HOST") && CrewScreens.Cards.Says.Contains((mine ?? (button == "READY" ? " NOT READY" : " READY")) + " YOU");
        }

        static string Bay() { var ship = ModuleService.Instance == null ? null : ModuleService.Instance.CurrentShipPreview; return ship == null ? "nothing" : ship.ShipName + " (" + ship.Seed + ")"; }

        static IEnumerator Career(Action<string> say)
        {
            yield return CareerTest.Load(true, 1, say);
            yield return CareerTest.Until(() => Campaign.InHab && !Game.Loading, 60, "the Hab of their own career");
            yield return Steps.Seconds(5);
        }

        static IEnumerator Shot(string folder, int number) { CareerTest.Shot(folder, number); yield return Steps.Seconds(1); }
        static void Tell(Coop coop, string word) { coop.Session.Send(Msg.Chat, new Chat { Text = word }.ToBytes()); }

        // Into the host's shift. The way there goes over a loading screen, so it takes a while.
        static IEnumerator There(Coop coop, string how, Action<string> say)
        {
            yield return CareerTest.Until(() => coop.ShipReady && coop.Visit != 0 && CareerTest.Working && !Game.Loading, 240, how);
            yield return Steps.Seconds(5);
            say(how.ToUpperInvariant() + ": in the host's ship " + (coop.Level != null && coop.Level.Visit == coop.Visit) + ", tied to the host's shift " + Campaign.Following + ", counted as one of their own " + Keeping.Own(coop.Visit) + ", at work " + CareerTest.Working + ", still coming along " + HabCrew.Comes
                + Verdict(coop.Level != null && coop.Level.Visit == coop.Visit && Campaign.Following && !Keeping.Own(coop.Visit) && CareerTest.Working && !HabCrew.Comes));   // for one of their own nothing of the host's would be paid
        }

        // One with voices and music that go on by themselves, wherever this player is meanwhile.
        const string Longest = "AfterShift_CMP_13_01_CrewCommiserates";

        static int TimesSeen(HabAfterShiftAsset scene) { return scene.SceneWatchedPAT != null && CareerTest.Profile.PlayerActionTrackerHistory.TryGetValue(scene.SceneWatchedPAT, out var times) ? times : 0; }
        static int Playing() { return Resources.FindObjectsOfTypeAll<PlayableDirector>().Count(d => d.gameObject.scene.IsValid() && d.name.StartsWith("After Shift Director") && d.state == PlayState.Playing); }

        static IEnumerator Scene(Coop coop, string folder, Action<string> say)
        {
            var hab = CrewTest.InScene<Hab3DController>(); var scene = Resources.FindObjectsOfTypeAll<HabAfterShiftAsset>().FirstOrDefault(s => s.name == Longest);
            Check(hab != null && scene != null, "this Hab has no scene " + Longest);
            hab.SetAfterShiftHabMode(scene); hab.EnableGlobalStartShiftButton(false); hab.TryStartAfterShiftSequence();
            yield return Steps.Seconds(4);
            var seen = TimesSeen(scene); var plays = Playing();
            // The game opens no screen until it is over, but the job board that this test comes from stays open (run 237, 27 December 2026), so the cards can be looked at.
            say("IN A SCENE of the story: the host has it " + HabCrew.Now.Calls.Contains(coop.Session.Me) + ", scenes that play " + plays + ", the job board still open " + CrewScreens.Board.Open + ", " + Now(coop)
                + Verdict(HabCrew.InCall && HabCrew.Now.Calls.Contains(coop.Session.Me) && plays == 1 && Seen(coop, "READY", "NOT READY", "0 OF 2 READY", true, " IN A CALL")));
            yield return Shot(folder, 8);
            Tell(coop, "anyway");
            yield return CareerTest.Until(() => HabCrew.Now != null && HabCrew.Now.Left >= 0, 10, "the countdown");
            say("The host starts anyway: told " + coop.TellingOf("out of this call") + ", " + Now(coop) + Verdict(coop.TellingOf("out of this call") && HabCrew.InCall));
            yield return CareerTest.Until(() => HabCrew.Now != null && HabCrew.Now.Round == 0, 20, "the end of the countdown");
            yield return There(coop, "taken along out of the scene", say);
            var keys = ActionBlockerService.Instance; bool all = keys.IsBlockingAnyAndAllActions(), pause = keys.IsActionBlocked(LynxControls.ActionSetAndId.FromEnum(FrontEndActions.FrontEndActionSet.Pause));
            say("AT WORK out of the scene: scenes that play " + Playing() + ", counted as seen " + (TimesSeen(scene) - seen) + " time(s), all keys blocked " + all + ", the pause key blocked " + pause + ", still in a call " + HabCrew.InCall
                + Verdict(Playing() == 0 && TimesSeen(scene) == seen && !all && !pause && !HabCrew.InCall));
            yield return Shot(folder, 9);
        }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            Harm.TestOff = () => true;
            var file = CareerTest.Profile.ShipInProgressFileName();
            Check(File.Exists(file), "this career has no ship of its own");
            yield return Career(say);
            var bay = Bay();
            // Not Home: alone, their own ship has a number too, so that they can host with it later.
            say("In the Hab of their own career, with nobody connected " + (coop.Session == null) + ", state " + GameSession.CurrentGameState + ", the crew is asked for " + (HabCrew.Look() != null) + ". In the bay: " + bay
                + Verdict(Campaign.InHab && !Game.Loading && GameSession.CurrentGameState == GameSession.GameState.Hab && coop.Session == null && bay != "nothing" && HabCrew.Look() == null));
            coop.Connect(false, "127.0.0.1");
            yield return CareerTest.Until(() => coop.Connected && coop.Level != null && HabCrew.Now != null, 60, "joining");
            yield return Steps.Seconds(1);
            bool board = coop.TellingOf("Get ready on the job board to go along"), menu = coop.TellingOf("Go to the main menu to join");
            say("On joining they are sent to the job board " + board + ", to the main menu " + menu + Verdict(board && !menu));
            yield return CrewTest.ToTheBoard(folder, say);
            yield return Steps.Seconds(2);

            // ---- 1
            say("JOINED, with the host at work: " + Now(coop) + ", texts that can't be seen: " + CrewTest.Unseen() + Verdict(Seen(coop, "READY", "AT WORK", "READY TAKES YOU TO THE HOST") && CrewTest.Unseen() == "nothing"));
            yield return Shot(folder, 1);

            // ---- 2
            Tell(coop, "home");
            yield return CareerTest.Until(() => HabCrew.Now != null && HabCrew.Now.Round != 0 && ShipBoard.Ships > 0, 30, "the host in the Hab, and their ships");
            yield return Steps.Seconds(2);
            var ships = HabCrew.Now.Offers.Length;
            say("THE HOST CAME HOME with " + ships + " ships: " + Now(coop) + Verdict(Seen(coop, "READY", "NOT READY", "0 OF 2 READY") && ShipBoard.Ships > 0 && ships > 0));
            yield return Shot(folder, 2);

            CrewTest.Push("ContinueShipButtonClicked");
            yield return Steps.Seconds(4);
            say("PRESSED READY: the host has it " + Heard(coop, true) + ", " + Now(coop) + Verdict(Heard(coop, true) && HabCrew.SaysReady && HabCrew.Comes && Seen(coop, "UNREADY", "NOT READY", "1 OF 2 READY")));
            yield return Shot(folder, 3);
            CrewTest.Push("ContinueShipButtonClicked");
            yield return Steps.Seconds(4);
            say("PRESSED UNREADY: the host has it " + Heard(coop, false) + ", " + Now(coop) + Verdict(Heard(coop, false) && !HabCrew.SaysReady && !HabCrew.Comes && Seen(coop, "READY", "NOT READY", "0 OF 2 READY")));

            // ---- 3
            CrewTest.Push("ContinueShipButtonClicked");
            yield return CareerTest.Until(() => Heard(coop, true), 10, "the host hearing READY once more");
            Tell(coop, "ready");
            yield return CareerTest.Until(() => HabCrew.Now != null && HabCrew.Now.Left >= 0, 10, "the countdown");
            say("BOTH READY: " + Now(coop) + Verdict(Home(coop) && CrewScreens.Line.Says.StartsWith("SHIFT STARTS IN ")));
            yield return Shot(folder, 4);
            yield return CareerTest.Until(() => HabCrew.Now != null && HabCrew.Now.Round == 0, 15, "the end of the countdown");
            yield return Steps.Seconds(2);
            say("The host is on their way, and their shift hasn't begun: still in their own Hab " + Home(coop) + ", comes along " + HabCrew.Comes + Verdict(Home(coop) && HabCrew.Comes));
            yield return There(coop, "came along", say);
            yield return Shot(folder, 5);
            // On the way out of its Hab the game may have saved the career's own ship once more, so that is what has to stay from now on. Whether it is the same ship shows in the bay.
            Check(File.Exists(file), "the career's own ship is gone");
            var own = File.ReadAllBytes(file);

            // ---- 4
            yield return KeepTest.ToMenu();
            say("At the main menu: the career's own ship as it was " + OwnShipTest.Holds(file, own) + ", copies " + OwnShipTest.Copies().Length + ", connected " + coop.Connected + ", the note " + coop.Note
                + Verdict(OwnShipTest.Holds(file, own) && OwnShipTest.Copies().Length == 0 && coop.Connected));
            yield return CoopPageTest.AfterShip(coop, folder, say);
            yield return CareerTest.Prepare(say);
            yield return Career(say);
            say("Back in their own career: in the bay " + Bay() + Verdict(Home(coop) && Bay() == bay));
            yield return CrewTest.ToTheBoard(folder, say);
            yield return Steps.Seconds(2);
            say("LEFT THE HOST'S SHIP, with the host at work in it: " + Now(coop) + Verdict(Seen(coop, "READY", "AT WORK", "READY TAKES YOU TO THE HOST")));
            yield return Shot(folder, 6);
            CrewTest.Push("ContinueShipButtonClicked");
            yield return There(coop, "went back", say);
            yield return KeepTest.ToMenu();
            say("At the main menu again: copies of the career's own ship " + OwnShipTest.Copies().Length + ", its file is there " + File.Exists(file) + Verdict(File.Exists(file) && OwnShipTest.Copies().Length == 0));
            yield return CareerTest.Prepare(say);
            yield return Career(say);
            say("Their own career at the end: in the bay " + Bay() + Verdict(Home(coop) && Bay() == bay));

            // ---- 5
            yield return KeepTest.ToMenu();
            Tell(coop, "home");
            yield return CareerTest.Until(() => HabCrew.Now != null && HabCrew.Now.Round != 0, 10, "the host at home once more");
            coop.Disconnect();
            yield return CareerTest.Prepare(say);
            coop.Connect(false, "127.0.0.1");
            yield return CareerTest.Until(() => coop.Connected && coop.Level != null, 60, "joining again (is the host still there?)");
            yield return CareerTest.Until(() => Theirs(coop) && HabCrew.Now != null && HabCrew.Now.Round != 0 && Campaign.Following, 240, "the Hab of the host's ship");
            yield return Steps.Seconds(5);
            yield return CrewTest.ToTheBoard(folder, say);
            yield return Steps.Seconds(2);
            say("JOINED FROM THE MENU, with the host at home: " + Now(coop) + Verdict(Seen(coop, "READY", "NOT READY", "0 OF 2 READY", true) && ShipBoard.Ships > 0));
            yield return Shot(folder, 7);
            CrewTest.Push("ContinueShipButtonClicked");
            yield return Steps.Seconds(4);
            say("PRESSED READY in the Hab of the host's ship: the host has it " + Heard(coop, true) + ", " + Now(coop) + Verdict(Heard(coop, true) && Seen(coop, "UNREADY", "NOT READY", "1 OF 2 READY", true)));
            CrewTest.Push("ContinueShipButtonClicked");
            yield return Steps.Seconds(4);
            say("PRESSED UNREADY there: the host has it " + Heard(coop, false) + Verdict(Heard(coop, false) && !HabCrew.SaysReady));

            // ---- 6
            yield return CareerTest.Until(() => coop.ShipReady, 120, "the host's ship in the bay behind that Hab");   // no shift begins without it
            yield return Scene(coop, folder, say);
        }
    }
}
