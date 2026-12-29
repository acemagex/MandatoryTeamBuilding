// Who did best and worst in a shift, and what the shift breakdown says about the team. No game code here, so it can be tested on its own.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ShipCoop
{
    public enum RowLook : byte { Player, More, Best, Worst, Team }   // More: a quieter one, for the row above it

    // One row in the game's shift breakdown (src\TeamScreen.cs).
    public sealed class TeamLine
    {
        public string Name = "", Tally = "", Money = "";   // no Money: the row's own $ goes too
        public RowLook Look;
        public bool Same(TeamLine other) => Name == other.Name && Tally == other.Tally && Money == other.Money && Look == other.Look;
    }

    public static class TeamRank
    {
        // Everyone who was there or did anything, also when they left before the end. The best first.
        public static Share[] Rows(ShiftNews news)
        {
            return news.Players.Where(p => p.Here || p.Pay > 0 || p.Salvaged > 0 || p.Destroyed > 0 || p.Deaths > 0 || p.Kills > 0).OrderByDescending(p => Worth(p)).ToArray();
        }

        // What someone brought in, less what they broke and the clones they pay for.
        public static double Worth(Share p) { return p.Salvaged - p.Destroyed - p.OwnCost - p.KillCost; }

        // rows: as Rows gives them. A place that is shared (within a credit) goes to nobody, so nobody stands out alone or when all did the same.
        public static Share Best(Share[] rows) { return rows.Length > 1 && Worth(rows[0]) - Worth(rows[1]) >= 1 ? rows[0] : null; }
        public static Share Worst(Share[] rows) { var last = rows.Length - 1; return last > 0 && Worth(rows[last - 1]) - Worth(rows[last]) >= 1 ? rows[last] : null; }

        // Two rows for each player, the best first: kills, deaths and pay, and a quieter one with what they salvaged, broke and paid for
        // clones. Then what nobody did, the team, and who stood out. pay: a career, where the money in the first row is their pay. In Free
        // Play it is what they salvaged. remains: how many bodies went into the furnace, and scrap what they were worth together. That is
        // in the news as nobody's salvage too, so it is taken off there.
        public static TeamLine[] Lines(ShiftNews news, bool pay, int remains = 0, double scrap = 0)
        {
            var rows = Rows(news); var best = Best(rows); var worst = Worst(rows);
            var all = new List<TeamLine>();
            foreach (var p in rows)
            {
                all.Add(new TeamLine { Name = p.Name + (p.Left ? " (left)" : ""), Tally = Tally(p.Kills, p.Deaths), Money = Money(pay ? Math.Ceiling(p.Pay) : p.Salvaged) });
                all.Add(More("", p.Salvaged, p.Destroyed, p.Accidents, p.OwnCost, p.KillCost));
            }
            var unclear = news.OthersSalvaged - scrap;
            if (unclear >= 1 || news.OthersDestroyed >= 1) all.Add(More("Unclear who: ", unclear, news.OthersDestroyed, 0, 0, 0));
            if (remains > 0) all.Add(new TeamLine { Name = "EMPLOYEE REMAINS, SCRAP VALUE", Tally = remains > 1 ? "X " + remains : "", Money = Money(scrap) });
            all.Add(new TeamLine { Name = "Team", Tally = Tally(rows.Sum(p => p.Kills), rows.Sum(p => p.Deaths)), Money = Money(pay ? rows.Sum(p => Math.Ceiling(p.Pay)) : news.Total), Look = RowLook.Team });
            all.Add(More("", news.Total, rows.Sum(p => p.Destroyed) + news.OthersDestroyed, rows.Sum(p => p.Accidents), rows.Sum(p => p.OwnCost), rows.Sum(p => p.KillCost)));
            if (best != null) all.Add(new TeamLine { Name = BestTitle + ": " + best.Name, Tally = Why, Money = Money(Worth(best)), Look = RowLook.Best });
            if (worst != null) all.Add(new TeamLine { Name = WorstTitle + ": " + worst.Name, Tally = Why, Money = Money(Worth(worst)), Look = RowLook.Worst });
            return all.ToArray();
        }

        public const string BestTitle = "Most valuable employee", WorstTitle = "Least profitable employee", Why = "Salvaged less losses and clones";

        // The quieter row. Accidents and clones only when there were any.
        static TeamLine More(string who, double salvaged, double destroyed, int accidents, double own, double kills)
        {
            var clones = new List<string>();
            if (own >= 1) clones.Add("own " + Said(own));
            if (kills >= 1) clones.Add("of kills " + Said(kills));
            return new TeamLine
            {
                Name = who + "Salvaged " + Said(salvaged) + ", destroyed " + Said(destroyed) + (accidents > 0 ? ", " + Many(accidents, "accident") : ""),
                Tally = clones.Count > 0 ? "Clones: " + string.Join(", ", clones.ToArray()) : "", Money = clones.Count > 0 ? Money(-own - kills) : "", Look = RowLook.More
            };
        }

        static string Tally(int kills, int deaths) => Many(kills, "kill") + ", " + Many(deaths, "death");
        static string Many(int n, string what) => n + " " + what + (n == 1 ? "" : "s");
        static string Said(double v) => "$" + Math.Max(0, v).ToString("N0", CultureInfo.InvariantCulture);
        static string Money(double v) => v.ToString("N2", CultureInfo.InvariantCulture);   // as the game writes its own. Its row has the $ already
    }
}
