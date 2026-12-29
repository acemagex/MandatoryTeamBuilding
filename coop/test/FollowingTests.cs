// Tests what a guest's PC does next about the host's ship, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("following")]
        static void FollowingTests()
        {
            Test("in the main menu", FromTheMenu);
            Test("from the ship before", FromAShip);
            Test("from somewhere of their own", FromTheirOwn);
            Test("from the Hab of their own career, by their word", FromTheirHab);
            Test("whether the host's shift is on", HostsShift);
            Test("and after the connection broke", AfterABreak);
            Test("what a guest's Hab has of the crew", InTheHab);
            Test("into the host's career", IntoACareer);
            Test("when to leave it alone", LeftAlone);
            Test("whoever leaves the host's ship isn't put back into it without its history", WhoLeft);
            Test("wherever they are, they get there or read why not", GetsThere);
        }

        const int LastOne = 5, HostsOne = 7;   // two ships: the one before, and the one that the host is in
        static Whereabouts InMenu() { return new Whereabouts { Connected = true, Host = HostsOne, AtMenu = true, MenuFor = 10, KnowsShips = true, CanJoin = true }; }
        static Whereabouts InLastOne() { return new Whereabouts { Connected = true, Host = HostsOne, Here = LastOne, Ready = true, Tried = LastOne, MenuFor = -1, KnowsShips = true, CanJoin = true }; }

        delegate void But(ref Whereabouts w);
        static void Then(NextStep want, string when, Whereabouts w, But but = null)
        {
            if (but != null) but(ref w);
            var got = Following.Decide(w);
            Check(got == want, when + ": " + got + " instead of " + want);
        }

        static void FromTheMenu()
        {
            Then(NextStep.Load, "a while there", InMenu());
            Then(NextStep.Nothing, "just got there", InMenu(), (ref Whereabouts w) => w.MenuFor = 2);
            Then(NextStep.Load, "without the list of ships: the load reads it", InMenu(), (ref Whereabouts w) => w.KnowsShips = false);
            Then(NextStep.Load, "from a career", InMenu(), (ref Whereabouts w) => w.InCareer = true);
            Then(NextStep.Load, "with the pay just seen", InMenu(), (ref Whereabouts w) => w.Pay = true);
        }

        static void FromAShip()
        {
            Then(NextStep.Load, "the host is in another one", InLastOne());
            Then(NextStep.AskForMenu, "while it is still being built", InLastOne(), (ref Whereabouts w) => w.Ready = false);
            Then(NextStep.Nothing, "the pay comes first", InLastOne(), (ref Whereabouts w) => w.Pay = true);
            Then(NextStep.FinishFirst, "at work in a shift of their own", InLastOne(), (ref Whereabouts w) => w.OwnShift = true);
            Then(NextStep.FinishFirst, "the same, with the way over the menu", InLastOne(), (ref Whereabouts w) => { w.OwnShift = w.InCareer = true; });
            Then(NextStep.Load, "the same ship, which was changed", InLastOne(), (ref Whereabouts w) => { w.OwnShift = w.Again = true; w.Here = HostsOne; });
            Then(NextStep.OpenMenu, "without the list of ships", InLastOne(), (ref Whereabouts w) => w.KnowsShips = false);
            Then(NextStep.OpenMenu, "from a career to Free Play", InLastOne(), (ref Whereabouts w) => w.InCareer = true);
            Then(NextStep.Load, "from career to career", InLastOne(), (ref Whereabouts w) => { w.InCareer = w.Career = true; w.KnowsShips = false; });
        }

        static void FromTheirOwn()
        {
            Then(NextStep.AskForMenu, "a ship of their own, or their Hab", InMenu(), (ref Whereabouts w) => { w.AtMenu = false; w.MenuFor = -1; });
            Then(NextStep.AskForMenu, "the same with the pay", InMenu(), (ref Whereabouts w) => { w.AtMenu = false; w.MenuFor = -1; w.Pay = true; });
        }

        static Whereabouts AtHome() { return new Whereabouts { Connected = true, Host = HostsOne, MenuFor = -1, InCareer = true, Career = true, CanJoin = true, OwnHab = true, Comes = true, Begun = true }; }

        static void FromTheirHab()
        {
            Then(NextStep.Load, "ready, and the host is at work", AtHome());
            Then(NextStep.AskForReady, "not ready", AtHome(), (ref Whereabouts w) => w.Comes = false);
            Then(NextStep.Nothing, "ready, and the host is in the Hab", AtHome(), (ref Whereabouts w) => w.Begun = false);
            Then(NextStep.OpenMenu, "the host is in Free Play", AtHome(), (ref Whereabouts w) => w.Career = false);
            Then(NextStep.Nothing, "been there before, and the host was asked for it", AtHome(), (ref Whereabouts w) => { w.Tried = HostsOne; w.Asked = true; });
            Then(NextStep.SayStuck, "the same, and the host doesn't answer", AtHome(), (ref Whereabouts w) => w.Tried = HostsOne);
            Then(NextStep.AskForReady, "been there before, and not ready", AtHome(), (ref Whereabouts w) => { w.Tried = HostsOne; w.Comes = false; });
            Then(NextStep.Load, "been in the host's last one", AtHome(), (ref Whereabouts w) => w.Tried = LastOne);
            Then(NextStep.SayWhyNot, "their career doesn't go together with the host's", AtHome(), (ref Whereabouts w) => w.CanJoin = w.Comes = false);
            Then(NextStep.Nothing, "the host has no ship", AtHome(), (ref Whereabouts w) => w.Host = 0);
            Then(NextStep.AskForMenu, "without the crew on the job board, as before", AtHome(), (ref Whereabouts w) => w.OwnHab = w.Comes = false);
            Then(NextStep.Nothing, "just joined, so nobody knows yet whether the crew comes on the job board", AtHome(), (ref Whereabouts w) => { w.OwnHab = w.Comes = false; w.CrewSoon = true; });

            // Every case. Nobody leaves their own career without their word, before the shift, or into a ship whose history is gone. And whoever may go does.
            for (var i = 0; i < 1 << 10; i++)
            {
                Func<int, bool> bit = n => (i >> n & 1) != 0;
                var w = AtHome();
                w.Comes = bit(0); w.Begun = bit(1); w.Asked = bit(2); w.Tried = bit(3) ? HostsOne : 0; w.Career = bit(4); w.CanJoin = bit(5); w.Connected = bit(6); w.Moving = bit(7); w.Host = bit(8) ? HostsOne : 0; w.KnowsShips = bit(9);
                var got = Following.Decide(w); var goes = got == NextStep.Load || got == NextStep.OpenMenu;
                var may = w.Comes && w.Begun && w.Tried == 0 && (w.CanJoin || !w.Career) && w.Connected && !w.Moving && w.Host != 0;
                Check(goes == may, "case " + i + ": " + got + ", and they " + (may ? "should go" : "should stay"));
                if (goes) Check(got == (w.Career ? NextStep.Load : NextStep.OpenMenu), "case " + i + ": " + got + ", the wrong way");
                if (got == NextStep.AskForReady) Check(!w.Comes, "case " + i + ": asked for what they have said");
                Check(got != NextStep.AskForMenu && got != NextStep.FinishFirst, "case " + i + ": " + got);
            }
        }

        static void HostsShift()
        {
            Check(!Following.Begun(false, false, true, true, false, true), "before the host has said where they are");
            Check(Following.Begun(true, false, true, true, true, false), "at work");
            Check(!Following.Begun(true, false, true, false, false, false), "on the end screen, or out of the Hab for another ship");
            Check(Following.Begun(true, false, false, false, false, false), "in a new ship, claimed in the Hab");
            Check(Following.Begun(true, false, false, true, false, false), "the same, and the last news was of the one before");
            Check(!Following.Begun(true, false, false, true, true, false), "a ship that was loaded with the host in the Hab");
            Check(Following.Begun(true, false, false, false, true, true), "no news will come from there");
            for (var i = 0; i < 1 << 5; i++) Check(!Following.Begun((i & 1) != 0, true, (i & 2) != 0, (i & 4) != 0, (i & 8) != 0, (i & 16) != 0), "with the host in the Hab, case " + i);
        }

        // READY in their own Hab with the host at work, and the connection breaks. The host is back, and what they say about the crew can come before
        // their first word about the shift. fromHab: as in Following.Begun.
        static void AfterABreak()
        {
            foreach (var fromHab in new[] { false, true })
            {
                var heard = new ShiftHeard(); var when = fromHab ? " of a ship that was loaded with the host in the Hab" : " of a ship that they claimed";
                Func<int, bool> goes = visit => { var told = heard.About(visit, out var on); return Following.Begun(true, false, told, on, fromHab, false); };
                Check(goes(HostsOne) == !fromHab, "before the first word" + when);
                heard.Said(HostsOne, true); Check(goes(HostsOne), "in the shift" + when);
                heard.Broken(); Check(!goes(HostsOne), "it may be over by now: the shift" + when);
                heard.Said(HostsOne, false); Check(!goes(HostsOne), "it is over: the shift" + when);
                heard.Said(HostsOne, true); heard.Broken(); heard.Said(HostsOne, true); Check(goes(HostsOne), "it is still on: the shift" + when);
                heard.Anew(); Check(goes(HostsOne) == !fromHab, "another host, and no word yet" + when);
            }
            // A host in Free Play never says anything about a shift, so nobody may wait for that.
            var free = new ShiftHeard(); free.Said(LastOne, true); free.Broken();
            Check(!free.About(HostsOne, out var working) && Following.Begun(true, false, false, working, false, false), "into Free Play after a break");
        }

        static void InTheHab()
        {
            for (var i = 0; i < 1 << 7; i++)
            {
                var g = new HabGuest { Own = (i & 1) != 0, Shared = (i & 2) != 0, Follows = (i & 4) != 0, Home = (i & 8) != 0, Working = (i & 16) != 0, CanCome = (i & 32) != 0, Call = (i & 64) != 0 };
                if (g.Follows && (g.Own || !g.Shared)) continue;   // following is being in the host's ship
                var when = "case " + i;
                // The owner, 27 December 2026: whoever is connected sees the crew in the Hab of a career, whoever's it is and wherever the host is.
                Check(g.Screens || (!g.Own && g.Shared && !g.Follows), when + ": the crew isn't on the game's screens");
                if (g.Own) Check(g.Starts == !g.CanCome, when + ": in their own career the button is READY, unless they can't come along");
                else if (g.Follows) Check(g.Starts == g.Working, when + ": in the host's ship they go to work when the host is there");
                else if (g.Shared) Check(g.Starts, when + ": their shift doesn't go together with the host's, so it's theirs to start");
                else Check(g.Starts == !g.Home, when + ": in a copy of a ship that the host has left, they wait for the next one, or carry on alone while there is nobody to wait for");

                // The host's countdown is over. Whoever doesn't go along hears it, and only what they can do from there.
                foreach (var comes in g.Own ? new[] { false, true } : new[] { false })
                {
                    var word = g.Started(comes);
                    Check(word == null == (g.Follows || comes), when + ": told, and they come along, or the other way round: " + word);
                    if (word == null) continue;
                    Check(word.Contains("job board") == (g.Own && g.CanCome), when + ": READY takes them there from their own career, and nowhere else: " + word);
                    Check(word.Contains("Start yours") == !(g.Own && g.CanCome), when + ": a shift of their own is all that is left: " + word);
                    Check(word.Contains("call") == (g.Own && g.CanCome && g.Call), when + ": in a call the board doesn't open: " + word);
                }
            }

            // The line in the log, as in a guest's report: in their own career, with the host at home.
            var guest = new HabGuest { Own = true, Shared = true, Home = true, CanCome = true };
            Check(guest.Log(null, true, true, 5, 0) == "Crew in this guest's Hab: none, and the job board was open. The host: in the Hab, stay 5. This Hab: their own career's, visit 0. Their shift is their own until they are ready", guest.Log(null, true, true, 5, 0));
            guest = new HabGuest { Shared = true, Follows = true, Call = true };
            Check(guest.Log("on the game's screens", true, false, 0, 9) == "Crew in this guest's Hab: on the game's screens. The host: at work. This Hab: the host's ship's, visit 9. Their shift starts with the host's. A SCENE OF THE STORY HOLDS THEM, so no screen opens", guest.Log("on the game's screens", true, false, 0, 9));
        }

        static void IntoACareer()
        {
            Then(NextStep.Load, "from the menu", InMenu(), (ref Whereabouts w) => w.Career = true);
            Then(NextStep.SayWhyNot, "no career of their own", InMenu(), (ref Whereabouts w) => { w.Career = true; w.CanJoin = false; });
            Then(NextStep.OpenMenu, "from Free Play, the menu brings theirs back", InLastOne(), (ref Whereabouts w) => { w.Career = true; w.CanJoin = false; });
            Then(NextStep.Nothing, "just got to the menu", InMenu(), (ref Whereabouts w) => { w.Career = true; w.CanJoin = false; w.MenuFor = 1; });
        }

        static void LeftAlone()
        {
            Then(NextStep.Nothing, "no ship", InMenu(), (ref Whereabouts w) => w.Host = 0);
            Then(NextStep.Nothing, "the host has left the bay, and they are still in the ship", InLastOne(), (ref Whereabouts w) => w.Host = 0);
            Then(NextStep.Nothing, "not connected", InMenu(), (ref Whereabouts w) => w.Connected = false);
            Then(NextStep.Nothing, "the game loads", InMenu(), (ref Whereabouts w) => w.Moving = true);
            Then(NextStep.Nothing, "a test says so", InMenu(), (ref Whereabouts w) => w.StayOut = true);
            Then(NextStep.Nothing, "in it", InLastOne(), (ref Whereabouts w) => w.Here = HostsOne);
            Then(NextStep.Load, "in it, but it was changed", InLastOne(), (ref Whereabouts w) => { w.Here = HostsOne; w.Again = true; });
            Then(NextStep.SayStuck, "tried before: it failed, or they left it", InMenu(), (ref Whereabouts w) => w.Tried = HostsOne);
            Then(NextStep.SayStuck, "the same in a ship of their own", InMenu(), (ref Whereabouts w) => { w.Tried = HostsOne; w.AtMenu = false; w.MenuFor = -1; });
            Then(NextStep.Nothing, "but not while the game loads", InMenu(), (ref Whereabouts w) => { w.Tried = HostsOne; w.Moving = true; });
            Then(NextStep.Load, "and the host's next ship is a new try", InMenu(), (ref Whereabouts w) => w.Tried = LastOne);
            Then(NextStep.Nothing, "their last life is lost, and they read that", InLastOne(), (ref Whereabouts w) => w.LastLife = w.InCareer = w.Career = true);
            Then(NextStep.Nothing, "the same in the host's ship, which was changed", InLastOne(), (ref Whereabouts w) => { w.LastLife = w.Again = true; w.Here = HostsOne; });
        }

        static void WhoLeft()
        {
            Check(Following.Left(HostsOne, HostsOne, HostsOne, false), "out of the host's ship");
            Check(Following.Left(HostsOne, HostsOne, 0, false), "the same after joining again while in it, which forgets what was tried");
            Check(Following.Left(HostsOne, 0, HostsOne, false), "into one of their own, after a load that failed");
            Check(!Following.Left(HostsOne, HostsOne, 0, true), "it was to be loaded again, and its whole history is here");
            Check(!Following.Left(HostsOne, LastOne, LastOne, false), "out of the one before: they still follow into the next");
            Check(!Following.Left(HostsOne, 0, 0, false), "they were never in it");
            Check(!Following.Left(0, 0, 0, false), "the host is in none");
        }

        // Every place somebody can be in, and then half a minute of it.
        static void GetsThere()
        {
            for (var i = 0; i < 1 << 10; i++)
            {
                Func<int, bool> bit = n => (i >> n & 1) != 0;
                var inShip = bit(0); var atMenu = !inShip && bit(1);
                var w = new Whereabouts
                {
                    Connected = true, Host = HostsOne, Here = inShip ? LastOne : 0, Tried = bit(2) ? LastOne : 0, Ready = inShip && bit(3), AtMenu = atMenu, MenuFor = atMenu ? 0 : -1,
                    Moving = bit(4), Pay = bit(5), KnowsShips = bit(6), InCareer = bit(7), Career = bit(8), LastLife = inShip && bit(9)
                };
                foreach (var hasCareer in w.LastLife ? new[] { false } : new[] { true, false })   // with the last life the career is gone
                {
                    var now = w; now.CanJoin = hasCareer && (now.InCareer || atMenu);
                    int menus = 0, loads = 0; NextStep last = NextStep.Nothing;
                    for (var second = 0; second < 30; second++)
                    {
                        last = Following.Decide(now);
                        if (now.LastLife)
                        {
                            Check(last == NextStep.Nothing, "start " + i + ": " + last + " while they read that their last life is lost");
                            if (second == 10) { now.LastLife = now.Ready = false; now.Here = 0; now.AtMenu = true; now.MenuFor = 0; }   // that screen's button
                        }
                        now.Moving = now.Pay = false;
                        if (now.Here != 0) now.Ready = true;
                        if (last == NextStep.OpenMenu) { menus++; now.Here = 0; now.Ready = false; now.AtMenu = true; now.MenuFor = 0; now.CanJoin = hasCareer; }
                        if (last == NextStep.Load) { loads++; now.Here = now.Tried = HostsOne; now.AtMenu = false; now.MenuFor = -1; now.Ready = true; now.InCareer = now.Career; }
                        if (now.AtMenu) now.MenuFor++;
                    }
                    var where = "start " + i + ", a career of their own " + hasCareer + ": ";
                    Check(menus <= 1 && loads <= 1, where + menus + " times to the menu, " + loads + " loads");
                    if (w.Career && !hasCareer && (inShip || atMenu)) Check(last == NextStep.SayWhyNot && now.AtMenu, where + "isn't told why not");
                    else if (inShip || atMenu) Check(now.Here == HostsOne && last == NextStep.Nothing, where + "never gets there");
                    else Check(last == NextStep.AskForMenu && loads == 0, where + "is pulled out of their own");
                }
            }
        }
    }
}
