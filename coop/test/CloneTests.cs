// Tests who pays for which clone, without the game: four PCs that say to each other what the mod says.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("clones")]
        static void CloneTests()
        {
            Test("a death counts once: as a kill with a name, as an accident without", CloneOnce);
            Test("a second word on the same death corrects the bill", CloneCorrected);
            Test("a message that got lost or came twice changes nothing", CloneSaidAgain);
            Test("a shift that is over isn't counted in the next", CloneOfBefore);
            Test("the same shift goes on under another number", CloneRenumbered);
            Test("the bill adds up for four, with one who left", CloneBillsOfFour);
            Test("somebody else gets the number of one who left", CloneNumberGone);
            Test("whose clone is whose at the end is the same on every PC", CloneSameEnd);
            Test("a bill that is settled doesn't change any more", CloneSettled);
            Test("somebody is back only in the host's next shift", CloneMissedEnd);
            Test("a broken guest can't put any number of clones on a bill", CloneFlood);
            Test("the message there and back, and broken ones refused", KilledMessage);
            Test("only the shift that somebody is in goes on when they host", ShiftGoesOn);
            Test("every cause of death has a text that fits", DeathLines);
            Test("what the report says, and what it leaves to the game", DeathReasons);
            Test("every line for the report of a death fits its page, and none is there twice", DeathReportFits);
            Test("the report picks a reason and a tip by chance, and never the same one twice in a row", DeathReportPicks);
        }

        static Clones BillIn(int shift) { var bill = new Clones(); bill.In(shift); return bill; }

        // One player's PC. Everyone hears what it says, unless they are cut off.
        sealed class Payer
        {
            public readonly int Id; public readonly Clones Bill = BillIn(1);
            public int Deaths; public bool Off;
            int mLife;
            public Payer(int id) { Id = id; mLife = 1000 * id; }
            public int Pays => Deaths - Bill.Excused + Bill.Owed;

            public string Name => "P" + Id;

            public int Dies(int by, Payer[] all, double now = 0) { Deaths++; mLife++; by = Bill.Named(by); Bill.Died(mLife, by); Say(mLife, by, all, now); return mLife; }
            public void Say(int life, int by, Payer[] all, double now = 0) { if (!Off) foreach (var other in all) if (other != this && !other.Off) other.Bill.Hear(Id, life, Bill.Shift, by == other.Id, now); }
            public void Again(Payer[] all, double now = 0) { foreach (var one in Bill.Again()) Say(one.Key, one.Value, all, now); }
            public void In(int shift, Payer[] all) { foreach (var life in Bill.In(shift)) Say(life, Hurt.Nobody, all); }
            public void Next(int shift) { Bill.Clear(); Deaths = 0; Bill.In(shift); }
            // With the host's news of the end. The last one is for those who have no host: then it is who is connected.
            public void End(ShiftNews news, Payer[] all) { foreach (var life in Bill.End(news.With(news.Mine(Id, Name)))) Say(life, Hurt.Nobody, all); }
            public void End(int[] there, Payer[] all) { foreach (var life in Bill.End(there)) Say(life, Hurt.Nobody, all); }
            public void End(Payer[] all) { foreach (var life in Bill.End(Off ? new int[0] : all.Where(o => o != this && !o.Off).Select(o => o.Id).ToArray())) Say(life, Hurt.Nobody, all); }
        }
        // What number 0, who hosts, says when the shift ends: who is in the ship then, and connected.
        static ShiftNews EndOf(Payer[] all, params int[] inMenu)
        {
            KeyValuePair<int, string>[] Those(Func<Payer, bool> who) => all.Where(who).Select(p => new KeyValuePair<int, string>(p.Id, p.Name)).ToArray();
            var ledger = new Ledger(1);
            ledger.Working(Those(p => true)); ledger.Working(Those(p => !p.Off && !inMenu.Contains(p.Id)));
            ledger.Finishing(all.Where(p => p.Id != 0 && !p.Off).Select(p => p.Id).ToArray());
            var news = ledger.News(7); news.State = ShiftState.Ended;
            return ShiftNews.From(news.ToBytes());
        }
        static Payer[] Payers(int many) { return Enumerable.Range(0, many).Select(i => new Payer(i)).ToArray(); }
        static string Pay(Payer[] all) { return string.Join(" ", all.Select(p => p.Pays)); }

        static void CloneOnce()
        {
            var all = Payers(2);
            all[0].Dies(1, all);
            Check(Pay(all) == "0 1" && all[0].Bill.Excused == 1 && all[1].Bill.Owed == 1, "killed: " + Pay(all));
            all[0].Dies(Hurt.Nobody, all);
            Check(Pay(all) == "1 1", "an accident: " + Pay(all));
            all[1].Dies(0, all); all[1].Dies(0, all);
            Check(Pay(all) == "3 1", "twice the other way round: " + Pay(all));
        }

        static void CloneCorrected()
        {
            var all = Payers(3);
            var life = all[0].Dies(1, all);
            all[0].Bill.Died(life, 2); all[0].Say(life, 2, all);
            Check(Pay(all) == "0 0 1", "it was the other one: " + Pay(all));
            all[0].Bill.Died(life, Hurt.Nobody); all[0].Say(life, Hurt.Nobody, all);
            Check(Pay(all) == "1 0 0", "it was nobody: " + Pay(all));
            life = all[1].Dies(Hurt.Nobody, all);
            all[1].Bill.Died(life, 0); all[1].Say(life, 0, all);
            Check(Pay(all) == "2 0 0", "the name came later: " + Pay(all));
        }

        static void CloneSaidAgain()
        {
            var all = Payers(2);
            var life = all[0].Dies(1, all);
            for (var i = 0; i < 20; i++) all[0].Say(life, 1, all);
            Check(Pay(all) == "0 1", "said twenty times: " + Pay(all));
            all[1].Off = true; all[0].Dies(1, all); all[0].Dies(Hurt.Nobody, all);
            Check(Pay(all) == "1 1", "the link dropped as it was sent: " + Pay(all));
            all[1].Off = false; all[0].Again(all); all[0].Again(all);
            Check(Pay(all) == "1 2", "and is back: " + Pay(all));
            all[1].Bill.Clear(); all[1].Bill.In(1); all[0].Again(all);
            Check(Pay(all) == "1 2", "their game was started again: " + Pay(all));
            // They came back without this PC knowing them again, and hear that they aren't named any more.
            foreach (var back in all[0].Bill.Forget(1)) all[0].Say(back, Hurt.Nobody, all);
            Check(Pay(all) == "3 0", "not known again: " + Pay(all));
            all[1].Bill.Hear(0, life, 1, true, 0); all[0].Again(all);
            Check(Pay(all) == "3 0", "also when they come in only after that: " + Pay(all));
        }

        static void CloneOfBefore()
        {
            var all = Payers(2);
            all[0].Dies(1, all);
            all[1].Bill.Clear(); all[1].Bill.In(2);   // already in the next shift, while the other one is still on the end screen
            all[0].Again(all);
            Check(all[1].Bill.Owed == 0, "a clone of the last shift");
            all[1].Bill.Clear();                          // in the ship, but the host's number hasn't come yet
            Check(all[1].Bill.Shift < 0, "the number of the last shift is forgotten with it");
            all[0].Again(all); all[0].Bill.Clear(); all[0].Bill.In(2); all[0].Dies(1, all);
            all[1].Bill.In(2);
            Check(all[1].Bill.Owed == 1, "of those that came before the number, only this shift's: " + all[1].Bill.Owed);
            Check(all[1].Bill.Hear(0, 7, -1, true, 0) == 1 && all[1].Bill.Owed == 2, "from a PC that knows no number: " + all[1].Bill.Owed);
        }

        static void CloneRenumbered()
        {
            var all = Payers(2);
            all[0].Dies(1, all);
            all[1].Bill.In(5000); Check(all[1].Bill.Owed == 1, "whoever goes on with the ship still pays");
            all[0].Bill.In(5000); all[0].Again(all); all[0].Dies(1, all);
            Check(Pay(all) == "0 2", "and nothing counts twice: " + Pay(all));
            foreach (var one in all) one.End(all);
            Check(Pay(all) == "0 2", "at the end: " + Pay(all));
        }

        static void CloneBillsOfFour()
        {
            // Everyone kills everyone, and some have accidents. Then number 3 leaves, before or after the others have died by them.
            foreach (var leaves in new[] { -1, 0, 3 })
            {
                var all = Payers(4);
                foreach (var victim in all) foreach (var killer in all) if (victim != killer) victim.Dies(killer.Id, all);
                all[2].Dies(Hurt.Nobody, all);
                Check(Pay(all) == "3 3 4 3", "all here: " + Pay(all));
                if (leaves >= 0) all[leaves].Off = true;
                foreach (var one in all) one.End(all);
                Check(all.Sum(p => p.Pays) == all.Sum(p => p.Deaths), leaves + " left: " + Pay(all) + " for " + all.Sum(p => p.Deaths) + " clones");
                if (leaves >= 0) Check(all[leaves].Pays == 3 && all[leaves].Bill.Excused == 0 && all[leaves].Bill.Owed == 0, "who left has a bill of their own: " + Pay(all));
            }
            // A last life: that career is gone, and whoever caused it pays all the same.
            var two = Payers(2);
            two[0].Dies(1, two);
            foreach (var one in two) one.End(two);
            Check(two[1].Pays == 1, "after a last life");
        }

        static void CloneNumberGone()
        {
            var all = Payers(3);
            all[0].Dies(1, all); all[1].Dies(0, all); all[0].Dies(2, all);
            all[1].Off = true;
            foreach (var other in new[] { all[0], all[2] }) foreach (var life in other.Bill.Forget(1)) other.Say(life, Hurt.Nobody, all);
            Check(all[0].Bill.Excused == 1 && all[0].Bill.Owed == 0 && all[2].Bill.Owed == 1, "only what was between the two: " + Pay(all));
            all[1] = new Payer(1);
            all[0].Again(all);
            Check(all[1].Pays == 0, "the new one pays for what the old one did");
        }

        static void CloneSameEnd()
        {
            foreach (var killer in new[] { 0, 1 })   // the host kills a guest, and the other way round
            {
                var victim = 1 - killer; var names = victim == 0 ? "a guest killed the host" : "the host killed a guest";
                var all = Payers(2); all[victim].Dies(killer, all);
                var news = EndOf(all); foreach (var one in all) one.End(news, all);
                Check(all[victim].Pays == 0 && all[killer].Pays == 1, names + ", both there: " + Pay(all));

                // The guest is in the main menu and still connected. Their own shift never ends.
                all = Payers(2); all[victim].Dies(killer, all);
                all[0].End(EndOf(all, 1), all);
                Check(all[0].Pays == (victim == 0 ? 1 : 0), names + ", who is in the main menu: " + Pay(all));

                // The guest's connection is away as the host's shift ends. They are back on its end screen, and theirs ends then.
                all = Payers(2); all[victim].Dies(killer, all);
                all[1].Off = true; news = EndOf(all); all[0].End(news, all);
                all[1].Off = false; all[1].End(news, all);
                Check(all[victim].Pays == 1 && all[killer].Pays == 0, names + ", back on the end screen: " + Pay(all));
            }
            // Four, of whom one is in the menu and one is cut off: each clone is paid once, by somebody who was there or by its own player.
            var four = Payers(4);
            foreach (var victim in four) foreach (var killer in four) if (victim != killer) victim.Dies(killer.Id, four);
            four[3].Off = true; var end = EndOf(four, 2); four[0].End(end, four); four[1].End(end, four);
            four[3].Off = false; four[3].End(end, four); four[2].End(end, four);
            Check(Pay(four) == "3 3 3 3" && four[0].Bill.Owed == 1 && four[1].Bill.Owed == 1 && four[2].Bill.Owed == 0 && four[3].Bill.Owed == 0, "four: " + Pay(four));
            Check(new ShiftNews().With(null).Length == 0, "somebody whom the host never saw at work");
        }

        static void CloneSettled()
        {
            foreach (var gone in new[] { 0, 1 })   // the victim leaves the end screen, or whoever killed them, and somebody else gets their number
            {
                var all = Payers(2); all[0].Dies(1, all);
                var news = EndOf(all); foreach (var one in all) one.End(news, all);
                all[gone].Off = true;
                foreach (var life in all[1 - gone].Bill.Forget(gone)) all[1 - gone].Say(life, Hurt.Nobody, all);
                Check(Pay(all) == "0 1", gone + " left after the end: " + Pay(all));
                Check(all[1 - gone].Bill.Named(gone) == Hurt.Nobody && all[1 - gone].Bill.Hear(gone, 1, 1, true, 0) == 0, "who has the number now has nothing to do with it");
            }
            // A death in the last moment, heard of or named only after the end.
            var three = Payers(3); three[2].Off = true;
            var end = EndOf(three); three[1].End(end, three); three[2].Off = false;
            three[0].Dies(1, three); three[0].End(end, three); three[0].Dies(1, three); three[0].Dies(2, three);
            Check(Pay(three) == "1 2 0", "late ones, and one by somebody who wasn't there: " + Pay(three));
        }

        static void CloneMissedEnd()
        {
            foreach (var away in new[] { 0, 1 })   // number 0 dies by number 1. One of them misses the end, and their ship isn't loaded again
                foreach (var alone in new[] { false, true })
                {
                    var all = Payers(2); all[0].Dies(1, all);
                    var there = all[1 - away];
                    all[away].Off = true; if (alone) all[away].In(5001, all);   // meanwhile they went on by themselves
                    there.End(new int[0], all); var paid = there.Pays; there.Next(2);
                    all[away].Off = false; all[away].In(2, all); foreach (var one in all) one.Again(all);
                    there.Dies(away, all);
                    foreach (var one in all) one.End(new[] { 1 - one.Id }, all);
                    paid += all.Sum(p => p.Pays);
                    Check(paid == 2 && there.Pays == 0, away + " was away" + (alone ? " and went on alone" : "") + ": 2 clones, paid " + paid);
                }
        }

        static void CloneFlood()
        {
            var bill = BillIn(1);
            for (var i = 0; i < 1000; i++) bill.Hear(2, i, 1, true, 10);
            Check(bill.Owed == 5, "at once: " + bill.Owed);
            Check(bill.Hear(3, 1, 1, true, 10) == 1, "another player still counts");
            for (var i = 0; i < 1000; i++) bill.Hear(2, 1000 + i, 1, true, 10 + i * 0.6);   // ten minutes of it
            Check(bill.Owed <= 1 + 5 + 41, "for ten minutes: " + bill.Owed);
            bill.Clear(); bill.In(1);
            for (var i = 0; i < 30; i++) bill.Hear(2, i, 1, true, 10 + 600);
            Check(bill.Owed == 30, "the ship was loaded again, and all of them are said at once: " + bill.Owed);
            var fair = BillIn(1);
            for (var i = 0; i < 20; i++) Check(fair.Hear(2, i, 1, true, 10 + i * 25) == 1, "somebody who dies every 25 s, the " + i + ". time");
        }

        static void KilledMessage()
        {
            var one = new Killed { Visit = 7, Shift = 3, Life = -5, Killer = 3, Cause = HurtCause.Explosion, Last = HurtCause.Impact, With = 77, Came = true, Bone = 12, Placed = true, At = new Vec(0.1f, -0.5f, 0.2f), Way = new Vec(0, 0, 1), Strength = 15, When = 100.5 };
            var back = Killed.From(one.ToBytes());
            Check(back.Visit == 7 && back.Shift == 3 && back.Life == -5 && back.Killer == 3 && back.By == 3 && back.Cause == HurtCause.Explosion && back.Last == HurtCause.Impact && back.With == 77 && back.Came && back.Bone == 12 && back.Placed && back.At.Y == -0.5f && back.Way.Z == 1 && back.Strength == 15 && back.When == 100.5, "round trip");
            back = Killed.From(new Killed { Visit = 7 }.ToBytes());
            Check(back.Killer == Killed.Nobody && back.By == Hurt.Nobody && !back.Placed && back.Bone == Killed.NoBone && back.Cause == HurtCause.Unknown, "nobody, and nothing known");
            Check(Killed.Number(Hurt.Nobody) == Killed.Nobody && Killed.Number(2) == 2, "numbers");
            var odd = new Dictionary<string, Action<Killed>>
            {
                { "no such player", k => k.Killer = 9 }, { "no such cause", k => k.Cause = (HurtCause)21 }, { "no such last cause", k => k.Last = (HurtCause)200 }, { "no such bone", k => k.Bone = 53 },
                { "no number", k => k.Strength = float.NaN }, { "less than nothing", k => k.Strength = -1 }, { "no time", k => k.When = double.NaN }, { "a place far from them", k => k.At = new Vec(0, 9, 0) }, { "a long way", k => k.Way = new Vec(0, 0, 5) }
            };
            foreach (var wrong in odd) { var bad = Killed.From(one.ToBytes()); wrong.Value(bad); Throws(() => Killed.From(bad.ToBytes()), wrong.Key); }
            Throws(() => Killed.From(one.ToBytes().Take(20).ToArray()), "half of one");
        }

        static void DeathLines()
        {
            var seen = new HashSet<string>();
            foreach (HurtCause cause in Enum.GetValues(typeof(HurtCause)))
                foreach (var came in new[] { false, true })
                {
                    var line = DeathTexts.Cause(cause, came);
                    Check(line.Length <= DeathTexts.Longest && line == line.ToUpperInvariant(), cause + ": " + line);
                    if (!came) seen.Add(line);
                }
            Check(seen.Count == Enum.GetValues(typeof(HurtCause)).Length - 1, "each has its own, but for the barge, which never kills: " + seen.Count);
            Check(DeathTexts.Cause(HurtCause.Impact, true) != DeathTexts.Cause(HurtCause.Impact, false), "hit by a part, or flown into the ship");
            Check(DeathTexts.Notice("Sam", new Killed { Cause = HurtCause.Splitsaw }, "Alex") == "SAM: DIVIDED BY EQUIPMENT\nOPERATOR: ALEX", "named");
            Check(DeathTexts.Notice("Sam", new Killed { Cause = HurtCause.Furnace }, null) == "SAM: INCINERATED", "nobody named");
            Check(!DeathTexts.Notice("<size=900>", new Killed(), "<b>").Contains("<"), "a name isn't a command");
        }

        static void DeathReasons()
        {
            bool Ours(Killed k, bool guest = false) => DeathTexts.Reason(k, guest, out var reason, out var tip) && reason.Length > 0 && tip.Length > 0;
            foreach (var cause in new[] { HurtCause.Splitsaw, HurtCause.StingerHead, HurtCause.Stinger, HurtCause.LimbOff, HurtCause.Decompression }) Check(Ours(new Killed { Cause = cause, Last = cause }), cause + " is ours");
            foreach (var cause in new[] { HurtCause.Fire, HurtCause.Current, HurtCause.Cold, HurtCause.Radiation, HurtCause.NoAir, HurtCause.Helmet, HurtCause.Explosion, HurtCause.Reactor, HurtCause.Impact, HurtCause.Crushed, HurtCause.Furnace, HurtCause.Processor, HurtCause.Bounds, HurtCause.OwnCutter, HurtCause.Unknown })
                Check(!Ours(new Killed { Cause = cause, Last = cause }), cause + " is the game's");
            Check(Ours(new Killed { Cause = HurtCause.Explosion, Last = HurtCause.Impact }), "a blast, and then a wall");
            Check(Ours(new Killed { Cause = HurtCause.Reactor, Last = HurtCause.Reactor }, true), "a reactor, on a guest");
            Check(Ours(new Killed { Cause = HurtCause.Impact, Last = HurtCause.Impact, Killer = 1 }), "thrown");
            Check(!Ours(new Killed { Cause = HurtCause.Impact, Last = HurtCause.Impact, Killer = 1, Came = true }), "hit by a part that somebody threw");
        }

        // The game's page for it, measured in the game's files on 27 December 2026: Rajdhani in capitals of 25, the reason in a box of 547.9 by 276.2 and the tip in one of 643.2 by 107.6. A line is 31.9 high, with 7.5 between those of the
        // reason and 5 between those of the tip, so there is room for 7 and 3. What is too long runs into what stands below it.
        const string ReportLetters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ .,:'-$0123456789";
        static readonly float[] sReportWide = { 13.3f, 13.7f, 13.6f, 13.9f, 12, 11.5f, 13.5f, 14.3f, 5.7f, 12.5f, 13.3f, 11.3f, 17.4f, 14.5f, 13.8f, 13.1f, 13.9f, 13.4f, 14, 10.5f, 13.8f, 12.5f, 19.9f, 12.6f, 12.3f, 12, 6.7f, 4.8f, 4.8f, 4.8f, 4.7f, 7.8f, 12.6f, 12.8f, 7.9f, 11.9f, 12.4f, 13, 12, 12.4f, 9.5f, 13, 12.4f };

        static int ReportLines(string text, float box)
        {
            float Wide(string word) { var all = 0f; foreach (var letter in word) { var at = ReportLetters.IndexOf(letter); Check(at >= 0, "nobody has measured '" + letter + "' in: " + text); all += sReportWide[at]; } return all; }
            var lines = 0;
            foreach (var part in text.ToUpperInvariant().Split('\n'))
            {
                lines++; var now = "";
                foreach (var word in part.Split(' ')) { var longer = now == "" ? word : now + " " + word; if (now != "" && Wide(longer) > box) { lines++; longer = word; } Check(Wide(longer) <= box, "one word is wider than the box: " + word); now = longer; }
            }
            return lines;
        }

        static void DeathReportFits()
        {
            var seen = new HashSet<string>(); var longest = DeathTexts.Named(new string('W', Wire.MaxName)); Check(DeathTexts.Kinds.Length == 8, "kinds: " + DeathTexts.Kinds.Length);
            foreach (var kind in DeathTexts.Kinds)
            {
                Check(kind.Reasons.Length >= 5 && kind.Tips.Length >= 4, kind.About + " has only " + kind.Reasons.Length + " reasons and " + kind.Tips.Length + " tips");
                foreach (var line in kind.Reasons) { var rows = ReportLines(line + longest, 547.9f); Check(rows <= 7, rows + " lines with the names below it: " + line); }
                foreach (var line in kind.Tips) { var rows = ReportLines(line, 643.2f); Check(rows <= 3, rows + " lines: " + line); }
                foreach (var line in kind.Reasons.Concat(kind.Tips)) { Check(seen.Add(line.ToUpperInvariant()), "it is there twice: " + line); Check(line == line.Trim() && line.EndsWith(".", StringComparison.Ordinal), "it doesn't end as the game's do: " + line); }
            }
            Check(ReportLines("Your suit was returned with more openings than it was issued with.", 547.9f) == 2, "the longest reason takes two lines, as worked out by hand");
        }

        static void DeathReportPicks()
        {
            var death = new Killed { Cause = HurtCause.Splitsaw, Last = HurtCause.Splitsaw }; HashSet<string> reasons = new HashSet<string>(), tips = new HashSet<string>(), pairs = new HashSet<string>(); string lastReason = null, lastTip = null;
            for (var i = 0; i < 2000; i++)
            {
                Check(DeathTexts.Reason(death, false, out var reason, out var tip) && DeathTexts.Splitsaw.Reasons.Contains(reason) && DeathTexts.Splitsaw.Tips.Contains(tip), "not of this death: " + reason + " / " + tip); Check(reason != lastReason && tip != lastTip, "twice in a row: " + reason + " / " + tip);
                if (i % 3 == 0) { DeathTexts.Reason(new Killed { Cause = HurtCause.Decompression }, false, out var other, out _); Check(DeathTexts.Air.Reasons.Contains(other), "of another death"); }   // one in between is no excuse
                reasons.Add(reason); tips.Add(tip); pairs.Add(reason + tip); lastReason = reason; lastTip = tip;
            }
            Check(reasons.Count == DeathTexts.Splitsaw.Reasons.Length && tips.Count == DeathTexts.Splitsaw.Tips.Length, "some never come: " + reasons.Count + " and " + tips.Count); Check(pairs.Count == reasons.Count * tips.Count, "some never come together: " + pairs.Count);
        }

        // A guest whose host is gone goes on with the shift they are in, and with no other.
        static void ShiftGoesOn()
        {
            var news = new ShiftNews { Number = 4, State = ShiftState.Working };
            Check(Ledger.GoesOn(news, -1, false, false, false), "at work");
            Check(Ledger.GoesOn(news, 3, false, false, false), "the one before is over, not this one");
            Check(Ledger.GoesOn(news, 4, false, true, false), "still on its end screen");
            Check(!Ledger.GoesOn(news, 4, false, false, false), "at work in the next one, before the host's news of it came");
            Check(!Ledger.GoesOn(news, 4, true, false, false), "in the Hab after it");
            Check(!Ledger.GoesOn(news, -1, true, false, false), "in the Hab, not begun");
            Check(!Ledger.GoesOn(news, -1, false, false, true), "leaving the end screen this moment");
            Check(!Ledger.GoesOn(null, -1, false, false, false), "no news");
        }
    }
}
