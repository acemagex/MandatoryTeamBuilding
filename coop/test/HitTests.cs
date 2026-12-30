// Tests who may hit whom, and what the PCs tell each other about it, without the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("hits")]
        static void HitTests()
        {
            Test("a beam through a player: the line that is claimed goes into them", BeamClaimed);
            Test("each message there and back", WoundsThereAndBack);
            Test("nonsense is refused", WoundNonsense);
            Test("what each tool can do", ToolsFit);
            Test("each reason for the host to say no", RefusesOnly);
            Test("two who shoot each other both die", BothDie);
            Test("late and doubled messages change nothing", ClaimsAgain);
            Test("an old death that is said again changes nothing", OldDeath);
            Test("a restarted game, another host's clock and the next ship", LivesOn);
            Test("as long as nothing lasts, an arm can be hit again", NothingLasts);
            Test("two deaths of one life are one, and one bill", OneDeath);
            Test("a kit closes what was open, and nothing made later", KitCloses);
            Test("a limb is gone only once", LimbOnce);
            Test("a new limb is sold once, and whoever cut it off pays", LimbSold);
            Test("the number of a wound is given once", NumbersOnce);
            Test("a sale is said again to whoever missed it", SoldAgain);
            Test("who pays when they aren't there", LimbUnpaid);
            Test("back under another number: the host knows of no loss, and sells", LimbUnknown);
            Test("a guest who becomes the host counts on, and no limb costs nothing", LimbElsewhere);
            Test("without an answer the figure is whole again", Unanswered);
            Test("a hit counts by when it was made, however late the host reads it", ReadLate);
            Test("a deadly hit is said again until the death is heard, or that there was none", DeadlyAgain);
            Test("four hurts a second, the strongest first", HurtsThinned);
        }

        static HitClaim Shot(int victim, double when, HitDoes does = HitDoes.Hole, int number = 1, int bone = Bones.Spine3, HitTool tool = HitTool.Stinger) =>
            new HitClaim { Visit = 7, Number = (ushort)number, Victim = (byte)victim, Tool = tool, Does = does, Bone = (byte)bone, At = new Vec(0.1f, 0, 0), Way = new Vec(0, 0, 1), When = when };
        static HitJudge Crew(int many = 3, bool lasting = true) { var j = new HitJudge(lasting); for (var i = 0; i < many; i++) { j.Here(i, true); j.Lives(i, 100 * i, 0); } return j; }
        static Refusal Ask(HitJudge judge, int shooter, HitClaim claim, bool allowed = true, bool has = true) => judge.Judge(shooter, claim, allowed, has, 50, 1, claim.When, out _);

        static void BeamClaimed()
        {
            P3 hit = new P3(0.05f, 0.2f, 0), way = new P3(0, 0, 3); var start = HitRules.Before(hit, way);
            Check((start - new P3(0.05f, 0.2f, -0.5f)).Length < 1e-5f && start.Length < 1, "half a metre before the place");
            Check((HitRules.Before(new P3(0, 0.2f, -0.6f), way) - new P3(0, 0.2f, -0.6f)).Length < 1e-5f, "not so far that the claim is refused");
            var c = Shot(1, 1); c.At = new Vec(start.X, start.Y, start.Z); HitClaim.From(c.ToBytes());
        }

        static void OldDeath()
        {
            var j = Crew(); j.Died(1, 100, 10); j.Lives(1, 101, 12); Ask(j, 0, Shot(1, 18));
            Check(!j.Died(1, 100, 10) && j.LifeOf(1) == 101 && j.Old().Length == 1 && Ask(j, 0, Shot(1, 19, number: 2)) == ShipCoop.Refusal.None, "told again to somebody who has just come");
            j.Lives(1, 7, 20); Check(j.LifeOf(1) == 7 && j.Old().Length == 0 && Ask(j, 0, Shot(1, 24, number: 3)) == ShipCoop.Refusal.Safe, "back with a restarted game, which counts from another number");
            var strangers = new HitJudge(true); strangers.Here(0, true); strangers.Here(1, true); Check(Ask(strangers, 0, Shot(1, 10)) == ShipCoop.Refusal.NobodyThere, "before they have said which life it is");
        }

        static void LivesOn()
        {
            var j = Crew(); for (var i = 1; i <= 60; i++) Ask(j, 0, Shot(1, 10 + i, number: i));
            Check(Ask(j, 0, Shot(1, 80)) == ShipCoop.Refusal.Again, "number 1 was used"); j.Back(0); j.Lives(0, 7, 81); Check(Ask(j, 0, Shot(1, 90)) == ShipCoop.Refusal.None, "a restarted game counts from 1 again");
            Check(Ask(j, 2, Shot(1, 90)) == ShipCoop.Refusal.None && Ask(j, 2, Shot(1, 91)) == ShipCoop.Refusal.Again, "and nobody else does");

            var other = new HitJudge(false); foreach (var i in new[] { 0, 1 }) { other.Here(i, true); other.Lives(i, 100 * i, 7200); }
            Check(Ask(other, 0, Shot(1, 20)) == ShipCoop.Refusal.Dead, "by the clock of a host who has left"); foreach (var i in new[] { 0, 1 }) other.Lives(i, 100 * i, 10);
            Check(Ask(other, 0, Shot(1, 20, number: 2)) == ShipCoop.Refusal.None, "the same lives, by the new host's clock");

            other.Lives(1, 100, 30); Check(Ask(other, 0, Shot(1, 34, number: 3)) == ShipCoop.Refusal.Safe && Ask(other, 0, Shot(1, 36, number: 4)) == ShipCoop.Refusal.None, "safe again in the next ship");
            Check(other.Judge(0, Shot(1, 99, number: 5), true, true, 50, 1, 40, out var ahead) == ShipCoop.Refusal.None && ahead.When < 40.2, "not from the future");
            other.Lives(1, 100, 50); Check(other.Judge(0, Shot(1, 99, number: 6), true, true, 50, 1, 52, out _) == ShipCoop.Refusal.Safe, "nor past the time in which they are safe");
        }

        static void NothingLasts()
        {
            var j = Crew(lasting: false); var arm = Shot(1, 10, HitDoes.Limb, 1, Bones.LeftElbow, HitTool.Splitsaw); var again = Shot(1, 12, HitDoes.Limb, 2, Bones.LeftElbow, HitTool.Splitsaw);
            Check(Ask(j, 0, arm) == ShipCoop.Refusal.None && Ask(j, 0, again) == ShipCoop.Refusal.None && j.Old().Length == 0, "the same arm twice, and nothing to tell a joiner");
            Check(j.Judge(0, Shot(1, 14, HitDoes.Deadly, 3, Bones.Head), true, true, 50, 9, 14, out var head) == ShipCoop.Refusal.None && head.Does == HitDoes.Deadly && head.Cause == HurtCause.StingerHead && head.Number == 3 && head.Seed == 9, "a deadly one is told too");
        }

        static void WoundsThereAndBack()
        {
            var c = HitClaim.From(Shot(2, 12.5, HitDoes.Limb, 9, Bones.LeftElbow, HitTool.Splitsaw).ToBytes());
            Check(c.Visit == 7 && c.Number == 9 && c.Victim == 2 && c.Tool == HitTool.Splitsaw && c.Does == HitDoes.Limb && c.Bone == Bones.LeftElbow && c.At.X == 0.1f && c.Way.Z == 1 && c.When == 12.5, "a claim");
            var w = WoundNews.From(new WoundNews { Visit = 7, Victim = 1, Life = 55, Number = 3, By = 2, Claim = 9, Does = HitDoes.Hole, Closed = true, Cause = HurtCause.Stinger, Bone = Bones.Head, At = new Vec(0, 0.1f, 0), Way = new Vec(1, 0, 0), Wide = 50, Seed = 77, When = 3.5 }.ToBytes());
            Check(w.Visit == 7 && w.Victim == 1 && w.Life == 55 && w.Number == 3 && w.By == 2 && w.Claim == 9 && w.Does == HitDoes.Hole && w.Closed && !w.Old && w.Cause == HurtCause.Stinger && w.Bone == Bones.Head && w.At.Y == 0.1f && w.Way.X == 1 && w.Wide == 50 && w.Seed == 77 && w.When == 3.5, "a wound");
            var p = Patched.From(new Patched { Visit = 7, Life = 55, Last = 3 }.ToBytes()); Check(p.Visit == 7 && p.Life == 55 && p.Last == 3 && !p.Stops, "patched"); Check(Patched.From(new Patched { Life = 55, Last = 3, Stops = true }.ToBytes()).Stops, "only stopped");
            var q = LimbAsk.From(new LimbAsk { Visit = 7, Life = 55, Limb = 4 }.ToBytes()); Check(q.Visit == 7 && q.Life == 55 && q.Limb == 4, "a limb is asked for");
            var b = LimbBack.From(new LimbBack { Visit = 7, Life = 55, Last = 9, Price = 100000, Player = 1, Limb = 3, Payer = 2 }.ToBytes()); Check(b.Visit == 7 && b.Life == 55 && b.Last == 9 && b.Price == 100000 && b.Player == 1 && b.Limb == 3 && b.Payer == 2, "a limb is back");
            var a = Alive.From(new Alive { Visit = 7, Life = 56, Since = 9.5, Not = 12 }.ToBytes()); Check(a.Visit == 7 && a.Life == 56 && a.Since == 9.5 && a.Not == 12, "alive");
            var h = HurtNews.From(new HurtNews { Visit = 7, Cause = HurtCause.Impact, Pushed = true, At = new Vec(0, -1, 0.5f), Way = new Vec(0, 1, 0), Moving = new Vec(0, 0, 3), Speed = 14, Health = 22, Seed = 5, When = 2 }.ToBytes());
            Check(h.Visit == 7 && h.Cause == HurtCause.Impact && h.Pushed && h.At.Y == -1 && h.Way.Y == 1 && h.Moving.Z == 3 && h.Speed == 14 && h.Health == 22 && h.Seed == 5 && h.When == 2, "a hurt");
        }

        static void WoundNonsense()
        {
            void Bad(string what, Action<HitClaim> make) { var c = Shot(1, 1); make(c); Throws(() => HitClaim.From(c.ToBytes()), "claim: " + what); }
            Bad("no such player", c => c.Victim = 9); Bad("no such tool", c => c.Tool = (HitTool)3); Bad("no such thing to do", c => c.Does = (HitDoes)3); Bad("no such bone", c => c.Bone = 53);
            Bad("a line far from the bone", c => c.At = new Vec(1.2f, 0, 0)); Bad("no direction", c => c.Way = new Vec()); Bad("no number", c => c.At = new Vec(float.NaN, 0, 0)); Bad("no time", c => c.When = double.NaN);
            Bad("a limb of the trunk", c => { c.Tool = HitTool.Splitsaw; c.Does = HitDoes.Limb; });
            void Wrong(string what, Action<WoundNews> make) { var n = new WoundNews { Victim = 1, Does = HitDoes.Hole, Cause = HurtCause.Stinger, Bone = Bones.Head, Way = new Vec(1, 0, 0), Wide = 50 }; make(n); Throws(() => WoundNews.From(n.ToBytes()), "wound: " + what); }
            Wrong("no such player", n => n.Victim = 4); Wrong("by nobody we know", n => n.By = 7); Wrong("no width", n => n.Wide = 0); Wrong("as wide as the body", n => n.Wide = 250); Wrong("no such thing to do", n => n.Does = (HitDoes)3); Wrong("the head as a limb", n => n.Does = HitDoes.Limb); Wrong("no such cause", n => n.Cause = (HurtCause)21);
            void Off(string what, Action<HurtNews> make) { var n = new HurtNews { Cause = HurtCause.Impact, Way = new Vec(0, 1, 0), Speed = 9, Health = 5 }; make(n); Throws(() => HurtNews.From(n.ToBytes()), "hurt: " + what); }
            Off("without measure", n => n.Health = float.PositiveInfinity); Off("no speed", n => n.Speed = float.NaN); Off("not on them", n => n.At = new Vec(0, 4, 0)); Off("a long way", n => n.Way = new Vec(0, 2, 0)); Off("no such cause", n => n.Cause = (HurtCause)21);
            Off("faster than anybody", n => n.Moving = new Vec(0, 0, 300)); Off("a place that is no number", n => n.At = new Vec(float.NaN, 0, 0)); Off("never", n => n.When = double.NaN);
            foreach (var limb in new byte[] { 0, 5, 6, 255 }) Throws(() => LimbAsk.From(new LimbAsk { Limb = limb }.ToBytes()), "no limb: " + limb);
            void Never(string what, Action<LimbBack> make) { var n = new LimbBack { Player = 1, Limb = 4, Payer = 2, Last = 1, Price = 5 }; make(n); Throws(() => LimbBack.From(n.ToBytes()), "limb: " + what); }
            Never("the head", n => n.Limb = 5); Never("no such player", n => n.Player = 4); Never("nobody pays", n => n.Payer = Killed.Nobody); Never("money for the payer", n => n.Price = -1); Never("more than the host can choose", n => n.Price = 2000000); Never("wounds below 0", n => n.Last = -1);
            Throws(() => Alive.From(new Alive { Since = double.NaN }.ToBytes()), "alive since never"); Throws(() => Alive.From(new Alive { Not = -1 }.ToBytes()), "a hit below 0");
        }

        static void ToolsFit()
        {
            Check(HitRules.Fits(HitTool.Stinger, HitDoes.Hole, Bones.LeftHand) && HitRules.Fits(HitTool.Stinger, HitDoes.Deadly, Bones.Head) && !HitRules.Fits(HitTool.Stinger, HitDoes.Deadly, Bones.Spine1) && !HitRules.Fits(HitTool.Stinger, HitDoes.Limb, Bones.LeftElbow), "the stinger makes holes, and kills through the head");
            Check(HitRules.Fits(HitTool.Splitsaw, HitDoes.Deadly, Bones.Spine1) && HitRules.Fits(HitTool.Splitsaw, HitDoes.Limb, Bones.RightKnee) && !HitRules.Fits(HitTool.Splitsaw, HitDoes.Hole, Bones.Head) && !HitRules.Fits(HitTool.Splitsaw, HitDoes.Limb, Bones.Head), "the splitsaw cuts");
            Check(HitRules.Fits(HitTool.Blast, HitDoes.Limb, Bones.LeftFoot) && !HitRules.Fits(HitTool.Blast, HitDoes.Deadly, Bones.Head), "a blast tears off limbs, and kills by the game's own damage");
        }

        static void RefusesOnly()
        {
            Check(Ask(Crew(), 0, Shot(1, 10)) == ShipCoop.Refusal.None, "an ordinary one");
            Check(Ask(Crew(), 0, Shot(1, 10), allowed: false) == ShipCoop.Refusal.RuleOff, "the rule is off");
            Check(Ask(Crew(), 0, Shot(1, 10), has: false) == ShipCoop.Refusal.NoTool, "a tool they don't have");
            Check(Ask(Crew(), 0, Shot(0, 10)) == ShipCoop.Refusal.NoTool, "oneself");
            Check(Ask(Crew(), 0, Shot(3, 10)) == ShipCoop.Refusal.NobodyThere, "nobody");
            Check(Ask(Crew(), 0, Shot(1, 4.9)) == ShipCoop.Refusal.Safe && Ask(Crew(), 0, Shot(1, 5)) == ShipCoop.Refusal.None, "back for less than 5 s");
            var j = Crew(); j.Here(1, false); Check(Ask(j, 0, Shot(1, 10)) == ShipCoop.Refusal.NobodyThere, "in the Hab");
            j = Crew(); j.Died(1, 100, 9); Check(Ask(j, 0, Shot(1, 10)) == ShipCoop.Refusal.Dead, "dead");
            j.Lives(1, 101, 12); Check(Ask(j, 0, Shot(1, 11, number: 2)) == ShipCoop.Refusal.Dead && Ask(j, 0, Shot(1, 17.1, number: 3)) == ShipCoop.Refusal.None, "a shot at the life before");
            j = Crew(); j.Died(0, 0, 9); Check(Ask(j, 0, Shot(1, 9.1)) == ShipCoop.Refusal.ShooterDead && Ask(j, 0, Shot(1, 8.9, number: 2)) == ShipCoop.Refusal.None, "after and before their own death");
            j = Crew(); var yes = 0; for (var i = 0; i < 50; i++) if (j.Judge(0, Shot(1, 10, number: i), true, true, 50, 1, 10 + i * 0.01, out _) == ShipCoop.Refusal.None) yes++; Check(yes == HitRules.Often, "a flood: " + yes);
            var limb = Shot(1, 2, HitDoes.Limb, 1, Bones.LeftElbow, HitTool.Blast);
            Check(Ask(Crew(), 1, limb, allowed: false, has: false) == ShipCoop.Refusal.None && Ask(Crew(), 0, limb) == ShipCoop.Refusal.NoTool, "a limb lost to a blast: no rule and no tool, but only about oneself");
        }

        // The host's PC hangs for ten seconds, and then reads all of it at once, the positions first.
        static void ReadLate()
        {
            var seen = new CutterSeen(); Check(!seen.Had(1, 10), "never seen with a cutter");
            for (var i = 0; i < 250; i++) { var at = 10 + i * 0.04; seen.Shows(1, at > 12 && at < 14 ? Tool.Cutter : Tool.Grapple, at); }
            Check(seen.Had(1, 12.5) && seen.Had(1, 15.5) && !seen.Had(1, 16.5), "drawn and put away while it hung"); Check(!seen.Had(2, 12.5), "it was somebody else's");
            seen.Gone(1); Check(!seen.Had(1, 13), "their number is another player's now");
            seen.Shows(1, Tool.Cutter, 7200); seen.Shows(1, Tool.Grapple, 30); Check(!seen.Had(1, 31), "by the clock of a host who has left");
            seen.Shows(1, Tool.Cutter, 7200); seen.Shows(1, Tool.Cutter, 32); Check(seen.Had(1, 33) && !seen.Had(1, 35), "and by the new one's");

            var j = Crew(); var yes = 0; for (var i = 0; i < 20; i++) if (j.Judge(0, Shot(1, 10 + i * 0.5, number: i), true, true, 50, 1, 20, out _) == ShipCoop.Refusal.None) yes++; Check(yes == 20, "two a second for ten seconds are no flood: " + yes);
            j = Crew(); for (var i = 0; i < 50; i++) Ask(j, 0, Shot(1, 7200, number: i)); Check(Ask(j, 0, Shot(1, 20, number: 50)) == ShipCoop.Refusal.None, "a flood by the clock of a host who has left is over");
        }

        static void BothDie()
        {
            var j = Crew(2); var one = Shot(1, 10, HitDoes.Deadly, 1, Bones.Head); var other = Shot(0, 9.98, HitDoes.Deadly, 1, Bones.Head);
            Check(Ask(j, 0, one) == ShipCoop.Refusal.None && j.Died(1, 100, 10), "the first");
            Check(Ask(j, 1, other) == ShipCoop.Refusal.None && j.Died(0, 0, 9.98), "the other had shot before that");
        }

        static void ClaimsAgain()
        {
            var j = Crew(); var c = Shot(1, 10);
            Check(j.Judge(0, c, true, true, 50, 1, 10, out var first) == ShipCoop.Refusal.None && first.Number == 1 && first.Life == 100 && first.By == 0 && first.Claim == 1, "the first time");
            Check(j.Judge(0, c, true, true, 50, 1, 10, out var second) == ShipCoop.Refusal.Again && second == null && j.Old().Length == 1, "again");
            Check(Ask(j, 2, Shot(1, 10)) == ShipCoop.Refusal.None && j.Old().Length == 2, "the same number by somebody else");
            Check(j.Judge(0, Shot(1, 10, number: 2), true, true, 50, 1, 14, out _) == ShipCoop.Refusal.None, "4 s late");
            j.Lives(1, 100, 13); Check(j.Old().Length == 3, "still the same life");
            j.Died(1, 100, 15); j.Lives(1, 100, 13); Check(Ask(j, 0, Shot(1, 16, number: 3)) == ShipCoop.Refusal.Dead, "a late word of a life that is over");
            Check(j.Old().Length == 0, "the dead have no wounds for a joiner");
        }

        static void OneDeath()
        {
            var j = Crew();
            Check(j.Died(1, 100, 10) && !j.Died(1, 100, 10.1), "the second one isn't new");
            var bill = BillIn(1);
            bill.Hear(1, 100, 1, true, 10); bill.Hear(1, 100, 1, false, 10.1);   // the host said: cut by this player. Then their own PC: the furnace
            Check(bill.Owed == 0, "what the victim's PC says corrects the bill");
        }

        static void KitCloses()
        {
            var j = Crew(); Ask(j, 0, Shot(1, 10)); Ask(j, 0, Shot(1, 11, number: 2)); Ask(j, 0, Shot(1, 12, number: 3));
            Check(j.Patched(1, new Patched { Life = 100, Last = 2 }), "two of three");
            Check(string.Join(" ", j.Old().Select(w => w.Closed + "")) == "True True False" && j.Old().All(w => w.Old), "the third came while the kit was taken");
            Check(!j.Patched(1, new Patched { Life = 99, Last = 9 }) && !j.Patched(1, new Patched { Life = 100, Last = 2 }), "of an earlier life, or again");
            Check(!j.Patched(1, new Patched { Life = 100, Last = 3, Stops = true }) && !j.Old().Last().Closed, "a med kit closes nothing");
        }

        // The PC of whoever is hit hangs, and is lost and back before it has heard of the hit. The host has decided, so it says it again.
        static void DeadlyAgain()
        {
            var j = Crew(); Ask(j, 0, Shot(1, 10)); Ask(j, 0, Shot(1, 11, HitDoes.Deadly, 2, Bones.Head)); var old = j.Old();
            Check(old.Length == 2 && old[1].Does == HitDoes.Deadly && old[1].Number == 2 && old[1].Life == 100 && old[1].Old, "both are said again: " + old.Length);
            j.Lives(1, 100, 0, 1); Check(j.Old().Length == 2, "an answer to another hit"); j.Lives(1, 100, 0, 2); Check(j.Old().Length == 1, "it didn't kill them");
            Ask(j, 0, Shot(1, 12, HitDoes.Deadly, 3, Bones.Head)); j.Died(1, 100, 13); Check(j.Old().Length == 0, "dead: the death says enough"); j.Lives(1, 101, 20); Check(j.Old().Length == 0, "and nothing of it in the next life");
            Ask(j, 0, Shot(1, 40, HitDoes.Deadly, 4, Bones.Head)); Check(j.Old().Length == 1, "hit in this one"); j.Whole(); Check(j.Old().Length == 0, "in the next ship");
        }

        static void LimbOnce()
        {
            var j = Crew();
            Check(Ask(j, 0, Shot(1, 10, HitDoes.Limb, 1, Bones.LeftHand, HitTool.Splitsaw)) == ShipCoop.Refusal.None, "the left hand");
            Check(Ask(j, 0, Shot(1, 10, HitDoes.Hole, 3, Bones.LeftHand)) == ShipCoop.Refusal.LimbGone && Ask(j, 0, Shot(1, 10, HitDoes.Hole, 4, Bones.RightHand)) == ShipCoop.Refusal.None, "a hole in it, and in the other");
            j.Died(1, 100, 11); j.Lives(1, 101, 12); Check(Ask(j, 0, Shot(1, 20, HitDoes.Limb, 5, Bones.LeftHand, HitTool.Splitsaw)) == ShipCoop.Refusal.None, "back with a new spare");
        }

        static HitClaim Off(int victim, double when, int bone, int number = 1, HitTool tool = HitTool.Splitsaw) => Shot(victim, when, HitDoes.Limb, number, bone, tool);
        static Refusal Sold(HitJudge judge, int player, int limb, out LimbBack back, int life = 100) => judge.Sells(player, new LimbAsk { Visit = 7, Life = life, Limb = (byte)limb }, 100000, out back);

        static void LimbSold()
        {
            int tool = OpenWounds.ToolArm, other = OpenWounds.OtherArm;
            var j = Crew(); LimbBack back;
            Ask(j, 0, Shot(1, 9, bone: Bones.RightShoulder)); Ask(j, 0, Shot(1, 9.5, number: 2)); Ask(j, 0, Off(1, 10, Bones.RightElbow, 3)); Ask(j, 2, Off(1, 11, Bones.LeftElbow)); Check(j.Old().Length == 4, "a hole in the arm, one in the chest, and both arms off");
            Check(Sold(j, 1, tool, out back, 99) == ShipCoop.Refusal.Dead && back == null && j.Old().Length == 4, "in another life");
            Check(Sold(j, 1, tool, out back) == ShipCoop.Refusal.None && back.Player == 1 && back.Life == 100 && back.Limb == tool && back.Last == 4 && back.Price == 100000 && back.Payer == 0 && back.Visit == 7, "the tool arm, and player 0 pays");
            Check(string.Join(" ", j.Old().Select(w => w.Number + "")) == "2 4", "its hole went with it, and the others stay: " + string.Join(" ", j.Old().Select(w => w.Number + "")));
            Check(Sold(j, 1, tool, out _) == ShipCoop.Refusal.LimbThere, "the second press"); Check(Sold(j, 1, other, out back) == ShipCoop.Refusal.None && back.Payer == 2, "and player 2 pays for theirs");
            Check(Ask(j, 2, Off(1, 12, Bones.RightElbow, 2)) == ShipCoop.Refusal.None && Sold(j, 1, tool, out back) == ShipCoop.Refusal.None && back.Payer == 2 && back.Last == 5, "the new one comes off too, by somebody else");
            Ask(j, 0, Off(1, 13, Bones.RightElbow, 4)); Ask(j, 0, Shot(1, 14, HitDoes.Deadly, 5, Bones.Head)); Check(Sold(j, 1, tool, out _) == ShipCoop.Refusal.Dead, "the host has counted a deadly hit"); j.Died(1, 100, 14); Check(Sold(j, 1, tool, out _) == ShipCoop.Refusal.Dead, "dead");
            j.Lives(1, 101, 20); Check(Sold(j, 1, tool, out back, 101) == ShipCoop.Refusal.None && back.Payer == 1, "a new clone's: nobody pays for what came off the one before"); Check(Sold(j, 3, tool, out _) == ShipCoop.Refusal.NobodyThere, "nobody");
        }

        // A limb that came off is called after its wound for as long as it lies there: past a new limb, a new life and the next ship.
        static void NumbersOnce()
        {
            var j = Crew(); var claims = 0; var names = new List<int>();
            void Loses(int player, double when) { var why = j.Judge(0, Off(player, when, Bones.RightElbow, ++claims), true, true, 50, 1, when, out var news); Check(why == ShipCoop.Refusal.None, "an arm of player " + player + " at " + when + " s: " + why); names.Add(BodyCut.Loose(news.Number)); }
            Loses(1, 10); Loses(2, 11); Check(Sold(j, 1, OpenWounds.ToolArm, out _) == ShipCoop.Refusal.None, "a new arm"); Loses(1, 12);
            j.Died(1, 100, 13); j.Lives(1, 101, 14); Loses(1, 24); j.Whole(); Loses(1, 25);
            j.Clear(); for (var i = 0; i < 3; i++) { j.Here(i, true); j.Lives(i, 200 + i, 30); } Loses(1, 40);
            Check(names.Count == 6 && names.Distinct().Count() == 6 && names.All(n => n < 0), "names of the six arms: " + string.Join(" ", names));
        }

        // Whoever's connection was gone in that moment hears of it later, and nobody pays twice.
        static void SoldAgain()
        {
            int tool = OpenWounds.ToolArm, other = OpenWounds.OtherArm; string Said(HitJudge of) => string.Join(" ", of.Sales().Select(b => b.Player + ":" + b.Limb + " up to " + b.Last));
            var j = Crew(); Ask(j, 0, Off(1, 10, Bones.RightElbow)); Ask(j, 2, Off(1, 11, Bones.LeftElbow)); Check(j.Sales().Length == 0, "nothing is sold yet"); Sold(j, 1, tool, out _);
            Check(Said(j) == "1:" + tool + " up to 2" && j.Sales()[0].Price == 0 && j.Sales()[0].Payer == 1 && j.Sales()[0].Life == 100 && j.Sales()[0].Visit == 7, "it is said again as it was, but nobody pays: " + Said(j));
            Check(Sold(j, 1, tool, out var back) == ShipCoop.Refusal.LimbThere && back != null && back.Price == 0 && back.Limb == tool && back.Last == 2, "the buyer asks once more, as they never heard of it");
            Ask(j, 0, Off(1, 12, Bones.RightElbow, 2)); Check(j.Sales().Length == 0, "that arm is off again: nobody gets it back by the old sale"); Check(Sold(j, 1, tool, out back) == ShipCoop.Refusal.None && back.Price == 100000 && back.Last == 3 && Said(j) == "1:" + tool + " up to 3", "a new one costs again");
            Sold(j, 1, other, out _); Check(j.Sales().Length == 2, "both arms: " + Said(j)); j.Died(1, 100, 13); Check(j.Sales().Length == 0, "nothing for the dead"); j.Lives(1, 101, 20); Check(j.Sales().Length == 0 && Sold(j, 1, tool, out back, 101) == ShipCoop.Refusal.None && back.Price == 100000, "nor in the next life");
            j = Crew(); Ask(j, 0, Off(1, 10, Bones.RightElbow)); Sold(j, 1, tool, out _); j.Whole(); Check(j.Sales().Length == 0, "nor in the next ship");
            // Whoever comes back knew that player without the arm. Said twice, it changes nothing more.
            j = Crew(); Ask(j, 0, Off(1, 10, Bones.RightElbow)); Ask(j, 2, Off(1, 11, Bones.LeftElbow)); var book = new WoundBook(); foreach (var known in j.Old()) book.Add(known); Sold(j, 1, tool, out _); back = j.Sales().Single();
            Check(string.Join(" ", book.NewLimb(back)) == "1" && book.NewLimb(back).Length == 0, "the arm is there again, once"); foreach (var old in j.Old()) Check(!book.Add(old), "the other wound is known");
        }

        static void LimbUnpaid()
        {
            var arm = OpenWounds.ToolArm; HitJudge Lost() { var made = Crew(); Ask(made, 0, Off(1, 10, Bones.RightElbow)); return made; }
            var j = Lost(); j.Here(0, false); Check(Sold(j, 1, arm, out var back) == ShipCoop.Refusal.None && back.Payer == 1, "in the Hab, or gone");
            j = Lost(); j.Here(0, false); j.Here(0, true); Check(Sold(j, 1, arm, out back) == ShipCoop.Refusal.None && back.Payer == 0, "back in the ship");
            j = Lost(); j.Died(0, 0, 11); Check(Sold(j, 1, arm, out back) == ShipCoop.Refusal.None && back.Payer == 0, "being dead is no way out");
            j = Lost(); j.Gone(0); j.Here(0, true); j.Lives(0, 5, 12); Check(Sold(j, 1, arm, out back) == ShipCoop.Refusal.None && back.Payer == 1, "somebody else has their number");
            j = Crew(); Ask(j, 1, Off(1, 10, Bones.RightElbow, 1, HitTool.Blast)); Check(Sold(j, 1, arm, out back) == ShipCoop.Refusal.None && back.Payer == 1, "a blast took it");
            j = Lost(); j.Here(1, false); Check(Sold(j, 1, arm, out _) == ShipCoop.Refusal.NobodyThere, "not in the ship"); j.Whole(); j.Here(1, true); Check(Sold(j, 1, arm, out back) == ShipCoop.Refusal.None && back.Payer == 1, "in the next ship nobody pays for what came off in this one");
            j = Crew(lasting: false); Ask(j, 0, Off(1, 10, Bones.RightElbow)); Check(Sold(j, 1, arm, out _) == ShipCoop.Refusal.LimbThere, "nothing comes off where nothing lasts");
        }

        // Player 1 has left, and player 2, who misses an arm, comes back as 1. The kiosk on their own PC knows what is missing.
        static void LimbUnknown()
        {
            int tool = OpenWounds.ToolArm; var j = Crew(); var mine = new OpenWounds(); Ask(j, 0, Off(2, 10, Bones.RightElbow)); mine.Add(1, tool, 10, tool);
            j.Here(2, false); j.Back(1); j.Gone(1); j.Here(1, true); Check(Sold(j, 1, tool, out var back, 200) == ShipCoop.Refusal.NobodyThere, "before they have said that they live"); j.Lives(1, 200, 0);
            Check(Sold(j, 1, tool, out back, 200) == ShipCoop.Refusal.None && back.Player == 1 && back.Payer == 1 && back.Price == 100000, "they get it, and pay themselves"); Check(mine.NewLimb(tool, back.Last) && NewLimbs.Pays(back, 1, true), "and it is there");
            Check(Sold(j, 1, tool, out back, 200) == ShipCoop.Refusal.LimbThere && back.Price == 0 && j.Sales().Length == 1, "the second press costs nothing");
            Ask(j, 0, Off(1, 20, Bones.RightElbow, 2)); Check(Sold(j, 1, tool, out back, 200) == ShipCoop.Refusal.None && back.Payer == 0, "that one comes off too, and now it is known by whom");
        }

        // Player 0 has hosted and is gone. Player 1, who misses an arm, hosts now, as player 0.
        static void LimbElsewhere()
        {
            int tool = OpenWounds.ToolArm, other = OpenWounds.OtherArm; var j = Crew(); Ask(j, 0, Shot(2, 10)); Ask(j, 2, Shot(1, 11)); Ask(j, 0, Off(1, 12, Bones.RightElbow, 2));
            OpenWounds Armless() { var made = new OpenWounds(); foreach (var w in j.Old().Where(w => w.Victim == 1)) made.Add(w.Number, w.Does == HitDoes.Limb ? Bones.Limb(w.Bone) : 0, 12, Bones.Limb(w.Bone)); return made; }
            HitJudge Hosts() { var made = new HitJudge(true); made.Here(0, true); Check(!made.Knows(0, 100), "it knows of nobody"); made.Lives(0, 100, 0); Check(made.Knows(0, 100) && !made.Knows(0, 99), "now it does"); return made; }
            var next = Hosts(); foreach (var w in j.Old()) next.Heard(w.Number); next.Heard(1); var mine = Armless();
            Check(Sold(next, 0, tool, out var back) == ShipCoop.Refusal.None && back.Last == 3 && back.Payer == 0 && mine.NewLimb(tool, back.Last), "sold up to the last wound that it has heard of: " + back.Last);
            next.Here(1, true); next.Lives(1, 200, 0); next.Judge(1, Off(0, 20, Bones.LeftElbow), true, true, 50, 1, 20, out var news); Check(news.Number == 4 && mine.Add(news.Number, other, 20, other) && mine.Lost(other), "and the next wound isn't taken for an old one");

            // One whose connection was gone when the arm came off hasn't heard of it.
            next = Hosts(); mine = Armless(); Sold(next, 0, tool, out back); var got = mine.NewLimb(tool, back.Last); Check(!got && mine.Lost(tool) && !NewLimbs.Pays(back, 0, got), "no limb, and no bill");
            back = new LimbBack { Player = 1, Payer = 0, Price = 100000 }; Check(NewLimbs.Pays(back, 0, false) && !NewLimbs.Pays(back, 1, true) && !NewLimbs.Pays(back, 2, false), "somebody else's is paid by whoever cut it off, and by nobody else"); back.Price = 0; Check(!NewLimbs.Pays(back, 0, false), "said again");
        }

        static void Unanswered()
        {
            var shown = new HitsShown(); var a = shown.Claim(1); var b = shown.Claim(2);
            Check(a != b && shown.Answered(a) && !shown.Answered(a), "answered once");
            Check(shown.Undo(3.9).Length == 0 && shown.Undo(4.1).Single() == b && shown.Undo(9).Length == 0, "the other one after 2 s, once");
        }

        static void HurtsThinned()
        {
            var o = new HurtsOut(); var sent = new List<float>();
            for (var i = 0; i < 100; i++) { o.Add(new HurtNews { Health = i % 25 }); var next = o.Next(i * 0.01); if (next != null) sent.Add(next.Health); }
            Check(sent.Count == 4 && sent[0] == 0 && sent.Skip(1).All(s => s == 24), "in a second: " + string.Join(" ", sent));
            // In Free Play nothing costs health: then the fastest one counts.
            var on = new Vec(0, 0, 0.3f); HurtNews Hull(float speed, float health = 0) => new HurtNews { Speed = speed, Health = health, At = on }; HurtNews Push(float speed) => new HurtNews { Speed = speed };
            o = new HurtsOut(); foreach (var speed in new[] { 4f, 12, 7 }) o.Add(Hull(speed)); Check(o.Next(0).Speed == 12, "the fastest of three"); o.Add(Hull(15)); o.Add(Hull(9, 1)); Check(o.Next(1).Health == 1, "health goes first");
            // Pushed at 10 m/s, and into the hull 0.1 s later, a little slower: the body has to bend for it at once.
            Check(Push(3).Pushes && !Hull(3).Pushes && !new HurtNews { Health = 5 }.Pushes, "what a push is");
            o = new HurtsOut(); o.Add(Push(10)); Check(o.Next(0).Pushes, "the push goes at once"); o.Add(Hull(9)); var hull = o.Next(0.1); Check(hull != null && hull.Speed == 9, "the hull after a push waits"); o.Add(Hull(9)); Check(o.Next(0.2) == null, "the hull again doesn't wait"); Check(o.Next(0.36) != null, "and never comes");
            o = new HurtsOut(); o.Add(Push(12)); o.Add(Hull(9)); var first = o.Next(0); var second = o.Next(0.01); Check(first.Pushes && second != null && second.Speed == 9, "both at once: the push drops the hull"); Check(o.Next(1) == null, "something is left");
            o = new HurtsOut(); o.Add(Push(4)); o.Add(Hull(9)); Check(!o.Next(0).Pushes && o.Next(1) == null, "a push that is weaker than the hull comes after it");
            // A hard one after a soft touch, and not every one that is a little harder.
            o = new HurtsOut(); o.Add(Hull(3)); o.Next(0); o.Add(Hull(5)); Check(o.Next(0.1) == null, "a little harder doesn't wait"); o.Add(Hull(10)); Check(o.Next(0.1)?.Speed == 10, "much harder waits"); sent.Clear(); o = new HurtsOut();
            for (var i = 0; i < 100; i++) { o.Add(Hull(3 + i * 0.4f)); var next = o.Next(i * 0.01); if (next != null) sent.Add(next.Speed); } Check(sent.Count <= 7, "faster and faster: " + sent.Count + " in a second");
            // What it cost, when that is known a moment later. And nothing for the next ship.
            o = new HurtsOut(); o.Add(Hull(12)); o.Costs(8); var cost = o.Next(0); Check(cost.Speed == 12 && cost.Health == 8, "what it cost isn't with it"); o.Costs(8); Check(o.Next(1) == null, "a cost alone goes out"); o.Add(Hull(12)); o.Add(Push(12)); o.Clear(); Check(o.Next(2) == null, "it is still there after Clear");
        }
    }
}
