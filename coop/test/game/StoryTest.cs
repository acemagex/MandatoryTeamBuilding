// Test only: the story of a career whose player works in somebody else's ship (src\Story.cs). Both careers are the test's own, put at a rank with a
// count of shifts that would take hours to play. What each line proves: docs\game-tests.md.
//   -Role join -Career -Crew -Story guest   rank 5, with the union's evening due. Three shifts with the host: nothing of their own story plays, nothing of it is
//                                           counted, not even by START in the host's Hab, and the goals of Industrial Action stay out. Then alone: that evening comes
//   -Role solo -Career -Story gap           rank 9 without a shift at 7 and 8. The game's box asks on the job board whether the steps come back: NO, and it isn't asked
//                                           again. The co-op menu's switch. Then YES, and both ranks come back, one after the other, up to Lou and the ship doctor
//   -Role host -Career -Story told          rank 13, with the crew's evening due and somebody in the crew: they are told when it is over, and not before
//   -Role join -Career -Crew -Story known   the same career as a guest. The host says that this evening is over, so it is noted. Then alone: it waits, and the box asks. SKIP on
//                                           one copy of the career, PLAY on another. Both have counted the same afterwards
//   -Role join -Career -Crew -Story shared  the host's scenes for a guest whose own career has another one due: Lou's visit, which holds them at the terminal until it is over, a call
//                                           with a message, and an evening that ends with the host's start. Then one with an empty bay, for which the Hab loads again here
//                                           too. Nothing of it is counted in their career
//   -Role host -Career -Story crewskip      the host plays a step with an empty bay, and somebody in the crew is told that the Hab loads again. On a copy of the career the host
//                                           skips it, and they get the same ship again. Before that their line breaks for a moment
//   -Role solo -Career -Story skip          rank 8 with all of its steps noted, and then Industrial Action. SKIP leaves the messages and opens the ship doctor, and START SHIFT works
//   -Role join -Career -Crew -Story strikeguest  the same shift for a guest, with what the run before it recorded: the first talk, the talks of the host's goals, the suits and
//                                           salvage sites that go off, and the evening after it. The shift ends with the host's, and nothing of it is counted in their career
//   -Role join -Career -Crew -Story strikelate   a guest who comes in the middle of it, after three goals. Then the fourth, and in its talk the host is gone: all that is off goes on again
//   -Role host -Career -Crew -Story strike  the story's ship with somebody in the crew: its talk on the job board, its first talk in the bay, five goals of which two fail, and the
//                                           way home. It writes down every switch that the game throws, with its moment, and what the shift timer and the way home did
// What the game asks is noted right behind its answer: a step of the story starts only when one of its conditions is met.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Playables;
using State = BBI.Unity.Game.GameSession.GameState;

namespace ShipCoop
{
    static class StoryTest
    {
        const string Shifts = "_ShiftTracker", Hopes = "PAT_CMP_04_01_LouHopes_Night_Complete", Union = "PAT_CMP_05_01_LouUnionNewsletterSignup_Complete", UnionAsks = "PATCon_05_01_Night",
            Lou = "PAT_CMP_NONSEQ_ShipDoctor_VO", Doctor = "PAT_CMP_NONSEQ_ShipDoctorUnlocked", LouAsks = "PATCon_08_01_LouSpaceTruck_DAY_HABOnly", StartOff = "PATCon_08_01_LouShipDoctorIntro",
            LastMorning = "PATCon_CMP_A3_SC11_TheWayOut_DAY", Goal = "PAT_CMP_A3_SC07_", Chosen = "PAT_CMP_A3_SC06_IndustrialActionIntroVO_Complete", Finished = Goal + "Goal_CompletionTracker", Triggered = Goal + "Triggered", Talk58 = "PAT_CMP_NonSeq_Rank_05_08_End", Talk912 = "PAT_CMP_NonSeq_Rank_09_12_End", Talk1316 = "PAT_CMP_NonSeq_Rank_13_16_End";

        static Action<string> sSay;
        static bool sWatching;
        static readonly HashSet<PATConditionAsset> sMet = new HashSet<PATConditionAsset>();   // answered with yes since Forget
        static readonly List<string> sDue = new List<string>();                               // the story's among them, in their order
        static readonly HashSet<string> sThere = new HashSet<string>(), sPlayed = new HashSet<string>();   // all conditions and counters that the game had loaded, and the timelines that ran

        static PlayerProfile Profile { get { return CareerTest.Profile; } }
        static void Say(string what, bool ok) { sSay(what + ". RESULT " + (ok ? "PASS" : "FAIL")); }
        static string List(IEnumerable<string> names) { var all = names.ToArray(); return all.Length == 0 ? "none" : string.Join(", ", all); }

        // ---- What the career has counted

        static Dictionary<string, int> Counts() { return Profile.PlayerActionTrackerHistory.Where(c => c.Key != null).GroupBy(c => c.Key.name).ToDictionary(g => g.Key, g => g.Sum(c => c.Value)); }
        static int Count(string counter) { int times; return Counts().TryGetValue(counter, out times) ? times : 0; }
        static string[] Changed(Dictionary<string, int> from, Dictionary<string, int> to)
        {
            Func<Dictionary<string, int>, string, int> of = (counts, name) => { int times; return counts.TryGetValue(name, out times) ? times : 0; };
            return from.Keys.Union(to.Keys).Where(n => of(from, n) != of(to, n)).OrderBy(n => n).ToArray();
        }

        // The game has a counter only once something that asks for it is loaded.
        static PlayerActionTrackerAsset Counter(string name)
        {
            var counter = Resources.FindObjectsOfTypeAll<PlayerActionTrackerAsset>().FirstOrDefault(c => c.name == name);
            if (counter == null) throw new Exception("Story test: the game has no counter " + name + " here");
            return counter;
        }

        static void Save(string when)
        {
            string error = null;
            if (!PlayerProfileService.Instance.TrySavePlayerProfile(out error)) throw new Exception("Story test: couldn't save " + when + ": " + error);
        }

        // Puts the career at a rank as if it had been played up to there, and opens it from its file, as after a new start of the game.
        static IEnumerator Stand(int rank, params string[] counted)
        {
            AccessTools.Method(typeof(PlayerProfileService), "DoSkipToRank").Invoke(PlayerProfileService.Instance, new object[] { Profile, rank });
            yield return CareerTest.Load(true, 1, sSay);
            yield return CareerTest.Until(() => Campaign.InHab, 60, "the Hab");
            yield return Look(8);
            for (var r = StoryBook.First; r <= rank; r++) Profile.PlayerActionTrackerHistory[Counter("PAT_Rank" + r.ToString("00") + "_Reached")] = 1;
            foreach (var one in counted) { var at = one.IndexOf(' '); Profile.PlayerActionTrackerHistory[Counter(one.Substring(0, at))] = int.Parse(one.Substring(at + 1)); }
            var made = Counts();
            Save("the career at rank " + rank);
            yield return FromFile(made);
            ReadMessages();
            Say("STANDS at rank " + Profile.CurrentCertificationRank + " with " + string.Join(", ", counted), Profile.CurrentCertificationRank == rank);
        }

        // Each rank brings messages, and most of them greet their player in a box of their own at the next waking up. Whoever played up to here has read them. A career that was
        // lifted here gets them all at once when its file is opened, 23 boxes at rank 20, and again at every opening until they are saved as read. The three that every career
        // of the tests begins with stay unread.
        static void ReadMessages()
        {
            var inventory = Profile.NarrativeInventory; var late = inventory.ReconciledMessages.ToArray();
            foreach (var one in late) inventory.AddReconciledMessageToRead(one);
            inventory.ReconciledMessages.Clear();   // one that two ranks bring is in there twice
            Save("with the messages of its ranks read");
            var left = inventory.UnreadMessages.Values.Count(m => m.Asset != null && m.Asset.IsHabGreeting);
            sSay("Read " + late.Length + " messages of the ranks up to here, of which " + late.Count(m => m.IsHabGreeting) + " would have greeted. Still to greet: " + left);
        }

        // To the main menu, and the career from its file. It has to have the same counters.
        static IEnumerator FromFile(Dictionary<string, int> had)
        {
            yield return KeepTest.ToMenu();
            yield return CareerTest.Prepare(sSay);
            var changed = Changed(had, Counts());
            Say("FROM ITS FILE the career has the same counters, changed: " + List(changed), changed.Length == 0);
        }

        // ---- What the game asks and plays

