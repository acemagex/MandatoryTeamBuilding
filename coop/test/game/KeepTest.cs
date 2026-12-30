// Unattended test of the pay a guest keeps when they don't finish the shift (Keeping.cs), in the career test's own career.
// Joins the shift that the last host run recorded. kept= in the plan:
//   quit      leave for the main menu in the middle, then open the career in the Hab, then come back and finish the same shift
//   crash     stop the game in the middle of the shift, as a crash would. Go on with "after"
//   crashend  the same on the end screen, before the career is saved
//   after     a new start of the game after one of those: the Hab, then back into the same shift
//   alone     the host is lost, this player salvages on alone and quits
//   disconnect  the same after pressing Disconnect
//   hostpay   the pay breaks on the host's PC: this player goes on with the host, ends the shift themselves and starts the next one
//   goals     finish the shift, go to the main menu, join the same ship again and finish it once more: only a salvage goal that is new pays its rewards then
//   disconnectend  after Disconnect they salvage on and end the shift themselves, instead of quitting. With -Resume the career has a ship of its own, which has to stay
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using CodeStage.AntiCheat.ObscuredTypes;
using HarmonyLib;
using UnityEngine;
using State = BBI.Unity.Game.GameSession.GameState;

namespace ShipCoop
{
    public static class KeepTest
    {
        static string OnDisk { get { return Path.Combine(CareerTest.Folder, Keeping.FileName); } }

        // As the next start of the game reads it.
        static double OwedOnDisk() { return new KeptPay(OnDisk).All.Sum(k => k.Owed); }
        static string Said(bool right) { return right ? " PASS" : " FAIL"; }
        static void Check(bool ok, string what) { if (!ok) throw new Exception("Kept pay test: " + what); }
        static Share Mine(Coop coop) { return Campaign.News == null ? null : Campaign.News.Mine(coop.LastMe, coop.LastName); }

        internal static IEnumerator ToMenu()
        {
            SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false);
            yield return Steps.Seconds(2);
            yield return CareerTest.Until(() => Game.AtMainMenu, 120, "the main menu");
            yield return Steps.Seconds(2);
        }

        // Past the end screen, to the Hab.
        // folder: with a picture of the loading screen as it asks for a key.
        internal static IEnumerator Home(string folder = null, int picture = 0)
        {
            if (folder != null) SceneLoader.Instance.LoadScreenToggleEnabled = true;
            AccessTools.Method(typeof(PostMissionScreen), "ContinueAndClosePostMission").Invoke(EndScreen, null);
            if (folder != null)
            {
                yield return CareerTest.Until(() => GameSession.CurrentGameState == GameSession.GameState.LoadingComplete || (Campaign.InHab && !Game.Loading), 120, "the Hab's loading screen");
                yield return Steps.Seconds(0.5f);
                CareerTest.Shot(folder, picture);
                yield return Steps.Seconds(0.5f);
            }
            // As a player does. The mod put their setting back after the host's ship, so the loading screen asks for a key, and the game counts as loading until then.
            yield return CareerTest.Until(() => { Game.PressAnyKey(); return Campaign.InHab && !Game.Loading; }, 120, "going home");
            SceneLoader.Instance.LoadScreenToggleEnabled = false;   // nobody is there to press it after the next ones
            yield return Steps.Seconds(8);
        }

        static PostMissionScreen EndScreen { get { return Resources.FindObjectsOfTypeAll<PostMissionScreen>().First(s => s.gameObject.scene.IsValid()); } }

