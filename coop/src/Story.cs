// In a crew the host's story plays, for everybody. The story of a guest's own career waits while they are in the host's ship or its Hab: none of
// its scenes holds them up and none is used up, and their career takes nothing from there that the story counts or sends. Later, alone or as the
// host, it goes on where it stopped. Which steps there are, and where a career stands, is in Core\StoryBook.cs. Why: docs\design\crew-story.md.
//
// The game asks for all of the story through one method, whether the conditions of a step are met. So the answer is given there, and the
// game itself starts the scene, or doesn't. A guest's game gets its answers from what the host's career has counted (Core\SharedStory.cs).
//
// The host's PC says when a step is over there. Each guest who is in the crew then has it noted for a career of their own, in a file beside
// the saves. When that career gets there, the step waits until its player has said whether to skip it (StoryAsk.cs). Only a yes to that
// writes into a save: what playing would have left.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    static class Story
    {
        internal static Action<Exception> Broken = e => { };
        static Coop sCoop;
        static bool sOn;
        static readonly Dictionary<PATConditionAsset, string> sAsks = new Dictionary<PATConditionAsset, string>();             // the story's by name, and null for any other
        static readonly Dictionary<PlayerActionTrackerAsset, string> sCounts = new Dictionary<PlayerActionTrackerAsset, string>();

        // Where the story stands is worked out when a Hab loads, and holds until the next one. The shift that is counted in between would
        // move it on too early: the calls of that shift ask that the next rank isn't reached yet.
        // So does what the player has said, whether a career that has passed ranks in somebody else's ship gets their steps back (StoryAsk.cs).
        // Without a yes the story plays as the game has it.
        static PlayerProfile sOf; static StoryBook.Career sCareer; static bool sBack, sMissed; static int sRank;
        static StoryNotes sNotes;              // null: they couldn't be read, so nobody is asked, and nothing comes back
        static readonly StoryStep[] sNoSteps = new StoryStep[0];
        static StoryStep[] sRun = sNoSteps;    // the next steps of this career that were played with a friend. In the Hab they wait for an answer
        static readonly HashSet<string> sHeld = new HashSet<string>();   // the conditions that start them, or keep START SHIFT off for them
        static bool sWorked;
        static PlayerProfile sSaid;            // the career that the log has had
        static string sAsked;                  // the condition that is being answered, when something may be hidden from it, or the host's career answers
        static int sAskedAt;
        static bool sHosts;                    // the host's career answers
        static readonly SharedStory sShared = new SharedStory();   // where the host's story stands, for a guest
        static readonly StoryHeard sHeard = new StoryHeard(); static bool sLoading;   // what the host's scenes have counted here since the last loading
        static readonly Strike sStrike = new Strike(sHeard); static bool sOurs, sRings, sSuits;   // sOurs: what was counted here answers, for a condition of Industrial Action. sRings: Ring counts. sSuits: the suit in this ship was seen to
        static bool sAgain;                    // the next loading brings the same Hab once more
        static readonly StoryNews sNews = new StoryNews(); static float sNextTell;   // for the host: what the others know of it

        public static readonly List<string> Told = new List<string>();   // for tests: the steps that the others were told of
        public static readonly HashSet<string> Unanswered = new HashSet<string>();   // for tests: counters that a scene of the host's asked for and that this player's career has answered
        public static readonly List<string> Sounded = new List<string>();   // for tests: counters of the host's scenes whose own sound or speech was played here
        public static int Times(string counter) { int times; return sHeard.Has(counter, out times) ? times : 0; }   // for tests: how often it was counted here
        public static int Unsent;              // for tests: messages of the host's story that stayed out of a guest's inbox
        public static HostStory Now { get { return Tale(); } }   // for tests: what a host tells
        public static int Waited, KeptOut, Held;   // for tests: conditions answered with no and counters left out for a guest, and conditions answered with no for steps that wait for an answer
        static bool sAsking;                   // somebody asks whether to skip (StoryAsk.cs). Otherwise nothing waits for it
        public static void Asking(bool on) { sAsking = on; sOf = null; }

        // In the host's ship or its Hab, also once the host is gone: that shift isn't one of their career's. Not in the Hab of their own career,
        // though they are connected there. After the host has left the bay and then the connection has ended, nothing says any more whose
        // ship it is, so what was known holds until the game loads something.
        public static bool Away { get { return sOn && Campaign.InCareer && Theirs; } }
        static bool Theirs { get { var here = sCoop.Flow.Here; return here == null ? sTheirs : !here.Own; } }
        static bool sTheirs;

        static PlayerProfile Profile { get { var service = PlayerProfileService.Instance; return service == null || !service.ValidProfileLoaded() ? null : service.Profile; } }

        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(PATConditionAsset), "AreConditionsMet", before: "BeforeAsked", always: "AfterAsked");
            patches.Add(typeof(PATConditionAsset), "VerifyPATCounter", before: "BeforeCounter");
            patches.Add(typeof(PlayerActionTrackerService), "OnPlayerActionTrackerEvent", before: "BeforeCounted", after: "AfterCounted");
            patches.Add(typeof(PATTriggerListener), "OnPATEvent", before: "BeforeHeard");
            patches.Add(typeof(NarrativeItemSystem), "OnNarrativeMessageEvent", before: "BeforeSent");
            patches.Needs(typeof(Heard));
        }

        // What waits in a scene for a counter. The game keeps the type of its entries to itself.
        static class Heard
        {
            static readonly Type Entry = AccessTools.Inner(typeof(PATTriggerListener), "TriggersPerPATCall");
            public static readonly Private<PATTriggerListener, PlayerActionTrackerAsset> For = new Private<PATTriggerListener, PlayerActionTrackerAsset>("m_PATToListenFor");
            public static readonly Private<System.Collections.IEnumerable> Entries = new Private<System.Collections.IEnumerable>(typeof(PATTriggerListener), "m_TriggersPerPATCall");
            public static readonly Private<int> Times = new Private<int>(Entry, "m_NumPATCallsForTrigger");
            public static readonly Private<bool> Again = new Private<bool>(Entry, "m_TriggerEveryTimeAfterFirst");
            public static readonly Private<List<UnityEvent>> Starts = new Private<List<UnityEvent>>(Entry, "m_EventsToTrigger");
        }

        public static void Begin(Coop coop)
        {
            sCoop = coop; sOf = null; sSaid = null; sWorked = false; sTheirs = false; sAgain = false; sShared.Forget(); sHeard.Forget(); sStrike.Forget(); sNews.Again();
            try { sNotes = new StoryNotes(Path.Combine(Keeping.Folder, StoryNotes.FileName)); }
            catch (Exception e) { sNotes = null; coop.Log.LogWarning("Story: \"" + StoryNotes.FileName + "\" can't be read, so missed steps don't come back: " + e.Message); }
            sOn = true;
        }
        public static void End() { sOn = false; sAsked = null; sHosts = false; sOurs = false; sShared.Forget(); sStrike.Forget(); sOf = null; sCareer = null; sNotes = null; sRun = sNoSteps; sHeld.Clear(); sAsks.Clear(); sCounts.Clear(); }

        public static void Update()
        {
            sTheirs = Theirs && (sCoop.Flow.Here != null || !(Game.Loading || Game.AtMainMenu));
            // At the end screen the career has got its rank, and the Hab comes next. The others: no end screen came before this Hab, or it is another career's.
            var home = Campaign.InHab;
            if (Game.Loading && !sLoading) { sHeard.Forget(); sStrike.Forget(); sSuits = false; if (sAgain) sShared.HabAgain(); sAgain = false; }
            sLoading = Game.Loading;
            if (Campaign.AtWork) sWorked = true;
            else if (sWorked && home) { sWorked = false; sOf = null; }
            if (Away || Game.AtMainMenu || GameSession.CurrentGameState == GameSession.GameState.GameComplete) sOf = null;
            if (home && !Away && !Game.Loading && Campaign.InCareer) { Look(); Say(); }
            if (!sCoop.Connected || sCoop.Session.IsHost) sShared.Forget();
            else sShared.Here(home, Campaign.AtWork, Time.realtimeSinceStartup);
            Tell();
            if (Away && Campaign.AtWork && !Game.Loading) Struck();
        }

        // Joining: Industrial Action. The host leaves the ship before the connection ends, or without that.
        static void Struck()
        {
            var alone = sStrike.Alone; var rings = sStrike.Next(sCoop.Level == null ? null : sShared.News, Time.realtimeSinceStartup);
            if (sStrike.On && !sSuits) SuitCanGo();
            Ring(rings);
            if (!sStrike.Alone || alone) return;
            sCoop.Log.LogInfo("Story: the host is gone in the middle of Industrial Action, so suits, salvage sites and the way home work again here");
            Main.EventSystem.Post(ChangeHabEntryStatusEvent.UnBlock());
            Main.EventSystem.Post(EnableRailGateEvent.GetEvent(true));
        }

        // What takes a suit off and brings it back is itself switched off in any other shift, and the game asks only once whether this one needs it:
        // while the display loads. For whoever comes in the middle the answer was no then. The talks reach it all the same, but it never gets
        // further: a suit that starts anew stays like that, and its player can neither thrust nor turn.
        static void SuitCanGo()
        {
            sSuits = true;
            var suit = HabCrew.InScene<HUDRebootController>();
            if (suit == null) { sCoop.Log.LogWarning("Story: Industrial Action, but nothing here can switch the suit"); return; }
            if (suit.gameObject.activeSelf) return;
            suit.gameObject.SetActive(true);
            sCoop.Log.LogInfo("Story: Industrial Action, so the suit here can go off and on too");
        }

        // Counted as the game does it. Only here, as for everything of the host's story.
        static void Ring(string[] counters)
        {
            foreach (var name in counters)
            {
                var counter = Resources.FindObjectsOfTypeAll<PlayerActionTrackerAsset>().FirstOrDefault(c => c.name == name);
                sCoop.Log.LogInfo("Story: Industrial Action, " + name + (counter == null ? " isn't there to be counted" : " counted as in the host's game"));
                if (counter == null) continue;
                sRings = true;
                try { Main.EventSystem.Post(PlayerActionTrackerEvent.GetEvent(counter, name == Strike.Passed || name == Strike.Failed ? MathUtility.OperationType.Add : MathUtility.OperationType.Set, 1)); }
                finally { sRings = false; }
            }
        }

        // Hosting: where the story of this career stands, for everybody's scenes. When it has changed, and to whoever has joined.
        static void Tell()
        {
            if (!Leads) { sNews.Again(); return; }
            if (Time.realtimeSinceStartup < sNextTell) return;
            sNextTell = Time.realtimeSinceStartup + 1;
            var tale = Tale();
            if (tale == null) return;
            var bytes = tale.ToBytes();
            if (!sNews.Tells(bytes)) return;
            Tales++;
            sCoop.Send(Msg.Story, bytes);
        }
        public static int Tales;   // for tests

        public static void Joined() { sNews.Again(); sNextTell = 0; }

        static HostStory Tale()
        {
            if (!Look()) return null;
            var tale = new HostStory { Work = Campaign.AtWork && !Game.Loading, Back = sBack, Rank = (byte)sRank, Held = sRun.Select(s => (byte)Array.IndexOf(StoryBook.Steps, s)).ToArray() };
            foreach (var one in sOf.PlayerActionTrackerHistory) if (one.Key != null && StoryBook.IsTold(NameOf(one.Key))) tale.Counts[NameOf(one.Key)] = Math.Max(0, one.Value);
            return tale;
        }

        // Joining: where the host's story stands.
        public static void Receive(HostStory tale)
        {
            if (!sShared.Known) sCoop.Log.LogInfo("Story: the host has said where theirs stands, with " + tale.Counts.Count + " counters");
            sShared.Take(tale, Time.realtimeSinceStartup);
        }

        static StoryBook.Career Read(PlayerProfile profile)
        {
            var career = new StoryBook.Career();
            foreach (var one in profile.PlayerActionTrackerHistory) if (one.Key != null) career.With(one.Key.name, one.Value);
            return career;
        }

        // False: there is no career.
        static bool Look()
        {
            var profile = Profile;
            if (profile == null) return false;
            if (ReferenceEquals(profile, sOf)) return true;
            sCareer = Read(profile); sBack = Wants == true; sRank = sBack ? sCareer.Rank : 0; sMissed = sCareer.Missed(Done.Keys).Length > 0; sOf = profile;
            sRun = sAsking ? sCareer.Run(Done.Keys, sBack) : sNoSteps;
            sHeld.Clear();
            foreach (var step in sRun) { sHeld.Add(step.Asks); if (step.Blocks != null) sHeld.Add(step.Blocks); }
            return true;
        }

        // Where the story of this player's career stands, or 0 when that is at their rank.
        public static int Rank() { return Look() ? sRank : 0; }

        static string Name { get { var profile = Profile; return profile == null ? "" : KeptPay.Clean(profile.ProfileName); } }

        // Whether this player wants the missed steps of this career back. Null: they haven't been asked.
        public static bool? Wants { get { return sNotes == null ? null : sNotes.Back(Name); } }

        // The steps that this player has played with a friend, for the career that is open.
        public static Dictionary<string, StoryDone> Done { get { return sNotes == null ? sNone : sNotes.Done(Name); } }
        static readonly Dictionary<string, StoryDone> sNone = new Dictionary<string, StoryDone>();

        // This Hab or shift is of the career that was looked at.
        static bool Own { get { return sOn && sNotes != null && sOf != null && Campaign.InCareer && !Away && ReferenceEquals(sOf, Profile); } }

        // The career, when it has missed steps in other players' ships. As it was when this Hab loaded.
        public static StoryBook.Career Missing { get { return Own && sMissed ? sCareer : null; } }

        // The next steps of the career, when they were played with a friend. They don't come before the player has said whether to skip them.
        public static StoryStep[] Known { get { return Own ? sRun : sNoSteps; } }

        // It counts from the next Hab on. The job board has already asked for a training by the rank that held until now.
        public static void Answer(bool yes)
        {
            var name = Name;
            if (sNotes == null || name == "") return;
            sNotes.Say(name, yes);
            sCoop.Log.LogInfo("Story: the missed steps of this career " + (yes ? "come back from the next Hab on" : "stay away"));
            Write("that couldn't be written down, so it holds until the game is closed");
        }

        static void Write(string otherwise)
        {
            try { sNotes.Save(); }
            catch (Exception e) { sCoop.Log.LogWarning("Story: " + otherwise + ": " + e.Message); }
        }

        public static void TestNotes(string file) { sNotes = new StoryNotes(file); sOf = null; }   // for tests: the answers in another file, which needn't be there yet

        static void Say()
        {
            var profile = Profile;
            if (profile == null || ReferenceEquals(profile, sSaid)) return;
            sSaid = profile;
            if (sCareer.Young && sNotes != null && sNotes.Unsay(Name))
            {
                sCoop.Log.LogInfo("Story: an answer from an earlier career of this name is forgotten");
                Write("that couldn't be written down, so it is forgotten again after the next start of the game");
                sOf = null;   // which steps come next hangs on it too
            }
            if (sCareer.Rank == 0) return;
            var gaps = sCareer.Gaps; var wants = Wants;
            sCoop.Log.LogInfo("Story: " + (gaps.Length == 0 ? "Lou's visit at rank " + sCareer.Rank + " never came" : "no shift of its own was counted at rank " + string.Join(", ", gaps.Select(g => g.ToString()).ToArray()))
                + (sBack ? ", so the story of this career goes on at rank " + sCareer.Rank : sCareer.Missed(Done.Keys).Length == 0 ? ", but nothing was missed there" : wants == false ? ". Its player doesn't want those steps back" : ". Its player hasn't been asked yet whether those steps come back"));
        }

        // ---- What the game asks

        static string NameOf(PATConditionAsset asked)
        {
            string name;
            if (sAsks.TryGetValue(asked, out name)) return name;
            name = asked.name;
            return sAsks[asked] = StoryBook.IsStory(name) ? name : null;
        }

        static string NameOf(PlayerActionTrackerAsset counter)
        {
            string name;
            if (!sCounts.TryGetValue(counter, out name)) sCounts[counter] = name = counter.name;
            return name;
        }

        static bool BeforeAsked(PATConditionAsset __instance, ref bool __result)
        {
            sAsked = null; sHosts = false; sOurs = false;
            if (!sOn) return true;
            try
            {
                var away = Away;
                if (!away && !(Look() && (sBack || sHeld.Count > 0))) return true;
                var name = NameOf(__instance);
                if (away && sShared.Known) sHosts = true;   // also for the usual words, which stay out during Industrial Action, and Weaver's while the host's story keeps Weaver silent
                if (name == null) return true;
                if (away)
                {
                    if (sStrike.On && !sStrike.Alone && StoryBook.AsksStrike(name)) { sOurs = true; return true; }
                    var step = StoryBook.SharedBy(name, !Campaign.InHab);
                    if (step != null && sShared.Plays(step, Time.realtimeSinceStartup)) { sAsked = name; return true; }
                    Waited++; __result = false;
                    return false;
                }
                if (sHeld.Contains(name) && Campaign.InHab) { Held++; __result = false; return false; }   // at work it's too late for the question, so it plays
                if (!sBack) return true;
                sAskedAt = sRank; sAsked = name;
            }
            catch (Exception e) { sAsked = null; sHosts = false; sOurs = false; Broken(e); }
            return true;
        }
        static void AfterAsked(PATConditionAsset __instance, bool __result)
        {
            if (__result && sHosts && sAsked == StoryBook.StrikeAsks) sStrike.Talks(sShared.News);
            sAsked = null; sHosts = false; sOurs = false;
            if (!__result || !Leads) return;
            // Only the game's list asks for a step, and starts the first one that says yes. One without a mark is over with that.
            try { var name = NameOf(__instance); if (name != null) Over(StoryBook.OverOnce(name, !Campaign.InHab)); }
            catch (Exception e) { Broken(e); }
        }

        // One counter of the condition that is being answered. A hidden one is as if the career had never had it.
        static bool BeforeCounter(PATConditionAsset.PATCounter __0, ref bool __result)
        {
            if ((sAsked == null && !sHosts && !sOurs) || __0.PAT == null) return true;
            try
            {
                var name = NameOf(__0.PAT);
                if (sOurs)
                {
                    if (StoryBook.IsStrike(name)) __result = sHeard.Met(name, __0.CountIrrelevant, __0.SpecificCount, __0.SpecificCountOrGreater);
                    else if (StoryBook.IsTold(name)) __result = sShared.Met(null, name, __0.CountIrrelevant, __0.SpecificCount, __0.SpecificCountOrGreater);
                    else return true;   // whether this player is dead, or in the Hab
                    return false;
                }
                if (sHosts)
                {
                    if (sAsked == null && sStrike.Hushes(name)) { __result = StoryHeard.Meets(1, __0.CountIrrelevant, __0.SpecificCount, __0.SpecificCountOrGreater); return false; }
                    if (sAsked != null ? !StoryBook.IsTold(name) : name != StoryBook.Silent) { if (sAsked != null) Unanswered.Add(name); return true; }
                    __result = sShared.Met(sAsked, name, __0.CountIrrelevant, __0.SpecificCount, __0.SpecificCountOrGreater);
                    return false;
                }
                if (!StoryBook.Hides(sAsked, name, sAskedAt)) return true;
            }
            catch (Exception e) { sAsked = null; sHosts = false; sOurs = false; Broken(e); return true; }
            __result = false;
            return false;
        }

        // ---- What the game counts

        static bool StaysOut(PlayerActionTrackerEvent counted)
        {
            if (!Away || counted == null || counted.TrackingAsset == null) return false;
            try { var name = NameOf(counted.TrackingAsset); return StoryBook.StaysOut(name) || sStrike.KeepsOut(name); }
            catch (Exception e) { Broken(e); return false; }
        }

        static bool BeforeCounted(PlayerActionTrackerEvent __0)
        {
            if (!StaysOut(__0)) return true;
            KeptOut++;
            try { Hear(__0); }
            catch (Exception e) { Broken(e); }
            return false;
        }

        // Whether something that stays out of the career is counted here, for this shift or this Hab.
        static bool Here(string counter) { return StoryBook.IsStrike(counter) ? sStrike.Takes(counter, sRings) : StoryBook.EndsShared(counter); }

        // What the game does here when it has counted something, apart from the messages: a counter can have a speech or a sound of its own.
        static void Hear(PlayerActionTrackerEvent counted)
        {
            var counter = counted.TrackingAsset; var name = NameOf(counter); int times;
            if (!Here(name)) return;
            sHeard.Has(name, out times);
            MathUtility.PerformMathOperation(ref times, counted.TrackingOperationType, counted.TrackingOperationValue);
            sHeard.Put(name, times);
            sStrike.Counted(name);
            if (name == Strike.Begun) Main.EventSystem.Post(EnableRailGateEvent.GetEvent(false));   // the game does it through the career
            var all = counter.EventsForAction; var which = StoryHeard.Sounds(times, all.Select(a => a.NumberOfActionsRequired).ToArray(), all.Select(a => a.OnlyPerformEventOnce).ToArray());
            if (which < 0) return;
            var sound = all[which].AudioEvent.WwiseObjectIDWrapper; var speech = all[which].SpeechAsset;
            if (sound.IsValid) Main.EventSystem.Post(MasterSFXEvent.GetEvent(sound.ShortID));
            if (speech != null) Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, speech.Data.TriggeredSpeech, null, null));
            if ((sound.IsValid || speech != null) && Sounded.Count < 100) Sounded.Add(name);
        }

        static void AfterCounted(PlayerActionTrackerEvent __0)
        {
            if (!Leads || __0 == null || __0.TrackingAsset == null) return;
            try
            {
                var profile = Profile; int times;
                if (StoryBook.IsTold(NameOf(__0.TrackingAsset))) sNextTell = 0;   // a goal of Industrial Action starts a talk, and it should start for everybody
                if (profile != null && profile.PlayerActionTrackerHistory.TryGetValue(__0.TrackingAsset, out times)) Over(StoryBook.OverWith(NameOf(__0.TrackingAsset), times));
            }
            catch (Exception e) { Broken(e); }
        }

        // Whoever waits for a counter looks into the career for how often it came. For one that stays out that is an old number, or none. So what waits
        // for a scene of the host's goes by what was counted here.
        static bool BeforeHeard(PATTriggerListener __instance, PlayerActionTrackerEvent __0)
        {
            if (!StaysOut(__0)) return true;
            try
            {
                int times;
                if (__0.IsResetAction || Heard.For.Of(__instance) != __0.TrackingAsset || !Here(NameOf(__0.TrackingAsset)) || !sHeard.Has(NameOf(__0.TrackingAsset), out times)) return false;
                foreach (var entry in Heard.Entries.Of(__instance)) if (StoryHeard.Starts(times, Heard.Times.Of(entry), Heard.Again.Of(entry))) foreach (var starts in Heard.Starts.Of(entry)) if (starts != null) starts.Invoke();
            }
            catch (Exception e) { Broken(e); }
            return false;
        }

        // A message that comes with a scene of the host's isn't for a guest's inbox. They get it when they play that step, or skip it.
        static bool BeforeSent(NarrativeMessageReceivedEvent __0)
        {
            if (__0 == null || __0.MessageAsset == null || !Away) return true;
            try { if (!StoryBook.Sends(__0.MessageAsset.name)) return true; }
            catch (Exception e) { Broken(e); return true; }
            Unsent++;
            return false;
        }

        // ---- Played with a friend

        static bool Leads { get { return sOn && Campaign.InCareer && sCoop.WithOthers && sCoop.Session.IsHost && !Away; } }

        // Hosting: a step is over, so it counts for everybody who is here.
        static void Over(StoryStep step)
        {
            if (step == null) return;
            var failed = 0;
            if (step.Marks == StoryBook.Goals) foreach (var one in Profile.PlayerActionTrackerHistory) if (one.Key != null && one.Key.name == StoryBook.GoalsFailed) failed = Math.Max(0, Math.Min(one.Value, StoryBook.Goals));
            sCoop.Log.LogInfo("Story: " + step.Note + " is over, telling the others");
            if (Told.Count < 100) Told.Add(step.Note);
            sCoop.Send(Msg.Step, new StepOver { Step = (byte)Array.IndexOf(StoryBook.Steps, step), Failed = (byte)failed }.ToBytes());
        }

        // Joining: noted for the career that this player is in the host's ship or its Hab with, unless it has had that step itself.
        public static void Receive(StepOver over, string host)
        {
            var step = over.Which; var profile = Profile;
            if (sNotes == null || profile == null || !Away || Read(profile).Has(step)) { sCoop.Log.LogInfo("Story: " + step.Note + " is over for the host, and isn't noted here"); return; }
            if (!sNotes.Add(Name, step, new StoryDone { Date = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), With = KeptPay.Clean(host), Failed = over.Failed })) return;
            sCoop.Log.LogInfo("Story: " + step.Note + " is noted as played with a friend");
            Write("that couldn't be written down, so it is lost when the game closes");
        }

        // Whether playing the next one brings back all that this career has missed: one that it passed by in somebody else's ship doesn't come alone.
        public static bool PlayBrings { get { return Known.Length > 0 && !sBack && !StoryBook.IsTraining(sRun[0]) && Array.IndexOf(sCareer.Missed(StoryBook.Nothing), sRun[0].Rank) >= 0; } }

        // The player wants to play them. Only the first one: what comes after it is asked for when it is its turn. True: the Hab has to load again for that.
        public static bool Play()
        {
            var step = Known.FirstOrDefault();
            if (step == null) return false;
            var brings = PlayBrings;
            if (brings) sNotes.Say(Name, true);
            sNotes.Forget(Name, step);
            sCoop.Log.LogInfo("Story: " + step.Note + " isn't skipped" + (brings ? ", and with it all that this career has missed comes back" : ""));
            Write("that couldn't be written down, so it is asked again after the next start of the game");
            sOf = null;
            return step.Place != StoryPlace.Bay || (Wants == true) != sBack;
        }

        // They count as played: what they would have left goes into the career. Null when it is done, and the Hab has to load again. Otherwise why not, and nothing has changed.
        public static string Skip()
        {
            var run = Known; var profile = Profile; var counters = new Dictionary<PlayerActionTrackerAsset, int>(); var messages = new List<NarrativeMessageAsset>();
            if (run.Length == 0) return "there is nothing to skip any more";
            var strike = run.FirstOrDefault(s => s.Marks == StoryBook.Goals); var missing = new List<string>();
            var all = Resources.FindObjectsOfTypeAll<PlayerActionTrackerAsset>().GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
            foreach (var one in sCareer.After(run, strike == null ? 0 : Done[strike.Note].Failed)) { PlayerActionTrackerAsset counter; if (all.TryGetValue(one.Key, out counter)) counters[counter] = one.Value; else if (one.Value != StoryBook.Career.Gone) missing.Add(one.Key); }
            var sent = Resources.FindObjectsOfTypeAll<NarrativeMessageAsset>();
            foreach (var name in run.SelectMany(s => s.Sends).Distinct()) { var message = sent.FirstOrDefault(m => m.name == name); if (message != null) messages.Add(message); else missing.Add(name); }
            if (missing.Count > 0) return "the game doesn't have " + string.Join(", ", missing.ToArray()) + " here";

            try { Backups.Make(SaveFile.SaveFolder, Path.Combine(Keeping.Folder, Backups.Folder), DateTime.Now); }
            catch (Exception e) { return "the saves couldn't be copied first: " + e.Message; }
            var history = profile.PlayerActionTrackerHistory; var had = counters.Keys.Where(history.ContainsKey).ToDictionary(c => c, c => history[c]);
            foreach (var one in counters) if (one.Value == StoryBook.Career.Gone) history.Remove(one.Key); else history[one.Key] = one.Value;
            string error;
            if (!PlayerProfileService.Instance.TrySavePlayerProfile(out error))
            {
                foreach (var one in counters.Keys) { int times; if (had.TryGetValue(one, out times)) history[one] = times; else history.Remove(one); }
                return "the career couldn't be saved: " + error;
            }
            // The game puts a message only once into a career. They come after the counters are safe, as a career that couldn't be saved must be left as it was.
            foreach (var one in messages) Main.EventSystem.Post(NarrativeMessageReceivedEvent.GetEvent(one, profile.NarrativeInventory));
            if (messages.Count > 0 && !PlayerProfileService.Instance.TrySavePlayerProfile(out error)) sCoop.Log.LogWarning("Story: the messages of what was skipped are only saved with the career's next save: " + error);
            sCoop.Log.LogInfo("Story: skipped " + string.Join(", ", run.Select(s => s.Note).ToArray()) + ", counted " + string.Join(", ", counters.Select(c => c.Key.name + " " + (c.Value == StoryBook.Career.Gone ? "taken out" : c.Value.ToString())).ToArray()) + ", messages " + messages.Count);
            sOf = null;
            return null;
        }

        // The same Hab once more, as the game loads a career. Its lists of scenes and talks are only gone through as it loads. plays: the next step
        // plays now. The others go along (HabReload.cs), and their lists need to know before that where the story stands now.
        public static void LoadHab(bool plays)
        {
            if (Leads)
            {
                sNextTell = 0; Tell();
                sCoop.Log.LogInfo("Story: the Hab loads again, telling the others");
                sCoop.Send(Msg.HabAgain, new HabAgain { Plays = plays }.ToBytes());
                Reloads++;
            }
            SceneLoader.Instance.TearDownAndLoadLevelWithPlayerProfile(Profile.ProfileName, true);
        }

        public static int Reloads;   // for tests: that the others were told of

        // Joining: the host's Hab loads once more.
        public static void Receive(HabAgain again, string host)
        {
            // Whoever is on the way home gets the evening with their own Hab, unless that has gone through its list already.
            if (!Away || !Campaign.InHab || (Game.Loading && !sShared.HadEvening)) { sCoop.Log.LogInfo("Story: the host's Hab loads again, and this player isn't in it"); return; }
            sAgain = true;
            sCoop.Tell(StoryWords.HabAgain(host, again.Plays), 12);
            HabReload.Soon();
        }
    }

    sealed class StoryFeature : Feature
    {
        readonly Coop mCoop;
        public StoryFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Story;
        public override When Runs => When.Always;
        public override string WithoutPatches => "Everybody's own story plays in the host's ship, and a guest loses steps of theirs";
        public override void Patch(PatchSet patches) { Story.Patch(patches.Of(typeof(Story))); HabReload.Patch(patches.Of(typeof(HabReload))); }
        public override void Receive(Inbox on)
        {
            on.Receive(Messages.Step, (frame, over) => Story.Receive(over, mCoop.NameOf(frame.From)));
            on.Receive(Messages.Story, (frame, tale) => Story.Receive(tale));
            on.Receive(Messages.HabAgain, (frame, again) => Story.Receive(again, mCoop.NameOf(frame.From)));
        }
        public override void Begin(int visit) { Story.Broken = Broke; Story.Begin(mCoop); }
        public override void Joined(int player, bool another) { Story.Joined(); }
        public override void Update() { Story.Update(); HabReload.Update(mCoop); }
        public override void End() { HabReload.End(); Story.End(); }
    }
}