        static void Watch()
        {
            if (sWatching) return;
            sWatching = true;
            new Harmony("shipcoop.tests.story").Patch(AccessTools.Method(typeof(PATConditionAsset), "AreConditionsMet"), postfix: new HarmonyMethod(typeof(StoryTest), "Answered") { priority = Priority.Last });
        }
        static void Answered(PATConditionAsset __instance, bool __result) { if (__result && sMet.Add(__instance) && StoryBook.IsStory(__instance.name)) sDue.Add(__instance.name); }
        static void Forget() { sMet.Clear(); sDue.Clear(); }

        static HabAfterShiftAsset Evening()
        {
            var hab = CrewTest.InScene<Hab3DController>();
            return hab == null ? null : (HabAfterShiftAsset)AccessTools.Field(typeof(Hab3DController), "mCurrentAfterShiftData").GetValue(hab);
        }
        static string EveningNow() { var evening = Evening(); return evening == null ? "none" : evening.name; }

        // The evening that is due, as its player goes through it. Until then the game only says that there is a message: the scene begins with the button at the intercom. At its
        // end the game goes to bed by itself, and START SHIFT is back the next morning. When the host's start cuts it off, this ends too.
        static IEnumerator Played(Action begun = null)
        {
            yield return Until(() => Game.Loading, 8);
            yield return Until(() => Game.Loading || !SkipTalk.Speaks(), 40);   // "you have a message", or the line that would begin is turned down
            if (Game.Loading || Evening() == null) yield break;
            var began = Time.realtimeSinceStartup; var hab = CrewTest.InScene<Hab3DController>(); var scene = EveningNow();
            hab.TryStartAfterShiftSequence();
            foreach (var button in EveningTest.Terminal()) button.SetActive(false);
            if (begun != null) begun();
            yield return Until(() => Game.Loading || Evening() == null, 150);
            sSay("Played " + scene + " for " + (Time.realtimeSinceStartup - began).ToString("F0") + " s: " + (Game.Loading ? "cut off by a loading" : Evening() == null ? "over" : "STILL ON"));
        }
        static IEnumerator NextMorning()
        {
            var hab = CrewTest.InScene<Hab3DController>();
            yield return Until(() => Game.Loading || EveningTest.Morning(hab), 40);
            yield return Look(4);
        }

        // The Hab after a loading that the mod began. The game moves only a bay on by itself: a Hab stays black until somebody presses a key, whether or not the screen asks for it.
        static IEnumerator Opened(string which) { return CareerTest.Until(() => { Game.PressAnyKey(); return Campaign.InHab && !Game.Loading && GameSession.CurrentGameState != State.LoadingComplete; }, 120, which); }

        // Until it is so, or the time is over: the line after it says which. Notes twice a second what is loaded and what runs. And it gives this player air, as nobody buys any
        // here: it lasts 6 min 40 s, and the shift of Industrial Action 10 minutes.
        static IEnumerator Until(Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds, next = 0;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                if (Time.realtimeSinceStartup > next)
                {
                    next = Time.realtimeSinceStartup + 0.5f;
                    foreach (var one in Resources.FindObjectsOfTypeAll<PlayableDirector>()) if (one.playableAsset != null && one.state == PlayState.Playing && sPlayed.Add(one.playableAsset.name)) sSay("Timeline: " + one.playableAsset.name + " in " + one.name);
                    var air = CareerTest.Working ? HazardTest.Breathe(0.5f) : -1;
                    if (air >= 0) sSay("This player's air is filled up: " + air.ToString("F0") + " was left");
                }
                yield return null;
            }
        }

        static IEnumerator Look(float seconds)
        {
            yield return Until(() => false, seconds);
            foreach (var one in Resources.FindObjectsOfTypeAll<PATConditionAsset>()) sThere.Add(one.name);
            foreach (var one in Resources.FindObjectsOfTypeAll<PlayerActionTrackerAsset>()) sThere.Add(one.name);
        }

        static void AllThere()
        {
            var missing = StoryBook.Steps.SelectMany(s => new[] { s.Asks, s.Mark }).Where(n => n != null && !sThere.Contains(n)).Distinct().ToArray();
            Say("NAMES of the story's steps that the game never had loaded: " + List(missing) + "; timelines that ran: " + List(sPlayed.OrderBy(n => n)), missing.Length == 0);
        }

        // ---- A step that is over for the host

        static StoryStep StepOf(string note) { return StoryBook.Steps.First(s => s.Note == note); }
        static readonly string[] sTruck = { "08_00_WeaverSpaceTruck_DAY", "08_01_KaitoOnEdge_BAYOnly", "08_01_LouSpaceTruck_DAY_HABOnly" }, sStrike = { "CMP_A3_SC07_IndustrialAction_VO", "CMP_A3_SC08_IndustrialActionOutro" };
        const string Commiserates = "13_01_CrewCommiserates_NIGHT";

        // What a career has counted that was played alone up to this step, which comes next. The evenings that are drawn by lot are over too, so none of them takes its place.
        static string[] UpTo(StoryStep next)
        {
            var all = new StoryBook.Career().After(StoryBook.Steps.TakeWhile(s => s != next).Where(s => s.CanSkip && s.Untrained != false).ToArray(), 0).ToDictionary(c => c.Key, c => c.Value);
            for (var rank = StoryBook.First; rank <= StoryBook.Last; rank++)
            {
                var shifts = "PAT_CMP_Rank" + rank.ToString("00") + Shifts;
                if (rank == next.Rank) { all.Remove(shifts); if (next.Until > 0) all[shifts] = next.Until; }
                else if ((next.Rank == 0 || rank < next.Rank) && !all.ContainsKey(shifts)) all[shifts] = 1;
            }
            all["PAT_CMP_Overall" + Shifts] = 20;
            foreach (var talk in new[] { Talk58, Talk912, Talk1316 }) all[talk] = 2;
            return all.Select(c => c.Key + " " + c.Value).ToArray();
        }

        // The evening is played to its end, and only then somebody hears of it.
        static IEnumerator Told(Coop coop, string folder)
        {
            var step = StepOf(Commiserates);
            yield return Stand(13, UpTo(step));
            Story.Told.Clear(); Forget();
            coop.Connect(true, "127.0.0.1");
            yield return CareerTest.Until(() => coop.WithOthers, 60, "somebody in the crew");
            yield return CareerTest.Load(true, 1, sSay);
            yield return Until(() => { Game.PressAnyKey(); return Evening() != null; }, 40);
            var before = List(Story.Told);
            Say("THE HOST'S EVENING " + EveningNow() + " is on, told so far " + before, Evening() != null && before == "none");
            CareerTest.Shot(folder, 1);
            yield return Played();
            yield return Look(5);
            Say("OVER for the host: counted " + Count(step.Mark) + ", told " + List(Story.Told), Count(step.Mark) == 1 && List(Story.Told) == Commiserates);
        }

        static string CareerFile { get { return SaveFile.MakePlayerProfileFilePath(Profile.ProfileName); } }
        static int Copies() { var folder = System.IO.Path.Combine(Keeping.Folder, Backups.Folder); return System.IO.Directory.Exists(folder) ? System.IO.Directory.GetDirectories(folder).Length : 0; }
        static bool HasMessage(string name) { var message = Resources.FindObjectsOfTypeAll<NarrativeMessageAsset>().FirstOrDefault(m => m.name == name); return message != null && Profile.NarrativeInventory.HasMessage(message); }

        // The box about steps that were played with a friend, and the Hab that loads after its answer. Only SKIP writes into the career, so only SKIP copies the saves first.
        static IEnumerator AskedToSkip(string folder, int picture, bool skip, string with)
        {
            var prompt = CrewTest.Prompt(); var asks = prompt == null ? "nothing" : prompt.name; var known = List(Story.Known.Select(s => s.Note)); var copies = Copies();
            Say("THE QUESTION whether to skip " + known + ": shown " + StoryAskFeature.Shown + ", its box asks " + asks + ", held back " + Story.Held + ", due " + List(sDue), StoryAskFeature.Shown && asks == StoryWords.Known && known == with && !sDue.Any(d => Story.Known.Any(s => s.Asks == d)));
            yield return Steps.Seconds(1);
            CareerTest.Shot(folder, picture);
            yield return Steps.Seconds(1);
            Forget();
            if (prompt != null) { if (skip) prompt.Confirm(); else prompt.Decline(); }
            yield return Until(() => Game.Loading, 10);
            var loads = Game.Loading;
            yield return Opened("the Hab after the answer");
            Say("ANSWERED " + (skip ? "SKIP" : "PLAY") + ": the Hab loaded again " + loads + ", copies of the saves " + copies + " then " + Copies(), loads && (skip ? Copies() > 0 : Copies() == copies));
        }

