// The stand-in host's stay in the Hab (HostsHab.cs), which a run in the game leans on: what it says to a guest, and when.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("hosthab")]
        static void HostsHabTests()
        {
            Test("a stand-in host is at work, comes home, counts down with the guest and goes on", HostGoesHome);
        }

        static void HostGoesHome()
        {
            Func<int, ShiftState, float, Frame> news = (number, state, at) => new Frame { Type = Msg.Shift, Body = new ShiftNews { Visit = 7, Number = number, State = state, Clock = true, Now = at, Players = new[] { new Share { Player = 1, Name = "Test-1" } } }.ToBytes() };
            var recorded = new[]
            {
                new Frame { Type = Msg.Crew, Body = new Crew().ToBytes() }, news(3, ShiftState.Working, 1), news(3, ShiftState.Working, 2), news(3, ShiftState.Ended, 2),
                new Frame { Type = Msg.Board, Body = new HostBoard { Career = true, There = true, Ships = new[] { new BoardShip { Key = 5, As = Listed.InBay } } }.ToBytes() },
                new Frame { Type = Msg.Crew, Body = new Crew { Round = 9, Ship = "Old Tub", Offers = new[] { new Offer { Key = 5, Name = "Old Tub" } } }.ToBytes() }, news(4, ShiftState.Working, 9)
            };
            var sent = new List<Frame>(); var others = new[] { 1 };
            var hab = new HostsHab(7, recorded, (type, body) => sent.Add(new Frame { Type = type, Body = body }));
            // Everything said until then, ten times a second.
            var now = 100.0; var went = 0;
            Func<double, Frame[]> until = to => { sent.Clear(); for (; now < to; now += 0.1) if (hab.Look(now, others, 1, "Somebody")) went++; return sent.ToArray(); };
            Func<Frame[], Crew[]> crews = all => all.Where(f => f.Type == Msg.Crew).Select(f => ShipCoop.Crew.From(f.Body)).ToArray();
            Func<Frame[], ShiftNews[]> shifts = all => all.Where(f => f.Type == Msg.Shift).Select(f => ShiftNews.From(f.Body)).ToArray();

            Check(hab.Whole && !hab.Home, "all that it needs was recorded, and it is at work");
            Check(!new HostsHab(8, recorded, (t, b) => { }).Whole, "nothing was recorded of a shift in that ship");
            hab.Back(1); Check(sent.Count == 0, "it hasn't been home yet, so there is no board to tell of");
            var said = until(104.95);
            Check(crews(said).Length == 3 && crews(said).All(c => c.Round == 0 && c.Offers.Length == 0 && c.Left == -1), "at work, said every two seconds: " + crews(said).Length);
            Check(shifts(said).Length == 5 && shifts(said).All(s => s.Visit == 7 && s.Number == 3 && s.State == ShiftState.Working && s.Players[0].Name == "Somebody"), "its shift is on: " + shifts(said).Length);
            Check(!hab.Said("ready") && !hab.Said("hello"), "words that mean nothing now");

            sent.Clear(); Check(hab.Said("home") && hab.Home && !hab.Said("home"), "it comes home once"); Check(sent.Single().Type == Msg.Board, "its ships come first");
            said = until(108); var round = crews(said)[0].Round;
            Check(round != 0 && crews(said).All(c => c.Round == round && c.Ship == "Old Tub" && c.Offers.Length == 1 && c.Ready.Length == 0 && c.Left < 0), "in the Hab, with its ships");
            Check(shifts(said).All(s => s.State == ShiftState.Hab), "no shift is on");

            hab.Take(1, new Sign { Round = round, Ready = true }); Check(crews(until(109))[0].Ready.SequenceEqual(others), "the guest is ready");
            hab.Take(1, new Sign { Round = round }); Check(crews(until(110))[0].Ready.Length == 0, "and not after all");
            hab.Take(1, new Sign { Round = round, Ready = true }); Check(hab.Said("ready"), "both are");
            said = until(112); Check(went == 0 && crews(said).Last().Left > 0 && crews(said).Last().Left <= ReadyUp.Soon, "it counts down");
            said = until(114); Check(went == 1 && !hab.Home && crews(said).Last().Round == 0, "and leaves the Hab");
            Check(shifts(until(118)).Length == 0, "nothing is heard of a shift while it loads");
            said = until(121); Check(shifts(said).Length > 0 && shifts(said).All(s => s.State == ShiftState.Working && s.Number == 4) && shifts(said)[0].Now == 1, "then the next shift begins");
            Check(went == 1, "once");

            // With somebody who can't get ready.
            Check(!hab.Said("anyway") && hab.Said("home"), "home once more"); round = crews(until(121.5))[0].Round;
            hab.Take(1, new Sign { Round = round, Call = true }); said = until(122);
            Check(crews(said).Last().Calls.SequenceEqual(others) && crews(said).Last().Ready.Length == 0 && crews(said).Last().Left < 0, "the guest is in a call");
            Check(hab.Said("anyway"), "a start all the same"); said = until(123);
            Check(crews(said).Last().Left > ReadyUp.Soon && crews(said).Last().Ready.SequenceEqual(new[] { 0 }), "it counts down, for longer");
            until(131); Check(went == 1, "too soon"); until(133); Check(went == 2 && !hab.Home, "and it goes");

            // With somebody who leaves the session and joins again.
            Check(hab.Said("home"), "home a third time"); round = crews(until(133.5))[0].Round;
            hab.Take(1, new Sign { Round = round, Ready = true }); Check(crews(until(134)).Last().Ready.SequenceEqual(others), "ready, before they leave");
            sent.Clear(); hab.Back(1); Check(sent.Single().Type == Msg.Board, "they hear of its ships again");
            said = until(137); Check(hab.Home && crews(said).Length > 0 && crews(said).All(c => c.Round == round && c.Ready.Length == 0), "it is still at home, and they have to say READY again");
        }
    }
}
