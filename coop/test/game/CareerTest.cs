// Unattended test of a career shift with others. It uses a career of its own in a separate folder: the player's saves,
// cloud saves, online statistics and achievements must not change. If that can't be made sure, the test doesn't start.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using CodeStage.AntiCheat.ObscuredTypes;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using State = BBI.Unity.Game.GameSession.GameState;

namespace ShipCoop
{
    public static class CareerTest
    {
        const string Name = "CoopTest";
        static string sSaves;
        public static string Folder { get { return sSaves; } }   // null outside a career test
        static int sKept;

        // Before the game reads or writes any save.
        public static void Protect(Harmony harmony, string folder)
        {
            sSaves = Path.Combine(folder, "career");
            foreach (var sub in new[] { "Meta", "Profiles", "Ships" }) Directory.CreateDirectory(Path.Combine(sSaves, sub));
            var us = typeof(CareerTest);
            harmony.Patch(AccessTools.Method(typeof(SaveFile), "get_SaveFolder"), new HarmonyMethod(us, "OurFolder"));
            SaveFile.OverrideCloudSaveLoadEnabled = false;
            var not = new HarmonyMethod(us, "Not");
            var blocked = 0;
            foreach (var m in AccessTools.GetDeclaredMethods(typeof(SaveFile)).Where(m => m.Name.StartsWith("Cloud") && !m.IsGenericMethod)) { harmony.Patch(m, not); blocked++; }
            if (blocked < 6) throw new MissingMethodException("cloud saves");
            foreach (var name in new[] { "SubmitOnlineStats", "ResetStatistics" }) harmony.Patch(AccessTools.Method(typeof(LynxOnlineStatTracking), name), not);
            foreach (var name in new[] { "UnlockAchievement", "UnlockSteamAchievement" }) harmony.Patch(AccessTools.Method(typeof(LynxAchievementService), name), not);
            harmony.Patch(AccessTools.Method(typeof(PlaystreamService), "RecordEvent"), not);
            harmony.Patch(AccessTools.Method(typeof(GameStateChangedEvent), "GetEvent"), new HarmonyMethod(us, "CatchEnd"));
        }

        static bool OurFolder(ref string __result) { __result = sSaves; return false; }
        static bool Not() { sKept++; return false; }

        static void Check(bool ok, string what) { if (!ok) throw new Exception("Career test: " + what); }

        public static PlayerProfile Profile { get { return PlayerProfileService.Instance.Profile; } }
        internal static string Money()
        {
            var debt = Main.Instance.MainSettings.PlayerSettings.CreditsCurrencyAsset.ID;
            return "rank " + Profile.CurrentCertificationRank + (Profile.XPTracker.LevelGainedLastShift ? " (going up)" : "") + ", XP " + Profile.XPTracker.CurrentXP.ToString("F3") + ", money: " + string.Join(", ", Profile.CurrencyController.Currencies.Select(c => c.Value.Name + " " + c.Value.Amount.ToString("N0")).ToArray());
        }

        // At the main menu: makes the test's own career, or loads it when it is there already.
        public static IEnumerator Prepare(Action<string> say)
        {
            Check(sSaves != null && SaveFile.SaveFolder == sSaves && SaveFile.MakePlayerProfileFilePath("x").StartsWith(sSaves), "the saves aren't kept apart: " + SaveFile.SaveFolder);
            var names = SaveFile.GetPlayerProfileNameList();
            Check(names.All(n => n == Name), "found careers that aren't the test's: " + names.Count);
            if (names.Count == 0)
            {
                int error = 0; string text = null;
                Check(PlayerProfileService.Instance.TryCreateNewPlayerProfile(Name, Main.Instance.MainSettings.DifficultyModeSettings.DefaultDifficultyMode, out error), "no new career, error " + error);
                if (!InTraining) PlayerProfileService.Instance.DoSkipTutorial(Profile, 3);
                Check(PlayerProfileService.Instance.TrySavePlayerProfile(out text), "couldn't save: " + text);
            }
            else { string text = null; Check(PlayerProfileService.Instance.TryLoadPlayerProfile(Name, out text), "couldn't load: " + text); }
            yield return Steps.Seconds(1);
            say("Career " + Profile.ProfileName + (names.Count == 0 ? " made. " : " loaded. ") + Money() + ". Can join: " + (Campaign.CantJoin() ?? "yes"));
        }

        public static bool InTraining;   // training=1: the career's training isn't done, see TrainingTest

        public static IEnumerator LoadTraining()
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            SceneLoader.Instance.TearDownAndLoadLevelWithPlayerProfile(Name, true);   // as Continue on the main menu
            yield return Steps.Seconds(2);
            var end = Time.realtimeSinceStartup + 180;
            while (Game.Loading) { Check(Time.realtimeSinceStartup < end, "the training took too long to load"); yield return null; }
        }