        // START SHIFT takes its key, and the box doesn't come again.
        static IEnumerator Starts(string folder, int picture)
        {
            yield return CrewTest.ToTheBoard(folder, sSay);
            yield return Until(() => StoryAskFeature.Shown, 5);
            Say("ON THE BOARD again: asked again " + StoryAskFeature.Shown + ", still to skip " + List(Story.Known.Select(s => s.Note)) + ", the board listens " + BoardListens(), !StoryAskFeature.Shown && Story.Known.Length == 0 && BoardListens());
            CareerTest.Shot(folder, picture);
        }

        static IEnumerator Known(Coop coop, string folder)
        {
            var step = StepOf(Commiserates); var place = Array.IndexOf(StoryBook.Steps, step);
            yield return Stand(13, UpTo(step));
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 300, "the host's shift");
            yield return Look(5);
            HazardTest.Order(coop, 33, Vector3.zero, place);
            yield return Until(() => Story.Done.Count > 0, 10);
            HazardTest.Order(coop, 33, Vector3.zero, Array.IndexOf(StoryBook.Steps, StepOf("07_01_ReturnToNormal")));   // this career has had that one
            yield return Look(3);
            StoryDone done; Story.Done.TryGetValue(step.Note, out done);
            Say("NOTED while in the host's ship: " + List(Story.Done.Keys) + (done == null ? "" : ", with \"" + done.With + "\" on " + done.Date) + ", counted here " + Count(step.Mark), Story.Done.Count == 1 && done != null && done.With != "" && Count(step.Mark) == 0);
            yield return KeepTest.ToMenu();
            coop.Disconnect();
            yield return CareerTest.Prepare(sSay);
            var copy = System.IO.Path.Combine(folder, "career before the answer"); System.IO.File.Copy(CareerFile, copy, true);

            Forget();
            yield return ToTheQuestion(folder);
            Say("THE EVENING waits for the answer: scene " + EveningNow(), Evening() == null);
            yield return AskedToSkip(folder, 1, true, Commiserates);
            yield return Look(12);
            Say("SKIPPED: scene " + EveningNow() + ", due " + List(sDue) + ", counted " + Count(step.Mark), Evening() == null && !sDue.Contains(step.Asks) && Count(step.Mark) == 1);
            yield return Starts(folder, 2);
            yield return KeepTest.ToMenu();
            yield return CareerTest.Prepare(sSay);   // from its file
            var skipped = Counts();

