// Playing the campaign as a team. Everyone uses their own career: their own debt, rank, upgrades and story.
//
// The host's ship is the one that is worked on. Joining players load a copy of it, which never ends up in their own save.
// Salvage is counted by the host's game. The others are told which parts were counted, and their games count the same
// parts, so that the salvage goals, work orders and reward tiers of their own careers go along.
// At the end of a shift the pay and the costs are split evenly, and everyone gets the XP for the whole team's work.
// Cloning isn't split: whoever died pays for their own clones.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using BBI.Unity.Game;
using CodeStage.AntiCheat.ObscuredTypes;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using State = BBI.Unity.Game.GameSession.GameState;

namespace ShipCoop
{
    public static class Campaign
    {
        const float NewsEvery = 1;

        public static Coop Coop;
        static Journal Log { get { return Coop.Log; } }

        static Ledger sLedger;                 // hosting, or playing alone
        static ShiftNews sTook;                // and the host's numbers that it began with, in this shift
        static Share sTookMine;                // this player's in there
        static int sNumber;
        static ShiftNews sTeam;                // joining: the host's newest numbers of the shift that just ended, only for the team end screen. sEnded decides the pay
        static bool sPaidOut;                  // the game's end screen has worked out this shift's pay
        static double sAlonePay;               // and that pay, for someone who finished without the host
        static ShiftNews sNews, sEnded, sCosts;   // joining: the latest, and the one of the shift that just ended. sCosts: what the costs in the hab are split by
        static int sEndedNumber, sStale = -1, sSkipped;
        static double sCounted;                // joining: what our own game had counted when sNews came
        static bool sLoads;                    // the game loads something, and may count from nothing afterwards
        static bool sSameShip;                 // joining: the ship they were in is loaded again
        static bool sMustEnd, sPosting;
        static State sState;
        static float sNextNews, sNextWork, sEndBy;
        static int sProgressOff, sVisit;
        static readonly Workers sCrew = new Workers();   // hosting: who else is working
        public static int Mirrored, MirrorMissing, MirrorJoined, Blocked;   // for the log

        public static bool InCareer { get { return GameSession.CurrentSessionType == GameSession.SessionType.Career; } }
        public static bool InHab { get { return GameSession.CurrentGameState == State.Hab || Game.Scene == SceneLoader.SceneType.Hab; } }   // the game's state isn't always up to date there
        public static bool AtWork { get { var s = GameSession.CurrentGameState; return !InHab && (s == State.Gameplay || s == State.Paused || s == State.NIS || s == State.GameOver); } }

        public static bool Able;   // the feature is on

        // Whether another PC counts the salvage and the shift. Not one whose pay broke: no news would ever come, and this player's shift
        // could neither start nor end.
        static bool HostCounts { get { return Sharing.Current != null && Sharing.Current.Follows && !Coop.HostIsWithout(FeatureId.Pay); } }
        // Their game does what the host's says.
        public static bool Following { get { return Able && HostCounts && Coop.Session != null && !Coop.Session.IsHost && Coop.Level != null; } }
        public static ShiftNews News { get { return sNews; } }   // for tests
        public static string Summary() { return "Salvage: " + Mirrored + " counted along with the host, " + MirrorMissing + " not found here, " + MirrorJoined + " joined to more here, " + Blocked + " left to the host"; }

        public static void Patch(PatchSet patches)
        {
            // First, and on its own: it keeps the host's ship out of this player's save, so it stays on whatever happens to the rest.
            patches.Add(typeof(PlayerProfileSaveLoadManager), "TrySavePlayerProfileShip", before: "BeforeShipSave", after: "AfterShipSave");
            patches.Apply();

            patches.Needs(typeof(Its));
            patches.Add(typeof(JobBoardScreenController), "ClaimNewShipButtonClicked", before: "BeforeAsked", optional: true);
            patches.Add(typeof(SalvageableSystem), "OnUpdate", after: "AfterSalvage");
            patches.Add(typeof(SalvageableSystem), "UpdateCurrentShipDestroyedValue", before: "BeforeDestroyed", after: "AfterDestroyed");
            patches.Add(typeof(SalvageableSystem), "DestroySalvageableRewards", before: "BeforeLostValue", optional: true);
            foreach (var name in new[] { "MarkStructureGroupAsSalvaged", "MarkStructurePartAsSalvaged", "MarkStructureGroupAsDestroyed", "MarkStructurePartAsDestroyed", "MarkStructureGroupAsScrapped", "MarkStructurePartAsScrapped" })
                patches.Add(typeof(SalvageableUtility), name, before: "BeforeMark");
            patches.Add(typeof(DissolvingSystem), "OnUpdate", before: "BeforeDissolving", after: "AfterDissolving");
            patches.Add(typeof(VaporizationSystem), "DestroyObject", before: "BeforeDissolving", after: "AfterDissolving");
            patches.Add(typeof(HabScreenController), "StartShift", before: "BeforeStart");
            patches.Add(typeof(TriggerableSendToHAB), "SendToHAB", before: "MayEnd");
            patches.Add(typeof(TriggerableLevelComplete), "OnTrigger", before: "MayEnd");
            patches.Add(typeof(LevelCompleteTimer), "InvokeTrigger", before: "MayEnd");
            patches.Add(typeof(PromptPopup), "Confirm", before: "MayConfirm");
            patches.Add(typeof(TriggerableGameStateChange), "OnTrigger", before: "MayChangeState");
            // Careers can be shared without these two.
            if (patches.Has(typeof(Popup))) patches.Add(typeof(InfoPopup), "Continue", before: "MayContinue", optional: true);
            patches.Add(typeof(GameSession), "UpdateCurrentGameState", before: "BeforeState", optional: true);
            patches.Add(typeof(PostMissionScreen), "BuildAndShowSalvageableUIEntries", after: "AfterEntries");
            patches.Add(typeof(PostMissionScreen), "GrantTierRewards", before: "BeforeTiers", after: "AfterTiers");
            patches.Add(typeof(PlayerXPTracker), "GainXPPostMission", before: "BeforeXP");
            patches.Add(typeof(ShiftCycleController), "RefreshEntries", rewrite: "SplitCosts");
            sCanTake = patches.Has(typeof(EndScreen));   // without it a guest continues from the end screen by themselves
            sCanDraw = patches.Has(typeof(Bars));        // without it the ship's bars follow at the next salvage
        }

        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<PromptPopup, PromptPopupData> PromptData = new Private<PromptPopup, PromptPopupData>("mPromptData");
            public static readonly Private<TriggerableGameStateChange, State> NewState = new Private<TriggerableGameStateChange, State>("m_NewState");
            public static readonly Private<PostMissionScreen, ObscuredDouble> Earned = new Private<PostMissionScreen, ObscuredDouble>("mValueEarned");
            public static readonly Private<PostMissionScreen, Dictionary<int, List<RewardTiersAsset.SelectedRewards.DataPair>>> Tiers = new Private<PostMissionScreen, Dictionary<int, List<RewardTiersAsset.SelectedRewards.DataPair>>>("mRewardTiersEarned");
        }
        static class Popup { public static readonly Private<object> ContinueState = new Private<object>(typeof(InfoPopup), "m_OnContinueGameState"); }   // of a type that the game keeps to itself
        static class EndScreen   // for taking a player along from it
        {
            public static readonly Private<CertPopup, Doozy.Engine.UI.UIPopup> Rank = new Private<CertPopup, Doozy.Engine.UI.UIPopup>("mPopup");
            public static readonly Private<CertRewardPopup, Doozy.Engine.UI.UIPopup> Rewards = new Private<CertRewardPopup, Doozy.Engine.UI.UIPopup>("mPopup");
            public static readonly Private<PostMissionScreen, BBI.Unity.Game.UI.XPBarUIController> Bar = new Private<PostMissionScreen, BBI.Unity.Game.UI.XPBarUIController>("m_XPBar");
        }

        static class Bars   // the ship's: on the HUD, in the pause menu and on the end screen
        {
            public static readonly Private<SalvageIndicatorController, SalvageBarController> Salvaged = new("m_InnerBarSalvagedNew"), Destroyed = new("m_InnerBarDestroyedNew");
            public static readonly Private<SalvageIndicatorController, ShipCurrentSalvageProgress> Shown = new("mCurrentSalvageProgress");
            public static readonly Private<SalvageIndicatorController, bool> Stale = new("mSalvageDisplayIsDirty");
        }

        static void Warn(string what, Exception e) { Log.LogWarning("Campaign: " + what + ": " + e); }

        // ---- The ship