        public static IEnumerator Load(bool resume, int seed, Action<string> say)
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            SceneLoader.Instance.TearDownAndLoadLevelWithPlayerProfile(Name, true);   // as Continue on the main menu
            yield return Steps.Seconds(2);
            while (Game.Loading) yield return null;
            if (!resume)
            {
                yield return Until(() => Campaign.InHab, 60, "the Hab");
                yield return Until(() => Profile.ShipClassToAvailablePreviewsMap.Values.Any(v => v.Any(p => p != null)), 60, "the job board");
                yield return Steps.Seconds(3);
                var offers = Profile.ShipClassToAvailablePreviewsMap.Values.SelectMany(v => v).Where(p => p != null).ToArray();
                var ship = offers[seed % offers.Length];
                if (Hazards)   // the hazards want something radioactive aboard: a reactor, which the bigger classes carry
                {
                    var bigger = Profile.ShipClassToAvailablePreviewsMap.Where(c => !c.Key.ToString().ToLowerInvariant().Contains("mackerel")).SelectMany(c => c.Value).Where(p => p != null).ToArray();
                    if (bigger.Length > 0) ship = bigger[seed % bigger.Length];
                }
                say(offers.Length + " ships offered (" + string.Join(", ", Profile.ShipClassToAvailablePreviewsMap.Select(c => c.Key + " " + c.Value.Count(p => p != null)).ToArray()) + "), taking " + ship.ShipName);
                Main.EventSystem.Post(SetNextModuleEvent.GetEvent(ship));
                yield return Steps.Seconds(1);
                StartShift();
                yield return Steps.Seconds(2);
                while (Game.Loading) yield return null;
            }
            // With the screen that asks for a key switched off, the game moves only a bay on by itself. The Hab stays black and waits for that key.
            else yield return Until(() => { if (!Game.Loading) Game.PressAnyKey(); return !Game.Loading && GameSession.CurrentGameState != State.LoadingComplete; }, 60, "the Hab after its loading screen");
            say("Loaded. State " + GameSession.CurrentGameState);
        }

        public static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done()) { Check(Time.realtimeSinceStartup < end, what + " took too long, state " + GameSession.CurrentGameState); yield return null; }
        }

        // Parts of the ship that can't be shared, because nothing says which is which on the other PCs.
        static IEnumerable<string> Nameless()
        {
            return Resources.FindObjectsOfTypeAll<StructurePart>().Where(p => p.gameObject.scene.IsValid() && p.gameObject.activeInHierarchy && EntityBlueprintComponent.IsValid(p.EntityBlueprintComponent) && Cutting.NameOf(p) == 0).Select(p => p.name.Replace("(Clone)", "") + " id " + p.EntityBlueprintComponent.LastKnownShipMemberID.IsValid());
        }

        public static void Shot(string folder, int n) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-" + n + ".png")); }

        public static void StartShift() { Resources.FindObjectsOfTypeAll<HabScreenController>().First(c => c.gameObject.scene.IsValid()).StartShift(); }
        public static bool Working { get { return GameSession.CurrentGameState == State.Gameplay && !Game.Loading; } }

        internal static string Timer()
        {
            var query = World.DefaultGameObjectInjectionWorld.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<GameSessionTimerData>());
            if (query.CalculateEntityCount() != 1) return "no clock";
            var t = query.GetSingleton<GameSessionTimerData>();
            return "clock " + t.CurrentTime.ToString("F0") + " of " + t.MaxTime.ToString("F0") + ", flags " + t.Flags;
        }

        static float Worth(StructurePart part)
        {
            float value;
            return SalvageableUtility.TryGetValueForEntity(World.DefaultGameObjectInjectionWorld.EntityManager, part.Entity, Main.Instance.MainSettings.PlayerSettings.CreditsCurrencyAsset.ID, out value) ? value : 0;
        }

        // Part of a piece that is still joined. The game counts such a piece once and skips its parts, also one that is marked by itself.
        static bool Held(StructurePart part)
        {
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            return manager.HasComponent<StructureGroupMember>(part.Entity) && manager.GetComponentData<StructureGroupMember>(part.Entity).GroupIsValid;
        }

        // Hosting: salvages and destroys loose parts in both players' names, the way the furnace and processor do.
        public static IEnumerator Salvage(Coop coop, int count, Action<string> say)
        {
            var parts = Cutting.All().Where(p => coop.Share.GroupSize(p.Key) > 0 && EntityBlueprintComponent.IsValid(p.Value.EntityBlueprintComponent)).OrderBy(p => p.Key).ToArray();
            var worth = parts.Where(p => Worth(p.Value) > 100).ToArray();   // some parts are worth nothing, and a shift of only those pays 0
            var all = parts.Length;
            var loose = worth.Where(p => !Held(p.Value)).ToArray();
            if (loose.Length >= count) parts = loose; else if (worth.Length >= 20) parts = worth;
            for (var i = 0; i < count; i++)
            {
                var one = parts[i * parts.Length / count];   // spread over the ship, and never the same one twice
                if (one.Value == null) continue;
                if (i % 5 != 4) coop.Share.Touch(one.Key, i % 2);   // every fifth: nobody's
                var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
                using (var commands = new EntityCommandBuffer(Allocator.TempJob))
                {
                    if (i % 4 == 3) SalvageableUtility.MarkStructurePartAsDestroyed(commands, manager, one.Value.Entity, SalvagedBy.Furnace);
                    else SalvageableUtility.MarkStructurePartAsSalvaged(commands, manager, one.Value.Entity, false, i % 3 == 0 ? SalvagedBy.Furnace : SalvagedBy.Processor, null);
                    commands.Playback(manager);
                }
                yield return Steps.Seconds(0.1f);
                if (one.Value != null) DestroyObjectsSystem.TryMarkObjectForDestruction(one.Value.gameObject, 0);
                yield return Steps.Seconds(0.2f);
            }
            say("Salvaged, from " + all + " parts of which " + worth.Length + " have value and " + loose.Length + " of those are loose. This game counted " + Campaign.Counted().ToString("N0") + ". " + Timer());
        }

        static ShipCurrentSalvageProgress Progress { get { return World.DefaultGameObjectInjectionWorld.EntityManager.GetComponentData<ShipCurrentSalvageProgress>(ModuleService.Instance.CurrentManifest); } }

        // Hosting: the most valuable parts, until this share of the ship is done, to reach the first rewards.
        static IEnumerator Much(Coop coop, float share, Action<string> say)
        {
            var count = 0;
            foreach (var one in Cutting.All().Where(p => p.Value != null && EntityBlueprintComponent.IsValid(p.Value.EntityBlueprintComponent)).OrderByDescending(p => { var b = p.Value.GetComponentInChildren<Renderer>(); return b == null ? 0 : b.bounds.size.sqrMagnitude; }).ToArray())
            {
                if (Progress.CurrentSalvagedCreditValue >= share * Progress.TotalCreditValue) break;
                if (one.Value == null) continue;
                coop.Share.Touch(one.Key, ++count % 2);
                using (var commands = new EntityCommandBuffer(Allocator.TempJob))
                {
                    SalvageableUtility.MarkStructurePartAsSalvaged(commands, World.DefaultGameObjectInjectionWorld.EntityManager, one.Value.Entity, false, SalvagedBy.Barge, null);
                    commands.Playback(World.DefaultGameObjectInjectionWorld.EntityManager);
                }
                yield return null; yield return null;
            }
            say("Salvaged " + count + " more: " + Progress.CurrentSalvagedCreditValue.ToString("N0") + " of " + Progress.TotalCreditValue.ToString("N0") + ", destroyed " + Progress.CurrentDestroyedCreditValue.ToString("N0"));
        }

        // ---- Pieces made of parts that are still joined: the game counts each as one item (B-021)

        static bool sHost, sListening;
        static int sJoinedSalvaged, sJoinedDestroyed, sSingles;
        static double sMass;

        // The game's own news of what it counted. Work orders and rank goals go by this too.
        static void Heard(SalvageableChangedEvent e)
        {
            try
            {
                var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
                var joined = manager.Exists(e.SalvagedEntity) && manager.HasComponent<StructureGroup>(e.SalvagedEntity);
                if (!joined) sSingles++;
                else if (e.State == SalvageableChangedEvent.SalvageableState.Processed) sJoinedSalvaged++;
                else sJoinedDestroyed++;
                if (e.State == SalvageableChangedEvent.SalvageableState.Processed) sMass += e.Mass;
            }
            catch (Exception x) { Debug.LogWarning("Career test: couldn't read what was counted: " + x); }
        }

        static void Listen()
        {
            sJoinedSalvaged = sJoinedDestroyed = sSingles = 0; sMass = 0;
            if (sListening) return;
            sListening = true;
            Main.EventSystem.AddHandler<SalvageableChangedEvent>(Heard);
        }

        // The goals for the next rank that count salvage. Those about money differ between players, as the pay is split.
        static string[] Goals()
        {
            var all = Profile.ProfileCertGoals;
            if (all == null) return new string[0];
            return all.Where(l => l != null).SelectMany(l => l).Where(g => g is RunTimeMassGoal || g is RunTimeCollectionGoal).Select(g => g.GetHashedKey() + " " + g.GetAmountCompleted().ToString("F0", System.Globalization.CultureInfo.InvariantCulture)).OrderBy(g => g).ToArray();
        }

        // Hosting: joined pieces, some alone and some together with a single part, the last one destroyed.
        static IEnumerator Joined(Coop coop, int count, Action<string> say)
        {
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var pieces = new Dictionary<Entity, List<ulong>>(); var looked = new HashSet<Entity>();
            foreach (var one in Cutting.All().ToArray())
            {
                if (one.Value == null || !EntityBlueprintComponent.IsValid(one.Value.EntityBlueprintComponent) || !manager.HasComponent<StructureGroupMember>(one.Value.Entity)) continue;
                var member = manager.GetComponentData<StructureGroupMember>(one.Value.Entity);
                if (!member.GroupIsValid || !looked.Add(member.GroupEntity)) continue;
                var names = Campaign.Names(manager, member.GroupEntity);
                if (names.Count >= 2 && names.Count <= 40) pieces[member.GroupEntity] = names;
            }
            var chosen = pieces.OrderBy(p => p.Value.Min()).Take(count).ToArray();
            var taken = new HashSet<ulong>(pieces.SelectMany(p => p.Value));
            var singles = Cutting.All().Where(p => p.Value != null && !taken.Contains(p.Key) && EntityBlueprintComponent.IsValid(p.Value.EntityBlueprintComponent) && !Held(p.Value)).OrderBy(p => p.Key).Take(count).ToArray();
            say("Joined pieces found: " + pieces.Count + ", taking " + chosen.Length + " of " + string.Join(", ", chosen.Select(c => c.Value.Count.ToString()).ToArray()) + " parts" + (chosen.Length >= 3 ? "" : " FAIL: too few to test with"));
            for (var i = 0; i < chosen.Length; i++)
            {
                var piece = chosen[i].Key;
                if (!manager.Exists(piece)) { say("Joined piece " + i + " is gone already"); continue; }
                foreach (var name in chosen[i].Value) coop.Share.Touch(name, i % 2);
                var body = manager.HasComponent<StructureGroup>(piece) ? manager.GetComponentObject<StructureGroup>(piece) : null;
                using (var commands = new EntityCommandBuffer(Allocator.TempJob))
                {
                    if (i == chosen.Length - 1) SalvageableUtility.MarkStructureGroupAsDestroyed(commands, manager, piece, SalvagedBy.Furnace);
                    else SalvageableUtility.MarkStructureGroupAsSalvaged(commands, manager, piece, false, i % 2 == 0 ? SalvagedBy.Barge : SalvagedBy.Processor, null);
                    if (i % 3 == 1 && i < singles.Length && singles[i].Value != null) SalvageableUtility.MarkStructurePartAsSalvaged(commands, manager, singles[i].Value.Entity, false, SalvagedBy.Processor, null);
                    commands.Playback(manager);
                }
                yield return Steps.Seconds(0.1f);
                if (body != null) DestroyObjectsSystem.TryMarkObjectForDestruction(body.gameObject, 0);
                yield return Steps.Seconds(0.3f);
            }
            say("Joined pieces counted by this game: " + sJoinedSalvaged + " salvaged, " + sJoinedDestroyed + " destroyed");
        }

        // The host writes down what its game counted in the first shift; the guest's run, which plays the same shift again, compares.
        static void Compare(string folder, Action<string> say)
        {
            var file = Path.Combine(folder, "career-counted.txt");
            var goals = Goals();
            say("Counted in this shift: " + sJoinedSalvaged + " joined pieces salvaged, " + sJoinedDestroyed + " destroyed, " + sSingles + " single parts, " + sMass.ToString("F0") + " kg. Rank goals: " + string.Join("; ", goals));
            if (sHost) { File.WriteAllLines(file, new[] { sJoinedSalvaged.ToString(), sJoinedDestroyed.ToString() }.Concat(goals).ToArray()); return; }
            var told = Campaign.Told();
            var here = Campaign.Counted();
            if (told == null) say("Value counted: no numbers from the host FAIL");
            else say("Value counted here " + here.ToString("N0") + ", by the host " + told.Total.ToString("N0") + (Math.Abs(here - told.Total) < 1 ? " PASS" : " FAIL"));
            if (!File.Exists(file)) { say("No career-counted.txt: do a host run first FAIL"); return; }
            var host = File.ReadAllLines(file);
            var same = host[0] == sJoinedSalvaged.ToString() && host[1] == sJoinedDestroyed.ToString();
            say("Joined pieces counted here " + sJoinedSalvaged + " and " + sJoinedDestroyed + ", by the host " + host[0] + " and " + host[1] + (host[0] == "0" ? " FAIL: the host had none" : same ? " PASS" : " FAIL"));
            say("Rank goals on the host: " + string.Join("; ", host.Skip(2).ToArray()) + (goals.Length == 0 && host.Length == 2 ? " none to compare" : goals.SequenceEqual(host.Skip(2)) ? " PASS" : " FAIL"));
        }

        // ---- Only the host ends the shift (B-022)

        // While a guest tries, whatever gets past the mod is counted here and turned into plain work, so that every way can be tried in one shift.
        static bool sCatching;
        static int sCaught;
        static void CatchEnd(ref State __0)
        {
            if (!sCatching || __0 != State.GameComplete || (Campaign.News != null && Campaign.News.State == ShiftState.Ended)) return;
            sCaught++; __0 = State.Gameplay;
        }

        static void Set(object of, string field, object value)
        {
            var f = AccessTools.Field(of.GetType(), field);
            Check(f != null, "no field " + field);
            f.SetValue(of, f.FieldType.IsEnum ? Enum.ToObject(f.FieldType, value) : value);
        }

        internal static void SendToHab() { AccessTools.Method(typeof(TriggerableSendToHAB), "SendToHAB").Invoke(new GameObject("Test").AddComponent<TriggerableSendToHAB>(), null); }

        static void ByPrompt()
        {
            var data = new PromptPopupData(); Set(data, "m_OnConfirmGameState", (int)State.GameComplete);
            var popup = new GameObject("Test").AddComponent<PromptPopup>(); Set(popup, "mPromptData", data);
            popup.Confirm();
        }

        static void ByState()
        {
            var trigger = new GameObject("Test").AddComponent<TriggerableGameStateChange>(); Set(trigger, "m_NewState", (int)State.GameComplete);
            AccessTools.Method(typeof(TriggerableGameStateChange), "OnTrigger").Invoke(trigger, null);
        }

        static void ByInfo()
        {
            var popup = new GameObject("Test").AddComponent<InfoPopup>(); Set(popup, "m_OnContinueGameState", (int)State.GameComplete);
            AccessTools.Method(typeof(InfoPopup), "Continue").Invoke(popup, null);
        }

        static void ByClock()
        {
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var query = manager.CreateEntityQuery(ComponentType.ReadWrite<GameSessionTimerData>());
            var holder = query.GetSingletonEntity(); var clock = manager.GetComponentData<GameSessionTimerData>(holder);
            clock.CurrentTime = clock.TimerCountsUp ? (float)clock.MaxTime : 0f;
            manager.SetComponentData(holder, clock);
        }

        static IEnumerator Try(string how, bool popup, Action end, Action<string> say)
        {
            string problem = null;
            sCaught = 0; sCatching = true;
            if (popup) { Main.EventSystem.Post(GameStateChangedEvent.GetEvent(State.NIS)); yield return null; }   // as when a popup shows
            var from = GameSession.CurrentGameState;
            try { end(); } catch (Exception e) { problem = (e.InnerException ?? e).ToString(); }
            yield return Steps.Seconds(1);
            sCatching = false;
            var over = Campaign.News != null && Campaign.News.State == ShiftState.Ended;
            var tried = problem == null && !over && from == (popup ? State.NIS : State.Gameplay);
            say("Tried to end the shift by " + how + ": " + (over ? "the host ended it meanwhile FAIL: not tested" : !tried ? "couldn't try, from " + from + " " + problem + " FAIL" : sCaught > 0 ? "it would have ended FAIL" : Working ? "still working PASS" : "not working any more, " + GameSession.CurrentGameState + " FAIL"));
            if (popup && GameSession.CurrentGameState == State.NIS) Main.EventSystem.Post(GameStateChangedEvent.GetEvent(State.Gameplay));
        }

        static IEnumerator TryToEnd(Action<string> say)
        {
            if (HostWasFaster) { say("THE HOST WAS FASTER: the shift was over before this player's test got to its end, so nobody tried to end it here, and its pay can't be compared. What took so long stands above. RESULT FAIL"); yield break; }
            yield return Try("the usual trigger", false, SendToHab, say);
            yield return Try("a prompt", true, ByPrompt, say);
            yield return Try("a change of state", false, ByState, say);
            yield return Try("an information popup", true, ByInfo, say);
            yield return Try("the clock", false, ByClock, say);
        }

        // The host's shift ends by the clock of a recording, and it doesn't wait for a slow guest.
        static bool HostWasFaster => Campaign.News != null && Campaign.News.State == ShiftState.Ended;

        // ---- What each shift paid (B-022): never an earlier shift's numbers again

        static readonly List<double> sPaid = new List<double>();
        public static double Credits { get { return Profile.CurrencyController.Currencies.Where(c => c.Key == Main.Instance.MainSettings.PlayerSettings.CreditsCurrencyAsset.ID).Sum(c => (double)c.Value.Amount); } }
        public static int Others = 1;   // how many other players this test has

        // C5: guests who were there for the same time get the same, also when they have the same name.
        static void CompareShares(ShiftNews told, Action<string> say)
        {
            var guests = told.Players.Where(p => p.Player != 0).ToArray();
            var good = guests.Length == Others && guests.Min(p => p.Pay) > 0 && guests.Max(p => p.Pay) - guests.Min(p => p.Pay) < 1;
            say("SHARES of " + told.Players.Length + " players: " + string.Join(", ", told.Players.Select(p => p.Name + " (player " + p.Player + ") " + p.Pay.ToString("N0")).ToArray()) + ". RESULT " + (good ? "PASS" : "FAIL"));
        }

        public static string PayFile(string folder) { return Path.Combine(folder, "career-pay.txt"); }
        static string Exact(double v) { return v.ToString("R", System.Globalization.CultureInfo.InvariantCulture); }

        // The host writes down each shift. atLeast: the guest's pay when the test ended their shift early, or -1.
        static void ComparePay(Coop coop, string folder, int shift, double paid, double got, double atLeast, Action<string> say)
        {
            var told = Campaign.Told();
            var again = sPaid.Any(p => Math.Abs(p - paid) < 1);
            sPaid.Add(paid);
            var text = "Shift " + shift + " paid " + paid.ToString("N0") + (double.IsNaN(got) ? ", and what the career had before isn't known. " : ", the career got " + got.ToString("N0") + ". ");
            if (told == null) { say(text + "No numbers from the host FAIL"); return; }
            if (again) text += "The same as an earlier shift FAIL. ";
            if (paid < 1) text += "Nothing to compare FAIL. ";
            if (Math.Abs(got - paid) >= 1) text += "Not what the screen said FAIL. ";
            if (sHost)
            {
                var guest = told.Players.FirstOrDefault(p => p.Player != 0);
                File.AppendAllText(PayFile(folder), told.Number + " " + Exact(told.Total) + " " + Exact(guest == null ? 0 : guest.Pay) + "\n");
                say(text + "Shift number " + told.Number + ", the team's " + told.Total.ToString("N0"));
                if (Others > 1) CompareShares(told, say);
                return;
            }
            var lines = File.Exists(PayFile(folder)) ? File.ReadAllLines(PayFile(folder)).Select(l => l.Split(' ')).ToArray() : new string[0][];
            var at = Array.FindIndex(lines, l => l[0] == told.Number.ToString());   // one line for each shift. Its number isn't a count of them: it goes up for a new ship too
            if (at != shift - 1) { say(text + "Numbers of shift " + told.Number + (at < 0 ? ", which the host never wrote down" : "") + " FAIL"); return; }
            var host = Math.Ceiling(double.Parse(lines[at][2], System.Globalization.CultureInfo.InvariantCulture));
            var right = atLeast < 0 ? Math.Abs(paid - host) < 1 : paid > atLeast - 1 && paid < host + 1;
            say(text + (atLeast < 0 ? "The host's numbers for it: " : "Ended early, with " + atLeast.ToString("N0") + " earned by then; by the host's end: ") + host.ToString("N0") + (right && !again ? " PASS" : " FAIL"));
        }

        // had: the credits before the shift's end, when that has come already.
        internal static IEnumerator EndAndGoHome(Coop coop, string folder, int shot, int shift, double atLeast, Action<string> say, double? had = null)
        {
            var before = had ?? Credits;
            yield return Until(() => GameSession.CurrentGameState == State.GameComplete || coop.Session == null || coop.Session.State != Link.Connected, 120, "the end of the shift");
            if (GameSession.CurrentGameState != State.GameComplete)
            {
                yield return Steps.Seconds(2);
                say("The host is gone, so this player ends the shift. " + Timer());
                SendToHab();
                yield return Until(() => GameSession.CurrentGameState == State.GameComplete, 10, "ending the shift alone");
            }
            yield return Steps.Seconds(8);
            Shot(folder, shot);
            yield return Steps.Seconds(1);
            var screen = Resources.FindObjectsOfTypeAll<PostMissionScreen>().First(s => s.gameObject.scene.IsValid());
            say("SHIFT OVER. " + (Campaign.LastPay == "" ? "Not split" : Campaign.LastPay) + ". Paid on screen: " + ((double)(ObscuredDouble)AccessTools.Field(typeof(PostMissionScreen), "mValueEarned").GetValue(screen)).ToString("N0") + ". Now " + Money() + ". " + Timer() + ". Ship: " + Progress.CurrentSalvagedCreditValue.ToString("N0") + " salvaged, " + Progress.CurrentDestroyedCreditValue.ToString("N0") + " destroyed, of which " + (Campaign.Told() == null ? "?" : (Campaign.Told().OthersDestroyed + Campaign.Told().Players.Sum(p => p.Destroyed)).ToString("N0")) + " in the summary");
            if (shift == 1) Compare(folder, say);
            ComparePay(coop, folder, shift, (double)(ObscuredDouble)AccessTools.Field(typeof(PostMissionScreen), "mValueEarned").GetValue(screen), Credits - before, atLeast, say);
            if (!sHost && SlowTest.On && shift > 1) { yield return SlowTest.Guest(shift, screen, folder, say); yield break; }
            yield return TeamTest.Look(UiShots && shift == 1, shift, say, CrewTest.On && shift == 1 ? folder : null);
            AccessTools.Method(typeof(PostMissionScreen), "ContinueAndClosePostMission").Invoke(screen, null);
            yield return Until(() => { if (!Game.Loading) Game.PressAnyKey(); return Campaign.InHab && !Game.Loading; }, 120, "going home");   // the key a player presses, as the test turned that screen off
            yield return Steps.Seconds(5);
            say("In the Hab. Costs waiting: " + Profile.HasPendingShiftExpenses + ", now " + Money());
            if (Profile.HasPendingShiftExpenses)
            {
                say("Lives: " + string.Join(", ", Resources.FindObjectsOfTypeAll<DifficultyModeAsset>().Select(m => m.name + " limited " + m.LimitedLives + ", " + m.NumLives).ToArray()) + ". This career limited " + Coop.LimitedLives);   // for the warning about changed values
                say("Own deaths: " + GameSession.NumDeaths + ", a clone costs " + Profile.DifficultyMode.ClonesCostAsset.Data.Costs[0].ToString("N0") + ", deaths cost money: " + Main.Instance.MainSettings.SessionSettings.PenalizeDeath);
                TeamTest.Compare(TeamCount.Price(), say);
                var costs = Resources.FindObjectsOfTypeAll<ShiftCycleController>().FirstOrDefault(s => s.gameObject.scene.IsValid());
                if (costs != null) AccessTools.Method(typeof(ShiftCycleController), "OnShow").Invoke(costs, null);
                if (costs != null)
                {
                    // What the Hab's list says, as the player reads it.
                    var list = AccessTools.Field(typeof(ShiftCycleController), "m_DeductionsList").GetValue(costs) as Transform;
                    var lines = list == null ? new string[0] : list.GetComponentsInChildren<PostMissionDeductionUIEntry>(true).Select(e => string.Join(" ", e.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(x => x.text.Trim()).Where(x => x.Length > 0).ToArray())).ToArray();
                    say("Clones charged (own deaths, less those others caused, plus those this player caused): " + CloneBill.ChargedDeaths() + " (excused " + CloneBill.Excused + ", owed " + CloneBill.Owed + "). The Hab's list: " + string.Join(" | ", lines));
                }
                yield return Steps.Seconds(1);
                say("Costs charged: " + (costs != null) + ", now " + Money());
                if (costs != null)
                {
                    Campaign.ForgetCosts();
                    AccessTools.Method(typeof(ShiftCycleController), "OnShow").Invoke(costs, null);
                    say("Charged again as if alone, to compare: now " + Money());
                }
            }
            Shot(folder, shot + 1);
            yield return Steps.Seconds(1);
        }

        // The next shift on the same ship. The host starts it; the guest's starts by itself.
        internal static IEnumerator NextShift(Coop coop, bool host, int shift, string folder, Action<string> say)
        {
            var crew = CrewTest.On && shift == 2;
            if (host && SlowTest.On) yield return SlowTest.Host(coop, shift, folder, say);
            else if (host && crew) yield return CrewTest.Host(coop, folder, say);
            else if (host)
            {
                yield return Steps.Seconds(10);   // the guest gets home too
                StartShift();
            }
            else
            {
                if (crew) yield return CrewTest.Guest(coop, folder, say);
                bool Theirs() => Campaign.News != null && Campaign.News.Number >= shift && Campaign.News.State == ShiftState.Working;   // there is no news from when the host's next ship comes until they have said what shift it is
                if (!Theirs()) { yield return Steps.Seconds(3); say("Waits in the Hab for the host's next shift, without pressing Start: " + Campaign.InHab); }
                yield return Until(Theirs, 120, "the host's shift " + shift);
                yield return Steps.Seconds(4);
                var going = !Campaign.InHab || Game.Loading || Working;
                say("Shift " + shift + " started with the host's: " + going + (going ? " PASS" : " FAIL"));
                if (!going) StartShift();
            }
            yield return Until(() => Working, 120, "shift " + shift);
            if (host) { yield return Until(() => coop.VisibleCount > 0, 60, "the other player"); yield return Steps.Seconds(3); }
        }

        public static bool UiShots;   // ui=1: the menu and chat, see UiTest
        public static bool Hazards;   // hazards=1 in the plan: also what hurts the player, see HazardTest

        public static IEnumerator Run(Coop coop, bool host, bool resume, string folder, int seed, Action<string> say)
        {
            sHost = host; Listen();
            sPaid.Clear();
            if (host) { File.Delete(Path.Combine(folder, "career-counted.txt")); File.Delete(PayFile(folder)); }   // never compare with an older run
            Harm.TestOff = () => !HazardTest.Harming;   // the stand-in waves its cutter about; only the hazard test's own shots may hurt
            yield return Until(() => coop.ShipReady && !Game.Loading, 240, "the ship");
            yield return Steps.Seconds(2);
            SceneLoader.Instance.LoadScreenToggleEnabled = false;   // nobody is there to press a key after loading
            if (Campaign.InHab)
            {
                say("Starting in the Hab. " + Money());
                Shot(folder, 1);
                yield return Steps.Seconds(1);
                if (!host && (Campaign.News == null || Campaign.News.State != ShiftState.Working))
                {
                    // As it happened once: Start pressed before the host's shift. Nothing more is pressed; it starts with the host's.
                    var before = Campaign.StartedWithHost;
                    StartShift();
                    yield return Steps.Seconds(1);
                    say("Pressed Start before the host: still in the Hab " + Campaign.InHab + ", waiting for the host " + Campaign.StartsWithHost + (Campaign.InHab && Campaign.StartsWithHost ? " PASS" : " FAIL"));
                    yield return Until(() => Working, 120, "the shift starting with the host's");
                    say("Started with the host's shift: " + (Campaign.StartedWithHost > before) + (Campaign.StartedWithHost > before ? " PASS" : " FAIL"));
                }
                else if (!host)
                {
                    // The host is already working: the guest's shift starts by itself.
                    yield return Steps.Seconds(4);
                    var started = !Campaign.InHab || Game.Loading || Working;
                    say("Joined during the host's shift, started by itself: " + started + (started ? " PASS" : " FAIL"));
                    if (!started) StartShift();
                    yield return Until(() => Working, 120, "the start of the shift");
                }
                else
                {
                    StartShift();
                    yield return Until(() => Working, 120, "the start of the shift");
                }
            }
            yield return Until(() => coop.Share != null && coop.VisibleCount >= Others, 60, "the other players");
            say("Working. " + Money() + ". " + Timer() + ", parts " + Cutting.All().Count() + ", without a name: " + string.Join(", ", Nameless().Take(12).ToArray()) + " (" + Nameless().Count() + ")");
            if (AwayTest.On) { yield return AwayTest.Career(coop, host, folder, say); yield break; }
            if (BoardTest.On) { yield return BoardTest.Run(coop, folder, say); yield break; }
            if (LeavingTest.On) { yield return LeavingTest.Run(coop, host, folder, say); yield break; }
            if (UiShots) yield return UiTest.Run(coop, host, say);
            if (HazardTest.TornOnly) { yield return HazardTest.Torn(coop, host, say); yield break; }
            if (Hazards) yield return HazardTest.Run(coop, host, say);
            var stay = host && (UiShots || resume);   // the dead (StayTest.cs)
            if (stay && resume) yield return StayTest.Look(coop, StayTest.Read(), "after the game was closed", say);   // before this player dies below, inside their own body from before: those two push each other
            // As if the host had died twice and the other player once. Each pays only for their own. Not after the hazards:
            // they died for real there, and who caused it decides who pays.
            if (!Hazards) AccessTools.PropertySetter(typeof(GameSession), "NumDeaths").Invoke(null, new object[] { host ? 2 : 1 });
            yield return Steps.Seconds(8);
            if (host)
            {
                if (stay && !resume) yield return StayTest.Lay(coop, say);
                yield return Salvage(coop, 14, say);
                yield return Joined(coop, 8, say);
                yield return Much(coop, 0.3f, say);
                yield return Steps.Seconds(10);   // the guest is still trying to end it
                if (stay) yield return StayTest.Write(coop, say);
                Main.EventSystem.Post(LevelCompleteEvent.GetEvent());
                yield return EndAndGoHome(coop, folder, 2, 1, -1, say);
                if (UiShots) yield return UiTest.AtHome(coop, say);
                yield return NextShift(coop, true, 2, folder, say);
                if (stay) { yield return StayTest.Look(coop, StayTest.Read(), "in the next shift", say); StayTest.Copy(say); }
                yield return Salvage(coop, 6, say);
                yield return Steps.Seconds(3);
                Main.EventSystem.Post(LevelCompleteEvent.GetEvent());
                yield return EndAndGoHome(coop, folder, 4, 2, -1, say);
                yield return NextShift(coop, true, 3, folder, say); if (stay) StayTest.FromCopy(say);
                yield return Salvage(coop, 10, say);
                yield return Steps.Seconds(30);   // the guest's shift ends early meanwhile, and pays
                if (stay) yield return StayTest.Write(coop, say);   // the last time that this ship is saved is on the way home from here
                Main.EventSystem.Post(LevelCompleteEvent.GetEvent());
                yield return EndAndGoHome(coop, folder, 6, 3, -1, say);
                yield return NextShift(coop, true, 4, folder, say);
                yield return Salvage(coop, 6, say);
                yield return Steps.Seconds(SlowTest.On ? 40 : 3);   // a slow guest needs a while to get here
                SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false);   // quit in the middle, which saves the ship
                yield return Steps.Seconds(2);
                yield return Until(() => Game.AtMainMenu, 120, "the main menu");
            }
            else
            {
                // Only the host may end it.
                var had = HostWasFaster ? double.NaN : Credits;   // from before the tries, as the host's end can come and pay meanwhile
                yield return TryToEnd(say);
                say("Still working after trying to end the shift: " + Working + ". " + Timer());
                yield return EndAndGoHome(coop, folder, 2, 1, -1, say, had);
                say("Counted here: " + Campaign.Counted().ToString("N0") + ". " + Campaign.Summary());
                if (coop.Session == null || coop.Session.State != Link.Connected) { say("The host is gone, starting a shift alone"); StartShift(); yield return Until(() => Working, 60, "a shift alone"); say("Working alone. " + Timer()); yield break; }
                if (EveningTest.On) { yield return EveningTest.WithHost(coop, folder, say); yield return NextShift(coop, false, 2, folder, say); yield break; }   // they go to work with the host after it, so nothing holds them back
                yield return ChoosingTest.Run(coop, say);
                yield return NextShift(coop, false, 2, folder, say);
                ChoosingTest.After(say);
                if (ChoosingTest.Old) yield break;
                if (SlowTest.On) SlowTest.AlmostPromoted(say);
                yield return EndAndGoHome(coop, folder, 4, 2, -1, say);
                yield return NextShift(coop, false, 3, folder, say);
                // As if something the mod doesn't know of ended this player's shift, once the host is done salvaging.
                var last = -1.0; var since = Time.realtimeSinceStartup;
                yield return Until(() => { var total = Campaign.News.Total; if (total != last) { last = total; since = Time.realtimeSinceStartup; } return total > 0 && Time.realtimeSinceStartup - since > 5; }, 90, "the host's salvage in the third shift");
                Check(Campaign.News.State == ShiftState.Working && Working, "the third shift was over before the test could end it early");
                var mine = Campaign.News.Of(coop.LastMe);
                say("Ending this player's shift before the host's, past the mod. Earned so far " + (mine == null ? "?" : mine.Pay.ToString("N0")));
                Main.EventSystem.Post(LevelCompleteEvent.GetEvent());
                yield return EndAndGoHome(coop, folder, 6, 3, mine == null ? 0 : mine.Pay, say);
                yield return NextShift(coop, false, 4, folder, say);
                yield return Steps.Seconds(15);
                say("Last shift. " + Campaign.Summary() + ". " + coop.Share.Summary());
                SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false);
                yield return Steps.Seconds(2);
                yield return Until(() => Game.AtMainMenu, 120, "the main menu");
            }
            yield return Steps.Seconds(3);
            say("Back at the menu. Ships kept out of the save: " + Campaign.KeptOut + ", online calls held back: " + sKept + ". Files: " + string.Join(", ", Directory.GetFiles(sSaves, "*", SearchOption.AllDirectories).Select(f => Path.GetFileName(f) + " " + new FileInfo(f).Length).ToArray()));
        }
    }
}
