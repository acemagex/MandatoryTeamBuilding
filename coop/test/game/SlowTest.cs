// Test only (-Career -Slow): a guest who is still on the end screen of the last shift when the host starts the next one (B-036).
// Hosting: the stand-in player says so, and the host is asked before anything counts down. Joining: this player never leaves the end
// screens of the second and third shift by themselves; the host's next shift has to fetch them.
using System;
using System.Collections;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class SlowTest
    {
        public static bool On;   // slow=1 in the plan
        const int Pictures = 30;

        static void Say(Action<string> say, string what, bool ok) { say(what + ". RESULT " + (ok ? "PASS" : "FAIL")); }
        static double Left { get { return HabCrew.Now == null ? -1 : HabCrew.Now.Left; } }
        static bool Going { get { return !Campaign.InHab || Game.Loading || CareerTest.Working; } }
        static bool Box { get { return CrewScreens.Ask.Up; } }   // the game's question box with our words (CrewAsk.cs)
        static string Now { get { return "asked " + HabCrew.Asking + ", the question box " + Box + ", away " + (HabCrew.Now == null ? "?" : string.Join(",", HabCrew.Now.Away.Select(i => i.ToString()).ToArray())) + ", left " + Left.ToString("F1") + ", still in the Hab " + !Going; } }

        // The stand-in player never comes home in the host's first and third stay in the Hab, and after 75 s in the second. In the first two the host is at the
        // job board, holds START SHIFT there and has the question box. In the third the start comes from elsewhere in the Hab, where that box can't be seen.
        public static IEnumerator Host(Coop coop, int shift, string folder, Action<string> say)
        {
            yield return CareerTest.Until(() => HabCrew.Shown && HabCrew.Now.Away.Length > 0, 30, "the other player being on the end screen");
            yield return Steps.Seconds(2);
            var board = shift < 4;
            if (board) { yield return CrewTest.ToTheBoard(folder, say); CrewScreens.Line.Hold(); } else CareerTest.StartShift();
            yield return Steps.Seconds(2);
            Say(say, "Pressed Start with a player still on the end screen: " + Now, HabCrew.Asking && Box == board && Left < 0 && !Going);
            CareerTest.Shot(folder, Pictures + shift);
            yield return Steps.Seconds(1);
            if (shift == 2)
            {
                var box = CrewTest.Prompt(); if (box != null) box.Decline();
                yield return Steps.Seconds(2);
                Say(say, "Chose to wait: " + Now + ", any question open " + (CrewTest.Prompt() != null), !HabCrew.Asking && !Box && CrewTest.Prompt() == null && Left < 0 && !Going);
                CrewScreens.Line.Hold();
                yield return Steps.Seconds(12);
                Say(say, "Asked again, and no answer: " + Now, HabCrew.Asking && Box && Left < 0 && !Going);
            }
            if (shift == 3)
            {
                yield return CareerTest.Until(() => !HabCrew.Asking || Going, 60, "the other player coming home");
                yield return Steps.Seconds(1);
                Say(say, "They came home, so it counts down: " + Now, !HabCrew.Asking && !Box && Left > 6 && !HabCrew.Now.Auto && !Going);
            }
            else
            {
                var box = CrewTest.Prompt(); if (shift != 2) CareerTest.StartShift(); else if (box != null) box.Confirm();
                yield return Steps.Seconds(1);
                Say(say, (shift == 2 ? "Said to start anyway: " : "Pressed Start again: ") + Now, !HabCrew.Asking && !Box && Left > 6 && !Going);
            }
            CareerTest.Shot(folder, Pictures + 3 + shift);
            var from = Time.realtimeSinceStartup;
            yield return CareerTest.Until(() => Going, 30, "the shift starting after the countdown");
            Say(say, "The shift started after " + (Time.realtimeSinceStartup - from).ToString("F0") + " s more", Time.realtimeSinceStartup - from > 5);
        }


        // So that the end of the second shift promotes this player, on the way out.
        public static void AlmostPromoted(Action<string> say)
        {
            var profile = PlayerProfileService.Instance.Profile;
            var needed = Main.Instance.MainSettings.CertificationSettings.CertificationLevelAssets[profile.CurrentCertificationRank - 1].Data.RequiredXP;
            var set = AccessTools.PropertySetter(typeof(PlayerXPTracker), "CurrentXP");
            say("Rank " + profile.CurrentCertificationRank + " with " + profile.XPTracker.CurrentXP + " XP, a promotion needs " + needed);
            set.Invoke(profile.XPTracker, new object[] { needed - 0.01f });
            profile.XPTracker.BonusXPEntries.Add(1);   // what this test salvages is too little to earn any
        }

        // After shift 3 the rows of the team are looked at too, while the host waits.
        public static IEnumerator Guest(int shift, PostMissionScreen screen, string folder, Action<string> say)
        {
            if (shift == 3) yield return TeamTest.Look(false, shift, say);
            var rank = PlayerProfileService.Instance.Profile.CurrentCertificationRank;
            var paid = CareerTest.Credits; var fees = Campaign.FeesTaken; var opened = TeamScreen.Opened; var before = Campaign.TakenAlong;
            say("Stays on the end screen, the team in the breakdown " + TeamScreen.Open + ", tells the host so " + HabCrew.SaysAway);
            var told = false; var keys = Campaign.HabKeys; var rankUp = PlayerProfileService.Instance.Profile.XPTracker.RequiresLevelUp() ? 1 : 0;
            SceneLoader.Instance.LoadScreenToggleEnabled = true;   // as in a real game: the loading screens wait for a key
            yield return CareerTest.Until(() => { told |= HabCrew.SaysAway; return Campaign.TakenAlong > before || GameSession.CurrentGameState != GameSession.GameState.GameComplete; }, 180, "the host's next shift");
            CareerTest.Shot(folder, Pictures + shift);
            Say(say, "The host is in shift " + (Campaign.News == null ? "?" : Campaign.News.Number.ToString()) + ": taken along " + (Campaign.TakenAlong > before) + ", had told the host " + told, Campaign.TakenAlong == before + 1 && told);
            var from = Time.realtimeSinceStartup;
            // Only the bay's own loading screen is left to the player, as at every start of a shift.
            var pressed = 0;
            yield return CareerTest.Until(() => { if (GameSession.CurrentGameState == GameSession.GameState.LoadingComplete && Game.Scene != SceneLoader.SceneType.Hab) { pressed++; Game.PressAnyKey(); } return CareerTest.Working; }, 120, "being in the next shift");
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            Say(say, "The Hab's loading screen was pressed on for them " + (Campaign.HabKeys - keys) + " time, the bay's by the player " + pressed, Campaign.HabKeys == keys + 1);
            yield return Steps.Seconds(2);
            Say(say, "In the host's shift after " + (Time.realtimeSinceStartup - from).ToString("F0") + " s: working " + CareerTest.Working + ", credits then " + paid.ToString("N0") + " and now " + CareerTest.Credits.ToString("N0") + ", rank " + rank + " and now " + PlayerProfileService.Instance.Profile.CurrentCertificationRank + " (a promotion was due: " + rankUp + ")" + ", time scale " + Time.timeScale + ", rows of the team made again " + (TeamScreen.Opened - opened), CareerTest.Working && (shift != 2 || rankUp == 1) && Math.Abs(CareerTest.Credits - (paid - Campaign.FeesLast)) < 1 && PlayerProfileService.Instance.Profile.CurrentCertificationRank == rank + rankUp && Time.timeScale == 1 && TeamScreen.Opened == opened && !TeamScreen.Open);
            Say(say, "The last shift's fees were charged on the way: " + (Campaign.FeesTaken - fees) + " time, " + Campaign.FeesLast.ToString("N0") + ", still due " + PlayerProfileService.Instance.Profile.HasPendingShiftExpenses, Campaign.FeesTaken == fees + 1 && Campaign.FeesLast > 0 && !PlayerProfileService.Instance.Profile.HasPendingShiftExpenses);
            CareerTest.Shot(folder, Pictures + 3 + shift);
            yield return Steps.Seconds(1);
        }
    }
}
