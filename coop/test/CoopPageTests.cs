// The co-op menu's rows, questions and chosen row: every case of docs\design\co-op-menu.md.
using System;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("coopmenu")]
        static void CoopMenuGroup()
        {
            Test("alone: host, who can be joined, and help", CoopPageTests.Alone);
            Test("without Steam, in the training, and while it waits, nothing can be pressed that can't work", CoopPageTests.Cant);
            Test("a guest whose host is gone reads that, and not that they are joining", CoopPageTests.Lost);
            Test("the crew, from the host's side and from a guest's", CoopPageTests.Crew);
            Test("the crew between two shifts", CoopPageTests.Home);
            Test("from outside the ship the host is still in it", CoopPageTests.Outside);
            Test("a guest who isn't in the host's ship gets a way back", CoopPageTests.Astray);
            Test("without a career they are told to choose one first, as only then there is a CO-OP", CoopPageTests.NoCareer);
            Test("whom a host can invite", CoopPageTests.Invites);
            Test("the crew's rules, and a guest sees the host's in grey", CoopPageTests.Rules);
            Test("one step further, and the mouse on a slider", CoopPageTests.Steps);
            Test("the player's own four", CoopPageTests.Yours);
            Test("the crew's line in the pause menu", CoopPageTests.Line);
            Test("it asks before it ends something for others", CoopPageTests.Asks);
            Test("why joining didn't work, in plain words", CoopPageTests.Failed);
            Test("the chosen row goes over the heads and stays when others come and go", CoopPageTests.Cursor);
            Test("more rows than fit", CoopPageTests.Scrolls);
            Test("the main menu's column has room for our button and one more", CoopPageTests.Column);
        }
    }

    static class CoopPageTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static void Same(string got, string want, string when) { Check(got == want, when + ":\n" + got + "\ninstead of\n" + want); }

        static CoopPlayer Player(int id, string name, int ping, CoopWhere where) => new CoopPlayer { Id = id, Name = name, Ping = ping, Where = where };
        static CoopFriend Friend(ulong id, string name, bool hosts = false, bool invited = false) => new CoopFriend { Id = id, Name = name, Hosts = hosts, Invited = invited };

        // Ace hosts. Sam and Alex are there.
        static CoopSeen Seen(CoopLink link, int me = 0) => new CoopSeen
        {
            Link = link, Me = me, Steam = true,
            Players = link != CoopLink.Hosting && link != CoopLink.Guest ? new CoopPlayer[0] : new[] { Player(2, "Alex", 420, CoopWhere.Coming), Player(0, "Ace", 20, CoopWhere.InShip), Player(1, "Sam", 160, CoopWhere.InShip) }
        };

        static CoopRow[] Rows(CoopSeen seen, CoopTab tab = CoopTab.Crew) => CoopWords.Rows(tab, seen, Dials.List);

        // A head in brackets, and the button of a row in arrows. Grey rows have a minus before them.
        static string Told(CoopRow r) => (r.Grey ? "-" : "") + (r.Shape == CoopShape.Head ? "(" + r.Name + ")" : r.Name) + (r.Tag == "" ? "" : ", " + r.Tag) + (r.Says == "" ? "" : ": " + r.Says)
            + (r.Signal == CoopSignal.None ? "" : " " + r.Signal) + (r.Button == "" ? "" : " <" + r.Button + ">");
        static string Told(CoopRow[] rows) => string.Join("\n", rows.Select(Told).ToArray());
        static CoopRow Of(CoopRow[] rows, CoopDoes does) => rows.First(r => r.Does == does);

        public static void Alone()
        {
            var seen = Seen(CoopLink.None);
            Same(Told(Rows(seen)), "(Host)\nHost for Steam friends <Host>\n(Join a friend)\n-No friend is hosting right now\n(Help)\nReport a problem <Write>", "no friend hosts");
            Check(Of(Rows(seen), CoopDoes.Host).About.Contains("continue your career"), "in the main menu it says what comes next");
            seen.AtWork = true;
            Check(!Of(Rows(seen), CoopDoes.Host).About.Contains("continue your career"), "at work the career is there already");
            seen.Friends = new[] { Friend(7, "Sam", true), Friend(8, "Alex"), Friend(9, "Robin", true) };
            Same(Told(Rows(seen).Where(r => r.Does == CoopDoes.Join).ToArray()), "Sam, is hosting <Join>\nRobin, is hosting <Join>", "only those who host");
            Check(Rows(seen).Where(r => r.Does == CoopDoes.Join).Select(r => r.Friend).SequenceEqual(new ulong[] { 7, 9 }), "each row knows its friend");
        }

        public static void Cant()
        {
            var seen = Seen(CoopLink.None); seen.Steam = false;
            Same(Told(Rows(seen)), "(Steam isn't ready)\n-Host for Steam friends <Host>\n(Join a friend)\n-No friends to show without Steam\n(Help)\nReport a problem <Write>", "without Steam");
            Same(Of(Rows(seen), CoopDoes.Host).About, CoopWords.NoSteam, "what to do about it");
            seen.AtWork = true;
            Same(Of(Rows(seen), CoopDoes.Host).About, CoopWords.NoSteamAtWork, "and at work");
            Check(!Of(Rows(seen), CoopDoes.Host).Works && Of(Rows(seen), CoopDoes.Host).CanBeChosen, "a grey row does nothing, and still says why");

            seen = Seen(CoopLink.None); seen.CantHost = "You can't host in the training.";
            var host = Of(Rows(seen), CoopDoes.Host);
            Check(!host.Works && host.About == seen.CantHost, "in the training");

            seen = Seen(CoopLink.Asking); seen.Friends = new[] { Friend(7, "Sam", true) };
            Same(Told(Rows(seen)), "(Host)\nCreating a session <Cancel>\n(Join a friend)\n-Sam, is hosting <Join>\n(Help)\nReport a problem <Write>", "while Steam makes one");
            seen.Link = CoopLink.Joining;
            Check(Told(Rows(seen)).Contains("Joining <Cancel>") && Of(Rows(seen), CoopDoes.Cancel).Works, "while the host hasn't answered");
        }

        // The host was there, and isn't any more.
        public static void Lost()
        {
            var seen = Seen(CoopLink.Lost, 1); seen.AtWork = true; seen.Friends = new[] { Friend(7, "Sam", true) };
            Same(Told(Rows(seen)), "(Session)\nConnection lost <Leave>\n(Join a friend)\n-Sam, is hosting <Join>\n(Help)\nReport a problem <Write>", "while this PC tries to reach them");
            Same(Of(Rows(seen), CoopDoes.Cancel).About, "Trying to reach the host again.\nYou can go on alone. To host or join somebody, leave first.", "what it is doing");
            seen.Link = CoopLink.Over; seen.Why = "the host has gone home";
            Same(Told(Rows(seen).Take(2).ToArray()), "(Session)\nThe session has ended <Leave>", "when nothing is tried any more");
            Check(Of(Rows(seen), CoopDoes.Cancel).About.StartsWith("The host has gone home.\nYou can go on alone.") && !Told(Rows(seen)).Contains("Joining"), "with the host's reason, and it isn't joining");
            Check(CoopWords.Before(CoopDoes.Cancel, seen) == null, "there is nobody left to ask about");
            Same(CoopWords.Line(Seen(CoopLink.Lost, 1)) + "/" + CoopWords.Line(seen), "connection lost/the session has ended", "in the pause menu");
        }

        public static void Crew()
        {
            var seen = Seen(CoopLink.Hosting);
            Same(Told(Rows(seen)), "(Crew, 3 of 4)\nAce, You, host: In the ship\nSam: In the ship Slow\nAlex: Not in the ship yet Bad\n(Invite)\nInvite friends <Open Steam>\n(Session)\nReport a problem <Write>\nEnd session <End>", "as the host");
            seen = Seen(CoopLink.Guest, 1);
            Same(Told(Rows(seen)), "(Crew, 3 of 4)\nAce, Host: In the ship Good\nSam, You: In the ship\nAlex: Not in the ship yet Bad\n(Session)\nReport a problem <Write>\nDisconnect <Leave>", "as a guest");
            Check(Rows(seen).Where(r => r.Suit >= 0).Select(r => r.Suit).SequenceEqual(new[] { 0, 1, 2 }), "each with their own suit's colour");
            Check(!Rows(seen).First(r => r.Suit == 0).CanBeChosen, "there is nothing to read about a player who is all right");
            seen.Players[0].Different = "2 parts";
            var row = Rows(seen).First(r => r.Suit == 2);
            Check(row.Says == "Their ship is different" && row.CanBeChosen && row.About.Contains("2 parts"), "a ship that is different says so, and what");
            seen.Players = new[] { Player(0, "Ace", -1, CoopWhere.NoShip) };
            Same(Told(Rows(seen).Where(r => r.Suit == 0).ToArray()), "Ace, Host: No ship yet", "no ping yet, and no ship");
            Check(Of(Rows(seen), CoopDoes.Report).About.Contains("Ace gets it too"), "a guest's report goes to the host");
        }

        // Between two shifts. Nobody is in the ship then, whatever this PC heard last.
        public static void Home()
        {
            var crew = new Crew { Round = 5, Ready = new[] { 1 }, Away = new[] { 2 } };
            CoopSeen At(CoopLink link, int me)
            {
                var seen = Seen(link, me);
                seen.Players = seen.Players.Concat(new[] { Player(3, "Robin", 30, CoopWhere.InShip) }).ToArray();
                foreach (var player in seen.Players) player.Where = player.Id == me ? CoopWhere.InHab : CoopPlayer.WhileHome(crew, player.Id);
                return seen;
            }
            string Crews(CoopSeen seen) => Told(Rows(seen).Where(r => r.Suit >= 0).ToArray());
            Same(Crews(At(CoopLink.Hosting, 0)), "Ace, You, host: In the Hab\nSam: Ready Slow\nAlex: On the end screen Bad\nRobin: Not ready Good", "as the host");
            Same(Crews(At(CoopLink.Guest, 1)), "Ace, Host: In the Hab Good\nSam, You: In the Hab\nAlex: On the end screen Bad\nRobin: Not ready Good", "as a guest");
            crew.Calls = new[] { 0, 3 };
            Same(Crews(At(CoopLink.Guest, 1)), "Ace, Host: In a call Good\nSam, You: In the Hab\nAlex: On the end screen Bad\nRobin: In a call Good", "while a scene of the story holds two of them");
            var gone = At(CoopLink.Guest, 1); gone.Astray = true;
            Check(Crews(gone).Contains("Sam, You: In the Hab") && Rows(gone).Any(r => r.Does == CoopDoes.GoThere), "who left the ship for their own Hab is there, and can still go back");
        }

        // The host is at work. Whoever isn't in their ship gets no positions, so only the host's place is known then.
        public static void Outside()
        {
            string Place(int player, bool ship, bool here, bool moved) => CoopWords.Where(CoopPlayer.AtWork(player, ship, here, moved));
            Same(Place(0, true, false, false) + "/" + Place(2, true, false, false), "In the ship/", "from outside: the host is in it, and nothing is said about the others");
            Same(Place(0, true, true, false) + "/" + Place(2, true, true, true) + "/" + Place(2, true, true, false), "In the ship/In the ship/Not in the ship yet", "from inside, whoever moves is in it too");
            Same(Place(0, false, false, false) + "/" + Place(2, false, false, false), "No ship yet/No ship yet", "without a ship");
            var seen = Seen(CoopLink.Guest, 1); seen.Astray = true;
            foreach (var player in seen.Players) player.Where = player.Id == 1 ? CoopWhere.Out : CoopPlayer.AtWork(player.Id, true, false, false);
            Same(Told(Rows(seen).Where(r => r.Suit >= 0).ToArray()), "Ace, Host: In the ship Good\nSam, You: Not in the ship\nAlex Bad", "the rows of a guest who has left it");
        }

        public static void Astray()
        {
            var seen = Seen(CoopLink.Guest, 1); seen.Astray = true; seen.Why = "You left the ship."; seen.Players[2].Where = CoopWhere.Out;
            Same(Told(Rows(seen)), "(Crew, 3 of 4)\nAce, Host: In the ship Good\nSam, You: Not in the ship\nAlex: Not in the ship yet Bad\n(Ace's ship)\nYou are not in it <Go there>\n(Session)\nReport a problem <Write>\nDisconnect <Leave>", "left the ship");
            Same(Of(Rows(seen), CoopDoes.GoThere).About, "You left the ship.\nJoins Ace again and loads the ship as it is now.", "why, and what the button does");
            seen = Seen(CoopLink.Hosting); seen.Astray = true;
            Check(Rows(seen).All(r => r.Does != CoopDoes.GoThere), "a host has nowhere to go back to");
        }

        // On the page with the careers there is no CO-OP. The reason on our page stays the same, also when they chose a career since it was said.
        public static void NoCareer()
        {
            const string Out = "You're not in the host's ship any more.";
            Same(Out + CoopWords.JoinAgain(true), Out + " To go back, choose or start a career. Then open CO-OP in the menu and choose GO THERE.", "without a career");
            Same(Out + CoopWords.JoinAgain(false), Out + " To go back, open CO-OP in the menu and choose GO THERE.", "with one");
            Same(CoopWords.HostHint(true), "To let friends join you, choose or start a career. Then open CO-OP in the menu and choose HOST.", "the hint about hosting");
            foreach (var way in new[] { CoopWords.JoinAgain(true), CoopWords.JoinAgain(false), CoopWords.ByF8, "" }) Same(CoopWords.WithoutWay(Out + way), Out, "the reason alone");
        }

        public static void Invites()
        {
            var seen = Seen(CoopLink.Hosting); seen.Friends = new[] { Friend(7, "Sam"), Friend(8, "Robin"), Friend(9, "Kim", false, true) };
            Same(Told(Rows(seen).Where(r => r.Does == CoopDoes.Invite).ToArray()), "Robin, is in the game <Invite>\nKim, is in the game <Invited>", "Sam is here already");
            seen.Players = seen.Players.Concat(new[] { Player(3, "Robin", 30, CoopWhere.InShip) }).ToArray();
            Check(Told(Rows(seen)).Contains("(Invite)\n-The crew is full\n(Session)"), "four are the most");
            seen = Seen(CoopLink.Hosting); seen.HomeNetwork = true;
            Check(Told(Rows(seen)).Contains("(Invite)\n-Hosting on your home network") && Rows(seen).All(r => r.Does != CoopDoes.OpenSteam), "Steam has no part in that one");
            Check(Rows(Seen(CoopLink.Guest, 1)).All(r => r.Does != CoopDoes.Invite && r.Does != CoopDoes.OpenSteam), "only the host invites");
        }

        public static void Rules()
        {
            var list = Dials.List; var speed = Dials.Throw.Speed;
            var rows = Rows(Seen(CoopLink.None), CoopTab.Rules);
            Same(rows[0].Name, "They count when you host", "alone");
            Same(Rows(Seen(CoopLink.Hosting), CoopTab.Rules)[0].Name, "Changes reach the others at once", "as the host");
            Check(rows.Skip(1).Select(r => r.Dial).SequenceEqual(list.Crew) && rows.Skip(1).All(r => r.Works && r.About == r.Dial.About), "all of the crew's rules, in their order, each with what it does");
            Check(rows.Skip(1).All(r => r.Shape == (r.Dial.OnOff ? CoopShape.Switch : CoopShape.Slider) && r.Share >= 0 && r.Share <= 1), "switches and sliders");
            Check(list.Turn(speed, 0) == null && Rows(Seen(CoopLink.None), CoopTab.Rules).First(r => r.Dial == speed).Says == "Off", "no speed is off");

            // Connected to a host who has other rules.
            var own = speed.Own; var other = list.Crew.First(d => d.OnOff);
            var set = list.Set(); var at = Array.IndexOf(list.All, speed); var on = Array.IndexOf(list.All, other);
            set.Places = new[] { at, on }.OrderBy(i => i).ToArray(); set.Values = set.Places.Select(i => i == at ? 20f : other.Usual == 1 ? 0f : 1f).ToArray();
            list.Take(set);
            rows = Rows(Seen(CoopLink.Guest, 1), CoopTab.Rules);
            Same(rows[0].Name, "Set by Ace. You can only look", "as a guest");
            Check(rows.Skip(1).All(r => r.Grey && !r.Works && r.CanBeChosen), "grey, and can still be read");
            Same(rows.First(r => r.Dial == speed).Says, "20 m/s", "the host's speed, not one's own");
            Check(rows.First(r => r.Dial == other).On == (other.Usual != 1) && speed.Own == own, "the host's switch, and one's own values stay");
        }

        public static void Steps()
        {
            var on = Dials.Bump.Allowed; var pull = Dials.Tether.Strength;
            Check(CoopWords.Turned(on, 1) == 1 - on.Own && CoopWords.Turned(on, -1) == 1 - on.Own && CoopWords.Turned(on, 0) == null, "a switch goes over either way");
            Check(CoopWords.Turned(pull, 1) == pull.Own + pull.Step && CoopWords.Turned(pull, -1000) == pull.Least && CoopWords.Turned(pull, 1000) == pull.Most, "and a slider stops at its ends");
            foreach (var dial in Dials.List.Crew.Where(d => !d.OnOff))
            {
                Check(CoopWords.At(dial, -1) == dial.Least && CoopWords.At(dial, 2) == dial.Most, dial.Key + " at its ends");
                for (var i = 0; i <= 40; i++) Check(dial.Fits(CoopWords.At(dial, i / 40f)), dial.Key + " with the mouse at " + i + " of 40");
            }
        }

        public static void Yours()
        {
            var seen = Seen(CoopLink.None); seen.LevelMe = true; seen.Gore = 1; seen.Tools = 0.5f;
            Same(Told(Rows(seen, CoopTab.Yours)), "(Only for you. Nobody else's game changes)\nLevel me: Enabled\nText chat: Disabled\nGore: Reduced\nOther players' cutters and grapples: Low", "as they are set");
            seen.Tools = 0.35f;
            Check(Told(Rows(seen, CoopTab.Yours)).EndsWith("35%"), "a number from the settings file");
            Check(CoopWords.Louder(0.35f, 1) == 0.5f && CoopWords.Louder(0.35f, -1) == 0 && CoopWords.Louder(1.5f, 1) == 0 && CoopWords.Louder(1.5f, -1) == 1, "from there to the nearest");
            Check(CoopWords.Louder(1, 1) == 0 && CoopWords.Louder(0, -1) == 1 && CoopWords.Louder(0, 1) == 0.5f, "round at the ends, as the game's lists");
            Check(CoopWords.Round(2, 1, 3) == 0 && CoopWords.Round(0, -1, 3) == 2, "and so does the gore");
        }

        public static void Line()
        {
            Same(CoopWords.Line(Seen(CoopLink.Guest, 1)), "3 players. Ace 20 ms, Alex 420 ms", "as a guest");
            var seen = Seen(CoopLink.Hosting); seen.Players = new[] { Player(0, "Ace", -1, CoopWhere.InShip) };
            Same(CoopWords.Line(seen), "hosting, nobody has joined yet", "nobody there");
            Same(CoopWords.Line(Seen(CoopLink.Asking)) + "/" + CoopWords.Line(Seen(CoopLink.Joining)) + "/" + CoopWords.Line(Seen(CoopLink.None)), "creating a session/joining/off", "on the way");
        }

        public static void Asks()
        {
            var seen = Seen(CoopLink.Hosting);
            var ask = CoopWords.Before(CoopDoes.End, seen);
            Check(ask.Text.Contains("Alex and Sam are still playing") && ask.Yes == "End" && ask.No == "No" && !ask.Hold && !ask.Text.Contains("stay in the ship"), "who else is there");
            seen.AtWork = true;
            Check(CoopWords.Before(CoopDoes.End, seen).Text.Contains("stay in the ship"), "and what becomes of them");
            seen.Players = new[] { Player(0, "Ace", -1, CoopWhere.InShip) };
            Check(CoopWords.Before(CoopDoes.End, seen) == null, "alone in it there is nobody to ask for");
            Check(CoopWords.Before(CoopDoes.Leave, Seen(CoopLink.Guest, 1)).Text.Contains("Ace's session"), "a guest who leaves");
            Check(CoopWords.Before(CoopDoes.Report, seen) == null && CoopWords.Before(CoopDoes.Host, seen) == null, "nothing else asks");
            var end = CoopWords.EndShift(new[] { "Sam", "Alex", "Kim" });
            Check(end.Hold && end.Text.Contains("Sam, Alex and Kim") && end.Does == CoopDoes.EndShift, "the end of the shift is held");
            Check(CoopWords.LeaveSite(1).Text.StartsWith("1 cutter will") && CoopWords.LeaveSite(2).Text.StartsWith("2 cutters will") && CoopWords.LeaveSite(2).Hold, "leaving the site too");
            var two = new[] { "Sam", "Alex" };
            Check(CoopWords.BeforeGoing(true, true, true, two).Does == CoopDoes.EndShift && CoopWords.BeforeGoing(false, true, true, two).Does == CoopDoes.LeaveSite, "the host is asked before both");
            Check(CoopWords.BeforeGoing(true, true, false, two) == null && CoopWords.BeforeGoing(false, true, false, two).Does == CoopDoes.LeaveSite, "without the shared pay everybody ends their own shift");
            foreach (var home in new[] { true, false })
                Check(CoopWords.BeforeGoing(home, false, true, two) == null && CoopWords.BeforeGoing(home, true, true, new string[0]) == null, "a guest, and a host alone, get the game's own question");
        }

        public static void Failed()
        {
            // As Session.cs and Steam.cs say it.
            foreach (var why in new[] { "Couldn't connect. You and the host have different versions of the co-op mod (0.53.0, and the host has 0.54.0)", "The host has co-op mod 0.54.0, but this PC has 0.53.0" })
            {
                var two = CoopWords.Failed(why, "Sam", CoopDoes.Join);
                Same(two.Title + "/" + two.Text + "/" + two.Yes, "Couldn't join Sam/You have different versions of the mod.\nYours: 0.53.0. Sam has 0.54.0.\n\nBoth PCs need the same one./", why);
            }
            foreach (var why in new[] { "You and the host have different builds of co-op mod 0.53.0. Copy the same file to both PCs", "Couldn't connect. You and the host have different versions of the game", "Wrong session code", "The host isn't on your Steam friends list" })
                Check(CoopWords.Failed(why, "Sam", CoopDoes.Join).Yes == "", "trying again can't help with: " + why);
            var full = CoopWords.Failed("Couldn't connect. The session is full (4 players)", "", CoopDoes.Join);
            Same(full.Title + "/" + full.Text + "/" + full.Yes + "/" + full.No, "Couldn't join/The session is full (4 players)./Try again/Close", "full, and the host's name isn't known");
            Check(full.Does == CoopDoes.Join && CoopWords.Failed("x", "Sam", CoopDoes.Nothing).Yes == "", "again only what can be done again");
            Same(CoopWords.Failed("Steam couldn't create a lobby: k_EResultTimeout", "", CoopDoes.Host).Title, "Couldn't host", "hosting that came to nothing");
            Check(CoopWords.HostGone("the host left").Text == "The host left." && CoopWords.HostGone("the host left").Yes == "", "the host has gone: one button");
        }

        public static void Cursor()
        {
            var seen = Seen(CoopLink.Hosting); seen.Friends = new[] { Friend(7, "Robin"), Friend(8, "Kim") };
            var at = new CoopCursor(); at.Open(Rows(seen));
            Same(at.Row.Name, "Robin", "the first that can be chosen: the players above can't");
            Check(!at.Move(-1) && at.Row.Name == "Robin" && at.Move(1) && at.Row.Name == "Kim", "up stops, down goes on");
            Check(at.Move(1) && at.Move(1) && at.Row.Does == CoopDoes.Report, "over the head to the next part");
            at.Move(-1); at.Move(-1);
            seen.Friends = new[] { Friend(8, "Kim"), Friend(9, "Jo") };
            Check(!at.Take(Rows(seen)) && at.Row.Friend == 8, "Robin has gone: still on Kim");
            seen.Friends = new[] { Friend(9, "Jo") };
            Check(at.Take(Rows(seen)), "Kim too, and it says that another one is chosen now");
            Check(at.Row != null && at.Row.CanBeChosen && at.Row.Does != CoopDoes.End, "the one in its place, not whatever is last");
            var alone = Seen(CoopLink.None); var host = new CoopCursor(); host.Open(Rows(alone));
            alone.Link = CoopLink.Asking;
            Check(host.Row.Does == CoopDoes.Host && host.Take(Rows(alone)) && host.Row.Does == CoopDoes.Cancel && !host.Take(Rows(alone)), "Host becomes Cancel in its place, and says so once: the second half of a double click isn't for that");
            at.Take(new CoopRow[0]);
            Check(at.Row == null && !at.Move(1), "nothing at all");
            at.Take(Rows(seen));
            Check(at.Row == null || at.Row.CanBeChosen, "and rows again");
            Check(!at.Choose(0), "a head can't be chosen with the mouse");
        }

        public static void Scrolls()
        {
            var at = new CoopCursor(); at.Open(Rows(Seen(CoopLink.None), CoopTab.Rules));
            Check(at.Top == 0 && at.At == 1, "from the top, below the head");
            var seen = Seen(CoopLink.Hosting); seen.Friends = Enumerable.Range(0, 12).Select(i => Friend((ulong)i + 20, "Friend " + i)).ToArray();
            at.Open(Rows(seen));
            Check(at.Scrolls && at.Rows.Length > CoopCursor.Fits, "more than fit");
            while (at.Move(1)) Check(at.At >= at.Top && at.At < at.Top + CoopCursor.Fits, "the chosen one is always on the page, going down");
            Check(at.Row.Does == CoopDoes.End && at.Top == at.Rows.Length - CoopCursor.Fits, "down to the last");
            while (at.Move(-1)) Check(at.At >= at.Top && at.At < at.Top + CoopCursor.Fits, "and going up");
            Check(at.Top == 0, "at the first one the heads above it show again");
            at.Turn(100); Check(at.Top == at.Rows.Length - CoopCursor.Fits, "the wheel stops at the end");
            at.Turn(-100); Check(at.Top == 0, "and at the start");
            at.Turn(2); var top = at.Top; at.Take(Rows(seen)); // a moment later, with the same rows
            Check(top == 2 && at.Top == 2, "and nothing pulls it back while the mouse reads on");
        }

        public static void Column()
        {
            // As many buttons as the game has when all show, then ours, then the ship builder's.
            Check(CoopChoices.Gap(8) == 12, "the game's own eight as they were");
            Check(CoopChoices.Gap(9) >= 6 && CoopChoices.Gap(10) >= 6 && CoopChoices.Gap(10) < 12, "ten with less between them");
            Check(CoopChoices.Gap(1) == 12 && CoopChoices.Gap(30) == 0, "never less than none");
        }
    }
}
