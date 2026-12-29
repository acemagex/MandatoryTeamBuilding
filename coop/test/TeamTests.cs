// Tests the counting and the ranking for the team end screen, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("team")]
        static void TeamTests()
        {
            Test("deaths, kills and accidents are counted, also after a restart", DeathCounts);
            Test("what clones cost, and nothing for who left", CloneCosts);
            Test("odd counts are made to fit, and never stop the news", OddCounts);
            Test("best and worst employee", Employees);
            Test("what the shift breakdown says about the team", Breakdown);
            Test("a killed player's clone that wasn't charged goes on the next bill", ClonesLater);
        }

        static Died Said(int run, int times, int excused, int kills, double price = 100) { return new Died { Visit = 1, Number = 1, Run = run, Times = times, Excused = excused, Kills = kills, Price = price }; }
        static readonly int[] sBoth = { 1, 2 };

        static void DeathCounts()
        {
            var ledger = new Ledger(1);
            ledger.Working(Crew("Ann", "Bo"));
            ledger.Report(1, "Bo", Said(7, 1, 1, 0));
            ledger.Report(1, "Bo", Said(7, 1, 1, 0));   // said twice
            ledger.Report(1, "Bo", Said(7, 3, 1, 2));
            var bo = ledger.News(1).Of(1);
            Check(bo.Deaths == 3 && bo.Accidents == 2 && bo.Kills == 2, "one run");
            ledger.Report(1, "Bo", Said(8, 0, 0, 0));   // their game was started again
            Check(ledger.News(1).Of(1).Deaths == 3, "a restart forgot the deaths");
            ledger.Report(1, "Bo", Said(8, 3, 0, 1));   // as many as before
            bo = ledger.News(1).Of(1);
            Check(bo.Deaths == 6 && bo.Accidents == 5 && bo.Kills == 3, "two runs");
            ledger.Report(1, "Cy", Said(9, 5, 0, 0));   // has Bo's number, but isn't known yet
            ledger.Report(2, "Cy", Said(9, 5, 0, 0));
            Check(ledger.News(1).Deaths == 6, "someone else's deaths");
            ledger.Working(Crew("Ann"));
            ledger.Report(1, "Bo", Said(8, 9, 0, 0));
            Check(ledger.News(1).Deaths == 6, "someone who isn't here");
            ledger.Working(new[] { new KeyValuePair<int, string>(0, "Ann"), new KeyValuePair<int, string>(2, "Bo") });   // back under another number
            ledger.Report(2, "Bo", Said(8, 4, 0, 1));
            Check(ledger.News(1).Of(2).Deaths == 7, "coming back");
        }

        // In the order that the game does it. Another ship is a new session, which starts the count before the work does.
        static void ClonesLater()
        {
            var late = new LateClones();
            Check(late.Next("A", 0) == 0 && late.Next("A", 0) == 0 && late.Count == 0, "the first shift");
            late.Ended("A");
            Check(late.Next("A", 2) == 2 && late.Next("A", 0) == 0 && late.Count == 2, "taken along to another ship");
            late.Ended("A");
            Check(late.Next("A", 1) == 1 && late.Count == 3, "and out of the Hab too early, on the same ship");
            Check(late.Next("A", 5) == 0 && late.Count == 3, "loaded again in the middle of a shift: that one costs no clones, those before it do");
            late.Ended("A"); late.Charged(); late.Charged();   // the Hab shows its fees more than once
            Check(late.Count == 3, "the bill changed while it was shown");
            Check(late.Next("A", 1) == 0 && late.Count == 0, "charged twice");
            late.Ended("A"); late.Next("A", 1);
            Check(late.Next("B", 1) == 0 && late.Count == 0, "charged to another career");
            Check(late.Next("A", 0) == 0 && late.Count == 0, "came back from another career");
            late.Ended("A"); late.Next("A", 1); late.Ended(null);
            Check(late.Next("A", 1) == 0 && late.Next(null, 1) == 0 && late.Count == 0, "Free Play");
        }

        static void CloneCosts()
        {
            var ledger = new Ledger(1);
            ledger.Working(Crew("Ann", "Bo", "Cy"));
            ledger.Report(0, "Ann", Said(1, 2, 1, 1, 150));
            ledger.Report(1, "Bo", Said(2, 1, 0, 0, 50));
            ledger.Report(2, "Cy", Said(3, 1, 0, 1, 10));
            ledger.Finishing(sBoth);
            var news = ledger.News(1);
            Check(news.Of(0).OwnCost == 150 && news.Of(0).KillCost == 150 && news.Of(1).OwnCost == 50 && news.Of(1).KillCost == 0 && news.Of(2).KillCost == 10, "costs, each at their own price");
            var late = Said(3, 1, 0, 1, 10); late.Late = 2;
            ledger.Report(2, "Cy", late);
            Check(ledger.News(1).Of(2).KillCost == 30 && ledger.News(1).Of(2).Kills == 1, "clones of an earlier shift cost, but aren't kills of this one");
            ledger.Report(1, "Bo", Said(4, 1, 0, 0, 50));
            Check(ledger.News(1).Of(1).OwnCost == 50 && ledger.News(1).Of(1).Deaths == 2, "a restart forgets the clones, as the game does");
            ledger.Finishing(new[] { 1 });   // Cy's connection dropped
            var cy = ledger.News(1).Of(2);
            Check(cy.Left && cy.OwnCost == 0 && cy.KillCost == 0 && cy.Deaths == 1 && cy.Kills == 1, "someone who left");
            ledger.Finishing(sBoth);
            Check(!ledger.News(1).Of(2).Left && ledger.News(1).Of(2).OwnCost == 10, "back in time");
            Check(!ledger.News(1).Of(0).Left, "the host left");
        }

        static void OddCounts()
        {
            var said = Said(-5, 3, 1, 2, 12.5); said.Number = 9; said.Late = 4;
            var back = Died.From(said.ToBytes());
            Check(back.Visit == 1 && back.Number == 9 && back.Run == -5 && back.Times == 3 && back.Excused == 1 && back.Kills == 2 && back.Late == 4 && back.Price == 12.5, "round trip");
            back = Died.From(Said(1, -1, 5, -7, double.NaN).ToBytes());
            Check(back.Times == 0 && back.Excused == 0 && back.Kills == 0 && back.Price == 0, "too small");
            back = Died.From(Said(1, 0, 1, 0).ToBytes());
            Check(back.Excused == 0, "more excused than died");
            Check(Died.From(Said(1, 1, 0, 0, double.PositiveInfinity).ToBytes()).Price == Died.Dearest && Died.From(Said(1, 1, 0, 0, double.NegativeInfinity).ToBytes()).Price == 0, "endless price");
            Throws(() => Died.From(new byte[] { 1 }), "a broken message");
            var ledger = new Ledger(1);
            ledger.Working(Crew("Ann", "Bo"));
            for (var run = 0; run < 100; run++) { var most = Said(run, int.MaxValue, 0, int.MaxValue, double.MaxValue); most.Late = int.MaxValue; ledger.Report(1, "Bo", most); }
            var news = ShiftNews.From(ledger.News(1).ToBytes());
            Check(news.Of(1).Deaths == Died.Most && news.Of(1).Kills == Died.Most && news.Of(1).KillCost == 2 * Died.Most * Died.Dearest, "the most there can be");
            news.Players[1].Kills = 3; news.Players[1].Accidents = 2; news.Players[1].OwnCost = 5; news.Players[1].KillCost = 6; news.Players[1].Left = true;
            var same = ShiftNews.From(news.ToBytes()).Of(1);
            Check(same.Kills == 3 && same.Accidents == 2 && same.OwnCost == 5 && same.KillCost == 6 && same.Left && !news.Of(0).Left, "news");
            news.Players[1].KillCost = double.NaN;
            Throws(() => ShiftNews.From(news.ToBytes()), "no number");
        }

        static Share Did(string name, double salvaged, double destroyed = 0, double own = 0, double kills = 0, bool here = true) { return new Share { Name = name, Here = here, Salvaged = salvaged, Destroyed = destroyed, OwnCost = own, KillCost = kills }; }

        static string Places(params Share[] players)
        {
            var rows = TeamRank.Rows(new ShiftNews { Players = players });
            var best = TeamRank.Best(rows); var worst = TeamRank.Worst(rows);
            return string.Join(",", rows.Select(p => p.Name).ToArray()) + ":" + (best == null ? "-" : best.Name) + ":" + (worst == null ? "-" : worst.Name);
        }

        static void Employees()
        {
            Check(Places() == ":-:-", "nobody");
            Check(Places(Did("A", 5000)) == "A:-:-", "alone");
            Check(Places(Did("A", 100), Did("B", 500)) == "B,A:B:A", "two");
            Check(Places(Did("A", 0), Did("B", 0), Did("C", 0)).EndsWith(":-:-"), "all the same");
            Check(Places(Did("A", 100), Did("B", 100.5)).EndsWith(":-:-"), "the same within a credit");
            Check(Places(Did("A", 500), Did("B", 500), Did("C", 100)).EndsWith(":-:C"), "first place shared");
            Check(Places(Did("A", 500), Did("B", 100), Did("C", 100)).EndsWith(":A:-"), "last place shared");
            Check(Places(Did("A", 1000, 0, 300, 600), Did("B", 500, 100), Did("C", 700, 500)) == "B,C,A:B:A", "losses and clones");
            Check(Places(Did("A", 100), Did("B", 0, 900)) == "A,B:A:B", "less than nothing");
            Check(Places(Did("A", 100), Did("Gone early", 0, 0, 0, 0, false)) == "A:-:-", "someone who did nothing and left");
            Check(Places(Did("A", 100), Did("Left", 900, 0, 0, 0, false)) == "Left,A:Left:A", "someone who worked and left");
        }

        static string Says(ShiftNews news, bool pay, int remains = 0, double scrap = 0) { return string.Join("; ", TeamRank.Lines(news, pay, remains, scrap).Select(l => l.Name + " | " + l.Tally + " | " + l.Money + " | " + l.Look).ToArray()); }

        static void Reads(string got, string want, string when) { Check(got == want, when + ": \"" + got + "\" instead of \"" + want + "\""); }

        // Each player's row has the pay, or what they salvaged. Everything else in it is the same in a career and in Free Play.
        static void Breakdown()
        {
            var ann = Did("Ann", 5000, 0, 100, 900); ann.Pay = 3000.2; ann.Kills = 1; ann.Deaths = 2; ann.Accidents = 1;
            var bo = Did("Bo", 1000, 2000.4); bo.Pay = 3000.2; bo.Deaths = 1; bo.Left = true;
            var news = new ShiftNews { Players = new[] { bo, ann }, OthersSalvaged = 65, OthersDestroyed = 7 };
            Func<string, string, string, string> all = (first, second, team) =>
                "Ann | 1 kill, 2 deaths | " + first + " | Player; Salvaged $5,000, destroyed $0, 1 accident | Clones: own $100, of kills $900 | -1,000.00 | More; " +
                "Bo (left) | 0 kills, 1 death | " + second + " | Player; Salvaged $1,000, destroyed $2,000 |  |  | More; " +
                "Unclear who: Salvaged $50, destroyed $7 |  |  | More; EMPLOYEE REMAINS, SCRAP VALUE | X 3 | 15.00 | Player; " +
                "Team | 1 kill, 3 deaths | " + team + " | Team; Salvaged $6,065, destroyed $2,007, 1 accident | Clones: own $100, of kills $900 | -1,000.00 | More; " +
                "Most valuable employee: Ann | " + TeamRank.Why + " | 4,000.00 | Best; Least profitable employee: Bo | " + TeamRank.Why + " | -1,000.40 | Worst";
            Reads(Says(news, true, 3, 15), all("3,001.00", "3,001.00", "6,002.00"), "a career");
            Reads(Says(news, false, 3, 15), all("5,000.00", "1,000.00", "6,065.00"), "Free Play");
            Check(!Says(news, true).Contains("REMAINS") && Says(news, true).Contains("Unclear who: Salvaged $65") && Says(news, true, 1, 5).Contains("SCRAP VALUE |  | 5.00"), "no body, and one");
            const string None = "Salvaged $0, destroyed $0 |  |  | More";
            Reads(Says(new ShiftNews { Players = new[] { Did("Ann", 0), Did("Bo", 0) } }, true), "Ann | 0 kills, 0 deaths | 0.00 | Player; " + None + "; Bo | 0 kills, 0 deaths | 0.00 | Player; " + None + "; Team | 0 kills, 0 deaths | 0.00 | Team; " + None, "nobody stood out");
        }
    }
}