            yield return KeepTest.ToMenu();
            System.IO.File.Copy(copy, CareerFile, true);
            Forget();
            yield return ToTheQuestion(folder);
            yield return AskedToSkip(folder, 3, false, Commiserates);
            yield return Until(() => { Game.PressAnyKey(); return Evening() != null; }, 40);
            Say("PLAYED: scene " + EveningNow() + ", still noted " + List(Story.Done.Keys), Evening() != null && Story.Done.Count == 0);
            CareerTest.Shot(folder, 4);
            yield return Played();
            yield return NextMorning();
            yield return Starts(folder, 5);
            yield return KeepTest.ToMenu();
            yield return CareerTest.Prepare(sSay);
            var differ = Changed(skipped, Counts());
            Say("SKIPPED AND PLAYED have counted the same, but for " + List(differ), Count(step.Mark) == 1 && differ.All(d => !StoryBook.StaysOut(d) && StoryBook.Steps.All(s => s.Mark != d && !s.Leaves.Any(l => l.Split('=')[0] == d))));
        }

        // Everything that skipping writes has to be loaded in the Hab. What isn't can't be skipped there.
        static void SkipNames()
        {
            var counters = new HashSet<string>(Resources.FindObjectsOfTypeAll<PlayerActionTrackerAsset>().Select(c => c.name)); var messages = new HashSet<string>(Resources.FindObjectsOfTypeAll<NarrativeMessageAsset>().Select(m => m.name));
            var missing = StoryBook.Steps.Where(s => s.CanSkip).SelectMany(s => s.Leaves.Select(l => l.Split('=')[0]).Concat(new[] { s.Mark }).Where(c => c != null && !counters.Contains(c)).Concat(s.Sends.Where(m => !messages.Contains(m)))).Distinct().ToArray();
            Say("IN THE HAB is loaded what skipping writes, but for " + List(missing), missing.Length == 0);
        }

        // As the host has told it, on an evening with Bob.
        static void Note(string[] notes, int failed)
        {
            var file = System.IO.Path.Combine(Keeping.Folder, StoryNotes.FileName); var all = new StoryNotes(file);
            foreach (var note in notes) all.Add(Profile.ProfileName, StepOf(note), new StoryDone { Date = "2026-12-27", With = "Bob", Failed = StepOf(note).Marks == StoryBook.Goals ? failed : 0 });
            all.Save(); Story.TestNotes(file);
        }

        // The host's story with somebody in the crew. First they play a step with an empty bay, and the others are told before the Hab loads again. Then, on a copy of
        // the same career, they skip it with a half-finished ship in the bay. Before that the line to the others breaks for a moment.
        static IEnumerator CrewSkip(Coop coop, string folder)
        {
            var step = StepOf(Commiserates);
            yield return Stand(13, UpTo(step));
            Note(new[] { Commiserates }, 0);   // so it waits for the answer, also in the first Hab
            var copy = System.IO.Path.Combine(folder, "career before the answer"); System.IO.File.Copy(CareerFile, copy, true);
            coop.Connect(true, "127.0.0.1");
            yield return CareerTest.Until(() => coop.WithOthers, 60, "somebody in the crew");

            Forget();
            yield return ToTheQuestion(folder);
            int reloads = Story.Reloads, told = Story.Tales; var empty = coop.Level == null;
            yield return AskedToSkip(folder, 3, false, Commiserates);
            Say("THE CREW after PLAY with an empty bay (" + empty + "): told that the Hab loads again " + (Story.Reloads - reloads) + " time(s), and where the story stands " + (Story.Tales - told) + " time(s), still held back " + List(Story.Now == null ? new string[0] : Story.Now.Held.Select(h => StoryBook.Steps[h].Note)),
                empty && coop.Level == null && coop.WithOthers && Story.Reloads == reloads + 1 && Story.Tales > told && Story.Now != null && Story.Now.Held.Length == 0);
            yield return Until(() => { Game.PressAnyKey(); return Evening() != null; }, 40);
            Say("THE HOST'S EVENING after it: " + EveningNow() + ", due " + List(sDue), Evening() != null && sDue.Contains(step.Asks));

            yield return KeepTest.ToMenu();
            System.IO.File.Copy(copy, CareerFile, true);
            Note(new[] { Commiserates }, 0);
            yield return CareerTest.Prepare(sSay);
            yield return CareerTest.Load(false, 1, sSay);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 240, "the host's ship");
            yield return Look(5);

            HazardTest.Order(coop, 31, Vector3.zero, 0);
            yield return Look(2);
            var tales = Story.Tales; var line = ((IEnumerable)AccessTools.Field(typeof(Session), "mPeers").GetValue(coop.Session)).Cast<object>().First();
            AccessTools.Method(AccessTools.Inner(typeof(Session), "Peer"), "Close").Invoke(line, new object[] { "the test" });
            yield return Until(() => coop.WithOthers && Story.Tales > tales, 30);
            Say("BACK AFTER A MOMENT, and told again where the story stands " + (Story.Tales - tales) + " time(s), in the crew " + coop.WithOthers, coop.WithOthers && Story.Tales > tales);

            CareerTest.SendToHab();
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 30, "the end of the shift");
            yield return Look(8);
            yield return KeepTest.Home();
            Forget();
            yield return CrewTest.ToTheBoard(folder, sSay);
            yield return Until(() => StoryAskFeature.Shown, 8);
            var visit = coop.Visit; var round = HabCrew.Now == null ? 0 : HabCrew.Now.Round; reloads = Story.Reloads;
            yield return AskedToSkip(folder, 1, true, Commiserates);
            yield return Until(() => coop.ShipReady && HabCrew.Now != null && HabCrew.Now.Round != 0, 60);
            yield return Look(12);
            var stay = HabCrew.Now == null ? 0 : HabCrew.Now.Round;
            Say("THE CREW after SKIP: the ship is shared anew " + (coop.Visit != visit) + ", from the Hab on " + (coop.Level != null && coop.Level.HabStart) + ", a new stay in the Hab " + (stay != round) + ", told of it " + (Story.Reloads - reloads) + " time(s), in the crew " + coop.WithOthers + ", counted " + Count(step.Mark) + ", due " + List(sDue),
                Story.Reloads == reloads + 1 && visit != 0 && coop.Visit != 0 && coop.Visit != visit && coop.Level != null && coop.Level.Visit == coop.Visit && coop.Level.HabStart && stay != 0 && stay != round && coop.WithOthers && Count(step.Mark) == 1 && !sDue.Contains(step.Asks));
            yield return Starts(folder, 2);
        }

        static IEnumerator Skip(string folder)
        {
            yield return Stand(8, UpTo(StepOf(sTruck[0])));
            Note(sTruck, 0);
            Forget();
            yield return ToTheQuestion(folder);
            SkipNames();
            yield return AskedToSkip(folder, 1, true, List(sTruck));
            yield return Look(12);
            Say("RANK 8 skipped: shifts " + Count("PAT_CMP_Rank08" + Shifts) + ", Lou heard " + Count(Lou) + ", the ship doctor open " + Count(Doctor) + ", the message " + HasMessage("NARCON_Message_Union_LouInterview") + ", due " + List(sDue),
                Count("PAT_CMP_Rank08" + Shifts) == 1 && Count(Lou) == 1 && Count(Doctor) == 1 && HasMessage("NARCON_Message_Union_LouInterview") && !sDue.Any(d => d.StartsWith("PATCon_08_", StringComparison.Ordinal) && !d.EndsWith("_Complete", StringComparison.Ordinal)));
            yield return Starts(folder, 2);
            Forget();
            CrewTest.Pick();
            yield return CrewTest.Press("ClaimNewShipButtonClicked", sSay);
            yield return CareerTest.Until(() => CareerTest.Working, 180, "a shift alone");
            yield return Look(20);
            Say("A SHIFT after it: due " + List(sDue) + ", shifts at rank 8 " + Count("PAT_CMP_Rank08" + Shifts), !sDue.Contains("PATCon_08_01_KaitoOnEdge_BAYOnly") && Count("PAT_CMP_Rank08" + Shifts) == 2);
            yield return KeepTest.ToMenu();
            yield return CareerTest.Prepare(sSay);

            yield return Stand(20, UpTo(StepOf(sStrike[0])));
            Note(sStrike, 2);
            Forget();
            yield return ToTheQuestion(folder);
            Say("INDUSTRIAL ACTION is on the job board before it: " + StrikeShown(), StrikeShown());
            yield return AskedToSkip(folder, 3, true, List(sStrike.Concat(new[] { sStrike[1], sStrike[1] })));
            yield return Look(12);
            Say("INDUSTRIAL ACTION skipped: goals " + Count(Finished) + ", failed " + Count(StoryBook.GoalsFailed) + ", scene " + EveningNow() + ", due " + List(sDue), Count(Finished) == 5 && Count(StoryBook.GoalsFailed) == 2 && Evening() == null && !sDue.Any(d => d.Contains("_SC07_") || d.Contains("_SC08_")));
            // What comes next is the story's last morning. It keeps START SHIFT off until its player has done what it asks for, so there is no way to the job board now.
            Forget();
            yield return CrewTest.GetUp(folder, sSay);
            yield return Until(() => sDue.Contains(LastMorning), 30);
            CareerTest.Shot(folder, 4);
            Say("AND it is gone from the job board: " + !StrikeShown() + ", and the morning after it is the last one: due " + List(sDue), !StrikeShown() && sDue.Contains(LastMorning));
        }

        // ---- The host's scenes on a guest's PC. The stand-in only says where the host's story stands: what plays comes from this PC's own game

        // The recorded host has a pace of its own, and waits with the countdown of each stay in the Hab until the test is done there, two minutes at most.
        static void GoOn(Coop coop) { HazardTest.Order(coop, 26, Vector3.zero, 1); }
        // It never finishes a scene by itself: the test has to say when the host's story has gone on, as a real host does. works: said during a shift.
        static void Stands(Coop coop, StoryStep next, bool works = false) { HazardTest.Order(coop, 29, Vector3.zero, Array.IndexOf(StoryBook.Steps, next) + (works ? 100 : 0)); }
        static string Blocked()
        {
            var hab = CrewTest.InScene<Hab3DController>(); var blocked = hab == null ? null : (System.Collections.ICollection)AccessTools.Field(typeof(Hab3DController), "mBlockedCameras").GetValue(hab);
            return blocked == null ? "no Hab" : blocked.Count.ToString();
        }

        static IEnumerator Shared(Coop coop, string folder)
        {
            StoryStep lou = StepOf("08_01_LouSpaceTruck_DAY_HABOnly"), call = StepOf("08_01_KaitoOnEdge_BAYOnly"), evening = StepOf(Commiserates);
            yield return Stand(5, "PAT_CMP_Rank04" + Shifts + " 2", "PAT_CMP_Rank05" + Shifts + " 1", "PAT_CMP_Overall" + Shifts + " 3", Hopes + " 1");
            var before = Counts(); Forget(); Story.Unanswered.Clear(); Story.Sounded.Clear();
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 300, "the host's first shift");
            Stands(coop, lou, true);
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 300, "the end of the host's first shift");
            yield return Look(8);
            yield return KeepTest.Home();
            yield return Look(3);
            Say("THE HAB before the host's morning: evening scene " + EveningNow() + ", due " + List(sDue), Story.Away && Evening() == null && sDue.Count == 0);

            // Lou's visit ends with something that the player does on the truck's screen, and a guest's terminal may not have that one. So it stays with the host.
            var free = Blocked();
            yield return CrewTest.GetUp(folder, sSay);
            yield return Look(10);
            CareerTest.Shot(folder, 1);
            Say("LOU'S VISIT stays with the host: due " + List(sDue) + ", cameras blocked " + free + ", then " + Blocked() + ", spoken here " + List(Story.Sounded) + ", counted here " + Count(Lou) + " and the ship doctor " + Count(Doctor),
                !sDue.Contains(LouAsks) && !sDue.Contains(UnionAsks) && Blocked() == free && Story.Sounded.Count == 0 && Count(Lou) == 0 && Count(Doctor) == 0);
            HazardTest.Order(coop, 33, Vector3.zero, Array.IndexOf(StoryBook.Steps, lou));   // the host has had it now
            yield return Until(() => Story.Done.ContainsKey(lou.Note), 10);
            Say("LOU'S VISIT is noted for this career, to play or to skip later: " + List(Story.Done.Keys), Story.Done.ContainsKey(lou.Note));
            yield return BoardTest.Hold(sSay);
            yield return Look(5);
            Say("THE JOB BOARD opens in that Hab, screens: " + string.Join(", ", CrewTest.Views()), CrewTest.Views().Contains("Job Board"));
            CareerTest.Shot(folder, 2);

            Forget(); Stands(coop, call);
            yield return Steps.Seconds(2);
            GoOn(coop);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 300, "the host's second shift");
            yield return Look(2);   // the call begins with the shift, and the recorded one lasts 8 s
            CareerTest.Shot(folder, 3);
            yield return Look(10);
            Say("THE HOST'S CALL: due " + List(sDue) + ", its message in this inbox " + HasMessage(call.Sends[0]) + ", kept out " + Story.Unsent, List(sDue) == call.Asks && !HasMessage(call.Sends[0]) && Story.Unsent > 0);

            Forget(); Stands(coop, evening);
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 300, "the end of the host's second shift");
            yield return Look(8);
            yield return KeepTest.Home();
            yield return Until(() => Evening() != null, 30);
            var scene = EveningNow();
            CareerTest.Shot(folder, 4);
            Say("THE HOST'S EVENING: " + scene + ", due " + List(sDue), scene != "none" && List(sDue) == evening.Asks);
            var began = 0f;
            yield return Played(() => { began = Time.realtimeSinceStartup; GoOn(coop); });   // so the host starts about 5 s into the scene, which is 61 s long
            var ran = began == 0 ? 0 : Time.realtimeSinceStartup - began;
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 300, "the host's third shift");
            yield return Look(8);
            Say("THE HOST'S START takes this player along out of the Hab: in the middle of the scene, after " + ran.ToString("F0") + " s of it, working " + CareerTest.Working + ", " + ShiftNow(), ran > 0 && ran < 30 && CareerTest.Working);
            CareerTest.Shot(folder, 5);
            Stands(coop, StepOf("14_01_UnionNewsCrackdown"), true);   // no host starts before their own evening is over, and nothing is due in the Hab after this
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 300, "the end of the host's third shift");
            yield return Look(8);
            yield return KeepTest.Home(folder, 9);   // the loading screen after an ordinary shift, to hold beside picture 6
            yield return CrewTest.ToTheBoard(folder, sSay);
            Say("START SHIFT takes its key after an evening that was cut off, screens: " + string.Join(", ", CrewTest.Views()), CrewTest.Views().Contains("Job Board"));
            CrewTest.Push("ContinueShipButtonClicked");   // READY, on the page of the host's ship
            yield return Look(3);
            Say("READY counts after that evening: this player is ready " + HabCrew.SaysReady, HabCrew.SaysReady);
            HabCrew.Set(false);
            yield return Look(1);
            yield return EmptyBay(coop, folder);
            var own = Changed(before, Counts()).Where(StoryBook.StaysOut).ToArray();
            Say("COUNTED of the story in this career: " + List(own) + ", its own evening is still due, seen " + Count(Union), own.Length == 0 && Count(Union) == 0);
            Say("ANSWERED by this career and not by the host's: " + List(Story.Unanswered), Story.Unanswered.All(n => n == "PAT_inHab"));
        }

        // The host has no ship any more and plays the next part of their story. So the Hab loads again here too, and that evening comes.
        static IEnumerator EmptyBay(Coop coop, string folder)
        {
            var pressed = HabReload.Pressed; var next = StepOf("16_01_LouResolveWaning_NIGHT"); var words = StoryWords.HabAgain("", true); var loaded = HabReload.Loaded; var offers = Offers(); var shifts = Main.Instance.MainSettings.PlayerSettings.ShiftEndedAction.name; var ended = Count(shifts);
            Forget();
            SceneLoader.Instance.LoadScreenToggleEnabled = true;   // as a player has it: the loading screen comes and waits for a key
            HazardTest.Order(coop, 32, Vector3.zero, Array.IndexOf(StoryBook.Steps, next));
            yield return Until(() => coop.TellingOf(words), 10);
            bool told = coop.TellingOf(words), soon = Game.Loading; var asked = Time.realtimeSinceStartup;
            yield return Steps.Seconds(1);
            CareerTest.Shot(folder, 7);
            yield return Until(() => Game.Loading, (float)HabWait.Longest + 10);   // that long while an evening is still on here
            var read = Time.realtimeSinceStartup - asked; var loads = Game.Loading;
            Say("A WORD BEFORE the host's Hab loads again: " + told + ", and " + read.ToString("F1") + " s to read it, then this one loads " + loads, told && !soon && loads && read > 4);
            yield return Until(() => GameSession.CurrentGameState == State.LoadingComplete, 60);
            var asks = SceneLoader.Instance.LoadScreenVisible;
            yield return Steps.Seconds(0.5f);
            CareerTest.Shot(folder, 6);
            yield return Until(() => HabReload.Pressed > pressed && !Game.Loading && GameSession.CurrentGameState != State.LoadingComplete, 10);   // nobody presses a key here
            Say("THE LOADING SCREEN was there " + asks + ", and the mod pressed on from it " + (HabReload.Pressed - pressed) + " time(s), state " + GameSession.CurrentGameState,
                asks && HabReload.Pressed == pressed + 1 && GameSession.CurrentGameState != State.LoadingComplete);
            yield return Opened("the host's Hab once more");
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            yield return Until(() => Evening() != null, 40);
            yield return Look(5);
            CareerTest.Shot(folder, 8);
            Say("THE ROOM can be seen after that: " + string.Join(", ", CrewTest.Views()), !CrewTest.Views().Contains("WakeUpFade") && !SceneLoader.Instance.LoadScreenVisible);
            Say("THE HOST'S EVENING with an empty bay: " + EveningNow() + ", due " + List(sDue) + ", loaded " + (HabReload.Loaded - loaded) + " time(s), away " + Story.Away + ", " + ShiftNow(), Evening() != null && List(sDue) == next.Asks && HabReload.Loaded == loaded + 1 && Story.Away && Campaign.InHab);
            var now = Offers();
            Say("THIS CAREER after it: shifts ended " + ended + ", then " + Count(shifts) + ", its own job offers and their shifts " + offers + (now == offers ? ", the same" : ", then " + now), Count(shifts) == ended && now == offers && offers != "none");
            yield return Played();
            yield return NextMorning();
            yield return CrewTest.ToTheBoard(folder, sSay);
            Say("THE JOB BOARD opens after that evening too, screens: " + string.Join(", ", CrewTest.Views()), CrewTest.Views().Contains("Job Board"));
        }

        // The ships on offer in this career, each with the shifts that it is still there for.
        static string Offers() { return List(Profile.ShipClassToAvailablePreviewsMap.Values.SelectMany(p => p).Where(p => p != null).Select(p => p.Seed + " for " + p.DaysRemaining)); }

        // Whether one of the host's scenes is running here.

        // ---- Industrial Action, as the host

        static readonly List<string> sSwitches = new List<string>();   // the ship's own counters in the order in which the game counts them, with the second and by how much
        static float sSince = -1;
        static void Counted(PlayerActionTrackerEvent __0)
        {
            if (sSince < 0 || __0 == null || __0.TrackingAsset == null || !__0.TrackingAsset.name.StartsWith(Goal, StringComparison.Ordinal) || sSwitches.Count >= 500) return;
            sSwitches.Add(__0.TrackingAsset.name.Substring(Goal.Length));
            sSay("Switch at " + (Time.realtimeSinceStartup - sSince).ToString("F1") + " s: " + __0.TrackingAsset.name.Substring(Goal.Length) + ", now " + (Story.Away ? Story.Times(__0.TrackingAsset.name) : Count(__0.TrackingAsset.name)) + ", " + ShiftNow());
        }

        static string ShiftNow() { return "state " + GameSession.CurrentGameState + ", " + CareerTest.Timer(); }

        // The scenes of this ship that are running.
        static bool Talks() { return Resources.FindObjectsOfTypeAll<PlayableDirector>().Any(d => d.playableAsset != null && d.state == PlayState.Playing && d.playableAsset.name.Contains("_SC07_")); }

        // Until nothing was said for a while, the shift is over, or it went on for too long.
        static IEnumerator Quiet(float most)
        {
            float start = Time.realtimeSinceStartup, talked = start, next = 0;
            yield return Until(() =>
            {
                if (Time.realtimeSinceStartup > next) { next = Time.realtimeSinceStartup + 0.5f; if (Talks()) talked = Time.realtimeSinceStartup; }
                return Time.realtimeSinceStartup - talked > 6 || GameSession.CurrentGameState == State.GameComplete;
            }, most);
            sSay("Quiet after " + (Time.realtimeSinceStartup - start).ToString("F0") + " of at most " + most + " s, " + ShiftNow());
        }

        static IEnumerator Strike(Coop coop, string folder)
        {
            var step = StepOf(sStrike[0]); var fails = new[] { false, true, false, true, false };
            yield return Stand(20, UpTo(step));
            Switches();
            Story.Told.Clear(); Forget();
            coop.Connect(true, "127.0.0.1");
            yield return CareerTest.Until(() => coop.WithOthers, 60, "somebody in the crew");
            yield return CareerTest.Load(true, 1, sSay);
            yield return CareerTest.Until(() => Campaign.InHab, 60, "the Hab");
            yield return CareerTest.Until(() => Profile.IndustrialActionShips.Values.Any(s => s != null), 60, "the story's ship");
            yield return Look(8);
            var ship = Profile.IndustrialActionShips.Values.First(s => s != null);
            // As a player starts it. The game's box leads to a talk of a minute on the job board. It counts what the first talk in the bay waits for, and only its end starts
            // the shift. With a crew all of that comes after the countdown.
            yield return CrewTest.ToTheBoard(folder, sSay);
            if (!CrewTest.Views().Contains("Job Board")) throw new Exception("Story test: the job board isn't open, and everything after this is about the ship on it");
            sSince = Time.realtimeSinceStartup;
            var shown = StrikeShown(); var picked = CrewTest.PickStory();
            Say("THE STORY'S SHIP " + ship.ShipName + " is on the job board: " + shown + ", its card shows " + (picked == null ? "nothing" : picked.ShipName), shown && picked == ship);
            yield return CrewTest.Press("ClaimNewShipButtonClicked", sSay);
            yield return Look(25);   // the countdown, and the talk has begun
            CareerTest.Shot(folder, 8);
            yield return Until(() => Count(Chosen) > 0 || !Campaign.InHab, 95);
            Say("THE TALK ON THE JOB BOARD is over " + (Time.realtimeSinceStartup - sSince).ToString("F0") + " s after the click: counted " + Count(Chosen) + ", in the Hab " + Campaign.InHab + ", " + ShiftNow(), Count(Chosen) == 1 && Campaign.InHab && !Game.Loading);
            Forget();
            yield return CareerTest.Until(() => CareerTest.Working, 240, "the story's ship");
            yield return Look(5);
            Say("ITS FIRST TALK: due " + List(sDue) + ", talking " + Talks() + ", begun " + Count(Triggered) + ", " + ShiftNow(), sDue.Contains(step.Asks) && Talks() && Count(Triggered) == 1);
            CareerTest.Shot(folder, 1);
            yield return Quiet(150);
            for (var goal = 1; goal <= 5; goal++)
            {
                // As the ship posts it when one of its bars passes the mark. What comes of that is the game's own.
                Forget();
                var counter = Goal + (fails[goal - 1] ? "Goal_Failed" : "Goal_Passed");
                sSay("Now goal " + goal + (fails[goal - 1] ? " fails" : " is met"));
                Main.EventSystem.Post(PlayerActionTrackerEvent.GetEvent(Counter(counter), MathUtility.OperationType.Add, 1));
                yield return Look(4);
                Say("GOAL " + goal + ": counted " + Count(Finished) + ", due " + List(sDue) + ", told " + List(Story.Told) + ", " + ShiftNow(),
                    Count(Finished) == goal && sDue.Contains("PATCon_CMP_A3_SC07_IndustrialAction_Goal0" + goal + "_Complete") && Story.Told.Contains(sStrike[0]) == (goal == 5));
                CareerTest.Shot(folder, 1 + goal);
                yield return Quiet(goal == 5 ? 230 : 130);   // the fourth talk lasts 98 s, and the last one 197 s: it ends the shift 5 s before its own end
            }
            yield return Until(() => GameSession.CurrentGameState == State.GameComplete, 60);
            Say("THE END of the shift comes by itself: " + ShiftNow() + ". Switches: " + List(sSwitches), GameSession.CurrentGameState == State.GameComplete);
            sSince = -1;
            if (GameSession.CurrentGameState != State.GameComplete) CareerTest.SendToHab();
            yield return Look(8);
            yield return KeepTest.Home();
            yield return Until(() => { Game.PressAnyKey(); return Evening() != null; }, 40);
            var evening = EveningNow();
            CareerTest.Shot(folder, 7);
            yield return Played();
            Say("THE EVENING after it: " + evening + ", goals failed " + Count(StoryBook.GoalsFailed) + ", told " + List(Story.Told), evening != "none" && Count(StoryBook.GoalsFailed) == 2 && List(Story.Told) == List(sStrike));
        }

        static void Switches() { new Harmony("shipcoop.tests.strike").Patch(AccessTools.Method(typeof(PlayerActionTrackerService), "OnPlayerActionTrackerEvent"), postfix: new HarmonyMethod(typeof(StoryTest), "Counted")); }

        // ---- Industrial Action as a guest

        static string Door()
        {
            var door = CrewTest.InScene<ProcessMasterJackEntry>();
            return door == null ? "no door" : (bool)AccessTools.Field(typeof(ProcessMasterJackEntry), "mIsBlocked").GetValue(door) ? "closed" : "open";
        }
        static string Suit() { var suit = CrewTest.InScene<HUDRebootController>(); return suit == null ? "no suit" : AccessTools.Field(typeof(HUDRebootController), "mRebootState").GetValue(suit).ToString(); }
        static bool Blinks() { var suit = CrewTest.InScene<HUDRebootController>(); return suit != null && Convert.ToInt32(AccessTools.Field(typeof(HUDRebootController), "mRandomCycleState").GetValue(suit)) != 0; }   // it goes off and on by itself
        static string StrikeNow() { return "goals counted here " + Story.Times(Finished) + ", way home " + Door() + ", suit " + Suit() + ", " + ShiftNow(); }

        // What a guest's career must not take from it. The two awards and the rail gate have names of their own.
        static void NothingOf(Dictionary<string, int> before)
        {
            var own = Changed(before, Counts()).Where(n => StoryBook.StaysOut(n) || n == ShipCoop.Strike.RailGate || n.StartsWith(ShipCoop.Strike.Awards, StringComparison.Ordinal)).ToArray();
            Say("COUNTED of it in this career: " + List(own), own.Length == 0);
        }

        static IEnumerator StrikeGuest(Coop coop, string folder)
        {
            var step = StepOf(sStrike[0]); var before = Counts();
            Switches(); Forget();
            sSince = Time.realtimeSinceStartup;
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.Connected, 60, "the host");
            Stands(coop, step);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 300, "the story's ship");
            yield return Until(() => Story.Times(Triggered) > 0, 30);
            yield return Look(5);
            Say("THE FIRST TALK here: due " + List(sDue) + ", talking " + Talks() + ", " + StrikeNow(), sDue.Contains(step.Asks) && Talks() && Story.Times(Triggered) == 1 && Door() == "closed");
            Say("THE USUAL WORDS stay out: " + Hushed() + ", counted in this career " + Count(StoryBook.StrikeOn), Hushed());
            CareerTest.Shot(folder, 1);
            for (var goal = 1; goal <= 5; goal++)
            {
                yield return Until(() => Story.Times(Finished) >= goal || GameSession.CurrentGameState == State.GameComplete, 260);
                Forget();
                yield return Look(4);
                Say("GOAL " + goal + " of the host's: due " + List(sDue) + ", talking " + Talks() + ", " + StrikeNow(), Story.Times(Finished) == goal && Talks() && sDue.Contains("PATCon_CMP_A3_SC07_IndustrialAction_Goal0" + goal + "_Complete"));
                CareerTest.Shot(folder, 1 + goal);
                if (goal != 3) continue;
                yield return Until(() => Story.Times(Goal + "Suit_Off") > 0 && Suit() == "Off", 40);   // its talk takes the suits off for 15 seconds
                var went = Suit(); CareerTest.Shot(folder, 8);
                yield return Until(() => Suit() == "On", 30);
                Say("THE SUIT goes off in its talk and comes back: " + went + ", then " + StrikeNow(), went == "Off" && Suit() == "On");
            }
            yield return Until(() => GameSession.CurrentGameState == State.GameComplete, 300);
            Say("THE END comes with the host's: " + ShiftNow() + ", suits went off " + Story.Times(Goal + "Suit_Off") + ", salvage sites " + Story.Times(Goal + "SalvageSite_Off") + ". Switches: " + List(sSwitches),
                GameSession.CurrentGameState == State.GameComplete && Story.Times(Goal + "Suit_Off") > 0 && Story.Times(Goal + "SalvageSite_Off") > 0);
            sSince = -1;
            yield return Look(8);
            yield return KeepTest.Home();
            yield return Until(() => { Game.PressAnyKey(); return Evening() != null; }, 60);
            Say("THE HOST'S EVENING after it: " + EveningNow() + ", due " + List(sDue), Evening() != null && sDue.Contains("PATCon_CMP_A3_SC08_IndustrialActionOutro_ONE_THREE_NIGHT"));
            CareerTest.Shot(folder, 7);
            NothingOf(before);
        }

        static IEnumerator StrikeLate(Coop coop, string folder)
        {
            var before = Counts(); var asks = StepOf(sStrike[0]).Asks; string off = Goal + "SalvageSite_Off", on = Goal + "SalvageSite_On";
            Switches(); Forget();
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 300, "the host's ship");
            sSince = Time.realtimeSinceStartup;
            HazardTest.Order(coop, 30, Vector3.zero, 3);
            yield return Until(() => Story.Times(Triggered) > 0, 30);
            yield return Look(2);
            Say("IN THE MIDDLE: due " + List(sDue) + ", talking " + Talks() + ", " + StrikeNow(), Story.Times(Triggered) == 1 && Story.Times(Finished) == 3 && Door() == "closed" && !Talks() && !sDue.Contains(asks));
            yield return Until(() => Suit() == "Off", 120);   // the game lets 60 to 90 seconds go by first
            Say("THE SUITS go off by themselves after the third goal: " + StrikeNow(), Suit() == "Off");
            CareerTest.Shot(folder, 1);
            Forget();
            HazardTest.Order(coop, 30, Vector3.zero, 4);
            yield return Until(() => Story.Times(off) > 0, 60);
            yield return Look(8);
            yield return Until(() => Suit() == "Off", 15);
            Say("THE FOURTH GOAL: due " + List(sDue) + ", talking " + Talks() + ", salvage sites off " + Story.Times(off) + " and on " + Story.Times(on) + ", " + StrikeNow(), Story.Times(Finished) == 4 && Talks() && Story.Times(off) > 0 && Story.Times(on) == 0 && Suit() == "Off" && Door() == "closed");
            CareerTest.Shot(folder, 2);

            coop.Disconnect();
            yield return Until(() => Door() == "open" && Suit() == "On", 20);
            Say("THE HOST IS GONE: salvage sites on " + Story.Times(on) + ", the usual words stay out " + Hushed() + ", " + StrikeNow(), Door() == "open" && Suit() == "On" && Story.Times(on) == 1 && !Hushed());
            CareerTest.Shot(folder, 3);
            var had = Story.Times(on);
            yield return Look(80);   // the talk that has begun goes on to its end, and would switch things again
            Say("AND IT STAYS SO: salvage sites on " + Story.Times(on) + ", the suit goes off by itself " + Blinks() + ", " + StrikeNow(), Door() == "open" && Suit() == "On" && !Blinks() && Story.Times(on) == had && Campaign.AtWork);
            sSince = -1;
            NothingOf(before);
        }

        // What the usual words ask, about air or tethers: is Industrial Action on? Only that, as they also ask whether a scene plays.
        static bool Hushed()
        {
            var lists = new[] { AccessTools.Field(typeof(PATConditionAsset), "m_All"), AccessTools.Field(typeof(PATConditionAsset), "m_Any"), AccessTools.Field(typeof(PATConditionAsset), "m_None") };
            var words = Resources.FindObjectsOfTypeAll<PATConditionAsset>().FirstOrDefault(c => c.name == "PATCon_OutOfTethers_WeaverVO");
            if (words == null) return false;
            var one = ScriptableObject.CreateInstance<PATConditionAsset>();
            foreach (var list in lists) list.SetValue(one, new List<PATConditionAsset.PATCounter>());
            lists[0].SetValue(one, ((List<PATConditionAsset.PATCounter>)lists[2].GetValue(words)).Where(c => c.PAT != null && c.PAT.name == StoryBook.StrikeOn).ToList());
            var on = ((List<PATConditionAsset.PATCounter>)lists[0].GetValue(one)).Count == 1 && one.AreConditionsMet();
            UnityEngine.Object.Destroy(one);
            return on;
        }
        // The game asks this for the ship's card.
        static bool StrikeShown() { var asks = Resources.FindObjectsOfTypeAll<PATConditionAsset>().FirstOrDefault(c => c.name == "PATCon_CMP_A3_SC06_IndustrialActionIntro_ShipAvailable"); return asks != null && asks.AreConditionsMet(); }

        // ---- A guest

        // As the host's ship posts its goals, and with them the count of shifts that ended, which isn't the story's. That one has to arrive, or the test proves nothing.
        static void Goals()
        {
            var goals = Resources.FindObjectsOfTypeAll<PlayerActionTrackerAsset>().Where(c => c.name.StartsWith(Goal, StringComparison.Ordinal) && c.ShouldRecordInPATHistory).ToArray();
            var other = Main.Instance.MainSettings.PlayerSettings.ShiftEndedAction; var kept = Story.KeptOut; var had = Count(other.name);
            foreach (var one in goals.Concat(new[] { other })) Main.EventSystem.Post(PlayerActionTrackerEvent.GetEvent(one, MathUtility.OperationType.Add, 1));
            var inside = Counts().Keys.Where(n => n.StartsWith(Goal, StringComparison.Ordinal)).ToArray();
            Say("GOALS of Industrial Action, " + goals.Length + " counters posted: in the career " + List(inside) + ", kept out " + (Story.KeptOut - kept) + ", and " + other.name + " came in " + (Count(other.name) - had),
                goals.Length > 0 && inside.Length == 0 && Story.KeptOut - kept == goals.Length && Count(other.name) == had + 1);
        }

        // The game's question on the job board, answered with yes. It counts the shift first, and only then is the start refused. As when the ready-up is off after an error.
        static IEnumerator Press(string folder)
        {
            yield return CrewTest.ToTheBoard(folder, sSay);
            var kept = Story.KeptOut; var before = Counts();
            HabCrew.TestOld = true;
            ((PromptPopupSender)AccessTools.Field(typeof(JobBoardScreenController), "m_ContinueShipPopup").GetValue(CrewTest.InScene<JobBoardScreenController>())).Show();
            yield return CrewTest.Confirm("the game's own question", sSay);
            yield return Steps.Seconds(4);
            HabCrew.TestOld = false;
            var counted = Changed(before, Counts()).Where(StoryBook.StaysOut).ToArray();
            Say("START in the host's Hab: shifts counted " + List(counted) + ", kept out " + (Story.KeptOut - kept) + (Story.KeptOut == kept ? ": the box counted nothing, so nothing was tested" : ""), counted.Length == 0 && Story.KeptOut > kept);
        }

        static IEnumerator Guest(Coop coop, string folder)
        {
            yield return Stand(5, "PAT_CMP_Rank04" + Shifts + " 2", "PAT_CMP_Rank05" + Shifts + " 1", "PAT_CMP_Overall" + Shifts + " 3", Hopes + " 1");
            var before = Counts();
            Forget();
            coop.Connect(false, null);
            yield return CareerTest.Until(() => coop.ShipReady && CareerTest.Working, 300, "the host's shift");
            yield return Look(8);
            Goals();
            Say("SHIFT with the host: away " + Story.Away + ", conditions held back so far " + Story.Waited + ", due " + List(sDue), Story.Away && Story.Waited > 0 && sDue.Count == 0);
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 300, "the end of the host's shift");
            yield return Look(8);
            yield return KeepTest.Home();
            yield return Look(3);
            Say("THE HOST'S HAB after it: away " + Story.Away + ", evening scene " + EveningNow() + ", due " + List(sDue), Story.Away && Evening() == null && sDue.Count == 0);
            CareerTest.Shot(folder, 1);
            yield return Press(folder);   // the host stays at home meanwhile, so nobody is taken along while this one leaves
            var changed = Changed(before, Counts()); var own = changed.Where(StoryBook.StaysOut).ToArray(); var others = changed.Except(own).ToArray();
            Say("COUNTED in a shift as a guest: of the story " + List(own) + "; besides " + List(others), own.Length == 0 && others.Length > 0);

            yield return KeepTest.ToMenu();
            coop.Disconnect();
            yield return CareerTest.Prepare(sSay);
            Say("THE EVENING is still due in the career's file: rank 5 has " + Count("PAT_CMP_Rank05" + Shifts) + " shift, seen " + Count(Union), Count("PAT_CMP_Rank05" + Shifts) == 1 && Count(Union) == 0);
            Forget();
            yield return CareerTest.Load(true, 1, sSay);
            yield return Until(() => { Game.PressAnyKey(); return Evening() != null; }, 40);
            var evening = EveningNow();
            CareerTest.Shot(folder, 4);
            yield return Played();
            Say("ALONE again: away " + Story.Away + ", the evening scene " + evening + ", due " + List(sDue) + ", seen to its end " + Count(Union), !Story.Away && sDue.Contains(UnionAsks) && evening != "none" && Count(Union) == 1);
            yield return Look(5);
            Say("NOTHING TO ASK in a career without a gap: missed " + (Story.Missing != null) + ", " + Wants(), Story.Missing == null && Story.Wants == null);
            Brought();
        }

        // Which of the five goals of the story's ship would play their scene, by how many are counted. One's own first goal comes on top of what was brought along.
        static void Brought()
        {
            var goals = Enumerable.Range(1, 5).Select(g => "PATCon_CMP_A3_SC07_IndustrialAction_Goal0" + g + "_Complete").ToArray();
            var asks = goals.Select(n => Resources.FindObjectsOfTypeAll<PATConditionAsset>().FirstOrDefault(c => c.name == n)).ToArray();
            if (asks.Any(c => c == null)) { sSay("The goals' conditions aren't loaded in the Hab, so a count of 5 isn't tried here"); return; }
            var history = Profile.PlayerActionTrackerHistory; var on = Counter(Triggered); var done = Counter(Finished);
            int wasOn, wasDone; var hadOn = history.TryGetValue(on, out wasOn); var hadDone = history.TryGetValue(done, out wasDone);
            var plays = new List<string>();
            try
            {
                history[on] = 1;
                for (var count = 0; count <= 6; count++) { history[done] = count; plays.Add(List(Enumerable.Range(0, 5).Where(g => asks[g].AreConditionsMet()).Select(g => "goal " + (g + 1)))); }
            }
            finally { if (hadOn) history[on] = wasOn; else history.Remove(on); if (hadDone) history[done] = wasDone; else history.Remove(done); }
            Say("GOALS counted from 0 to 6, and what plays: " + string.Join("; ", plays.ToArray()), string.Join("; ", plays.ToArray()) == "none; goal 1; goal 2; goal 3; goal 4; goal 5; none");
        }

        // ---- A career with a gap

        static bool LaterRank(string condition, int rank) { int at; return condition.Length > 9 && int.TryParse(condition.Substring(7, 2), out at) && at > rank; }

        static IEnumerator Day(string folder, int rank, string morning, string call, bool first)
        {
            var stands = Story.Rank();
            yield return CrewTest.ToTheBoard(folder, sSay);
            yield return Look(3);
            Say("MORNING: the story stands at " + stands + " instead of " + Profile.CurrentCertificationRank + ", due " + List(sDue), stands == rank && (morning == null || sDue.Contains(morning)) && !sDue.Any(d => LaterRank(d, rank)));
            Forget();
            if (first) CrewTest.Pick();
            yield return CrewTest.Press(first ? "ClaimNewShipButtonClicked" : "ContinueShipButtonClicked", sSay);
            yield return CareerTest.Until(() => CareerTest.Working, 180, "a shift alone");
            yield return Look(20);
            var counted = Enumerable.Range(rank, 10 - rank).Select(r => Count("PAT_CMP_Rank0" + r + Shifts)).ToArray();
            Say("SHIFT alone: counted from rank " + rank + " to 9 " + string.Join(", ", counted.Select(c => c.ToString()).ToArray()) + ", the story still stands at " + Story.Rank() + ", due " + List(sDue),
                counted[0] == 1 && counted.Skip(1).All(c => c == 0) && Story.Rank() == rank && sDue.Contains(call) && !sDue.Any(d => LaterRank(d, rank)));
            Forget();
            CareerTest.SendToHab();
            yield return CareerTest.Until(() => GameSession.CurrentGameState == State.GameComplete, 10, "ending the shift alone");
            yield return Look(8);
            yield return KeepTest.Home();
        }

        // The career from its file, up to the job board. There the question comes after a second, if it comes.
        static IEnumerator ToTheQuestion(string folder)
        {
            yield return KeepTest.ToMenu();
            yield return CareerTest.Prepare(sSay);
            yield return CareerTest.Load(true, 1, sSay);
            yield return CareerTest.Until(() => Campaign.InHab, 60, "the Hab");
            yield return Look(8);
            yield return CrewTest.ToTheBoard(folder, sSay);
            yield return Until(() => StoryAskFeature.Shown, 8);
        }

        static bool BoardListens() { return Convert.ToInt32(AccessTools.Field(typeof(JobBoardScreenController), "mJobBoardScreenState").GetValue(CrewTest.InScene<JobBoardScreenController>())) == 0; }
        static string Wants() { return Story.Wants == null ? "not asked" : Story.Wants == true ? "yes" : "no"; }

        // The box is up, with our words. Then the answer: the story of this Hab stays where it is.
        static IEnumerator Asked(string folder, int picture, bool yes)
        {
            var prompt = CrewTest.Prompt(); var asks = prompt == null ? "nothing" : prompt.name;
            Say("THE QUESTION on the job board: shown " + StoryAskFeature.Shown + ", its box asks " + asks + ", the board waits " + !BoardListens(), StoryAskFeature.Shown && asks == StoryWords.Question && !BoardListens());
            yield return Steps.Seconds(1);
            CareerTest.Shot(folder, picture);
            yield return Steps.Seconds(1);
            if (prompt != null) { if (yes) prompt.Confirm(); else prompt.Decline(); }
            yield return Steps.Seconds(2);
            Say("ANSWERED " + (yes ? "YES" : "NO") + ": noted " + Wants() + ", shown " + StoryAskFeature.Shown + ", the board listens " + BoardListens() + ", in this Hab the story stands at " + Story.Rank(),
                Story.Wants == yes && !StoryAskFeature.Shown && BoardListens() && Story.Rank() == 0);
        }

        static IEnumerator Gap(string folder)
        {
            Story.TestNotes(System.IO.Path.Combine(folder, "story first.txt"));
            yield return Stand(9, "PAT_CMP_Rank04" + Shifts + " 2", "PAT_CMP_Rank05" + Shifts + " 1", "PAT_CMP_Rank06" + Shifts + " 2", "PAT_CMP_Overall" + Shifts + " 5", Hopes + " 1", Union + " 1", Talk58 + " 1", Talk912 + " 1");
            var before = Counts(); var money = CareerTest.Credits;
            yield return ToTheQuestion(folder);
            yield return Asked(folder, 1, false);
            yield return ToTheQuestion(folder);
            Say("NOT ASKED AGAIN after a no: shown " + StoryAskFeature.Shown + ", noted " + Wants() + ", the story stands at " + Story.Rank(), !StoryAskFeature.Shown && Story.Wants == false && Story.Rank() == 0);
            var menu = Story.Missing != null; Story.Answer(true);   // as the switch in the co-op menu does
            Say("THE SWITCH in the co-op menu is there " + menu + ", turned on: noted " + Wants() + ", in this Hab the story stands at " + Story.Rank(), menu && Story.Wants == true && Story.Rank() == 0);

            Story.TestNotes(System.IO.Path.Combine(folder, "story second.txt"));   // as if nobody had answered yet
            yield return ToTheQuestion(folder);
            yield return Asked(folder, 2, true);
            yield return KeepTest.ToMenu();
            yield return CareerTest.Prepare(sSay);
            Forget();
            yield return CareerTest.Load(true, 1, sSay);
            yield return CareerTest.Until(() => Campaign.InHab, 60, "the Hab");
            yield return Look(8);
            yield return Day(folder, 7, null, "PATCon_07_01_ReturnToNormal", true);
            yield return Day(folder, 8, "PATCon_08_00_WeaverSpaceTruck_DAY", "PATCon_08_01_KaitoOnEdge_BAYOnly", false);

            // Lou and the truck: START SHIFT is off until the player has opened the truck's screen at the terminal. Her first words open the way to it.
            var stands = Story.Rank();
            yield return CrewTest.GetUp(folder, sSay);
            yield return Until(() => sDue.Contains(LouAsks), 30);
            bool due = sDue.Contains(LouAsks), off = sDue.Contains(StartOff);
            CareerTest.Shot(folder, 3);
            yield return Until(() => Count(Doctor) > 0, 60);
            int early = Count(Lou), open = Count(Doctor);
            yield return CrewTest.ToTheTerminal("SpaceTruck", "Space Truck", sSay);
            yield return Until(() => Count(Lou) > 0, 60);
            CareerTest.Shot(folder, 5);
            Say("LOU AND THE TRUCK: the story stands at " + stands + " again, due " + due + ", START SHIFT off for it " + off + ", the ship doctor open " + open + " after her first words and heard " + early + ", with the truck's screen heard " + Count(Lou),
                stands == 0 && due && off && open > 0 && early == 0 && Count(Lou) > 0);
            yield return Until(() => !SkipTalk.Speaks(), 60);
            yield return CrewTest.BackToTheBed(sSay);
            yield return Look(5);
            yield return BoardTest.Hold(sSay);
            yield return Look(6);
            Say("START SHIFT takes its key again, screens: " + string.Join(", ", CrewTest.Views()) + ", the view of the room is away " + BoardTest.RoomGone + ", and nothing is missed or asked: " + (Story.Missing == null) + ", " + !StoryAskFeature.Shown,
                CrewTest.Views().Contains("Job Board") && BoardTest.RoomGone && Story.Missing == null && !StoryAskFeature.Shown);
            CareerTest.Shot(folder, 4);
            var after = Counts(); var changed = Changed(before, after);
            Say("THE CAREER after it: rank " + Profile.CurrentCertificationRank + ", money " + money.ToString("N0") + " then " + CareerTest.Credits.ToString("N0") + ", changed " + List(changed) + ", lower than before " + List(changed.Where(n => before.ContainsKey(n) && (!after.ContainsKey(n) || after[n] < before[n]))),
                Profile.CurrentCertificationRank >= 9 && Count("PAT_CMP_Rank07" + Shifts) == 1 && Count("PAT_CMP_Rank08" + Shifts) == 1 && Count("PAT_CMP_Overall" + Shifts) == 7);
            Save("the career after the gap");
            yield return FromFile(Counts());
            AllThere();
        }

        public static IEnumerator Run(Coop coop, string which, string folder, Action<string> say)
        {
            sSay = say;
            SceneLoader.Instance.LoadScreenToggleEnabled = false;   // nobody is there to press a key after loading
            Harm.TestOff = () => true;
            Watch();
            if (which == "gap") yield return Gap(folder);
            else if (which == "told") yield return Told(coop, folder);
            else if (which == "known") yield return Known(coop, folder);
            else if (which == "skip") yield return Skip(folder);
            else if (which == "crewskip") yield return CrewSkip(coop, folder);
            else if (which == "strike") yield return Strike(coop, folder);
            else if (which == "shared") yield return Shared(coop, folder);
            else if (which == "strikeguest") yield return StrikeGuest(coop, folder);
            else if (which == "strikelate") yield return StrikeLate(coop, folder);
            else yield return Guest(coop, folder);
            yield return Steps.Seconds(2);
        }
    }
}