        // Nobody says any more when the shift starts or ends, how long it is, or who earned what. The host's salvage still comes: only the pay broke there.
        static IEnumerator WithoutHostsPay(Coop coop, string folder, Action<string> say)
        {
            yield return CareerTest.Until(() => coop.HostIsWithout(FeatureId.Pay), 120, "the host's pay breaking");
            yield return Steps.Seconds(1);
            var told = coop.TellingOf("the pay isn't split until the next ship, and everyone starts and ends their own shift.");
            say("The host's pay broke: this player was told " + told + ", shares the ship " + (coop.Share != null && coop.Share.Follows) + ", tied to the host's shift " + Campaign.Following + Said(told && coop.Share != null && coop.Share.Follows && !Campaign.Following && CareerTest.Working));
            yield return CareerTest.Salvage(coop, 8, say);
            var last = -1.0; var since = Time.realtimeSinceStartup;   // once the host is done salvaging too, so that the screen pays what is counted here
            yield return CareerTest.Until(() => { var total = Campaign.Counted(); if (total != last) { last = total; since = Time.realtimeSinceStartup; } return Time.realtimeSinceStartup - since > 6; }, 120, "the end of the salvage");
            Check(CareerTest.Working, "the shift was over before the test could end it");
            // What a player tries after a message about an error. It changes nothing in what they have earned.
            double had = Math.Ceiling(Mine(coop).Pay), since2 = Campaign.Counted() - Campaign.CountedThen;
            coop.Disconnect();
            yield return Steps.Seconds(3);
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.HostIsWithout(FeatureId.Pay) && coop.ShipReady && coop.Share != null && coop.Share.Follows && coop.Share.CaughtUp && CareerTest.Working, 120, "joining again");
            yield return Steps.Seconds(5);
            var mine = Mine(coop);
            say("Joined again: " + (mine == null ? "nothing" : Math.Ceiling(mine.Pay).ToString("N0")) + " of " + had.ToString("N0") + " by the host's last news, and " + (Campaign.Counted() - Campaign.CountedThen).ToString("N0") + " of " + since2.ToString("N0") + " since"
                + Said(mine != null && Math.Ceiling(mine.Pay) == had && Math.Abs(Campaign.Counted() - Campaign.CountedThen - since2) < 1));
            Check(mine != null, "nothing is left of what this player earned with the host");
            double share = Math.Ceiling(Mine(coop).Pay), rest = Math.Ceiling(Campaign.Counted() - Campaign.CountedThen);
            say("Earned " + share.ToString("N0") + " by the host's last news, and " + rest.ToString("N0") + " was salvaged since" + Said(share >= 1 && rest >= 1));
            yield return End(coop, share + rest, folder, say);
        }

        // Home, with the host still there. Their next shift says nothing to this player, so Start has to work.
        static IEnumerator StartAgain(Coop coop, double first, Action<string> say)
        {
            say("In the Hab, waiting for the host " + Campaign.StartsWithHost + ", connected " + coop.Connected + Said(!Campaign.StartsWithHost && coop.Connected));
            CareerTest.StartShift();
            for (var until = Time.realtimeSinceStartup + 90; !CareerTest.Working && Time.realtimeSinceStartup < until; ) yield return null;
            yield return Steps.Seconds(5);
            say("Pressed Start: working " + CareerTest.Working + ", tied to the host's shift " + Campaign.Following + Said(CareerTest.Working && !Campaign.Following));
            if (!CareerTest.Working) yield break;
            // The second shift pays what was salvaged in it, and not the first one's again.
            CareerTest.SendToHab();
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 10, "ending the second shift");
            yield return Steps.Seconds(8);
            double paid = (double)(ObscuredDouble)AccessTools.Field(typeof(PostMissionScreen), "mValueEarned").GetValue(EndScreen), counted = Campaign.Counted();
            say("Ended the second shift: paid on screen " + paid.ToString("N0") + ", salvaged in it " + counted.ToString("N0") + ", the first one paid " + first.ToString("N0") + Said(first >= 1 && Math.Abs(paid - counted) < 1));
        }

        // The end screen pays what this player earned with the host and what they did alone after it, and the Hab nothing more.
        static IEnumerator End(Coop coop, double earned, string folder, Action<string> say)
        {
            var with = coop.Connected;   // the host is there, and only their pay is gone
            var before = CareerTest.Credits; var file = CareerTest.Profile.ShipInProgressFileName(); var own = File.Exists(file) ? File.ReadAllBytes(file) : null;
            CareerTest.SendToHab();
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 10, "ending the shift alone");
            yield return Steps.Seconds(8);
            CareerTest.Shot(folder, 1);
            yield return Steps.Seconds(1);
            var paid = (double)(ObscuredDouble)AccessTools.Field(typeof(PostMissionScreen), "mValueEarned").GetValue(EndScreen); var got = CareerTest.Credits - before;
            say("Ended the shift " + (with ? "without the host's pay. " : "after Disconnect. ") + Campaign.LastPay + ". Paid on screen " + paid.ToString("N0") + ", the career got " + got.ToString("N0") + ", earned with the host and alone " + earned.ToString("N0") + Said(Math.Abs(paid - earned) <= 2 && Math.Abs(got - paid) < 1));
            if (with) say("The team in the breakdown: " + TeamScreen.Said); else say("A team in the breakdown of one player alone: " + TeamScreen.Open + Said(!TeamScreen.Open));
            yield return Home();
            say("Home: paid " + (Keeping.LastPaid == "" ? "nothing more" : Keeping.LastPaid) + ", owed on disk " + OwedOnDisk().ToString("N0") + Said(Keeping.LastPaid == "" && OwedOnDisk() < 1));
            if (with) yield return StartAgain(coop, paid, say);
            yield return ToMenu();
            if (own == null) yield break;
            var same = OwnShipTest.Holds(file, own);
            say("At the main menu: this career's own ship from before still in its file " + same + ", copies " + OwnShipTest.Copies().Length + Said(same && OwnShipTest.Copies().Length == 0));
            yield return CareerTest.Prepare(say);
            yield return CareerTest.Load(true, 1, say);
            yield return CareerTest.Until(() => Campaign.InHab, 60, "the Hab");
            yield return Steps.Seconds(5);
            var ship = ModuleService.Instance.CurrentShipPreview;
            say("In the Hab again: the bay has " + (ship == null ? "nothing" : ship.ShipName) + Said(ship != null));
            yield return ToMenu();
        }

        static bool Ended() { return GameSession.CurrentGameState == State.GameComplete; }

        // What the salvage goals of one shift bring, read off the career. The bar only grows slowly to where the ship is, and a goal counts when it gets there.
        // When the shift ends sooner, the game does the rest on its way to the end screen, right before that pays. So each goal is noted when the game says so.
        sealed class Goals
        {
            readonly double mTokens = Has("m_LTCurrencyAsset"), mKits = Has("m_RepairKitsCurrencyAsset");
            readonly int mMet = CareerTest.Profile.NumberOfSalvageGoals;
            public readonly Dictionary<int, RewardTiersAsset.SelectedRewards.DataPair[]> Reached;

            public Goals()
            {
                Reached = ((Dictionary<int, List<RewardTiersAsset.SelectedRewards.DataPair>>)AccessTools.Field(typeof(PostMissionScreen), "mRewardTiersEarned").GetValue(EndScreen)).ToDictionary(t => t.Key, t => t.Value.ToArray());
                Main.EventSystem.AddHandler<RewardTierStateChangedEvent>(Note);
            }

            void Note(RewardTierStateChangedEvent goal) { if (goal.State == TierIndicatorController.TierState.Reached) Reached[goal.Tier] = goal.Rewards.ToArray(); }

            // With the end screen open. What comes later belongs to the next shift.
            public void Done() { Main.EventSystem.RemoveHandler<RewardTierStateChangedEvent>(Note); }

            static double Has(string currency)
            {
                var id = ((CurrencyAsset)AccessTools.Field(typeof(PostMissionScreen), currency).GetValue(EndScreen)).ID;
                return CareerTest.Profile.CurrencyController.Currencies.Where(c => c.Key == id).Sum(c => (double)c.Value.Amount);
            }

            // due: the goals whose rewards the career doesn't have yet. On the end screen, before anything else changes the career.
            public bool Paid(string when, Func<int, bool> due, Action<string> say)
            {
                Func<RewardTypeWeightsAsset.RewardType, double> right = type => Reached.Where(t => due(t.Key)).Sum(t => t.Value.Where(r => r.Type == type).Sum(r => (double)r.Amount));
                var points = CareerTest.Profile.XPTracker; var goals = Reached.Keys.Count(due);
                double bonus = points.CurrentXP - points.PreviousXP - points.CurrentShipXP, tokens = Has("m_LTCurrencyAsset") - mTokens, kits = Has("m_RepairKitsCurrencyAsset") - mKits;
                double points2 = right(RewardTypeWeightsAsset.RewardType.XP), tokens2 = right(RewardTypeWeightsAsset.RewardType.LT), kits2 = right(RewardTypeWeightsAsset.RewardType.RepairKits); var met = CareerTest.Profile.NumberOfSalvageGoals - mMet;
                var fine = Math.Abs(bonus - points2) < 0.01 && Math.Abs(tokens - tokens2) < 0.01 && Math.Abs(kits - kits2) < 0.01 && met == goals;
                say("SALVAGE GOALS " + when + ": reached " + (Reached.Count == 0 ? "none" : string.Join(", ", Reached.Keys.OrderBy(k => k).Select(k => k.ToString()).ToArray())) + ", of which " + goals + " new for this career. It got " + bonus.ToString("0.##") + " MP, "
                    + tokens.ToString("0.##") + " LYNX tokens and " + kits.ToString("0.##") + " repair kits, and counted " + met + " goals. Right are " + points2.ToString("0.##") + ", " + tokens2.ToString("0.##") + ", " + kits2.ToString("0.##") + " and " + goals + ". RESULT" + Said(fine));
                return fine;
            }
        }

        // How much of the ship is salvaged, from 0 to 1. The bar shows it later.
        static float Salvaged()
        {
            var entities = Unity.Entities.World.DefaultGameObjectInjectionWorld.EntityManager; var manifest = ModuleService.Instance.CurrentManifest;
            if (!entities.HasComponent<ShipCurrentSalvageProgress>(manifest)) return 0;
            var ship = entities.GetComponentData<ShipCurrentSalvageProgress>(manifest);
            return ship.TotalCreditValue > 0 ? ship.CurrentSalvagedCreditValue / ship.TotalCreditValue : 0;
        }

        // The HUD's bar passes the ship's next mark, as when more is salvaged. A guest can't do that by themselves here: what they salvage is the host's to count.
        static IEnumerator NextGoal(Goals goals, Goals first, Action<string> say)
        {
            var bars = Resources.FindObjectsOfTypeAll<SalvageIndicatorController>().Where(b => b.gameObject.scene.IsValid() && b.CurrentIndicatorMode == SalvageIndicatorController.IndicatorMode.ClaimedShip)
                .Select(b => (SalvageBarController)AccessTools.Field(typeof(SalvageIndicatorController), "m_InnerBarSalvagedNew").GetValue(b)).Where(b => b != null).ToArray();
            // The bar flashes and hands on to a slower one behind it, and which of them counts the goals is set in the game's data.
            var next = AccessTools.Field(typeof(SalvageBarController), "m_BarToUpdateOnEndAnim");
            bars = bars.Concat(bars.Select(b => (SalvageBarController)next.GetValue(b)).Where(b => b != null)).ToArray();
            var at = Salvaged(); var due = first.Reached.Count + 1;
            while (at < 1 && !Ended() && goals.Reached.Count < due)
            {
                at = Mathf.Min(1, at + 0.02f);
                foreach (var bar in bars) bar.SetFillAmount(at, false, TierIndicatorController.TierState.Reached);
                yield return null;
            }
            say("Moved the ship's bar on to " + at.ToString("P0") + ": " + goals.Reached.Count + " goals reached, the first time " + first.Reached.Count + Said(goals.Reached.Count == due && first.Reached.Keys.All(goals.Reached.ContainsKey)));
        }

        // The rewards of the goals that this ship has reached go into the career once, however often the player loads the host's ship.
        static IEnumerator SameGoals(Coop coop, string folder, Action<string> say)
        {
            var first = new Goals();
            yield return CareerTest.Until(Ended, 240, "the end of the shift");
            yield return Steps.Seconds(8);
            first.Done();
            CareerTest.Shot(folder, 1);
            yield return Steps.Seconds(1);
            Check(first.Reached.Count > 0, "no salvage goal was reached, so there is nothing to test");
            first.Paid("at the end of the shift", g => true, say);
            yield return Home();
            yield return ToMenu();
            coop.Disconnect();
            yield return CareerTest.Prepare(say);   // from its file, as after a new start of the game
            Campaign.LastPay = "";
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 240, "the same ship again");
            var second = new Goals();
            var mark = ModuleService.Instance.CurrentShipPreview.SelectedRewards.Where(r => first.Reached.ContainsKey(r.Tier)).Max(r => r.TierPercent) / 100;
            yield return CareerTest.Until(() => Ended() || Salvaged() >= mark, 240, "the same goals again");
            say("Joined again: " + Salvaged().ToString("P0") + " of the ship is salvaged, and the last goal of the first time is at " + mark.ToString("P0") + (Ended() ? ". FAIL: the shift was over before a new one could be reached" : ""));
            yield return NextGoal(second, first, say);
            yield return CareerTest.Until(Ended, 240, "the end of the shift, the second time");
            yield return Steps.Seconds(8);
            second.Done();
            CareerTest.Shot(folder, 2);
            yield return Steps.Seconds(1);
            second.Paid("after joining the same ship again", g => !first.Reached.ContainsKey(g), say);
            yield return Home();
            yield return ToMenu();
            yield return CareerTest.Prepare(say);
        }

        public static IEnumerator Run(Coop coop, string how, string folder, Action<string> say)
        {
            Check(Keeping.On, "keeping pay is off");
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            Harm.TestOff = () => true;
            if (how != "after")
            {
                yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 240, "the shift");
                if (how == "goals") { yield return SameGoals(coop, folder, say); yield break; }
                yield return CareerTest.Until(() => { var m = Mine(coop); return m != null && m.Pay >= 1; }, 120, "the first pay");
                if (how == "crashend")
                {
                    yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete && Campaign.LastPay != "", 180, "the end of the shift");
                    yield return Steps.Seconds(2);
                    say("On the end screen. " + Campaign.LastPay + ". Owed on disk: " + OwedOnDisk().ToString("N0") + Said(OwedOnDisk() >= 1) + ". Now stopping the game before the career is saved");
                    Stop(folder);
                }
                if (how == "hostpay") { yield return WithoutHostsPay(coop, folder, say); yield break; }
                if (how == "alone" || how == "disconnect" || how == "disconnectend")
                {
                    double host, counted, late = 0;   // late: what both games counted after the host's last news, which is this player's in full
                    if (how != "alone")
                    {
                        var last = -1.0; var since = Time.realtimeSinceStartup;   // once the host is done salvaging, so that both numbers are of the same moment
                        yield return CareerTest.Until(() => { var total = Campaign.News.Total; if (total != last) { last = total; since = Time.realtimeSinceStartup; } return Time.realtimeSinceStartup - since > 4; }, 90, "the host's salvage");
                        Check(CareerTest.Working && Campaign.News.State == ShiftState.Working, "the shift was over before the test could disconnect");
                        host = Math.Ceiling(Mine(coop).Pay); counted = Campaign.Counted();
                        coop.Disconnect();
                        yield return Steps.Seconds(3);
                    }
                    else
                    {
                        yield return CareerTest.Until(() => coop.Session == null || coop.Session.State != Link.Connected, 120, "losing the host");
                        Check(CareerTest.Working, "the shift was over before the host was lost");
                        yield return Steps.Seconds(3);
                        var link = coop.CoopNow(); var row = CoopWords.Rows(CoopTab.Crew, link, Dials.List).First(r => r.Does == CoopDoes.Cancel || r.Does == CoopDoes.Host);
                        say("CO-OP's page after the host was lost: " + link.Link + ", " + row.Name + " <" + row.Button + "> " + row.About.Replace("\n", " / ") + Said(link.Link == CoopLink.Lost || link.Link == CoopLink.Over));
                        host = Math.Ceiling(Mine(coop).Pay); counted = Campaign.CountedThen; late = Math.Max(0, Campaign.Counted() - counted);
                        // The mod counts from the same number, so check it by the host's own total. A few parts may be counted by one game only (B-028).
                        var total = Campaign.News.Total;
                        Check(total > 0 && Math.Abs(counted - total) <= total / 100 + 1, "this game had counted " + counted.ToString("N0") + " at the host's last news, the host " + total.ToString("N0"));
                    }
                    yield return CareerTest.Salvage(coop, 8, say);
                    yield return Steps.Seconds(5);   // it is written down every few seconds
                    var alone = Math.Ceiling(Campaign.Counted() - counted);
                    say("Earned " + host.ToString("N0") + " with the host and " + (alone - Math.Ceiling(late)).ToString("N0") + " alone" + (late > 0 ? ", " + late.ToString("N0") + " came after the host's last news" : "") + ". Owed on disk: " + OwedOnDisk().ToString("N0") + Said(host >= 1 && alone >= 1 && Math.Abs(OwedOnDisk() - host - alone) < 2));
                    if (how == "disconnectend") { yield return End(coop, host + alone, folder, say); yield break; }
                }
                else
                {
                    var earned = Mine(coop).Pay;
                    yield return Steps.Seconds(5);
                    Check(CareerTest.Working && Campaign.News.State == ShiftState.Working, "the shift was over before the test could leave it");
                    say("In the middle of shift " + Campaign.News.Number + ", earned " + Mine(coop).Pay.ToString("N0") + ", 5 s ago " + earned.ToString("N0") + ". Owed on disk: " + OwedOnDisk().ToString("N0") + Said(OwedOnDisk() >= Math.Ceiling(earned)));
                    if (how == "crash") { say("Now stopping the game, as a crash would"); Stop(folder); }
                }
                say("Leaving for the main menu. Money now " + CareerTest.Credits.ToString("N0"));
                yield return ToMenu();
                coop.Disconnect();
                yield return CareerTest.Prepare(say);
            }

            // ---- The Hab pays it, once
            var owed = OwedOnDisk(); var before = CareerTest.Credits;
            say("Opening the career. Owed " + owed.ToString("N0") + ", money " + before.ToString("N0") + (owed >= 1 ? "" : " FAIL: nothing to test"));
            Check(Keeping.LastPaid == "", "something was paid already");
            yield return CareerTest.Load(true, 1, say);
            yield return CareerTest.Until(() => Campaign.InHab, 60, "the Hab");
            for (var until = Time.realtimeSinceStartup + 30; Keeping.LastPaid == "" && Time.realtimeSinceStartup < until; ) yield return null;
            yield return Steps.Seconds(5);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-1.png"));
            yield return Steps.Seconds(1);
            var got = CareerTest.Credits - before;
            say("The Hab paid " + (Keeping.LastPaid == "" ? "nothing" : Keeping.LastPaid) + ", the career got " + got.ToString("N0") + " of " + owed.ToString("N0") + Said(Math.Abs(got - owed) < 1) + ". Costs waiting: " + CareerTest.Profile.HasPendingShiftExpenses + Said(!CareerTest.Profile.HasPendingShiftExpenses) + ". Owed on disk now " + OwedOnDisk().ToString("N0") + Said(OwedOnDisk() < 1));

            // As the career file has it, and not again the next time.
            yield return ToMenu();
            yield return CareerTest.Prepare(say);
            say("Loaded from its file, the career has " + CareerTest.Credits.ToString("N0") + Said(Math.Abs(CareerTest.Credits - before - owed) < 1));
            Keeping.LastPaid = "";
            yield return CareerTest.Load(true, 1, say);
            yield return CareerTest.Until(() => Campaign.InHab, 60, "the Hab again");
            yield return Steps.Seconds(8);
            say("In the Hab again: paid " + (Keeping.LastPaid == "" ? "nothing" : Keeping.LastPaid) + ", money " + CareerTest.Credits.ToString("N0") + Said(Keeping.LastPaid == "" && Math.Abs(CareerTest.Credits - before - owed) < 1));
            yield return ToMenu();
            if (how == "alone" || how == "disconnect") yield break;   // the host is gone

            // ---- The same shift again, to its end: only the rest
            yield return CareerTest.Prepare(say);
            Campaign.LastPay = "";
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 240, "the shift again");
            var start = CareerTest.Credits; var goals = new Goals();
            yield return CareerTest.Until(Ended, 240, "the end of the shift");
            yield return Steps.Seconds(8);
            goals.Done();
            if (goals.Reached.Count > 0) goals.Paid("in the shift that was finished later", g => true, say); else say("SALVAGE GOALS: none was reached");   // none of them is in this career yet, also when the game stopped on the end screen
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-2.png"));
            yield return Steps.Seconds(1);
            var screen = Resources.FindObjectsOfTypeAll<PostMissionScreen>().First(s => s.gameObject.scene.IsValid());
            var paid = (double)(ObscuredDouble)AccessTools.Field(typeof(PostMissionScreen), "mValueEarned").GetValue(screen);
            var told = Campaign.Told();
            var line = told == null || !File.Exists(CareerTest.PayFile(folder)) ? null : File.ReadAllLines(CareerTest.PayFile(folder)).Select(l => l.Split(' ')).FirstOrDefault(l => l[0] == told.Number.ToString());
            var right = line == null ? -1 : Math.Ceiling(double.Parse(line[2], System.Globalization.CultureInfo.InvariantCulture));
            say("Finished the same shift. " + Campaign.LastPay);
            say("Paid on screen " + paid.ToString("N0") + ", the career got " + (CareerTest.Credits - start).ToString("N0") + Said(Math.Abs(CareerTest.Credits - start - paid) < 1) + ". With the " + owed.ToString("N0") + " from the Hab that is " + (paid + owed).ToString("N0") + ", by the host's own numbers " + right.ToString("N0") + Said(Math.Abs(paid + owed - right) < 1));
            Keeping.LastPaid = "";
            AccessTools.Method(typeof(PostMissionScreen), "ContinueAndClosePostMission").Invoke(screen, null);
            yield return CareerTest.Until(() => { if (!Game.Loading) Game.PressAnyKey(); return Campaign.InHab && !Game.Loading; }, 120, "going home");
            yield return Steps.Seconds(8);
            say("Home: paid " + (Keeping.LastPaid == "" ? "nothing more" : Keeping.LastPaid) + ", owed on disk " + OwedOnDisk().ToString("N0") + Said(Keeping.LastPaid == "" && OwedOnDisk() < 1));
            yield return ToMenu();
        }

        // The test got to its end, and nobody is left to say so afterwards.
        static void Stop(string folder)
        {
            File.WriteAllText(Path.Combine(folder, "autotest-result.txt"), "DONE, the test stopped the game itself");
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }
    }
}
