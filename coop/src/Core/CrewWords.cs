// What the Hab says about the crew before a shift, on the game's own screens and on our panel alike: a row for each player, the green
// line at the top, the big button of the job board, the votes, the question and the main menu's card (docs\design\native-crew.md).
// The rules are in ReadyUp.cs. No game code here, so the tests can ask for every case.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public enum Standing { NotReady, Ready, EndScreen, InCall, AtWork, NoShip }   // the last two only while the host isn't in the Hab

    // Which page of the job board is open.
    public enum CrewPage
    {
        Bay,      // the ship that the host has in the bay
        Listed,   // another ship of the host's list
        Own,      // what the player's own game decides about: a story's ship, a training, a ship of their own
        Empty     // the empty bay
    }

    // What a press does.
    public enum CrewDoes { Nothing, Game, Ready, NotReady, Vote, Unvote, Start, Stop }   // Game: what the game does with it

    // What this PC knows, at one moment.
    public sealed class CrewSeen
    {
        public Crew Crew;                                 // as the host has it. Null: nothing was heard
        public bool Hosting;
        public int Me;
        public Dictionary<int, string> Names = new Dictionary<int, string>();   // of everybody who is connected, this player too
        public bool Ready;                                // this player. A guest's own word is ahead of what the host says
        public int Vote;                                  // the same
        public int Left = -1;                             // whole seconds until the shift starts, or -1
        public int Next;                                  // hosting: the key of the ship that was chosen on the board, or 0
        public bool Joins;                                // a guest whose own start goes through now: into the shift that the host is in, or into one of their own
        public bool Own;                                  // a guest in the Hab of a career of their own. READY is their yes to leave it for the host's ship
        public bool Shared;                               // the host has a ship. While they aren't in the Hab, they are at work in it
        public int[] InShip = new int[0];                 // who else was in it a moment ago

        public bool Together => Crew != null && Names.Count > 1;
        public bool Home => Together && Crew.Round != 0;   // the host is in the Hab, so there is something to be ready for
        public int[] Players => Names.Keys.OrderBy(i => i).ToArray();
        public int[] AllReady => Players.Where(i => Is(i) == Standing.Ready).ToArray();

        public Standing Is(int player)
        {
            // The host says nothing about the others while they are at work, so only this player's own word is known then.
            if (!Home && player != Me) return player == 0 && !Shared ? Standing.NoShip : player == 0 || Array.IndexOf(InShip, player) >= 0 ? Standing.AtWork : Standing.NotReady;
            if (player == Me ? Ready : Crew != null && Array.IndexOf(Crew.Ready, player) >= 0) return Standing.Ready;
            if (Crew == null) return Standing.NotReady;
            return Array.IndexOf(Crew.Away, player) >= 0 ? Standing.EndScreen : Array.IndexOf(Crew.Calls, player) >= 0 ? Standing.InCall : Standing.NotReady;
        }

        public int VoteOf(int player) { return player == Me && !Hosting ? Vote : Crew != null && Crew.Votes.TryGetValue(player, out var vote) ? vote : 0; }
        public int[] Voters(int key) { return key == 0 ? new int[0] : Players.Where(i => VoteOf(i) == key).ToArray(); }

        // The ship on the board that the next shift is on, or 0: then it is the one in the bay, or there is none. A guest only hears its name.
        public int Chosen
        {
            get
            {
                if (!Home) return 0;
                if (Hosting) return Next;
                var named = Crew.Ship == "" ? new Offer[0] : Crew.Offers.Where(o => o.Name == Crew.Ship).Take(2).ToArray();
                return named.Length == 1 ? named[0].Key : 0;   // two of one name: better none than the wrong one
            }
        }
    }

    public sealed class CrewRow
    {
        public int Player;
        public Standing Is;
        public string Name = "", Tag = "", Says = "";   // Tag: YOU, HOST or nothing
    }

    // Before, the picture of the key, After, and More in smaller letters. Without something to press there is no picture.
    public sealed class LineWords
    {
        public string Before = "", After = "", More = "";
        public CrewDoes Does;
    }

    public sealed class ButtonWords
    {
        public string Says;          // null: the game's own word
        public CrewDoes Does;
        public bool Shown = true;    // the empty bay's page has none
    }

    // A player on the main menu's card.
    public sealed class MenuRow
    {
        public string Label = "", Name = "", Says = "";
        public bool Ready;
    }

    public static class CrewWords
    {
        public const string Title = "CREW", NextShift = "NEXT SHIFT", Question = "START ANYWAY?", JoinFirst = "Choose or start a career to join them.", Ready = "READY", Unready = "UNREADY";

        public static string Of(Standing it) { return it == Standing.Ready ? Ready : it == Standing.EndScreen ? "END SCREEN" : it == Standing.InCall ? "IN A CALL" : it == Standing.AtWork ? "AT WORK" : it == Standing.NoShip ? "NO SHIP YET" : "NOT READY"; }

        // A guest always has them, wherever the host is. A host's own begin with their stay in the Hab.
        public static CrewRow[] Rows(CrewSeen seen)
        {
            if (!seen.Together || (seen.Hosting && !seen.Home)) return new CrewRow[0];
            return seen.Players.Select(i => new CrewRow { Player = i, Name = seen.Names[i], Tag = i == seen.Me ? "YOU" : i == 0 ? "HOST" : "", Is = seen.Is(i), Says = Of(seen.Is(i)) }).ToArray();
        }

        // The green line. onBoard: over the job board, and not in a view of the room, where the game's own press leads to the board.
        // keyFree: nothing else on this screen has the same key. Null: the line stays as the game has it.
        public static LineWords Line(CrewSeen seen, bool onBoard, bool keyFree = true)
        {
            if (!seen.Together) return null;
            if (!seen.Home) return onBoard && !seen.Hosting ? new LineWords { More = !seen.Shared ? "THE HOST HAS NO SHIP YET" : seen.Own && !seen.Ready && !seen.Joins ? "READY TAKES YOU TO THE HOST" : "THE HOST IS STILL AT WORK" } : null;
            if (seen.Left >= 0)
            {
                var stops = seen.Hosting && keyFree;
                return new LineWords { Before = "SHIFT STARTS IN " + seen.Left, More = stops ? "STOP" : "", Does = stops ? CrewDoes.Stop : CrewDoes.Nothing };
            }
            var many = seen.AllReady.Length + " OF " + seen.Players.Length + " READY";
            if (!onBoard) return new LineWords { After = "START SHIFT", More = many, Does = CrewDoes.Game };
            var starts = seen.Hosting && keyFree && seen.Crew.Ship != "";
            return new LineWords { After = starts ? "START SHIFT" : "", More = many, Does = starts ? CrewDoes.Start : CrewDoes.Nothing };
        }

        // The big button of the job board, and the small text under the card. key: the ship's on that page, or 0.
        public static ButtonWords Button(CrewSeen seen, CrewPage page, int key)
        {
            var unready = new ButtonWords { Says = Unready, Does = CrewDoes.NotReady };
            if (seen.Together && seen.Hosting && seen.Ready && page != CrewPage.Bay && key != 0 && key == seen.Chosen) return unready;   // they have chosen it, and that made them ready
            if (!seen.Together || page == CrewPage.Own || (page != CrewPage.Listed && seen.Joins)) return new ButtonWords { Does = CrewDoes.Game, Shown = page != CrewPage.Empty };
            if (page == CrewPage.Listed)
            {
                if (seen.Hosting) return new ButtonWords { Does = CrewDoes.Game };
                return seen.Vote == key && key != 0 ? new ButtonWords { Says = "TAKE VOTE BACK", Does = CrewDoes.Unvote } : new ButtonWords { Says = "VOTE FOR SHIP", Does = CrewDoes.Vote };
            }
            if (page == CrewPage.Empty && seen.Hosting) return new ButtonWords { Does = CrewDoes.Game, Shown = false };   // there is no ship to start with
            return seen.Ready ? unready : new ButtonWords { Says = Ready, Does = CrewDoes.Ready };
        }

        // The line on a ship's page, after "VOTES:". Empty: nobody would like it.
        public static string Votes(CrewSeen seen, int key) { return seen.Home ? string.Join(", ", seen.Voters(key).Select(i => seen.Names[i].ToUpperInvariant()).ToArray()) : ""; }

        // Whether to start without those who can't get ready yet. A name on each line, as they can be long. calls: how many of them a scene of
        // the story holds. In the Hab of the host's ship those are brought along like the others. In a career of their own they aren't, as they
        // haven't said READY, but they can still press it.
        public static string[] Ask(string[] names, int calls)
        {
            var many = names.Length > 1;
            var why = calls == 0 ? (many ? "aren't in the Hab yet." : "isn't in the Hab yet.") : calls == names.Length ? (many ? "are still in a call." : "is still in a call.") : "can't get ready yet.";
            return names.Concat(new[] { why, "---", calls == 0 ? "They'll be brought along." : "They can still come along." }).ToArray();
        }

        // The same where the question box can't be, at the top of the screen.
        public static string AskInARow(string[] names, int calls)
        {
            return (calls == 0 ? "Not in the Hab yet: " : calls == names.Length ? "Still in a call: " : "Can't get ready yet: ") + string.Join(", ", names) + ". Start once more to go anyway; "
                + (calls == 0 ? "they'll be brought along." : "they can still come along.");
        }

        // The main menu's card, for a guest there. They can't come along from the main menu, so they are never ready on it.
        public static MenuRow[] Menu(CrewSeen seen)
        {
            if (!seen.Together) return new MenuRow[0];
            return seen.Players.Select(i =>
            {
                var here = i == seen.Me;
                return new MenuRow
                {
                    Label = here ? "YOU:" : i == 0 ? "HOST:" : "PLAYER " + (i + 1) + ":", Name = seen.Names[i], Ready = !here && seen.Home && seen.Is(i) == Standing.Ready,
                    Says = here ? "IN THE MAIN MENU" : Of(seen.Is(i))
                };
            }).ToArray();
        }

        // Everything above in one text. As long as that is the same, nothing has to be written again.
        public static string All(CrewSeen seen)
        {
            var c = seen.Crew;
            return !seen.Together ? "" : string.Join("|", new[]
            {
                c.Round.ToString(), seen.Left.ToString(), c.Ship, seen.Hosting + "" + seen.Joins + seen.Own + seen.Shared, seen.Me.ToString(), seen.Next.ToString(),
                string.Join(",", seen.Players.Select(i => i + ":" + seen.Names[i] + ":" + seen.Is(i) + ":" + seen.VoteOf(i)).ToArray()),
                string.Join(",", c.Offers.Select(o => o.Key + ":" + o.Name).ToArray())
            });
        }
    }
}
