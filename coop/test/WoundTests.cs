// Tests what wounds do to somebody who lives on, and what every PC shows of them, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("wounds")]
        static void OpenWoundTests()
        {
            Test("how long one has, by the table of the design", BleedsBy);
            Test("only a kit closes a wound, and air that comes before it is lost", KitThenAir);
            Test("breathing ends together with the air that shoots out", TornTogether);
            Test("a kit in time keeps what is left of the air", TornInTime);
            Test("in a room with air a torn suit doesn't empty", TornInRoom);
            Test("a torn suit: air that is bought, little air, one pip, and a knock on top", TornSpecial);
            Test("a torn suit when its time is changed on the way", TornTurned);
            Test("a med kit stops the bleeding and closes nothing", MedKitStops);
            Test("a kit and a new wound that cross each other", KitCrosses);
            Test("which hands are left", HandsLeft);
            Test("a new limb closes its own wounds and no others", LimbGrown);
            Test("which limb the kiosk has next, and what it says", LimbNext);
            Test("each PC forgets the wounds of the old limb, and shows the others again", BookGrown);
            Test("one's own wounds go along to another number", BookMoves);
            Test("a lost limb in Free Play kills by a clock", FreeClock);
            Test("who is named for bleeding to death", NamedForWounds);
            Test("who is named after a limb was sold", NamedAfterSale);
            Test("our own damage is no impact", OwnDamage);
            Test("each PC shows a wound once, and only on the life it was made in", BookOnce);
            Test("a figure that comes later, or is made anew, gets its wounds", BookLater);
            Test("a deadly hit that nobody died of", BookUndead);
            Test("one death leaves one body, in whatever order the news comes", OneDeathOneBody);
            Test("a death that is taken back takes its body along", TakenBack);
            Test("on the host: what is left of a limb, and the next ship", JudgeLeft);
        }

        // Health goes down in frames of 1/50 s, as the game and OwnWounds take it, and the choking begins once the suit is empty. Without an end: after 90 s.
        static double Lives(OpenWounds wounds, float health, bool room)
        {
            var suit = new TornSuit(); suit.Tear(4, 100); var pips = 4; var air = 100f;
            for (var t = 0.0; t < 90; t += 0.02) { if (health <= 0) return t; suit.Step(ref pips, ref air, !room, 0.02f, Dials.Wounds.AirLasts); health -= (wounds.Bleeds + (air > 0 ? 0 : OpenWounds.Choking)) * 0.02f; }
            return double.PositiveInfinity;
        }

        static void BleedsBy()
        {
            double Of(int limbs, int holes, bool room)
            {
                var w = new OpenWounds(); for (var i = 1; i <= limbs + holes; i++) w.Add(i, i <= limbs ? i : 0, 0);
                return Lives(w, 100 - holes * Dials.Wounds.HoleCost, room);
            }
            void Is(string what, double seconds, double by) { Check(Math.Abs(seconds - by) <= 0.5, what + ": " + seconds.ToString("F1") + " s, not " + by); }
            Is("one hole", Of(0, 1, false), 45); Is("two holes", Of(0, 2, false), 35); Is("three holes", Of(0, 3, false), 25); Check(Of(0, 4, false) == 0, "the fourth kills at once");
            Is("one limb", Of(1, 0, false), 21); Is("a hole before it", Of(1, 1, false), 17.3); Is("two limbs, before the air is gone", Of(2, 0, false), 12.5); Is("three limbs", Of(3, 0, false), 8.3);
            Check(double.IsInfinity(Of(0, 1, true)), "a hole in a room with pressure"); Is("one limb with pressure", Of(1, 0, true), 25); Is("a hole before it, with pressure", Of(1, 1, true), 19); Is("two limbs with pressure", Of(2, 0, true), 12.5); Is("three limbs with pressure", Of(3, 0, true), 8);
        }

        static void KitThenAir()
        {
            var w = new OpenWounds(); var suit = new TornSuit(); Check(!w.Open, "nothing yet"); Check(w.Add(4, 3, 0) && w.Open && w.Bleeds == 4, "an arm is off");
            suit.Tear(4, 100); var pips = 4; var air = 100f; Check(!suit.Step(ref pips, ref air, true, 0.02f, 15) && pips == 3 && air > 99, "one pip is gone at once, or the kiosk would sell no kit: " + pips);
            for (var t = 0f; t < 15.1f; t += 0.02f) Check(!suit.Step(ref pips, ref air, true, 0.02f, 15), "nothing has filled it"); Check(suit.Empty && pips == 0 && air == 0, "now it is empty");
            air = 60; Check(!suit.Step(ref pips, ref air, true, 0.02f, 15) && air == 0, "air before the kit is lost");
            pips = 1; Check(suit.Filled(1) && suit.Step(ref pips, ref air, true, 0.02f, 15) && pips == 1, "a kit"); w.Close(); Check(!w.Open && w.Bleeds == 0 && w.Last == 4 && w.Lost(3), "it closes all, and the arm stays off");
            Check(!w.Add(4, 3, 9) && !w.Open, "the same wound again"); w.NewLife(); Check(!w.Lost(3) && w.Add(4, 3, 20), "a new life");
        }

        // What the game does to a suit's air in a frame before we look: breathing, and a leak at the last pip. At 0 pips it takes all of it.
        static float GameTakes(int pips, float air, float seconds) => pips <= 0 ? 0 : Math.Max(0, air - (pips == 1 ? 5 : 1) * seconds);

        static void TornTogether()
        {
            foreach (var lasts in new[] { 0.5f, 5, 15, 60 }) foreach (var frame in new[] { 1 / 30f, 1 / 144f })
            {
                var suit = new TornSuit(); suit.Tear(4, 100); var pips = 4; var air = 100f; var said = " with " + lasts + " s in frames of " + frame; var seen = new List<int>(); var t = 0f;
                for (; t < lasts + 2 && air > 0; t += frame)
                {
                    air = GameTakes(pips, air, frame); suit.Step(ref pips, ref air, true, frame, lasts); if (seen.Count == 0 || seen[seen.Count - 1] != pips) seen.Add(pips);
                    Check(air >= 0 && Math.Abs(air / 100 - suit.Air.Left) < 0.01f, "the air is " + air + " where " + suit.Air.Left + " shoots out" + said); Check((air > 0) == (pips > 0) && (air > 0) == (suit.Air.Now > 0), "one is gone before the other at " + t + said);
                }
                Check(Math.Abs(t - lasts) <= 2 * frame + 0.01f, "gone after " + t + said); Check(string.Join(" ", seen) == "3 2 1 0" || lasts < 1, "pips: " + string.Join(" ", seen) + said); Check(suit.Empty, "it knows" + said);
            }
        }

        static void TornInTime()
        {
            var suit = new TornSuit(); suit.Tear(4, 90); var pips = 4; var air = 90f; for (var t = 0f; t < 6; t += 0.02f) { air = GameTakes(pips, air, 0.02f); suit.Step(ref pips, ref air, true, 0.02f, 15); }
            Near(air, 54, 0.5, "after 6 of 15 s"); Check(pips == 2, "pips: " + pips); pips = 4; var kept = air; Check(suit.Step(ref pips, ref air, true, 0.02f, 15) && pips == 4 && air == kept, "a kit leaves both as they are");
            suit.Tear(4, air); pips = 4; Check(suit.Air.Left == 1 && !suit.Empty, "torn once more: the hiss starts anew"); for (var t = 0f; t < 15.1f; t += 0.02f) suit.Step(ref pips, ref air, true, 0.02f, 15); Check(air == 0 && pips == 0, "with the air that was left");
        }

        static void TornInRoom()
        {
            var suit = new TornSuit(); suit.Tear(4, 50); var pips = 4; var air = 50f; for (var t = 0f; t < 30; t += 0.02f) { air = Math.Min(100, air + 0.2f); suit.Step(ref pips, ref air, false, 0.02f, 15); Check(pips == 3 && suit.Air.Left == 1, "in the room, at " + t); }
            Near(air, 100, 1e-3, "it fills there as the game wants it"); for (var t = 0f; t < 5.5f; t += 0.02f) suit.Step(ref pips, ref air, true, 0.02f, 15); Near(air, 63.3, 0.5, "outside for 5.5 s"); var left = suit.Air.Left;
            suit.Step(ref pips, ref air, false, 0.02f, 15); Check(suit.Air.Left == left && pips == 2, "back inside"); pips = 3; Check(suit.Step(ref pips, ref air, false, 0.02f, 15), "and a kit works there too");
        }

        static void TornSpecial()
        {
            var suit = new TornSuit(); suit.Tear(4, 40); var pips = 4; var air = 40f; for (var t = 0f; t < 5; t += 0.02f) suit.Step(ref pips, ref air, true, 0.02f, 15); air += 60; suit.Step(ref pips, ref air, true, 0.02f, 15); Check(air > 85, "bought on the way: " + air);
            for (var t = 0f; t < 10.1f; t += 0.02f) suit.Step(ref pips, ref air, true, 0.02f, 15); Check(air == 0 && pips == 0, "it goes with the rest");
            suit.Tear(4, 6); pips = 4; air = 6; for (var t = 0f; t < 6.1f; t += 0.02f) suit.Step(ref pips, ref air, true, 0.02f, 60); Check(air == 0 && pips > 0, "nobody breathes longer for a hole: " + air);
            suit.Tear(1, 80); pips = 1; air = 80; for (var t = 0f; t < 14.5f; t += 0.02f) { air = GameTakes(pips, air, 0.02f); suit.Step(ref pips, ref air, true, 0.02f, 15); } Check(pips == 1 && air > 1, "the last pip stays until the end, and the game's own leak at it takes no more: " + air);
            suit.Tear(4, 80); pips = 4; air = 80; suit.Step(ref pips, ref air, true, 0.02f, 15); pips -= 2; Check(!suit.Step(ref pips, ref air, true, 0.02f, 15) && pips == 1, "a knock takes two more"); pips = 0; suit.Step(ref pips, ref air, true, 0.02f, 15); Check(pips == 0 && air == 0, "and the next one the rest");
            suit.Tear(0, 0); pips = 0; air = 0; Check(!suit.Step(ref pips, ref air, true, 0.02f, 15) && pips == 0 && suit.Air.Now > 0.9f, "in Free Play only the air that shoots out is counted");
        }

        static void TornTurned()
        {
            var suit = new TornSuit(); suit.Tear(4, 100); var pips = 4; var air = 100f; for (var t = 0f; t < 7.5f; t += 0.02f) suit.Step(ref pips, ref air, true, 0.02f, 15); Near(air, 50, 0.5, "half of it"); Near(suit.Until(15), 7.5, 0.1, "seconds left"); Near(suit.Until(200), 50, 0.5, "no longer than one breathes");
            var more = 0f; for (; more < 60 && air > 0; more += 0.02f) suit.Step(ref pips, ref air, true, 0.02f, 40); Near(more, 20, 0.2, "the other half takes half of the new time"); Check(suit.Empty && pips == 0, "both at once");
            for (var t = 0f; t < 5; t += 0.02f) { air = 0; suit.Step(ref pips, ref air, true, 0.02f, 120); Check(air == 0 && pips == 0 && suit.Air.Now == 0, "an empty suit stays empty, however long it could last now"); }
        }

        static void MedKitStops()
        {
            var w = new OpenWounds(); Check(!w.Stop(), "nothing bleeds"); w.Add(1, 0, 0); Check(!w.Stop() && w.Bleeds == 0, "a hole doesn't bleed health"); w.Add(2, 3, 1); w.Add(3, 4, 1); Check(w.Bleeds == 8, "two stumps");
            Check(w.Stop() && w.Bleeds == 0 && w.Open && w.Stumps == 2 && w.Holes == 1 && !w.Stop(), "they stop once, and all is still open"); Check(w.Lost(3), "nor is the arm back");
            w.Add(4, 5, 2); Check(w.Bleeds == 4, "a later one bleeds again"); w.Close(); Check(!w.Open && w.Bleeds == 0, "and a patch kit closes them all");
        }

        static void KitCrosses()
        {
            // On the victim's PC: wounds 1 and 2, the kit, then 3. On the host: 3 before the word of the kit.
            var mine = new OpenWounds(); mine.Add(1, 0, 0); mine.Add(2, 0, 1); mine.Close(); var last = mine.Last; mine.Add(3, 0, 2);
            Check(last == 2 && mine.Holes == 1, "the third is open");
            var judge = Crew(); for (var i = 1; i <= 3; i++) Ask(judge, 0, Shot(1, 10 + i, number: i)); judge.Patched(1, new Patched { Life = 100, Last = last });
            Check(string.Join(" ", judge.Old().Select(o => o.Closed + "")) == "True True False", "and on the host too");
        }

        static void HandsLeft()
        {
            Check(OpenWounds.ToolArm == Bones.Limb(Bones.RightElbow) && OpenWounds.OtherArm == Bones.Limb(Bones.LeftShoulder) && OpenWounds.ToolArm != OpenWounds.OtherArm, "a hand counts as its arm");
            var w = new OpenWounds(); w.Add(1, Bones.Limb(Bones.RightHand), 0); Check(w.Lost(OpenWounds.ToolArm) && !w.Lost(OpenWounds.OtherArm), "the tool arm"); w.Add(2, Bones.Limb(Bones.LeftFoot), 0); Check(!w.Lost(OpenWounds.OtherArm), "a leg is no arm");
        }

        static void LimbGrown()
        {
            int tool = OpenWounds.ToolArm, other = OpenWounds.OtherArm; var w = new OpenWounds(); Check(!w.NewLimb(tool, 9), "it isn't missing");
            w.Add(1, 0, 0, tool); w.Add(2, 0, 0); w.Add(3, tool, 1, tool); w.Add(4, other, 1, other); Check(w.Holes == 2 && w.Stumps == 2 && w.Bleeds == 8, "two holes and two stumps");
            Check(w.NewLimb(tool, 4) && !w.Lost(tool) && w.Lost(other) && w.Holes == 1 && w.Stumps == 1 && w.Bleeds == 4, "the arm, its stump and the hole that was in it"); Check(!w.NewLimb(tool, 4) && !w.Add(3, tool, 2, tool) && !w.Lost(tool), "said twice, and a late word about the old one");
            Check(w.NewLimb(other, 4) && w.Open && w.Bleeds == 0, "the hole in the chest is still open"); w.Add(5, tool, 3, tool); Check(w.Lost(tool) && w.Bleeds == 4, "the new one comes off too"); Check(!w.NewLimb(tool, 4) && w.Lost(tool) && w.Bleeds == 4, "the old sale, said again, doesn't give it back");
            w = new OpenWounds(); w.Add(1, tool, 0, tool); w.Close(); Check(w.Lost(tool) && w.NewLimb(tool, 1) && !w.Open && w.Since(9) < 0, "long after the kit");
            w = new OpenWounds(); w.Add(1, tool, 0, tool); w.Add(2, 0, 0, tool); Check(w.NewLimb(tool, 1) && w.Holes == 1, "a wound that the host didn't know of yet is in the new arm");

            // Beside the kiosk without hands, 2 s for each purchase (docs\design\replacement-limb.md): alive after an arm, a patch kit and air, in this order, when the first is bought by then.
            foreach (var many in new[] { 1, 2 }) foreach (var room in new[] { false, true })
            {
                var by = many == 2 ? 11 : room ? 24 : 19; Check(Buys(many, room, by), many + " stumps" + (room ? " in a room" : "") + ", the arm after " + by + " s"); Check(!Buys(many, room, by + 2), many + " stumps" + (room ? " in a room" : "") + ", the arm too late");
            }
        }

        static bool Buys(int stumps, bool room, double first)
        {
            var w = new OpenWounds(); var suit = new TornSuit(); suit.Tear(4, 100); int pips = 4, done = 0; float air = 100, health = 100; for (var i = 1; i <= stumps; i++) w.Add(i, i == 1 ? OpenWounds.ToolArm : OpenWounds.OtherArm, 0);
            for (var t = 0.0; t < 60; t += 0.02)
            {
                if (done == 0 && t >= first) { done++; w.NewLimb(OpenWounds.ToolArm, stumps); } else if (done == 1 && t >= first + 2) { done++; pips = 4; w.Close(); } else if (done == 2 && t >= first + 4) { done++; air = 100; }
                if (w.Open) suit.Step(ref pips, ref air, !room, 0.02f, 15); if (health <= 0) return false; health -= (w.Bleeds + (!room && air <= 0 ? OpenWounds.Choking : 0)) * 0.02f;
            }
            return true;
        }

        static void LimbNext()
        {
            int tool = OpenWounds.ToolArm, other = OpenWounds.OtherArm, leg = Bones.Limb(Bones.LeftKnee); var w = new OpenWounds(); Check(NewLimbs.Next(w) == 0, "nothing is missing"); w.Add(1, leg, 0); Check(NewLimbs.Next(w) == leg, "a leg"); w.Add(2, other, 0); Check(NewLimbs.Next(w) == other, "a hand goes before it"); w.Add(3, tool, 0); Check(NewLimbs.Next(w) == tool, "and the tool arm before all");
            w.NewLimb(tool, 3); w.NewLimb(other, 3); w.NewLimb(leg, 3); Check(NewLimbs.Next(w) == 0, "all there"); void Same(string got, string want) { Check(got == want, "\"" + got + "\" instead of \"" + want + "\""); }
            Same(NewLimbs.Line(tool), "NEW TOOL ARM"); Same(NewLimbs.Bought(tool, 100000, null), "NEW TOOL ARM: $100,000"); Same(NewLimbs.Bought(other, 100000, "S<a>m"), "NEW ARM. BILLED TO: S(A)M"); Same(NewLimbs.Bought(leg, 0, null), "NEW LEG"); Same(NewLimbs.Billed("Ann", 100000), "LIMB BILLED TO YOU: ANN. $100,000");
        }

        static void BookGrown()
        {
            var b = new WoundBook(); var figure = new object(); int tool = OpenWounds.ToolArm; LimbBack Back(int last, int life = 100) => new LimbBack { Player = 1, Life = life, Limb = (byte)tool, Last = last };
            b.Lives(1, 100); b.Add(Made(1)); b.Add(Made(2, bone: Bones.RightElbow)); b.Add(Made(3, does: HitDoes.Hole, bone: Bones.Spine2)); b.ToShow(1, figure); b.Add(Made(4, does: HitDoes.Hole, bone: Bones.Spine1));
            Check(b.NewLimb(Back(4, 99)).Length == 0 && b.ToShow(1, figure).Length == 1, "of the life before"); b.Add(Made(5, does: HitDoes.Hole, bone: Bones.Spine1));
            Check(string.Join(" ", b.NewLimb(Back(5))) == "2", "the stump goes"); var left = b.ToShow(1, figure); Check(string.Join(" ", left.Select(s => s.News.Number + (s.Again ? " again" : " new"))) == "1 again 3 again 4 again 5 new", "all others once more on the same figure: " + string.Join(" ", left.Select(s => s.News.Number + (s.Again ? " again" : " new"))));
            Check(b.NewLimb(Back(5)).Length == 0 && b.ToShow(1, figure).Length == 0, "said twice"); Check(!b.Add(Made(2, bone: Bones.RightElbow)) && b.ToShow(1, figure).Length == 0, "a late word about the old one"); Check(b.Add(Made(6, bone: Bones.RightElbow)) && b.ToShow(1, figure).Single().News.Number == 6, "the new one comes off");
            Check(b.Add(Made(7, does: HitDoes.Deadly, bone: Bones.RightShoulder)) && b.Dies(1, 100, 7) && b.NewLimb(Back(7)).Length == 0, "nothing for the dead"); b.Lives(1, 101); Check(b.Add(Made(8, 101, bone: Bones.RightElbow)), "in the next life");
            var late = new WoundBook(); Check(late.NewLimb(Back(5)).Length == 0 && !late.Add(Made(2, bone: Bones.RightElbow)) && late.Add(Made(3, does: HitDoes.Hole, bone: Bones.Spine2)), "on a PC that didn't know of it");
        }

        // Player 1 is player 0 from now on.
        static void BookMoves()
        {
            var b = new WoundBook(); var me = new object(); b.Lives(1, 100); b.Add(Made(1, bone: Bones.RightElbow)); b.Add(Made(2)); Check(b.ToShow(1, me).Length == 2, "both arms are off");
            b.Moves(1, 1); b.Moves(3, 2); b.Moves(1, 0); Check(b.ToShow(0, me).Length == 0 && !b.Lives(0, 100), "nothing of it is new"); Check(b.Lives(1, 100) && b.ToShow(1, new object()).Length == 0, "whoever has the old number now is whole");
            Check(string.Join(" ", b.NewLimb(new LimbBack { Player = 0, Life = 100, Limb = (byte)OpenWounds.ToolArm, Last = 2 })) == "1", "a new tool arm"); var left = b.ToShow(0, me).Single(); Check(left.News.Number == 2 && left.News.Victim == 0 && left.Again, "and the other one is still off, on the same player");
        }

        static void FreeClock()
        {
            var w = new OpenWounds(); w.Add(1, 0, 0); Check(!w.BledOut(1000), "a hole is only looks"); w.Add(2, 1, 100); w.Add(3, 2, 110); Check(!w.BledOut(114.9) && w.BledOut(115), "a second limb doesn't start it again");
            var was = Dials.FreePlay.Limb.Now; Dials.FreePlay.Limb.Now = 5; Check(w.BledOut(108), "turned down to 5 s at 8"); Dials.FreePlay.Limb.Now = was; w.NewLife(); Check(!w.BledOut(1000), "a new life");
        }

        static Past.Loss Choked(float health) => new Past.Loss { Cause = HurtCause.NoAir, By = Hurt.Nobody, Health = health };
        static Hurt BledTo(Past p, double at) { p.Took(at, 1, 0, new[] { Choked(2) }); return p.Died(at); }

        static void NamedForWounds()
        {
            Past Me() => new Past { Me = 0 };
            var p = Me(); p.Wound(HurtCause.Stinger, 1); p.Suit(false, false); p.Wound(HurtCause.LimbOff, 2); var d = BledTo(p, 40); Check(d.Cause == HurtCause.LimbOff && d.By == 2, "a hole by one, then an arm by the other: the stump");
            p = Me(); p.Wound(HurtCause.LimbOff, 1); p.Wound(HurtCause.LimbOff, 2); d = BledTo(p, 40); Check(d.By == 1, "two arms: the first");
            p = Me(); for (var i = 0; i < 3; i++) p.Wound(HurtCause.Stinger, 1); p.Wound(HurtCause.Stinger, 2); p.Take(HurtCause.Stinger, 2, 25, 40); p.Took(40, 20, 0, new[] { new Past.Loss { Cause = HurtCause.Impact, By = Hurt.Nobody, Health = 25 } }); d = p.Died(40);
            Check(d.Cause == HurtCause.Stinger && d.By == 2, "the hole that takes the last health names it: " + d);
            p = Me(); p.Wound(HurtCause.LimbOff, 1); p.Suit(false, false); p.Suit(true, false); d = BledTo(p, 60); Check(d.By == 1, "after the kit, and no air yet");
            p = Me(); p.Wound(HurtCause.LimbOff, 1); p.Suit(true, false); p.Suit(true, true); d = BledTo(p, 60); Check(d.By < 0 && d.Cause == HurtCause.NoAir, "kit and air: healed");
            p = Me(); p.Wound(HurtCause.LimbOff, Hurt.Nobody, HurtCause.Explosion); d = BledTo(p, 60); Check(d.Cause == HurtCause.Explosion, "an arm that a blast took");
            p = Me(); var life = p.Life; d = p.Dies(HurtCause.LimbOff, 2, 5); Check(d.Deadly && d.By == 2 && d.Life == life && p.Life == life + 1, "in Free Play");
        }

        static void NamedAfterSale()
        {
            // Player 1 takes the tool arm off with wound 1, and a new one is bought. What else is open says who is named.
            int tool = OpenWounds.ToolArm, other = OpenWounds.OtherArm;
            Past Armless() { var made = new Past { Me = 0 }; made.Wound(HurtCause.LimbOff, 1, number: 1, limb: tool); made.Suit(false, true); return made; }
            var p = Armless(); p.Wound(HurtCause.LimbOff, 2, number: 2, limb: other); p.NewLimb(tool, 2); p.Suit(false, false); var d = BledTo(p, 40); Check(d.Cause == HurtCause.LimbOff && d.By == 2, "the other arm is still off, by player 2: " + d);
            p = Armless(); p.Wound(HurtCause.Stinger, 2, number: 2, limb: 0); p.NewLimb(tool, 2); p.Suit(false, false); d = BledTo(p, 40); Check(d.Cause == HurtCause.Stinger && d.By == 2, "a hole in the chest, by player 2: " + d);
            p = Armless(); p.Wound(HurtCause.Stinger, 1, number: 2, limb: tool); p.Wound(HurtCause.Helmet, 2); p.NewLimb(tool, 2); d = BledTo(p, 40); Check(d.Cause == HurtCause.Helmet && d.By == 2, "a hole in the old arm went with it, and the helmet is broken: " + d);
            p = Armless(); p.Suit(false, false); p.NewLimb(tool, 1); p.Suit(false, false); d = BledTo(p, 40); Check(d.Cause == HurtCause.LimbOff && d.By == 1, "nothing else is open, but that arm has emptied the suit: " + d);
            p = Armless(); p.NewLimb(tool, 1); Check(p.Wounds == 1, "not forgotten yet"); p.Suit(true, true); Check(p.Wounds == 0, "the suit holds and has air: healed"); d = BledTo(p, 40); Check(d.By < 0 && d.Cause == HurtCause.NoAir, "nobody is named for it any more: " + d);
            p = Armless(); p.Wound(HurtCause.LimbOff, 2, number: 2, limb: other); p.NewLimb(tool, 2); p.Wound(HurtCause.LimbOff, 3, number: 3, limb: tool); d = BledTo(p, 40); Check(d.By == 2, "the new arm comes off too: the older stump of the two that are open");
            p = Armless(); p.Wound(HurtCause.LimbOff, 3, number: 5, limb: tool); p.NewLimb(tool, 1); d = BledTo(p, 40); Check(d.By == 3, "a wound with a higher number is in the new arm");
            p = Armless(); p.Wound(HurtCause.LimbOff, 2, number: 2, limb: other); p.NewLimb(other, 2); d = BledTo(p, 40); Check(d.By == 1, "the other one was bought: the first is still open");
        }

        static void OwnDamage()
        {
            var suit = new Past.Loss { Cause = HurtCause.Impact, By = Hurt.Nobody, Pips = 4 };
            var p = new Past { Me = 0 }; p.Wound(HurtCause.LimbOff, 1); Check(p.Took(10.1, 100, 4, new[] { suit }).Count == 1 && p.Wounds == 2, "a hit that breaks a torn suit is told, and a wound of its own");
            p = new Past { Me = 0 }; p.Take(HurtCause.Splitsaw, 1, 1000, 10); Check(p.Took(10.1, 100, 4, new[] { new Past.Loss { Cause = HurtCause.Impact, By = Hurt.Nobody, Health = 1000 } }).Count == 0, "told already"); var d = p.Died(10.1); Check(d.Cause == HurtCause.Splitsaw && d.By == 1, "a cut: " + d);
            p = new Past { Me = 0 }; p.Take(HurtCause.LimbOff, 1, 0, 10); var real = p.Took(10.1, 100, 4, new[] { new Past.Loss { Cause = HurtCause.Impact, By = Hurt.Nobody, Health = 12 } }); Check(real.Count == 1 && real[0].Cause == HurtCause.Impact, "a real impact in the same moment stays one");
        }

        static WoundNews Made(int number, int life = 100, HitDoes does = HitDoes.Limb, int bone = Bones.LeftElbow) => new WoundNews { Visit = 7, Victim = 1, By = 2, Life = life, Number = number, Does = does, Cause = does == HitDoes.Hole ? HurtCause.Stinger : does == HitDoes.Limb ? HurtCause.LimbOff : HurtCause.Splitsaw, Bone = (byte)bone, Way = new Vec(1, 0, 0), Wide = 50 };

        static void BookOnce()
        {
            var b = new WoundBook(); var figure = new object(); Check(b.Lives(1, 100) && !b.Lives(1, 100), "a life, said twice");
            Check(b.Add(Made(1)) && !b.Add(Made(1)), "a wound, said twice"); Check(!b.Add(Made(2, 99)), "of the life before");
            Check(b.ToShow(1, figure).Length == 1 && b.ToShow(1, figure).Length == 0, "shown once"); b.Add(Made(3)); Check(b.ToShow(1, figure).Single().News.Number == 3, "and then the next");
            b.Patched(1, 99, 9); Check(!b.IsClosed(Made(1)), "a kit of the life before"); b.Patched(1, 100, 1); Check(b.IsClosed(Made(1)) && !b.IsClosed(Made(3)), "a kit up to 1");
            Check(b.Dies(1, 100, 0) && !b.Dies(1, 100, 0) && b.Dead(1), "dead once"); Check(!b.Add(Made(4)) && b.ToShow(1, figure).Length == 0, "nothing on the dead");
            Check(!b.Dies(1, 98, 0) && b.Lives(1, 101) && !b.Dead(1) && b.ToShow(1, figure).Length == 0, "back, and whole"); Check(!b.Dies(1, 100, 0) && !b.Dead(1), "the old death once more"); Check(b.IsNow(1, 101) && !b.IsNow(1, 100) && b.IsNow(2, 5), "which life it is");
        }

        static void BookLater()
        {
            var b = new WoundBook(); Check(b.Add(Made(1)) && b.ToShow(1, null).Length == 0, "before their figure is there, and before they said which life it is"); var one = new object(); Check(b.ToShow(1, one).Length == 1, "now"); Check(!new WoundBook().Players.Any(), "nobody yet"); Check(!b.Lives(1, 100), "the same life, said later");
            var two = new object(); b.Add(Made(2)); var some = b.ToShow(1, two); Check(some.Length == 2 && some[0].Again && !some[1].Again, "another figure: its limb is gone already, and the new wound is new");
            some = b.ToShow(1, new object()); Check(some.Length == 2 && some.All(s => s.Again), "a third one"); var old = Made(3); old.Old = true; b.Add(old); Check(b.ToShow(1, two).Last().Again, "from before this player came");
            b.Lives(1, 101); b.Add(Made(4, 101)); Check(!b.ToShow(1, two).Single().Again, "in the next life they are new again"); Check(b.Players.Single() == 1, "who is in it"); b.Forget(1); Check(b.ToShow(1, new object()).Length == 0, "somebody else has their number");
        }

        static void BookUndead()
        {
            var b = new WoundBook(); b.Lives(1, 100); b.Add(Made(1)); var figure = new object(); b.ToShow(1, figure);
            Check(b.Add(Made(2, does: HitDoes.Deadly, bone: Bones.Spine1)) && b.Dies(1, 100, 2) && b.Dead(1), "cut in two, says the host"); Check(!b.Rises(1, 100, 1) && !b.Rises(1, 99, 2) && b.Dead(1), "an answer to another hit, or of another life");
            Check(b.Rises(1, 100, 2) && !b.Rises(1, 100, 2) && !b.Dead(1), "it didn't kill them, says their own PC"); var again = b.ToShow(1, figure).Single(); Check(again.News.Number == 1 && again.Again, "with the arm that was gone before, and without fresh blood");
            Check(!b.Add(Made(2, does: HitDoes.Deadly, bone: Bones.Spine1)), "the same hit once more"); Check(!b.Rises(1, 100, 3) && !b.Add(Made(3, does: HitDoes.Deadly, bone: Bones.Head)), "the answer is here before the hit");
            Check(b.Add(Made(4, does: HitDoes.Deadly, bone: Bones.Head)) && b.Dies(1, 100, 4) && !b.Dies(1, 100, 0) && !b.Rises(1, 100, 4) && b.Dead(1), "their own PC has told of the death: nothing takes that back");
        }

        // What one PC shows of player 1, by the book: what Damage\Hitting.cs, Ship\SharedBodies.cs and Players\Bodies.cs do with it, without the figures.
        sealed class Screen
        {
            readonly WoundBook mBook = new WoundBook(); double mAwaits = -1;
            public int Bodies, Most; public bool Hidden;   // Hidden: they are out of sight, as their body lies there
            public Screen() { mBook.Lives(1, 100); }
            void Make() { if (Hidden) return; Hidden = true; Bodies++; Most = Math.Max(Most, Bodies); }
            void Back(bool none) { if (none && Hidden) Bodies--; Hidden = false; }
            void Falls(double now) { if (!Hidden && mAwaits < 0) mAwaits = now + 1; }
            public void Hear(char news, double now)
            {
                if (news == 'W') { if (mBook.Add(Made(5, does: HitDoes.Deadly, bone: Bones.Spine2)) && mBook.Dies(1, 100, 5)) Falls(now); }
                else if (news == 'F') { mAwaits = -1; Make(); }
                else if (news == 'K') { if (mBook.Dies(1, 100, 0)) Falls(now); }
                else if (news == 'U') { if (mBook.Rises(1, 100, 5)) Back(true); }
                else if (mBook.Lives(1, 101)) Back(false);
            }
            public void Step(double now) { if (mAwaits >= 0 && now >= mAwaits) { mAwaits = -1; if (mBook.Dead(1)) Make(); } }
        }

        // news: what comes, and at: when. W: the host's word for the hit. From the PC of whoever was hit: F how they fell, K the game's own death, U that it didn't kill them, A the next life.
        static Screen Shows(double until, string news, params double[] at)
        {
            var screen = new Screen(); var order = Enumerable.Range(0, news.Length).OrderBy(i => at[i]).ToArray(); var next = 0;
            for (var i = 0; i <= until * 10; i++) { var now = i * 0.1; for (; next < order.Length && at[order[next]] <= now; next++) screen.Hear(news[order[next]], now); screen.Step(now); }
            return screen;
        }

        static void OneDeathOneBody()
        {
            // Their own PC says things in order, however late each is. The host's word for the hit comes at any time, and twice.
            var late = new[] { 0, 0.5, 1.5, 3.5, 10 };
            foreach (var hit in late) foreach (var twice in new[] { 0.5, 4 }) foreach (var fell in late) foreach (var died in late) foreach (var lives in late)
            {
                double dies = fell + died, back = dies + lives + 0.01; var what = "hit at " + hit + " and " + (hit + twice) + ", fell at " + fell + ", died at " + dies + ", back at " + back;
                var s = Shows(35, "WWFKA", hit, hit + twice, fell, dies, back); Check(s.Bodies == 1 && s.Most == 1 && !s.Hidden, what + ": " + s.Bodies + " bodies, at most " + s.Most + ", hidden " + s.Hidden);
                s = Shows(35, "WWFK", hit, hit + twice, fell, dies); Check(s.Bodies == 1 && s.Most == 1 && s.Hidden, what + ", but never back: " + s.Bodies + " bodies, at most " + s.Most + ", hidden " + s.Hidden);
            }
            // From a real session: no word for 8 s. That was a menu, and can still be a PC that hangs. The host has decided, so they stay dead here for as long as it takes.
            var then = Shows(20, "WFK", 0, 8, 8.6); Check(then.Bodies == 1 && then.Most == 1 && then.Hidden, "a word after 8 s: " + then.Bodies + " bodies");
            var hangs = Shows(60, "W", 0); Check(hangs.Bodies == 1 && hangs.Most == 1 && hangs.Hidden, "no word for a minute");
        }

        static void TakenBack()
        {
            var s = Shows(8, "WFU", 0, 0.1, 6); Check(s.Bodies == 0 && s.Most == 1 && !s.Hidden, "they got up again"); s = Shows(20, "WFUFK", 0, 0.1, 6, 9, 9.5); Check(s.Bodies == 1 && s.Most == 1 && s.Hidden, "and died of something else later");
            s = Shows(9, "WU", 0, 5); Check(s.Bodies == 0 && s.Most == 1 && !s.Hidden, "the game kept them safe, and their PC says so after a while"); s = Shows(9, "UW", 0, 0.2); Check(s.Bodies == 0 && s.Most == 0 && !s.Hidden, "that word is here before the hit");
        }

        static void JudgeLeft()
        {
            var j = Crew(); Ask(j, 0, Shot(1, 10, HitDoes.Limb, 1, Bones.LeftElbow, HitTool.Splitsaw));
            Check(Ask(j, 0, Shot(1, 11, HitDoes.Hole, 2, Bones.LeftShoulder)) == ShipCoop.Refusal.None && Ask(j, 0, Shot(1, 11, HitDoes.Hole, 3, Bones.LeftHand)) == ShipCoop.Refusal.LimbGone, "a hole in what is left, and in what is gone");
            Check(Ask(j, 0, Shot(1, 12, HitDoes.Deadly, 4, Bones.LeftShoulder, HitTool.Splitsaw)) == ShipCoop.Refusal.None, "through the shoulder, above the stump");
            j.Whole(); Check(j.Old().Length == 0 && Ask(j, 0, Shot(1, 14, HitDoes.Limb, 5, Bones.LeftElbow, HitTool.Splitsaw)) == ShipCoop.Refusal.None, "in the next ship the arm is back");
        }
    }
}
