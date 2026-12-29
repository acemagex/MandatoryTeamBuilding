// What the player is told and asked about the story of their career: the steps that it missed in other players' ships, and those that
// they have played with a friend. No game code here, so it can be tested on its own. When it is asked: StoryAsk.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public static class StoryWords
    {
        public const string Question = "BRING BACK YOUR STORY?", Yes = "YES", No = "NO", Switch = "Bring back missed story";
        public const string Known = "SKIP THIS PART OF THE STORY?", Skip = "SKIP", Play = "PLAY";

        // To the others in the host's Hab, before it loads once more (HabAgain.cs). Without it that would look like a fault, and so would a READY that is gone.
        public static string HabAgain(string host, bool plays) => host + (plays ? " goes on with the story" : " has skipped a part of the story") + ", so the Hab loads again for everyone. Press READY again after that.";

        // The step of each rank that is worth a word, the weightiest first. Nothing is lost at rank 12, whose training waits.
        static readonly KeyValuePair<int, string>[] sBest =
        {
            At(17, "Kaito's trouble, which begins the last act"), At(8, "Lou's visit, which opens the ship doctor"), At(5, "Lou and the union"), At(16, "Lou's doubts"),
            At(13, "the crew after a bad day"), At(11, "the crew among themselves"), At(15, "Rhodes and the cutter"), At(4, "meeting the crew"), At(14, "the news of the crackdown"),
            At(10, "the news about the union"), At(6, "the union's newsletter"), At(9, "Lou's bad mood"), At(7, "the crew going back to normal")
        };
        static KeyValuePair<int, string> At(int rank, string what) { return new KeyValuePair<int, string>(rank, what); }

        // Every step that can be skipped, by its name in the notes (StoryStep.Note).
        static readonly Dictionary<string, string> sSteps = new Dictionary<string, string>
        {
            { "04_00_Tethers_IntroVO", "the training with tethers" }, { "04_02_MeetTheCrew", "meeting the crew" }, { "04_02_LouHopes_NIGHT", "Lou's hopes" }, { "04_02_WeaverCheckIn_DAY", "Weaver looking in" },
            { "05_00_Reactor_IntroVO", "the reactor training" }, { "05_01_Messages", "the union's first messages" }, { "05_01_Night", "Lou and the union" },
            { "06_00_Pressurization_IntroVO", "the pressure training" }, { "06_01_UnionNewsletter", "the union's newsletter" }, { "07_01_ReturnToNormal", "the crew going back to normal" },
            { "08_00_WeaverSpaceTruck_DAY", "Weaver on the truck" }, { "08_01_KaitoOnEdge_BAYOnly", "Kaito on edge" }, { "08_01_LouSpaceTruck_DAY_HABOnly", "Lou's visit" }, { "09_01_LouAnnoyed", "Lou's bad mood" },
            { "10_00_Reactor2_IntroVO", "the training with the larger reactor" }, { "10_01_UnionNewsAdmins", "the news about the union" }, { "11_00_DAY", "Rhodes on demo charges" }, { "11_01_CrewPrivateComms_NIGHT", "the crew among themselves" },
            { "12_00_PowerGen_IntroVO", "the power generator training" }, { "13_01_CrewCommiserates_NIGHT", "the crew after a bad day" }, { "14_00_DAY", "Rhodes on radiation" }, { "14_01_UnionNewsCrackdown", "the news of the crackdown" },
            { "15_00_RhodesCutter1on1_NIGHT", "Rhodes and the cutter" }, { "16_00_WeaverCutter1on1_DAY", "Weaver and the cutter" }, { "16_01_LouResolveWaning_NIGHT", "Lou's doubts" },
            { "17_01_KaitoScrewUpWarning", "Kaito's warning" }, { "17_02_KaitoScrewUpPulledAside", "Kaito pulled aside" }, { "17_02_WeaverUpsetAboutKaito_DAY", "Weaver upset about Kaito" }, { "17_03_KaitoPunished", "Kaito's punishment" },
            { "17_03_LouUpsetAboutKaito_NIGHT", "Lou upset about Kaito" }, { "17_X1_LouRecruitsCrew_DAY", "Lou looking for allies" }, { "17_X2_LynxUnionClampdown", "LYNX against the union" },
            { "CMP_A3_SC01_CrewInDisarray", "the crew in disarray" }, { "CMP_A3_SC02_KaitoConfesses_NIGHT", "Kaito's confession" }, { "CMP_A3_SC03_FullOnDespair", "the crew in despair" }, { "CMP_A3_SC04_LouMessagePrompt", "Lou's message" },
            { "CMP_A3_SC05_CrewUnites_NIGHT", "the crew standing together" }, { "CMP_A3_SC07_IndustrialAction_VO", "Industrial Action" }, { "CMP_A3_SC08_IndustrialActionOutro", "the evening after it" }
        };
        public static string Of(StoryStep step) => sSteps.TryGetValue(step.Note, out var what) ? what : step.Note;

        // "rank 8", "ranks 7 and 8", "ranks 7, 8 and 11", "ranks 5 to 12".
        public static string Ranks(int[] ranks)
        {
            if (ranks.Length == 1) return "rank " + ranks[0];
            var last = ranks[ranks.Length - 1];
            if (ranks.Length > 2 && last - ranks[0] == ranks.Length - 1) return "ranks " + ranks[0] + " to " + last;
            return "ranks " + All(ranks.Select(r => r.ToString()).ToArray());
        }

        // "a", "a and b", "a, b and c".
        static string All(string[] names) => names.Length < 2 ? string.Concat(names) : string.Join(", ", names.Take(names.Length - 1).ToArray()) + " and " + names[names.Length - 1];

        // The two weightiest of what is missing.
        static string Best(int[] missed)
        {
            var best = sBest.Where(b => missed.Contains(b.Key)).Select(b => b.Value).ToArray();
            return best.Length == 1 ? ": " + best[0] : (missed.Length > 2 ? ", such as " : ": ") + best[0] + ", and " + best[1];
        }

        // The ranks that it passed over, without those of which nothing is left to bring back, as it was all played with a friend.
        static int[] Gaps(StoryBook.Career career, ICollection<string> done)
        {
            var missed = career.Missed(done); var without = career.Missed(StoryBook.Nothing);
            return missed.Intersect(career.Gaps).Any() ? career.Gaps.Where(g => missed.Contains(g) || !without.Contains(g)).ToArray() : new int[0];
        }

        static string What(StoryBook.Career career, ICollection<string> done)
        {
            var gaps = Gaps(career, done);
            if (gaps.Length == 0) return "Lou's visit at rank 8 never came in this career, so the ship doctor is still closed.";
            return "This career passed " + Ranks(gaps) + " in other players' ships, and missed that part of the story" + Best(career.Missed(done)) + ".";
        }

        static string Takes(StoryBook.Career career, ICollection<string> done) { var shifts = Math.Max(1, Gaps(career, done).Length); return shifts == 1 ? "one shift" : "about " + shifts + " shifts"; }

        // In the game's question box. Only for a career that has missed something. done: the steps that were played with a friend.
        public static string[] Ask(StoryBook.Career career, ICollection<string> done)
        {
            return new[]
            {
                What(career, done), "---",
                "It can come back, from the next time you return to the Hab. That takes " + Takes(career, done) + " of your own. Your rank and money stay.",
                "You can change this later in the co-op menu (F8), under Settings."
            };
        }

        // Beside the switch in the co-op menu.
        public static string About(StoryBook.Career career, ICollection<string> done, bool back)
        {
            return What(career, done) + (back ? " It comes back from your next return to the Hab on, in " : " Switched on, it comes back from your next return to the Hab on, in ") + Takes(career, done) + " of your own. Your rank and money stay.";
        }

        // ---- Steps that were played with a friend

        const int Told = 3;   // of so many steps each gets its words

        // In the question box: the next steps of this career, and what the notes say about them.
        // brings: playing it brings back all that the career has missed (Story.PlayBrings).
        public static string[] AskSkip(StoryStep[] run, IDictionary<string, StoryDone> done, bool brings)
        {
            var steps = run.GroupBy(s => s.Note).Select(g => g.First()).ToArray(); var friends = Friends(steps.Select(s => done[s.Note].With));
            var some = steps.Length <= Told ? steps : steps.Take(Told - 1).ToArray(); var names = some.Select(Of);
            var lines = new List<string>
            {
                "You've played the next part of this career's story with " + friends + ": " + All(names.Concat(steps.Length > some.Length ? new[] { steps.Length - some.Length + " more steps" } : new string[0]).ToArray()) + ".",
                "---"
            };
            var trainings = steps.Where(StoryBook.IsTraining).Select(Of).ToArray();
            if (trainings.Length > 0) lines.Add("That includes " + (trainings.Length == 1 ? trainings[0] : trainings.Length + " trainings") + ". With SKIP there's no lesson.");
            var strike = steps.FirstOrDefault(s => s.Marks == StoryBook.Goals);
            if (strike != null) lines.Add("Industrial Action stays as it went then: " + (StoryBook.Goals - done[strike.Note].Failed) + " of " + StoryBook.Goals + " goals met.");
            lines.Add("SKIP: it counts as played, with its messages and all that it opens.");
            lines.Add(brings ? "PLAY: it comes back, with everything else that this career has missed." : "PLAY: it comes as usual. You're asked again when the next part comes that you know.");
            return lines.ToArray();
        }

        // Names can hold anything, and the box would take what is between < and > for its own signs.
        static string Friends(IEnumerable<string> names)
        {
            var all = names.Select(n => n.Replace("<", "").Replace(">", "").Trim()).Where(n => n != "").Distinct().ToArray();
            return all.Length == 0 ? "a friend" : all.Length > 2 ? "friends" : All(all);
        }
    }
}
