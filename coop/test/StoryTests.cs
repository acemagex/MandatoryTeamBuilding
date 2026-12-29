// Where the story of a career stands, and what belongs to it, without the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("story")]
        static void StoryTests()
        {
            Test("a career that was played alone has its story where its rank is", StoryAlone);
            Test("a career that rose in somebody else's ship goes on at the first rank it passed there", StoryBehind);
            Test("whoever was always a guest goes through every rank once, in order", StoryAllRanks);
            Test("the ranks from before the game counts every shift say nothing", StoryEarlyRanks);
            Test("the story waits for Lou and the truck, as START SHIFT does", StoryWaitsForLou);
            Test("only later ranks and their shifts are hidden", StoryHides);
            Test("the union's evening comes although there are shifts of later ranks", StoryUnion);
            Test("scenes, trainings and the count of shifts belong to the story, the player's own things don't", StoryOrNot);
            Test("a guest's career takes no shift and nothing that the host's scenes count, but everything else", StoryStaysOut);
            Test("the steps are in order, and each is one of the story's", StorySteps);
            Test("the owner's career has missed nothing, so nobody asks them", StoryOwner);
            Test("what a career has missed, and not what still comes by itself", StoryMissed);
            Test("the question and the switch say it in plain words", StorySays);
            Test("an answer holds for its career, also after a crash, and a later version's lines stay", StoryNotesFile);
            Test("what was played with a friend holds for its career, and the first time counts", StoryDoneFile);
            Test("a step is over for the host by its mark, or as it starts", StoryOver);
            Test("only the next steps in a row can be skipped, and none that nobody has seen gets lost", StoryRun);
            Test("what a career missed isn't asked about when it was played with a friend", StoryMissedDone);
            Test("skipping leaves what playing would have, and then the next step comes", StoryAfter);
            Test("skipped one after the other, a career gets to the end of the story and no further", StoryAllSkipped);
            Test("the question whether to skip says it in plain words", StorySaysSkip);
            Test("which steps play for everybody, and the host tells all that their scenes ask for", StoryShared);
            Test("where the host's story stands gets to a guest unchanged, and nonsense is refused", StoryTale);
            Test("a guest's game answers as the host's would", StoryMet);
            Test("what a scene counts sets off the same here as in the host's game", StoryReacts);
            Test("a scene that is over for the host before the guest gets there still begins, for a while", StoryLate);
            Test("Industrial Action: the host's goals count here one by one, and not this player's own", StrikeGoals);
            Test("Industrial Action for somebody who comes in the middle, or whose host goes", StrikeMiddle);
            Test("the host tells it when it has changed, and again to whoever is back after a moment", StoryTellsAgain);
            Test("when the host's Hab loads again for the story, a guest's does too: after a message, over an empty bay, and with its lists gone through anew", StoryHabAgain);
            Test("no scene begins for whoever joins too late, or that the host was asked about or has skipped", StoryNotShared);
        }

        // Shifts from rank 4 on. The career has reached rank, and Lou was heard unless it says otherwise.
        static StoryBook.Career Told(int rank, bool lou, params int[] shifts)
        {
            var career = new StoryBook.Career().With("PAT_Rank02_Reached", 1).With("PAT_SkipTutorial", 1).With("PAT_CMP_Overall_ShiftTracker", 9);
            for (var r = 4; r <= rank; r++) career.With("PAT_Rank" + r.ToString("00") + "_Reached", 1);
            for (var i = 0; i < shifts.Length; i++) if (shifts[i] > 0) career.With("PAT_CMP_Rank" + (4 + i).ToString("00") + "_ShiftTracker", shifts[i]);
            return lou ? career.With("PAT_CMP_NONSEQ_ShipDoctor_VO", 1) : career;
        }
        static string Gaps(StoryBook.Career career) { return string.Join(",", career.Gaps.Select(g => g.ToString()).ToArray()); }
        static void Stands(StoryBook.Career career, int rank, string gaps, string when)
        {
            Check(career.Rank == rank, when + ": stands at " + career.Rank + " instead of " + rank);
            Check(Gaps(career) == gaps, when + ": the gaps are \"" + Gaps(career) + "\" instead of \"" + gaps + "\"");
        }

        static void StoryAlone()
        {
            Stands(new StoryBook.Career(), 0, "", "a new career");
            Stands(Told(6, false, 2, 1, 2), 0, "", "a career as the first ones were found");   // two at 4, one at 5, two at 6
            Stands(Told(7, false, 2, 1, 2), 0, "", "at a rank that it has only just reached");
            Stands(Told(20, true, Enumerable.Repeat(1, 17).ToArray()), 0, "", "at the end");
            // Only a career that can't have a gap yet loses what was said under its name.
            Check(new StoryBook.Career().Young && Told(4, false, 0).Young && !Told(5, false, 0).Young && !OwnersCareer().Young, "which careers are new");
            Check(Told(4, false, 0).Gaps.Length == 0 && Told(5, false, 0).Gaps.Length == 1, "a new career with a gap");
            Stands(Told(9, false, 1, 1, 1, 1, 1), 0, "", "rank 9, the morning after the first shift at rank 8: Lou comes as in the game");
        }

        static void StoryBehind()
        {
            Stands(Told(9, false, 2, 1, 2), 7, "7,8", "from rank 7 to 9 as a guest");
            Stands(Told(9, false, 2, 1, 2, 1), 8, "8", "after a shift of their own");
            Stands(Told(9, false, 2, 1, 2, 1, 1), 0, "", "after the second");
            Stands(Told(12, true, 1, 1, 1, 1, 1, 1, 0, 3), 10, "10", "one rank in the middle");
            Stands(Told(19, true, Enumerable.Repeat(1, 13).ToArray()), 17, "17", "past rank 17, without the shift that begins the third act");
        }

        // Their counters as they were on 26 December 2026, read from a copy.
        static StoryBook.Career OwnersCareer()
        {
            return new StoryBook.Career().With("PAT_Rank02_Reached", 1).With("PAT_Rank04_Reached", 1).With("PAT_Rank05_Reached", 1).With("PAT_Rank06_Reached", 2).With("PAT_SkipTutorial", 1)
                .With("PAT_CMP_Rank04_ShiftTracker", 2).With("PAT_CMP_Rank05_ShiftTracker", 1).With("PAT_CMP_Rank06_ShiftTracker", 2).With("PAT_CMP_Overall_ShiftTracker", 7)
                .With("PAT_CMP_04_01_LouHopes_Night_Complete", 1).With("PAT_CMP_05_01_LouUnionNewsletterSignup_Complete", 1).With("PAT_CMP_05_02_WeaverLouFriction_ScenePlayed", 1)
                .With("PAT_TUT_02_04_ReachRank3", 11).With("PAT_TUT_03_00_EnterHAB", 20).With("PAT_TUT_04_03_TethersPurchased", 1).With("PAT_TUT_05_02_TutorialStarted", 0);
        }

        static void StoryOwner()
        {
            Stands(OwnersCareer(), 0, "", "as it is");
            Check(Missed(OwnersCareer()) == "", "is asked about rank " + Missed(OwnersCareer()));
            Stands(OwnersCareer().With("PAT_Rank07_Reached", 1), 0, "", "at rank 7");
            Check(Missed(OwnersCareer().With("PAT_Rank07_Reached", 1)) == "", "is asked at rank 7");
            // So the test can fail: the next rank after that, in a friend's ship.
            Check(Missed(OwnersCareer().With("PAT_Rank07_Reached", 1).With("PAT_Rank08_Reached", 1)) == "7", "isn't asked after a rank as a guest");
        }

        static string Missed(StoryBook.Career career) { return string.Join(",", career.Missed(StoryBook.Nothing).Select(g => g.ToString()).ToArray()); }

        static void StoryMissed()
        {
            Check(Missed(Told(9, false, 2, 1, 2)) == "7,8", "ranks 7 and 8: " + Missed(Told(9, false, 2, 1, 2)));
            Check(Missed(Told(13, true, 1, 1, 1, 1, 1, 1, 1, 1)) == "", "the training of rank 12 waits: " + Missed(Told(13, true, 1, 1, 1, 1, 1, 1, 1, 1)));
            Check(Missed(Told(10, false, 1, 1, 1, 1, 1, 1)) == "8", "Lou's visit: " + Missed(Told(10, false, 1, 1, 1, 1, 1, 1)));
            // Rhodes was seen on an evening as a guest, before the mod held those back.
            var shifts = Enumerable.Repeat(1, 11).ToArray();
            Check(Missed(Told(16, true, shifts)) == "15", "Rhodes and the cutter: " + Missed(Told(16, true, shifts)));
            Check(Missed(Told(16, true, shifts).With("PAT_CMP_15_00_RhodesCutter1on1_Night_Complete", 1)) == "", "seen already");
            Check(Missed(Told(16, true, shifts).With("PAT_CMP_15_00_RhodesCutter1on1_Night_Complete", 0)) == "15", "a mark that was never set");
        }

        static string[] Asked(StoryBook.Career career, params string[] done) { return StoryWords.Ask(career, done); }

        static void StorySays()
        {
            Reads(StoryWords.Ranks(new[] { 8 }) + "/" + StoryWords.Ranks(new[] { 7, 8 }) + "/" + StoryWords.Ranks(new[] { 7, 8, 11 }) + "/" + StoryWords.Ranks(new[] { 5, 6, 7, 8 }), "rank 8/ranks 7 and 8/ranks 7, 8 and 11/ranks 5 to 8", "ranks");
            Reads(Asked(Told(9, false, 2, 1, 2))[0], "This career passed ranks 7 and 8 in other players' ships, and missed that part of the story: Lou's visit, which opens the ship doctor, and the crew going back to normal.", "two ranks");
            Reads(Asked(Told(10, true, 2, 1, 2, 1, 1))[0], "This career passed rank 9 in other players' ships, and missed that part of the story: Lou's bad mood.", "one rank");
            Reads(Asked(Told(10, false, 1, 1, 1, 1, 1, 1))[0], "Lou's visit at rank 8 never came in this career, so the ship doctor is still closed.", "only Lou");
            Check(Asked(Told(20, false))[0].Contains("ranks 4 to 17") && Asked(Told(20, false))[0].Contains("such as Kaito's trouble, which begins the last act, and Lou's visit"), "all of it: " + Asked(Told(20, false))[0]);
            Check(Asked(Told(20, false))[2].Contains("about 14 shifts") && Asked(Told(10, true, 2, 1, 2, 1, 1))[2].Contains("one shift"), "how long it takes");
            // Whatever a career has missed, there are words for it.
            for (var rank = StoryBook.First; rank <= StoryBook.Last; rank++)
            {
                var career = Told(20, true, Enumerable.Range(4, 14).Select(r => r == rank ? 0 : 1).ToArray());
                if (career.Missed(StoryBook.Nothing).Length > 0) Check(Asked(career)[0].Contains("rank " + rank + " ") && StoryWords.About(career, StoryBook.Nothing, true).Length > 80 && StoryWords.About(career, StoryBook.Nothing, false) != StoryWords.About(career, StoryBook.Nothing, true), "rank " + rank);
                else Check(rank == 12, "nothing missed at rank " + rank);
            }
        }

        static void StoryNotesFile()
        {
            WithKept(file =>
            {
                var notes = new StoryNotes(file);
                Check(notes.Back("Ann") == null, "has an answer from nowhere");
                notes.Say("Ann \t\u00e9%", true); notes.Say("Bob", false); notes.Say("", true); notes.Save();
                var again = new StoryNotes(file);
                Check(again.Back("Ann \t\u00e9%") == true && again.Back("Bob") == false && again.Back("Ann") == null && again.Back("") == null, "changed on the way");
                Check(!File.Exists(file + ".tmp"), "left a half-made file");
                again.Say("Bob", true); again.Save();
                Check(new StoryNotes(file).Back("Bob") == true && File.ReadAllLines(file).Length == 3, "a second answer for the same career");
                // What this version doesn't know, and a line that was cut short.
                File.AppendAllText(file, "due\tBob\t13_01\t2027-01-03\t.\r\nback\tCarl\tye");
                again = new StoryNotes(file); again.Say("Bob", false); again.Save();
                var lines = File.ReadAllLines(file);
                Check(lines.Contains("due\tBob\t13_01\t2027-01-03\t.") && lines.Contains("back\tCarl\tye") && again.Back("Carl") == null && new StoryNotes(file).Back("Bob") == false, "lost a line: " + string.Join("/", lines));
                // Stopped between writing the new file and putting it in place.
                File.Move(file, file + ".tmp");
                again = new StoryNotes(file);
                Check(again.Back("Bob") == false, "the half-made file wasn't used");
                // Bob was deleted, and there is a new one.
                Check(again.Unsay("Bob") && !again.Unsay("Bob") && !again.Unsay("Dora"), "an answer that was or wasn't there"); again.Save();
                again = new StoryNotes(file);
                Check(again.Back("Bob") == null && again.Back("Ann \t\u00e9%") == true && File.ReadAllLines(file).Contains("due\tBob\t13_01\t2027-01-03\t."), "the old answer still holds, or more went with it");
            });
        }

        // ---- Played with a friend

        static StoryStep StepOf(string note) { var step = StoryBook.Steps.FirstOrDefault(s => s.Note == note); Check(step != null, "no step called " + note); return step; }
        static string Notes(IEnumerable<StoryStep> steps) { return string.Join(",", steps.Select(s => s.Note).ToArray()); }
        static string RunOf(StoryBook.Career career, bool back, params string[] done) { return Notes(career.Run(done, back)); }
        static string[] AllNotes() { return StoryBook.Steps.Where(s => s.CanSkip).Select(s => s.Note).Distinct().ToArray(); }

        static void StoryDoneFile()
        {
            WithKept(file =>
            {
                var notes = new StoryNotes(file); var lou = StepOf("08_01_LouSpaceTruck_DAY_HABOnly"); var strike = StoryBook.Steps.First(s => s.Marks == StoryBook.Goals);
                Check(notes.Done("Ann").Count == 0, "knows steps from nowhere");
                Check(notes.Add("Ann \t%", lou, new StoryDone { Date = "2026-12-27", With = "Bo\tb" }) && notes.Add("Ann \t%", strike, new StoryDone { Date = "2026-12-28", With = "", Failed = 2 }), "wasn't noted");
                Check(!notes.Add("Ann \t%", lou, new StoryDone { Date = "2027-01-01", With = "Carl" }), "the second time counts");
                Check(!notes.Add("", lou, new StoryDone()) && !notes.Add("Ann", StoryBook.Steps.First(s => s.Ends), new StoryDone()) && !notes.Add("Ann", StoryBook.Steps[0], new StoryDone()), "notes what can't be skipped");
                notes.Say("Ann \t%", true); notes.Save();
                var again = new StoryNotes(file); var done = again.Done("Ann \t%");
                Check(done.Count == 2 && done[lou.Note].Date == "2026-12-27" && done[lou.Note].With == "Bo\tb" && done[lou.Note].Failed == 0 && done[strike.Note].Failed == 2 && done[strike.Note].With == "", "changed on the way");
                Check(again.Back("Ann \t%") == true && again.Done("Ann").Count == 0, "mixed up with the answers, or with another career");
                again.Forget("Ann \t%", lou); again.Forget("Nobody", lou); again.Save();
                Check(new StoryNotes(file).Done("Ann \t%").Keys.Single() == strike.Note, "didn't forget it");
                // A step that this version doesn't know, more goals than there are, and a line that was cut short.
                var odd = new[] { "done\tBob\t99_01_Later\t2027-01-03\tAnn\t0\t.", "done\tBob\t" + strike.Note + "\t2027-01-03\tAnn\t6\t.", "done\tBob\t" + lou.Note + "\t2027-01-03\tAn" };
                File.AppendAllText(file, string.Join("\r\n", odd));
                again = new StoryNotes(file); again.Save();
                Check(again.Done("Bob").Count == 0 && odd.All(l => File.ReadAllLines(file).Contains(l)), "took or lost a line that makes no sense");
            });
        }

        static void StoryOver()
        {
            Check(StoryBook.OverWith("PAT_CMP_NONSEQ_ShipDoctor_VO", 1).Rank == 8 && StoryBook.OverWith("PAT_CMP_NONSEQ_ShipDoctor_VO", 0) == null, "Lou's visit");
            Check(StoryBook.OverWith("PAT_CMP_A3_SC07_Goal_CompletionTracker", 4) == null && StoryBook.OverWith("PAT_CMP_A3_SC07_Goal_CompletionTracker", 5).Note == "CMP_A3_SC07_IndustrialAction_VO", "Industrial Action ends with its fifth goal");
            // The union comes twice: the messages at work, and the evening after it.
            Check(StoryBook.OverOnce("PATCon_05_01_Night", true).Note == "05_01_Messages" && StoryBook.OverOnce("PATCon_05_01_Night", false) == null, "the messages are over at once, and the evening isn't");
            Check(StoryBook.OverWith("PAT_CMP_05_01_LouUnionNewsletterSignup_Complete", 1).Note == "05_01_Night", "the evening has its mark");
            Check(StoryBook.OverOnce("PATCon_07_01_ReturnToNormal", true) != null && StoryBook.OverOnce("PATCon_07_01_ReturnToNormal", false) == null && StoryBook.OverOnce("PATCon_08_00_WeaverSpaceTruck_DAY", false) != null, "only in its own place");
            foreach (var step in StoryBook.Steps)
            {
                var over = step.Mark == null ? StoryBook.OverOnce(step.Asks, step.Place == StoryPlace.Bay) : StoryBook.OverWith(step.Mark, step.Marks) ?? StoryBook.OverOnce(step.Asks, step.Place == StoryPlace.Bay);
                Check(step.CanSkip ? over != null : over == null, step.Asks + (step.CanSkip ? " is never over" : " can't be skipped, and is told"));
                if (!step.CanSkip) continue;
                var told = StepOver.From(new StepOver { Step = (byte)Array.IndexOf(StoryBook.Steps, step), Failed = (byte)(step.Marks == StoryBook.Goals ? 3 : 0) }.ToBytes());
                Check(told.Which == step && told.Failed == (step.Marks == StoryBook.Goals ? 3 : 0), step.Asks + " changed on the way");
            }
            for (var i = 0; i < 256; i++)
                if (i >= StoryBook.Steps.Length || !StoryBook.Steps[i].CanSkip) { var refused = false; try { StepOver.From(new[] { (byte)i, (byte)0 }); } catch (InvalidDataException) { refused = true; } Check(refused, "step " + i + " is let in"); }
        }

        static void StoryRun()
        {
            // Rank 8 with no shift yet: Weaver, Kaito, Lou.
            var career = Told(8, false, 1, 1, 1, 1);
            Reads(RunOf(career, false, "08_00_WeaverSpaceTruck_DAY", "08_01_KaitoOnEdge_BAYOnly", "08_01_LouSpaceTruck_DAY_HABOnly"), "08_00_WeaverSpaceTruck_DAY,08_01_KaitoOnEdge_BAYOnly,08_01_LouSpaceTruck_DAY_HABOnly", "all of rank 8");
            Reads(RunOf(career, false, "08_01_KaitoOnEdge_BAYOnly", "08_01_LouSpaceTruck_DAY_HABOnly"), "", "Weaver comes first, whom nobody has seen");
            // Weaver's talk is over with the first counted shift, and that would end Kaito's call too.
            Reads(RunOf(career, false, "08_00_WeaverSpaceTruck_DAY"), "", "skipping Weaver alone would lose Kaito");
            Reads(RunOf(career, false, "08_00_WeaverSpaceTruck_DAY", "08_01_KaitoOnEdge_BAYOnly"), "08_00_WeaverSpaceTruck_DAY,08_01_KaitoOnEdge_BAYOnly", "Lou still comes after these");
            Reads(RunOf(career, false, "09_01_LouAnnoyed"), "", "a later rank isn't there yet");
            Reads(RunOf(career, false), "", "nothing was played with a friend");
            // Ranks that were passed in somebody else's ship.
            Reads(RunOf(Told(9, false, 1, 1, 1), true, "07_01_ReturnToNormal"), "", "the union's evening comes back before it, and nobody has seen that");
            var gap = Told(9, false, 1, 1, 1).With("PAT_CMP_05_01_LouUnionNewsletterSignup_Complete", 1);
            Reads(RunOf(gap, true, "07_01_ReturnToNormal"), "07_01_ReturnToNormal", "the first of what comes back");
            Reads(RunOf(gap, false, "07_01_ReturnToNormal", "09_01_LouAnnoyed"), "07_01_ReturnToNormal,09_01_LouAnnoyed", "rank 8 doesn't come back, so it doesn't stand between them");
            Reads(RunOf(gap, true, "07_01_ReturnToNormal", "09_01_LouAnnoyed"), "07_01_ReturnToNormal", "rank 8 comes back, so it does");
            // The third act: each step waits for the one before it.
            var last = Told(19, true, Enumerable.Repeat(3, 14).ToArray());   // after one shift at rank 11 its evening would still come
            foreach (var step in StoryBook.Steps.Where(s => s.Rank == 17)) last.With(step.Mark, 1);
            Reads(RunOf(last, false, "CMP_A3_SC01_CrewInDisarray", "CMP_A3_SC02_KaitoConfesses_NIGHT", "CMP_A3_SC05_CrewUnites_NIGHT"), "CMP_A3_SC01_CrewInDisarray,CMP_A3_SC02_KaitoConfesses_NIGHT", "the third act up to what is new");
            Reads(RunOf(OwnersCareer(), false, AllNotes()), "", "the owner's career, whatever is noted: rank 6 is over");
        }

        static void StoryMissedDone()
        {
            var career = Told(9, false, 2, 1, 2);
            Func<string[], string> missed = done => string.Join(",", career.Missed(done).Select(r => r.ToString()).ToArray());
            Reads(missed(new[] { "07_01_ReturnToNormal" }), "8", "rank 7 was played with a friend");
            Reads(missed(new[] { "08_01_LouSpaceTruck_DAY_HABOnly" }), "7,8", "not all of rank 8");
            Reads(missed(new[] { "07_01_ReturnToNormal", "08_00_WeaverSpaceTruck_DAY", "08_01_KaitoOnEdge_BAYOnly", "08_01_LouSpaceTruck_DAY_HABOnly" }), "", "all of both");
            Reads(Asked(career, "07_01_ReturnToNormal")[0], "This career passed rank 8 in other players' ships, and missed that part of the story: Lou's visit, which opens the ship doctor.", "asks only about rank 8");
        }

        static string Counted(KeyValuePair<string, int>[] all) { return string.Join(",", all.Select(c => c.Key + " " + c.Value).OrderBy(c => c, StringComparer.Ordinal).ToArray()); }

        static void StoryAfter()
        {
            var career = Told(8, false, 1, 1, 1, 1); var run = career.Run(new[] { "08_00_WeaverSpaceTruck_DAY", "08_01_KaitoOnEdge_BAYOnly", "08_01_LouSpaceTruck_DAY_HABOnly" }, false);
            Reads(Counted(career.After(run, 0)), "PAT_CMP_NONSEQ_ShipDoctorUnlocked 1,PAT_CMP_NONSEQ_ShipDoctor_VO 1,PAT_CMP_Rank08_ShiftTracker 1", "rank 8, with the ship doctor");
            Reads(string.Join(",", run.SelectMany(s => s.Sends).ToArray()), "NARCON_Message_Union_LouInterview", "its message");
            // A rank that was passed over needs its shift, or the story would stand there again.
            var gap = Told(9, true, 1, 1, 1, 0, 1).With("PAT_CMP_05_01_LouUnionNewsletterSignup_Complete", 1);
            Reads(Counted(gap.After(gap.Run(new[] { "07_01_ReturnToNormal" }, true), 0)), "PAT_CMP_Rank07_ShiftTracker 1", "a gap");
            var strike = StoryBook.Steps.Where(s => s.Marks == StoryBook.Goals).ToArray(); var end = Told(20, true, Enumerable.Repeat(1, 14).ToArray());
            Func<int, string> goals = failed => Counted(end.After(strike, failed).Where(c => c.Key.Contains("_Goal_")).ToArray());
            Reads(goals(2), "PAT_CMP_A3_SC07_Goal_CompletionTracker 5,PAT_CMP_A3_SC07_Goal_Failed 2,PAT_CMP_A3_SC07_Goal_Passed 3", "as it went");
            Reads(goals(0), "PAT_CMP_A3_SC07_Goal_CompletionTracker 5,PAT_CMP_A3_SC07_Goal_Failed -1,PAT_CMP_A3_SC07_Goal_Passed 5", "none failed, so what is left of a try of their own goes");
            Reads(goals(5), "PAT_CMP_A3_SC07_Goal_CompletionTracker 5,PAT_CMP_A3_SC07_Goal_Failed 5,PAT_CMP_A3_SC07_Goal_Passed -1", "all failed");
            foreach (var step in StoryBook.Steps.Where(s => s.CanSkip)) foreach (var name in step.Leaves) Check(name.StartsWith("PAT_") && step.Sends.All(m => m.StartsWith("NARCON_Message_")), step.Note + " leaves " + name);
        }

        // A career at a rank with nothing seen, and every step noted: whatever is skipped is over then, and nothing is offered twice.
        static void StoryAllSkipped()
        {
            foreach (var trained in new[] { false, true })
                for (var rank = StoryBook.First; rank <= 20; rank++)
                    foreach (var shifts in new[] { 0, 1 })
                    {
                        var counts = new Dictionary<string, int> { { "PAT_Rank02_Reached", 1 } };
                        if (!trained) counts["PAT_SkipTutorial"] = 1;
                        for (var r = 4; r <= rank; r++) { counts["PAT_Rank" + r.ToString("00") + "_Reached"] = 1; if (r < rank && shifts > 0 && r <= StoryBook.Last) counts["PAT_CMP_Rank" + r.ToString("00") + "_ShiftTracker"] = shifts; }
                        Func<StoryBook.Career> now = () => { var made = new StoryBook.Career(); foreach (var one in counts) made.With(one.Key, one.Value); return made; };
                        var where = "rank " + rank + ", " + shifts + " shifts, trained " + trained; var career = now(); var run = career.Run(AllNotes(), true);
                        Check(run.Length > 0 || (rank < StoryBook.Last && shifts > 0), where + ": nothing to skip");
                        foreach (var one in career.After(run, 1)) { int had; Check(!counts.TryGetValue(one.Key, out had) || one.Value >= had, where + ": " + one.Key + " goes down"); counts[one.Key] = one.Value; }
                        career = now();
                        foreach (var step in run) Check(career.Has(step), where + ": " + step.Note + " isn't over after it was skipped");
                        Check(career.Run(AllNotes(), true).Length == 0, where + ": is offered again: " + RunOf(career, true, AllNotes()));
                        Check(career.Missed(StoryBook.Nothing).Length == 0 && career.Rank == 0, where + ": the story still stands at " + career.Rank);
                        foreach (var step in StoryBook.Steps.Where(s => s.Ends)) Check(!career.Has(step), where + ": the end of the story was skipped");
                    }
        }

        static void StorySaysSkip()
        {
            foreach (var note in AllNotes()) Check(StoryWords.Of(StepOf(note)) != note, "no words for " + note);
            var career = Told(8, false, 1, 1, 1, 1); var done = new Dictionary<string, StoryDone>();
            foreach (var note in new[] { "08_00_WeaverSpaceTruck_DAY", "08_01_KaitoOnEdge_BAYOnly", "08_01_LouSpaceTruck_DAY_HABOnly" }) done[note] = new StoryDone { With = "Bob" };
            var asks = StoryWords.AskSkip(career.Run(done.Keys, false), done, false);
            Reads(asks[0], "You've played the next part of this career's story with Bob: Weaver on the truck, Kaito on edge and Lou's visit.", "three steps");
            Check(!asks.Any(l => l.Contains("training") || l.Contains("Industrial")) && asks.Any(l => l.StartsWith("SKIP: ")) && asks.Last().StartsWith("PLAY: it comes as usual"), "says too much: " + string.Join("/", asks));
            Check(StoryWords.AskSkip(career.Run(done.Keys, false), done, true).Last().Contains("everything else that this career has missed"), "PLAY brings all of it back");
            done["08_01_KaitoOnEdge_BAYOnly"].With = "<b>Ann";
            Check(StoryWords.AskSkip(career.Run(done.Keys, false), done, false)[0].Contains("with Bob and bAnn: "), "a name with signs in it: " + StoryWords.AskSkip(career.Run(done.Keys, false), done, false)[0]);
            foreach (var note in AllNotes()) done[note] = new StoryDone { With = " ", Failed = note.Contains("SC07") ? 2 : 0 };
            var all = StoryWords.AskSkip(StoryBook.Steps.Where(s => s.CanSkip).ToArray(), done, false);
            Reads(all[0], "You've played the next part of this career's story with a friend: the training with tethers, meeting the crew and " + (AllNotes().Length - 2) + " more steps.", "all of them");
            Check(all.Any(l => l.Contains("5 trainings")) && all.Any(l => l.Contains("3 of 5 goals met")), "trainings and goals: " + string.Join("/", all));
        }

        static void StoryAllRanks()
        {
            var shifts = new int[14]; var went = new List<int>(); var lou = false;
            for (var day = 0; day < 40; day++)
            {
                var rank = Told(20, lou, shifts).Rank;
                if (rank == 0) break;
                went.Add(rank);
                shifts[rank - 4]++;
                lou |= rank == 8;   // the morning after it
            }
            Check(string.Join(",", went.Select(r => r.ToString()).ToArray()) == "4,5,6,7,8,9,10,11,12,13,14,15,16,17", "went through " + string.Join(",", went.Select(r => r.ToString()).ToArray()));
        }

        static void StoryEarlyRanks()
        {
            Stands(new StoryBook.Career().With("PAT_Rank02_Reached", 1).With("PAT_TUT_02_04_ReachRank3", 1), 0, "", "rank 3");
            Stands(Told(4, false), 0, "", "rank 4 without a shift anywhere: begun past rank 2, or on a ship that was in the bay already");
            Stands(Told(5, false), 4, "4", "rank 5 without a shift at 4");
            Stands(Told(20, true, Enumerable.Repeat(1, 14).ToArray()), 0, "", "nothing comes at rank 18 or later");
        }

        // START SHIFT is off from the first shift at rank 8 until Lou was heard, but the talks of ranks 11, 14 and 16 come before Lou's.
        static void StoryWaitsForLou()
        {
            Stands(Told(16, false, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1), 8, "", "not heard, and rank 16 has a talk each morning");
            Stands(Told(16, true, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1), 0, "", "heard");
            Stands(Told(16, false, 1, 1, 1, 1, 2, 1, 1, 1, 1, 1, 1, 1), 0, "", "two shifts at rank 8: the game takes the visit for over");
            Stands(Told(16, false, 1, 1, 1, 1, 1, 0, 1, 1, 1, 1, 1, 1), 9, "9", "rank 9 is next, which has no talk in the morning");
            Stands(Told(16, false, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1), 4, "4", "an earlier rank comes first");
        }

        static void StoryHides()
        {
            const string any = "PATCon_08_01_LouSpaceTruck_DAY_HABOnly";
            Check(StoryBook.Hides(any, "PAT_Rank09_Reached", 8), "the next rank");
            Check(!StoryBook.Hides(any, "PAT_Rank08_Reached", 8), "its own rank");
            Check(StoryBook.Hides(any, "PAT_CMP_Rank10_ShiftTracker", 8), "shifts of a later rank");
            Check(!StoryBook.Hides(any, "PAT_CMP_Rank08_ShiftTracker", 8), "its own shifts");
            Check(!StoryBook.Hides(any, "PAT_Rank20_Reached", 0) && !StoryBook.Hides(any, "PAT_CMP_Rank20_ShiftTracker", 0), "nothing is missing");
            foreach (var other in new[] { "PAT_CMP_NONSEQ_ShipDoctor_VO", "PAT_TUT_10_01_ReactorClassIITutorial_Complete", "PAT_CMP_Overall_ShiftTracker", "PAT_SkipTutorial", "PAT_Rank9_Reached", "PAT_Rank099_Reached", "", null })
                Check(!StoryBook.Hides(any, other, 4), "hides " + other);
        }

        static void StoryUnion()
        {
            const string union = "PATCon_05_01_Night";
            foreach (var rank in new[] { 0, 5, 9 }) Check(StoryBook.Hides(union, "PAT_CMP_Rank06_ShiftTracker", rank), "the story stands at " + rank);
            Check(!StoryBook.Hides(union, "PAT_CMP_Rank05_ShiftTracker", 0), "its own shifts");
            Check(!StoryBook.Hides(union, "PAT_Rank06_Reached", 0), "the rank itself doesn't matter to it");
            Check(!StoryBook.Hides("PATCon_06_01_UnionNewsletter", "PAT_CMP_Rank06_ShiftTracker", 0), "another step");
        }

        static void StoryOrNot()
        {
            foreach (var yes in new[] {
                "PATCon_01_18_EnterHab", "PATCon_03_00_ EnterHab", "PATCon_04_01_Tethers_EnterEquipmentScreen", "PATCon_05_00_Reactor_TutCompleteCheck", "PATCon_08_01_LouShipDoctorIntro",
                "PATCon_08_01_LouShipDoctorIntro_Complete", "PATCon_10_01_Reactor2_OnReactorPull_None", "PATCon_17_X2_LynxUnionClampdown", "PATCon_ShiftTracker_Rank_03_ContinueOnly",
                "PATCon_ShiftTracker_Rank_17", "PATCon_NonSeq_Rank_05_08", "PATCon_NonSeq_Rank_16Onwards", "PATCon_CMP_A3_NonSeq_Ph01", "PATCon_CMP_A3_SC04_LouMessagePrompt_BlockStartShift",
                "PATCon_CMP_A3_SC04_PostFullOnDespair_ShiftTracker", "PATCon_CMP_A3_SC07_IndustrialAction_Goal05_Complete", "PATCon_CMP_A3_SC11.XX_TheWayOut_GlobalStartShiftBtn_Hide",
                "PATCon_CMP_A3_SC13.02_PutSuitOn" })
                Check(StoryBook.IsStory(yes), yes + " isn't taken for the story");
            foreach (var no in new[] {
                "PATCon_BlockEquipmentButton", "PATCon_ShipDoctor_Block", "PATCon_SpaceTruck_OutsideHabWindow_Show", "PATCon_SpaceTruckKeys_Controller_PreCollectKey", "PATCon_KioskController",
                "PATCon_ContractStatusMenu_Block", "PATCon_DataRecoveryMenu_Unlocked", "Demo_Charge_Unlocked_PATConditionAsset", "PATCon_SkipTutorial", "PATCon_TetherPurchased",
                "PATCon_Railgate_Unblock", "PATCon_NonSeq_DemoCharge_Tooltip", "PATCon_NonSeq_LouDataDrive", "PATCon_NonSeq_SpaceTruckPartCollected_1stVO", "PATCon_ResourceVO_WeaverO2Warning",
                "PATCon_PlayerRespawnVO_FirstDeath", "PATCon_AINodeSeenVO", "PATCon_GhostShipSeenVO_1st", "PATCon_CMP_A3_SC01_Weaver_NotMuted", "PATCon_CMP_A3_SC01_UnMute_Weaver",
                "PATCon_CMP_A3_SC07_IA_BlockDemoChargeVO_Placed", "PATCon_04_02_Tethers_TethersPurchasedVO_SkipTutorialCheck", "PATCon_TUT_01_01_Tooltip", "PATCon_", "", null })
                Check(!StoryBook.IsStory(no), no + " is taken for the story");
        }

        static void StoryStaysOut()
        {
            foreach (var yes in new[] { "PAT_CMP_Rank04_ShiftTracker", "PAT_CMP_Rank20_ShiftTracker", "PAT_CMP_Overall_ShiftTracker", "PAT_CMP_A3_SC04_PostFullOnDespair_ShiftTracker",
                "PAT_CMP_A3_SC07_Goal_Passed", "PAT_CMP_A3_SC07_Goal_CompletionTracker", "PAT_CMP_A3_SC07_Triggered", "PAT_CMP_13_01_CrewCommiserates_Night_Complete", "PAT_CMP_NONSEQ_ShipDoctor_VO",
                "PAT_CMP_NONSEQ_ShipDoctorUnlocked", "PAT_STICKERS_BeerDialogue", StoryBook.Silent })
                Check(StoryBook.StaysOut(yes), yes + " gets into a guest's career");
            // A guest at rank 4 can buy tethers in the host's Hab. Without that mark START SHIFT would stay off at home.
            foreach (var no in new[] { "PAT_Rank09_Reached", "PAT_TUT_04_02_PurchaseTethers", "PAT_TUT_04_03_TethersPurchased", "PAT_TUT_NONSEQ_DataDrive", "PAT_CMP_NONSEQ_SpaceTruckPart_VO", "PAT_ShiftEnded", "PAT_CMP_", "", null })
                Check(!StoryBook.StaysOut(no), no + " doesn't get into a guest's career");
        }

        // ---- The host's scenes for everybody

        static HostStory Tale(string note, bool work = false) { return Tale(StoryBook.Before(StepOf(note)), work); }
        static HostStory Tale(Dictionary<string, int> counts, bool work = false)
        {
            var tale = new HostStory { Work = work };
            foreach (var one in counts) if (StoryBook.IsTold(one.Key)) tale.Counts[one.Key] = one.Value;
            return HostStory.From(tale.ToBytes());
        }
        static HostStory After(string note, bool work = false)   // the same, once that step is over
        {
            var step = StepOf(note); var counts = StoryBook.Before(step); counts[step.Mark] = step.Marks;
            return Tale(counts, work);
        }
        static bool Is(SharedStory shared, string counter, int times = 1) { return shared.Met(null, counter, false, times, true); }

        static void StoryShared()
        {
            var not = Notes(StoryBook.Steps.Where(s => s.CanSkip && !s.Shared));
            Reads(not, "04_00_Tethers_IntroVO,05_00_Reactor_IntroVO,06_00_Pressurization_IntroVO,08_01_LouSpaceTruck_DAY_HABOnly,10_00_Reactor2_IntroVO,12_00_PowerGen_IntroVO,CMP_A3_SC04_LouMessagePrompt", "the trainings, Lou's visit and Lou's message don't play for a guest");
            Check(StoryBook.Steps.Where(s => s.Shared).All(s => StoryBook.SharedBy(s.Asks, s.Place == StoryPlace.Bay) == s), "a step isn't found by its condition");
            Check(StoryBook.SharedBy("PATCon_07_01_ReturnToNormal", false) == null && StoryBook.SharedBy("PATCon_08_01_LouShipDoctorIntro", false) == null && StoryBook.SharedBy(null, false) == null, "starts something in the wrong place, or that isn't a step");
            Check(StoryBook.Told.Length < 256 && StoryBook.Told.All(n => n.StartsWith("PAT_") && n.Length > 6), "a counter without a name, or too many for a byte");
            foreach (var step in StoryBook.Steps.Where(s => s.Shared))
                Check((step.Mark == null || StoryBook.IsTold(step.Mark)) && (step.Rank == 0 || StoryBook.IsTold("PAT_CMP_Rank" + step.Rank.ToString("00") + "_ShiftTracker")), "nobody hears of " + step.Asks);
            Check(StoryBook.EndsShared("PAT_CMP_13_01_CrewCommiserates_Night_Complete") && !StoryBook.EndsShared("PAT_CMP_NONSEQ_ShipDoctor_VO") && !StoryBook.EndsShared("PAT_CMP_NONSEQ_ShipDoctorUnlocked") && !StoryBook.EndsShared("PAT_TUT_10_01_ReactorClassIITutorial_Complete"), "what ends a scene");
            Check(StoryBook.Sends("NARCON_Message_Union_LouInterview") && !StoryBook.Sends("NARCON_Message_Other") && !StoryBook.Sends(null), "whose messages these are");
        }

        static void StoryTale()
        {
            var tale = new HostStory { Work = true, Back = true, Rank = 9, Held = new byte[] { 4, 40 } };
            for (var i = 0; i < StoryBook.Told.Length; i++) tale.Counts[StoryBook.Told[i]] = i * 1000;
            var there = HostStory.From(tale.ToBytes());
            Check(there.Work && there.Back && there.Rank == 9 && there.Held.SequenceEqual(tale.Held) && there.Counts.Count == StoryBook.Told.Length && there.Counts.All(c => tale.Counts[c.Key] == c.Value), "changed on the way");
            // The same story in another order gives the same bytes, or it would go out every second.
            var turned = new HostStory { Work = true, Back = true, Rank = 9, Held = tale.Held };
            foreach (var one in tale.Counts.Reverse()) turned.Counts[one.Key] = one.Value;
            Check(turned.ToBytes().SequenceEqual(tale.ToBytes()), "the order of the counters gets into the bytes");
            foreach (var bad in new[] {
                new byte[] { 4, 0, 0, 0 }, new byte[] { 0, 5, 0, 0 }, new byte[] { 2, 18, 0, 0 }, new byte[] { 0, 0, 1, 200, 0 }, new byte[] { 0, 0, 0, 1, 255, 1, 0, 0, 0 },
                new byte[] { 0, 0, 0, 1, 0, 255, 255, 255, 255 }, new byte[] { 0, 0, 0, 2, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0 }, new byte[] { 0, 0, 0 }, new byte[0] })
            {
                var refused = false;
                try { HostStory.From(bad); } catch (InvalidDataException) { refused = true; }
                Check(refused, "took " + BitConverter.ToString(bad));
            }
        }

        static void StoryMet()
        {
            var shared = new SharedStory();
            Check(!shared.Known && !shared.Met(null, "PAT_Rank04_Reached", true, 0, false) && !shared.Plays(StepOf("13_01_CrewCommiserates_NIGHT"), 0), "knows something from nowhere");
            var tale = Tale("13_01_CrewCommiserates_NIGHT"); tale.Counts["PAT_CMP_Rank12_ShiftTracker"] = 3; tale.Counts[StoryBook.Silent] = 0;
            shared.Take(tale, 0);
            const string shifts = "PAT_CMP_Rank12_ShiftTracker";
            Check(shared.Met("x", shifts, true, 0, false) && shared.Met("x", shifts, false, 3, false) && shared.Met("x", shifts, false, 2, true) && !shared.Met("x", shifts, false, 2, false) && !shared.Met("x", shifts, false, 4, true), "doesn't count as the game does");
            Check(shared.Met("x", StoryBook.Silent, true, 0, false) && !shared.Met("x", StoryBook.Silent, false, 1, false), "a counter that went back to 0 is still there");
            Check(Is(shared, "PAT_Rank13_Reached") && Is(shared, "PAT_CMP_Rank13_ShiftTracker") && !Is(shared, "PAT_CMP_13_01_CrewCommiserates_Night_Complete") && !Is(shared, "PAT_Rank14_Reached"), "13_01 isn't due");
            Check(shared.Plays(StepOf("13_01_CrewCommiserates_NIGHT"), 5), "the evening may not begin");
            // A host whose missed steps come back: their game hides the later ranks from the story, so the guest's does too.
            tale.Back = true; tale.Rank = 7; shared.Take(HostStory.From(tale.ToBytes()), 1);
            Check(Is(shared, "PAT_Rank07_Reached") && !Is(shared, "PAT_Rank08_Reached") && !Is(shared, shifts), "the host's story stands at rank 7, and here it doesn't");
            shared.Forget();
            Check(!shared.Known && !Is(shared, "PAT_Rank07_Reached"), "didn't forget it");
        }

        static void StoryReacts()
        {
            Check(StoryHeard.Starts(1, 1, false) && !StoryHeard.Starts(2, 1, false) && StoryHeard.Starts(2, 1, true) && !StoryHeard.Starts(2, 3, true), "what waits for a counter");
            var once = new[] { true, true, true }; var always = new[] { false, false };
            Check(StoryHeard.Sounds(1, new int[0], new bool[0]) == -1 && StoryHeard.Sounds(2, new[] { 2, 3, 4 }, once) == 0 && StoryHeard.Sounds(4, new[] { 2, 3, 4 }, once) == 2 && StoryHeard.Sounds(5, new[] { 2, 3, 4 }, once) == -1, "a speech for each time");
            Check(StoryHeard.Sounds(0, new[] { 0, 2 }, always) == 0 && StoryHeard.Sounds(7, new[] { 0, 2 }, always) == 1 && StoryHeard.Sounds(7, new[] { 2, 0 }, always) == 0, "the one for the highest number");
            var heard = new StoryHeard(); int times;
            Check(!heard.Has("PAT_a", out times), "has heard something"); heard.Put("PAT_a", 2); Check(heard.Has("PAT_a", out times) && times == 2, "has lost it");
            heard.Forget(); Check(!heard.Has("PAT_a", out times), "still has it in the next Hab");
        }

        static void StoryLate()
        {
            const string note = "13_01_CrewCommiserates_NIGHT", mark = "PAT_CMP_13_01_CrewCommiserates_Night_Complete";
            var step = StepOf(note);
            // The host has seen it to its end while this player was still on the end screen.
            var shared = new SharedStory(); shared.Here(false, true, 0); shared.Take(Tale(note), 0); shared.Take(After(note), 40);
            shared.Here(true, false, 70);
            Check(shared.Plays(step, 70) && !Is(shared, mark), "the evening is lost for whoever comes home later");
            shared.Here(true, false, 71);
            Check(Is(shared, mark), "it is still due after its list was gone through, so a second one would play");
            // The same, but much later.
            shared = new SharedStory(); shared.Here(false, true, 0); shared.Take(Tale(note), 0); shared.Take(After(note), 40);
            shared.Here(true, false, 40 + SharedStory.Late + 1);
            Check(Is(shared, mark), "it begins minutes later");
            // This player was first: seen here, and then it is over for the host.
            shared = new SharedStory(); shared.Here(false, true, 0); shared.Take(Tale(note), 0); shared.Here(true, false, 10);
            Check(shared.Plays(step, 10), "doesn't begin for whoever is first"); shared.Take(After(note), 50);
            Check(Is(shared, mark), "would begin once more");
            // The next evening counts anew.
            shared.Here(false, true, 100); shared.Take(Tale("16_01_LouResolveWaning_NIGHT"), 200); shared.Take(After("16_01_LouResolveWaning_NIGHT"), 240);
            Check(!Is(shared, "PAT_CMP_16_01_LouResolveWaning_Complete") && Is(shared, mark), "the next evening is lost");
            // A call at work. The host was faster, and it is over there.
            const string call = "17_01_KaitoScrewUpWarning"; var kaito = StepOf(call);
            shared = new SharedStory(); shared.Here(true, false, 0); shared.Take(Tale(call), 0); shared.Take(Tale(call, true), 20); shared.Take(After(call, true), 60);
            Check(shared.Plays(kaito, 65) && !Is(shared, kaito.Mark), "the call is lost for whoever loads the ship more slowly");
            shared.Here(false, true, 66);
            Check(Is(shared, kaito.Mark), "the call is still due");
        }

        // The host in the middle of Industrial Action.
        static HostStory OnStrike(int passed, int failed, bool begun = true, bool over = false)
        {
            var tale = Tale("CMP_A3_SC07_IndustrialAction_VO", true);
            if (begun) tale.Counts[Strike.Begun] = 1;
            if (over) tale.Counts[Strike.TalkOver] = 1;
            if (passed > 0) tale.Counts[Strike.Passed] = passed;
            if (failed > 0) tale.Counts[Strike.Failed] = failed;
            if (passed + failed > 0) tale.Counts[StoryBook.StrikeCounter + "Goal_CompletionTracker"] = passed + failed;
            return HostStory.From(tale.ToBytes());
        }
        static string Rings(Strike strike, HostStory host, double now) { return string.Join(",", strike.Next(host, now).Select(n => n.Replace(StoryBook.StrikeCounter, "")).ToArray()); }

        static void StrikeGoals()
        {
            const string counter = StoryBook.StrikeCounter;
            Check(StoryBook.IsStrike(Strike.Begun) && StoryBook.IsStrike(counter + "Suit_Off") && !StoryBook.IsStrike(StoryBook.StrikeSeen) && !StoryBook.IsStrike(null), "which counters are its own");
            Check(StoryBook.AsksStrike("PATCon_CMP_A3_SC07_IndustrialAction_Goal03_Complete") && StoryBook.AsksStrike("PATCon_CMP_A3_SC07_IndustrialAction_RF") && !StoryBook.AsksStrike(StoryBook.StrikeAsks) && !StoryBook.AsksStrike("PATCon_CMP_A3_SC07_IA_BlockDemoChargeVO_Placed"), "which conditions are asked during it");
            // This player's game is a little faster: it starts the talk before the host's has.
            var heard = new StoryHeard(); var strike = new Strike(heard);
            Check(Rings(strike, OnStrike(0, 0, false), 0) == "" && !strike.On && !strike.Takes(counter + "Suit_Off", false) && !strike.KeepsOut(Strike.RailGate), "is on in any shift");
            strike.Talks(OnStrike(0, 0, false));
            Check(strike.Hushes(StoryBook.StrikeOn) && !strike.Hushes(Strike.Begun) && !new Strike(heard).Hushes(StoryBook.StrikeOn), "the usual words stay out, and only during it");
            Check(strike.On && strike.Takes(Strike.Begun, false) && strike.Takes(counter + "Suit_Off", false) && strike.KeepsOut(Strike.RailGate) && strike.KeepsOut("PAT_Ach_IA_3Goals_Passed") && !strike.KeepsOut("PAT_Ach_Reactor_Salvaged"), "its own talk doesn't begin it");
            Check(!strike.Takes(Strike.Passed, false) && !strike.Takes(Strike.Failed, false) && !strike.Takes(Strike.Over, false) && strike.Takes(Strike.Passed, true), "takes the goals of this player's own bars, or their end");
            heard.Put(Strike.Begun, 1);
            Check(Rings(strike, OnStrike(0, 0), 30) == "" && Rings(strike, OnStrike(1, 0), 100) == "Goal_Passed" && Rings(strike, OnStrike(1, 0), 200) == "", "the first goal, once");
            Check(Rings(strike, OnStrike(1, 2), 300) == "Goal_Failed" && Rings(strike, OnStrike(1, 2), 300 + Strike.Apart / 2) == "" && Rings(strike, OnStrike(1, 2), 301 + Strike.Apart) == "Goal_Failed" && Rings(strike, OnStrike(1, 2), 400) == "", "two at once don't come one by one");
            // A second try. The host's career still has the first one's goals.
            heard = new StoryHeard(); strike = new Strike(heard); strike.Talks(OnStrike(1, 1, true, true)); heard.Put(Strike.Begun, 1);
            Check(Rings(strike, OnStrike(1, 1, true, true), 5) == "" && heard.Has(counter + "Goal_CompletionTracker", out var goals) && goals == 2, "goals of an earlier try count again");
            Check(Rings(strike, OnStrike(2, 1, true, true), 90) == "Goal_Passed", "the next one after an earlier try");
            strike.Forget();
            Check(!strike.On && !strike.Alone, "goes on in the next ship");
            Check(heard.Met(Strike.Begun, false, 1, false) && heard.Met(Strike.Begun, true, 0, false) && !heard.Met(Strike.Begun, false, 2, true) && heard.Met(counter + "Goal_CompletionTracker", false, 1, true) && !heard.Met("PAT_x", true, 0, false), "conditions from what was counted here");
        }

        static void StrikeMiddle()
        {
            const string start = "NPCSalvInd_On,Triggered,ShiftTimer_Off";
            foreach (var goals in new[] { 0, 2, 3, 4, 5 })
            {
                var heard = new StoryHeard(); var strike = new Strike(heard); var host = OnStrike(goals, 0, true, true);
                Check(Rings(strike, host, 50) == "" && strike.On, "begins at once, though this player's own talk may still start");
                Check(Rings(strike, host, 50 + Strike.Soon) == start + (goals == 3 || goals == 4 ? ",SuitCycle_Start" : ""), "in the middle after " + goals + " goals");
                heard.Put(Strike.Begun, 1);
                Check(heard.Has(Strike.TalkOver, out _) && (goals == 0 || heard.Met(StoryBook.StrikeCounter + "Goal_CompletionTracker", false, goals, false)) && Rings(strike, host, 99) == "", "what came before counts again, or is lost, after " + goals);
            }
            // Its own talk has started, but nothing comes of it.
            var slow = new Strike(new StoryHeard()); slow.Talks(OnStrike(0, 0));
            Check(Rings(slow, OnStrike(0, 0), 1) == "" && Rings(slow, OnStrike(0, 0), SharedStory.Late) == "" && Rings(slow, OnStrike(0, 0), 2 + SharedStory.Late) == start, "waits for ever for its own talk");
            // Before it, and once its evening is over, a shift is an ordinary one.
            var seen = OnStrike(3, 2, true, true); seen.Counts[StoryBook.StrikeSeen] = 1; var hab = OnStrike(1, 0); hab.Work = false;
            foreach (var no in new[] { OnStrike(0, 0, false), seen, hab, null }) { var none = new Strike(new StoryHeard()); Check(Rings(none, no, 0) == "" && Rings(none, no, 500) == "" && !none.On, "starts where there is none"); }

            // The host is gone while a suit and the salvage sites are off.
            var left = new StoryHeard(); var gone = new Strike(left); var last = OnStrike(4, 0, true, true);
            Check(Rings(gone, last, 0) == "" && Rings(gone, last, 20) != "", "isn't on"); left.Put(Strike.Begun, 1);
            foreach (var one in new[] { "SuitCycle_Start", "SuitCycle_Stop", "SalvageSiteBlockers_On", "SalvageSite_Off", "Suit_Off" }) gone.Counted(StoryBook.StrikeCounter + one);
            Check(Rings(gone, null, 30) == "Suit_On,SalvageSite_On,SalvageSiteBlockers_Off" && gone.Alone, "leaves something off: " + gone.Alone);
            Check(!gone.Hushes(StoryBook.StrikeOn), "the usual words don't come back");
            Check(Rings(gone, null, 31) == "" && !gone.Takes(StoryBook.StrikeCounter + "Suit_Off", false) && gone.Takes(StoryBook.StrikeCounter + "Suit_On", true), "the talk that still runs switches it off again");
            // And comes back.
            Check(Rings(gone, last, 60) == start + ",SuitCycle_Start" && !gone.Alone, "doesn't go on when the host is back");
            gone.Counted(Strike.Cycle);
            Check(Rings(gone, null, 70) == "SuitCycle_Stop,Suit_On", "suits go on blinking without the host");
        }

        static void StoryTellsAgain()
        {
            var news = new StoryNews();
            Check(news.Tells(new byte[] { 1, 2 }) && !news.Tells(new byte[] { 1, 2 }), "once for the same");
            Check(news.Tells(new byte[] { 1, 3 }) && !news.Tells(new byte[] { 1, 3 }) && news.Tells(new byte[] { 1 }), "when it has changed");
            news.Again();
            Check(news.Tells(new byte[] { 1 }) && !news.Tells(new byte[] { 1 }), "somebody who was gone for a moment hears nothing");
        }

        // The host's Hab loads once more, as a part of the story was skipped there or plays now.
        static void StoryHabAgain()
        {
            foreach (var plays in new[] { true, false })
            {
                var again = new HabAgain { Plays = plays }.ToBytes();
                Check(HabAgain.From(again).Plays == plays && again.Length == 1, "a message that isn't read as it was written");
                var words = StoryWords.HabAgain("Bob", plays);
                Check(words.StartsWith("Bob ") && words.Contains("Hab loads again") && words.Contains("READY") && words.Contains("skipped") == !plays && words.Length <= 110, "the words before it: " + words);
            }
            foreach (var bad in new[] { new byte[0], new byte[] { 2 }, new byte[] { 1, 0 } })
            {
                var refused = false; try { HabAgain.From(bad); } catch (InvalidDataException) { refused = true; }
                Check(refused, "takes bad data of " + bad.Length + " bytes");
            }

            // With an empty bay: first the host's PC says that it has left the ship, and there is time to read why.
            const int ship = 7; const double read = HabWait.Reads, most = HabWait.Longest;
            var wait = new HabWait();
            Check(!wait.On && !wait.Now(true, 0, ship, false, false, 100), "loads by itself");
            wait.Begin(0); Check(!wait.Now(true, ship, ship, false, false, read + 1), "loads while the host may still bring a ship"); Check(!wait.Now(true, 0, ship, false, false, read - 1), "no time to read it");
            Check(wait.Now(true, 0, ship, false, false, read + 2) && !wait.On && !wait.Now(true, 0, ship, false, false, read + 3), "not once, and then no more");
            // With a ship: that one comes with its Hab.
            wait.Begin(0); Check(!wait.Now(true, 9, ship, false, false, 1) && !wait.On, "loads the Hab, and then the ship as well");
            // Said twice: the time counts from the first.
            wait.Begin(0); wait.Begin(read); Check(wait.Now(true, 0, ship, false, false, read + 0.1), "the second word starts it anew");
            // Not here any more: at work, in the main menu, or without a connection.
            wait.Begin(0); Check(!wait.Now(false, 0, ship, false, false, read + 1) && !wait.Now(true, 0, ship, false, false, read + 2), "loads although this player was gone");
            // In the middle of an evening. It may come to its end, but the host's story waits for nobody for ever.
            wait.Begin(0); Check(!wait.Now(true, 0, ship, false, true, read + 1) && wait.On && wait.Now(true, 0, ship, false, false, read + 20), "after the scene that went on here");
            wait.Begin(0); Check(!wait.Now(true, 0, ship, false, true, most - 1) && wait.Now(true, 0, ship, false, true, most + 1), "a scene without an end keeps this player from the host's");
            // The game still loads something else, or the host never said what is in the bay.
            wait.Begin(0); Check(!wait.Now(true, 0, ship, true, false, read + 1) && wait.Now(true, 0, ship, false, false, read + 9), "after another loading");
            wait.Begin(0); Check(!wait.Now(true, ship, ship, false, false, most + 1) && !wait.On, "waits for the host's word for ever");
            wait.Begin(0); wait.End(); Check(!wait.Now(true, 0, ship, false, false, read + 1), "loads after its end");

            // Its lists are gone through anew. So an evening that is over for the host, before the Hab has loaded here, is still due.
            const string note = "13_01_CrewCommiserates_NIGHT"; var evening = StepOf(note);
            var asked = Tale(note); asked.Held = new[] { (byte)Array.IndexOf(StoryBook.Steps, evening) };
            foreach (var again in new[] { true, false })
            {
                var shared = new SharedStory(); shared.Take(asked, 0); shared.Here(true, false, 1);
                Check(!shared.HadEvening && !shared.Plays(evening, 1) && shared.HadEvening, "plays while the host is asked about it");
                shared.Take(Tale(note), 20); if (again) shared.HabAgain();
                shared.Take(After(note), 60); shared.Here(true, false, 61);
                Check(shared.Plays(evening, 70) && Is(shared, evening.Mark) != again, again ? "the evening is lost for whoever loads more slowly" : "it plays once more in the same Hab");
            }
        }

        static void StoryNotShared()
        {
            const string note = "13_01_CrewCommiserates_NIGHT", mark = "PAT_CMP_13_01_CrewCommiserates_Night_Complete";
            var evening = StepOf(note); var call = StepOf("07_01_ReturnToNormal");
            // Joined when it was over.
            var shared = new SharedStory(); shared.Take(After(note), 0); shared.Here(true, false, 1);
            Check(Is(shared, mark), "an evening from before they joined begins");
            // The host is asked whether to skip it, and then has skipped it.
            shared = new SharedStory(); shared.Here(false, true, 0);
            var asked = Tale(note); asked.Held = new[] { (byte)Array.IndexOf(StoryBook.Steps, evening) }; shared.Take(asked, 0);
            Check(!shared.Plays(evening, 1), "begins while the host is asked about it");
            shared = new SharedStory(); shared.Here(false, true, 0); shared.Take(asked, 0); shared.Take(After(note), 20);
            Check(Is(shared, mark), "begins although the host has skipped it");
            // The host opens another career: several steps are over at once.
            shared = new SharedStory(); shared.Here(false, true, 0); shared.Take(Tale("11_00_DAY"), 0); shared.Take(Tale("16_01_LouResolveWaning_NIGHT"), 20);
            Check(Is(shared, mark), "an evening of another career begins");
            // A call has no end that is counted. It comes with the start of the shift, and not in the middle of it.
            shared = new SharedStory(); shared.Take(Tale("07_01_ReturnToNormal"), 0); Check(shared.Plays(call, 1), "the host still loads the ship, and nothing begins here");
            shared.Take(Tale("07_01_ReturnToNormal", true), 10); Check(shared.Plays(call, 30), "20 s after the host, and nothing begins");
            Check(!shared.Plays(call, 10 + SharedStory.Late + 1), "begins in the middle of the shift");
            shared = new SharedStory(); shared.Take(Tale("07_01_ReturnToNormal", true), 0);
            Check(!shared.Plays(call, 1), "begins for whoever joins during the shift");
        }

        static void StorySteps()
        {
            var before = 0;
            foreach (var step in StoryBook.Steps)
            {
                Check(StoryBook.IsStory(step.Asks), step.Asks + " isn't one of the story's conditions");
                Check(step.Mark == null || (step.Mark.StartsWith("PAT_") && StoryBook.StaysOut(step.Mark) != step.Mark.StartsWith("PAT_TUT_")), step.Asks + " has a mark that makes no sense: " + step.Mark);
                Check(step.Mark != null || step.At >= 0 || !step.CanSkip, step.Asks + " is never over by itself, and nothing says so");
                Check(Enum.IsDefined(typeof(StoryPlace), step.Place), step.Asks + " has no place");
                var rank = step.Rank == 0 ? 99 : step.Rank;   // the third act comes last
                Check(rank >= before, step.Asks + " is out of order");
                Check(step.Rank == 0 || step.Asks.StartsWith("PATCon_" + step.Rank.ToString("00") + "_"), step.Asks + " isn't of rank " + step.Rank);
                before = rank;
            }
            var twice = StoryBook.Steps.GroupBy(s => s.Place + " " + s.Asks).FirstOrDefault(g => g.Count() > 1);
            Check(twice == null, "twice in the same place: " + (twice == null ? "" : twice.Key));
        }
    }
}
