// The story of a career, as far as the game keeps it in counters and conditions: its steps in their order, which of the game's
// conditions and counters belong to it, and at which rank the story of a career stands. The names are the game's own.
// No game code here, so it can be tested on its own. What it is for: docs\design\crew-story.md, and Story.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public enum StoryPlace : byte
    {
        Evening = 1,   // a scene when the Hab has loaded
        Morning,       // a talk after the "good morning" screen
        Bay            // a call or a message as a shift starts
    }

    public sealed class StoryStep
    {
        public readonly int Rank;         // 0: the third act, whose steps wait for each other and not for a rank
        public readonly StoryPlace Place;
        public readonly string Asks;      // the game's condition that starts it
        public readonly string Mark;      // the counter that says that it is over. null: only the count of shifts ends it
        public readonly int Marks;        // how often it is counted then
        public readonly int At;           // how many shifts are counted at its rank when it comes. -1: it waits until it is over, however many there are
        public readonly bool? Untrained;  // only in careers that skipped the first training, or only in those that didn't
        public readonly bool Ends;        // the end of the story, which nobody can skip
        public readonly string Note;      // its name in a player's notes. The same for what only differs by career
        public readonly string Blocks;    // the condition that keeps START SHIFT off until it is over. Such a step plays only for the host
        public readonly string[] Leaves;  // what else it counts: "name", "name=how often", or the goals of Industrial Action "name=won" and "name=failed"
        public readonly string[] Sends;   // the messages that come with it

        static readonly char[] sSpace = { ' ' };
        public StoryStep(int rank, StoryPlace place, string asks, string mark = null, int marks = 1, int at = -1, bool? untrained = null, bool ends = false, string note = null, string blocks = null, string leaves = "", string sends = "")
        {
            Rank = rank; Place = place; Asks = asks; Mark = mark; Marks = marks; At = at; Untrained = untrained; Ends = ends; Blocks = blocks;
            Note = note ?? asks.Substring(asks.IndexOf('_') + 1);
            Leaves = leaves.Split(sSpace, StringSplitOptions.RemoveEmptyEntries); Sends = sends.Split(sSpace, StringSplitOptions.RemoveEmptyEntries);
        }

        // Whether it can be noted as played with a friend, and skipped later. Ranks 2 and 3 are over after a shift or two.
        public bool CanSkip => !Ends && (Rank == 0 || Rank >= StoryBook.First);

        // Whether it plays for everybody in the crew when it plays for the host. Not a training, as a guest gets the ship without the lesson. And not what
        // keeps START SHIFT off: that waits for something the player does at the terminal, and a guest can't. Lou's message in the third act isn't in their
        // inbox, and the truck's screen, where the rest of Lou's visit comes, is hidden until their own career has had it. What Industrial Action needs besides is in Strike.cs.
        public bool Shared => CanSkip && !StoryBook.IsTraining(this) && Blocks == null;

        // The most shifts at its rank with which it still comes, counted in the Hab. START counts one more before a call at work is asked for.
        public int Until => Place == StoryPlace.Bay ? At - 1 : At;
    }

    public static class StoryBook
    {
        const string Condition = "PATCon_", Counter = "PAT_", Shifts = "_ShiftTracker", Reached = "_Reached";
        const string LouAsks = "PATCon_08_01_LouSpaceTruck_DAY_HABOnly", UnionAsks = "PATCon_05_01_Night";
        const string LouHeard = "PAT_CMP_NONSEQ_ShipDoctor_VO", UnionSeen = "PAT_CMP_05_01_LouUnionNewsletterSignup_Complete", Untrained = "PAT_SkipTutorial";
        public const string StrikeCounter = "PAT_CMP_A3_SC07_", StrikeSeen = "PAT_CMP_A3_SC08_IndustrialActionOutro_Complete", StrikeAsks = "PATCon_CMP_A3_SC07_IndustrialAction_VO";
        const string StrikeChosen = "PAT_CMP_A3_SC06_IndustrialActionIntroVO_Complete", GoalsOver = StrikeCounter + "Goal_CompletionTracker", Outro = "CMP_A3_SC08_IndustrialActionOutro", OutroSeen = StrikeSeen,
            OutroLeaves = "PAT_CMP_A3_SC09_OutroArbitration_Complete PAT_CMP_NONSEQ_SpaceTruck_WindowState=0";
        public const string GoalsFailed = StrikeCounter + "Goal_Failed";
        public const string StrikeOn = StrikeCounter + "IA_isActive_Tracker";   // while it is 1, the usual words stay out: air, tethers, a death. The talk on the job board counts it, which only the host hears
        public const int Goals = 5;   // of Industrial Action

        // From this rank to that one a career that was played alone always has a counted shift. Before it the game itself leaves some out.
        public const int First = 4, Last = 17;
        const int Most = 30, Truck = 8, Union = 5;   // Truck: where Lou opens the ship doctor

        // The steps in the order in which a career meets them. Left out: the first training, the small talk that is drawn by lot, and the
        // end in the Hab, which each player does by hand.
        public static readonly StoryStep[] Steps =
        {
            new StoryStep(2, StoryPlace.Evening, "PATCon_02_01_HabIntro_NIGHT", "PAT_CMP_02_00_HABIntro_Night_Complete"),
            new StoryStep(2, StoryPlace.Morning, "PATCon_02_01_HabIntro_DAY", "PAT_TUT_02_01_HabIntro_OpenMessages"),
            new StoryStep(2, StoryPlace.Bay, "PATCon_02_04_ReachRank3", "PAT_TUT_02_04_ReachRank3"),
            new StoryStep(3, StoryPlace.Morning, "PATCon_03_00_ EnterHab", "PAT_TUT_03_00_EnterHAB_VO_Complete"),   // the game's name has that space
            new StoryStep(3, StoryPlace.Morning, "PATCon_03_01_WeaverIntro_HAB_SkipTutorial"),
            new StoryStep(3, StoryPlace.Bay, "PATCon_03_01_WeaverIntro_Bay_SkipTutorial"),
            new StoryStep(4, StoryPlace.Morning, "PATCon_04_00_Tethers_IntroVO", "PAT_TUT_04_07_TetherTutorial_Complete"),
            new StoryStep(4, StoryPlace.Bay, "PATCon_04_01_MeetTheCrew_SkipTutorial", at: 1, untrained: true, note: "04_02_MeetTheCrew"),
            new StoryStep(4, StoryPlace.Bay, "PATCon_04_02_MeetTheCrew", at: 2, untrained: false),
            new StoryStep(4, StoryPlace.Evening, "PATCon_04_02_LouHopes_NIGHT", "PAT_CMP_04_01_LouHopes_Night_Complete", at: 2, leaves: "PAT_STICKERS_BeerDialogue"),
            new StoryStep(4, StoryPlace.Morning, "PATCon_04_02_WeaverCheckIn_DAY", at: 2),
            new StoryStep(5, StoryPlace.Morning, "PATCon_05_00_Reactor_IntroVO", "PAT_TUT_05_02_ReactorTutorial_Complete"),
            new StoryStep(5, StoryPlace.Bay, UnionAsks, UnionSeen, at: 1, note: "05_01_Messages", leaves: "PAT_CMP_05_01_FirstUnionNewsletters_Sent",
                sends: "NARCON_Message_Lou_UnionSignup NARCON_Message_Union_Welcome"),   // and that evening the scene
            new StoryStep(5, StoryPlace.Evening, UnionAsks, UnionSeen, at: 1),
            new StoryStep(6, StoryPlace.Morning, "PATCon_06_00_Pressurization_IntroVO", "PAT_TUT_06_05_PressurizationTutorial_Complete"),
            new StoryStep(6, StoryPlace.Bay, "PATCon_06_01_UnionNewsletter", at: 1, untrained: false, sends: "NARCON_Message_Union_Contracts NARCON_Message_Union_CancelDebt"),
            new StoryStep(6, StoryPlace.Bay, "PATCon_06_01_UnionNewsletter_SkipTutorial", at: 1, untrained: true, note: "06_01_UnionNewsletter", sends: "NARCON_Message_Union_Contracts NARCON_Message_Union_CancelDebt"),
            new StoryStep(7, StoryPlace.Bay, "PATCon_07_01_ReturnToNormal", at: 1),
            new StoryStep(8, StoryPlace.Morning, "PATCon_08_00_WeaverSpaceTruck_DAY", at: 0),
            new StoryStep(8, StoryPlace.Bay, "PATCon_08_01_KaitoOnEdge_BAYOnly", at: 1, sends: "NARCON_Message_Union_LouInterview"),
            new StoryStep(8, StoryPlace.Morning, LouAsks, LouHeard, at: 1, blocks: "PATCon_08_01_LouShipDoctorIntro", leaves: "PAT_CMP_NONSEQ_ShipDoctorUnlocked"),
            new StoryStep(9, StoryPlace.Bay, "PATCon_09_01_LouAnnoyed", at: 1),
            new StoryStep(10, StoryPlace.Morning, "PATCon_10_00_Reactor2_IntroVO", "PAT_TUT_10_01_ReactorClassIITutorial_Complete", at: 0),
            new StoryStep(10, StoryPlace.Bay, "PATCon_10_01_UnionNewsAdmins", at: 1, sends: "NARCON_Message_Union_Admins"),
            new StoryStep(11, StoryPlace.Morning, "PATCon_11_00_DAY", "PAT_CMP_11_00_RhodesDemoCharges_Complete", at: 0),
            new StoryStep(11, StoryPlace.Evening, "PATCon_11_01_CrewPrivateComms_NIGHT", "PAT_CMP_11_01_CrewPrivateComms_Night_Complete", at: 1),
            new StoryStep(12, StoryPlace.Morning, "PATCon_12_00_PowerGen_IntroVO", "PAT_TUT_12_01_PowerGeneratorTutorial_Complete", at: 0),
            new StoryStep(13, StoryPlace.Evening, "PATCon_13_01_CrewCommiserates_NIGHT", "PAT_CMP_13_01_CrewCommiserates_Night_Complete", at: 1),
            new StoryStep(14, StoryPlace.Morning, "PATCon_14_00_DAY", "PAT_CMP_14_00_RhodesRadiation_Complete", at: 0),
            new StoryStep(14, StoryPlace.Bay, "PATCon_14_01_UnionNewsCrackdown", at: 1, sends: "NARCON_Message_Union_Crackdowns"),
            new StoryStep(15, StoryPlace.Evening, "PATCon_15_00_RhodesCutter1on1_NIGHT", "PAT_CMP_15_00_RhodesCutter1on1_Night_Complete", at: 0),
            new StoryStep(16, StoryPlace.Morning, "PATCon_16_00_WeaverCutter1on1_DAY", at: 0),
            new StoryStep(16, StoryPlace.Evening, "PATCon_16_01_LouResolveWaning_NIGHT", "PAT_CMP_16_01_LouResolveWaning_Complete", at: 1),
            new StoryStep(17, StoryPlace.Bay, "PATCon_17_01_KaitoScrewUpWarning", "PAT_CMP_17_01_KaitoScrewUpWarning_Complete"),
            new StoryStep(17, StoryPlace.Bay, "PATCon_17_02_KaitoScrewUpPulledAside", "PAT_CMP_17_02_KaitoPulledAside_Complete"),
            new StoryStep(17, StoryPlace.Morning, "PATCon_17_02_WeaverUpsetAboutKaito_DAY", "PAT_CMP_17_02_WeaverUpsetAboutKaito_Complete"),
            new StoryStep(17, StoryPlace.Bay, "PATCon_17_03_KaitoPunished", "PAT_CMP_17_03_KaitoPunished_Complete"),
            new StoryStep(17, StoryPlace.Evening, "PATCon_17_03_LouUpsetAboutKaito_NIGHT", "PAT_CMP_17_03_LouUpsetAboutKaito_Night_Complete", leaves: "PAT_CMP_17_03_LouUpsetAboutKaito_Complete"),   // 17_X1 asks for that one
            new StoryStep(17, StoryPlace.Morning, "PATCon_17_X1_LouRecruitsCrew_DAY", "PAT_CMP_17_X1_LouRecruitsCrew_Complete"),
            new StoryStep(17, StoryPlace.Bay, "PATCon_17_X2_LynxUnionClampdown", "PAT_CMP_17_X2_LYNXUnionClampDown_Complete", sends: "NARCON_Message_LynxInternal_UnionClampDown"),
            new StoryStep(0, StoryPlace.Bay, "PATCon_CMP_A3_SC01_CrewInDisarray", "PAT_CMP_A3_SC01_CrewInDisarray_Complete", leaves: "PAT_CMP_NONSEQ_SpaceTruck_WindowState=1"),
            new StoryStep(0, StoryPlace.Evening, "PATCon_CMP_A3_SC02_KaitoConfesses_NIGHT", "PAT_CMP_A3_SC02_KaitoConfesses_Complete"),
            new StoryStep(0, StoryPlace.Bay, "PATCon_CMP_A3_SC03_FullOnDespair", "PAT_CMP_A3_SC03_FullOnDespair_Complete"),
            new StoryStep(0, StoryPlace.Morning, "PATCon_CMP_A3_SC04_LouMessagePrompt", "PAT_CMP_A3_SC04_MessageFromLou_Read", blocks: "PATCon_CMP_A3_SC04_LouMessagePrompt_BlockStartShift",
                leaves: "PAT_CMP_A3_SC04_PostFullOnDespair_ShiftTracker=5 PAT_CMP_A3_SC04_MessageFromLou_MsgSent", sends: "NARCON_Message_Lou_MessageFromLou"),
            new StoryStep(0, StoryPlace.Evening, "PATCon_CMP_A3_SC05_CrewUnites_NIGHT", "PAT_CMP_A3_SC05_CrewUnites_Complete"),
            // Over with its fifth goal. SC06, which its card on the job board looks at, is the talk that comes before it is chosen.
            new StoryStep(0, StoryPlace.Bay, StrikeAsks, GoalsOver, marks: Goals, leaves: StrikeChosen + " PAT_CMP_A3_SC07_Triggered "
                + "PAT_CMP_A3_SC07_IndustrialActionVO_Complete " + GoalsFailed + "=failed PAT_CMP_A3_SC07_Goal_Passed=won"),
            new StoryStep(0, StoryPlace.Evening, "PATCon_CMP_A3_SC08_IndustrialActionOutro_NONE_NIGHT", OutroSeen, note: Outro, leaves: OutroLeaves),
            new StoryStep(0, StoryPlace.Evening, "PATCon_CMP_A3_SC08_IndustrialActionOutro_ONE_THREE_NIGHT", OutroSeen, note: Outro, leaves: OutroLeaves),
            new StoryStep(0, StoryPlace.Evening, "PATCon_CMP_A3_SC08_IndustrialActionOutro_FOUR_FIVE_NIGHT", OutroSeen, note: Outro, leaves: OutroLeaves),
            new StoryStep(0, StoryPlace.Morning, "PATCon_CMP_A3_SC11_TheWayOut_DAY", "PAT_CMP_A3_SC11_TheWayOut_Complete", ends: true),
            new StoryStep(0, StoryPlace.Bay, "PATCon_CMP_A3_SC12_TheNewNormal", "PAT_CMP_A3_SC12_TheNewNormal_Complete", ends: true)
        };

        // Conditions that have a name like the story's, but switch something on that isn't a step of it.
        static readonly HashSet<string> sNot = new HashSet<string>
        {
            "PATCon_04_02_Tethers_TethersPurchasedVO_SkipTutorialCheck",   // what is said about a purchase of one's own
            "PATCon_CMP_A3_SC01_Weaver_NotMuted", "PATCon_CMP_A3_SC01_UnMute_Weaver"
        };

        public static readonly string[] Nothing = new string[0];   // no steps that were played with a friend

        // Whether one of the game's conditions belongs to the story: its scenes, talks, calls and trainings, whatever switches START SHIFT off
        // for them, and the count of shifts. Not what belongs to the player: the shop, the ship doctor, the truck, the hints about tools.
        public static bool IsStory(string condition)
        {
            if (!Begins(condition, Condition) || sNot.Contains(condition)) return false;
            var name = condition.Substring(Condition.Length);
            if (Begins(name, "CMP_A3_")) return !Begins(name, "CMP_A3_SC07_IA_BlockDemoChargeVO_");   // those let the usual words about demo charges through
            return Begins(name, "ShiftTracker_Rank_") || Begins(name, "NonSeq_Rank_") || (name.Length > 3 && Digit(name[0]) && Digit(name[1]) && name[2] == '_');
        }

        // Whether a counter belongs to Industrial Action, and whether a condition is asked during it and is neither its beginning nor about demo charges.
        public static bool IsStrike(string counter) => Begins(counter, StrikeCounter);
        public static bool AsksStrike(string condition) => Begins(condition, "PATCon_CMP_A3_SC07_IndustrialAction_") && condition != StrikeAsks;

        // Counters that a guest's career doesn't take from the host's ship: how many shifts were started, and all that a scene of the host's story counts.
        public static bool StaysOut(string counter)
        {
            if (!Begins(counter, Counter)) return false;
            if (sLeft.Contains(counter)) return true;
            if (!Begins(counter, Counter + "CMP_")) return false;
            var name = counter.Substring(Counter.Length + 4);
            return name.EndsWith(Shifts, StringComparison.Ordinal) || Begins(name, "A3_") || (name.Length > 3 && Digit(name[0]) && Digit(name[1]) && name[2] == '_');
        }
        static readonly HashSet<string> sLeft = new HashSet<string>(Steps.Where(s => s.CanSkip && !IsTraining(s)).SelectMany(Counted));
        static IEnumerable<string> Counted(StoryStep step) => step.Leaves.Select(l => l.Split('=')[0]).Concat(step.Mark == null ? Nothing : new[] { step.Mark });

        // The host's words from Weaver, for everybody: in the third act Weaver is silent for a while.
        public const string Silent = "PAT_CMP_A3_SC01_Weaver_isMuted";

        // What a host tells the others about their career (HostStory.cs): all that the scenes ask for that play for everybody. Its order is the same on every PC with this build.
        public static readonly string[] Told = Enumerable.Range(First, Last - First + 1).SelectMany(r => new[] { ReachedAt(r), ShiftsAt(r) }).Concat(sLeft).Concat(new[] { Untrained, Silent }).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
        static readonly HashSet<string> sTold = new HashSet<string>(Told);
        public static bool IsTold(string counter) => sTold.Contains(counter);

        static string ReachedAt(int rank) => Counter + "Rank" + rank.ToString("00") + Reached;
        static string ShiftsAt(int rank) => Counter + "CMP_Rank" + rank.ToString("00") + Shifts;

        // The rank in PAT_Rank08_Reached or PAT_CMP_Rank08_ShiftTracker, or 0.
        public static int ReachedIn(string counter) { return Between(counter, Counter + "Rank", Reached); }
        public static int ShiftsIn(string counter) { return Between(counter, Counter + "CMP_Rank", Shifts); }

        // Whether a career whose story stands at this rank doesn't have that counter yet, for this condition. rank 0: nothing is hidden.
        // The union's evening is the one step that a shift at a later rank ends, so it doesn't look at those.
        public static bool Hides(string condition, string counter, int rank)
        {
            var reached = ReachedIn(counter);
            if (reached != 0) return rank != 0 && reached > rank;
            var shifts = ShiftsIn(counter);
            return shifts != 0 && ((rank != 0 && shifts > rank) || (condition == UnionAsks && shifts > Union));
        }

        // The steps that are over when the game has counted this one often enough. For a guest's notes: the two messages at rank 5 have the mark of the evening after them.
        public static StoryStep OverWith(string counter, int times) => Steps.FirstOrDefault(s => s.CanSkip && !PlaysAtOnce(s) && s.Mark == counter && times >= s.Marks);

        // The step that is over as soon as the game has started it, as nothing is counted at its end. work: at work, and not in the Hab.
        public static StoryStep OverOnce(string condition, bool work) => Steps.FirstOrDefault(s => s.CanSkip && PlaysAtOnce(s) && s.Asks == condition && (s.Place == StoryPlace.Bay) == work);

        // The step of the host's that this condition starts here too, or null. work: at work, and not in the Hab.
        public static StoryStep SharedBy(string condition, bool work) => Steps.FirstOrDefault(s => s.Shared && s.Asks == condition && (s.Place == StoryPlace.Bay) == work);

        // Whether one of the game's messages comes with a step of the story.
        public static bool Sends(string message) => Steps.Any(s => s.Sends.Contains(message));

        // Whether something waits here for the end of a scene that plays for everybody, by the mark that it leaves.
        public static bool EndsShared(string counter) => Steps.Any(s => s.Shared && s.Mark == counter);

        // For tests: what a career has counted that was played alone up to this step, at the moment when the game's list has it as the next one.
        public static Dictionary<string, int> Before(StoryStep next)
        {
            var all = new Career().After(Steps.TakeWhile(s => s != next).Where(s => s.CanSkip && s.Untrained != false).ToArray(), 0).ToDictionary(c => c.Key, c => c.Value);
            for (var rank = First; rank <= Last && (next.Rank == 0 || rank <= next.Rank); rank++)
            {
                all[ReachedAt(rank)] = 1;
                if (rank == next.Rank) { all.Remove(ShiftsAt(rank)); if (next.At != 0) all[ShiftsAt(rank)] = Math.Abs(next.At); }   // those of rank 17 without a count of their own ask for one shift
                else if (!all.ContainsKey(ShiftsAt(rank))) all[ShiftsAt(rank)] = 1;
            }
            if (next.Asks == StrikeAsks) all[StrikeChosen] = 1;   // a talk on the job board, before its shift
            return all;
        }

        static bool PlaysAtOnce(StoryStep step) => step.Mark == null || (step.Mark == UnionSeen && step.Place == StoryPlace.Bay);

        static readonly HashSet<string> sMarks = new HashSet<string>(Steps.Where(s => s.Mark != null).Select(s => s.Mark));
        public static bool IsTraining(StoryStep step) { return step.Rank >= First && Begins(step.Mark, "PAT_TUT_"); }

        // What a career has counted, as far as the story depends on it.
        public sealed class Career
        {
            const int LastTold = 6;   // the trainings up to this rank are over for whoever skipped the first one

            readonly bool[] mReached = new bool[Most + 2];
            readonly int[] mShifts = new int[Most + 2];
            readonly Dictionary<string, int> mMarks = new Dictionary<string, int>();   // how often it has counted what ends a step
            bool mUntrained;

            // One of its counters.
            public Career With(string counter, int times)
            {
                var reached = ReachedIn(counter); var shifts = ShiftsIn(counter);
                if (reached > 0 && reached <= Most) mReached[reached] = true;
                else if (shifts > 0 && shifts <= Most) mShifts[shifts] = times;
                else if (counter == Untrained) mUntrained = true;
                else if (sMarks.Contains(counter)) mMarks[counter] = times;
                return this;
            }

            // Whether a step is over here, for whoever is in the Hab.
            public bool Has(StoryStep step)
            {
                if (step.Mark != null && mMarks.TryGetValue(step.Mark, out var times) && times >= step.Marks) return true;
                return step.At < 0 ? mUntrained && IsTraining(step) && step.Rank <= LastTold : mShifts[step.Rank] > step.Until;
            }
            bool Ours(StoryStep step) => step.Untrained == null || step.Untrained == mUntrained;

            // The ranks that were passed without one counted shift, which only happens in somebody else's ship.
            public int[] Gaps => Enumerable.Range(First, Last - First + 1).Where(Gap).ToArray();
            bool Gap(int rank) => mReached[rank + 1] && mShifts[rank] == 0;
            public bool Young => !mReached[First + 1];   // it can't have one yet

            // The ranks whose steps don't come any more by themselves. Not the trainings: those wait. So nothing is missed at rank 12.
            // done: the steps that were played with a friend. Those can be skipped, so they aren't missed.
            public int[] Missed(ICollection<string> done) => Enumerable.Range(First, Last - First + 1).Where(r => (Gap(r) || LouWaits(r)) && Steps.Any(s => s.Rank == r && !IsTraining(s) && Ours(s) && !Has(s) && !done.Contains(s.Note))).ToArray();

            // Where the story stands, or 0 when it is where the career is: the first gap. Lou's visit about the truck is waited for as well.
            // START SHIFT is off until it was heard, but a talk of rank 11, 14 or 16 comes before it in the game's list, and then it never plays.
            // When the next gap is at rank 9 nothing comes in between, and that shift can count there.
            public int Rank => Enumerable.Range(First, Last - First + 1).FirstOrDefault(r => Gap(r) || LouWaits(r));
            bool LouWaits(int rank) => rank == Truck && mShifts[rank] == 1 && !(mMarks.TryGetValue(LouHeard, out var heard) && heard > 0) && mShifts[rank + 1] > 0 && mReached[rank + 2];

            // ---- What was played with a friend

            // The next steps of this career, one after the other, that were played with a friend. They can be skipped together.
            // back: whether the steps of ranks that it passed in other players' ships come back.
            public StoryStep[] Run(ICollection<string> done, bool back)
            {
                var run = new List<StoryStep>(); var rank = Array.LastIndexOf(mReached, true);
                foreach (var step in Steps)
                {
                    if (step.Rank > 0 && step.Rank < First || !Ours(step) || Has(step)) continue;
                    if (step.Rank > rank || (step.Rank == 0 && rank < Last)) break;
                    if (step.CanSkip && done.Contains(step.Note)) { if (Comes(step, true, rank)) run.Add(step); }
                    else if (Comes(step, back, rank)) break;
                }
                // Skipping sets the count of shifts on, and a step that nobody has seen must not get lost by that.
                while (run.Count > 0 && Steps.Any(s => s.Rank >= First && Ours(s) && !Has(s) && !run.Contains(s) && Comes(s, true, rank) && s.At >= 0 && Shifts(run, s.Rank) > s.Until)) run.RemoveAt(run.Count - 1);
                return run.ToArray();
            }

            // Whether a step that isn't over can still come.
            bool Comes(StoryStep step, bool back, int rank)
            {
                if (step.At < 0) return true;
                if (Gap(step.Rank)) return back || IsTraining(step);
                if (step.Rank == rank) return true;
                if (step.Asks == UnionAsks && !back && mShifts[Union + 1] > 0) return false;
                return step.Mark != null && step.Place != StoryPlace.Bay && mShifts[step.Rank] == step.At;   // the game asks for these without looking at the next rank
            }

            // How many shifts have to be counted at a rank once these steps are skipped.
            int Shifts(List<StoryStep> run, int rank)
            {
                var count = mShifts[rank];
                foreach (var step in run) if (step.Rank == rank) count = Math.Max(count, step.Place != StoryPlace.Bay && step.Mark == null ? step.At + 1 : step.At);
                // A rank that was passed over is done when nothing of it is left. Otherwise the story would stand there again.
                return count == 0 && rank >= First && rank <= Last && Gap(rank) && Steps.All(s => s.Rank != rank || !Ours(s) || Has(s) || run.Contains(s)) ? 1 : count;
            }

            // The game asks whether there is such a counter, also for one that is 0. And a career can have it from a try of its own that wasn't finished.
            public const int Gone = -1;

            // What has to be counted in this career after these steps are skipped, by the game's names. failed: the goals of Industrial Action, as it went with the friend.
            public KeyValuePair<string, int>[] After(StoryStep[] run, int failed)
            {
                var all = new Dictionary<string, int>(); var list = run.ToList();
                for (var rank = First; rank <= Last; rank++)
                {
                    var count = Shifts(list, rank);
                    if (count != mShifts[rank]) all[ShiftsAt(rank)] = count;
                }
                foreach (var step in run)
                {
                    foreach (var leaves in step.Leaves)
                    {
                        var at = leaves.IndexOf('='); var name = at < 0 ? leaves : leaves.Substring(0, at); var what = at < 0 ? "1" : leaves.Substring(at + 1);
                        var goals = what == "failed" ? failed : what == "won" ? Goals - failed : -1;
                        if (goals < 0) all[name] = int.Parse(what);
                        else all[name] = goals > 0 ? goals : Gone;
                    }
                    if (step.Mark != null && (step.Mark != UnionSeen || step.Place == StoryPlace.Evening)) all[step.Mark] = step.Marks;
                }
                return all.ToArray();
            }
        }

        static bool Digit(char c) { return c >= '0' && c <= '9'; }
        static bool Begins(string text, string with) { return text != null && text.StartsWith(with, StringComparison.Ordinal); }

        // The two digits between them, and nothing else.
        static int Between(string text, string before, string after)
        {
            if (text == null || text.Length != before.Length + 2 + after.Length || !Begins(text, before) || !text.EndsWith(after, StringComparison.Ordinal)) return 0;
            var tens = text[before.Length]; var ones = text[before.Length + 1];
            return Digit(tens) && Digit(ones) ? (tens - '0') * 10 + ones - '0' : 0;
        }
    }
}
