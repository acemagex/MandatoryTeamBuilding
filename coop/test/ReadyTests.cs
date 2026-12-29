// Offline tests of ready-up: when the countdown begins, stops and is over, and its messages.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static class ReadyTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        public static void Countdown()
        {
            var r = new ReadyUp(); var two = new[] { 1, 2 };
            Check(!r.Update(0, two, true) && !r.Counting, "outside the Hab");
            r.Take(1, new Sign { Round = 0, Ready = true });
            r.Begin(5);
            Check(r.Ready.Length == 0, "ready before the Hab");
            r.Update(0, two, true);
            r.Take(1, new Sign { Round = 4, Ready = true });
            Check(r.Ready.Length == 0, "an old sign counted");
            r.Take(1, new Sign { Round = 5, Ready = true }); r.Take(2, new Sign { Round = 5, Ready = true }); r.Take(3, new Sign { Round = 5, Ready = true });
            Check(r.Ready.SequenceEqual(two) && r.Waiting.SequenceEqual(new[] { 0 }), "who is ready");
            Check(!r.Update(1, two, true) && !r.Counting, "began without the host");
            // By itself, once everyone is ready and there is a ship.
            r.Set(0, true);
            Check(!r.Update(2, two, false) && !r.Counting, "began without a ship");
            Check(!r.Update(2, two, true) && r.Counting && r.Auto && r.Left(2) == 3 && r.Left(4) == 1, "all ready");
            r.Take(2, new Sign { Round = 5 });
            Check(!r.Update(4, two, true) && !r.Counting, "went on though someone isn't ready any more");
            r.Take(2, new Sign { Round = 5, Ready = true }); r.Update(7, two, true);
            Check(r.Counting && r.Left(7) == 3, "again from the start");
            Check(!r.Update(8, new[] { 1, 2, 3 }, true) && !r.Counting, "went on though someone joined");
            r.Update(9, two, true); r.Cancel();
            Check(!r.Update(10, two, true) && !r.Counting && r.Waiting.SequenceEqual(new[] { 0 }), "began again after the host stopped it");
            // The host's own start doesn't wait for anyone.
            r.Take(1, new Sign { Round = 5 }); r.Press(20);
            Check(!r.Update(20, two, true) && r.Counting && !r.Auto && r.Left(20) == 10 && r.Waiting.SequenceEqual(new[] { 1 }), "the host's start");
            r.Take(2, new Sign { Round = 5 });
            Check(!r.Update(29.9, new[] { 1, 2, 3 }, true) && r.Counting, "stopped by a guest");
            r.Press(29.95);
            Check(r.Left(29.95) < 0.06, "pressing again began it anew");
            Check(!r.Update(30, two, true, true) && r.Counting && r.Left(30.5) == 0, "started while the Hab was busy");
            Check(r.Update(31, two, true) && !r.Counting, "over");
            r.Take(1, new Sign { Round = 5, Ready = true }); r.Take(2, new Sign { Round = 5, Ready = true });
            Check(!r.Update(31, two, true) && !r.Counting, "began again while the shift was starting");
            r.Press(32);
            Check(r.Counting, "the host can press again if it didn't start");
            r.Begin(6);
            Check(!r.Update(31, two, true) && r.Ready.Length == 0, "the next stay starts empty");
            // An automatic countdown pressed by the host becomes theirs; if the ship goes, it stops.
            foreach (var p in new[] { 1, 2 }) r.Take(p, new Sign { Round = 6, Ready = true });
            r.Set(0, true); r.Update(40, two, true); r.Press(41); r.Take(1, new Sign { Round = 6 });
            Check(!r.Update(42, two, true) && r.Counting && r.Left(42) == 1, "taken over by the host");
            Check(!r.Update(42.5, two, false) && !r.Counting, "went on without a ship");
            // Whoever leaves takes their mark and vote along; alone, nothing begins by itself.
            r.Vote(2, 77); r.Update(45, new[] { 1 }, true); r.Update(46, two, true);
            Check(r.Waiting.Contains(2) && r.Votes.Count == 0, "marks of someone who left");
            // A lost connection: whoever comes back under that number isn't ready yet. And nothing begins while the Hab is busy.
            r.Begin(8); foreach (var p in two) r.Take(p, new Sign { Round = 8, Ready = true, Vote = 5 }); r.Set(0, true); r.Forget(2);
            Check(!r.Update(47, two, true) && !r.Counting && r.Waiting.SequenceEqual(new[] { 2 }) && r.Votes.Count == 1, "marks after a reconnect");
            r.Set(2, true);
            Check(!r.Update(48, two, true, true) && !r.Counting, "began while the Hab was busy");
            // The only guest's connection breaks: the countdown stops, and back in the same stay their word counts again.
            r.Begin(9); r.Update(60, new[] { 1 }, true); r.Take(1, new Sign { Round = 9, Ready = true, Vote = 5 });
            Check(!r.Alone() && r.Round == 9 && r.Ready.Length == 0 && r.Votes.Count == 0, "marks of someone whose connection broke");
            r.Set(0, true); r.Update(61, new[] { 1 }, true); r.Take(1, new Sign { Round = 9, Ready = true, Vote = 5 }); r.Update(62, new[] { 1 }, true);
            Check(r.Counting && r.Votes[1] == 5, "their word after coming back");
            Check(r.Alone() && !r.Counting && r.Round == 9 && r.Ready.Length == 0, "went on with nobody there");
            r.Begin(7); r.Set(0, true);
            Check(!r.Update(50, new int[0], true) && !r.Counting, "began alone");
        }

        // Once everyone is ready, a longer countdown drops to 3 s, however that came about.
        public static void Soon()
        {
            var r = new ReadyUp(); var two = new[] { 1, 2 };
            void Says(int player, bool ready) => r.Take(player, new Sign { Round = r.Round, Ready = ready });
            r.Begin(5); r.Update(0, two, true); Says(1, true); r.Press(10);
            Check(!r.Update(11, two, true) && r.Left(11) == 9, "the host's start with someone who isn't ready");
            Says(2, true);
            Check(!r.Update(12, two, true) && r.Left(12) == 3 && !r.Auto, "the last one is ready");
            Says(2, false);
            Check(!r.Update(13, two, true) && r.Counting && r.Left(13) == 2, "the host's goes on from there without them");
            Says(2, true);
            Check(!r.Update(14.5, two, true) && r.Left(14.5) == 0.5, "began anew when they were ready again");
            Check(r.Update(15, two, true) && !r.Counting, "over");
            r.Begin(6); Says(1, true); r.Press(20);
            Check(!r.Update(21, new[] { 1 }, true) && r.Left(21) == 3, "the one who wasn't ready has left");
            r.Begin(7); r.Update(30, two, true); Says(1, true); r.Press(40); r.Update(48, two, true); Says(2, true);
            Check(!r.Update(48.5, two, true) && r.Left(48.5) == 1.5, "less than 3 s got longer");
            r.Begin(8); Says(1, true); Says(2, true); r.Press(60);
            Check(r.Left(60) == 3 && !r.Auto && !r.Update(62.9, two, true) && r.Update(63, two, true), "the host's start with everyone ready");
            r.Begin(9); Says(1, true); Says(2, true); r.Press(70); r.Update(74, two, true, true);
            Check(r.Counting && r.Left(74) == 0, "began anew while the Hab was busy");
        }

        // What the host confirmed on the job board goes together with the host being ready, whatever the others do meanwhile.
        public static void Holding()
        {
            var r = new ReadyUp(); var two = new[] { 1, 2 };
            void Says(int player, bool ready, bool away = false) => r.Take(player, new Sign { Round = r.Round, Ready = ready, Away = away });
            bool Host() => r.Ready.Contains(0);
            r.Begin(5); r.Update(0, two, true);
            Check(!r.Holds, "holds something from the start");
            r.Hold();
            Check(r.Holds && Host() && !r.Update(600, two, true) && !r.Counting && r.Holds, "choosing a ship began the countdown, or was forgotten");
            Says(1, true); Says(2, true); r.Update(601, two, true);
            Check(r.Counting && r.Auto && r.Holds, "all ready");
            Says(2, false);
            Check(!r.Update(602, two, true) && !r.Counting && Host() && r.Holds, "a guest stopped the countdown, and the host is ready for another ship than they chose");
            Says(2, true); r.Update(700, two, true);
            Check(!r.Update(702, two, true) && r.Holds && r.Update(703, two, true) && r.Holds, "over, and what was chosen isn't there any more");
            r.Begin(6);
            Check(!r.Holds, "holds something from the last stay");
            // Every way in which the host isn't ready any more.
            r.Hold(); r.Set(0, false);
            Check(!r.Holds, "not ready any more");
            r.Hold(); r.Press(710); r.Cancel();
            Check(!r.Holds && !Host(), "the host stopped their countdown");
            r.Update(711, two, true); Says(1, false, true); r.Hold(); r.Press(712);
            Check(r.Asking && r.Holds, "asked whether to start anyway");
            r.Cancel();
            Check(!r.Holds && !Host(), "chose to wait");
            r.Hold(); r.Set(1, false); r.Forget(1); r.Update(713, new[] { 2 }, true);
            Check(r.Holds && Host(), "somebody else isn't ready, or left");
            // The last guest leaves while nothing counts: both go, or the shift would start on the ship in the bay once they are back.
            r.Begin(7); r.Update(720, new[] { 1 }, true); r.Hold();
            Check(r.Alone() && !r.Holds && !Host(), "alone, and still ready for the ship that was chosen");
            r.Update(721, new[] { 1 }, true); Says(1, true);
            Check(!r.Update(722, new[] { 1 }, true) && !r.Counting, "came back, and it counts for a ship that nobody chose");
            r.Set(0, true);
            Check(!r.Alone() && Host(), "ready for the ship in the bay, which is still there");
        }

        // Someone still on the end screen of the last shift: the host is asked first.
        public static void Asking()
        {
            var r = new ReadyUp(); var two = new[] { 1, 2 };
            r.Begin(5); r.Update(0, two, true);
            r.Take(1, new Sign { Round = 5, Ready = true, Away = true }); r.Take(2, new Sign { Round = 5, Ready = true });
            Check(r.Away.SequenceEqual(new[] { 1 }) && r.Ready.SequenceEqual(new[] { 2 }), "who is away, and not ready then");
            r.Set(0, true);
            Check(!r.Update(1, two, true) && !r.Counting && !r.Asking, "began or asked by itself");
            r.Press(2);
            Check(r.Asking && !r.Counting && !r.Update(60, two, true) && r.Asking && !r.Counting, "didn't ask, or didn't wait for the answer");
            r.Press(61);   // yes
            Check(!r.Asking && r.Counting && !r.Auto && r.Left(61) == 10 && !r.Update(70, two, true) && r.Update(71, two, true), "start anyway");
            r.Press(72); r.Cancel();   // no
            Check(!r.Asking && !r.Counting && r.Away.Length == 1 && !r.Update(100, two, true) && !r.Counting, "went on after the host chose to wait");
            r.Press(101); r.Take(1, new Sign { Round = 5 });
            Check(!r.Update(102, two, true) && !r.Asking && r.Counting && !r.Auto && r.Left(102) == 10, "came home while the host was asked");
            r.Cancel(); r.Take(1, new Sign { Round = 5, Away = true }); r.Press(110);
            Check(r.Asking && !r.Update(111, new[] { 2 }, true) && r.Counting, "left while the host was asked");
            r.Cancel(); r.Update(112, two, true);
            Check(r.Away.Length == 0, "whoever gets that number next isn't away");
            r.Take(1, new Sign { Round = 5, Away = true }); r.Press(120); r.Update(121, two, false);
            Check(!r.Asking && !r.Counting, "asked on without a ship");
            r.Press(122);
            Check(r.Asking && r.Alone() && !r.Asking && !r.Counting, "asked on with nobody there");
            r.Update(123, two, true); r.Take(1, new Sign { Round = 5, Away = true }); r.Press(124); r.Begin(6);
            Check(!r.Asking && r.Away.Length == 0, "asked on in the next stay");
            r.Update(125, two, true); r.Take(1, new Sign { Round = 5, Away = true }); r.Press(126);
            Check(!r.Asking && r.Counting, "an old sign counted");
        }

        // Someone held by a scene of the story, who can't get ready until it is over. It is the same question as with the end screen.
        public static void Calls()
        {
            var r = new ReadyUp(); var two = new[] { 1, 2 };
            r.Begin(5); r.Update(0, two, true);
            r.Take(1, new Sign { Round = 5, Ready = true, Call = true }); r.Take(2, new Sign { Round = 5, Ready = true, Away = true });
            Check(r.Calls.SequenceEqual(new[] { 1 }) && r.Away.SequenceEqual(new[] { 2 }) && r.Held.SequenceEqual(two) && r.Ready.Length == 0, "who is in a call, and not ready then");
            r.Set(0, true); r.Press(2);
            Check(r.Asking && !r.Counting, "didn't ask about somebody in a call");
            r.Take(2, new Sign { Round = 5, Ready = true });
            Check(!r.Update(3, two, true) && r.Asking && !r.Counting && r.Held.SequenceEqual(new[] { 1 }), "one of the two is still in a call");
            r.Take(1, new Sign { Round = 5 });
            Check(!r.Update(4, two, true) && !r.Asking && r.Counting && !r.Auto && r.Left(4) == 10 && r.Calls.Length == 0, "the call was over while the host was asked");
            r.Cancel(); r.Take(1, new Sign { Round = 5, Call = true }); r.Press(10); r.Press(11);
            Check(!r.Asking && r.Counting && r.Calls.Length == 1 && r.Update(21, two, true), "start anyway");
            r.Begin(6); Check(r.Calls.Length == 0, "in a call in the next stay too");
            r.Update(30, two, true); r.Take(1, new Sign { Round = 6, Call = true });
            r.Update(31, new[] { 2 }, true); r.Update(32, two, true);
            Check(r.Calls.Length == 0, "whoever gets that number next isn't in a call");

            // The host themself. The others see it, and nobody asks the host about it.
            r.InCall(0, true); Check(r.Calls.SequenceEqual(new[] { 0 }) && r.Held.Length == 0, "the host in a call");
            r.InCall(0, false); Check(r.Calls.Length == 0, "and out of it");
        }

        public static void Messages()
        {
            var sign = Sign.From(new Sign { Round = 9, Ready = true, Vote = -3 }.ToBytes());
            Check(sign.Round == 9 && sign.Ready && !sign.Away && sign.Vote == -3 && Sign.From(new Sign { Away = true }.ToBytes()).Away && !sign.Call && Sign.From(new Sign { Call = true }.ToBytes()).Call, "sign");
            var crew = new Crew { Round = 9, Left = 7.5f, Auto = true, Ship = "Lynx", Ready = new[] { 0, 3 }, Away = new[] { 2 }, Calls = new[] { 0, 1 }, Offers = new[] { new Offer { Key = 4, Name = "Mackerel", Kind = "Cargo", Value = 1e7f }, new Offer { Key = -5, Name = new string('x', 200) } } };
            crew.Votes[2] = 4; crew.Votes[1] = -5;
            var back = Crew.From(crew.ToBytes());
            Check(back.Round == 9 && back.Left == 7.5f && back.Auto && back.Ship == "Lynx" && back.Ready.SequenceEqual(crew.Ready) && back.Away.SequenceEqual(crew.Away) && back.Calls.SequenceEqual(crew.Calls), "crew");
            Check(back.Votes.Count == 2 && back.Votes[2] == 4 && back.Votes[1] == -5 && back.Offers.Length == 2 && back.Offers[0].Same(crew.Offers[0]) && back.Offers[1].Name.Length == Offer.MaxText, "votes and offers");
            Check(Crew.From(new Crew().ToBytes()).Left == -1, "empty");
            foreach (var bad in new[] { new Crew { Left = 61 }, new Crew { Left = -2 }, new Crew { Left = float.NaN }, new Crew { Ready = new[] { 4 } }, new Crew { Ready = new[] { 1, 1 } }, new Crew { Ready = new int[5] }, new Crew { Away = new[] { 4 } }, new Crew { Away = new[] { 1, 1 } }, new Crew { Away = new int[5] }, new Crew { Calls = new[] { 4 } }, new Crew { Calls = new[] { 1, 1 } }, new Crew { Calls = new int[5] },
                new Crew { Votes = new Dictionary<int, int> { { 9, 1 } } }, new Crew { Offers = new[] { new Offer() } }, new Crew { Offers = new[] { new Offer { Key = 1, Value = float.NaN } } },
                new Crew { Offers = Enumerable.Range(1, Offer.Most + 1).Select(i => new Offer { Key = i }).ToArray() } })
            {
                var refused = false;
                try { Crew.From(bad.ToBytes()); } catch (InvalidDataException) { refused = true; }
                Check(refused, "accepted a bad one");
            }
        }

        static BoardShip Ship(int key, Listed how = Listed.Usual, int size = 3) { return new BoardShip { Key = key, As = how, Layout = Enumerable.Range(0, size).Select(i => (byte)(key + i)).ToArray() }; }

        public static void Board()
        {
            var sent = new HostBoard { Career = true, There = true, Rank = 12, Ships = new[] { Ship(9, Listed.New), Ship(-4), Ship(5, Listed.Lower, HostBoard.MaxShip), Ship(8, Listed.InBay, 0) } };
            var back = HostBoard.From(sent.ToBytes());
            Check(back.There && back.Rank == 12 && back.Same(sent) && back.Ships.Zip(sent.Ships, (a, b) => a.Layout.SequenceEqual(b.Layout)).All(same => same), "there and back");
            Check(new HostBoard().Same(HostBoard.From(new HostBoard().ToBytes())), "nobody's");
            Check(!new HostBoard { Career = true, There = true }.Same(new HostBoard()) && !new HostBoard { Career = true, There = true, Rank = 1 }.Same(new HostBoard { Career = true, There = true }), "another rank");
            Check(!new HostBoard { Career = true }.Same(new HostBoard()) && HostBoard.From(new HostBoard { Career = true }.ToBytes()).Career, "in a career without ships to show");
            Check(!new HostBoard { Ships = new[] { Ship(1), Ship(2) } }.Same(new HostBoard { Ships = new[] { Ship(2), Ship(1) } }) && !new HostBoard { Ships = new[] { Ship(1) } }.Same(new HostBoard { Ships = new[] { Ship(1, Listed.Lower) } }), "another list");
            var full = new HostBoard { Career = true, There = true, Ships = Enumerable.Range(1, HostBoard.Most).Select(i => Ship(i, Listed.Usual, HostBoard.MaxShip)).ToArray() }.ToBytes();
            Check(full.Length < Wire.MaxFrame && HostBoard.From(full).Ships.Length == HostBoard.Most, "the largest one doesn't fit");
            foreach (var bad in new[]
            {
                new HostBoard { Career = true, Ships = new[] { Ship(1) } }, new HostBoard { There = true }, new HostBoard { Career = true, There = true, Rank = -1 }, new HostBoard { Career = true, There = true, Rank = HostBoard.MaxRank + 1 },
                new HostBoard { Career = true, There = true, Ships = new[] { Ship(0) } }, new HostBoard { Career = true, There = true, Ships = new[] { Ship(1), Ship(1) } }, new HostBoard { Career = true, There = true, Ships = new[] { Ship(1, (Listed)4) } },
                new HostBoard { Career = true, There = true, Ships = new[] { Ship(1, Listed.New, 0) } }, new HostBoard { Career = true, There = true, Ships = new[] { Ship(1, Listed.InBay), Ship(2, Listed.InBay) } },
                new HostBoard { Career = true, There = true, Ships = new[] { Ship(1, Listed.Usual, HostBoard.MaxShip + 1) } }, new HostBoard { Career = true, There = true, Ships = Enumerable.Range(1, HostBoard.Most + 1).Select(i => Ship(i)).ToArray() }
            }) Refused(bad.ToBytes());
            var cut = sent.ToBytes(); Refused(cut.Take(cut.Length - 1).ToArray()); Refused(cut.Concat(new byte[1]).ToArray());
        }

        // A guest claims nothing while the host is in a career, and nothing before it is known either.
        public static void Claiming()
        {
            var career = new HostBoard { Career = true }; var ships = new HostBoard { Career = true, There = true }; var none = new HostBoard();
            var yesNo = new[] { false, true };
            foreach (var ship in new bool?[] { null, false, true }) foreach (var said in new[] { null, none, career, ships }) foreach (var coming in yesNo) foreach (var hab in yesNo)
            {
                var when = "hab " + hab + ", ship " + (ship == null ? "none" : ship.ToString()) + ", said " + (said == null ? "nothing" : said.Career + " " + said.There) + ", coming " + coming;
                Check(Claims.For(false, hab, ship, said, coming) == Claim.Free, "stopped somebody who was never with the host: " + when);
                var got = Claims.For(true, hab, ship, said, coming);
                if (hab || said == career || said == ships) Check(got != Claim.Free, "claimed while the host is in a career: " + when);
                if (!hab && said == none) Check(got == Claim.Free, "stopped though the host isn't in a career: " + when);   // also with a ship from an earlier session
                if (!hab && said == null) Check((got == Claim.Free) == (ship == false), "not known yet: " + when);
                if (got == Claim.OnItsWay) Check(coming && (said == null || said.There), "promised a list that can't come: " + when);
            }
            Check(Claims.For(true, false, null, null, true) == Claim.OnItsWay && Claims.For(true, false, true, ships, true) == Claim.OnItsWay, "just joined, and while the ships are being read");
            Check(Claims.For(true, true, true, ships, false) == Claim.HostChooses && Claims.For(true, false, true, career, true) == Claim.HostChooses, "a list that can't be shown, and none yet");
        }

        static void Refused(byte[] bad)
        {
            try { HostBoard.From(bad); } catch (InvalidDataException) { return; }
            throw new Exception("accepted a bad board");
        }
    }
}
