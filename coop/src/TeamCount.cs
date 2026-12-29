// Deaths, kills and what the clones cost, for the team end screen. Each PC tells the host what its own player will be
// charged for, as only that PC knows it: the price depends on the player's own difficulty. Nothing here decides any pay.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using State = BBI.Unity.Game.GameSession.GameState;

namespace ShipCoop
{
    static class TeamCount
    {
        static Coop Coop { get { return Coop.Instance; } }
        const float Again = 5;   // seconds between saying the same thing, as the host may not have known this player yet

        static int sSpent;       // the count that belongs to a shift that is over
        static int sShift = -1;  // joining: the host's number of the shift this player is in
        static double sPrice;    // as it was when it could last be asked: the game deletes a career with its last life
        static string sTold;
        static float sNext;
        static bool sFailed;

        // The host's number of the shift that this player is in, joining, or -1.
        public static int Shift => sShift;

        // What this player pays for one clone.
        public static double Price()
        {
            if (!Campaign.InCareer) return 0;
            var service = PlayerProfileService.Instance;
            var profile = service == null ? null : service.Profile;
            if (profile == null) return sPrice;
            var mode = profile.DifficultyMode;
            var clones = mode == null ? null : mode.ClonesCostAsset;
            if (clones == null || clones.Data.Costs == null || clones.Data.Costs.Count == 0 || !Main.Instance.MainSettings.SessionSettings.PenalizeDeath) return sPrice = 0;
            return sPrice = clones.Data.Costs[0];
        }

        static Died Mine(int visit, int number)
        {
            return new Died { Visit = visit, Number = number, Run = CloneBill.Run, Times = GameSession.NumDeaths, Excused = CloneBill.Excused, Kills = CloneBill.Owed, Late = CloneBill.Late, Price = Price() };
        }

        // Until the game starts counting from nothing again, its counts are those of the shift before.
        static bool Counts(State state) { return state == State.GameComplete || (Campaign.AtWork && CloneBill.Run != sSpent); }

        static void Try(Action act)
        {
            try { act(); }
            catch (Exception e) { if (!sFailed) Coop.Log.LogWarning("Team screen: couldn't count deaths and clones: " + e); sFailed = true; }
        }

        // Hosting, or alone: five times a second.
        public static void Host(Ledger ledger, State state, bool ending, ICollection<int> connected)
        {
            Try(() =>
            {
                if (state == State.GameComplete) sSpent = CloneBill.Run;
                if (Counts(state)) ledger.Report(0, Coop.MyName, Mine(Coop.Visit, ledger.Number));
                if (ending || state != State.GameComplete) ledger.Finishing(connected);   // who is there at the end finishes the shift
            });
        }

        public static void Receive(Ledger ledger, int from, Died died)
        {
            Try(() => { if (ledger != null && died.Visit == Coop.Visit && died.Number == ledger.Number) ledger.Report(from, Coop.NameOf(from), died); });
        }

        // Joining, every frame.
        public static void Guest(ShiftNews news, State state, bool ending)
        {
            Try(() =>
            {
                if (state == State.GameComplete) sSpent = CloneBill.Run;
                else if (!Campaign.AtWork) sShift = -1;
                else if (news != null && news.State == ShiftState.Working && !ending) sShift = news.Number;
                if (sShift < 0 || Coop.Session == null || !Counts(state)) return;
                var mine = Mine(Coop.Visit, sShift);
                var seen = mine.Visit + " " + mine.Number + " " + mine.Run + " " + mine.Times + " " + mine.Excused + " " + mine.Kills + " " + mine.Late + " " + mine.Price;
                if (seen == sTold && Time.realtimeSinceStartup < sNext) return;
                sTold = seen; sNext = Time.realtimeSinceStartup + Again;
                Coop.Session.Send(Msg.Died, mine.ToBytes());
            });
        }

        // The news as this PC shows it: a copy, as the original decides the pay and the costs. This player's own row is what
        // this PC counted, which is what the Hab will charge, also when the host never heard of it.
        public static ShiftNews Shown(ShiftNews news, Func<ShiftNews, Share> own)
        {
            var copy = new ShiftNews { Visit = news.Visit, Number = news.Number, State = news.State, OthersSalvaged = news.OthersSalvaged, OthersDestroyed = news.OthersDestroyed, Remains = news.Remains, RemainsPaid = news.RemainsPaid, Players = news.Players.Select(p => p.Copy()).ToArray() };
            var mine = own(copy);
            if (mine == null) return copy;
            int deaths = GameSession.NumDeaths, excused = Math.Min(deaths, CloneBill.Excused);
            mine.Left = false;
            mine.Deaths = Math.Max(mine.Deaths, deaths); mine.Kills = Math.Max(mine.Kills, CloneBill.Owed); mine.Accidents = Math.Max(mine.Accidents, deaths - excused);
            mine.OwnCost = (deaths - excused) * Price();
            mine.KillCost = CloneBill.ChargedDeaths() * Price() - mine.OwnCost;
            return copy;
        }
    }
}
