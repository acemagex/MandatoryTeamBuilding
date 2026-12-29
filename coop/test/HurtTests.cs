// Tests what a hurt is called, which one of several names a death, and whose doing it was, without the game.
// The rules: docs\design\damage-and-death.md, sections 3 and 7.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        const int Sam = 0, Ana = 1, Ben = 2;   // Sam is the one who gets hurt

        [Group("hurts")]
        static void HurtTests()
        {
            Test("every kind of damage in the game has its cause", CausesOfTheGame);
            Test("how much is taken, for each of the game's four ways to say it", WaysToTake);
            Test("one hurt for each cause, however many bites", OneForEachCause);
            Test("of two in one frame the right one names the death", FirstInRank);
            Test("a cutter's hit is told once and still names the death", OwnHitsOnce);
            Test("a hit that the game never took is forgotten", OwnHitsStale);
            Test("choking is told once a second", Dripping);
            Test("named: cutter, until the wound is patched and there is air", NamedByWound);
            Test("named: with several wounds a stump before a hole, and the older one", NamedBySeveral);
            Test("named: who had the part that hit or crushed them", NamedByPart);
            Test("named: whoever set off the blast, also by way of a wall", NamedByBlast);
            Test("named: whoever made the hole that pulled the air out", NamedByAir);
            Test("named: whoever cut the part that burns, freezes or is live", NamedByCut);
            Test("named: whoever set them on fire, until it is out", NamedByFire);
            Test("named: whoever threw them, for 10 s, and out of bounds until they are back", NamedByThrow);
            Test("named: whoever broke the helmet that they choke with", NamedByHelmet);
            Test("nobody is named for their own doing, or for somebody else's with their number", NamedNobody);
            Test("the next life begins with nothing", NextLife);
            Test("what a death was is known before it is told, with the place of the knock", KnownAsTheyDie);
            Test("who had a part and who cut it is kept for 10 s", PartsTests);
            Test("one listener that breaks is off, and the others go on", Listeners);
        }

        static void CausesOfTheGame()
        {
            var right = new Dictionary<string, HurtCause>
            {
                { "Furnace", HurtCause.Furnace }, { "Processed", HurtCause.Processor }, { "BlueExplosion", HurtCause.Explosion }, { "Explosion", HurtCause.Explosion }, { "XLTankExplosion", HurtCause.Explosion },
                { "Crushed", HurtCause.Crushed }, { "HelmetShattered", HurtCause.Helmet }, { "Impact", HurtCause.Impact }, { "Bounds", HurtCause.Bounds }, { "Electrical", HurtCause.Current },
                { "Heat", HurtCause.Fire }, { "Cold", HurtCause.Cold }, { "Radiation", HurtCause.Radiation }, { "Asphyxiation", HurtCause.NoAir }, { "OxygenLeaking", HurtCause.Helmet }
            };
            foreach (var one in right) Check(Causes.Of(one.Key + "_DamageTypeAsset") == one.Value, one.Key);
            Check(Causes.GameNames.Count() == right.Count, "a kind without a test");
            foreach (var odd in new[] { null, "", "Heat", "_DamageTypeAsset", "Yanked_DamageTypeAsset", "heat_DamageTypeAsset" }) Check(Causes.Of(odd) == HurtCause.Unknown, "unknown: " + odd);
            var all = (HurtCause[])Enum.GetValues(typeof(HurtCause));
            Check(all.Length == 21 && (int)HurtCause.LimbOff == 20 && (int)HurtCause.Splitsaw == 1 && (int)HurtCause.Impact == 13, "the numbers are those of the cases");
            Check(all.All(c => Causes.Rank(c) >= 0) && all.Select(Causes.Rank).Distinct().Count() == all.Length, "each has a rank of its own");
        }

        static void WaysToTake()
        {
            Check(Past.Taken(0, -8, 50, 100) == 8, "taken off");
            Check(Past.Taken(0, 30, 50, 100) == 0, "a med kit takes nothing");
            Check(Past.Taken(1, 0, 50, 100) == 50, "set to nothing");
            Check(Past.Taken(1, 0.2f, 50, 100) == 30, "set to a fifth");
            Check(Past.Taken(1, 1, 50, 100) == 0, "filled up");
            Check(Past.Taken(2, -0.25f, 50, 100) == 25, "a quarter of all taken off");
            Check(Past.Taken(3, 0, 4, 4) == 4, "a suit set to 0");
            Check(Past.Given(0, 30, 50, 100) == 30 && Past.Given(0, 80, 50, 100) == 50 && Past.Given(0, -8, 50, 100) == 0, "a med kit gives as much as there is room for");
            Check(Past.Given(1, 1, 0, 4) == 4 && Past.Given(2, 0.5f, 1, 4) == 2 && Past.Given(3, 4, 0, 4) == 4 && Past.Given(3, 0, 4, 4) == 0 && Past.Given(1, 1, 4, 4) == 0, "a patch kit, however the game puts it");
        }

        static Past Sams() { return new Past { Me = Sam }; }
        static Past.Loss Of(HurtCause cause, float health, int pips = 0, int by = Hurt.Nobody, ulong with = 0) { return new Past.Loss { Cause = cause, Health = health, Pips = pips, By = by, With = with }; }
        static List<Hurt> Take(Past past, double now, params Past.Loss[] losses) { return past.Took(now, 100, 4, losses); }

        // What takes the last health, and then the death a moment later.
        static Hurt Dies(Past past, double now, params Past.Loss[] losses) { Take(past, now, losses); return past.Died(now + 0.1); }

        static void Named(Hurt death, HurtCause cause, int by, string what)
        {
            Check(death.Deadly && death.Who == Sam, what + ": it is Sam's death");
            Check(death.Cause == cause && death.By == by, what + ": " + death.Cause + " by " + death.By + " instead of " + cause + " by " + by);
        }

        static void OneForEachCause()
        {
            var past = Sams();
            past.Hit(new Past.Knock { Speed = 9, By = Hurt.Nobody, With = 5 }, 9.9);
            past.Hit(new Past.Knock { Speed = 15, By = Ana, With = 7, At = new Vec(1, 2, 3), Way = new Vec(0, 1, 0) }, 10);
            past.Hit(new Past.Knock { Speed = 11, By = Hurt.Nobody, With = 6 }, 10);
            var told = Take(past, 10.02, Of(HurtCause.Impact, 0, 2), Of(HurtCause.Impact, 10), Of(HurtCause.Fire, 8), Of(HurtCause.Impact, 0, 1), Of(HurtCause.Impact, 20));
            Check(told.Count == 2, "two causes: " + told.Count);
            Check(told[0].Cause == HurtCause.Impact && told[0].Lost == 30 && told[0].Pips == 3, "the four bites of one knock together: " + told[0]);
            Check(told[0].Strength == 15 && told[0].With == 7 && told[0].By == Ana && told[0].Placed && told[0].At.Y == 2 && told[0].Way.Y == 1, "the hardest knock says how and where: " + told[0]);
            Check(told[1].Cause == HurtCause.Fire && told[1].Strength == 8 && !told[1].Placed && !told[1].Deadly, "fire has no place: " + told[1]);
            Check(Take(past, 11, Of(HurtCause.Impact, 12))[0].With == 0, "an old knock isn't this one");
            Check(Take(past, 12).Count == 0 && Take(past, 12, Of(HurtCause.Fire, 0)).Count == 0, "nothing taken, nothing told");
            Check(past.Took(13, 0, 0, new[] { Of(HurtCause.Fire, 8) }).Count == 0, "the dead can't be hurt");
        }

        static void FirstInRank()
        {
            // The order on the page. Each against all that come behind it, in whatever order the game has them.
            var order = new[] { HurtCause.Splitsaw, HurtCause.StingerHead, HurtCause.Furnace, HurtCause.Processor, HurtCause.Explosion, HurtCause.Crushed, HurtCause.Helmet, HurtCause.Impact, HurtCause.Bounds, HurtCause.Current, HurtCause.Fire, HurtCause.Cold, HurtCause.Radiation, HurtCause.NoAir };
            for (var i = 0; i < order.Length; i++)
                for (var j = i + 1; j < order.Length; j++)
                {
                    Check(Dies(Sams(), 10, Of(order[i], 50), Of(order[j], 60)).Last == order[i], order[i] + " before " + order[j]);
                    Check(Dies(Sams(), 10, Of(order[j], 60), Of(order[i], 50)).Last == order[i], order[i] + " before " + order[j] + ", the other way round");
                }
            Check(Dies(Sams(), 10, Of(HurtCause.Helmet, 0, 4), Of(HurtCause.Fire, 60)).Last == HurtCause.Fire, "only what takes health can kill");
            var past = Sams();
            Take(past, 10, Of(HurtCause.Splitsaw, 15));
            Named(Dies(past, 12, Of(HurtCause.Cold, 8)), HurtCause.Cold, Hurt.Nobody, "the last health counts, not the rank of what came before");
            Named(Sams().Died(10), HurtCause.Unknown, Hurt.Nobody, "a death without a hurt");
            past = Sams();
            Take(past, 10, Of(HurtCause.Cold, 8));
            Named(past.Died(20), HurtCause.Unknown, Hurt.Nobody, "nor is it one from long ago");
        }

        // The body needs it in the moment of the death, and the report a little later in that frame.
        static void KnownAsTheyDie()
        {
            var past = Sams(); past.Hit(new Past.Knock { Speed = 15, By = Ana, With = 7, At = new Vec(100, 2, 3), On = new Vec(0.1f, -0.9f, 0), Way = new Vec(0, 1, 0) }, 10); Take(past, 10.02, Of(HurtCause.Impact, 60));
            for (var i = 0; i < 2; i++) { var now = past.Dying(10.1); Check(now.Cause == HurtCause.Impact && now.Last == HurtCause.Impact && now.By == Ana && now.Placed && now.Strength == 15 && now.On.Y == -0.9f && now.At.X == 100, "asked " + (i + 1) + " times: " + now); }
            var life = past.Life; var told = past.Died(10.1); Named(told, HurtCause.Impact, Ana, "told after it was asked"); Check(told.Life == life && past.Life == life + 1 && told.On.Y == -0.9f, "one death, and not two"); Check(past.Dying(10.2).Cause == HurtCause.Unknown, "the next life knows nothing of it");

            past = Sams(); past.Blast(HurtCause.Explosion, Ben, true, 19); past.Hit(new Past.Knock { Speed = 12, By = Hurt.Nobody }, 20); Take(past, 20.02, Of(HurtCause.Impact, 60)); var wall = past.Dying(20.1); Check(wall.Cause == HurtCause.Explosion && wall.Last == HurtCause.Impact && wall.By == Ben, "by way of a wall: " + wall);
            past = Sams(); past.Squeezed(new Past.Knock { Speed = 5, By = Hurt.Nobody, Way = new Vec(1, 0, 0) }, 30); Take(past, 30.02, Of(HurtCause.Crushed, 1000)); var flat = past.Dying(30.1); Check(flat.Last == HurtCause.Crushed && flat.Placed && flat.Way.X == 1, "between two things: " + flat);
            Check(!Sams().Dying(40).Placed && Sams().Dying(40).Cause == HurtCause.Unknown, "nobody knows why");
        }

        static void OwnHitsOnce()
        {
            var past = Sams();
            past.Take(HurtCause.Stinger, Ana, 5, 10);
            var told = Take(past, 10.02, Of(HurtCause.Impact, 5), Of(HurtCause.Fire, 8));
            Check(told.Count == 1 && told[0].Cause == HurtCause.Fire && told[0].Lost == 8, "only the burning is news: " + string.Join("; ", told));
            Named(past.Died(10.1), HurtCause.Stinger, Ana, "killed by the hit itself");
            past.Take(HurtCause.Splitsaw, Ben, 15, 20);
            Check(Take(past, 20.02, Of(HurtCause.Impact, 15, 0, Hurt.Nobody, 77)).Count == 1, "a part that hits them isn't ours");
            Check(Take(past, 20.04, Of(HurtCause.Impact, 15)).Count == 0, "and this one is");
        }

        static void OwnHitsStale()
        {
            var past = Sams();
            past.Take(HurtCause.Stinger, Ana, 5, 10);
            Check(Take(past, 13, Of(HurtCause.Impact, 5)).Count == 1, "3 s later it is something else");
        }

        static void Dripping()
        {
            var past = Sams(); var told = new List<Hurt>();
            for (var i = 0; i < 150; i++) told.AddRange(Take(past, 10 + i * 0.02, Of(HurtCause.NoAir, 0.05f)));
            Check(told.Count == 3, "3 s: " + told.Count);
            Check(told[0].Lost == 0.05f && Math.Abs(told[1].Lost - 2.5f) < 0.06f, "each says how much since the last one: " + told[1].Lost);
            Named(past.Died(13.1), HurtCause.NoAir, Hurt.Nobody, "still the cause of the death between two of them");

            // Each of them is by whoever made the wound, however long ago, as the death is.
            past = Sams(); past.Take(HurtCause.Stinger, Ana, 25, 10); past.Wound(HurtCause.Stinger, Ana); past.Did(Ben, 35);
            Check(Take(past, 12, Of(HurtCause.NoAir, 1))[0].By == Ana && Take(past, 40, Of(HurtCause.NoAir, 1))[0].By == Ana && Take(past, 90, Of(HurtCause.NoAir, 1))[0].By == Ana, "2, 30 and 80 s after the hole");
            Check(Take(past, 91.5, Of(HurtCause.Cold, 8))[0].By == Hurt.Nobody, "but nothing else is"); past.Suit(true, false); past.Suit(true, true); Check(Take(past, 95, Of(HurtCause.NoAir, 1))[0].By == Hurt.Nobody, "healed, and then out of air by oneself");
        }

        static void NamedByWound()
        {
            var past = Sams();
            past.Wound(HurtCause.Stinger, Ana);
            past.Suit(false, true); past.Suit(false, false);
            Named(Dies(past, 40, Of(HurtCause.NoAir, 1)), HurtCause.Stinger, Ana, "a hole, 40 s later");

            past.Wound(HurtCause.Stinger, Ana);
            past.Suit(true, false);
            Named(Dies(past, 90, Of(HurtCause.NoAir, 1)), HurtCause.Stinger, Ana, "patched, but no air since");

            past.Wound(HurtCause.Stinger, Ana);
            past.Suit(false, true); past.Suit(true, false); past.Suit(true, true);
            Check(past.Wounds == 0, "a kit and then air heal it");
            Named(Dies(past, 200, Of(HurtCause.NoAir, 1)), HurtCause.NoAir, Hurt.Nobody, "after that nobody is named");

            past.Wound(HurtCause.LimbOff, Ben);
            Named(Dies(past, 300, Of(HurtCause.LimbOff, 4)), HurtCause.LimbOff, Ben, "bled to death");
            past.Wound(HurtCause.LimbOff, Ben, HurtCause.Explosion);
            Named(Dies(past, 400, Of(HurtCause.NoAir, 1)), HurtCause.Explosion, Ben, "a blast took the arm");
            past.Wound(HurtCause.Stinger, Ana);
            Named(Dies(past, 500, Of(HurtCause.Furnace, 100)), HurtCause.Furnace, Hurt.Nobody, "somebody with a hole can still die by anything else");
        }

        static void NamedBySeveral()
        {
            var past = Sams();
            past.Wound(HurtCause.Stinger, Ana); past.Wound(HurtCause.LimbOff, Ben);
            Named(Dies(past, 40, Of(HurtCause.NoAir, 1)), HurtCause.LimbOff, Ben, "Ana's hole, then Ben takes an arm off");
            past.Wound(HurtCause.LimbOff, Ana); past.Wound(HurtCause.LimbOff, Ben);
            Named(Dies(past, 40, Of(HurtCause.LimbOff, 4)), HurtCause.LimbOff, Ana, "Ana takes one arm off, Ben the other");
            for (var i = 0; i < 3; i++) past.Wound(HurtCause.Stinger, Ana);
            past.Take(HurtCause.Stinger, Ben, 25, 40); past.Wound(HurtCause.Stinger, Ben);
            Named(Dies(past, 40, Of(HurtCause.Impact, 25)), HurtCause.Stinger, Ben, "three holes by Ana, and Ben's hit takes the last health");
            past.Wound(HurtCause.Stinger, Ana); past.Did(Ben, 39);
            Named(Dies(past, 40, Of(HurtCause.NoAir, 1)), HurtCause.Stinger, Ana, "Ana's hole, and Ben throws Sam just before the end");
        }

        static void NamedByPart()
        {
            var past = Sams(); var parts = new PartsPast();
            parts.Has(7, Ana, 10);
            past.Hit(new Past.Knock { Speed = 15, With = 7, By = parts.HadBy(7, 19.9) }, 19.9);
            Named(Dies(past, 19.95, Of(HurtCause.Impact, 30)), HurtCause.Impact, Ana, "thrown at Sam 9.9 s ago");
            past.Hit(new Past.Knock { Speed = 15, With = 7, By = parts.HadBy(7, 20.1) }, 20.1);
            Named(Dies(past, 20.15, Of(HurtCause.Impact, 30)), HurtCause.Impact, Hurt.Nobody, "10.1 s ago");
            parts.Has(8, Ben, 30);
            past.Squeezed(new Past.Knock { With = 8, By = parts.HadBy(8, 31) }, 31);
            Named(Dies(past, 31, Of(HurtCause.Crushed, 100)), HurtCause.Crushed, Ben, "crushed by what Ben pulled");
            past.Did(Ana, 40); past.Hit(new Past.Knock { Speed = 15, With = 8, By = parts.HadBy(8, 41) }, 41);
            Named(Dies(past, 41, Of(HurtCause.Impact, 30)), HurtCause.Impact, Ana, "nobody had the part, but Ana threw Sam");
            past.Did(Ana, 50); parts.Has(8, Ben, 50); past.Hit(new Past.Knock { Speed = 15, With = 8, By = parts.HadBy(8, 51) }, 51);
            Named(Dies(past, 51, Of(HurtCause.Impact, 30)), HurtCause.Impact, Ben, "what killed comes before who threw Sam");
        }

        static void NamedByBlast()
        {
            var past = Sams();
            past.Blast(HurtCause.Explosion, Ana, true, 10);
            Named(Dies(past, 10, Of(HurtCause.Explosion, 60)), HurtCause.Explosion, Ana, "the blast itself");
            past.Blast(HurtCause.Reactor, Ana, true, 10);
            Named(Dies(past, 10, Of(HurtCause.Explosion, 100)), HurtCause.Reactor, Ana, "the game has one kind for both");
            past.Blast(HurtCause.Explosion, Ana, true, 10);
            var death = Dies(past, 19.9, Of(HurtCause.Impact, 30));
            Named(death, HurtCause.Explosion, Ana, "thrown against a wall, 9.9 s later");
            Check(death.Last == HurtCause.Impact, "by way of the wall");
            past.Blast(HurtCause.Explosion, Ana, true, 10);
            Named(Dies(past, 20.1, Of(HurtCause.Impact, 30)), HurtCause.Impact, Hurt.Nobody, "10.1 s later");
            past.Blast(HurtCause.Explosion, Ana, false, 10);
            Named(Dies(past, 12, Of(HurtCause.Impact, 30)), HurtCause.Impact, Hurt.Nobody, "one that didn't reach Sam");
            past.Blast(HurtCause.Explosion, Ana, true, 10);
            Named(Dies(past, 12, Of(HurtCause.Fire, 8)), HurtCause.Fire, Hurt.Nobody, "fire isn't a chain with it");
            past.Did(Ben, 9); past.Blast(HurtCause.Explosion, Hurt.Nobody, true, 10);
            past.Hit(new Past.Knock { Speed = 15, With = 7, By = Ana }, 12);
            Named(Dies(past, 12, Of(HurtCause.Impact, 30)), HurtCause.Explosion, Ben, "nobody's blast: whoever threw Sam, and not whose part was in the way");
        }

        static void NamedByAir()
        {
            foreach (var late in new[] { 2.9, 3.1 })
            {
                var past = Sams();
                for (var i = 0; i < 50; i++) past.Pulls(i == 0 ? Ana : Ben, 10 + i * 0.02);   // the name of the first counts: it is one pull
                var end = 10 + 49 * 0.02;
                Named(Dies(past, end + late, Of(HurtCause.Impact, 30)), late < 3 ? HurtCause.Decompression : HurtCause.Impact, late < 3 ? Ana : Hurt.Nobody, late + " s after the air pulled");
            }
            var other = Sams();
            other.Blast(HurtCause.Explosion, Ben, false, 5); other.Pulls(Ana, 10);
            Named(Dies(other, 11, Of(HurtCause.Impact, 30)), HurtCause.Explosion, Ben, "a blast opened the hull");
            other.Blast(HurtCause.Explosion, Ben, false, 5); other.Pulls(Ana, 15.1);
            Named(Dies(other, 16, Of(HurtCause.Impact, 30)), HurtCause.Decompression, Ana, "one from too long ago");
            other.Pulls(Ana, 20); other.Pulls(Ben, 25);
            Named(Dies(other, 26, Of(HurtCause.Impact, 30)), HurtCause.Decompression, Ben, "a second hole");
        }

        static void NamedByCut()
        {
            var parts = new PartsPast();
            parts.Cut(7, Ana, 10);
            foreach (var cause in new[] { HurtCause.Fire, HurtCause.Cold, HurtCause.Current })
            {
                Named(Dies(Sams(), 19.9, Of(cause, 8, 0, parts.CutBy(7, 19.9), 7)), cause, Ana, cause + " from a part that Ana cut 9.9 s ago");
                Named(Dies(Sams(), 20.1, Of(cause, 8, 0, parts.CutBy(7, 20.1), 7)), cause, Hurt.Nobody, cause + ", 10.1 s ago");
            }
        }

        static void NamedByFire()
        {
            var past = Sams();
            past.Lit(Ana);
            Named(Dies(past, 60, Of(HurtCause.Fire, 8)), HurtCause.Fire, Ana, "still burning");
            past.Lit(Ana); past.Out();
            Named(Dies(past, 60, Of(HurtCause.Fire, 8)), HurtCause.Fire, Hurt.Nobody, "it went out, and Sam burns again");
            past.Lit(Ana);
            Named(Dies(past, 60, Of(HurtCause.Fire, 8, 0, Ben, 7)), HurtCause.Fire, Ben, "caught from a part that Ben cut");
        }

        static void NamedByThrow()
        {
            var past = Sams();
            past.Did(Ana, 10);
            Named(Dies(past, 19.9, Of(HurtCause.Impact, 30)), HurtCause.Impact, Ana, "9.9 s after the throw");
            past.Did(Ana, 10);
            Named(Dies(past, 20.1, Of(HurtCause.Impact, 30)), HurtCause.Impact, Hurt.Nobody, "10.1 s");
            past.Did(Ana, 10); past.Did(Ben, 11);
            Named(Dies(past, 12, Of(HurtCause.Furnace, 100)), HurtCause.Furnace, Ben, "the last one counts");
            past.Did(Ana, 10); past.Outside(false, 11); past.Outside(true, 15); past.Outside(true, 25);
            Named(Dies(past, 25.1, Of(HurtCause.Bounds, 100)), HurtCause.Bounds, Ana, "thrown out of bounds, 15 s ago");
            past.Did(Ana, 10); past.Outside(true, 15); past.Outside(false, 16); past.Outside(true, 30);
            Named(Dies(past, 40, Of(HurtCause.Bounds, 100)), HurtCause.Bounds, Hurt.Nobody, "was back, and went out alone");

            past = Sams(); Check(!past.Pushed(10), "nobody pushed Sam yet"); past.Did(Sam, 10); Check(!past.Pushed(10), "nor did Sam");
            past.Did(Ana, 10); Check(past.Pushed(19.9) && !past.Pushed(20.1), "Ana did, for 10 s");
            past.Blast(HurtCause.Explosion, Hurt.Nobody, false, 30); Check(!past.Pushed(30), "a blast that didn't reach Sam");
            past.Blast(HurtCause.Explosion, Hurt.Nobody, true, 30); Check(past.Pushed(39.9) && !past.Pushed(40.1), "one that did, for 10 s");
        }

        static void NamedByHelmet()
        {
            var past = Sams();
            past.Did(Ana, 10);
            past.Took(12, 100, 3, new[] { Of(HurtCause.Impact, 20, 2), Of(HurtCause.Impact, 0, 2) });
            Check(past.Wounds == 1, "the suit is empty");
            Named(Dies(past, 50, Of(HurtCause.NoAir, 1)), HurtCause.Helmet, Ana, "thrown against a wall, and 38 s later out of air");
            past.Took(12, 100, 4, new[] { Of(HurtCause.Impact, 20, 3) });
            Check(past.Wounds == 0, "one pip is left");
            past.Took(12, 100, 1, new[] { Of(HurtCause.Impact, 20, 1) }); past.Took(13, 100, 0, new[] { Of(HurtCause.Impact, 20, 1) });
            Check(past.Wounds == 1, "it can only break once");
        }

        static void NamedNobody()
        {
            var past = Sams();
            past.Did(Sam, 10); past.Lit(Sam); past.Blast(HurtCause.Explosion, Sam, true, 10); past.Wound(HurtCause.Stinger, Sam);
            Named(Dies(past, 11, Of(HurtCause.NoAir, 1)), HurtCause.Stinger, Hurt.Nobody, "one's own doing");
            past.Did(Ana, 10); past.Lit(Ana); past.Wound(HurtCause.Stinger, Ana); past.Pulls(Ana, 10); past.Forget(Ben);
            past.Forget(Ana);
            Named(Dies(past, 11, Of(HurtCause.NoAir, 1)), HurtCause.Stinger, Hurt.Nobody, "somebody else has Ana's number now");
        }

        static void NextLife()
        {
            var past = Sams();
            past.Did(Ana, 10); past.Wound(HurtCause.Stinger, Ana); past.Lit(Ana); past.Blast(HurtCause.Explosion, Ana, true, 10); past.Pulls(Ana, 10); past.Outside(true, 10);
            Named(Dies(past, 11, Of(HurtCause.Fire, 8)), HurtCause.Fire, Ana, "the first one");
            foreach (var cause in new[] { HurtCause.Fire, HurtCause.Impact, HurtCause.NoAir, HurtCause.Bounds }) Named(Dies(past, 12, Of(cause, 8)), cause, Hurt.Nobody, "the next one: " + cause);
            var told = Take(past, 20, Of(HurtCause.Fire, 8))[0];
            past.Died(20.1);
            Check(!told.Deadly, "what was told before stays as it was");
        }

        static void PartsTests()
        {
            var parts = new PartsPast();
            Check(parts.HadBy(7, 10) == Hurt.Nobody && parts.CutBy(7, 10) == Hurt.Nobody, "nobody yet");
            parts.Has(7, Ana, 10); parts.Cut(7, Ben, 12);
            Check(parts.HadBy(7, 20) == Ana && parts.HadBy(7, 20.1) == Hurt.Nobody, "had: 10 s");
            Check(parts.CutBy(7, 22) == Ben && parts.CutBy(7, 22.1) == Hurt.Nobody, "cut: 10 s");
            parts.Has(7, Hurt.Nobody, 13); Check(parts.HadBy(7, 14) == Ana, "letting go isn't having");
            parts.Forget(Ana); Check(parts.HadBy(7, 14) == Hurt.Nobody && parts.CutBy(7, 14) == Ben, "only the one who left");
            for (ulong i = 1; i < 5000; i++) parts.Has(i, Ana, i);   // one a second, for longer than anybody asks for
            Check(parts.HadBy(4999, 5000) == Ana && parts.HadBy(4980, 5000) == Hurt.Nobody, "a long shift");
        }

        static void Listeners()
        {
            ShipCoop.Hurts.TestClear();
            var heard = new List<string>(); var blew = 0;
            ShipCoop.Hurts.Blew = (fuse, e) => { if (fuse.Blow()) blew++; };
            try
            {
                Fuse.Visit = 1;
                ShipCoop.Hurts.Listen(FeatureId.Harm, h => heard.Add("a"));
                ShipCoop.Hurts.Listen(FeatureId.Grappling, h => { heard.Add("b"); throw new InvalidOperationException("broken"); });
                ShipCoop.Hurts.Listen(FeatureId.Pay, h => heard.Add("c"));
                ShipCoop.Hurts.Tell(new Hurt()); ShipCoop.Hurts.Tell(new Hurt());
                Check(string.Join("", heard) == "abcac", "the one that broke is left out: " + string.Join("", heard));
                Check(blew == 1, "said once");
                Fuse.Visit = 2; heard.Clear();
                ShipCoop.Hurts.Tell(new Hurt());
                Check(string.Join("", heard) == "abc", "in the next ship it tries again: " + string.Join("", heard));
            }
            finally { Fuse.Visit = 0; ShipCoop.Hurts.TestClear(); ShipCoop.Hurts.Blew = (fuse, e) => fuse.Blow(); }
        }
    }
}
