// Which salvage goals of a host's ship a career has the rewards for, without the game.
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("goals")]
        static void PaidGoalsTests()
        {
            Test("a goal that was paid isn't paid again after a new start of the game", GoalsOutlive);
            Test("a goal is still to be paid when the career wasn't saved with it", GoalsUnsaved);
            Test("only the goals that are new are left when somebody comes back to a ship", GoalsNew);
            Test("another career or another ship has goals of its own", GoalsApart);
            Test("an older save of the career gets its goals again, and later too", GoalsOlderSave);
            Test("a new career with the name of a deleted one gets every goal", GoalsNewCareer);
            Test("a save from before the game counted the goals isn't taken for one that has them", GoalsNotCounted);
            Test("a broken or missing file pays rather once too often, and costs no kept pay", GoalsBroken);
            Test("the ships that were paid longest ago are forgotten first", GoalsForget);
        }

        static string Had(KeptPay kept, object profile, string career, string ship) => string.Join(",", kept.Goals.Had(profile, career, ship).Select(g => g.ToString()).ToArray());

        // One shift's end: the rewards are given, the game counts the goals, and the career is saved.
        static int PayGoals(KeptPay kept, object profile, string career, string ship, int met, params int[] goals)
        {
            kept.Goals.Give(profile, career, ship, goals, met);
            Check(kept.Goals.Saved(profile, met + goals.Length), "saved, and nothing to write down");
            kept.Save();
            return met + goals.Length;
        }

        static void GoalsOutlive()
        {
            WithKept(file =>
            {
                var met = PayGoals(new KeptPay(file), new object(), "Ann \t\u00e9%", "ship 1f", 4, 1, 2);
                var again = new KeptPay(file); var profile = new object();
                Check(again.Ignored == 0, "a line of its own made no sense");
                Check(again.Goals.Loaded("Ann \t\u00e9%", met) == 0, "forgot something of the same career");
                Check(Had(again, profile, "Ann \t\u00e9%", "ship 1f") == "1,2", "had " + Had(again, profile, "Ann \t\u00e9%", "ship 1f"));
                again.Save();
                Check(Had(new KeptPay(file), profile, "Ann \t\u00e9%", "ship 1f") == "1,2", "lost by writing it once more");
            });
        }

        static void GoalsUnsaved()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file); object first = new object(), second = new object();
                kept.Goals.Give(first, "Ann", "a", new[] { 1 }, 0);
                Check(Had(kept, first, "Ann", "a") == "1", "the same career, as it stands in memory, has it");
                Check(kept.Goals.Waits(first) && !kept.Goals.Waits(second), "waits for a save");
                kept.Save();   // for something else, such as pay
                Check(Had(new KeptPay(file), first, "Ann", "a") == "", "written down before the career was saved: the game may stop now");
                Check(Had(kept, second, "Ann", "a") == "", "the career was loaded again without it");
                Check(!kept.Goals.Saved(second, 5), "another loading of the career was saved, and took it along");
                kept.Goals.Give(second, "Ann", "a", new[] { 1 }, 0);
                Check(!kept.Goals.Waits(first), "the first one is gone for good");
                Check(kept.Goals.Saved(second, 1) && Had(kept, new object(), "Ann", "a") == "1", "paid with the second one");
            });
        }

        static void GoalsNew()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                var met = PayGoals(kept, new object(), "Ann", "a", 0, 1);
                var had = kept.Goals.Had(new object(), "Ann", "a");
                Check(new[] { 1, 2, 3 }.Except(had).SequenceEqual(new[] { 2, 3 }), "goals 2 and 3 are to be paid");
                PayGoals(kept, new object(), "Ann", "a", met, 2, 3);
                Check(Had(new KeptPay(file), new object(), "Ann", "a") == "1,2,3", "all three, over two shifts");
                kept.Goals.Give(new object(), "Ann", "a", new int[0], 3);
                Check(!kept.Goals.Waits(null), "a shift without a goal leaves nothing to wait for");
            });
        }

        static void GoalsApart()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file); var profile = new object();
                PayGoals(kept, profile, "Ann", "a", 0, 1);
                Check(Had(kept, profile, "Ben", "a") == "" && Had(kept, profile, "Ann", "b") == "", "mixed up");
                kept.Goals.Give(profile, "Ann", "b", new[] { 2 }, 1);
                Check(Had(kept, profile, "Ann", "a") == "1" && Had(kept, profile, "Ann", "b") == "2", "mixed up before the save");
                Check(kept.Goals.Loaded("Ben", 0) == 0 && Had(kept, profile, "Ann", "a") == "1", "another career's count says nothing about this one");
            });
        }

        static void GoalsOlderSave()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file);
                PayGoals(kept, new object(), "Ann", "a", PayGoals(kept, new object(), "Ann", "a", 5, 1), 2, 3);   // 6 with the first one, 8 with all
                Check(kept.Goals.Loaded("Ann", 7) == 2, "a save from between the two shifts");
                Check(Had(kept, new object(), "Ann", "a") == "1", "it has the first goal only, not " + Had(kept, new object(), "Ann", "a"));
                Check(kept.Goals.Loaded("Ann", 20) == 0 && Had(kept, new object(), "Ann", "a") == "1", "and that stays so when it has met more goals elsewhere");
                Check(kept.Goals.Loaded("Ann", 5) == 1 && !kept.Goals.Lines().Any(), "a save from before both");
            });
        }

        static void GoalsNewCareer()
        {
            WithKept(file =>
            {
                PayGoals(new KeptPay(file), new object(), "Ann", "a", 40, 1, 2);
                var kept = new KeptPay(file);
                Check(kept.Goals.Loaded("Ann", 0) == 2 && Had(kept, new object(), "Ann", "a") == "", "a new Ann would get nothing");
            });
        }

        static void GoalsNotCounted()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file); var profile = new object();
                kept.Goals.Give(profile, "Ann", "a", new[] { 1, 2 }, 5);
                Check(!kept.Goals.Saved(profile, 5) && !kept.Goals.Saved(profile, 6) && kept.Goals.Waits(profile), "an older save would look the same as this one");
                Check(kept.Goals.Saved(profile, 7), "counted now");
                Check(kept.Goals.Loaded("Ann", 5) == 2, "the save from before the shift hasn't got them");
            });
        }

        static void GoalsBroken()
        {
            WithKept(file =>
            {
                Check(Had(new KeptPay(file), new object(), "Ann", "a") == "", "no file, and still paid");
                var kept = new KeptPay(file);
                kept.Earn("Ann", 1, 1, "Ann", 500);
                PayGoals(kept, new object(), "Ann", "a", 0, 1); PayGoals(kept, new object(), "Ann", "b", 1, 1, 2);
                Check(new KeptPay(file).Owed("Ann").Length == 1, "goals cost the kept pay");
                var lines = File.ReadAllLines(file);
                var good = lines.Single(l => l.StartsWith(PaidGoals.Begins + "b\t"));
                foreach (var bad in new[] { "goals\tb", good.Substring(0, good.Length - 1), good.Replace("2:3", "2:x"), good.Replace("2:3", "-2:3"), good.Replace("2:3", "1:3"), good.Replace("1:3 2:3", ""), good.Replace("\tb\t", "\t\t"), good.Replace("2:3", "2:99999999999") })
                {
                    Check(bad != good, "the test didn't break anything");
                    File.WriteAllLines(file, lines.Select(l => l == good ? bad : l).ToArray());
                    var read = new KeptPay(file);
                    Check(read.Ignored == 1, "\"" + bad + "\": " + read.Ignored + " lines ignored");
                    Check(Had(read, new object(), "Ann", "b") == "" && Had(read, new object(), "Ann", "a") == "1" && read.Owed("Ann").Length == 1, "\"" + bad + "\" cost more than its own line, or counts as paid");
                }
                File.WriteAllLines(file, lines.Concat(new[] { good }).ToArray());
                Check(new KeptPay(file).Ignored == 1, "the same ship twice");
            });
        }

        static void GoalsForget()
        {
            WithKept(file =>
            {
                var kept = new KeptPay(file); var met = 0;
                for (var i = 0; i < PaidGoals.Ships; i++) met = PayGoals(kept, new object(), "Ann", "ship " + i, met, 1);
                met = PayGoals(kept, new object(), "Ann", "ship 0", met, 2);   // that one is the newest now
                PayGoals(kept, new object(), "Ann", "one more", met, 1);
                kept = new KeptPay(file);
                Check(kept.Goals.Lines().Count() == PaidGoals.Ships, kept.Goals.Lines().Count() + " ships are remembered");
                Check(Had(kept, new object(), "Ann", "ship 0") == "1,2" && Had(kept, new object(), "Ann", "ship 1") == "" && Had(kept, new object(), "Ann", "ship 2") == "1", "the wrong one was forgotten");
            });
        }
    }
}
