// Tests how a shift's earnings are split, without the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("ledger")]
        static void LedgerTests()
        {
            Test("earnings are split evenly, whoever did the work", EvenSplit);
            Test("only those working at the time get a share", WhoIsWorking);
            Test("coming back under the same name carries on", ComingBack);
            Test("going on with the host's ship pays the share from before, and the team's work counts for XP", TakingOver);
            Test("two guests with the same name each get a share", SameNames);
            Test("of two guests with the same name, the one who comes back carries on", SameNameBack);
            Test("who left on purpose, or stays away, is no longer working", Leaving);
            Test("coming back with another number carries on", OtherNumbers);
            Test("a number that is given out again doesn't keep anyone from their share", NumberTaken);
            Test("of two with the same name, the one who lost the connection keeps their own share", WhoseShare);
            Test("a body in the furnace is worth something to everybody who works, and has a line of its own", BodiesPaid);
            Test("whoever comes back after the end of a shift is told of it, and only its own shift ends", EndTooLate);
            Test("whoever joins with the name of someone who left gets no share of theirs", NobodyElses);
            Test("salvage and shift news round trip, bad ones refused", ShiftMessages);
            Test("a career ship's message round trips, and a broken save is refused", CareerLevel);
        }

        static KeyValuePair<int, string>[] Crew(params string[] names) { return names.Select((n, i) => new KeyValuePair<int, string>(i, n)).ToArray(); }

        static void EvenSplit()
        {
            var ledger = new Ledger(1);
            ledger.Working(Crew("Ann", "Bo"));
            ledger.Count(Outcome.Salvaged, 1000, 0);
            ledger.Count(Outcome.Salvaged, 500, 1);
            ledger.Count(Outcome.Salvaged, 100, -1);
            ledger.Count(Outcome.Destroyed, 100, 1);
            ledger.Count(Outcome.Destroyed, -30, 1);   // some of it is still worth something as scrap
            ledger.Count(Outcome.Salvaged, double.NaN, 1);
            ledger.Report(1, "Bo", new Died { Run = 1, Times = 2 });
            var news = ledger.News(5);
            Check(news.Of(0).Pay == 800 && news.Of(1).Pay == 800, "pay");
            Check(news.Total == 1600 && news.Players.Sum(p => p.Pay) == 1600, "the ship's value changed");
            Check(news.Of(0).Salvaged == 1000 && news.Of(1).Salvaged == 500 && news.OthersSalvaged == 100, "who did it");
            Check(news.Of(1).Destroyed == 70 && news.Of(0).Destroyed == 0, "destroyed");
            Check(news.Of(0).Team == 1600 && news.Of(1).Team == 1600, "full value for XP");
            Check(news.Sharing == 2 && news.Deaths == 2, "costs");
        }

        static void WhoIsWorking()
        {
            var ledger = new Ledger(1);
            ledger.Working(Crew("Ann"));
            ledger.Count(Outcome.Salvaged, 300, 0);
            ledger.Working(Crew("Ann", "Bo", "Cy"));
            ledger.Count(Outcome.Salvaged, 300, 2);
            ledger.Working(Crew("Ann", "Bo"));
            ledger.Count(Outcome.Salvaged, 300, 2);   // from Cy's last cut
            var news = ledger.News(5);
            Check(news.Of(0).Pay == 300 + 100 + 150 && news.Of(1).Pay == 250 && news.Of(2).Pay == 100, "pay");
            Check(news.Of(1).Team == 600 && news.Of(2).Salvaged == 600 && news.Sharing == 2, "the rest");
        }

        static void ComingBack()
        {
            var ledger = new Ledger(1);
            ledger.Working(Crew("Ann", "Bo", "Cy"));
            ledger.Count(Outcome.Salvaged, 300, 2);
            ledger.Working(new[] { new KeyValuePair<int, string>(0, "Ann"), new KeyValuePair<int, string>(1, "Cy") });   // Bo's number now belongs to Cy
            ledger.Count(Outcome.Salvaged, 100, 1);
            var news = ledger.News(5);
            Check(news.Players.Length == 3 && news.Of(1).Name == "Cy" && news.Of(1).Pay == 150 && news.Of(1).Salvaged == 400, "Cy");
            Check(news.Players.Single(p => p.Name == "Bo").Pay == 100, "Bo");
            ledger.Working(Crew("Same", "Same"));
            Check(ledger.News(5).Players.Count(p => p.Here) == 2, "two with one name");
        }

        // The guest pressed Disconnect, or the host is gone and they host the ship on.
        static void TakingOver()
        {
            var hosts = new Ledger(1);
            hosts.Working(Crew("Ann", "Bo"));
            hosts.Count(Outcome.Salvaged, 100, 0);
            hosts.Count(Outcome.Salvaged, 100, 1);
            var mine = hosts.News(5).Of(1);
            var ledger = new Ledger(2);
            ledger.Working(Crew("Bo"));
            ledger.TakeOver(mine, 30);   // salvaged between the host's last news and now
            var news = ledger.News(5);
            Check(news.Players.Length == 1 && news.Of(0).Pay == 130, "paid " + news.Of(0).Pay + " instead of 130");
            Check(news.Of(0).Team == 230 && news.Total == 230 && news.Of(0).Salvaged == 130, "the team's work: " + news.Of(0).Team + " and " + news.Total);
            ledger.Count(Outcome.Salvaged, 10, 0);
            Check(ledger.News(5).Of(0).Pay == 140 && ledger.News(5).Of(0).Team == 240, "salvaged alone");
            ledger.Working(Crew("Bo", "Cy"));
            ledger.Count(Outcome.Salvaged, 20, 1);
            news = ledger.News(5);
            Check(news.Of(0).Pay == 150 && news.Of(0).Team == 260 && news.Of(1).Pay == 10 && news.Of(1).Team == 20, "someone joined them");

            ledger = new Ledger(3);
            ledger.Working(Crew("Bo"));
            ledger.TakeOver(mine, -5);
            Check(ledger.News(5).Of(0).Pay == 100, "their own count can't take anything away");
        }

        // As Campaign does it, five times a second while hosting.
        static void Look(Ledger ledger, Workers crew, double now, KeyValuePair<int, string>[] connected, params int[] inShip)
        {
            crew.Only(connected.Select(c => c.Key).ToArray());
            foreach (var c in connected) if (inShip.Contains(c.Key)) crew.Saw(c.Key, c.Value, now);
            ledger.Working(new[] { new KeyValuePair<int, string>(0, "Cutter") }.Concat(crew.Working(now)), connected.Select(c => c.Key).ToArray());
        }

        static KeyValuePair<int, string>[] Guests(params int[] numbers) { return numbers.Select(n => new KeyValuePair<int, string>(n, "Cutter")).ToArray(); }

        // Everybody on a home network starts as "Cutter". One of them leaves, and another one joins in the same shift.
        static void NobodyElses()
        {
            var names = new PlayerNames(); var ledger = new Ledger(1); var crew = new Workers();
            byte[] host = Login.Random(16), one = Login.Random(16), two = Login.Random(16);
            Func<int, byte[], KeyValuePair<int, string>[]> guest = (number, key) => new[] { new KeyValuePair<int, string>(number, names.Give(key, "Cutter")) };
            Check(names.Give(host, "Cutter") == "Cutter", "the host's name");
            Look(ledger, crew, 0, guest(1, one), 1);
            ledger.Count(Outcome.Salvaged, 1000, 1);
            crew.Left(1); ledger.Gone(1);
            Look(ledger, crew, 1, guest(1, two), 1);
            ledger.Count(Outcome.Salvaged, 300, 1);
            Check(ledger.News(1).Mine(1, names.Give(two, "Cutter")).Pay == 150, "the newcomer has " + ledger.News(1).Mine(1, names.Give(two, "Cutter")).Pay);
            crew.Lost(1); ledger.Gone(1);
            Look(ledger, crew, 200, guest(2, one), 2);
            ledger.Count(Outcome.Salvaged, 20, 2);
            Check(ledger.News(1).Mine(2, names.Give(one, "Cutter")).Pay == 510, "the one who came back has " + ledger.News(1).Mine(2, names.Give(one, "Cutter")).Pay);

            // Another name is another share, and the one from before is still theirs. No name is longer than a message takes.
            Check(names.Give(one, "Ann") == "Ann" && names.Give(two, "Ann") == "Ann 2" && names.Give(one, "Cutter") == "Cutter 2" && names.Give(host, "Cutter 2") == "Cutter 2 2", "after another name");
            var full = new string('x', Wire.MaxName); names.Give(one, full);
            Check(names.Give(two, full) == new string('x', Wire.MaxName - 2) + " 2" && names.Give(host, full).Length == Wire.MaxName, "a long name");
            Check(PlayerNames.Key("a").Length == 16 && Login.Same(PlayerNames.Key("a"), PlayerNames.Key("a")) && !Login.Same(PlayerNames.Key("a"), PlayerNames.Key("b")), "what a host knows a PC by");
        }

        // Bo loses the connection in shift 4, and is back when the host is in the Hab or in the next shift.
        static void EndTooLate()
        {
            var end = new LastEnd(); var ledger = new Ledger(4);
            ledger.Working(Crew("Ann", "Bo"));
            ledger.Count(Outcome.Salvaged, 1000, 0);
            Func<ShiftState, ShiftNews> says = state => { var news = ledger.News(7); news.State = state; end.Told(news); return news; };
            says(ShiftState.Working);
            Check(end.For(7, ShiftState.Working) == null, "an end before there was one");
            ledger.Gone(1); ledger.Finishing(new int[0]);
            Check(says(ShiftState.Ended).State == ShiftState.Ended, "the live end isn't one any more");
            Check(end.For(7, ShiftState.Ended) == null, "told twice while the host is still there");
            ledger.Working(new KeyValuePair<int, string>[0]); says(ShiftState.Ended);   // Ann stays on the end screen until nobody counts as working any more
            ledger = new Ledger(5); ledger.Working(Crew("Ann"));
            says(ShiftState.Hab);
            foreach (var now in new[] { ShiftState.Hab, ShiftState.Working })
            {
                var late = ShiftNews.From(end.For(7, now).ToBytes());
                Check(late.Number == 4 && late.State == ShiftState.EndedBefore && late.Mine(2, "Bo").Pay == 500 && late.Mine(2, "Bo").Team == 1000 && late.Sharing == 2, "not the end of Bo's shift, as the others heard it");
                Check(LastEnd.Ends(late, 4), "Bo's shift goes on");
                foreach (var other in new[] { 5, 6, 3, 90000 }) Check(!LastEnd.Ends(late, other), "it ends shift " + other + " too");   // whoever loses the connection for a moment in shift 5, and so on
                // As a guest's PC does it: Bo has ended shift 4 by himself, went home, and works in one of his own. It was paid already, and that one is nobody's else.
                var bo = new ShiftNow(); bo.Hear("Bo's", "Bo", 7, 4, false, true); Check(LastEnd.Ends(late, bo.Number(7)), "the shift that Bo is still in");
                bo.Leave(true, 7); Check(!LastEnd.Ends(late, bo.Number(7)), "a shift of Bo's own ends with the host's old one");
                bo.Hear("Bo's", "Bo", 7, 6, false, true); Check(!LastEnd.Ends(late, bo.Number(7)), "two shifts later");
            }
            Check(end.For(8, ShiftState.Hab) == null, "another ship");
            Check(!LastEnd.Ends(says(ShiftState.Ended), 5), "a live end is told in its own way");
            // Where it is used needs the game: before all else that Receive does, only at work, and in the feature.
            var text = Source("\\Campaign.cs").Single();
            Check(Regex.IsMatch(text, @"static void Receive\(ShiftNews news\)\s*\{\s*if \(news\.State == ShiftState\.EndedBefore\)[^\n]*\s*\{\s*if \(!LastEnd\.Ends\(news, InCareer && AtWork \? Keeping\.Number\(Coop\.Visit\) : -1\)\) return;\s*news = news\.As\(ShiftState\.Ended\);"), "a guest doesn't look whether it is theirs");
            Check(text.Contains("sLastEnd.Told(news);") && text.Contains("override void Joined(int player, bool another) { Campaign.Joined(player); }"), "the host doesn't keep it, or doesn't tell it");
            // An end that is still due when the shift is over, as without the host nobody follows it, isn't one of the next shift.
            Check(Regex.IsMatch(text.Substring(text.IndexOf("public static void Update(bool ready)")), @"^[^}]*?if \(InHab \|\| GameSession\.CurrentGameState == State\.GameComplete\) sMustEnd = false;"), "an end that is due outlives the shift");
        }

        static void SameNames()
        {
            var ledger = new Ledger(1); var crew = new Workers();
            for (var i = 0; i < 5; i++) Look(ledger, crew, i, Guests(1, 2), 1, 2);
            ledger.Count(Outcome.Salvaged, 300, 1);
            ledger.Count(Outcome.Salvaged, 600, 2);
            ledger.Report(2, "Cutter", new Died { Run = 1, Times = 3 });
            var news = ledger.News(5);
            Check(news.Players.Length == 3 && news.Sharing == 3, news.Sharing + " shares for three players");
            Check(news.Of(1) != null && news.Of(2) != null && news.Players.All(p => p.Pay == 300), "pay");
            Check(news.Of(1).Salvaged == 300 && news.Of(2).Salvaged == 600 && news.Of(2).Deaths == 3 && news.Of(1).Deaths == 0, "who did it");
            // One of them goes to the menu for longer than it takes to stop counting, and only then a third of that name arrives. Nobody takes over a share.
            for (var i = 5; i < 200; i++) Look(ledger, crew, i, Guests(1, 2), 2);
            for (var i = 200; i < 210; i++) Look(ledger, crew, i, Guests(1, 2, 3), 2, 3);
            ledger.Count(Outcome.Salvaged, 300, 3);
            news = ledger.News(5);
            Check(news.Sharing == 3 && news.Of(1).Pay == 300 && !news.Of(1).Here && news.Of(2).Pay == 400 && news.Of(3).Pay == 100, "the one in the menu lost their share");
        }

        static void SameNameBack()
        {
            var ledger = new Ledger(1); var crew = new Workers();
            Look(ledger, crew, 0, Guests(1, 2), 1, 2);
            ledger.Count(Outcome.Salvaged, 300, 1);
            crew.Lost(1);
            Look(ledger, crew, 1, Guests(2), 2);
            ledger.Count(Outcome.Salvaged, 300, 2);
            Check(ledger.News(5).Sharing == 3, "a lost connection isn't leaving");
            Look(ledger, crew, 10, Guests(1, 2), 1, 2);
            ledger.Count(Outcome.Salvaged, 300, 1);
            var news = ledger.News(5);
            Check(news.Players.Length == 3 && news.Of(1).Pay == 300 && news.Of(1).Salvaged == 600 && news.Of(2).Pay == 300 && news.Of(2).Salvaged == 300, "carrying on");
        }

        static void Leaving()
        {
            var crew = new Workers();
            crew.Saw(1, "Bo", 0); crew.Saw(2, "Bo", 0); crew.Saw(3, "Cy", 0);
            crew.Left(1);
            Check(crew.Working(1).Select(w => w.Key).SequenceEqual(new[] { 2, 3 }), "the wrong one left");
            crew.Lost(3);
            Check(crew.Working(1).Select(w => w.Key).SequenceEqual(new[] { 2, Workers.NoNumber }), "lost");
            crew.Saw(3, "Di", 1);   // someone else gets the number
            Check(crew.Working(1).Length == 3 && crew.Working(1).Count(w => w.Value == "Cy") == 1, "Cy's place was taken");
            crew.Saw(2, "Bo", Workers.Keep);
            Check(crew.Working(Workers.Keep + 0.5).Select(w => w.Value).OrderBy(n => n).SequenceEqual(new[] { "Bo", "Di" }), "away for too long");
        }

        // Players 1, 2 and so on, by name.
        static KeyValuePair<int, string>[] Named(params string[] names) { return names.Select((n, i) => new KeyValuePair<int, string>(i + 1, n)).ToArray(); }

        static Share Theirs(Ledger ledger, string name)
        {
            var all = ledger.News(5).Players.Where(p => p.Name == name).ToArray();
            Check(all.Length == 1, name + " has " + all.Length + " shares");
            return all[0];
        }

        static void OtherNumbers()
        {
            var ledger = new Ledger(1); var crew = new Workers();
            Look(ledger, crew, 0, Named("Ann", "Bo"), 1, 2);
            ledger.Count(Outcome.Salvaged, 300, 2);
            crew.Left(1); crew.Left(2);   // both leave on purpose, and come back the other way round. Bo is in the ship first
            Look(ledger, crew, 1, Named());
            Check(ledger.News(5).Sharing == 1, "still working after leaving");
            ledger.Count(Outcome.Salvaged, 50, 2);   // what Bo cut loose before leaving, and only comes in now
            Look(ledger, crew, 2, Named("Bo", "Ann"), 1);
            ledger.Count(Outcome.Salvaged, 100, 1);
            Look(ledger, crew, 3, Named("Bo", "Ann"), 1, 2);
            ledger.Count(Outcome.Salvaged, 300, 2);
            Share ann = Theirs(ledger, "Ann"), bo = Theirs(ledger, "Bo");
            Check(bo.Pay == 100 + 50 + 100 && bo.Player == 1 && bo.Salvaged == 300 + 50 + 100, "Bo: " + bo.Pay + ", salvaged " + bo.Salvaged);
            Check(ann.Pay == 100 + 100 && ann.Player == 2 && ann.Salvaged == 300, "Ann: " + ann.Pay + ", salvaged " + ann.Salvaged);
        }

        static void NumberTaken()
        {
            // Ann leaves, and Bob has her number before she is back. He is still loading.
            var ledger = new Ledger(1); var crew = new Workers();
            Look(ledger, crew, 0, Named("Ann"), 1);
            ledger.Count(Outcome.Salvaged, 200, 1);
            crew.Left(1);
            Look(ledger, crew, 1, Named());
            Look(ledger, crew, 2, Named("Bob"));
            Check(ledger.News(5).Of(1) == null, "Bob is shown what Ann earned");
            Look(ledger, crew, 3, Named("Bob", "Ann"), 2);
            ledger.Count(Outcome.Salvaged, 200, 2);
            Check(Theirs(ledger, "Ann").Pay == 200, "left: Ann has " + Theirs(ledger, "Ann").Pay);

            // The same when the host's PC stood still, so that all of it happens between two looks.
            ledger = new Ledger(1); crew = new Workers();
            Look(ledger, crew, 0, Named("Ann"), 1);
            ledger.Count(Outcome.Salvaged, 200, 1);
            crew.Left(1); ledger.Gone(1);
            Look(ledger, crew, 1, Named("Bob", "Ann"), 2);
            ledger.Count(Outcome.Salvaged, 200, 2);
            Check(Theirs(ledger, "Ann").Pay == 200, "in one frame: Ann has " + Theirs(ledger, "Ann").Pay);

            // In the menu until she no longer counts, and only then the connection drops.
            ledger = new Ledger(1); crew = new Workers();
            Look(ledger, crew, 0, Named("Ann"), 1);
            ledger.Count(Outcome.Salvaged, 200, 1);
            for (var i = 1; i < 200; i++) Look(ledger, crew, i, Named("Ann"));
            Check(ledger.News(5).Of(1) != null && !ledger.News(5).Of(1).Here, "she is still connected");
            crew.Lost(1);
            Look(ledger, crew, 200, Named());
            Look(ledger, crew, 201, Named("Bob", "Ann"), 2);
            ledger.Count(Outcome.Salvaged, 200, 2);
            Check(Theirs(ledger, "Ann").Pay == 200, "lost: Ann has " + Theirs(ledger, "Ann").Pay);
        }

        static void WhoseShare()
        {
            var ledger = new Ledger(1); var crew = new Workers();
            Look(ledger, crew, 0, Guests(1, 2), 1, 2);
            ledger.Count(Outcome.Salvaged, 300, 1);
            crew.Left(1);
            Look(ledger, crew, 1, Guests(2), 2);
            ledger.Count(Outcome.Salvaged, 300, 2);
            crew.Lost(2);
            Look(ledger, crew, 2, Guests());
            ledger.Count(Outcome.Salvaged, 300, -1);   // the one who lost the connection still counts, and nobody else
            Look(ledger, crew, 3, Guests(1), 1);       // back, with the number that the first one had
            ledger.Count(Outcome.Salvaged, 300, 1);
            var news = ledger.News(5);
            Check(news.Players.Length == 3 && news.Of(1).Pay == 100 + 150 + 150 + 150, "the one who came back has " + news.Of(1).Pay);
            Check(news.Players.Single(p => p.Player == Workers.NoNumber).Pay == 100, "the one who left was paid for more");
        }

        static void BodiesPaid()
        {
            var ledger = new Ledger(3); ledger.Working(Crew("Ann", "Bo")); ledger.Count(Outcome.Salvaged, 1000, 1); ledger.Burnt(5); ledger.Burnt(5);
            foreach (var bad in new[] { double.NaN, -1, double.PositiveInfinity }) ledger.Burnt(bad);
            var news = ShiftNews.From(ledger.News(5).ToBytes()); Check(news.Remains == 2 && news.RemainsPaid == 10 && ledger.RemainsPaid == 10, news.Remains + " bodies for " + news.RemainsPaid);
            Check(news.OthersSalvaged == 10 && news.Total == 1010 && news.Of(0).Pay == 505 && news.Of(1).Pay == 505 && news.Of(1).Salvaged == 1000, "shared like all the rest, and nobody's work: " + news.Of(0).Pay);
            ledger.Burnt(0); Check(ledger.News(5).Remains == 3 && ledger.RemainsPaid == 10, "worth nothing, and counted");
            for (var i = 0; i < 300; i++) ledger.Burnt(1); Check(ShiftNews.From(ledger.News(5).ToBytes()).Remains == 255, "more than fit into the message");
            news.RemainsPaid = double.NaN; Throws(() => ShiftNews.From(news.ToBytes()), "no number");
        }

        static void ShiftMessages()
        {
            var ledger = new Ledger(3);
            ledger.Working(Crew("Ann", "Bo"));
            ledger.Count(Outcome.Salvaged, 1000, 1);
            var news = ledger.News(5);
            news.State = ShiftState.Ended; news.Clock = true; news.Flags = 7; news.Now = 12.5f; news.Longest = 900; news.Salvaged = 1000;
            var back = ShiftNews.From(news.ToBytes());
            Check(back.Visit == 5 && back.Number == 3 && back.State == ShiftState.Ended && back.Clock && back.Flags == 7 && back.Now == 12.5f && back.Longest == 900 && back.Salvaged == 1000, "shift");
            Check(back.Of(1).Name == "Bo" && back.Of(1).Pay == 500 && back.Of(1).Salvaged == 1000 && back.Of(0).Here, "shares");
            news.Players[0].Pay = double.NaN;
            Throws(() => ShiftNews.From(news.ToBytes()), "no number");
            news.Players[0].Pay = -5;
            Throws(() => ShiftNews.From(news.ToBytes()), "negative pay");
            var done = new Salvaged { Visit = 5, Items = new[] { new Salvaged.Item { Part = 8, Group = true, How = Outcome.Salvaged, By = 3 }, new Salvaged.Item { Part = 9, How = Outcome.Destroyed, By = 4 } } };
            var same = Salvaged.From(done.ToBytes());
            Check(same.Items.Length == 2 && same.Items[0].Group && same.Items[0].By == 3 && same.Items[1].Part == 9 && same.Items[1].How == Outcome.Destroyed, "salvage");
            done.Items[1].By = 9;
            Throws(() => Salvaged.From(done.ToBytes()), "unknown place");
            Throws(() => Salvaged.From(new Salvaged { Visit = 5 }.ToBytes()), "nothing");
            Func<ulong, int, List<Salvaged.Item>> piece = (first, count) => Enumerable.Range(0, count).Select(i => new Salvaged.Item { Part = first + (ulong)i, Group = count > 1, How = Outcome.Salvaged, By = 1 }).ToList();
            var sent = Salvaged.Split(5, new[] { piece(1, 1), piece(10, Salvaged.Max - 2), piece(5000, 3), piece(6000, 1) }).ToArray();
            Check(sent.Length == 2 && sent[0].Items.Length == Salvaged.Max - 1 && sent[1].Items.Length == 4 && sent[1].Items[0].Part == 5000, "a joined piece was parted");
            Check(sent.All(m => Salvaged.From(m.ToBytes()).Items.Length == m.Items.Length), "salvage in parts");
            Check(Salvaged.Split(5, new[] { piece(1, Salvaged.Max * 2 + 1) }).Select(m => m.Items.Length).SequenceEqual(new[] { Salvaged.Max, Salvaged.Max, 1 }), "more than fits");
            Check(!Salvaged.Split(5, new List<Salvaged.Item>[0]).Any(), "a message about nothing");
            Check(Died.From(new Died { Visit = 5, Times = 3 }.ToBytes()).Times == 3, "deaths");
        }

        static void CareerLevel()
        {
            var save = new byte[300000];
            for (var i = 0; i < save.Length; i++) save[i] = (byte)(i / 1000);
            var level = new LevelInfo { Visit = 3, Ship = LevelInfo.NoShip, Career = true, Saved = true, HabStart = true, Layout = LevelInfo.Zip(save) };
            var back = LevelInfo.From(level.ToBytes());
            Check(back.Career && back.Saved && LevelInfo.Unzip(back.Layout).SequenceEqual(save) && back.Layout.Length < save.Length / 10, "save");
            Throws(() => LevelInfo.Unzip(new byte[] { 1, 2, 3 }), "broken save");
        }
    }
}
