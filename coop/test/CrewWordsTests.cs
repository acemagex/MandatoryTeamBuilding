// What the Hab says about the crew: every case of the tables in docs\design\native-crew.md.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("words")]
        static void CrewWordsGroup()
        {
            Test("a row for each player, with their own word first", CrewWordsTests.Rows);
            Test("a guest's Hab while the host isn't in theirs", CrewWordsTests.HostAway);
            Test("the green line for the host and for a guest, on the board and in the room", CrewWordsTests.Line);
            Test("the job board's big button on every page", CrewWordsTests.Button);
            Test("who voted, and which ship is the next", CrewWordsTests.Votes);
            Test("alone, and with nothing heard, everything stays the game's", CrewWordsTests.Alone);
            Test("the question and the main menu's card", CrewWordsTests.Others);
            Test("whatever a screen shows, it is written again when that changes", CrewWordsTests.Again);
        }
    }

    static class CrewWordsTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static void Same(string got, string want, string when) { Check(got == want, when + ": \"" + got + "\" instead of \"" + want + "\""); }

        const int Round = 77;

        // Ace hosts, Sam and Alex are guests. 5 and 6 are on the board, and the bay's ship is chosen.
        static CrewSeen Seen(int me, int[] ready = null, int left = -1)
        {
            var offers = new[] { new Offer { Key = 5, Name = "Filsinger III" }, new Offer { Key = 6, Name = "Mule" } };
            return new CrewSeen
            {
                Crew = new Crew { Round = Round, Left = left, Ship = "Gecko", Ready = ready ?? new int[0], Offers = offers }, Hosting = me == 0, Me = me, Left = left,
                Ready = ready != null && ready.Contains(me), Names = new Dictionary<int, string> { { 1, "Sam" }, { 0, "Ace" }, { 2, "Alex" } }
            };
        }

        static string Told(LineWords l) { return l == null ? "the game's" : string.Join(" ", new[] { l.Before, l.Does == CrewDoes.Nothing ? "" : "[T]", l.After, l.More == "" ? "" : "(" + l.More + ")", l.Does.ToString() }.Where(p => p != "").ToArray()); }
        static string Told(ButtonWords b) { return (b.Shown ? b.Says ?? "the game's" : "no button") + " " + b.Does; }
        static string Told(CrewRow r) { return r.Name + " " + r.Tag + " " + r.Says; }

        public static void Rows()
        {
            var seen = Seen(1, new[] { 0 });
            seen.Crew.Away = new[] { 2 };
            Same(string.Join("; ", CrewWords.Rows(seen).Select(Told).ToArray()), "Ace HOST READY; Sam YOU NOT READY; Alex  END SCREEN", "as a guest");
            seen.Crew.Calls = new[] { 1, 2 };
            Same(string.Join("; ", CrewWords.Rows(seen).Select(Told).ToArray()), "Ace HOST READY; Sam YOU IN A CALL; Alex  END SCREEN", "held by a scene of the story");
            seen.Crew.Away = new int[0]; seen.Crew.Calls = new[] { 0, 2 }; seen.Crew.Ready = new int[0];
            Same(string.Join("; ", CrewWords.Rows(seen).Select(Told).ToArray()), "Ace HOST IN A CALL; Sam YOU NOT READY; Alex  IN A CALL", "the host and somebody else");
            seen.Crew.Ready = new[] { 0 };
            seen.Ready = true;
            Same(Told(CrewWords.Rows(seen)[1]), "Sam YOU READY", "pressed, and the host doesn't know it yet");
            seen = Seen(1, new[] { 0, 1 }); seen.Ready = false;
            Same(Told(CrewWords.Rows(seen)[1]), "Sam YOU NOT READY", "taken back, and the host doesn't know it yet");
            Same(string.Join("; ", CrewWords.Rows(Seen(0, new[] { 1 })).Select(Told).ToArray()), "Ace YOU NOT READY; Sam  READY; Alex  NOT READY", "as the host");
            seen = Seen(1); seen.Crew.Ready = new[] { 3 }; seen.Crew.Away = new[] { 3 };
            Check(CrewWords.Rows(seen).Length == 3 && seen.AllReady.Length == 0, "somebody who isn't connected any more has a row, or counts as ready");
        }

        // The host isn't in the Hab, and says nothing about anybody. A guest still sees everyone (the owner, 27 December 2026).
        static CrewSeen Away(bool shared, bool own = true)
        {
            var seen = Seen(1); seen.Crew = new Crew(); seen.Own = own; seen.Shared = shared;
            return seen;
        }

        public static void HostAway()
        {
            Func<CrewSeen, string> rows = s => string.Join("; ", CrewWords.Rows(s).Select(Told).ToArray());
            Same(rows(Away(true)), "Ace HOST AT WORK; Sam YOU NOT READY; Alex  NOT READY", "the host at work");
            Same(rows(Away(true, false)), "Ace HOST AT WORK; Sam YOU NOT READY; Alex  NOT READY", "the same in the Hab of the host's ship");
            Same(rows(Away(false)), "Ace HOST NO SHIP YET; Sam YOU NOT READY; Alex  NOT READY", "the host in the main menu");
            var seen = Away(true); seen.Ready = true; seen.InShip = new[] { 0, 2 };
            Same(rows(seen), "Ace HOST AT WORK; Sam YOU READY; Alex  AT WORK", "ready, and somebody else is in the ship");
            seen.InShip = new[] { 1, 3 };
            Same(rows(seen), "Ace HOST AT WORK; Sam YOU READY; Alex  NOT READY", "the player's own row says their own word, and nobody else gets one");
            seen.Crew.Round = Round; seen.InShip = new[] { 2 };
            Same(rows(seen), "Ace HOST NOT READY; Sam YOU READY; Alex  NOT READY", "the host is home, and says how everybody is");
            var host = Seen(0); host.Crew = new Crew(); host.Shared = true;
            Same(rows(host), "", "the host's own Hab isn't there yet");

            Func<CrewSeen, string> line = s => Told(CrewWords.Line(s, true));
            Same(line(Away(true)), "(READY TAKES YOU TO THE HOST) Nothing", "in their own career");
            seen = Away(true); seen.Ready = true;
            Same(line(seen), "(THE HOST IS STILL AT WORK) Nothing", "the same, ready");
            seen = Away(true); seen.Joins = true;
            Same(line(seen), "(THE HOST IS STILL AT WORK) Nothing", "the same, and they can't come along");
            Same(line(Away(true, false)), "(THE HOST IS STILL AT WORK) Nothing", "in the host's ship");
            Same(line(Away(false)), "(THE HOST HAS NO SHIP YET) Nothing", "nowhere to go yet");
            foreach (var shared in new[] { true, false }) Same(Told(CrewWords.Line(Away(shared), false)), "the game's", "in the room, a ship " + shared);

            foreach (var page in new[] { CrewPage.Bay, CrewPage.Empty }) Same(Told(CrewWords.Button(Away(true), page, 9)), "READY Ready", "their own ship is in the bay, page " + page);
        }

        public static void Line()
        {
            foreach (var board in new[] { true, false })
            {
                Same(Told(CrewWords.Line(Seen(0, new[] { 0 }), board)), "[T] START SHIFT (1 OF 3 READY) " + (board ? "Start" : "Game"), "host, on the board " + board);
                Same(Told(CrewWords.Line(Seen(1, new[] { 0, 1 }), board)), board ? "(2 OF 3 READY) Nothing" : "[T] START SHIFT (2 OF 3 READY) Game", "guest, on the board " + board);
                Same(Told(CrewWords.Line(Seen(0, null, 8), board)), "SHIFT STARTS IN 8 [T] (STOP) Stop", "host, counting, on the board " + board);
                Same(Told(CrewWords.Line(Seen(1, null, 8), board)), "SHIFT STARTS IN 8 Nothing", "guest, counting, on the board " + board);
                Same(Told(CrewWords.Line(Seen(0, null, 0), board)), "SHIFT STARTS IN 0 [T] (STOP) Stop", "host, the last moment, on the board " + board);
            }
            Same(Told(CrewWords.Line(Seen(0, null, 8), true, false)), "SHIFT STARTS IN 8 Nothing", "counting where the key does something else");
            Same(Told(CrewWords.Line(Seen(0), true, false)), "(0 OF 3 READY) Nothing", "where the key does something else");
            var seen = Seen(0, new[] { 1 }); seen.Crew.Ship = "";
            Same(Told(CrewWords.Line(seen, true)), "(1 OF 3 READY) Nothing", "with no ship to start with");
            seen = Seen(1); seen.Crew = new Crew(); seen.Shared = true;
            Same(Told(CrewWords.Line(seen, true)), "(THE HOST IS STILL AT WORK) Nothing", "guest, the host at work, on the board");
            Same(Told(CrewWords.Line(seen, false)), "the game's", "guest, the host at work, in the room");
            seen = Seen(0); seen.Crew = new Crew();
            Same(Told(CrewWords.Line(seen, true)), "the game's", "the host's own Hab isn't there yet");
        }

        public static void Button()
        {
            Func<int, CrewPage, bool, string> says = (me, page, ready) => Told(CrewWords.Button(Seen(me, ready ? new[] { me } : null), page, 5));
            foreach (var me in new[] { 0, 1 })
            {
                Same(says(me, CrewPage.Bay, false), "READY Ready", "player " + me);
                Same(says(me, CrewPage.Bay, true), "UNREADY NotReady", "player " + me);
                Same(says(me, CrewPage.Own, false), "the game's Game", "a ship of the player's own game, player " + me);
            }
            Same(says(0, CrewPage.Listed, false), "the game's Game", "the host, on another ship");
            Same(says(1, CrewPage.Listed, false), "VOTE FOR SHIP Vote", "a guest, on another ship");
            Same(says(0, CrewPage.Empty, false), "no button Game", "the host, with an empty bay");
            Same(says(1, CrewPage.Empty, false), "READY Ready", "a guest, with an empty bay");
            var seen = Seen(1); seen.Vote = 5;
            Same(Told(CrewWords.Button(seen, CrewPage.Listed, 5)), "TAKE VOTE BACK Unvote", "the ship voted for");
            Same(Told(CrewWords.Button(seen, CrewPage.Listed, 6)), "VOTE FOR SHIP Vote", "another one than voted for");
            // Choosing another ship makes the host ready, so they can take it back on that ship's page, also when it is one of the story's.
            seen = Seen(0, new[] { 0 }); seen.Next = 5;
            foreach (var page in new[] { CrewPage.Listed, CrewPage.Own })
            {
                Same(Told(CrewWords.Button(seen, page, 5)), "UNREADY NotReady", "the host, on the ship they have chosen, page " + page);
                Same(Told(CrewWords.Button(seen, page, 6)), "the game's Game", "the host, on another one than they have chosen, page " + page);
            }
            Same(Told(CrewWords.Button(seen, CrewPage.Bay, 9)), "UNREADY NotReady", "the host, on the ship in the bay, with another one chosen");
            seen.Ready = false;
            Same(Told(CrewWords.Button(seen, CrewPage.Listed, 5)), "the game's Game", "not ready any more");
            // The host is at work. A guest who can't go in now says that they'll come along; one who can has the game's own start.
            seen = Seen(1); seen.Crew = new Crew();
            Same(Told(CrewWords.Button(seen, CrewPage.Bay, 0)), "READY Ready", "waiting for the host");
            seen.Ready = true;
            Same(Told(CrewWords.Button(seen, CrewPage.Bay, 0)), "UNREADY NotReady", "waiting for the host, ready");
            seen.Joins = true;
            Same(Told(CrewWords.Button(seen, CrewPage.Bay, 0)), "the game's Game", "into the shift that the host is in");
            Same(Told(CrewWords.Button(seen, CrewPage.Listed, 5)), "VOTE FOR SHIP Vote", "a vote meanwhile");
        }

        public static void Votes()
        {
            var seen = Seen(1); seen.Crew.Votes = new Dictionary<int, int> { { 2, 5 }, { 1, 6 } }; seen.Vote = 5;
            Same(CrewWords.Votes(seen, 5), "SAM, ALEX", "a guest's own vote counts at once");
            Same(CrewWords.Votes(seen, 6), "", "the one from before it");
            Same(CrewWords.Votes(seen, 0), "", "no ship");
            seen.Vote = 0;
            Same(CrewWords.Votes(seen, 0), "", "no ship, while somebody has no vote");
            Check(seen.Chosen == 0, "the ship in the bay has the tab of another one");
            seen.Crew.Ship = "Mule";
            Check(seen.Chosen == 6, "the host's choice, as a guest sees it");
            seen.Crew.Offers[0].Name = "Mule";
            Check(seen.Chosen == 0, "two ships of the same name");
            seen = Seen(0); seen.Crew.Ship = "Mule"; seen.Next = 5;
            Check(seen.Chosen == 5, "the host knows which one it is");
            seen.Crew.Round = 0;
            Check(seen.Chosen == 0 && CrewWords.Votes(seen, 5) == "", "at work");
        }

        public static void Alone()
        {
            var nobody = Seen(0); nobody.Names.Remove(1); nobody.Names.Remove(2);
            nobody.Ready = true; nobody.Next = 5;
            var nothing = Seen(1); nothing.Crew = null; nothing.Ready = true;
            foreach (var seen in new[] { nobody, nothing })
            {
                Check(CrewWords.Rows(seen).Length == 0 && CrewWords.Menu(seen).Length == 0 && CrewWords.Votes(seen, 5) == "" && seen.Chosen == 0 && CrewWords.All(seen) == "", "something is shown");
                foreach (var board in new[] { true, false }) Check(CrewWords.Line(seen, board) == null, "the line isn't the game's");
                foreach (CrewPage page in Enum.GetValues(typeof(CrewPage))) Same(Told(CrewWords.Button(seen, page, 5)), page == CrewPage.Empty ? "no button Game" : "the game's Game", "the button on the page " + page);
            }
        }

        public static void Others()
        {
            Func<int, string[], string> ask = (calls, names) => string.Join("/", CrewWords.Ask(names, calls)), row = (calls, names) => CrewWords.AskInARow(names, calls);
            Same(ask(0, new[] { "Sam" }), "Sam/isn't in the Hab yet./---/They'll be brought along.", "one");
            Same(ask(0, new[] { "Sam", "Alex" }), "Sam/Alex/aren't in the Hab yet./---/They'll be brought along.", "two");
            Same(ask(1, new[] { "Sam" }), "Sam/is still in a call./---/They can still come along.", "one in a call");
            Same(ask(2, new[] { "Sam", "Alex" }), "Sam/Alex/are still in a call./---/They can still come along.", "two in a call");
            Same(ask(1, new[] { "Sam", "Alex" }), "Sam/Alex/can't get ready yet./---/They can still come along.", "one of each");
            Same(row(0, new[] { "Sam" }), "Not in the Hab yet: Sam. Start once more to go anyway; they'll be brought along.", "one, in a row");
            Same(row(1, new[] { "Sam" }), "Still in a call: Sam. Start once more to go anyway; they can still come along.", "one in a call, in a row");
            Same(row(1, new[] { "Sam", "Alex" }), "Can't get ready yet: Sam, Alex. Start once more to go anyway; they can still come along.", "one of each, in a row");
            Func<CrewSeen, string> menu = s => string.Join("; ", CrewWords.Menu(s).Select(m => m.Label + " " + m.Name + " " + m.Says + (m.Ready ? "!" : "")).ToArray());
            var seen = Seen(2, new[] { 1, 2 });
            Same(menu(seen), "HOST: Ace NOT READY; PLAYER 2: Sam READY!; YOU: Alex IN THE MAIN MENU", "the main menu's card");
            seen.Crew.Round = 0; seen.Shared = true;
            Same(menu(seen), "HOST: Ace AT WORK; PLAYER 2: Sam NOT READY; YOU: Alex IN THE MAIN MENU", "the main menu's card, the host at work");
            seen.InShip = new[] { 0, 1 };
            Same(menu(seen), "HOST: Ace AT WORK; PLAYER 2: Sam AT WORK; YOU: Alex IN THE MAIN MENU", "the same, with somebody else in the ship");
            seen.Shared = false; seen.InShip = new int[0];
            Same(menu(seen), "HOST: Ace NO SHIP YET; PLAYER 2: Sam NOT READY; YOU: Alex IN THE MAIN MENU", "the host in the main menu too");
        }

        // The screens are only written again when All says something else. So whatever they show has to be in it.
        public static void Again()
        {
            var changes = new Dictionary<string, Action<CrewSeen>>
            {
                { "ready", s => s.Ready = true }, { "somebody else ready", s => s.Crew.Ready = new[] { 2 } }, { "the end screen", s => s.Crew.Away = new[] { 2 } }, { "a call", s => s.Crew.Calls = new[] { 2 } }, { "the seconds", s => s.Left = 4 },
                { "a vote", s => s.Vote = 6 }, { "somebody else's vote", s => s.Crew.Votes[2] = 6 }, { "a name", s => s.Names[2] = "Alexa" }, { "somebody gone", s => s.Names.Remove(2) }, { "the ship", s => s.Crew.Ship = "Mule" },
                { "no ship", s => s.Crew.Ship = "" }, { "at work", s => s.Crew.Round = 0 }, { "joins", s => s.Joins = true }, { "their own career", s => s.Own = true }, { "the host has a ship", s => s.Shared = true }, { "a new offer", s => s.Crew.Offers = new Offer[0] }
            };
            foreach (var change in changes)
            {
                var before = Seen(1); var after = Seen(1);
                Same(CrewWords.All(after), CrewWords.All(before), "nothing has changed");
                change.Value(after);
                Check(CrewWords.All(after) != CrewWords.All(before), change.Key + " changed, and nothing is written again");
            }
            var none = Away(true); var there = Away(true); there.InShip = new[] { 2 };
            Check(CrewWords.All(none) != CrewWords.All(there), "somebody came into the ship, and nothing is written again");
            var host = Seen(0); var chose = Seen(0); chose.Next = 5;
            Check(CrewWords.All(host) != CrewWords.All(chose), "the host's choice changed, and nothing is written again");
        }
    }
}