        static readonly WeakSet<ShipPreview> sHosts = new WeakSet<ShipPreview>();   // ships that belong to a host, and must stay out of our own save
        static readonly OwnShip sOwn = new OwnShip { Moves = text => Log.LogInfo("Campaign: " + text) };
        public static void Theirs(ShipPreview ship) { sHosts.Add(ship); sOwn.Follow(); }
        public static bool IsTheirs(ShipPreview ship) { return sHosts.Contains(ship); }
        public static int KeptOut;
        static Task<bool> sSaving;             // the game writes a ship over this player's own from before, which is kept in sKept
        static bool sWatch;                    // whether it does so in the call that is under way
        static string sKept, sAgain, sSay;     // sAgain: when it is tried again if this fails. sSay: waits until the game has loaded

        // The game writes over the file of this player's half-finished ship. Not with a host's ship, and with another of their own only
        // once the one they left behind is kept elsewhere. The game never looks at how this ended, so an error has to be caught and told here.
        // It does this on the way from a shift to the Hab, and from the Hab to the main menu, but not from the bay to the main menu.
        static bool BeforeShipSave(PlayerProfile __0, ShipPreview __1, ref Task<bool> __result)
        {
            sWatch = false;
            if (__1 == null) return true;
            if (!sHosts.Contains(__1))
            {
                if (!sOwn.Followed) { sOwn.Saved(__1); return true; }   // nothing below may keep someone's ship from being saved who never followed a host
                WatchSave();   // the one before this
                var state = GameSession.CurrentGameState;
                var leaving = state == State.Hab || (state == State.Paused && GameSession.PrevGameState == State.Hab);   // as the game itself asks at this very moment. Then this is the last time for this ship
                sAgain = leaving ? "" : " Mend that first. Then it's tried again after your next shift, and when you go to the main menu from the Hab, but not from the bay. If you close the game before that, this ship is lost.";
                try { sWatch = KeepOwn(__0, __1); return true; }
                catch (Exception e)
                {
                    Warn("this player's own ship from before could be neither copied nor moved, so the one they have now isn't saved over it", e);
                    sSay = "This ship isn't saved, as your own from before could be neither copied nor moved. Is another program using that file?" + sAgain + " Your own from before is still in its place.";
                }
            }
            else { KeptOut++; Log.LogInfo("The host's ship isn't saved over this player's own"); }
            __result = Task.FromResult(true);
            return false;
        }

        // The game drops the task that it returns, so nobody but us would hear that a ship couldn't be written. This one is only about the
        // file. The other also covers what comes after it for the Steam cloud, and an error there is no reason to put the old ship back.
        // This also runs when the game wasn't let.
        static void AfterShipSave(ShipPreview __1) { if (sWatch && sSaving == null) sSaving = __1.currentWriteTask ?? Task.FromResult(false); sWatch = false; }

        // In every frame, also when the rest of this feature has stopped. Nobody is told that a ship took the place of another before it has.
        public static void WatchSave()
        {
            if (sSaving != null && sSaving.IsCompleted) { var saving = sSaving; sSaving = null; SaveEnded(saving); }
            if (sSay == null || Game.Loading) return;
            Coop.Tell(sSay, 30);
            sSay = null;
        }

        static void SaveEnded(Task<bool> saving)
        {
            var saved = saving.Status == TaskStatus.RanToCompletion && saving.Result;
            if (!saved) Log.LogWarning("Campaign: the game couldn't save this player's ship: " + (saving.Exception == null ? "it gave no reason" : saving.Exception.GetBaseException().ToString()));
            var where = "\"" + sKept + "\", beside the game's Saves folder. Put it back only while the game is closed.";
            var failed = "This ship couldn't be saved. Is the disk full, or is another program using the file?" + sAgain;   // first what can still be done, and only then where the other one is
            try
            {
                sOwn.Ended(saved);
                Log.LogInfo(saved ? "The ship is saved in the place of this player's own from before" : "This player's own ship from before is back in its place");
                sSay = saved ? "This ship takes the place of your own from before. That one is kept in " + where
                    : failed + " Your own from before is back in its place.";
            }
            catch (Exception e)
            {
                Warn("this player's own ship from before couldn't go back to its place, and stays in \"" + sKept + "\"", e);
                sSay = failed + " Your own from before is kept in " + where;
            }
        }

        // Whether one of theirs from before is kept, and it depends on the end of this save what becomes of it.
        static bool KeepOwn(PlayerProfile profile, ShipPreview ship)
        {
            if (profile == null) return false;   // the game saves nothing then
            var from = ship.LoadedSpawnSaveData;
            var kept = sOwn.Replace(ship, profile.ShipInProgressFileName(), from.IsValid() ? from.SourceFileName : null, Path.Combine(Keeping.Folder, Backups.Folder), DateTime.Now);
            if (kept == null) return false;
            sKept = File.Exists(kept) ? Path.GetFileName(kept) : Backups.Folder + "\\" + Path.GetFileName(kept);   // the file itself when there was no copy
            Log.LogInfo("This player's own ship from before makes way for \"" + ship.ShipName + "\". It is kept in \"" + sKept + "\"");
            return true;
        }

        // Claim was pressed on the job board, before the game asks. It only asks about the ship in the bay, and that is the host's.
        static void BeforeAsked()
        {
            try
            {
                if (!sOwn.Followed || Following || !InCareer || Choosing.Now != Claim.Free) return;
                var bay = ModuleService.Instance.CurrentShipPreview;
                if (bay != null && !sHosts.Contains(bay)) return;
                if (File.Exists(PlayerProfileService.Instance.Profile.ShipInProgressFileName())) Coop.Tell("The ship you claim now takes the place of your own saved one. To go on with that, continue your career from the main menu.", 25);
            }
            catch (Exception e) { Warn("couldn't tell about this player's own ship", e); }
        }

        // What the host's game is about to load. Null if it can't be shared.
        public static byte[] Pack(ShipPreview ship, out bool saved)
        {
            var from = ship.LoadedSpawnSaveData;
            saved = from.IsValid() && File.Exists(from.SourceFileName);
            var bytes = saved ? File.ReadAllBytes(from.SourceFileName) : Game.WriteLayout(ship);
            var packed = LevelInfo.Zip(bytes);
            Log.LogInfo("Career ship \"" + ship.ShipName + "\", " + (saved ? "half finished" : "new") + ", " + bytes.Length / 1024 + " KB, " + packed.Length / 1024 + " KB to send");
            return packed.Length < Wire.MaxFrame - 1024 ? packed : null;
        }

        // Why this player can't join a career ship, or null.
        public static string CantJoin()
        {
            var service = PlayerProfileService.Instance;
            var profile = service == null || !service.ValidProfileLoaded() ? null : service.Profile;
            if (profile == null || profile.PlayerProfileType == PlayerProfileType.FreeMode || profile.PlayerProfileType == PlayerProfileType.Automation) return "The host is playing their career. Choose or start a career of your own on the main menu, then you'll follow.";
            if (!profile.TutorialCompleted) return "The host is playing their career. Finish the training in your own career first, then you can join.";
            return null;
        }

        // ---- Which parts were salvaged

        static readonly HashSet<Entity> sCountedSalvaged = new HashSet<Entity>(), sCountedDestroyed = new HashSet<Entity>();

        static AssetTypeID<CurrencyAsset> Credits { get { return Main.Instance.MainSettings.PlayerSettings.CreditsCurrencyAsset.ID; } }

        static double Value(SalvageableSystem.ProcessedSalvageableInfo info)
        {
            if (info.Rewards == null) return 0;
            var credits = Credits; var sum = 0.0;
            foreach (var r in info.Rewards) if (r.CurrencyAssetID == credits) sum += r.ValueAtTimeOfProcessing;
            return sum;
        }

        static SalvageableSystem System_ { get { return World.DefaultGameObjectInjectionWorld.GetExistingSystem<SalvageableSystem>(); } }
        public static bool AnySalvaged { get { var system = System_; return system != null && system.SalvagedSalvageables.Count > 0; } }   // cheap enough for every frame
        public static double Counted() { var system = System_; return system == null ? 0 : system.SalvagedSalvageables.Values.Sum(v => Value(v)); }

        // Hosting: whatever the game has just counted.
        static void AfterSalvage(SalvageableSystem __instance)
        {
            if (Coop == null || Sharing.Current == null || Sharing.Current.Follows) return;
            try
            {
                var items = new List<List<Salvaged.Item>>();   // each is one thing that the game counted
                Take(__instance.EntityManager, __instance.SalvagedSalvageables, sCountedSalvaged, Outcome.Salvaged, items);
                Take(__instance.EntityManager, __instance.DestroyedSalvageables, sCountedDestroyed, Outcome.Destroyed, items);
                if (items.Count == 0 || Coop.Session == null || !Coop.Session.IsHost) return;   // someone who just came back still counts their own for a moment
                foreach (var message in Salvaged.Split(Coop.Visit, items)) Coop.Session.Send(Msg.Salvage, message.ToBytes());
            }
            catch (Exception e) { Warn("couldn't read what was salvaged", e); }
        }

