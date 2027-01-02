// The in-game side: the F8 panel and what happens in every frame. The other players are in Players\Others.cs.
// Apart from "level me", it does nothing until Host or Join is chosen (or AutoConnect is set in the config file).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using BBI.Unity.Game;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Steamworks;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    public enum AutoConnect { Off, Host, Join }

    [BepInPlugin("local.shipcoop", Plugin.Name, Version)]   // the id stays, so settings carry over
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Name = ModName.Name;
        public const string Version = "0.56.0";

        const bool SkipIntroByDefault = false;   // stays false in anything shared; true in this PC's config file saves time while testing

        // Different for every build, even when the version number isn't.
        public static string Build { get { return typeof(Plugin).Assembly.ManifestModule.ModuleVersionId.ToString("N"); } }

        void Awake()
        {
            var folder = Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "BepInEx"), "ShipCoop");
            var testing = TestRun.Asked(folder);
            var left = testing ? null : Leftover.Command(Path.GetDirectoryName(folder));
            if (left != null) { Leftover.Close(left, Logger.LogWarning); return; }
            // A separate hidden object, so it survives scene changes.
            var holder = new GameObject("ShipCoop") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(holder);
            var coop = holder.AddComponent<Coop>();
            coop.Flow = new ShipFlow(coop);   // before anything asks which ship this is
            coop.Log = new Journal(Logger);
            coop.Suits = new Wardrobe(coop.Log);
            coop.Gear = new Gear(coop.Log);
            // A test of the game starts with everything as usual, whatever this player has changed, and writes nothing into their settings.
            // Before the first setting: one that is new to the file is written into it at once.
            if (testing) Config.SaveOnConfigSet = false;
            coop.Moves = ClipStore.Own(coop.Log.LogWarning);
            coop.Kit = new BodyKit(coop.Log, coop.Moves[Flinch.Poses], coop.Moves[StomachHit.Name]);
            coop.Own = new OwnBody(coop.Kit, coop.Moves, coop.Suits.Paint, coop.Log);
            coop.Dead = new Bodies(coop);
            coop.GoreLevel = Config.Bind("Game", "Gore", Gore.Full, "What you see of wounds: Full (flesh and blood), Reduced (dark, burnt ends) or Off (ends closed with cloth). Only the looks on your PC change: what is cut off is there for everyone. The F8 menu has it too.");
            coop.Wounds = new Wounds(coop, coop.GoreLevel); coop.Burns = new Burns(coop);
            coop.OwnBodyOn = Config.Bind("Game", "OwnBody", true, "Whether you see your own body, in your suit's colours, when you look down. Only the picture on your PC changes.");
            coop.Log.LogInfo("Version " + Version + ", build " + Build.Substring(0, 8));
            coop.PlayerName = Config.Bind("Player", "Name", "Cutter", "Name the other players see on a home network. Steam uses your Steam name.");
            var number = Config.Bind("Player", "Number", "", "A number drawn by lot, by which a host knows you again when you come back, also when somebody else has your name. Leave it as it is.");
            if (number.Value == "") number.Value = BitConverter.ToString(Login.Random(16)).Replace("-", "");
            coop.MyKey = PlayerNames.Key(number.Value);
            coop.Address = Config.Bind("Connection", "HostAddress", "", "Joining: the host PC's address, such as 192.168.1.20.");
            coop.Port = Config.Bind("Connection", "Port", 27123, "Must be the same on both PCs.");
            coop.Code = Config.Bind("Connection", "SessionCode", "", "Must be the same on both PCs. The host makes one if it's empty.");
            coop.Auto = Config.Bind("Connection", "AutoConnect", AutoConnect.Off, "Home network only: host or join as soon as the game starts.");
            LookSound.Volume = Config.Bind("Game", "LookJetVolume", 0.5f, new ConfigDescription("How loud your jets are when you look around, next to your ordinary thrusters. 0 turns the sound off.", new AcceptableValueRange<float>(0, 1))).Value;
            coop.ToolVolume = Config.Bind("Game", "OtherToolVolume", 1f, new ConfigDescription("How loud the other players' tools and jets are, from 0 to 1. 1 is as they are meant to be, which is quieter than your own and fades with distance. 0 turns them off. The F8 menu has it too.", new AcceptableValueRange<float>(0, 1)));
            ToolSounds.Volume = coop.ToolVolume.Value;
            coop.ToolVolume.SettingChanged += (s, e) => ToolSounds.Volume = coop.ToolVolume.Value;
            Pings.Key = Config.Bind("Game", "PingKey", KeyCode.B, "Points out a part or a place to the others. Mouse3 and Mouse4 are the side buttons of a mouse. The game already uses the middle button (Mouse2). None turns it off for you.").Value;
            SkipTalk.Log = coop.Log;
            SkipTalk.Key = Config.Bind("Game", "SkipDialogKey", KeyCode.N, "Stops what is being said, with its subtitle, for you only. The comms box shows this key while it works. The suit's own warnings can't be skipped. None turns it off.").Value;
            var story = Config.Bind("Game", "StoryInCrew", true, "In a crew the host's story plays for everybody, and your own waits for you. If something goes wrong with it, set this to false and start the game again: then everybody's own story plays, as before this part was there. It holds for your PC, and changes nothing in your career.").Value;
            coop.KeepRules(Config, testing);
            if (!testing) coop.KeepValues(folder);
            coop.Prepare = Config.Bind("Game", "PrepareCutterEffects", true, "Shows the cutter's effects as tiny specks a few seconds after the first ship has loaded, to avoid a freeze at the first cut. It turns itself off if the game crashes twice in a row while it does this.");
            coop.BadConnection = Config.Bind("Experiments", "BadConnection", "Off", "For testing: imitates a bad connection to the other players, from the next time you connect. Only one of you needs it. Off, Far, Wifi, Terrible, Drops, Stutter, or your own, such as: ping=150 wobble=40 loss=3 speed=64 gap=2/30 (extra ms there and back, up to this many ms more at random, % lost, KB per second, and nothing for 2 seconds every 30). The README lists the rest.");
            coop.Record = Config.Bind("Experiments", "RecordMovement", false, "For measuring: writes where the players and moving parts are to BepInEx\\ShipCoop\\recordings while you play together, for up to 20 minutes per ship. Both PCs need it on. The README says how to compare the two.");
            coop.SkipIntro = Config.Bind("Game", "SkipIntro", SkipIntroByDefault, "Go straight to the main menu instead of playing the intro videos.").Value;
            LevelMe.Log = coop.Log;
            LevelMe.Tell = text => coop.Tell(text);
            var levelSeconds = Config.Bind("Level me", "Seconds", 2f, new ConfigDescription("How long to hold both roll buttons (Q and E) while standing still before you are turned level with the spawn platform. 0 turns this off.", new AcceptableValueRange<float>(0, 30))).Value;
            coop.LevelMeOn = Config.Bind("Level me", "Enabled", true, "Whether holding both roll buttons turns you level with the spawn platform.");
            LevelMe.HoldSeconds = coop.LevelMeOn.Value ? levelSeconds : 0;
            coop.LevelMeOn.SettingChanged += (s, e) => LevelMe.HoldSeconds = coop.LevelMeOn.Value ? Mathf.Max(0.5f, levelSeconds) : 0;
            Talk.Coop = coop;
            Talk.On = Config.Bind("Chat", "Enabled", true, "Whether you can type to the others and see what they type.");
            try
            {
                var copy = Backups.Make(Path.Combine(Application.persistentDataPath, "Saves"), Path.Combine(Application.persistentDataPath, Backups.Folder), DateTime.Now);
                coop.Log.LogInfo(copy == null ? "No new saves to copy" : "Copied the saves to \"" + Backups.Folder + "\\" + Path.GetFileName(copy) + "\", beside the game's own folder for them");
            }
            catch (Exception e) { coop.Log.LogWarning("The saves could not be copied: " + e.Message); }
            Coop.Instance = coop;
            coop.MakeFeatures();   // before the first patch, and before the receivers: theirs are among them
            coop.Receivers();
            mHarmony = new Harmony("local.shipcoop");
            TestRun test;
            try { test = TestRun.Find(folder, coop.Log); test?.Protect(mHarmony); }
            catch (Exception e) { coop.Log.LogError("No test, as it can't be loaded or the saves can't be protected: " + e); File.Delete(Path.Combine(folder, TestRun.PlanFile)); Application.Quit(); return; }
            if (!Hook(ShipFlow.Patch, "Ships can't be shared, as the mod can't see one being loaded")) coop.Tell("This version of the co-op mod doesn't fit the game: ships can't be shared.", 20);
            Hook(PatchMenu, "No version on the main menu", true);
            Hook(FeatureId.Sharing);
            Campaign.Coop = coop;
            Hook(FeatureId.Pay);
            Hook(Choosing.Patch, "A guest who claims a ship loses the host's", true);
            Hook(FeatureId.ReadyUp);
            Hook(FeatureId.ShipBoard);
            Hook(FeatureId.CrewScreens);
            Hook(FeatureId.CoopMenu);
            Hook(FeatureId.SiteLead);
            Keeping.Folder = test?.Saves ?? Application.persistentDataPath;   // beside the game's Saves folder, or in the test's own
            Hook(Keeping.Patch, "Pay from unfinished shifts won't be kept", true);
            Hook(Barge.Patch, "The barge will keep asking about what the host counts, which can slow a joining player down", true);
            Hook(FeatureId.Chat);
            Hook(FeatureId.TeamScreen);
            Hook(FeatureId.SkipDialog);
            Hook(FeatureId.SkipHint);
            if (story) { Hook(FeatureId.Story); Hook(FeatureId.StoryAsk); }
            else { coop.Features.Without(FeatureId.Story); coop.Features.Without(FeatureId.StoryAsk); coop.Log.LogInfo("The story in a crew is turned off, by StoryInCrew in the settings"); }
            Hook(FeatureId.Harm);
            Hook(FeatureId.LimbShop);
            Hook(FeatureId.Cries);
            Hook(CloneBill.PatchFees, "The clone of a killed player that wasn't charged before the next shift is forgotten", true);
            Hook(Fires.Patch, "Fires and electricity will spread on their own here");
            Hook(Cold.Patch, "Cold and radiation will go their own way here");
            Hook(Switches.Patch, "Doors and switches won't be shared");
            Hook(FeatureId.Alerts);
            Hook(PatchReports, "The game's error reports stay on", true);
            Hook(FeatureId.Grappling);
            Hook(FeatureId.Grasping);
            Hook(FeatureId.RedAim);
            if (Hook(Timing.Patch, "Slow frames won't be explained", true)) holder.AddComponent<FrameEnd>();
            Hook(OwnCutter.Patch, "The others won't see your splitsaw's beams");
            Hook(FeatureId.LevelMe);
            Hook(View.Patch, "Jumps of the view won't be explained", true);
            Hook(Hud.Patch, "Our names stay on the display while a suit starts anew", true);
            Hook(PausePages.Patch, "The pause key may do nothing after a shift that ended on one of the pause menu's pages", true);
            RunsOn.Fits = Hook(RunsOn.Patch, "Leaving the game's window still pauses the game for this player");
            Hook(Bodies.Patch, "Nobody who dies leaves a body behind", true);
            Hook(KeepBodies.Patch, "The dead aren't kept with your ship's save", true);
            coop.Log.LogInfo("Patched " + PatchSet.Patched + " of " + PatchSet.Asked + " places in the game's code");

            Warmup.On = coop.Prepare.Value && (test == null || test.Prepares);   // tests leave it off unless asked
            try
            {
                if (Warmup.TooRisky(folder, coop.Log) && Warmup.On)
                {
                    Warmup.On = coop.Prepare.Value = false;
                    coop.Log.LogWarning("The game closed twice in a row while the cutter's effects were being prepared, so PrepareCutterEffects is now off");
                    coop.Tell("The game closed twice while the mod was preparing the cutter, so that is now off.", 15);
                }
            }
            catch (Exception e) { Warmup.On = false; coop.Log.LogWarning("The cutter's effects won't be prepared: " + e.Message); }
            Checklist.Testing = test != null;
            coop.List = new Checklist(coop, folder);
            test?.Begin(coop, Logger);
        }

        Harmony mHarmony;

        // A feature's patches. When they don't fit, it is off until the game or the mod is another one.
        bool Hook(FeatureId id)
        {
            var feature = Coop.Instance.Features[id];
            var fits = Hook(feature.Patch, feature.GetType(), feature.WithoutPatches, feature.GoesUnpatched);
            if (!fits && !feature.GoesUnpatched) Coop.Instance.Features.Without(id);
            return fits;
        }

        // The patches of anything else.
        bool Hook(Action<PatchSet> patch, string without, bool small = false) { return Hook(patch, patch.Method.DeclaringType, without, small); }

        // All of them, or none and a line in the log that says what the player goes without.
        // ours: the class that has the patches. small: a warning will do.
        bool Hook(Action<PatchSet> patch, Type ours, string without, bool small)
        {
            var log = Coop.Instance.Log;
            try
            {
                var patches = new PatchSet(mHarmony, log, ours);
                patch(patches);
                patches.Apply();
                return true;
            }
            catch (Exception e)
            {
                if (small) log.LogWarning(without + ": " + e.Message); else log.LogError(without + ": " + e);
                return false;
            }
        }

        // The game sends a report with a screenshot for every error in its log. That stops the game for nearly half a second,
        // and the server turns every one of them down.
        static void PatchReports(PatchSet patches) { patches.Add(AccessTools.TypeByName("Backtrace.Unity.BacktraceClient"), "HandleUnityMessage", before: "NoCrashReport"); }
        static bool NoCrashReport() { return false; }

        // Adds the mod's version beside the game's own on the main menu. The build tells two files with the same version apart.
        static void PatchMenu(PatchSet patches) { patches.Add(typeof(FrontEndProfileUIController), "Awake", after: "AfterMenu"); }
        static void AfterMenu(FrontEndProfileUIController __instance)
        {
            try
            {
                var label = new Private<FrontEndProfileUIController, TMPro.TextMeshProUGUI>("m_VersionText").Of(__instance);
                if (label == null || label.text.Contains(Name)) return;
                label.enableWordWrapping = false;
                label.overflowMode = TMPro.TextOverflowModes.Overflow;
                label.alignment = TMPro.TextAlignmentOptions.MidlineRight;   // the game's place for it is too short, and ends near the edge of the screen: so it grows to the left
                label.text = Name + " " + Version + " (" + Build.Substring(0, 8) + ")  |  " + label.text;
                MenuLabel = label;
            }
            catch (Exception e) { Coop.Instance.Log.LogWarning("No version on the main menu: " + e.Message); }
        }

        public static TMPro.TextMeshProUGUI MenuLabel;   // for tests
    }

    // The log, with the time of day.
    public sealed class Journal
    {
        readonly ManualLogSource mLog;
        public Journal(ManualLogSource log) { mLog = log; }
        static string Stamp(object text) { return DateTime.Now.ToString("HH:mm:ss") + " " + text; }
        public void LogInfo(object text) { mLog.LogInfo(Stamp(text)); }
        public void LogWarning(object text) { mLog.LogWarning(Stamp(text)); }
        public void LogError(object text) { mLog.LogError(Stamp(text)); }
    }

    // Runs nested steps once per frame and reports errors, which Unity's own coroutines would hide.
    public sealed class Steps
    {
        readonly Stack<IEnumerator> mStack = new Stack<IEnumerator>();

        public Steps(IEnumerator first) { mStack.Push(first); }

        public bool Run()   // true while there is more to do
        {
            while (mStack.Count > 0)
            {
                var top = mStack.Peek();
                if (!top.MoveNext()) { mStack.Pop(); continue; }
                var inner = top.Current as IEnumerator;
                if (inner == null) return true;
                mStack.Push(inner);
            }
            return false;
        }

        public static IEnumerator Seconds(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }
    }

    public static class Game
    {
        public static bool Loading
        {
            get
            {
                var loader = SceneLoader.Instance;
                return loader == null || loader.SceneLoadIsInProgress || loader.IsExecutingTearDownAndLoad;
            }
        }

        // After the mod loads a ship without the "press a key" screen. With that switched off, the game moves a Free Play
        // bay on to playing by itself, but leaves a career load (the Hab) waiting for that key, with nothing on screen to
        // press it on: the black screen guests saw in 0.17.0. So this presses it, and takes away a loading screen left up
        // from an earlier load.
        public static IEnumerator Uncover(Journal log)
        {
            var loader = SceneLoader.Instance;
            if (loader == null) yield break;
            yield return null; yield return null;
            var before = GameSession.CurrentGameState;
            var pressed = PressAnyKey();
            yield return Steps.Seconds(0.5f);
            var covered = loader.LoadScreenVisible;
            if (covered) { loader.HideLoadScreen(); FadeScreen.ClearFade(); }
            log.LogInfo("Loaded the host's ship: state " + before + (pressed ? ", pressed on for the player" : "") + ", now " + GameSession.CurrentGameState + (covered ? ", loading screen still up, taken away" : ""));
            Pressed += pressed ? 1 : 0; Covered += covered ? 1 : 0;
        }
        public static int Pressed, Covered;   // for tests

        // Before this player is moved on by someone else's doing: their shift ends, it starts, or a ship is loaded. The game's pause, which also
        // comes from leaving the window, ends with "back to the state before", and the game knows only the last one. Moved on during a pause, they
        // would come back to the pause, or to the end of a loading screen. So it is left first, the way the player does it, and that leads back
        // into the shop too. Only in the pause itself: the menu still counts as open when the game has moved on from it, and closing it then
        // would undo that. An error here must not keep the shift from ending.
        public static void LeavePause(Journal log, string because)
        {
            try
            {
                var menu = PauseMenuController.Instance;
                if (menu == null || !menu.IsShowing || GameSession.CurrentGameState != GameSession.GameState.Paused) return;
                var page = PausePages.CloseMenu(menu);
                PausesLeft++;
                log.LogInfo("Closed the pause menu, " + (page ? "with one of its pages open, " : "") + "as " + because + ": now " + GameSession.CurrentGameState);
            }
            catch (Exception e) { log.LogWarning("Couldn't close the pause menu, as " + because + ": " + e); }
        }
        public static int PausesLeft, PromptsHidden;   // for tests

        // Before a shift starts from the Hab, on every PC: the pause menu, and a question that the game still asks, such as whether to claim a
        // ship. The game takes one away by itself only while its window is in front, so else it would stay over the bay. Hidden, not declined:
        // declining moves the camera for some of them, and a shift that starts during that may leave the keys blocked. True: there was one.
        public static bool ClearHab(Journal log)
        {
            var any = false;
            try
            {
                foreach (var prompt in Resources.FindObjectsOfTypeAll<PromptPopup>())
                {
                    if (!prompt.IsSpawned || !prompt.gameObject.scene.IsValid()) continue;
                    any = true; PromptsHidden++;
                    log.LogInfo("Closed a question of the game's, as the shift starts");
                    prompt.Hide();
                }
            }
            catch (Exception e) { log.LogWarning("Couldn't close a question of the game's, as the shift starts: " + e); }
            LeavePause(log, "the shift starts");
            return any;
        }

        // What the game's loading screen does when the player presses a key after a load (SplashScreenController.Update).
        public static bool PressAnyKey()
        {
            if (GameSession.CurrentGameState != GameSession.GameState.LoadingComplete || SceneLoader.Instance == null) return false;
            var type = SceneLoader.Instance.LastLoadedSceneType;
            var to = type == SceneLoader.SceneType.FrontEnd || type == SceneLoader.SceneType.Splash ? GameSession.GameState.None : type == SceneLoader.SceneType.Hab ? GameSession.GameState.Hab : GameSession.GameState.Gameplay;
            Main.EventSystem.Post(GameStateChangedEvent.GetEvent(to));
            foreach (var splash in Resources.FindObjectsOfTypeAll<SplashScreenController>().Where(s => s.gameObject.scene.IsValid()))
            {
                var done = new Private<SplashScreenController, DoozyEventSender>("m_GoToSplashFinished").Of(splash);
                if (done != null) done.SendEvent();
            }
            return true;
        }

        public static SceneLoader.SceneType Scene
        {
            get { return SceneLoader.Instance == null ? SceneLoader.SceneType.None : SceneLoader.Instance.LastLoadedSceneType; }
        }

        public static bool AtMainMenu { get { return !Loading && Scene == SceneLoader.SceneType.FrontEnd; } }
        public static bool NoCareerYet { get { return AtMainMenu && PlayerProfileService.Instance != null && !PlayerProfileService.Instance.ValidProfileLoaded(); } }   // then the game shows the page with the careers, also after a ship: whoever accepts an invite there gets into one without a career
        public static bool Starting { get { return Scene == SceneLoader.SceneType.None || Scene == SceneLoader.SceneType.Splash; } }   // on its way to the main menu for the first time, in the intro too

        public static ShipSpawnSystem.EState ShipState()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            var system = world == null ? null : world.GetExistingSystem<ShipSpawnSystem>();
            return system == null ? ShipSpawnSystem.EState.Invalid : system.GetState();
        }

        // The menu builds its Free Play buttons from a list of levels. Ask it to, then read them.
        public static IEnumerator FindLevels(List<LevelAsset.LevelData> found)
        {
            var field = new Private<LevelSelectButton, LevelAsset.LevelData>("mLevelToLoad");
            foreach (var menu in Resources.FindObjectsOfTypeAll<LevelSelectController>().Where(c => c.gameObject.scene.IsValid()).ToArray()) menu.SetupButtons();
            var end = Time.realtimeSinceStartup + 20;
            var steadySince = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < end && (found.Count == 0 || Time.realtimeSinceStartup - steadySince < 2))
            {
                yield return Steps.Seconds(0.25f);
                foreach (var button in Resources.FindObjectsOfTypeAll<LevelSelectButton>().Where(b => b.gameObject.scene.IsValid()))
                {
                    var level = field.Of(button);
                    if (level.SessionType != GameSession.SessionType.FreeMode || level.StartingShipRef == null) continue;
                    if (found.Any(l => l.StartingShipRef.AssetGUID == level.StartingShipRef.AssetGUID)) continue;
                    found.Add(level);
                    steadySince = Time.realtimeSinceStartup;
                }
            }
            var sorted = found.OrderBy(l => l.SortOrder).ThenBy(l => l.StartingShipRef.AssetGUID, StringComparer.Ordinal).ToList();
            found.Clear();
            found.AddRange(sorted);
        }

        public static Part[] ShipParts()
        {
            return Resources.FindObjectsOfTypeAll<EntityBlueprintComponent>()
                .Where(b => b.gameObject.scene.IsValid() && b.GetComponent<StructurePart>() != null && b.LastKnownShipMemberID.IsValid())
                .Select(b =>
                {
                    var p = b.transform.position;
                    return new Part { Id = b.LastKnownShipMemberID.Value.Value, X = p.x, Y = p.y, Z = p.z };
                }).OrderBy(p => p.Id).ToArray();
        }

        // A generated but not yet spawned ship, in the format the game's own saves use.
        public static byte[] WriteLayout(ShipPreview ship)
        {
            using (var memory = new MemoryStream())
            using (var writer = new LynxBinaryWriter(memory))
            {
                writer.Write(0L);   // where the ship ends, filled in below
                writer.Write((int)AccessTools.Field(typeof(ShipPreview), "kSerializationVersion").GetRawConstantValue());
                if (!ship.WriteGeneratedData(writer)) throw new InvalidOperationException("The game couldn't write the ship layout");
                writer.Flush();
                memory.Position = 0;
                writer.Write(memory.Length);
                writer.Flush();
                return memory.ToArray();
            }
        }

        public static string[] HomeAddresses()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
                .Where(a => a.AddressFamily == AddressFamily.InterNetwork && Session.IsPrivate(a) && !a.ToString().StartsWith("169.254."))
                .Select(a => a.ToString()).Distinct().ToArray();
        }
    }

    public sealed partial class Coop : MonoBehaviour
    {
        public static Coop Instance;

        public Wardrobe Suits;
        public Gear Gear;
        public bool SkipIntro;
        public Journal Log;
        public ConfigEntry<string> PlayerName, Address, Code, BadConnection;
        public ConfigEntry<bool> Record;
        public ConfigEntry<int> Port;
        public ConfigEntry<AutoConnect> Auto;
        public ConfigEntry<bool> LevelMeOn, Prepare;
        public Checklist List;
        public bool HasSameShip { get { return mOthers.Values.Any(o => o.Result != null && o.Result.Match); } }
        public ConfigEntry<float> ToolVolume;

        public Session Session;
        public ShipFlow Flow;            // which ship this PC is in. Set by Plugin.Awake, right after this object is made

        // What the rest reads of it. Written only in ShipFlow, but for two tests.
        public LevelInfo Level { get { return Flow.Level; } set { Flow.Level = value; } }   // the shared ship: what the host loaded
        public int Visit { get { return Flow.Visit; } }              // which shared ship this PC has loaded, or 0
        public bool ShipReady { get { return Flow.Ready; } }
        public ShipResult Result { get { return Flow.Here == null ? null : Flow.Here.Result; } }     // joining: how our ship compares with the host's
        public int Checks { get { return Flow.Checks; } }
        public bool OwnShip { get { return Flow.Here != null && Flow.Here.Own; } }
        public int KeptEarly { get { return Flow.KeptEarly; } }
        public bool StayOut { get { return Flow.StayOut; } set { Flow.StayOut = value; } }
        public bool Fetching { get { return Flow.Fetching; } }
        public bool Covered { get { return Flow.Cover.On; } }

        public string Note = "";

        public Sharing Share;            // the ship's changes, once it is loaded
        public int LastMe;               // our number in the latest session
        public string MyName = "You";
        public string LastName = "You";  // our name in the latest session of a host, by which their numbers know us (LastMe)
        public byte[] MyKey;             // what hosts know this PC by
        readonly PlayerNames mNames = new PlayerNames();   // hosting: they stay the players' own from one session to the next
        public bool PanelOpen;
        string mPortText, mHostAddresses = "";
        GUIStyle mLabel;

        void Start()
        {
            mPortText = Port.Value.ToString();
            StartBoxes();
            if (Auto.Value != AutoConnect.Off) Connect(Auto.Value == AutoConnect.Host, null);
        }

        // ---- Messages on the screen: App\Boxes.cs shows them

        sealed class Message { public string Text; public float Left; public bool Red; }
        readonly List<Message> mMessages = new List<Message>();
        Link mLastState = Link.Off;

        // red: somebody died.
        public void Tell(string text, float seconds = 7, bool red = false)
        {
            mMessages.RemoveAll(m => m.Text == text);
            mMessages.Add(new Message { Text = text, Left = seconds, Red = red });
            if (mMessages.Count > 4) mMessages.RemoveAt(0);
            Log.LogInfo("Message: " + text);
        }

        public bool Telling(string text) { return mMessages.Any(m => m.Text == text); }   // for tests
        public bool TellingOf(string part) { return mMessages.Any(m => m.Text.Contains(part)); }   // the same, for one that also names a file

        // Takes back what isn't true any more.
        internal void Untell(string begins) { mMessages.RemoveAll(m => m.Text.StartsWith(begins)); }

        void AgeMessages()
        {
            if (Game.Loading) return;   // wait for loading screens, so nothing is missed
            if (!Hud.Off) foreach (var message in mMessages) message.Left -= Time.unscaledDeltaTime;
            mMessages.RemoveAll(m => m.Left <= 0);
        }

        Session mGoing;   // the one this player has left, until its goodbye is through and its connections are closed

        void SessionGone()
        {
            if (mGoing.Status != "Off") Log.LogWarning("The connections didn't close as they should: " + mGoing.Status);
            mGoing = null;
            if (mSteam != null) mSteam.CloseDoor();
        }

        void WatchLink()
        {
            if (mGoing != null && mGoing.WaitGone(0)) SessionGone();
            if (Session != null && !Session.IsHost && Session.State == Link.Failed)
            {
                if (Flow.Loading) return;   // the ship first
                var ended = Session.Ended;
                var why = ended ? Session.Status : "Couldn't connect. " + Session.Status;
                if (mLastState != Link.Failed)
                {
                    mLastState = Link.Failed;
                    Log.LogInfo("Not connected any more: " + why);
                    Note = "";   // it was about the ship they had
                    if (!Game.AtMainMenu || !SaidInMenu(Session.Status, Session.Joined)) Tell(why + (ended && Visit != 0 ? (why.EndsWith(".") ? "" : ".") + AloneNow : ""), ended ? 25 : 15);
                }
                // It won't try again, so let go of it: the menu then offers Join and Host. But not in a shift of the host's career,
                // which is paid as when the host leaves; pressing Disconnect there pays differently (see Campaign.Final).
                // Level doesn't tell: it is gone once the host has left the bay, and this player may still be at work in it.
                if (Session.Joined && Visit != 0 && Campaign.InCareer && !Game.AtMainMenu) return;
                Disconnect();
                Note = why;
            }
            var state = Session == null ? Link.Off : Session.State;
            if (state == mLastState) return;
            mLastState = state;
            if (state == Link.Failed) Tell("Couldn't connect. " + Session.Status, 15);
        }

        const string AloneNow = " You can carry on in your own copy of the ship.";
        static string HostHint => CoopScreens.Works ? CoopWords.HostHint(Game.NoCareerYet) : "To let friends join you, press F8 and then Host.";

        void TellLeft(int from, string name, string why)
        {
            if (why == "reconnected" || why == "lost with the host" || why.StartsWith("ended: ")) return;   // ended: WatchLink says why
            var left = why == "left";
            if (from != 0) { Tell(left ? name + " left" : "Lost the connection to " + name); return; }
            var alone = Visit != 0 ? AloneNow : "";
            Tell((left ? "The host, " + name + ", left." : "Lost the connection to the host, " + name + ". Trying again.") + alone, 15);
            if (left) Tell("You aren't hosting. " + HostHint, 15);
        }

        // ---- Connecting

        SteamLobby mSteam;
        bool mSteamBusy, mShowNetwork, mCheckedCommandLine;
        List<Friend> mFriends = new List<Friend>();
        float mNextFriends;

        void UpdateSteam()
        {
            if (mSteam == null)
            {
                // Wait for the menu: asking earlier could start a second copy of the game's Steam manager.
                if (!Game.AtMainMenu || !SteamManager.Initialized) return;
                mSteam = new SteamLobby(Log);
                mSteam.JoinRequested += JoinSteam;
                mSteam.Knocked += who => Tell(who + " tried to join you, but you aren't hosting. " + HostHint, 20);
            }
            if (!mCheckedCommandLine)
            {
                mCheckedCommandLine = true;
                ulong lobby;
                if (Session == null && SteamLobby.LobbyFromCommandLine(Environment.GetCommandLineArgs(), out lobby)) JoinSteam(new CSteamID(lobby));
            }
            if ((PanelOpen || CoopScreens.Open) && Time.realtimeSinceStartup > mNextFriends)
            {
                mNextFriends = Time.realtimeSinceStartup + 2;
                mFriends = SteamLobby.FriendsPlaying();
            }
        }

        public void HostSteam()
        {
            if (!MayHost()) return;
            Disconnect(); CoopScreens.Anew();
            mSteamBusy = mSteamHosts = true;
            mInvited.Clear();
            Note = "Creating a Steam session...";
            mSteam.Host((door, code) =>
            {
                Begin(new Settings { Host = true, Door = door, Code = code, Name = SteamLobby.MyName });
                Note = Level == null ? "Invite up to 3 friends, then continue your career or start a Free Play ship." : "Invite up to 3 friends. They'll load the ship you're in.";
                Log.LogInfo("Hosting on Steam");
            }, SteamFailed);
        }

        public void JoinSteam(CSteamID lobby)
        {
            Disconnect(); CoopScreens.Anew();
            mSteamBusy = true; mSteamHosts = false;
            mWanted = lobby; mWantedName = mFriends.Where(f => f.Lobby == lobby).Select(f => f.Name).FirstOrDefault() ?? "";
            Note = Joining;
            if (!PanelOpen && !CoopScreens.Open) Tell(Joining, 30);   // after an invitation from Steam: until it says what came of it
            mSteam.Join(lobby, (door, code) =>
            {
                Untell(Joining);
                Begin(new Settings { Door = door, Code = code, Name = SteamLobby.MyName });
                Note = "";
                Log.LogInfo("Joining on Steam");
            }, SteamFailed);
        }

        public string LobbyId { get { return mSteam == null ? "" : mSteam.LobbyId; } }   // for tests

        const string Joining = "Joining through Steam...";

        void Begin(Settings settings)
        {
            mSteamBusy = false;
            Flow.Begin(settings.Host);
            settings.ModVersion = Plugin.Version;
            settings.ModBuild = Plugin.Build;
            settings.GameId = typeof(Main).Assembly.ManifestModule.ModuleVersionId.ToString("N");
            settings.After = mGoing;
            Application.runInBackground = true;   // keep going when the window isn't in front
            try { settings.Rough = Rough.Parse(BadConnection.Value); }
            catch (FormatException e) { Tell("BadConnection in the settings can't be used: " + e.Message, 15); }
            mBad = settings.Rough == null ? "" : settings.Rough.Text;
            if (mBad != "") Tell("Imitating a bad connection: " + mBad, 10);
            MyName = string.IsNullOrEmpty(settings.Name) ? "Host" : settings.Name;
            settings.Key = MyKey; settings.Names = mNames;
            Session = new Session(settings) { Moment = () => Moment };
            MyName = Session.MyName;   // the session tidied it up. Joining, the host may still change it (Joined)
            Suits.Load();
            if (settings.Host) { Dials.List.Mine(); mTeller = new DialTeller(Dials.Number); }   // until now they may have been those of the host this ship came from
            if (!settings.Host || Game.Loading || Game.Scene == SceneLoader.SceneType.FrontEnd) return;
            if (Level != null) Tell("Sharing the ship you're in. The others will see what you've already cut and moved.", 10);
            else if (!Training.Here) Tell("The ship you're in won't be shared. Continue your career or start a Free Play ship: the others follow.", 15);
        }

        bool MayHost()
        {
            if (!Training.Here) return true;
            Note = Training.Refused; Tell(Note, 15);
            return false;
        }

        internal void EndHosting()
        {
            Session.End(Training.ForGuests);
            Disconnect();
            Note = Training.Ended; Tell(Note, 20);
        }

        public void Connect(bool host, string listenOn)
        {
            if (host && !MayHost()) return;
            Disconnect(); CoopScreens.Anew();
            if (host && Login.CleanCode(Code.Value).Length < 6) Code.Value = Login.NewCode();
            if (!host && (Address.Value.Trim() == "" || Login.CleanCode(Code.Value) == "")) { Note = "Enter the host's address and session code first."; return; }
            if (host) mHostAddresses = string.Join(" or ", Game.HomeAddresses());
            Begin(new Settings { Host = host, Address = host ? listenOn ?? "0.0.0.0" : Address.Value.Trim(), Port = Port.Value, Code = Code.Value, Name = PlayerName.Value });
            Note = !host ? "" : Level == null ? "Now continue your career or start a Free Play ship. The other PCs will load the same one." : "The other PCs will load the ship you're in.";
            Log.LogInfo(host ? "Hosting on port " + Port.Value : "Joining");
        }

        public void Disconnect()
        {
            mSteamBusy = false; Untell(Joining);
            Note = "";
            Keeping.Write();
            if (Session != null) { LogStatus(); Log.LogInfo("This player disconnected"); Session.Leave(); mGoing = Session; }
            if (mSteam != null) { mSteam.Leave(); if (mGoing == null) mSteam.CloseDoor(); }   // no session came of it, so nothing waits for its goodbye
            if (Session == null) return;
            Session = null; mTeller = null;
            Dials.List.Free();
            mOthers.Clear();
            mOthersOff.Clear();
            Flow.Disconnected();
        }

        // ---- Sharing the ship

        // Someone else is holding what this player has just grabbed, so both pull at it.
        internal void PullsToo() { if (List != null) List.Tick(Test.Taken); }

        // ---- Pings, and grappling each other

        public Pings Marks;              // null outside a shared ship
        public Catching Catch;           // null while nobody else is here
        Warmup mWarmup;

        // The crew's rules, and later everything else that can be tuned (Core\Dials.cs). The host's count for everyone.
        public int RuleChanges;   // for the test list: sent, or heard of
        readonly Dictionary<Dial, ConfigEntryBase> mKept = new Dictionary<Dial, ConfigEntryBase>();   // where they stand in the settings file
        DialTeller mTeller;       // null while not hosting
        string mValues = "";      // what the log says about them, and in which ship
        int mValuesIn;

        internal void KeepRules(ConfigFile file, bool asUsual)
        {
            foreach (var dial in Dials.List.Crew)
            {
                var about = "Host only. " + dial.About + " The F8 menu has it too.";
                var kept = dial.OnOff ? (ConfigEntryBase)file.Bind(dial.Section, dial.Setting, dial.Usual == 1, about)
                    : file.Bind(dial.Section, dial.Setting, dial.Usual, new ConfigDescription(about, new AcceptableValueRange<float>(dial.Least, dial.Most)));
                mKept.Add(dial, kept);
                if (!asUsual) Dials.List.Turn(dial, kept.BoxedValue is bool on ? (on ? 1 : 0) : (float)kept.BoxedValue);
            }
        }

        // All other values stay in a file of their own. Null in a test, which starts with everything as usual and may not write there.
        public SavedValues Values { get; private set; }
        string mValuesSaid;                                     // for the main menu: the game takes longer to get there than a message stays
        readonly LivesWarning mLives = new LivesWarning();

        internal void KeepValues(string folder)
        {
            Values = new SavedValues(Dials.List, folder, Plugin.Version + " (" + Plugin.Build.Substring(0, 8) + ")");
            mValuesSaid = Values.Read(DateTime.Now);
        }

        // For the menu: something with the files of values. What it says is for the player.
        internal string WithValues(Func<SavedValues, string> what)
        {
            if (Values == null) return "Values aren't saved in a test.";
            try { return what(Values); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Log.LogWarning("Values: " + e); return "That didn't work: " + e.Message; }
        }

        internal string ResetValues() { if (Values != null) return WithValues(v => v.ResetAll(DateTime.Now)); Dials.List.Reset(); return "Everything is as usual."; }

        // "3 values are changed, since 3 January." or what the host has changed.
        internal string ValuesChanged(int many) => Dials.List.Following ? "The host has changed " + many + (many == 1 ? " value." : " values.") : Values == null ? many + " changed." : Values.Changed(many, DateTime.Now);

        // This player's career ends with its last clone.
        internal static bool LimitedLives
        {
            get
            {
                if (!Campaign.InCareer && !Campaign.InHab) return false;
                var service = PlayerProfileService.Instance; var profile = service == null ? null : service.Profile;
                return profile != null && profile.DifficultyMode != null && profile.DifficultyMode.LimitedLives;
            }
        }

        // By this player, in the menu. The others hear of it in the next frame. Null, or a sentence that says why not.
        public string Turn(Dial dial, float value) { var refused = Dials.List.Turn(dial, value); if (refused == null) Keep(dial); return refused; }
        public string Reset(Dial[] dials) { var refused = Dials.List.Reset(dials); if (refused == null) foreach (var dial in dials) Keep(dial); return refused; }
        void Keep(Dial dial) { if (mKept.TryGetValue(dial, out var kept)) kept.BoxedValue = dial.OnOff ? (object)(dial.Own == 1) : dial.Own; }

        // Hosting: what was turned goes to everyone. And the log says what isn't as usual, for each ship and whenever that changes.
        void TellValues()
        {
            if (Session != null && Session.IsHost && mTeller != null && mTeller.Due(Dials.Number, Session.Now))
            {
                Session.Send(Msg.Rules, Dials.List.Set().ToBytes(Dials.List));
                RuleChanges++;
            }
            if (mValuesSaid != null && Game.AtMainMenu) { Tell(mValuesSaid, 20); mValuesSaid = null; }
            var danger = mLives.Due(Dials.List, Game.AtMainMenu, Dials.List.Tuned > 0 && !Game.Loading, LimitedLives, ValuesChanged);
            if (danger != null) Tell(danger, 20);
            if (Values != null)
                try { Values.Watch(Time.realtimeSinceStartup, DateTime.Now); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Log.LogWarning("Values: " + e); Tell("Your changed values couldn't be saved. They count until you close the game.", 15); }
            var ship = Level == null ? 0 : Level.Visit;
            if (ship == 0 || (ship == mValuesIn && mSaidNumber == Dials.Number)) return;
            mSaidNumber = Dials.Number;
            var values = Dials.List.Values();
            if (ship == mValuesIn && values == mValues) return;
            mValuesIn = ship; mValues = values;
            Log.LogInfo(values);
        }
        int mSaidNumber = -1;

        // Joining: from the host, on coming in and whenever they turn something.
        void TakeValues(DialSet set)
        {
            var known = Dials.List.Heard;
            var said = Dials.List.Take(set);
            var many = set.Places.Count(p => Dials.List.All[p].Sort != Sort.Crew);
            if (!known && many > 0) Tell("The host has changed " + many + (many == 1 ? " value. F8 shows it." : " values. F8 shows them."), 10);   // once, on coming in
            if (said.Length == 0) return;
            RuleChanges++;
            Tell("The host changed the rules: " + string.Join(", ", said) + ".", 6);
        }

        public Bumping Bump;             // null while the host's rule is off, or nobody else is here

        public bool TestPing;            // for tests
        public Func<int, Mark, bool> TestMark;   // for tests: orders from the other PC's test. True: it was one

        public Listening Sounds;         // alerts and dialog. Null while they aren't shared

        // Session time by the game's own time, for everything that moves with the game.
        public static readonly FrameClock Frames = new FrameClock();
        readonly Spread mUneven = new Spread(0.0005, 200);   // for the log: how far a frame by the stopwatch differs from what the game says it took
        int mFrame = -1;
        double mFrameAt;                 // when it began, by Session.Now
        Session mTimed;

        // By Session.Now, in session time; that of the host. Without a session it is this PC's own.
        public double SessionTime(double now) { return Session == null ? now : Session.At(now); }

        // As early in a frame as we can. The physics steps come first, and they take a different time in every frame.
        void BeginFrame()
        {
            if (Time.frameCount == mFrame) return;
            var now = Session.Now;
            var next = Time.frameCount == mFrame + 1;
            if (next && !Time.inFixedTimeStep && Time.unscaledDeltaTime < 0.1f) mUneven.Add(Math.Abs(now - mFrameAt - Time.unscaledDeltaTime));
            if (next && Time.timeScale > 0) Frames.Skip(now - mFrameAt - Time.maximumDeltaTime);
            mFrame = Time.frameCount; mFrameAt = now;
            TakeMovement();
        }

        void FixedUpdate()
        {
            BeginFrame();
            mOwn.FixedUpdate();
            try { if (mHealth != null) mHealth.FixedUpdate(); View.FixedUpdate(); } catch (Exception e) { Trouble("measuring", e); }
            var start = Timing.Start();
            Turn("the features, in a physics step", c => c.Features.Each(f => f.FixedUpdate()));
            Timing.Stop("mod: moving parts", start);
        }

        void OnApplicationQuit()
        {
            Warmup.End();
            if (Sounds != null) Sounds.Stop();
            if (mWatcher != null) mWatcher.Stop();
            try { StopRecording(); } catch (Exception e) { Log.LogWarning("Couldn't finish the recording: " + e.Message); }
            Disconnect();
            if (mGoing != null) { mGoing.WaitGone(1100); SessionGone(); }   // the game shuts Steam down next, and nothing may call it then
            if (Values != null) WithValues(v => { v.Write(DateTime.Now); return null; });
        }

        // Does what the game does when its intro videos end. Only once, right after starting.
        void PassIntro()
        {
            if (!SkipIntro || Game.Loading || Game.Scene == SceneLoader.SceneType.None) return;
            SkipIntro = false;
            if (Game.Scene != SceneLoader.SceneType.Splash) return;
            Log.LogInfo("Skipping the intro");
            SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false);
        }

        // ---- Every frame

        void Update()
        {
            Timing.NextFrame();
            if (mWatcher == null) { mWatcher = new Watcher(); mHealth = new Health(text => Log.LogInfo(text)); }
            mWatcher.Beat(ShipReady && Visit != 0 && !Game.Loading);
            BeginFrame();
            var timed = Session != null && Session.State == Link.Connected ? Session : null;
            if (mTimed != timed) { mTimed = timed; Frames.Restart(); Times.Restart(); mLater.Clear(); }   // connected, and the host's clock isn't ours
            Frames.Frame(Time.timeAsDouble, SessionTime(mFrameAt));
            NextMoment();
            var start = Timing.Start();
            Turn("the keys", c => c.Keys());
            Turn("the problem reports", c => c.FinishReports());
            Turn("skipping the intro", c => c.PassIntro());
            if (Session != null && Session.Rough != null) StandStill(Session.Rough.Stand(Session.Now));
            Turn("Steam", c => c.UpdateSteam());
            Turn("the messages", c => c.TakeMessages());
            Turn("the connection", c => c.WatchLink());
            Turn("the ship", c => c.Flow.Watch());
            Turn("the values", c => c.TellValues());
            Turn("long frames", c => c.LongFrames());   // also when playing alone, to compare
            if (Session != null && !Session.IsHost) Turn("following the host", c => c.Flow.Follow());
            if (Session != null) Turn("this player's position", c => c.SendPose());
            if (Session != null) Turn("measuring", c => c.Measure());
            Turn("keeping the game running", c => RunsOn.Update());
            Turn("the features", c => c.RunFeatures());
            if (List != null) try { List.Update(); } catch (Exception e) { NoList(e); }
            Turn("the cutter's effects", c => c.PrepareCutter());
            Turn("kept pay", c => Keeping.Update());   // on its own: without it, a second shift on this ship would be paid as if it were the first one again
            Turn("a look at the ship's save", c => Campaign.WatchSave());   // on its own, so that nothing above can keep it from telling that a ship isn't saved
            Flow.Cover.Run();
            AgeMessages();
            Timing.Stop("mod: everything per frame", start);
            start = Timing.Start();
            Turn("showing the players", c => c.ShowOthers());
            ShowMyself();
            try { RecordMovement(); } catch (Exception e) { Trouble("recording movement", e); Record.Value = false; }
            Turn("what stingers heat", c => c.Burns.Update(c.InShipNow));
            Turn("the features, after the players", c => c.Features.Each(f => f.Late()));
            Turn("the menu", c => c.UpdateMenu());
            Timing.Stop("mod: showing players", start);
        }

        // One part of a frame. An error in one doesn't cost the others their turn.
        void Turn(string what, Action<Coop> part)
        {
            try { part(this); }
            catch (Exception e)
            {
                if (e is InvalidDataException && Session != null && !Session.IsHost)
                {
                    Log.LogError("Bad message, disconnecting: " + e.Message);
                    Disconnect();
                    Note = "Disconnected: the host sent something unexpected."; Tell(Note + (Visit != 0 ? AloneNow : ""), 25);
                    return;   // the rest of the frame finds no session, as after a click on Disconnect
                }
                Trouble(what, e);
            }
        }

        void Keys()
        {
            if (Input.GetKeyDown(KeyCode.F8) && !Talk.Typing && !MenuTyping && (PanelOpen || CoopChoices.F8ForAll || List != null || !CoopScreens.Works)) PanelOpen = !PanelOpen;
            if (Input.GetKeyDown(KeyCode.F7) && List != null) List.Open = !List.Open;
            // Esc closes the mod's menus too. A text field being typed in takes it first, to cancel the typing.
            if (Input.GetKeyDown(KeyCode.Escape) && !Talk.Typing && !MenuTyping)
            {
                if (PanelOpen) PanelOpen = false;   // the F8 menu holds the game's controls, so the pause menu stays shut
                else if (List != null && List.Open) List.Escape();
            }
            if (Input.GetKeyDown(KeyCode.F9)) Report(null, true);
        }

        void PrepareCutter()
        {
            if (mWarmup == null) mWarmup = new Warmup(this);
            mWarmup.Update(ShipReady && Visit != 0 && !Game.Loading);
        }

        // For testing: a long frame, as when the game loads something. Unity then leaves out what goes beyond 0.1 s.
        static void StandStill(double seconds) { if (seconds > 0) System.Threading.Thread.Sleep((int)(seconds * 1000)); }

        // Something went wrong that is tried again in the next frame. The first time is logged in full, and after that only
        // now and then: a log line in every frame slows the game down, and buries everything else.
        readonly Dictionary<string, float> mTroubles = new Dictionary<string, float>();
        int mMoreTrouble;

        internal void Trouble(string what, Exception e)
        {
            float next;
            if (mTroubles.TryGetValue(what, out next) && Time.realtimeSinceStartup < next) { mMoreTrouble++; return; }
            mTroubles[what] = Time.realtimeSinceStartup + 10;
            Log.LogError("Error in " + what + (mMoreTrouble > 0 ? " (and " + mMoreTrouble + " errors not logged since the last one)" : "") + ": " + e);
            mMoreTrouble = 0;
        }

        void NoList(Exception e) { Log.LogError("The checklist is off: " + e); List = null; }

        // ---- Problem reports
        // F9 saves this PC's report. For someone who joined it also goes to the host, who keeps their own from the same moment.
        // The host can only ask the others for theirs. Meanwhile the player can type what went wrong: the report is on the disk by then, and
        // only goes off, or to the others' screens, once they are done.

        sealed class Written { public string Text, File, Words = ""; public bool Send, Quiet; }   // File: null when it couldn't be saved. Words: what they typed
        readonly System.Collections.Concurrent.ConcurrentQueue<Written> mReports = new System.Collections.Concurrent.ConcurrentQueue<Written>();
        readonly List<Written> mSaved = new List<Written>();             // and not finished yet
        readonly Dictionary<int, float> mReportFrom = new Dictionary<int, float>();
        readonly HashSet<int> mKeptFor = new HashSet<int>();             // guests who are still typing: this PC's side is saved already
        readonly TypeBox mWords = new TypeBox("report", Reports.MostWords, asks: true);
        Written mAsked;                                                  // the one they are typing for
        AskedAt mAskedAt;
        public TypeBox ReportBox { get { return mWords; } }              // for tests
        public string LastReport;                                        // for tests: the file of the last one that was finished
        float mNextReport, mLastReport = -100;
        public string ReportFolder { get { return Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "BepInEx"), "ShipCoop"), "reports"); } }

        // ask: with a box to type in.
        public void Report(string because = null, bool ask = false)
        {
            if (because == null && (mAsked != null || Time.realtimeSinceStartup < mNextReport)) return;
            mNextReport = Time.realtimeSinceStartup + 5;
            mLastReport = Time.realtimeSinceStartup;
            var connected = Session != null && Session.State == Link.Connected && mOthers.Count > 0;
            LogStatus();
            if (List != null) { if (because == null) List.Tick(Test.Report); Log.LogInfo(List.Summary()); }
            Log.LogInfo("PROBLEM REPORT " + (because ?? "asked for by this player") + ". " + Summary() + (Share == null ? "" : ". " + Share.Summary()));
            if (Share != null && Share.Follows) try { Log.LogInfo(Share.Trouble()); } catch (Exception e) { Log.LogWarning("No details of moved parts: " + e.Message); }
            var eyes = LynxCameraController.MainCameraTransform;
            if (eyes != null) Log.LogInfo("This player is at " + eyes.position.ToString("F1") + ", looking along " + eyes.forward.ToString("F2"));
            var head = Plugin.Name + " " + Plugin.Version + ", build " + Plugin.Build.Substring(0, 8) + "\r\nWritten " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz") + "\r\n" +
                (Session == null ? "Not in a session" : Session.IsHost ? "Hosting" : "Joined as player " + Session.Me) + (connected ? ", with " + string.Join(", ", mOthers.Values.Select(o => o.Name).ToArray()) : "");
            head += "\r\n" + Dials.List.Values();
            try { head += "\r\n\r\n" + View.History(); } catch (Exception e) { Log.LogWarning("No history of the view: " + e.Message); }
            var now = Application.consoleLogPath;
            var before = string.IsNullOrEmpty(now) ? null : Path.Combine(Path.GetDirectoryName(now), "Player-prev.log");
            var written = new Written { Send = connected && !Session.IsHost, Quiet = because != null };
            if (written.Send && because == null) Session.Send(Msg.Problem, new Problem().ToBytes());   // so that the host keeps its side now, and not when this one arrives
            new System.Threading.Thread(() =>
            {
                System.Threading.Thread.Sleep(500);   // so that the lines above are in the file
                try { written.Text = Reports.Make(head, now, before); }
                catch (Exception e) { written.Text = head + "\r\n\r\nCouldn't read the log: " + e.Message; }
                mReports.Enqueue(written);
            }) { IsBackground = true, Name = "ShipCoop report" }.Start();
            if (!ask || !Ui.Ready || Game.Loading) return;
            mAsked = written; var paused = GameSession.GameState.Paused; var state = GameSession.CurrentGameState;
            mAskedAt = new AskedAt((state == paused ? GameSession.PrevGameState : state).ToString(), WhereNow(), paused.ToString());   // the game goes back to that one itself
            mWords.Yes = written.Send ? "Send" : "Save"; mWords.No = mWords.Yes + " without words";   // the report itself is made by now
            if (!mWords.Begin("Report a fault", "What went wrong?")) Asked("");
        }

        string WhereNow() => Visit + " " + Game.Loading + " " + (Session == null ? "alone" : Session.State.ToString());

        void Asked(string words)
        {
            var written = mAsked; mAsked = null;
            mWords.End();
            written.Words = Reports.Clean(Wire.Text(words, Reports.MostWords));
            if (written.Words != "") Log.LogInfo("What went wrong, by this player: " + written.Words);
        }

        void FinishReports()
        {
            if (mAsked != null)
            {
                var did = TypeBox.Did.Enter;
                try { did = mWords.Update(); } catch (Exception e) { Trouble("typing for a report", e); }
                if (did == TypeBox.Did.Escape) Asked("");
                else if (did == TypeBox.Did.Enter || mAskedAt.Left(GameSession.CurrentGameState.ToString(), WhereNow())) Asked(mWords.Text);
            }
            Written made;
            while (mReports.TryDequeue(out made)) { made.File = SaveReport("this-PC", made.Text); mSaved.Add(made); }
            foreach (var written in mSaved.Where(w => w != mAsked).ToArray()) { mSaved.Remove(written); Finish(written); }
        }

        void Finish(Written written)
        {
            if (written.Words != "")
            {
                written.Text = Reports.With(written.Words, written.Text);
                if (written.File != null) try { Reports.Write(written.File, written.Text); } catch (Exception e) { Log.LogWarning("Couldn't add what was typed to the report: " + e.Message); }
            }
            LastReport = written.File;
            var together = Session != null && Session.State == Link.Connected;
            if (written.Send && together && !Session.IsHost)
            {
                Session.Send(Msg.Report, Reports.Pack(written.Text));
                Tell("Your log was sent to the host. Thanks!");
                return;
            }
            if (written.Quiet) return;
            var host = together && Session.IsHost;
            if (host && mOthers.Count > 0) Session.Send(Msg.Problem, new Problem { Text = written.Words }.ToBytes());
            if (written.File == null) return;
            if (host) Tell("Your report is saved. The others were asked to press F9 as well.", 10);
            else Tell("Your report is saved on this PC. To send it, join the host and press F9 again.", 10);
        }

        // From the host: it wants the others' logs too. From a guest: they pressed the key, and may be typing for a while before their report comes.
        void TakeProblem(Frame frame, Problem problem, Other other)
        {
            if (!Session.IsHost) { Tell("The host reported a problem" + (problem.Text == "" ? "" : ": \"" + problem.Text + "\"") + ". Press F9 to send them your log too.", 20); return; }
            if (other == null) return;
            mKeptFor.Add(frame.From);
            KeepOurs(other);
        }

        void KeepOurs(Other other) { if (Time.realtimeSinceStartup - mLastReport > 30) Report("from " + other.Name); }   // our side of the same moment

        void TakeReport(Frame frame, Other other)
        {
            float last;
            if (!Session.IsHost || other == null || (mReportFrom.TryGetValue(frame.From, out last) && Time.realtimeSinceStartup - last < 3)) return;
            mReportFrom[frame.From] = Time.realtimeSinceStartup;
            var text = Reports.Unpack(frame.Body); var words = Reports.Words(text);
            var kept = mKeptFor.Remove(frame.From);
            if (SaveReport(other.Name, "From " + other.Name + ", player " + frame.From + "\r\n" + text) == null) return;
            Tell(other.Name + " sent you their log" + (words == "" ? "" : ": \"" + words + "\"") + ". It's in the reports folder (F8).", words == "" ? 10 : 20);
            if (!kept) KeepOurs(other);
        }

        // The file, or null.
        string SaveReport(string player, string text)
        {
            try { var file = Reports.Save(ReportFolder, DateTime.Now, player, text); Log.LogInfo("Report saved: " + Path.GetFileName(file)); return file; }
            catch (Exception e)
            {
                if (e is InvalidDataException) throw;
                Log.LogWarning("Couldn't save a report: " + e);
                Tell("Couldn't save the report. Is the disk full?", 10);
                return null;
            }
        }

        // ---- Keeping an eye on how well it runs

        const float StatusEvery = 30;
        int mFrames;
        float mMeasured, mSlowest, mNextStatus;

        Health mHealth;
        void Measure()
        {
            if (mOthers.Count == 0 || Game.Loading) { ResetMeasure(); return; }
            if (mHealth != null)
                try { mHealth.Update(ShipReady && Visit != 0); } catch (Exception e) { Log.LogWarning("Looking at frame rates is off: " + e); mHealth = null; }
            mFrames++;
            mMeasured += Time.unscaledDeltaTime;
            mSlowest = Mathf.Max(mSlowest, Time.unscaledDeltaTime);
            if (Time.realtimeSinceStartup > mNextStatus) LogStatus();
        }

        // To find out what causes the long freezes just after a ship loads.
        void LongFrames()
        {
            if (Time.unscaledDeltaTime < 0.08f || Visit == 0 || !ShipReady || Game.Loading) return;
            Log.LogInfo("Long frame: " + (Time.unscaledDeltaTime * 1000).ToString("F0") + " ms, " + (ShipReady ? "in the ship" : "not in a ship") + ". " + Timing.LastFrame() + Seen() + (Share == null ? "" : ". " + Share.Summary()));
        }

        Watcher mWatcher;
        string Seen() { var seen = mWatcher == null ? null : mWatcher.Take(); return seen == null ? "" : ". During it: " + seen; }

        void ResetMeasure()
        {
            mFrames = 0; mMeasured = mSlowest = 0;
            mNextStatus = Time.realtimeSinceStartup + StatusEvery;
            foreach (var other in mOthers.Values) other.LongestGap = 0;   // LastPose stays, or a gap going on right now would be counted as a short one
        }

        // Of the messages that may get lost, since connecting. Only known for someone we are connected to directly.
        string LostBy(int player)
        {
            var info = Session == null ? null : Session.Others().FirstOrDefault(p => p.Id == player);
            return info == null || info.LooseIn == 0 ? "" : ", " + info.LooseLost + " of " + (info.LooseIn + info.LooseLost) + " movements lost" + (Session.IsHost ? ", busiest " + info.Busiest : "");
        }

        void LogStatus()
        {
            if (mFrames > 0 && mMeasured > 1)
                Log.LogInfo("Status: " + (mFrames / mMeasured).ToString("F0") + " frames/s, slowest frame " + (mSlowest * 1000).ToString("F0") + " ms. " +
                    string.Join("; ", mOthers.Values.Select(o => o.Name + ": " + (PingOf(o.Id) < 0 ? "" : "ping " + PingOf(o.Id) + " ms, ") +
                        (o.LastPose == 0 ? "no positions" : "longest gap between positions " + (o.LongestGap * 1000).ToString("F0") + " ms") + LostBy(o.Id)).ToArray()) + (Share == null ? "" : ". " + Share.Summary()) + ". Memory: " + GC.GetTotalMemory(false) / 1048576 + " MB, " + GC.CollectionCount(0) + " cleanups so far. Slowest work in ms (and per frame): " + Timing.Overview());
            LogMovement();
            if (mHealth != null && ShipReady) mHealth.Count();
            ResetMeasure();
        }

        // How well this PC and the others agree on what is where, and when.
        int mCleanups;
        void LogMovement()
        {
            if (Session == null || Session.State != Link.Connected) return;
            var clock = Session.HostClock;
            var cleanups = GC.CollectionCount(0);
            Log.LogInfo((Share == null ? "Movement: not in a shared ship" : Share.Report()) + ". Memory cleanups meanwhile: " + (cleanups - mCleanups) +
                ". Clocks: " + (clock == null ? "this PC's counts" : "the host's is " + clock.Ahead.ToString("F3") + " s ahead, by a ping of " + (clock.Trip * 1000).ToString("F0") + " ms, " + clock.Jumps + " jumps") +
                "; the game's own time stood still for " + Frames.Lost.ToString("F2") + " s in all; a frame differs from what the game says by " + mUneven.Ms() + "; messages lay unread for " + Session.Unread.Ms() +
                "; players' positions were on their way for " + string.Join(", ", mOthers.Values.Select(o => o.Name + " " + o.Lateness.Ms()).ToArray()));
            mCleanups = cleanups; mUneven.Clear(); Session.Unread.Clear();
            foreach (var other in mOthers.Values) other.Lateness.Clear();
        }

        // Writes down where everything that moves is, on both PCs, to compare afterwards.
        Recording mRecording;
        int mRecorded = -1, mRecordedNumber;
        string mRecordedValues;   // what it says about them last

        // Its last part is only written now. It lets go of it first, so that an error doesn't come back in every frame.
        void StopRecording()
        {
            if (mRecording == null) return;
            var done = mRecording;
            mRecording = null;
            done.Dispose();
            Log.LogInfo("Recorded movement to " + System.IO.Path.GetFileName(done.Path));
        }

        void RecordMovement()
        {
            var on = Record.Value && ShipReady && Visit != 0 && !Game.Loading && !Campaign.InHab && Share != null && Session != null && Session.State == Link.Connected && mOthers.Count > 0;
            if (!on || mRecorded != Visit) StopRecording();
            if (!on) return;
            if (mRecording == null)
            {
                mRecorded = Visit;
                var folder = Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "BepInEx"), "ShipCoop"), "recordings");
                mRecording = new Recording(Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-player" + Session.Me + ".csv"), Session.Me, Plugin.Version);
                Log.LogInfo("Recording movement to " + System.IO.Path.GetFileName(mRecording.Path) + ". " + Dials.List.Values());
                mRecordedValues = null;
            }
            var now = Frames.At(Time.time);
            if (!mRecording.Due(now)) return;
            var values = mRecordedNumber == Dials.Number && mRecordedValues != null ? mRecordedValues : Dials.List.Short();
            mRecordedNumber = Dials.Number;
            if (values != mRecordedValues) mRecording.Values(now, mRecordedValues = values);
            var eyes = LynxCameraController.MainCameraTransform;
            if (eyes != null) { var p = eyes.position; var q = eyes.rotation; mRecording.Add(now, Recording.Player(Session.Me), true, new Vec(p.x, p.y, p.z), q.x, q.y, q.z, q.w); }
            foreach (var id in Visible()) { var body = BodyOf(id); var p = body.position; var q = body.rotation; mRecording.Add(now, Recording.Player(id), false, new Vec(p.x, p.y, p.z), q.x, q.y, q.z, q.w); }
            Share.Moving.Record(mRecording);
        }

        public int PingOf(int player)
        {
            var info = Session == null ? null : Session.Others().FirstOrDefault(o => o.Id == player);
            return info == null ? -1 : info.PingMs;
        }
        void SendPose()
        {
            if (!ShipReady || Game.Loading || Campaign.InHab) return;
            mPush |= Doing.Push();   // every frame, so a short tap isn't missed
            var said = new Posed();
            if (!TellNow || !mOwn.Read(Frames.At(Time.fixedTimeAsDouble), ref said)) return;
            Vec hit;
            var beam = OwnCutter.Stinger(out hit);
            float sawTurn;
            var saw = OwnCutter.IsSaw(out sawTurn);
            RopeEnd hook;
            var rope = OwnRopes.Grapple(out hook);
            var victim = Catch == null ? -1 : Catch.Victim;
            if (victim >= 0 && mAvatars[victim] != null) { var at = Catch.Chest(victim); rope = Rope.Hooked; hook = new RopeEnd { Point = new Vec(at.x, at.y, at.z) }; }
            OwnRopes.Tell();
            SendRopes();
            said.Pose.Strain = (byte)(Catch == null || !Catch.Held ? 0 : Math.Min(100, Math.Max(0, (int)(Catch.Progress * 100)))); said.Pose.Victim = (byte)(victim + 1); said.Pose.Reels = victim >= 0 && Catch.Reels;
            said.Pose.Rope = rope; said.Pose.Hook = hook; said.Pose.Beam = beam; said.Pose.Hit = hit; if (beam != Beam.None && !Burns.Says(ref said.Pose)) OwnCutter.StungPart(ref said.Pose); said.Pose.Saw = saw; said.Pose.SawTurn = sawTurn;
            said.Pose.Visit = Visit; said.Pose.Push = mPush; said.Pose.Tool = Doing.Tool(); said.Pose.State = Suffering.Mine(out said.Pose.Pull);
            Session.SendPose(said);
            mPush = Push.None;
        }

        Push mPush;
        Ropes mSentRopes;
        float mNextRopes, mRepeatRopes;

        void SendRopes()
        {
            if (Time.realtimeSinceStartup < mNextRopes || Session.State != Link.Connected || mOthers.Count == 0) return;
            mNextRopes = Time.realtimeSinceStartup + 0.1f;
            var ropes = OwnRopes.Tethers(Visit);
            var same = ropes.Like(mSentRopes) || (ropes.From.Length == 0 && mSentRopes == null);
            if (same && (ropes.From.Length == 0 || Time.realtimeSinceStartup < mRepeatRopes)) return;
            mRepeatRopes = Time.realtimeSinceStartup + 2;
            mSentRopes = ropes;
            Session.Send(Msg.Ropes, ropes.ToBytes());
        }

        // This player's splitsaw goes through whoever is in the way, the dead and the living.
        public void Swung(CutFlash whole)
        {
            if (Wounds != null) Wounds.Swung(whole);
            if (Session != null && Session.State == Link.Connected && ShipReady && !Game.Loading && mOthers.Count > 0) Hitting.Swung(whole);
        }

        // The beams of it, for the others to see.
        public void SendFlash(CutFlash flash)
        {
            if (List != null) List.Shot();
            SawMarks.Swung(MyNumber, flash);
            if (Session == null || Session.State != Link.Connected || !ShipReady || Game.Loading || mOthers.Count == 0) return;
            flash.Visit = Visit;
            Session.Send(Msg.Flash, flash.ToBytes());
        }

        // Only what isn't on Hud's canvas: the glow of a hot suit, the test list, and the plain copies of what needs the game's font.
        void OnGUI()
        {
            var listed = List != null && List.Open && !Campaign.Showing;
            var panel = PanelOpen && !MenuShown;
            if (Session == null && !listed && !panel && Hud.HasFont) return;
            if (mLabel == null) mLabel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = false, wordWrap = false };
            Paper.Take(Hud.Unit, mLabel);
            Turn("drawing", c => c.Features.Each(f => f.DrawHud()));
            Hud.Plainly(mLabel);
            Paper.Take(Mathf.Max(1f, Screen.height / 1080f), mLabel);
            if (listed) try { List.Draw(Paper.Width, Paper.Height, mLabel); } catch (Exception e) { NoList(e); }
            if (panel) GUILayout.Window(0x5C0B, new Rect(20, 20, 420, 0), DrawPanel, Plugin.Name + " " + Plugin.Version + " (F8 to close)");   // the plain one, if the game's look can't be had
        }

        string mBad = "";   // the bad connection being imitated

        // How the connection is, in one line: in F8 and in a problem report. The pause menu has a shorter one (CoopWords.Line). It isn't on the screen anywhere else: what goes wrong shows by itself (App\Boxes.cs).
        internal string Summary() { return Session == null || mBad == "" ? Plain() : "TEST, bad connection " + mBad + ". " + Plain(); }

        string Plain()
        {
            if (Session == null) return Note == "" ? "off" : Note;
            var text = Session.Status;
            if (mOthers.Count > 0)
                text = (mOthers.Count + 1) + " players: " + string.Join(", ", mOthers.Values.Select(o => o.Name + (PingOf(o.Id) < 0 ? "" : " " + PingOf(o.Id) + " ms")).ToArray());
            if (Session.IsHost)
            {
                var different = mOthers.Values.FirstOrDefault(o => o.Result != null && !o.Result.Match);
                var same = mOthers.Values.Where(o => o.Result != null).ToArray();
                if (different != null) text += ". " + different.Name + ": " + different.Result;
                else if (same.Length > 0) text += ". " + (same.Length < mOthers.Count ? same.Length + " of " + mOthers.Count + " checked, " : "") + same[0].Result;
            }
            else if (Level == null && Session.State == Link.Connected) text += ". Waiting for the host to start a ship";
            else if (Result != null) text += ". " + Result;
            return Note == "" ? text : text + ". " + Note;
        }

        void DrawPlayers()
        {
            GUILayout.Label("You have the " + Avatar.SuitNames[Session.Me] + " suit.");
            foreach (var other in mOthers.Values)
            {
                GUI.contentColor = Color.Lerp(Avatar.Suits[other.Id], Color.white, 0.35f);
                GUILayout.Label(other.Name + (other.Id == 0 ? " (host)" : "") + ", " + Avatar.SuitNames[other.Id] + " suit" + (PingOf(other.Id) < 0 ? "" : ", " + PingOf(other.Id) + " ms") + Where(other));
            }
            GUI.contentColor = Color.white;
        }

        // As on CO-OP's page, or nothing when this PC can't know.
        string Where(Other other)
        {
            var says = CoopWords.Where(WhereIs(other));
            return says == "" ? "" : ", " + char.ToLowerInvariant(says[0]) + says.Substring(1);
        }

        void DrawPanel(int id)
        {
            GUILayout.Label(Summary());
            if (Dials.List.Tuned > 0)
            {
                GUILayout.Label(ValuesChanged(Dials.List.Tuned));
                if (!Dials.List.Following && GUILayout.Button("Reset all values")) Tell(ResetValues());
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Report (F9)")) Report(null, true);
            if (List != null && GUILayout.Button("Free Play test list (F7)")) List.Open = !List.Open;
            if (GUILayout.Button("Reports folder")) { Directory.CreateDirectory(ReportFolder); Application.OpenURL("file:///" + ReportFolder.Replace('\\', '/').Replace(" ", "%20")); }
            GUILayout.EndHorizontal();
            if (Session != null && mOthers.Count > 0) DrawPlayers();
            if (Session != null && Session.IsHost)
            {
                if (mSteam != null && mSteam.InLobby) DrawInvites();
                else
                {
                    GUILayout.Label("This PC's address: " + (mHostAddresses == "" ? "no network found" : mHostAddresses));
                    GUILayout.Label("Session code: " + Code.Value);
                }
            }
            if (Session != null || mSteamBusy)
            {
                if (GUILayout.Button(Session != null ? "Disconnect" : "Cancel")) Disconnect();
                return;
            }
            if (mSteam == null) GUILayout.Label("Steam isn't ready yet. Go to the main menu.");
            else
            {
                if (GUILayout.Button("Host for Steam friends")) { HostSteam(); return; }
                foreach (var friend in mFriends)
                    if (friend.Lobby.IsValid() && GUILayout.Button("Join " + friend.Name)) { JoinSteam(friend.Lobby); return; }
                GUILayout.Label("To join, accept a friend's invite, or pick them here once they're hosting.");
            }
            mShowNetwork = GUILayout.Toggle(mShowNetwork, " Home network instead of Steam");
            if (!mShowNetwork) return;
            Field("Your name", PlayerName);
            Field("Host's address (to join)", Address);
            Field("Session code", Code);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Port", GUILayout.Width(160));
            mPortText = GUILayout.TextField(mPortText, 5);
            GUILayout.EndHorizontal();
            int port;
            if (int.TryParse(mPortText, out port) && port > 1023 && port < 65536 && port != Port.Value) Port.Value = port;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Host")) Connect(true, null);
            if (GUILayout.Button("Join")) Connect(false, null);
            GUILayout.EndHorizontal();
        }

        void DrawInvites()
        {
            if (mOthers.Count >= Session.MaxPlayers - 1) { GUILayout.Label("The session is full."); return; }
            if (GUILayout.Button("Invite friends (opens Steam)")) mSteam.Invite();
            foreach (var friend in mFriends)
                if (GUILayout.Button("Invite " + friend.Name + " (in the game now)")) { mSteam.Invite(friend.Id); Note = "Invited " + friend.Name + "."; }
        }

        static void Field(string label, ConfigEntry<string> entry)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(160));
            var text = GUILayout.TextField(entry.Value, 40);
            if (text != entry.Value) entry.Value = text;
            GUILayout.EndHorizontal();
        }
    }
}
