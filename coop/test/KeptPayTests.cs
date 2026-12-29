// Pay from shifts that a guest didn't finish, without the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("kept")]
        static void KeptPayTests()
        {
            Test("a guest's pay is still there after the game was stopped", KeptOutlives);
            Test("pay that is kept only grows, and is owed until it is paid", KeptGrows);
            Test("another name, shift, ship or career is kept apart", KeptApart);
            Test("coming back to a shift with another career, nobody is paid the same share twice", KeptTwoCareers);
            Test("a new career isn't paid what a deleted one with its name had earned", KeptOfDeleted);
            Test("a broken file of kept pay loses only the broken lines", KeptBroken);
            Test("shifts that still owe something are never forgotten", KeptForgets);
            Test("finishing a shift that was paid in part pays only the rest", KeptFinish);
            Test("what a guest salvages alone is paid once, and hides nothing the host says later", KeptAlone);
            Test("back in the host's ship, what a guest salvaged alone in any shift there isn't paid", KeptUndone);
            Test("a payment that wasn't saved is neither lost nor made twice", KeptUnsaved);
            Test("which shift a guest is in", KeptShiftNow);
            Test("a second shift after pay broke isn't paid as if it were the first one again", KeptAfterError);
            Test("after sharing broke, the shift goes on being noted, and a second one isn't mixed up with it", KeptWithoutSharing);
            Test("a shift that a guest does alone pays nothing of the host's last one, and what that one still owes comes once", KeptOwnShift);
            Test("a guest finds their own share, also when numbers or names are shared", OwnShare);
            Test("joining again under another number, a guest still finds it in the host's last news", ShareAfterJoining);
        }

        static void WithKept(Action<string> test)
        {
            var folder = Path.Combine(Path.GetTempPath(), "shipcoop-kept-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { test(Path.Combine(folder, "kept pay.txt")); }
            finally { Directory.Delete(folder, true); }
        }

        static void KeptOutlives()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                Check(kept.Owed("Ann").Length == 0, "owes something from nowhere");
                Check(kept.Earn("Ann \t\u00e9%", 77, 3, "A\tB", 1234.4), "not noted");
                kept.Find("Ann \t\u00e9%", 77, 3, "A\tB").Alone = 10.5;
                kept.Save();
                var again = new KeptPay(file);
                var one = again.Owed("Ann \t\u00e9%").Single();
                Check(one.Owed == 1246 && one.Earned == 1234.4 && one.Alone == 10.5 && one.Is("Ann \t\u00e9%", 77, 3, "A\tB") && again.Ignored == 0, "changed on the way: " + one.Owed);
                Check(!File.Exists(file + ".tmp"), "left a half-made file");
                // Stopped between writing the new file and putting it in place.
                again.Earn(one.Career, 77, 3, one.Name, 2000); again.Save();
                File.Move(file, file + ".tmp");
                Check(new KeptPay(file).Owed(one.Career).Single().Owed == 2011, "the half-made file wasn't used");
                // A name cut in the middle of an emoji must not stop the file from being written.
                again.Earn("Ann", 1, 1, KeptPay.Clean("A\ud83d"), 5); again.Earn("Ann", 1, 2, "A\ud83d", 5); again.Save();
                Check(new KeptPay(file).Find("Ann", 1, 1, KeptPay.Clean("A\ud83d")) != null, "half an emoji");
            });
        }

        static void KeptGrows()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                Check(!kept.Earn("Ann", 1, 1, "A", 0) && !kept.All.Any(), "noted nothing earned");
                Check(!kept.Earn("Ann", 1, 1, "A", double.NaN) && !kept.Earn("Ann", 1, 1, "A", 1e13) && !kept.Earn("Ann", 1, 1, "A", -5) && !kept.Earn("", 1, 1, "A", 5) && !kept.All.Any(), "noted nonsense");
                Check(kept.Earn("Ann", 1, 1, "A", 500) && !kept.Earn("Ann", 1, 1, "A", 500) && !kept.Earn("Ann", 1, 1, "A", 400), "what counts as a change");
                var one = kept.Find("Ann", 1, 1, "A");
                Check(one.Owed == 500, "went down");
                KeptPay.Settle(KeptPay.Charge(one, null));
                Check(one.Owed == 0 && kept.Owed("Ann").Length == 0, "owed after it was paid");
                kept.Save();
                kept = new KeptPay(file);
                Check(kept.Earn("Ann", 1, 1, "A", 800) && kept.Owed("Ann").Single().Owed == 300, "more of the same shift: only the rest is owed");
                kept.Find("Ann", 1, 1, "A").Paid = 1000;
                Check(kept.Owed("Ann").Length == 0 && kept.Find("Ann", 1, 1, "A").Owed == 0, "owed less than nothing");
            });
        }

        static void KeptApart()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                kept.Earn("Ann", 1, 1, "A", 100); kept.Earn("Ann", 1, 2, "A", 20); kept.Earn("Ann", 2, 1, "A", 3); kept.Earn("Ann", 1, 1, "B", 4000); kept.Earn("Bo", 1, 1, "A", 50000);
                kept.Find("Ann", 1, 1, "A").Paid = 100;
                kept.Save();
                kept = new KeptPay(file);
                // Bo is less by the 100 that Ann has of that share (KeptTwoCareers).
                Check(kept.Owed("Ann").Sum(k => k.Owed) == 4023 && kept.Owed("Bo").Sum(k => k.Owed) == 49900 && kept.Owed("ann").Length == 0, "mixed up");
            });
        }

        // For the host it is the same player who carries on. Ann and Bea are two careers on this PC.
        static void KeptTwoCareers()
        {
            var kept = new KeptPay("none");
            kept.Earn("Ann", 1, 1, "A", 100); Paid(KeptPay.Charge(kept.Find("Ann", 1, 1, "A"), null));   // left in the middle, and paid in the Hab
            Check(!kept.Earn("Bea", 1, 1, "A", 100) && kept.Find("Bea", 1, 1, "A") == null, "the other career has it too");
            Check(kept.Earn("Bea", 1, 1, "A", 150) && kept.Owed("Bea").Single().Owed == 50, "what came on top: " + kept.Owed("Bea").Sum(k => k.Owed));
            Check(Paid(kept.Finish("Bea", 1, 1, "A", 170, true, null)) == 70, "the end of the shift pays another career's part");
            kept.Earn("Ann", 1, 1, "A", 180);
            Check(kept.Owed("Ann").Single().Owed == 10 && kept.Owed("Bea").Length == 0, "back in the first one: " + kept.Owed("Ann").Sum(k => k.Owed));
            Check(Paid(kept.Finish("Ann", 1, 1, "A", 180, true, null)) == 10, "both together don't have the share");
            // Nothing has come on top: the bill says 0, or the game would pay all of it.
            var none = kept.Finish("Cy", 1, 1, "A", 180, true, null);
            Check(none != null && none.Adds == 0, "a third career is paid " + (none == null ? "what the game says" : none.Adds.ToString()));
            // What was salvaged alone after that is for the career that did it.
            Check(!kept.Alone("Cy", 1, 1, "A", 180) && kept.Alone("Cy", 1, 1, "A", 200) && kept.Owed("Cy").Single().Owed == 20, "alone, on top of the share");
            Check(kept.Earn("Bea", 1, 1, "B", 30) && kept.Earn("Bea", 1, 2, "A", 40) && kept.Owed("Bea").Sum(k => k.Owed) == 70, "another player's share, or another shift");
        }

        static void KeptOfDeleted()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                kept.Earn("Ann", 1, 1, "A", 100); kept.Earn("Ann", 1, 2, "A", 20); kept.Earn("Bea", 1, 3, "A", 5);
                Check(!kept.Forget("Cy") && kept.Forget("Ann") && !kept.Forget("Ann"), "whether there was something");
                kept.Save();
                kept = new KeptPay(file);
                Check(kept.Owed("Ann").Length == 0 && kept.Owed("Bea").Single().Owed == 5, "the new career is owed " + kept.Owed("Ann").Sum(k => k.Owed));
            });
        }

        static void KeptBroken()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                kept.Earn("Ann", 1, 1, "A", 100); kept.Earn("Ann", 1, 2, "A", 200);
                kept.Save();
                File.AppendAllText(file, "nonsense\n1\t2\tNaN\t0\t0\tAnn\tA\t.\n1\t5\t700\t0\t0\tAnn\tA\n1\t1\t900\t0\t0\tAnn\tA\t.\n\n");   // no sense, not money, cut short, twice the same
                kept = new KeptPay(file);
                Check(kept.Owed("Ann").Sum(k => k.Owed) == 300 && kept.Ignored == 4, "owed " + kept.Owed("Ann").Sum(k => k.Owed) + ", ignored " + kept.Ignored);
                File.WriteAllBytes(file, new byte[200]);   // as after a power cut
                Check(!new KeptPay(file).All.Any(), "read something from zeros");
                File.WriteAllText(file, "");
                Check(!new KeptPay(file).All.Any(), "read something from nothing");
                // A file that can't be read is an error, so that nobody writes over it.
                using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    var refused = false;
                    try { new KeptPay(file); } catch (IOException) { refused = true; }
                    Check(refused, "took a file it can't read for an empty one");
                }
            });
        }

        static void KeptForgets()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                for (var i = 1; i <= KeptPay.Settled + 20; i++)
                {
                    kept.Earn("Ann", 9, i, "A", 10);
                    if (i > 5) kept.Find("Ann", 9, i, "A").Paid = 10;   // the five oldest are still owed
                }
                kept.Save();
                kept = new KeptPay(file);
                Check(kept.Owed("Ann").Length == 5, "forgot what is owed");
                Check(kept.All.Count() == KeptPay.Settled + 5 && kept.Find("Ann", 9, KeptPay.Settled + 20, "A") != null && kept.Find("Ann", 9, 6, "A") == null, "keeps the wrong ones: " + kept.All.Count());
            });
        }

        // Pays it into a career that is saved at once.
        static double Paid(Bill bill) { KeptPay.Settle(bill); return bill.Adds; }

        static void KeptFinish()
        {
            var kept = new KeptPay("none");
            Check(kept.Finish("Ann", 1, 1, "A", 0, true, null) == null && !kept.All.Any(), "a bill for nothing");
            // A normal shift, never interrupted: exactly the normal pay, and nothing is owed afterwards.
            kept.Earn("Ann", 1, 1, "A", 499.5);
            Check(Paid(kept.Finish("Ann", 1, 1, "A", 500, true, null)) == 500 && kept.Owed("Ann").Length == 0, "a normal shift");
            // Paid 500 in the Hab, then back in the same shift.
            kept.Earn("Ann", 1, 2, "A", 500); Paid(KeptPay.Charge(kept.Find("Ann", 1, 2, "A"), null));
            kept.Earn("Ann", 1, 2, "A", 700);
            Check(Paid(kept.Finish("Ann", 1, 2, "A", 800, true, null)) == 300, "not just the rest");
            Check(Paid(kept.Finish("Ann", 1, 2, "A", 800, true, null)) == 0, "the same end again");
            // Paid 500, back until 650, then disconnected and finished alone, where the game only counted 300.
            kept.Earn("Ann", 1, 3, "A", 500); Paid(KeptPay.Charge(kept.Find("Ann", 1, 3, "A"), null));
            kept.Earn("Ann", 1, 3, "A", 650);
            Check(Paid(kept.Finish("Ann", 1, 3, "A", 300, false, null)) == 150, "lost what the host said");
            // Nobody knows this player's share at the end, but they had some.
            kept.Earn("Ann", 1, 4, "A", 900);
            Check(Paid(kept.Finish("Ann", 1, 4, "A", 0, true, null)) == 900, "lost the share");
            // Without any news of their share before the end.
            Check(Paid(kept.Finish("Ann", 1, 5, "A", 400, true, null)) == 400 && Paid(kept.Finish("Ann", 1, 5, "A", 400, true, null)) == 0, "paid twice");
        }

        static void KeptAlone()
        {
            var kept = new KeptPay("none");
            kept.Earn("Ann", 1, 1, "A", 500);
            var one = kept.Find("Ann", 1, 1, "A");
            Check(!kept.Alone("Ann", 1, 1, "A", 500) && kept.Alone("Ann", 1, 1, "A", 900) && !kept.Alone("Ann", 1, 1, "A", 700) && !kept.Alone("Ann", 1, 1, "A", double.NaN), "what counts as more");
            Check(one.Alone == 400, "alone: " + one.Alone);
            Check(kept.Alone("Bea", 1, 1, "B", 60) && kept.Find("Bea", 1, 1, "B").Owed == 60 && !kept.Alone("Bea", 1, 2, "B", 0) && kept.Find("Bea", 1, 2, "B") == null, "alone without any word from the host");
            Check(Paid(KeptPay.Charge(one, null)) == 900 && one.Owed == 0, "alone isn't paid");
            // Back in the same shift, which ends at 800 by the host.
            kept.Earn("Ann", 1, 1, "A", 800);
            Check(Paid(kept.Finish("Ann", 1, 1, "A", 800, true, null)) == 300, "what was done alone hid the host's");
            // Finished alone, with more than the host said, and then back again after all.
            kept.Earn("Ann", 1, 2, "A", 500);
            Check(Paid(kept.Finish("Ann", 1, 2, "A", 900, false, null)) == 900 && kept.Owed("Ann").Length == 0, "finished alone");
            Check(Paid(kept.Finish("Ann", 1, 2, "A", 800, true, null)) == 300, "back after finishing alone");
        }

        // The host's ship still has those parts. The connection can also come back only in a later shift than the one it was lost in.
        static void KeptUndone()
        {
            var kept = new KeptPay("none"); var now = new ShiftNow();
            now.Hear("Ann", "A", 7, 1, false, true); now.Earn(kept, 500); now.Alone(kept, 900);
            kept.Alone("Ann", 8, 1, "A", 30); kept.Alone("Bea", 7, 1, "B", 40);   // another ship, and another career in the same one
            Check(kept.Owed("Ann").Sum(k => k.Owed) == 930, "before");
            now.Hear("Ann", "A", 7, 2, false, true);
            Check(kept.Undo(7, k => false) && !kept.Undo(7, k => false), "whether something is off");
            Check(kept.Find("Ann", 7, 1, "A").Owed == 500, "in the shift after it: " + kept.Find("Ann", 7, 1, "A").Owed);
            Check(kept.Find("Ann", 8, 1, "A").Owed == 30, "another ship's");
            Check(kept.Find("Bea", 7, 1, "B").Owed == 0, "another career's, though those parts are there again too");
            // What the career has already stays there, also when it wasn't saved yet.
            now.Alone(kept, 60); var two = now.In(kept); var bill = KeptPay.Charge(two, null);
            Check(!kept.Undo(7, k => k == two) && Paid(bill) == 60 && two.Owed == 0, "paid already");
            Check(Regex.Matches(Source("\\Keeping.cs").Single(), @"if \(!sShift\.Hear\([^;]*\) return;\s*if \(sPay\.Undo\(news\.Visit, k => Unsaved\(k, profile\) != null\)\) sChanged = true;").Count == 1, "not asked for when the host is heard");
        }

        static void KeptShiftNow()
        {
            var now = new ShiftNow();
            Check(now.Number(7) == -1 && !now.Leave(true, 0) && now.In(new KeptPay("none")) == null && now.Finish(new KeptPay("none"), "Ann", 5, true, k => null) == null, "in one from the start");
            Check(now.Hear("Ann", "A", 7, 1, false, true) && now.Number(7) == 1 && now.Number(8) == -1, "didn't hear of it");
            Check(!now.Hear("Ann", "A", 7, 2, true, true) && now.Number(7) == 1, "the host's next one, while this player's still has to end");
            Check(!now.Leave(false, 7) && !now.Leave(false, 0) && now.Number(7) == 1, "left while at work");
            Check(now.Hear("Ann", "A", 7, 2, false, true) && now.Number(7) == 2, "the next one");
            Check(now.Hear("Ann", "A", 8, 2, true, true) && now.Number(8) == 2 && now.Number(7) == -1, "another ship");
            Check(now.Leave(false, 9) && now.Number(8) == -1 && !now.Leave(false, 9), "another ship has loaded");
            var kept = new KeptPay("none");
            now.Hear("Ann", "A", 7, 0, false, true);   // the first number can be 0
            Check(now.Number(7) == 0 && now.Earn(kept, 100) && now.In(kept).Owed == 100 && now.Finish(kept, "Bo", 100, true, k => null) == null, "shift 0, and another career");
            Check(now.Finish(kept, "Ann", 100, true, k => new Bill { For = k, Total = 40 }).Adds == 60, "what is in the career but wasn't saved yet");
        }

        // From R6: a guest finishes a shift, pay breaks on their PC, and they work a second one on the same ship. Nobody says any more that it
        // has begun, so the game's pay for it would go against the first one, and they would get nothing.
        static void KeptAfterError()
        {
            foreach (var looked in new[] { true, false })
            {
                var kept = new KeptPay("none"); var now = new ShiftNow();
                now.Hear("Ann", "A", 7, 1, false, true); now.Earn(kept, 1000);
                Check(Paid(now.Finish(kept, "Ann", 1000, true, k => null)) == 1000, "the first shift");
                if (looked) Check(now.Leave(true, 7), "still in the first shift when back in the Hab");
                var second = now.Finish(kept, "Ann", 600, false, k => null);
                Check(looked ? second == null : second.Adds == 0, "the second shift pays " + (second == null ? "what the game says" : second.Adds.ToString()));   // the second time round: what this is here for
            }
            // Keeping.Update looks, and it needs the game. So this reads the source: it has a turn of its own in every frame, whatever breaks elsewhere.
            Check(Regex.Matches(Source("\\Plugin.cs").Single(), @"\bTurn\(""[^""]*"", c => Keeping\.Update\(\)\);").Count == 1, "Keeping.Update has no turn of its own in Coop.Update");
            Check(Regex.Matches(string.Join("\n", Source(".cs")), @"\bKeeping\.Update\(").Count == 1, "Keeping.Update is called in several places");
        }

        // The host is in the first shift all the time, and its news goes on coming.
        static void KeptWithoutSharing()
        {
            var kept = new KeptPay("none"); var now = new ShiftNow();
            now.Hear("Ann", "A", 7, 1, false, true); now.Earn(kept, 1000);
            Check(now.Hear("Ann", "A", 7, 1, false, false) && now.Earn(kept, 1500) && now.In(kept).Owed == 1500, "whoever quits now loses what they earned since the error");
            Check(Paid(now.Finish(kept, "Ann", 2000, false, k => null)) == 2000 && now.Leave(true, 7), "the first shift");
            Check(!now.Hear("Ann", "A", 7, 1, false, false) && now.Finish(kept, "Ann", 600, false, k => null) == null, "the host's first shift is taken for this player's second");
            Check(now.Hear("Ann", "A", 7, 1, false, true), "following again");   // as at every start of a ship
            Check(Regex.Matches(Source("\\Campaign.cs").Single(), @"\bKeeping\.Heard\(news, sMustEnd, HostCounts\);").Count == 1, "Keeping isn't told whether the host counts this shift");
        }

        // Bo is in shift 4 with Ann, who hosts. Bo goes home first, Ann quits from the end screen, and Bo does the next shift in that ship alone. Ann's last news is still there.
        static void KeptOwnShift()
        {
            var ledger = new Ledger(4); ledger.Working(new Dictionary<int, string> { { 0, "Ann" }, { 1, "Bo" } }); ledger.Count(Outcome.Salvaged, 1000, 0);
            var four = ledger.News(7); four.State = ShiftState.Working; var end = four.As(ShiftState.Ended);
            // What the end screen pays, as Campaign.Final and AfterEntries work it out. alone: what Bo salvaged after the host's last news. The game alone says how much that is in a shift without a host.
            Func<KeptPay, ShiftNow, ShiftNews, double, bool, double> ends = (kept, now, last, alone, byHost) =>
            {
                var news = now.Own(7) ? null : last; var normal = news == null ? alone : Math.Ceiling(news.Mine(1, "Bo").Pay + (byHost ? 0 : alone));
                var bill = now.Finish(kept, "Bo", normal, news != null && byHost, k => null); return bill == null ? normal : Paid(bill);
            };
            Action<KeptPay, ShiftNow> works = (kept, now) => { now.Begin(7, false); Check(now.Hear("Bo", "Bo", 7, 4, false, true) && !now.Own(7), "shift 4 with the host"); now.Earn(kept, four.Mine(1, "Bo").Pay); };
            Func<KeptPay, double> home = kept => kept.Owed("Bo").Sum(one => Paid(KeptPay.Charge(one, null)));

            foreach (var looked in new[] { true, false })      // whether Keeping has looked in the Hab, which it does twice a second
                foreach (var back in new[] { false, true })    // whether Ann is back as the pay is worked out
                {
                    var kept = new KeptPay("none"); var now = new ShiftNow(); works(kept, now);
                    var first = ends(kept, now, end, 0, true); Check(first == 500, "shift 4 pays " + first);
                    if (looked) now.Leave(true, 7);
                    Check(home(kept) == 0, "shift 4 is paid in the Hab too");
                    now.Begin(7, true); var own = ends(kept, now, end, 300, back); Check(own == 300, "the shift alone pays " + own + " and not the 300 that Bo salvaged" + (back ? ", with the host back" : ""));
                    now.Leave(true, 7); Check(home(kept) == 0, "something is paid in the Hab after it");
                }

            // Without any pay for shift 4, as Bo left it in the middle: that comes once, in the Hab, before or after the shift alone.
            foreach (var before in new[] { true, false })
            {
                var kept = new KeptPay("none"); var now = new ShiftNow(); works(kept, now); now.Leave(true, 7);
                double got = before ? home(kept) : 0; now.Begin(7, true); got += ends(kept, now, four, 300, false); now.Leave(true, 7); got += home(kept);
                Check(got == 800, "share and own salvage are " + got); Check(home(kept) == 0, "paid again");
            }

            // Ann is gone in the middle of shift 4, and Bo ends it alone: the share and what came after. Then one more.
            {
                var kept = new KeptPay("none"); var now = new ShiftNow(); works(kept, now);
                var rest = ends(kept, now, four, 200, false); Check(rest == 700, "shift 4, ended alone, pays " + rest);
                now.Leave(true, 7); now.Begin(7, true); rest = ends(kept, now, four, 100, false); Check(rest == 100, "the one after it pays " + rest);
            }

            // One of their own that becomes part of the host's next one, one that starts with the host's, and another ship.
            {
                var now = new ShiftNow(); now.Begin(7, true); Check(now.Own(7) && !now.Own(8), "not in a shift of their own");
                Check(!now.Hear("Bo", "Bo", 7, 5, false, false) && now.Own(7), "a host that doesn't count for this PC takes it over");
                Check(now.Hear("Bo", "Bo", 7, 5, false, true) && !now.Own(7) && now.Number(7) == 5, "the host's shift isn't theirs");
                now.Leave(true, 7); Check(!now.Own(7), "at home after the host's shift"); now.Begin(7, true); now.Begin(7, false); Check(!now.Own(7), "started with the host's");
            }

            // Where it is used needs the game: at the start, for the pay, for a late end, and for whoever goes on as the host.
            var text = Source("\\Campaign.cs").Single();
            Check(Regex.IsMatch(text, @"var go = MayStart\(__instance\);\s*if \(!go\) \{[^}]*return false; \}\s*var own = InCareer && !Following; Keeping\.Begins\(Coop\.Visit, own\); if \(own\) sStarted = -1;"), "a shift's start isn't noted");
            Check(Regex.IsMatch(text, @"static ShiftNews Final\(\)\s*\{[^{}]*\{[^{}]*\}\s*if \(Keeping\.Own\(Coop\.Visit\)\) return null;"), "the pay doesn't ask");
            Check(text.Contains("if (news.State == ShiftState.Ended && InCareer && !InHab && Keeping.Own(Coop.Visit)) return;"), "the host's old end ends it");
            Check(text.Contains("var mine = first && !Keeping.Own(Coop.Visit) && Ledger.GoesOn("), "whoever goes on as the host takes the old shift along");
            Check(Regex.IsMatch(text, @"static bool HostEnds => [^;|]*&& !Keeping\.Own\(Coop\.Visit\);") && Regex.IsMatch(text, @"static bool MayEnd\(\)\s*\{\s*if \(sPosting \|\| !HostEnds\) return true;"), "with the host back at home, nobody can end it");
        }

        // Joined again with a host whose pay is off: no news comes, so the last ones from before are all there is.
        static void ShareAfterJoining()
        {
            var news = new ShiftNews { Players = new[] { Of(0, "Ann", 1), Of(1, "Bo", 2), Of(2, "Cutter", 3), Of(3, "Cutter", 4) } };
            foreach (var p in news.Players) p.Here = true;
            var mine = news.Mine(2, "Cutter");
            news.Renumber(mine, 1);
            Check(news.Mine(1, "Cutter").Pay == 3, "Bo's share, whose number it was: " + news.Mine(1, "Cutter").Pay);
            Check(news.Mine(3, "Cutter").Pay == 4 && news.Of(0).Pay == 1 && news.Players.Length == 4, "somebody else's share");
            Check(news.Of(1).Pay == 3 && news.Players.Count(p => p.Player == 1) == 1, "Bo still has the number that isn't theirs any more");
            news.Renumber(mine, 1);
            Check(news.Mine(1, "Cutter").Pay == 3, "the same number again");
            // Where it is used needs the game. In the shift after that one, those numbers are over.
            var text = Source("\\Campaign.cs").Single();
            var update = text.Substring(text.IndexOf("public static void Update(bool ready)"));
            Check(Regex.IsMatch(update, @"^[^}]*?if \(!ready\) sLoads = true;\s*else if \(sLoads\) \{ sLoads = false; sCounted = Math\.Min\(sCounted, Counted\(\)\); \}\s*if \(!ready \|\|"),
                "after the ship was loaded again, what is salvaged in it isn't taken for new");
            Check(Regex.IsMatch(text, @"if \(sLedger != null && \(Coop\.HostIsWithout\(FeatureId\.Pay\) \|\| Coop\.HostIsWithout\(FeatureId\.Sharing\)\)\) GiveBack\(\);\s*if \(before == State\.GameComplete && state != State\.GameComplete\) \{ sNews = sEnded = sTook = null; sLedger = null; sCounted = 0; \}"),
                "what a guest had counted alone isn't given back, or not dropped after that shift");
        }

        static void KeptUnsaved()
        {
            var kept = new KeptPay("none");
            kept.Earn("Ann", 1, 1, "A", 500);
            var one = kept.Find("Ann", 1, 1, "A");
            var first = KeptPay.Charge(one, null);
            Check(one.Owed == 500, "settled before the career was saved");
            Check(KeptPay.Charge(one, first).Adds == 0, "paid twice while it wasn't saved");
            // More is earned before the career is saved.
            kept.Earn("Ann", 1, 1, "A", 700);
            var second = KeptPay.Charge(one, first);
            Check(second.Adds == 200 && second.Total == 700, "the rest is " + second.Adds);
            kept.Earn("Ann", 1, 1, "A", 750);
            KeptPay.Settle(second);
            Check(one.Owed == 50, "what came later is lost: " + one.Owed);
            // The game stopped before saving: all of it is owed again.
            kept.Earn("Ann", 1, 2, "A", 300); KeptPay.Charge(kept.Find("Ann", 1, 2, "A"), null);
            Check(kept.Find("Ann", 1, 2, "A").Owed == 300, "lost without a save");
        }

        static Share Of(int player, string name, double pay) { return new Share { Player = (byte)player, Name = name, Here = true, Pay = pay }; }

        static void OwnShare()
        {
            // Bo's connection dropped, so the ledger took their number from their share, and Cy has it now.
            var news = new ShiftNews { Players = new[] { Of(0, "Ann", 1), Of(Workers.NoNumber, "Bo", 2), Of(1, "Cy", 3) } };
            Check(news.Mine(1, "Cy").Pay == 3 && news.Mine(1, "Bo").Pay == 2, "someone else's share under the same number");
            Check(news.Mine(2, "Bo").Pay == 2, "not found under a new number");
            Check(news.Mine(1, "Di") != null && news.Mine(3, "Di") == null, "a share by number only");
            // Bo left on purpose, and Cy joins with his number: the host's next news can still be from before Cy was seen working.
            var ledger = new Ledger(1);
            ledger.Working(new[] { new KeyValuePair<int, string>(0, "Ann"), new KeyValuePair<int, string>(1, "Bo") });
            ledger.Count(Outcome.Salvaged, 1000, 0);
            ledger.Working(new[] { new KeyValuePair<int, string>(0, "Ann") });
            Check(ledger.News(1).Of(1).Name == "Bo" && ledger.News(1).Mine(1, "Cy") == null && ledger.News(1).Mine(1, "Bo").Pay == 500, "a newcomer got the share of someone who left");
            ledger.Working(new[] { new KeyValuePair<int, string>(0, "Ann"), new KeyValuePair<int, string>(1, "Cy") });
            Check(ledger.News(1).Mine(1, "Cy").Pay == 0 && ledger.News(1).Mine(1, "Bo").Pay == 500, "the newcomer's own share");
            // Everyone on a home network starts with the same name, and each has a share of their own. Never the host's.
            news = new ShiftNews { Players = new[] { Of(0, "Cutter", 1), Of(1, "Cutter", 2), Of(2, "Cutter", 3) } };
            Check(news.Mine(1, "Cutter").Pay == 2 && news.Mine(2, "Cutter").Pay == 3, "one name for two");
            Check(news.Mine(3, "Cutter") == null, "took the share of another one with that name, who is still here");
            Check(new ShiftNews { Players = new[] { Of(0, "Cutter", 1) } }.Mine(1, "Cutter") == null, "took the host's share");
            // Two of that name dropped out and one is back, before the host has seen them working: nobody can tell which, so not more than either had.
            news = new ShiftNews { Players = new[] { Of(0, "Cutter", 1), Of(Workers.NoNumber, "Cutter", 9), Of(Workers.NoNumber, "Cutter", 4) } };
            Check(news.Mine(1, "Cutter").Pay == 4, "kept more than may be theirs");
            // The same through the ledger: one of two drops out, and finds their own share again under a new number.
            ledger = new Ledger(1); var crew = new Workers();
            Look(ledger, crew, 0, Guests(1, 2), 1, 2);
            ledger.Count(Outcome.Salvaged, 300, 1);
            crew.Left(1); Look(ledger, crew, 1, Guests(2), 2);
            ledger.Count(Outcome.Salvaged, 300, 2);
            crew.Lost(2); ledger.Gone(2);
            Look(ledger, crew, 2, Guests(3), 3);
            Check(ledger.News(1).Mine(3, "Cutter").Pay == 100 + 150, "back under a new number: " + ledger.News(1).Mine(3, "Cutter").Pay);
        }
    }
}