        public static readonly HashSet<ulong> OnBarge = new HashSet<ulong>();   // hosting: parts that were put there, by name

        static void Take(EntityManager manager, Dictionary<Entity, SalvageableSystem.ProcessedSalvageableInfo> all, HashSet<Entity> seen, Outcome how, List<List<Salvaged.Item>> items)
        {
            if (seen.Count > 0) seen.RemoveWhere(e => !all.ContainsKey(e));   // the game starts its list again for a new shift
            if (all.Count == seen.Count) return;
            foreach (var one in all)
            {
                if (!seen.Add(one.Key)) continue;
                var group = manager.Exists(one.Key) && manager.HasComponent<StructureGroup>(one.Key);
                var names = Names(manager, one.Key);
                if (sLedger != null && how == Outcome.Salvaged) sLedger.Count(how, Value(one.Value), Sharing.Current.Who(names));
                if (Coop.List != null) Coop.List.Salvaged(one.Value.SalvagedBy);
                if (one.Value.SalvagedBy == SalvagedBy.Barge) OnBarge.UnionWith(names);
                if (names.Count > 0) items.Add(names.Select(n => new Salvaged.Item { Part = n, Group = group, How = how, By = (byte)one.Value.SalvagedBy }).ToList());
            }
        }

        // This player's ledger starts with what their game has counted so far, so none of that may be counted again with the next thing.
        static void Known()
        {
            var system = System_; if (system == null) return;
            sCountedSalvaged.UnionWith(system.SalvagedSalvageables.Keys); sCountedDestroyed.UnionWith(system.DestroyedSalvageables.Keys);
            foreach (var one in system.SalvagedSalvageables) if (one.Value.SalvagedBy == SalvagedBy.Barge) OnBarge.UnionWith(Names(system.EntityManager, one.Key));
        }

        // A body has gone into the furnace (Damage\Machines.cs). Only where the shift is counted: on the host's PC, or alone. On the last screen the pay is worked out already.
        public static void Burnt(double value) { if (sLedger != null && InCareer && !sPaidOut) sLedger.Burnt(value); }

        // What is destroyed counts as the game counts it: scraps can still be worth something, which it takes off again later.
        static void BeforeDestroyed(ref float __state) { ShipCurrentSalvageProgress p; Entity e; __state = Progress(out p, out e) ? p.CurrentDestroyedCreditValue : 0; }
        static void AfterDestroyed(Entity __2, float __state)
        {
            if (sLedger == null || Sharing.Current == null || Sharing.Current.Follows) return;
            try { ShipCurrentSalvageProgress p; Entity e; if (Progress(out p, out e)) sLedger.Count(Outcome.Destroyed, p.CurrentDestroyedCreditValue - __state, Sharing.Current.Who(Names(World.DefaultGameObjectInjectionWorld.EntityManager, __2))); }
            catch (Exception ex) { Warn("couldn't tell who destroyed something", ex); }
        }

        // A thing that is worth nothing whole, such as a canister of thruster fuel, breaks into scrap that is worth something. When that is
        // destroyed too, the game adds its value to a list that it never made for this thing. That is an error in every frame until the thing
        // is gone, and until then the game counts no joined piece that is destroyed. Without the value it goes on, and nobody is paid for it anyway.
        static bool BeforeLostValue(SalvageableSystem __instance, Entity __0)
        {
            SalvageableSystem.ProcessedSalvageableInfo info;
            return !__instance.DestroyedSalvageables.TryGetValue(__0, out info) || info.Rewards != null;
        }

        // The names of a part, or of everything in a group.
        public static List<ulong> Names(EntityManager manager, Entity entity)   // public for tests
        {
            var names = new List<ulong>();
            if (!manager.Exists(entity)) return names;
            if (manager.HasComponent<StructurePart>(entity)) { var name = Cutting.NameEver(manager.GetComponentObject<StructurePart>(entity)); if (name != 0) names.Add(name); }
            else if (manager.HasComponent<PartConnection>(entity))
                foreach (var part in manager.GetBuffer<PartConnection>(entity).ToNativeArray(Allocator.Temp).ToArray())
                {
                    if (!manager.Exists(part.Value) || !manager.HasComponent<StructurePart>(part.Value)) continue;
                    var name = Cutting.NameEver(manager.GetComponentObject<StructurePart>(part.Value));
                    if (name != 0) names.Add(name);
                }
            return names;
        }

