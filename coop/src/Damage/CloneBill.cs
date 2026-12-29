// Who pays for a clone: the one who died, or the other player who is named for it (Core\Clones.cs). This PC says when its own player
// has died and by whom, and hears the same from the others. The fees at the Hab ask ChargedDeaths, and the team end screen
// asks what is counted here (TeamCount.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;

namespace ShipCoop
{
    static class CloneBill
    {
        static Coop Coop { get { return Coop.Instance; } }

        static readonly Clones sClones = new Clones();
        static readonly Dictionary<int, Killed> sSaid = new Dictionary<int, Killed>();   // of this player's own lives, by number
        static readonly HashSet<int> sThere = new HashSet<int>();                         // the others in the ship, at the last look
        static double sNextLook;
        static double sEndAt = -1;   // when this player's shift ended, until the bill is closed
        static readonly LateClones sLate = new LateClones();
        static bool sKnowCharged;    // it is known when the Hab has charged for them

        public static int Excused => sClones.Excused;   // of this player's deaths, the clones that others pay for
        public static int Owed => sClones.Owed;         // clones of others that this player pays for
        public static int Late => sLate.Count;          // owed from a shift before this one, as the Hab never came to charging it
        public static int Run;                          // changes when the counting starts again

        // Without it, clones keep the game's fees.
        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(GameSession), "Initialize", after: "AfterNewShift");
            patches.Add(typeof(GameSession), "UpdateCurrentGameState", before: "BeforeState", optional: true);   // without it, who pays for a clone carries over to the next shift on the same ship
        }

        // On its own, as only with this can it be told whether the Hab has charged for a clone.
        public static void PatchFees(PatchSet patches)
        {
            patches.Add(typeof(ShiftCycleController), "RefreshEntries", after: "AfterFees");
            patches.Apply();
            sKnowCharged = true;
        }

        // A new shift: the game counts deaths from nothing again.
        static void AfterNewShift()
        {
            // The host's start can take a guest out of the Hab before their fees were shown, or past the Hab to another ship.
            // What they owe for others goes on the next bill.
            var late = 0;
            try { if (!sKnowCharged) sLate.Charged(); late = sLate.Next(Career(), Owed); }
            catch (Exception e) { Coop.Log.LogWarning("Harm: couldn't tell which clones weren't charged yet: " + e.GetBaseException()); }
            sClones.Clear(); sSaid.Clear(); sThere.Clear(); sEndAt = -1; Run++;
            if (late > 0) Coop.Log.LogInfo("Harm: " + late + " clones of players killed before weren't charged yet and go on the next bill");
        }
        static void AfterFees() { sLate.Charged(); }

        // The name of the career that is being played, or null.
        static string Career()
        {
            var service = Campaign.InCareer ? PlayerProfileService.Instance : null;
            return service == null || service.Profile == null ? null : service.Profile.ProfileName;
        }

        // Also when the next shift starts on the same ship: the game forgets its deaths on coming to work from anywhere but these.
        static void BeforeState(GameSession.GameState __0)
        {
            var now = GameSession.CurrentGameState;
            if (__0 == GameSession.GameState.GameComplete && now != __0)
                try { sEndAt = Session.Now; Close(); sLate.Ended(Career()); } catch (Exception e) { Coop.Log.LogWarning("Harm: couldn't note the end of the shift: " + e.GetBaseException()); }
            if (__0 == GameSession.GameState.Gameplay && now != __0 && now != GameSession.GameState.Paused && now != GameSession.GameState.GameOver && now != GameSession.GameState.NIS) AfterNewShift();
        }

        // What the game charges clones for at the Hab: this player's deaths, but those others caused are theirs to pay.
        public static int ChargedDeaths() { return Math.Max(0, GameSession.NumDeaths - Excused + Owed) + Late; }

        // ---- This player's deaths

        // Every hurt comes here. It counts when they died of it, once for each life.
        public static void Take(Hurt hurt)
        {
            if (!hurt.Deadly) return;
            try
            {
                var by = Coop.Session != null && Enumerable.Contains(Coop.OtherIds(), hurt.By) ? sClones.Named(hurt.By) : Hurt.Nobody;
                if (Coop.Session == null) { if (!Harm.FreePlay) sClones.Died(hurt.Life, by); return; }
                var said = new Killed { Visit = Coop.Visit, Shift = sClones.Shift, Life = hurt.Life, Killer = Killed.Number(by), Cause = hurt.Cause, Last = hurt.Last, With = hurt.With, Came = hurt.Came, Strength = Math.Min(hurt.Strength, 1e5f), When = Coop.SessionTime(hurt.When) };
                Noticing.OnPlayer(hurt, said);
                if (Harm.FreePlay) { Say(said); return; }   // nobody pays there, and there is no report
                DeathReport.Take(said, by < 0 ? null : Coop.NameOf(by));
                Say(said);
                sSaid[hurt.Life] = said; sClones.Died(hurt.Life, by);
                if (by < 0) return;
                Coop.Log.LogInfo("Harm: killed by " + Coop.NameOf(by) + ", who pays for the clone");
                if (!DeathReport.Able) Coop.Tell("Killed by " + Coop.NameOf(by) + ". Your clone is on their bill.", 8);
            }
            catch (Exception e) { Coop.Log.LogWarning("Harm: couldn't count a death, so this player pays for that clone: " + e.GetBaseException()); }
        }

        static void Say(Killed said) { Coop.Session.Send(Msg.Killed, said.ToBytes()); }

        // Nobody else pays for these any more.
        static void Back(int[] lives, string why, string told)
        {
            if (lives.Length == 0) return;
            foreach (var life in lives) if (sSaid.TryGetValue(life, out var said)) { said.Killer = Killed.Nobody; if (Coop.Session != null) Say(said); }
            Coop.Log.LogInfo("Harm: " + lives.Length + " of this player's clones go back on their own bill: " + why);
            if (Campaign.InCareer) Coop.Tell(told + " Your clone is on your own bill.", 12);
        }

        // The shift has ended here. Who was there is what the host's end says, so that it is the same for everyone: two PCs that each looked who
        // is connected could see different players, and then a clone is paid twice or by nobody. Without a host's list it is who is connected.
        public static void Close()
        {
            if (sEndAt < 0) return;
            try
            {
                var there = Campaign.Finished(out var soon);
                if (there == null && soon && Session.Now - sEndAt < 2) return;
                sEndAt = -1;
                if (there == null) there = Coop.Session == null ? new int[0] : Coop.OtherIds().ToArray();
                Back(sClones.End(there), "the shift is over, and not both were there at its end", "You and whoever caused your death weren't both there at the end of the shift.");
            }
            catch (Exception e) { sEndAt = -1; Coop.Log.LogWarning("Harm: couldn't close the bill for the clones of this shift: " + e.GetBaseException()); }   // Campaign asks for it too, and the pay goes on without
        }

        // Somebody else has their number now.
        public static void Forget(int player) { Back(sClones.Forget(player), "whoever caused it has left", "Whoever caused your death has left."); Noticing.Forget(player); }

        // Every frame.
        public static void Update()
        {
            Close();
            // On the end screen and in the Hab it stays the one that is being paid for.
            if (Campaign.AtWork) Back(sClones.In(Campaign.Number), "the shift before ended while this PC's connection was away", "The last shift ended while your connection was away.");
            if (Coop.Session == null || !Campaign.AtWork || Session.Now < sNextLook) { if (Coop.Session == null) sThere.Clear(); return; }
            sNextLook = Session.Now + 1;
            // Whoever comes into the ship may have missed it, or their game has forgotten it.
            var there = Coop.InShip(2).Select(o => o.Key).ToArray();
            if (there.Any(id => !sThere.Contains(id))) foreach (var one in sClones.Again()) if (sSaid.TryGetValue(one.Key, out var said)) { said.Shift = sClones.Shift; Say(said); }
            sThere.Clear(); sThere.UnionWith(there);
        }

        // ---- The others'

        public static void Receive(int from, Killed killed)
        {
            if (Coop.Session == null || killed.Visit != Coop.Visit) return;
            Notice(from, killed);
            if (Harm.FreePlay) return;
            var change = sClones.Hear(from, killed.Life, killed.Shift, killed.Killer == Coop.Session.Me, Session.Now);
            if (change == 0) return;
            Coop.Log.LogInfo("Harm: this player killed " + Coop.NameOf(from) + (change > 0 ? " and pays for their clone" : ": not after all, so they don't pay for that clone"));
            Coop.Tell(change > 0 ? DeathTexts.Billed(Coop.NameOf(from)) : DeathTexts.NotBilled(Coop.NameOf(from)), 8);
        }

        // Everybody else reads it once for each death. Not of one long ago, that is said again to somebody who has just come.
        static readonly Dictionary<int, int> sNoticed = new Dictionary<int, int>();   // the last life of each player
        static void Notice(int from, Killed killed)
        {
            if (sNoticed.TryGetValue(from, out var life) && life == killed.Life) return;
            if (Math.Abs(Coop.SessionTime(Session.Now) - killed.When) > 10) return;
            sNoticed[from] = killed.Life;
            Coop.Tell(DeathTexts.Notice(Coop.NameOf(from), killed, killed.By < 0 ? null : killed.By == Coop.Session.Me ? Coop.MyName : Coop.NameOf(killed.By)), 8, true);
        }
    }
}
