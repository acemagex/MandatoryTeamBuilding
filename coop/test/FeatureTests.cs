// Offline tests of what happens when a feature breaks: docs\goals.md says what should.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("features")]
        static void FeaturesGroup()
        {
            Test("one that fails is off for this ship, and back at the next one", FeatureTests.FailsOnce);
            Test("after a second error it stays off", FeatureTests.FailsTwice);
            Test("an error in the menu is over at the next ship", FeatureTests.FailsInMenu);
            Test("one that fails halfway through its start is ended, and the others get their turn", FeatureTests.BeginFails);
            Test("an error while ending is only written down", FeatureTests.EndFails);
            Test("an error in a setting counts too", FeatureTests.WantsFails);
            Test("each runs when it should", FeatureTests.RunsWhen);
            Test("a setting or a rule turns it off and on at any time", FeatureTests.FollowsSetting);
            Test("a ship that isn't shared is a next ship too", FeatureTests.OwnShips);
            Test("messages go to those that are on", () => FeatureTests.HearsWhenOn(Good));
            Test("one odd message costs that message, many in a row the feature", () => FeatureTests.OddMessages(Good));
            Test("everything has a name in words", FeatureTests.AllNamed);
            Test("bad data is the sender's fault, not the feature's", FeatureTests.BadData);
            Test("an error in code that the game calls counts once", FeatureTests.BrokeOutside);
            Test("the ship's loading begins and ends the one that is told", FeatureTests.ToldWhen);
            Test("without its patches it never starts", FeatureTests.WithoutPatches);
            Test("one that rests because of another's error is off in that ship only, and it isn't counted as an error", FeatureTests.Rests);
            Test("a small part blows its fuse once for each ship", FeatureTests.FuseAlone);
            Test("the others hear in one plain sentence what doesn't work, and until when", FeatureTests.OthersHear);
            Test("a guest knows what the host does without, in which ship", FeatureTests.HostGoesWithout);
            Test("everybody's news is told once", FeatureTests.ToldOnce);
            Test("whoever joins knows it before the ship comes, and asks again once it has loaded", () => FeatureTests.KnownInTime(Source("\\Receivers.cs").Single(), Source("\\ShipFlow.cs").Single()));
            Test("after the host's error nobody works in a ship whose host is at home, or is taken out of a shift of their own", () => FeatureTests.OwnShift(Source("\\FeatureList.cs").Single(), Source("\\ShipFlow.cs").Single()));
        }
    }

    static class FeatureTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static void Same(string got, string want, string when) { Check(got == want, when + ": \"" + got + "\" instead of \"" + want + "\""); }

        // Writes down its turns, and fails where it is told to.
        sealed class Toy : Feature
        {
            readonly FeatureId mIs; readonly When mRuns; readonly List<string> mDid;
            public string FailAt; public Exception With; public bool Wants = true;
            public Toy(FeatureId id, When runs, List<string> did) { mIs = id; mRuns = runs; mDid = did; }
            public override FeatureId Is => mIs;
            public override When Runs => mRuns;
            public override bool Wanted { get { if (FailAt == "wants") throw new Exception("asked for"); return Wants; } }
            void Do(string what) { mDid.Add(mIs + " " + what); if (FailAt == what) throw With ?? new Exception("asked for"); }
            public override void Receive(Inbox on)
            {
                if (mIs == FeatureId.Pings) on.Receive(Messages.Chat, (frame, chat) => Do("hears"));
                if (mIs == FeatureId.Sharing) on.Receive(Messages.LeftBay, frame => Do("hears"));
            }
            public override void Begin(int visit) { Do("begins"); }
            public override void Update() { Do("runs"); }
            public override void Late() { Do("is late"); }
            public override void End() { Do("ends"); }
            public void Break() { Broke(new Exception("in a patch")); }
        }

        sealed class Bench
        {
            public readonly List<string> Did = new List<string>(), Log = new List<string>(), Said = new List<string>(), Dropped = new List<string>();
            public double Now;
            public readonly Features All;
            public Bench()
            {
                All = new Features(new Inbox(), (text, e) => Log.Add(text), (id, forGood) => Said.Add(id + (forGood ? " for good" : "")));
                All.Dropped = (what, e) => Dropped.Add(what); All.Now = () => Now;
            }
            public Toy Add(FeatureId id, When runs) { var toy = new Toy(id, runs, Did); All.Add(toy); return toy; }
            public string Frame(int visit, bool inShip = true, bool together = true) { return After(() => All.Update(visit, inShip, together)); }
            public string After(Action what) { Did.Clear(); what(); return string.Join(", ", Did.ToArray()); }
            public string Told { get { return string.Join(", ", Said.ToArray()); } }
        }

        // What a guest reads when something is off on the host's PC, and everybody when it is on a guest's.
        public static void OthersHear()
        {
            foreach (FeatureId id in Enum.GetValues(typeof(FeatureId)))
            {
                Check(TurnedOff.Decided(id), id + ": add to TurnedOff.cs what the others go without, or null");
                foreach (var host in new[] { true, false })
                    foreach (var forGood in new[] { true, false })
                    {
                        var says = TurnedOff.Says(id, "Ann", host, forGood);
                        Check((says == null) == (TurnedOff.Says(id, "Ann", true, true) == null), id + " is only sometimes told");
                        if (says == null) continue;
                        Check(says.StartsWith("Because of an error on Ann's PC, ") && says.IndexOf('.') == says.Length - 1, id + " isn't one sentence: " + says);
                        Check(says.Contains(forGood ? "until Ann restarts the game" : "until the next ship") && says.Contains("until the next ship") != forGood, id + " doesn't say until when: " + says);
                        Check(says.IndexOfAny("{}".ToCharArray()) < 0 && !says.Contains(" your ") && !says.Contains(" you ") && says.Length < 170, id + " reads badly: " + says);
                    }
            }
            foreach (var id in new[] { FeatureId.Sharing, FeatureId.Pay }) Check(TurnedOff.Says(id, "Ann", true, false).Contains("everyone") && TurnedOff.Says(id, "Ann", true, false) != TurnedOff.Says(id, "Ann", false, false), id + ": what everyone does now");
            Same(TurnedOff.Says(FeatureId.Chat, "{0}{9}", false, true), "Because of an error on {0}{9}'s PC, {0}{9} can't read or write in the chat until {0}{9} restarts the game.", "a player who calls themselves that");
            var newer = TurnedOff.From(new TurnedOff { Visit = 5, Which = (FeatureId)77 }.ToBytes());
            Check(TurnedOff.Says(newer.Which, "Ann", true, false) == null && FeatureNames.Of(newer.Which) == "77", "a part that only a later version has");
        }

        public static void HostGoesWithout()
        {
            var off = new OthersOff();
            Check(!off.Host(FeatureId.Pay, 5), "from the start");
            off.Hear(0, new TurnedOff { Visit = 5, Which = FeatureId.Pay });
            Check(off.Host(FeatureId.Pay, 5) && !off.Host(FeatureId.Pay, 6) && !off.Host(FeatureId.Pay, 0) && !off.Host(FeatureId.Sharing, 5), "off in ship 5");
            off.Hear(2, new TurnedOff { Visit = 6, Which = FeatureId.Pay, ForGood = true });
            Check(!off.Host(FeatureId.Pay, 6), "another guest's was taken for the host's");
            off.Hear(0, new TurnedOff { Visit = 0, Which = FeatureId.Chat });
            Check(!off.Host(FeatureId.Chat, 0) && !off.Host(FeatureId.Chat, 5), "off in the host's menu, which is no ship");
            off.Hear(0, new TurnedOff { Visit = 6, Which = FeatureId.Pay, ForGood = true });
            off.Hear(0, new TurnedOff { Visit = 5, Which = FeatureId.Pay });
            Check(off.Host(FeatureId.Pay, 6) && off.Host(FeatureId.Pay, 7), "off for good");
            off.Gone(2);
            Check(off.Host(FeatureId.Pay, 7), "a guest who left took it along");
            off.Gone(0);
            Check(!off.Host(FeatureId.Pay, 6) && !off.Host(FeatureId.Pay, 5), "the host may have restarted the game");
            off.Hear(0, new TurnedOff { Visit = 6, Which = FeatureId.Sharing }); off.Clear();
            Check(!off.Host(FeatureId.Sharing, 6), "after disconnecting");
        }

        public static void ToldOnce()
        {
            var off = new OthersOff(); var chat = new TurnedOff { Visit = 5, Which = FeatureId.Chat };
            Check(off.Hear(1, chat) && !off.Hear(1, chat), "said again when somebody joins");
            Check(off.Hear(2, chat) && off.Hear(1, new TurnedOff { Visit = 6, Which = FeatureId.Chat }) && off.Hear(1, new TurnedOff { Visit = 6, Which = FeatureId.Chat, ForGood = true }), "another player, the next ship, for good");
            Check(!off.Hear(1, new TurnedOff { Visit = 7, Which = FeatureId.Chat, ForGood = true }), "for good, in a later ship");
            off.Gone(1);
            Check(off.Hear(1, chat) && !off.Hear(2, chat), "their number was given to somebody else");
        }

        // These two places need the game, so this reads the source. The first: a guest who worked on their own copy would lose it to the
        // host's ship. The second: with the news before the ship, they would follow a host who never answers.
        public static void KnownInTime(string receivers, string flow)
        {
            var told = receivers.IndexOf("TellWhatIsOff(frame.From);"); var ship = receivers.IndexOf("Flow.Welcome(frame.From);");
            Check(told > 0 && told < ship, "the ship is sent before what is off");
            var from = flow.IndexOf("void StartSharing("); var to = flow.IndexOf("\n        }\n", from); var start = flow.Substring(from, to - from);
            Check(start.TrimEnd().EndsWith("mCoop.Obey();") && !start.Contains("return"), "StartSharing doesn't end with Obey(), whichever way through it");
        }

        // These need the game too, so this reads the source.
        public static void OwnShift(string list, string flow)
        {
            Func<string, string, string> method = (text, name) => { var from = text.IndexOf(name); Check(from > 0, "no " + name); return text.Substring(from, text.IndexOf("\n        }\n", from) - from); };
            Check(method(list, "void RunFeatures()").Contains("RestAtHome();"), "nobody looks whether the host is at home");
            var home = method(list, "void RestAtHome()");
            foreach (var part in new[] { "!Session.IsHost", "Features.May(FeatureId.Pay, Visit)", "!Campaign.InHab", "GameState.GameComplete", "InShip(2)", "Features.Rest(FeatureId.Sharing, Visit);" }) Check(home.Contains(part), "RestAtHome doesn't ask for " + part);
            Check(System.Text.RegularExpressions.Regex.IsMatch(flow, @"OwnShift = Campaign\.InCareer && Campaign\.AtWork && \(mCoop\.HostIsWithout\(FeatureId\.Pay\) \|\| mCoop\.HostIsWithout\(FeatureId\.Sharing\) \|\| \(Campaign\.AnySalvaged && \(Keeping\.Own\(Visit\) \|\| \(Ready && Share == null && Keeping\.Number\(Visit\) < 0\)\)\)\),"), "following doesn't know whose shift it is");
        }

        public static void Rests()
        {
            var bench = new Bench(); bench.Add(FeatureId.Sharing, When.Told); bench.Add(FeatureId.Chat, When.Always);
            bench.All.Begin(FeatureId.Sharing, 5); bench.Frame(5);
            Same(bench.After(() => { bench.All.Rest(FeatureId.Sharing, 5); bench.All.Rest(FeatureId.Sharing, 5); }), "Sharing ends", "asked in every frame");
            Same(bench.Told, "Sharing", "told once");
            Check(bench.All.Off.Single().Key == FeatureId.Sharing && !bench.All.Off.Single().Value, "whoever joins now doesn't hear of it");
            Same(bench.After(() => Check(!bench.All.Begin(FeatureId.Sharing, 5), "back in the same ship")), "", "the same ship again");
            bench.Frame(0);
            Check(bench.All.MayNext(FeatureId.Sharing) && !bench.All.Off.Any(), "still off in the menu");
            Same(bench.After(() => Check(bench.All.Begin(FeatureId.Sharing, 6), "off in the next ship")), "Sharing begins", "the next ship");
            // It has had no error so far, so the first one is only for that ship.
            bench.Frame(6); bench.All.TestFail = FeatureId.Sharing; bench.Frame(6);
            Check(bench.All.MayNext(FeatureId.Sharing), "a rest was counted as an error");
        }

        public static void FailsOnce()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Chat, When.Always);
            Same(bench.Frame(5), "Chat begins, Chat runs", "the first frame");
            toy.FailAt = "runs";
            Same(bench.Frame(5), "Chat runs, Chat ends", "the error");
            toy.FailAt = null;
            Same(bench.Frame(5), "", "the same ship");
            Same(bench.Frame(0), "", "the menu");
            Same(bench.Frame(5), "", "back in the same ship");
            Check(!bench.All.May(FeatureId.Chat, 5) && bench.All.May(FeatureId.Chat, 6) && bench.All.MayNext(FeatureId.Chat), "what it may");
            Same(bench.Frame(6), "Chat begins, Chat runs", "the next ship");
            Same(bench.Told, "Chat", "told");
            Check(bench.Log.Count == 1, "logged " + bench.Log.Count + " times");
        }

        public static void FailsTwice()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Pings, When.InShip);
            toy.FailAt = "runs";
            bench.Frame(5); bench.Frame(5); bench.Frame(6);
            Same(bench.Told, "Pings, Pings for good", "told");
            toy.FailAt = null;
            Same(bench.Frame(7), "", "a third ship");
            Check(!bench.All.MayNext(FeatureId.Pings) && bench.All.Off.Single().Value, "off for good");
        }

        public static void FailsInMenu()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Chat, When.Always);
            toy.FailAt = "runs"; bench.Frame(0); toy.FailAt = null;
            Same(bench.Frame(0), "", "still the menu");
            Same(bench.Frame(5), "Chat begins, Chat runs", "the next ship");
        }

        public static void BeginFails()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Pings, When.InShip); bench.Add(FeatureId.Chat, When.Always);
            toy.FailAt = "begins";
            Same(bench.Frame(5), "Pings begins, Pings ends, Chat begins, Chat runs", "the first frame");
            Same(bench.Frame(5), "Chat runs", "the second");
            Same(bench.After(() => bench.All.Each(f => f.Late())), "Chat is late", "late");
        }

        public static void EndFails()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Pings, When.InShip);
            bench.Frame(5); toy.FailAt = "ends";
            Same(bench.Frame(6), "Pings ends, Pings begins, Pings runs", "another ship");
            Check(bench.Log.Count == 1 && bench.Said.Count == 0, "written down, and nothing else");
        }

        public static void WantsFails()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Bumping, When.Together); bench.Add(FeatureId.Chat, When.Always);
            bench.Frame(5); toy.FailAt = "wants";
            Same(bench.Frame(5), "Bumping ends, Chat runs", "the error");
            Same(bench.Frame(5), "Chat runs", "after it");
            Same(bench.Told, "Bumping", "told");
        }

        public static void RunsWhen()
        {
            foreach (When when in Enum.GetValues(typeof(When)))
                for (var i = 0; i < 8; i++)
                {
                    var bench = new Bench(); bench.Add(FeatureId.Pings, when);
                    var visit = (i & 1) != 0 ? 5 : 0; var inShip = (i & 2) != 0; var together = (i & 4) != 0;
                    var want = when == When.Always || (visit != 0 && inShip && (when == When.InShip || (when == When.Together && together)));
                    bench.Frame(visit, inShip, together);
                    Check(bench.All.IsOn(FeatureId.Pings) == want, when + " in ship " + visit + ", there " + inShip + ", others " + together);
                }
            var two = new Bench(); two.Add(FeatureId.Pings, When.Together); two.Add(FeatureId.Chat, When.Always);
            two.Frame(5);
            Same(two.Frame(6), "Pings ends, Pings begins, Pings runs, Chat runs", "another ship");
            Same(two.Frame(6, true, false), "Pings ends, Chat runs", "alone");
        }

        public static void FollowsSetting()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Bumping, When.Together);
            bench.Frame(5); toy.Wants = false;
            Same(bench.Frame(5), "Bumping ends", "off");
            toy.Wants = true;
            Same(bench.Frame(5), "Bumping begins, Bumping runs", "on again");
        }

        static Frame Line(Func<Msg, byte[]> good) { return new Frame { Type = Msg.Chat, From = 1, Body = good(Msg.Chat) }; }

        public static void HearsWhenOn(Func<Msg, byte[]> good)
        {
            var bench = new Bench(); bench.Add(FeatureId.Pings, When.InShip);
            Same(bench.After(() => bench.All.Deliver(Line(good), 0)), "", "in the menu");
            bench.Frame(5);
            Same(bench.After(() => bench.All.Deliver(Line(good), 5)), "Pings hears", "in the ship");
        }

        public static void OddMessages(Func<Msg, byte[]> good)
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Pings, When.InShip);
            bench.Frame(5);
            Func<string> hear = () => bench.After(() => bench.All.Deliver(Line(good), 5));
            toy.FailAt = "hears";
            for (var i = 0; i < 20; i++) Same(hear(), "Pings hears", "many at one moment, as after a long frame");
            toy.FailAt = null; Same(hear(), "Pings hears", "one that goes well");
            toy.FailAt = "hears"; bench.Now = 60;
            for (var i = 1; i < Features.OddOnes; i++) { Same(hear(), "Pings hears", "number " + i + " in a row"); bench.Now += Features.OddFor; }
            Check(bench.Dropped.Count == 20 + Features.OddOnes - 1 && bench.Said.Count == 0, "only left out so far");
            Same(hear(), "Pings hears, Pings ends", "one too many");
            Same(hear(), "", "after it");
            Same(bench.Told, "Pings", "told");
        }

        public static void OwnShips()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Chat, When.Always);
            Fuse.Ships++;
            toy.FailAt = "runs"; bench.Frame(0); toy.FailAt = null;
            Same(bench.Frame(0), "", "the same ship");
            Fuse.Ships++;
            Same(bench.Frame(0), "Chat begins, Chat runs", "the next one, which isn't shared either");
        }

        public static void AllNamed() { foreach (FeatureId id in Enum.GetValues(typeof(FeatureId))) Check(FeatureNames.Has(id), id + " has no name"); }

        static bool Refused(Action what) { try { what(); return false; } catch (InvalidDataException) { return true; } }

        public static void BadData()
        {
            foreach (var guest in new[] { true, false })
            {
                var bench = new Bench(); var toy = bench.Add(FeatureId.Pings, When.InShip);
                bench.All.Guest = guest; bench.Frame(5);
                Check(Refused(() => bench.All.Deliver(new Frame { Type = Msg.Chat, From = 1, Body = new byte[] { 1 } }, 5)), "a broken message goes through");
                Check(bench.All.IsOn(FeatureId.Pings), "still on after a broken message");
                toy.FailAt = "runs"; toy.With = new InvalidDataException("missed a change");
                Check(Refused(() => bench.Frame(5)) == guest, "bad data that is worked off later");
                Check(bench.All.IsOn(FeatureId.Pings) == guest, guest ? "a guest's feature isn't at fault" : "a host has nobody else to blame");
            }
        }

        public static void BrokeOutside()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.LevelMe, When.Always);
            bench.Frame(5);
            Same(bench.After(() => { toy.Break(); toy.Break(); }), "LevelMe ends", "twice in a frame");
            Check(bench.Dropped.Count == 1, "the second one left " + bench.Dropped.Count + " lines in the log instead of one");   // it may be the one that says why
            bench.Frame(6);
            Check(bench.Said.Count == 1 && bench.All.IsOn(FeatureId.LevelMe), "counted once, and on again");
        }

        public static void ToldWhen()
        {
            var bench = new Bench(); var toy = bench.Add(FeatureId.Sharing, When.Told);
            Same(bench.Frame(5), "", "nobody told it");
            Same(bench.After(() => bench.All.Deliver(new Frame { Type = Msg.LeftBay, Body = new byte[0] }, 5)), "Sharing hears", "it hears all the same");
            Same(bench.After(() => Check(bench.All.Begin(FeatureId.Sharing, 5), "begins")), "Sharing begins", "told");
            Same(bench.Frame(5), "Sharing runs", "its turn");
            toy.FailAt = "begins";
            Same(bench.After(() => Check(!bench.All.Begin(FeatureId.Sharing, 6), "fails")), "Sharing ends, Sharing begins, Sharing ends", "told again");
            Same(bench.After(() => Check(!bench.All.Begin(FeatureId.Sharing, 6), "off")), "", "the same ship");
        }

        public static void WithoutPatches()
        {
            var bench = new Bench(); bench.Add(FeatureId.Harm, When.Always);
            bench.All.Without(FeatureId.Harm);
            Same(bench.Frame(5) + bench.Frame(6), "", "any ship");
            Check(!bench.All.MayNext(FeatureId.Harm) && bench.All.Off.Count() == 1 && bench.Said.Count == 0, "off, and Hook has said so");
        }

        public static void FuseAlone()
        {
            var fuse = new Fuse(FeatureId.Beams);
            Fuse.Visit = 5;
            Check(!fuse.Blown && fuse.Blow() && fuse.Blown && !fuse.Blow() && !fuse.ForGood, "the first time");
            Fuse.Visit = 6;
            Check(!fuse.Blown && fuse.Blow() && fuse.ForGood, "the second");
            Fuse.Visit = 7;
            Check(fuse.Blown && !fuse.Blow(), "and that is all");
        }
    }
}