        // The first of them, or 0. A joined piece can have hundreds, and most of the time one is enough to know that it is part of the ship.
        public static ulong AnyName(EntityManager manager, Entity entity)
        {
            if (!manager.Exists(entity)) return 0;
            if (manager.HasComponent<StructurePart>(entity)) return Cutting.NameEver(manager.GetComponentObject<StructurePart>(entity));
            if (!manager.HasComponent<PartConnection>(entity)) return 0;
            var parts = manager.GetBuffer<PartConnection>(entity);
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i].Value;
                if (!manager.Exists(part) || !manager.HasComponent<StructurePart>(part)) continue;
                var name = Cutting.NameEver(manager.GetComponentObject<StructurePart>(part));
                if (name != 0) return name;
            }
            return 0;
        }

        // Joining: only what the host's game counts is counted here. What burns or melts away does so on both, so that may go ahead.
        static bool sMirroring, sDissolving;
        static void BeforeDissolving() { sDissolving = true; }
        static void AfterDissolving() { sDissolving = false; }

        static bool BeforeMark(EntityManager __1, Entity __2)
        {
            if (sMirroring || sDissolving || Sharing.Current == null || !Sharing.Current.Follows) return true;
            try { if (Names(__1, __2).Count == 0) return true; }
            catch (Exception e) { Warn("couldn't tell whose salvage this is", e); return true; }
            Blocked++;
            return false;
        }

        // Joining: the host's game counted these.
        public static void Mirror(Salvaged done)
        {
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var commands = new EntityCommandBuffer(Allocator.TempJob);
            var told = new HashSet<ulong>(done.Items.Select(i => i.Part));
            var pieces = new HashSet<Entity>();
            sMirroring = true;
            try
            {
                foreach (var item in done.Items)
                {
                    var part = Cutting.Find(item.Part);
                    if (Coop.List != null && part != null) Coop.List.Salvaged((SalvagedBy)item.By);
                    if (part == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) { MirrorMissing++; continue; }
                    var entity = part.Entity; var by = (SalvagedBy)item.By;
                    // The game counts a joined piece once and skips its parts. A part that is loose here already is counted by itself, below.
                    if (item.Group && manager.HasComponent<StructureGroupMember>(entity) && manager.GetComponentData<StructureGroupMember>(entity).GroupIsValid)
                    {
                        entity = manager.GetComponentData<StructureGroupMember>(entity).GroupEntity;
                        if (!pieces.Add(entity)) continue;
                        var names = Names(manager, entity);
                        if (names.Count == 0) { MirrorMissing++; continue; }   // gone already
                        if (!names.All(told.Contains))
                        {
                            MirrorJoined++;
                            Log.LogInfo("Campaign: not counted, as it is joined to more here than on the host's PC: " + item.Part.ToString("x") + ", " + names.Count(n => !told.Contains(n)) + " of " + names.Count + " parts too many");
                            continue;
                        }
                        Mirrored++;
                        if (item.How == Outcome.Salvaged) SalvageableUtility.MarkStructureGroupAsSalvaged(commands, manager, entity, false, by, null);
                        else SalvageableUtility.MarkStructureGroupAsDestroyed(commands, manager, entity, by);
                        continue;
                    }
                    if (item.How == Outcome.Salvaged) SalvageableUtility.MarkStructurePartAsSalvaged(commands, manager, entity, false, by, null);
                    else SalvageableUtility.MarkStructurePartAsDestroyed(commands, manager, entity, by);
                    Mirrored++;
                }
                commands.Playback(manager);
            }
            finally { sMirroring = false; commands.Dispose(); }
        }

        // ---- The shift

        static bool Progress(out ShipCurrentSalvageProgress progress, out Entity manifest)
        {
            progress = new ShipCurrentSalvageProgress(); manifest = Entity.Null;
            var modules = ModuleService.Instance; var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            if (modules == null || modules.CurrentShipPreview == null) return false;
            manifest = modules.CurrentManifest;
            if (!manager.Exists(manifest) || !manager.HasComponent<ShipCurrentSalvageProgress>(manifest)) return false;
            progress = manager.GetComponentData<ShipCurrentSalvageProgress>(manifest);
            return true;
        }

        static EntityQuery sClock; static World sClockWorld;
        internal static bool Clock(out Entity holder, out GameSessionTimerData clock)
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (sClockWorld != world) { sClock = world.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<GameSessionTimerData>()); sClockWorld = world; }
            holder = Entity.Null; clock = new GameSessionTimerData();
            if (sClock.CalculateEntityCount() != 1) return false;
            holder = sClock.GetSingletonEntity();
            clock = world.EntityManager.GetComponentData<GameSessionTimerData>(holder);
            return true;
        }

        static void Fresh()
        {
            sLedger = null; sTook = null; sNews = sEnded = sTeam = null; sMustEnd = false; sProgressOff = 0; sCounted = 0; sCrew.Clear();
            sCountedSalvaged.Clear(); sCountedDestroyed.Clear(); OnBarge.Clear();
            sState = GameSession.CurrentGameState;
            sWaiting = null; sStarted = sOver = sGaveUp = -1; sTaking = sSameShip = false; sBlocked = -1;
        }

        // Joining: the ship they were in is loaded again, in the middle of a shift. When it is one that begins in the Hab, their shift has to
        // start once more, though by its number it is the one that they were in.
        public static void SameShip() { sSameShip = true; }

        // A guest who pressed Start in the Hab before the host started. The game's Hab screen has moved on by then
        // (0.17.1: the guest was left with nothing to press), so their shift starts by itself when the host's does.
        static HabScreenController sWaiting;
        public static bool StartsWithHost { get { return sWaiting != null; } }   // for tests
        public static int StartedWithHost;   // for tests

        static void WatchWaiting()
        {
            if (sWaiting == null) return;
            if (!InHab || !InCareer) { sWaiting = null; return; }
            if (!Following) GiveHabBack(Coop.Connected && Coop.Level != null ? "Your shift no longer starts with the host's. Start it when you're ready." : "The host isn't in a shift any more. Start yours when you're ready.");   // the host left or went back to the menu
        }

        // Their Hab menu, to start when they choose.
        static void GiveHabBack(string text)
        {
            var hab = sWaiting; sWaiting = null;
            if (hab == null || !InHab || !InCareer) return;
            try { var menu = new Private<HabScreenController, DoozyEventSender>("m_GoToHabMenu").Of(hab); if (menu != null) menu.SendEvent(); }
            catch (Exception e) { Warn("couldn't bring the Hab menu back", e); }
            Coop.Tell(text, 10);
        }

        // From here on this player's shift is their own. What was worked out already stays: sCosts belongs to the pay that was split with it.
        public static void LetGo()
        {
            Able = false;
            sLedger = null; sTook = null; sNews = sEnded = sTeam = null; sMustEnd = sTaking = sSameShip = false; sBlocked = -1;   // before anything that can go wrong
            try { GiveHabBack("Start your shift when you're ready."); }
            finally { FreeClock(); }
        }

        // ---- The host is in the next shift while this player is still on the end screen of the last one, or on the way home from it. They
        // are taken along (the author's choice, B-036): out of the end screen the way the game itself goes, so that a promotion is kept, to
        // the Hab, and from there into the shift.
        static int sStarted = -1;            // the shift this player's was last started for
        static int sOver = -1;               // the shift whose end screen this player is on, or was on last
        static int sGaveUp = -1;             // the host's shift they couldn't be taken along to
        static bool sTaking, sCanTake;
        static int sTakingTo;
        const string ByYourself = "The host has started the next shift. Continue to the Hab, and yours starts too.";
        static float sTakeNext, sTakeBy;
        static double sBlocked = -1;         // since when the game blocks all keys in the Hab
        public static int TakenAlong, HabKeys;   // for tests

        // Is the host at work in a later shift than the one this player has ended? On another ship always: its shifts may have the same numbers.
        static bool Next(ShiftNews news)
        {
            if (news.State != ShiftState.Working || !InCareer || Coop.Level == null || !Coop.Level.Career || news.Visit != Coop.Level.Visit || Coop.Visit == 0) return false;
            return news.Visit != Coop.Visit || (sOver >= 0 && news.Number != sOver);
        }

        // Which shift's end screen is this? Someone who never got past the bay's loading screen heard no news at work: then the one started for them.
        static void SeeEnd()
        {
            if (GameSession.CurrentGameState != State.GameComplete || Game.Loading || Coop.Visit == 0) return;
            var number = Keeping.Number(Coop.Visit);
            if (number < 0) number = sStarted;
            if (number < 0 && sOver < 0 && sEnded != null) number = sEndedNumber;
            if (number >= 0) sOver = number;
        }

        static void TakeAlong()
        {
            SeeEnd();
            if (GameSession.CurrentGameState != State.GameComplete) sPaidOut = false;   // Team() does too, but nobody asks it once the team's rows have failed
            if (!sTaking || Game.Loading) return;
            if (GameSession.CurrentGameState != State.GameComplete || Coop.Session == null || Coop.Session.State != Link.Connected) { sTaking = false; return; }
            var now = Time.realtimeSinceStartup;
            if (!sPaidOut || now < sTakeNext) return;   // the pay comes first
            sTakeNext = now + 0.5f;
            try
            {
                var screen = Resources.FindObjectsOfTypeAll<PostMissionScreen>().FirstOrDefault(s => s.gameObject.scene.IsValid());
                if (screen == null) return;
                var late = now > sTakeBy;
                // A promotion's pop-ups stop the game's clock until they are continued.
                foreach (var popup in Resources.FindObjectsOfTypeAll<CertPopup>())
                {
                    if (!popup.gameObject.scene.IsValid() || EndScreen.Rank.Of(popup) == null) continue;
                    if (late || (bool)AccessTools.Property(typeof(CertPopup), "PopupIsVisible").GetValue(popup, null)) AccessTools.Method(typeof(CertPopup), "Continue").Invoke(popup, null);
                    return;
                }
                foreach (var popup in Resources.FindObjectsOfTypeAll<CertRewardPopup>())
                {
                    if (!popup.gameObject.scene.IsValid() || EndScreen.Rewards.Of(popup) == null) continue;
                    if (late || (bool)AccessTools.Property(typeof(CertRewardPopup), "PopupIsVisible").GetValue(popup, null)) AccessTools.Method(typeof(CertRewardPopup), "Continue").Invoke(popup, null);
                    return;
                }
                // As if the rank-up had been played: the game then closes the screen, and promotes once.
                if (late) AccessTools.Method(typeof(BBI.Unity.Game.UI.XPBarUIController), "ChangeBarState").Invoke(EndScreen.Bar.Of(screen), new object[] { BBI.Unity.Game.UI.XPBarUIController.AnimationState.Complete });
                screen.ContinueFlow();
            }
            catch (Exception e) { sTaking = false; sGaveUp = sTakingTo; Warn("couldn't leave the end screen", e); Coop.Tell(ByYourself, 15); }
        }

        // Can the shift start from the Hab this moment? soon: straight after coming home, when the game may still be moving the camera.
        static bool HabReady(bool soon)
        {
            var keys = ActionBlockerService.Instance;
            if (!soon || keys == null || !keys.IsBlockingAnyAndAllActions()) { sBlocked = -1; return true; }
            if (sBlocked < 0) sBlocked = Session.Now;
            if (Session.Now - sBlocked < 10) return false;
            sBlocked = -1;
            return true;
        }

        // The Hab charges for the last shift on a page that it shows first. Whoever is taken into the next one before they came to it is
        // charged here, the way that page does it: else rent and interest are paid once for two shifts, and this player's own clones never.
        public static void ChargeFees()
        {
            try
            {
                var service = PlayerProfileService.Instance; var profile = service == null ? null : service.Profile;
                if (!InHab || !InCareer || profile == null || !profile.TutorialCompleted || !profile.HasPendingShiftExpenses) return;
                var page = Resources.FindObjectsOfTypeAll<ShiftCycleController>().FirstOrDefault(p => p.gameObject.scene.IsValid());
                if (page == null) { Log.LogWarning("Campaign: the fees of the last shift weren't charged, as the Hab has no page for them"); return; }
                var before = Money(profile);
                AccessTools.PropertySetter(typeof(PlayerProfile), "HasPendingShiftExpenses").Invoke(profile, new object[] { false });   // first, so that an error on the way can't take them twice
                AccessTools.Method(typeof(ShiftCycleController), "RefreshEntries").Invoke(page, null);
                FeesTaken++; FeesLast = before - Money(profile);
                Log.LogInfo("Campaign: charged the fees of the last shift before the next one: " + FeesLast.ToString("N0"));
                Coop.Tell("The fees for your last shift were taken. The Hab had no time to show them.", 10);
            }
            catch (Exception e) { Warn("couldn't charge the fees of the last shift", e); }
        }
        static double Money(PlayerProfile profile) { var id = Credits; return profile.CurrencyController.Currencies.Where(c => c.Key == id).Sum(c => (double)c.Value.Amount); }
        public static int FeesTaken; public static double FeesLast;   // for tests

        // The guest isn't ready after all. The host's start still starts them.
        public static void StopWaiting() { sWaiting = null; }

        public static void Update(bool ready)
        {
            WatchWaiting();
            TakeAlong();
            if (InHab || GameSession.CurrentGameState == State.GameComplete) sMustEnd = false;   // over already. Without the host nobody else forgets it, and it would end the next one
            // A ship that was built again counts from nothing: what is salvaged in it now is new. Its history doesn't bring the count back.
            if (!ready) sLoads = true;
            else if (sLoads) { sLoads = false; sCounted = Math.Min(sCounted, Counted()); }
            if (!ready || Coop.Visit == 0 || Sharing.Current == null)
            {
                if (ready && Coop.Visit != 0) FreeClock();   // this PC shares nothing in this ship, so nobody else would
                if (!ready && sVisit != 0 && Coop.Visit != sVisit) { sVisit = 0; Fresh(); }
                return;
            }
            if (Coop.Visit != sVisit) { sVisit = Coop.Visit; Fresh(); }
            if (AtWork) sSameShip = false;                 // it didn't begin in the Hab, or they have started
            var state = GameSession.CurrentGameState; var before = sState; sState = state;
            if (HostCounts && sLedger != null) { sLedger = null; sTook = null; sNews = null; }   // following a host again
            if (Following) Follow(state);
            else if (Coop.Session == null || Coop.Session.IsHost) Lead(state, before);
            else
            {
                if (sLedger != null && (Coop.HostIsWithout(FeatureId.Pay) || Coop.HostIsWithout(FeatureId.Sharing))) GiveBack();
                if (before == State.GameComplete && state != State.GameComplete) { sNews = sEnded = sTook = null; sLedger = null; sCounted = 0; }   // the host's numbers were for that shift, not for one this player does alone
                Alone();
            }
        }

        // Joined again, and no news will come from this host. So it is as before the break: their last numbers, and what this game has counted
        // since.
        static void GiveBack()
        {
            if (sTook != null) sTook.Renumber(sTookMine, Coop.LastMe);
            sNews = sTook;
            sLedger = null; sTook = null;
        }

        // Hosting, or before anyone has joined.
        static void Lead(State state, State before)
        {
            FreeClock();   // no host's any more: after Disconnect too, this player's own time ends their shift
            if (sLedger == null || (before == State.GameComplete && state != State.GameComplete))
            {
                var first = sLedger == null;
                // The host's last numbers can be of a shift that is over for this player, or that they haven't begun.
                var leaving = before == State.GameComplete && state != State.GameComplete;
                var mine = first && !Keeping.Own(Coop.Visit) && Ledger.GoesOn(sNews, sOver, InHab, state == State.GameComplete, leaving) ? sNews.Mine(Coop.LastMe, Coop.LastName) : null;
                sTook = mine != null ? sNews : null; sTookMine = mine;
                // Taking over a host's ship, which keeps its name: the numbers of their shifts are taken, and the others remember them.
                if (first && !Coop.OwnShip) sNumber = (BitConverter.ToInt32(Login.Random(4), 0) & 0x3FFFFFFF) + 1000;
                sLedger = new Ledger(++sNumber); sFinished = null;
                sNews = null;
                if (first) Known();
                sLedger.Working(new[] { new KeyValuePair<int, string>(0, Coop.MyName) });
                if (mine != null) sLedger.TakeOver(mine, Counted() - sCounted);
                else if (first && !InHab && !leaving) sLedger.Count(Outcome.Salvaged, Counted(), 0);   // until the ship is loaded again, the game's count is still that of the shift before
                sNextWork = 0;
                if (!first) sCrew.Clear();   // whoever is still there turns up again by themselves
            }
            var ended = state == State.GameComplete && before != State.GameComplete;
            if (!ended && Time.realtimeSinceStartup < sNextWork) return;
            sNextWork = Time.realtimeSinceStartup + 0.2f;
            var now = Session.Now;
            var connected = Coop.OtherIds().ToArray();
            sCrew.Only(connected);
            foreach (var other in Coop.InShip(2)) sCrew.Saw(other.Key, other.Value, now);
            sLedger.Working(new[] { new KeyValuePair<int, string>(0, Coop.MyName) }.Concat(sCrew.Working(now)), connected);
            if (ended)
            {
                sLedger.Finishing(connected);
                var end = sLedger.News(Coop.Visit); sFinished = end.With(end.Of(0));
                CloneBill.Close();
            }
            TeamCount.Host(sLedger, state, ended, connected);
            if (Coop.Session == null && AtWork) Keeping.Alone(() => sLedger.News(Coop.Visit).Of(0).Pay);   // only counts in a ship this player followed a host to
            if (Coop.Session == null || (!ended && Time.realtimeSinceStartup < sNextNews)) return;
            sNextNews = Time.realtimeSinceStartup + NewsEvery;
            var news = Tell();
            sLastEnd.Told(news);
            Coop.Session.Send(Msg.Shift, news.ToBytes());
        }

        // Hosting: someone's connection is there, or is back. They may still be at work in the shift that has ended here since.
        static readonly LastEnd sLastEnd = new LastEnd();
        public static void Joined(int player)
        {
            if (!Able || sLedger == null || Coop.Session == null || !Coop.Session.IsHost || Coop.Visit == 0 || Sharing.Current == null || Sharing.Current.Follows) return;   // without sharing, whoever joins goes on in their own copy
            var end = sLastEnd.For(Coop.Visit, Now);
            if (end != null) Coop.Session.SendTo(player, Msg.Shift, end.ToBytes());   // after the ship and its story (Coop.Joined), and before all other news
        }

        static ShiftState Now => InHab ? ShiftState.Hab : GameSession.CurrentGameState == State.GameComplete ? ShiftState.Ended : ShiftState.Working;

        static ShiftNews Tell()
        {
            var news = sLedger.News(Coop.Visit);
            news.State = Now;
            ShipCurrentSalvageProgress progress; Entity entity; GameSessionTimerData clock;
            if (Progress(out progress, out entity)) { news.Salvaged = Mathf.Max(0, progress.CurrentSalvagedCreditValue); news.Destroyed = Mathf.Max(0, progress.CurrentDestroyedCreditValue); }
            if (Clock(out entity, out clock)) { news.Clock = true; news.Flags = clock.Flags; news.Start = Mathf.Max(0, clock.StartTime); news.Now = Mathf.Max(0, clock.CurrentTime); news.Longest = Mathf.Max(0, clock.MaxTime); }
            return news;
        }

        // The others who were there at the end of the shift that is ending here, as the host has it. Null when no host counts for this player.
        // soon: this PC is the host's, and will know in a moment.
        static int[] sFinished;
        public static int[] Finished(out bool soon)
        {
            soon = false;
            if (!Able) return null;
            if (sLedger != null && !HostCounts) { soon = sFinished == null; return sFinished; }
            if (!HostCounts || sEnded == null || !(sPosting || TeamCount.Shift == sEndedNumber)) return null;
            return sEnded.With(sEnded.Mine(Coop.LastMe, Coop.LastName));
        }

        // The host's number of the shift that this player is in, or -1.
        public static int Number => sLedger != null ? sLedger.Number : TeamCount.Shift;

        // Someone's connection ended. On purpose: what is salvaged from now on isn't split with them.
        public static void Gone(int player, bool onPurpose)
        {
            if (onPurpose) sCrew.Left(player); else sCrew.Lost(player);
            if (sLedger != null) sLedger.Gone(player);
        }

        public static void Receive(int from, Died died) { TeamCount.Receive(sLedger, from, died); }

        // Joining: the host's last word about a shift, also about one in a ship that this player isn't in. False: it was about another ship.
        public static readonly ShiftHeard Heard = new ShiftHeard();

        // Joining
        public static void Receive(ShiftNews news)
        {
            if (news.State == ShiftState.EndedBefore)   // told once as this player came back
            {
                if (!LastEnd.Ends(news, InCareer && AtWork ? Keeping.Number(Coop.Visit) : -1)) return;
                news = news.As(ShiftState.Ended);
            }
            Heard.Said(news.Visit, news.State == ShiftState.Working);
            // Also when it is about another ship: that one is only loaded once this player has left the end screen (ShipFlow.Follow).
            SeeEnd();
            if (!sTaking && Next(news) && news.Number != sGaveUp && GameSession.CurrentGameState == State.GameComplete && !Game.Loading)
            {
                if (!sCanTake) { sGaveUp = news.Number; Coop.Tell(ByYourself, 15); return; }
                sTaking = true; sTakingTo = news.Number; sTakeNext = 0; sTakeBy = Time.realtimeSinceStartup + 20; TakenAlong++;
                Log.LogInfo("The host is in shift " + news.Number + "; taking this player along from the end screen of shift " + sOver);
                Coop.Tell("The host has started the next shift. You're being brought along.", 10);
            }
            // The Hab's loading screen waits for a key, and until then the game counts as loading. Nobody may be there to press it.
            if (Next(news) && (news.Visit != Coop.Visit || sStarted != news.Number) && GameSession.CurrentGameState == State.LoadingComplete && Game.Scene == SceneLoader.SceneType.Hab)
            {
                HabKeys++; Log.LogInfo("The host is in shift " + news.Number + "; pressing on from the Hab's loading screen");
                Game.PressAnyKey();
                return;
            }
            if (news.Visit != Coop.Visit || Coop.Visit == 0 || !Coop.ShipReady || Coop.Visit != sVisit) return;
            if (news.State == ShiftState.Ended && InCareer && !InHab && Keeping.Own(Coop.Visit)) return;   // of a shift that was over for this player before they began their own
            if (news.State == ShiftState.Working && InHab && InCareer && Game.Loading) return;   // the Hab isn't there yet, so the shift can't start from it. The next news comes in a second
            var next = Next(news) && sStarted != news.Number;   // it began while this player was still on the way home
            var start = news.State == ShiftState.Working && InHab && InCareer && (next || sSameShip || sNews == null || sNews.State != ShiftState.Working);
            if (start && (Coop.Fetching || !HabReady(next || HabScene.On))) return;
            // Something in these numbers still waits for its moment here. Counted after them, it would look like what this player salvaged alone
            // later on. The next news comes in a second.
            if (news.State == ShiftState.Working && sNews != null && sNews.State == news.State && sNews.Number == news.Number && Sharing.Current != null && Sharing.Current.SalvageWaits && ++sSkipped < 3) return;
            sSkipped = 0;
            sNews = news; sCounted = Counted();
            if (news.State == ShiftState.Ended && (sEnded == null || news.Number != sEndedNumber)) { sEnded = news; sEndedNumber = news.Number; sMustEnd = !InHab; sEndBy = Time.realtimeSinceStartup + 5; }
            if (sEnded != null && news.Number == sEndedNumber) sTeam = news;
            // Not the next shift's while this player's own is still about to end.
            if (InCareer && AtWork && (!sMustEnd || news.Number == sEndedNumber)) Keeping.Heard(news, sMustEnd, HostCounts);
            if (start)
            {
                sStarted = news.Number; sSameShip = false;
                // The host's start starts everyone's (the user's choice: the host decides).
                var asked = sWaiting != null;
                var hab = sWaiting != null ? sWaiting : Resources.FindObjectsOfTypeAll<HabScreenController>().FirstOrDefault(h => h.gameObject.scene.IsValid());
                sWaiting = null;
                if (hab != null)
                {
                    Coop.Log.LogInfo("The host started the shift; starting this player's" + (asked ? ", as they asked" : ""));
                    Coop.Tell("The host has started the shift. Yours is starting." + (HabScene.Returns ? " This call comes again on another evening." : ""), 8);
                    StartedWithHost++;
                    GoAlong(hab);
                }
                else Coop.Tell("The host has started the shift. Start yours when you're ready.", 12);
            }
            if (news.State != ShiftState.Working) return;
            if (Following) SetClock(news);
            if (Sharing.Current == null || !Sharing.Current.CaughtUp || Sharing.Current.SalvageWaits || !Progress(out var progress, out _)) return;
            if (Same(progress, news)) { sProgressOff = 0; return; }
            if (++sProgressOff < 3) return;   // it may only be a moment behind
            sProgressOff = 0;
            TakeProgress(news, false);
        }

        // From the Hab into the host's shift. It isn't one of this player's own, so none is counted for their career, as the game's own prompt would.
        public static void GoAlong(HabScreenController hab)
        {
            ChargeFees();
            Game.ClearHab(Log);
            try { HabScene.Cut(); } catch (Exception e) { Warn("couldn't end the evening's scene", e); }
            try { hab.StartShift(); } catch (Exception e) { Warn("couldn't start the shift", e); Coop.Tell("The host has started the shift. Start yours when you're ready.", 12); }
            if (Game.Loading) try { HabScene.Gone(); } catch (Exception e) { Warn("couldn't take the evening's scene out", e); }
        }

        static bool Same(ShipCurrentSalvageProgress here, ShiftNews news) => Mathf.Abs(here.CurrentSalvagedCreditValue - news.Salvaged) < 1 && Mathf.Abs(here.CurrentDestroyedCreditValue - news.Destroyed) < 1;

        // What was salvaged and destroyed of the ship, as the host has it. The game draws its bars again only as something is salvaged or
        // destroyed, so they are told too, in the game's own way: a reward is earned by the bar that passes its mark, not by the number.
        static bool sCanDraw;
        static void TakeProgress(ShiftNews news, bool ends)
        {
            if (!Progress(out var progress, out var entity) || Same(progress, news)) return;
            Log.LogInfo("Campaign: the ship's progress here was " + progress.CurrentSalvagedCreditValue.ToString("N0") + " salvaged and " + progress.CurrentDestroyedCreditValue.ToString("N0") + " destroyed, now as the host has it: " + news.Salvaged.ToString("N0") + " and " + news.Destroyed.ToString("N0") + (ends ? ", as the shift ends" : ""));
            bool salvaged = progress.CurrentSalvagedCreditValue != news.Salvaged, destroyed = progress.CurrentDestroyedCreditValue != news.Destroyed;
            progress.CurrentSalvagedCreditValue = news.Salvaged; progress.CurrentDestroyedCreditValue = news.Destroyed;
            World.DefaultGameObjectInjectionWorld.EntityManager.SetComponentData(entity, progress);
            if (!sCanDraw || progress.TotalCreditValue <= 0) return;
            foreach (var bars in Resources.FindObjectsOfTypeAll<SalvageIndicatorController>())
            {
                if (!bars.gameObject.scene.IsValid() || (bars.CurrentIndicatorMode != SalvageIndicatorController.IndicatorMode.ClaimedShip && bars.CurrentIndicatorMode != SalvageIndicatorController.IndicatorMode.ClaimedShipPreview)) continue;
                try
                {
                    // It flashes as with any salvage, but not at the end: the time stands still there, and so would the flash.
                    if (salvaged) Bars.Salvaged.Of(bars).SetFillAmount(news.Salvaged / progress.TotalCreditValue, !ends, TierIndicatorController.TierState.Reached);
                    if (destroyed) Bars.Destroyed.Of(bars).SetFillAmount(news.Destroyed / progress.TotalCreditValue, !ends, TierIndicatorController.TierState.Lost);
                    Bars.Shown.Set(bars, progress); Bars.Stale.Set(bars, true);
                }
                catch (Exception e) { Warn("couldn't draw the ship's progress on " + bars.name, e); }
            }
        }

        // Everyone has the host's clock, and only the host's clock ends the shift.
        static bool sHeldClock;
        static void SetClock(ShiftNews news)
        {
            Entity holder; GameSessionTimerData clock;
            if (!InCareer || !news.Clock || !AtWork || !Clock(out holder, out clock)) return;
            var flags = clock.Flags;
            clock.Flags = news.Flags; clock.HasBeenTriggered = true;
            var same = flags == clock.Flags && Mathf.Abs(clock.CurrentTime - news.Now) < 1.5f && Mathf.Abs(clock.MaxTime - news.Longest) < 1;
            sHeldClock = true;
            if (same) return;
            clock.StartTime = news.Start; clock.MaxTime = news.Longest; clock.CurrentTime = news.Now;
            World.DefaultGameObjectInjectionWorld.EntityManager.SetComponentData(holder, clock);
        }

        public static void EndOnceMore() { sMustEnd = sEnded != null; }   // for tests: the end of the host's shift, heard again

        static void Follow(State state)
        {
            TeamCount.Guest(sNews, state, sMustEnd);
            if (!sMustEnd || ((!Sharing.Current.CaughtUp || Sharing.Current.SalvageWaits) && Time.realtimeSinceStartup < sEndBy)) return;   // the last things that were salvaged count too
            if (RunsOn.DeathComing) return;   // asked again in the next frame
            sMustEnd = false;
            if (!AtWork) return;   // not started, or already done
            if (RunsOn.LastLife) { Log.LogInfo("Campaign: the host ended the shift, but this player has just lost their last life and their career, so they stay on that screen"); return; }
            if (InCareer) Coop.Tell("The host ended the shift.");
            Game.LeavePause(Log, "the shift ends");
            RunsOn.LeaveDeath("the shift ends");
            // What changed in the last seconds isn't put right by the news any more. Not while something still waits here: that is counted on the end screen too, and would come on top.
            if (sEnded != null && Sharing.Current.CaughtUp && !Sharing.Current.SalvageWaits) TakeProgress(sEnded, true);
            sPosting = true;
            try { Main.EventSystem.Post(LevelCompleteEvent.GetEvent()); }
            finally { sPosting = false; }
        }

        // The host is gone, and this player carries on in their own copy. From here on their own clock counts.
        static void Alone()
        {
            if (InCareer && AtWork && sNews != null) Keeping.Alone(() => Share_(sNews, p => p.Pay));
            FreeClock();
        }

        // The host's clock was set here. Now this player's own ends their shift again.
        static void FreeClock()
        {
            if (!sHeldClock) return;
            sHeldClock = false;
            Entity holder; GameSessionTimerData clock;
            if (!Clock(out holder, out clock)) return;
            clock.HasBeenTriggered = false;
            World.DefaultGameObjectInjectionWorld.EntityManager.SetComponentData(holder, clock);
        }

        // This player is in a shift that only the host can end.
        internal static bool HostEnds => Following && InCareer && AtWork && !Keeping.Own(Coop.Visit);   // Own: the host is back, but at home. No end of theirs would ever end this one

        static bool MayEnd()
        {
            if (sPosting || !HostEnds) return true;
            Coop.Tell("Only the host can end the shift. It ends for everyone.");
            return false;
        }

        // A prompt (such as ending the shift from the menu) may go straight to the end of the shift, without the triggers above.
        static bool MayConfirm(PromptPopup __instance)
        {
            var data = Its.PromptData.Of(__instance);
            if (data == null || data.ConfirmGameState != PromptGameState.GameComplete || MayEnd()) return true;
            Log.LogInfo("Campaign: kept this player's shift going; a prompt would have ended it before the host's");
            try { __instance.Decline(); } catch (Exception e) { Warn("couldn't close the prompt", e); }
            return false;
        }

        static bool MayChangeState(TriggerableGameStateChange __instance)
        {
            return Its.NewState.Of(__instance) != State.GameComplete || MayEnd();
        }

        // An information popup's Continue can go straight to the end of the shift too. The game only does so from NIS.
        static bool MayContinue(InfoPopup __instance)
        {
            if (GameSession.CurrentGameState != State.NIS) return true;
            if (Convert.ToInt32(Popup.ContinueState.Of(__instance)) != (int)State.GameComplete || MayEnd()) return true;
            Log.LogInfo("Campaign: kept this player's shift going; an information popup would have ended it before the host's");
            Main.EventSystem.Post(LoadLastGameStateEvent.GetEvent());   // back to work, which also closes the popup
            return false;
        }

        // Everything that ends a shift comes through here. If something still ends a guest's before the host's, the log tells what it was.
        static void BeforeState(State __0)
        {
            if (__0 != State.GameComplete || sPosting) return;
            try
            {
                if (!HostEnds) return;
                Log.LogWarning("Campaign: this player's shift is ending before the host's (the host's news: " + (sNews == null ? "none" : "shift " + sNews.Number + " " + sNews.State) + "). It was ended by:\n" + Environment.StackTrace);
            }
            catch (Exception e) { Warn("couldn't tell what ended the shift", e); }
        }

        static bool BeforeStart(HabScreenController __instance)
        {
            var go = MayStart(__instance);
            if (!go) { HabCrew.Refused(); return false; }
            var own = InCareer && !Following; Keeping.Begins(Coop.Visit, own); if (own) sStarted = -1;   // none of the host's numbers is its
            return true;
        }

        // Joining: whether Start goes through now, into the shift that the host is in or into one of their own. As the next one decides it.
        public static bool StartsNow { get { return !Following || !InCareer || (Coop.Level.Visit == Coop.Visit && sNews != null && sNews.State == ShiftState.Working); } }

        // Start was pressed. True: the shift starts now.
        public static bool MayStart(HabScreenController __instance)
        {
            if (!Following || !InCareer) { sWaiting = null; return HabCrew.BeforeStart(__instance); }
            if (Coop.Level != null && Coop.Level.Visit != Coop.Visit) { Coop.Tell(Coop.Flow.Stuck != "" ? Coop.Flow.Stuck : "The host has chosen another ship. You'll follow in a moment."); return false; }
            if (sNews == null || sNews.State != ShiftState.Working)
            {
                if (sWaiting == null && !HabCrew.Native) Coop.Tell("The host hasn't started the shift yet. Yours starts with theirs.", 10);
                sWaiting = __instance;
                HabCrew.Set(true);
                return false;
            }
            sWaiting = null; sStarted = sNews.Number;
            try { AccessTools.Property(typeof(ModuleService), "NextShipPreview").SetValue(ModuleService.Instance, null, null); }   // the team works on the host's ship
            catch (Exception e) { Warn("couldn't drop the chosen ship", e); }
            return true;
        }

        // ---- Pay, costs and XP

        // This shift as it counts for this player. Null when they work alone, unless they took the ship over from a host in the middle
        // of the shift: their game counted everything the team salvaged, and they only earned their share of that.
        static ShiftNews Final()
        {
            if (!Able || Sharing.Current == null || Coop.Visit == 0) return null;
            if (sLedger != null && !HostCounts) { var mine = Tell(); return mine.Players.Length > 1 || sTook != null ? mine : null; }
            if (Keeping.Own(Coop.Visit)) return null;   // the host's last numbers are of a shift that was paid before this one began
            if (HostCounts && GameSession.CurrentGameState == State.GameComplete)
            {
                // The host's end of this shift. If this player's shift ended first, the host's latest news of this shift is the nearest,
                // never the end of an earlier shift (that paid the first shift's numbers twice in the 0.17.2 play test).
                if (sEnded != null && (sNews == null || sNews.Number == sEndedNumber || Keeping.Number(Coop.Visit) == sEndedNumber || sStarted == sEndedNumber)) return sEnded;   // also when the host is in the next one already, or when this player was still loading as theirs ended
                if (sNews != null && sStale != sNews.Number) { sStale = sNews.Number; Log.LogInfo("Campaign: this player's shift ended before the host's; using the host's latest numbers of this shift"); }
            }
            return sNews;
        }

        static double Share_(ShiftNews news, Func<Share, double> of)
        {
            var mine = sLedger != null ? news.Of(0) : news.Mine(Coop.LastMe, Coop.LastName);
            var extra = sLedger == null && !HostCounts ? Math.Max(0, Counted() - sCounted) : 0;   // salvaged alone since the host left
            return (mine == null ? 0 : of(mine)) + extra;
        }

        public static ShiftNews Told() { return Final(); }   // for tests
        public static double CountedThen { get { return sCounted; } }   // for tests: what this game had counted when the host's latest news came
        public static string LastPay = "";     // for tests

        // The list shows everything the team salvaged, at full value. This is the total under it, which is paid out.
        static void AfterEntries(PostMissionScreen __instance, bool __2)
        {
            if (__2) return;   // the destroyed parts come first
            sPaidOut = true; sAlonePay = 0;
            try
            {
                var news = InCareer ? Final() : null;
                sCosts = news;
                var full = (double)Its.Earned.Of(__instance);
                var normal = news == null ? full + (InCareer && sLedger != null ? sLedger.RemainsPaid : 0) : Math.Ceiling(Share_(news, p => p.Pay));   // the game itself doesn't count bodies
                var pay = InCareer ? Keeping.Finish(normal, news != null && sLedger == null && HostCounts) : normal;   // less what this player already had for it
                if (news != null || pay != full) Its.Earned.Set(__instance, (ObscuredDouble)pay);
                if (news != null && sLedger == null && !HostCounts) sAlonePay = normal;
                if (news == null) return;
                LastPay = "Shift pay " + pay.ToString("N0") + " of the team's " + news.Total.ToString("N0") + " (this game counted " + full.ToString("N0") + "), " + news.Sharing + " working, " + news.Deaths + " deaths: " + string.Join("; ", news.Players.Select(p => p.Name + " salvaged " + p.Salvaged.ToString("N0") + ", destroyed " + p.Destroyed.ToString("N0") + ", paid " + p.Pay.ToString("N0")).ToArray());
                Log.LogInfo("Campaign: " + LastPay + ". " + Summary());
            }
            catch (Exception e) { Warn("couldn't split the pay", e); }
        }

        // XP counts the whole team's work, so that nobody ranks up slower for playing together.
        static void BeforeXP(ref float __0)
        {
            try { var news = InCareer ? Final() : null; if (news != null) { var was = __0; __0 = (float)Share_(news, p => p.Team); Log.LogInfo("Campaign: XP for " + __0.ToString("N0") + " credits of salvage instead of " + was.ToString("N0")); } else if (InCareer && Keeping.Normal >= 0) __0 = (float)Keeping.Normal; }
            catch (Exception e) { Warn("couldn't work out the XP", e); }
        }

        // Credits from the salvage goals are pay too. XP, LYNX tokens and repair kits belong to each player's own career.
        static void BeforeTiers(PostMissionScreen __instance)
        {
            sGoalsOf = null;
            try { if (InCareer) OnlyNewGoals(Its.Tiers.Of(__instance)); }
            catch (Exception e) { Warn("couldn't tell which salvage goals are new", e); }
            try
            {
                var news = InCareer ? Final() : null;
                var tiers = news == null ? null : Its.Tiers.Of(__instance);
                if (tiers == null || news.Sharing < 2) return;
                foreach (var tier in tiers.Keys.ToArray())   // new lists, as these belong to the ship
                    tiers[tier] = tiers[tier].Select(r => { if (r.Type == RewardTypeWeightsAsset.RewardType.Credits) r.Amount /= news.Sharing; return r; }).ToList();
            }
            catch (Exception e) { Warn("couldn't split the rewards", e); }
        }

        // Whoever loads a host's ship again passes all of its marks once more, also those that this career was paid for in an earlier shift.
        // The end screen reads the same list next, so a goal that is taken off here is neither paid nor counted nor shown.
        static string sGoalsOf;   // the host's ship whose goals are being paid. Null: this player's own, which needs none of this
        static void OnlyNewGoals(Dictionary<int, List<RewardTiersAsset.SelectedRewards.DataPair>> tiers)
        {
            var ship = ModuleService.Instance.CurrentShipPreview;
            if (ship == null || !sHosts.Contains(ship)) return;
            sGoalsOf = NameOf(ship);
            var had = Keeping.GoalsHad(sGoalsOf).Where(tiers.ContainsKey).ToArray();
            if (had.Length == 0) return;
            foreach (var goal in had) tiers.Remove(goal);
            Log.LogInfo("Campaign: this career has the rewards for " + had.Length + " salvage goals of " + sGoalsOf + " already: " + string.Join(", ", had.Select(g => g.ToString()).ToArray()) + ". New ones: " + tiers.Count);
            Coop.Tell("You already have the rewards for " + (had.Length == 1 ? "one" : had.Length.ToString()) + " of this ship's salvage goals, from an earlier shift.", 15);
        }

        static void AfterTiers(PostMissionScreen __instance)
        {
            try { if (sGoalsOf != null) Keeping.GoalsGiven(sGoalsOf, Its.Tiers.Of(__instance).Keys.ToArray()); }
            catch (Exception e) { Warn("couldn't tell which salvage goals were paid", e); }
        }

        // The game gives a ship a number by its seed, which it keeps in the host's save: so it's the same ship when they load it anew, also from
        // an older save. Seeds are drawn by lot, but those of the story's ships and the training's are the same in every career, and another
        // host's would be taken for this one. A type of ship can also have a seed set for all of its ships (FinalizeSeed). Such a ship is only
        // the same for as long as the host stays on it, and so is one whose type isn't loaded, as that can't be told then.
        static string NameOf(ShipPreview ship)
        {
            var story = Main.Instance.MainSettings.HabSettings.JobBoardSettings.IndustrialActionShips;
            var type = ship.ConstructionAsset;
            var drawn = !ship.bIsTutorialShip && type != null && !type.Data.NoRandomSeed && story != null && !story.Any(s => s != null && HashFNV1a64.Hash(unchecked((uint)s.Data.Seed)) == ship.ManifestID);
            return drawn ? "ship-" + ((ulong)ship.ManifestID).ToString("x16") : "visit-" + Coop.Visit.ToString("x8");
        }

        public static void ForgetCosts() { sCosts = null; }   // for tests: as if this player had worked alone
        static double Cost(List<double> costs, int index) { return costs[index] / (sCosts == null ? 1 : sCosts.Sharing); }

        static IEnumerable<CodeInstruction> SplitCosts(IEnumerable<CodeInstruction> code)
        {
            // Interest and rentals are split. What comes between the cloning fee and the interest is this player's own, by their own deaths.
            var item = AccessTools.Method(typeof(List<double>), "get_Item");
            var cloning = AccessTools.PropertyGetter(typeof(DifficultyModeAsset), "ClonesCostAsset"); var interest = AccessTools.PropertyGetter(typeof(DifficultyModeAsset), "DebtInterestAsset");
            // The clones charged are this player's deaths, less those another player caused and plus those this player caused (CloneBill).
            var deaths = AccessTools.PropertyGetter(typeof(GameSession), "NumDeaths");
            int costs = 0, own = 0, counted = 0; var clones = false;
            var result = new List<CodeInstruction>();
            foreach (var one in code)
            {
                if (one.Calls(deaths)) { one.operand = AccessTools.Method(typeof(CloneBill), "ChargedDeaths"); counted++; }
                else if (one.Calls(cloning)) clones = true;
                else if (one.Calls(interest)) clones = false;
                else if (one.Calls(item) && clones) own++;
                else if (one.Calls(item)) { one.opcode = OpCodes.Call; one.operand = AccessTools.Method(typeof(Campaign), "Cost"); costs++; }
                result.Add(one);
            }
            if (costs != 4 || own != 1 || counted != 1) throw new MissingMethodException("The game's shift costs have changed: " + costs + ", " + own + ", " + counted);
            return result;
        }

        // ---- The team in the shift breakdown (TeamScreen)

        public static bool Showing { get { return GameSession.CurrentGameState == State.GameComplete && Sharing.Current != null && !Game.Loading && Together(Final()); } }
        static bool Together(ShiftNews news) { return news != null && (sLedger == null || news.Players.Length > 1); }   // nobody needs to be told of a team of themselves

        // Settled once for each end of a shift: whether there was a team, which shift it was and who led it. Later the host may be
        // in the next shift already, or gone, and someone may still join while the numbers are read.
        static bool sSettled, sWasHost;
        static ShiftNews sLast;
        static int sRows;   // how many were in it by then; nobody who joins later gets a row. A ledger only grows, and at its end
        static Share Mine(ShiftNews news) { return sWasHost ? news.Of(0) : news.Mine(Coop.LastMe, Coop.LastName); }

        // That shift as the breakdown shows it, or null when there is nothing to show. In a career not before the game has worked out the pay.
        public static ShiftNews Team()
        {
            if (GameSession.CurrentGameState != State.GameComplete) { sSettled = sPaidOut = false; sLast = null; return null; }
            if (Game.Loading) return null;
            if (!sSettled)
            {
                if (Sharing.Current == null || (InCareer && !sPaidOut)) return null;
                sLast = Final(); sWasHost = sLedger != null; sSettled = true;
                if (!Together(sLast)) sLast = null;
                sRows = sLast == null ? 0 : sLast.Players.Length;
            }
            if (sLast == null) return null;
            if (sWasHost) { if (sLedger != null && sLedger.Number == sLast.Number) sLast = Tell(); }
            else
                foreach (var news in new[] { sNews, sTeam })   // sTeam is the newest of a shift that has ended
                    if (news != null && news.Visit == sLast.Visit && news.Number == sLast.Number) sLast = news;
            var shown = TeamCount.Shown(sLast, Mine);
            shown.Players = shown.Players.Take(sRows).ToArray();
            var mine = Mine(shown);
            var alone = mine == null || !InCareer ? 0 : sAlonePay - mine.Pay;   // salvaged and paid after the host left
            if (alone >= 1) { mine.Pay += alone; mine.Salvaged += alone; }
            return shown;
        }
        public static Share MyShare(ShiftNews news) { return Mine(news); }   // for tests
    }

    // Kept pay (Keeping) and looking after this player's own ship (Campaign.WatchSave) aren't in it: those go on when this breaks.
    sealed class PayFeature : Feature
    {
        readonly Coop mCoop;
        public PayFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Pay;
        public override When Runs => When.Always;       // also in the Hab, and on the end screen after the others have gone
        public override string WithoutPatches => "Salvage and the campaign won't be shared";
        public override void Patch(PatchSet patches) { Campaign.Patch(patches.Of(typeof(Campaign))); }

        public override void Receive(Inbox on)
        {
            on.Receive(Messages.Shift, (frame, news) => Campaign.Receive(news));
            on.Receive(Messages.Died, (frame, died) => Campaign.Receive(frame.From, died));
        }

        public override void Begin(int visit) { Campaign.Able = true; }
        public override void Update() { Campaign.Update(mCoop.ShipReady && mCoop.Visit != 0 && !Game.Loading); }
        public override void Joined(int player, bool another) { Campaign.Joined(player); }
        public override void Left(int player, bool onPurpose) { Campaign.Gone(player, onPurpose); }
        public override void End() { Campaign.LetGo(); }
    }
}
