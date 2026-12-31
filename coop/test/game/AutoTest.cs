// Unattended test. Only runs when BepInEx\ShipCoop\autotest.txt exists, and deletes it on start.
// Lines are "name=value": role (host/join), address, port, code, level, seconds,
// Hosting with ships=<level> <seed>, <level> <seed>... shares each ship in turn.
// role=steam tests the Steam connection code between two ends inside this game, without a lobby.
// Joining with checks=<count> follows the host until that many ships have been compared.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using BepInEx.Logging;
using Steamworks;
using UnityEngine;

namespace ShipCoop
{
    public sealed class AutoTest : MonoBehaviour
    {
        const float Limit = 480;

        Coop mCoop;
        ManualLogSource mLog;
        string mFolder;
        Dictionary<string, string> mPlan;
        Steps mSteps;
        readonly FrameCount mFrames = new FrameCount();

        public void Begin(Coop coop, ManualLogSource log, string folder)
        {
            mCoop = coop; mLog = log; mFolder = folder;
            var path = Path.Combine(folder, "autotest.txt");
            mPlan = File.ReadAllLines(path).Where(l => l.Contains("=")).ToDictionary(l => l.Split('=')[0].Trim(), l => l.Substring(l.IndexOf('=') + 1).Trim());
            File.Delete(path);   // one plan, one launch
            Application.runInBackground = true; RunsOn.TestSteers = true;   // the window is mostly behind others, and the test plays all the same
            if (Get("role", "host") == "values") UiTest.StartWith(coop, folder, true);   // now, where a player's own file is read
            mSteps = new Steps(RunAll());
        }

        string Get(string name, string otherwise) { string v; return mPlan.TryGetValue(name, out v) ? v : otherwise; }

        void Say(string text) { mLog.LogInfo("[coop] " + Mathf.RoundToInt(Time.realtimeSinceStartup) + "s " + text); }

        void Update()
        {
            if (mSteps == null) return;
            mFrames.Frame();
            try
            {
                if (Time.realtimeSinceStartup > (mPlan.ContainsKey("limit") ? int.Parse(mPlan["limit"]) : mPlan.ContainsKey("ships") || mPlan.ContainsKey("checks") ? 3000 : mPlan.ContainsKey("career") && mPlan["career"] == "1" ? 900 : mPlan.ContainsKey("lobby") ? (Get("role", "host") == "host" ? 1800 : 600) : Limit + float.Parse(Get("stayout", "0"), System.Globalization.CultureInfo.InvariantCulture))) throw new TimeoutException("Test took too long. " + mCoop.Note);
                if (mSteps.Run()) return;
                Finish("DONE");
            }
            catch (Exception e) { mLog.LogError("[coop] " + e); Finish("FAILED"); }
        }

        void Finish(string result)
        {
            mSteps = null;
            Say(mFrames.Line());
            if (HiddenRun.On) Say(HiddenRun.Line());
            Say(result);
            File.WriteAllText(Path.Combine(mFolder, "autotest-result.txt"), result);
            Application.Quit();
        }

        sealed class ReadyDoor : Door
        {
            readonly Queue<Stream> mReady = new Queue<Stream>();
            volatile bool mClosed;
            public void Add(Stream stream) { lock (mReady) mReady.Enqueue(stream); }
            public override Stream Open(Action<string> status)
            {
                while (!mClosed)
                {
                    lock (mReady) if (mReady.Count > 0) return mReady.Dequeue();
                    System.Threading.Thread.Sleep(5);
                }
                throw new ObjectDisposedException("door");
            }
            public override void Close() { mClosed = true; }
        }

        // Before its menu the game can wait for a person, and then the rest of the time would go by for nothing. It takes 40 seconds here.
        static IEnumerator Menu()
        {
            while (!Game.AtMainMenu)
            {
                if (Time.realtimeSinceStartup > 180) throw new TimeoutException("The main menu didn't come within 3 minutes.");
                yield return null;
            }
        }

        static void Check(bool ok, string what) { if (!ok) throw new Exception("Steam self-test: " + what); }

        IEnumerator SteamSelfTest()
        {
            Say("Steam self-test started");
            yield return Menu();
            Check(SteamManager.Initialized && SteamUser.BLoggedOn(), "not signed in to Steam");
            SteamNetworkingSockets.InitAuthentication();
            HSteamNetConnection one = HSteamNetConnection.Invalid, two = HSteamNetConnection.Invalid;
            var made = false;
            var tries = Time.realtimeSinceStartup + 20;
            for (var round = 0; !made && Time.realtimeSinceStartup < tries; round++)
            {
                for (var kind = 0; !made && kind < 6; kind++)
                {
                    var a = new SteamNetworkingIdentity();
                    var b = new SteamNetworkingIdentity();
                    if (kind / 2 == 0) { a.SetSteamID(SteamUser.GetSteamID()); b.SetSteamID(SteamUser.GetSteamID()); }
                    else if (kind / 2 == 1) { a.SetLocalHost(); b.SetLocalHost(); }
                    else { a.SetGenericString("host"); b.SetGenericString("join"); }
                    var network = kind % 2 == 0;
                    made = SteamNetworkingSockets.CreateSocketPair(out one, out two, network, ref a, ref b);
                    if (made || round == 0) Say("Pair with " + new[] { "own account", "local", "made-up names" }[kind / 2] + (network ? " over loopback" : " in memory") + ": " + made);
                }
                if (!made) yield return Steps.Seconds(2);
            }
            SteamNetAuthenticationStatus_t signIn;
            Say("Steam networking sign-in: " + SteamNetworkingSockets.GetAuthenticationStatus(out signIn));
            Check(made, "no socket pair");
            var hostDoor = new ReadyDoor();
            var host = new Session(new Settings { Host = true, Door = hostDoor, Code = "STEAM1", Name = "Host" });
            var joined = new List<Session>();
            for (var i = 0; i < Session.MaxPlayers - 1; i++)
            {
                if (i > 0)
                {
                    var a = new SteamNetworkingIdentity();
                    var b = new SteamNetworkingIdentity();
                    a.SetSteamID(SteamUser.GetSteamID()); b.SetSteamID(SteamUser.GetSteamID());
                    Check(SteamNetworkingSockets.CreateSocketPair(out one, out two, true, ref a, ref b), "no socket pair " + i);
                }
                hostDoor.Add(new SteamStream(one));
                var door = new ReadyDoor();
                door.Add(new SteamStream(two));
                joined.Add(new Session(new Settings { Door = door, Code = "STEAM1", Name = "Joiner " + i }));
            }
            var end = Time.realtimeSinceStartup + 20;
            while (joined.Any(j => j.Others().Length < Session.MaxPlayers - 1)) { Check(Time.realtimeSinceStartup < end, "login: " + host.Status + " / " + joined[0].Status); yield return null; }
            Say("Four players logged in over Steam");
            var ship = new byte[80000];   // about the size of a large ship's layout
            new System.Random(1).NextBytes(ship);
            var sent = Time.realtimeSinceStartup;
            host.Send(Msg.Level, ship);
            var levels = 0;
            var poses = new Dictionary<string, int>();
            for (var i = 0; i < 300 || (levels < joined.Count && Time.realtimeSinceStartup < end); i++)
            {
                host.SendPose(new Posed { Number = (ushort)i, Pose = new Pose { Time = i, Qw = 1 } });
                foreach (var j in joined) j.SendPose(new Posed { Number = (ushort)i, Pose = new Pose { Time = i, Qw = 1 } });
                foreach (var s in joined.Concat(new[] { host }))
                {
                    Frame f;
                    while (s.TryReceive(out f))
                    {
                        if (f.Type == Msg.Level) { Check(f.Body.SequenceEqual(ship), "ship changed on the way"); if (++levels == joined.Count) Say("Ship reached everyone after " + ((Time.realtimeSinceStartup - sent) * 1000).ToString("F0") + " ms"); }
                        if (f.Type != Msg.Pose) continue;
                        Posed.From(f.Body);
                        var route = f.From + " to " + s.Me;
                        int n;
                        poses.TryGetValue(route, out n);
                        poses[route] = n + 1;
                    }
                }
                yield return null;
            }
            Check(levels == joined.Count, "only " + levels + " received the ship");
            Check(poses.Count == 12 && poses.Values.Min() > 20, "positions: " + string.Join(", ", poses.Select(p => p.Key + ": " + p.Value).ToArray()));
            Say("Positions received on all 12 routes, at least " + poses.Values.Min() + " each, pings " + string.Join(", ", host.Others().Select(o => o.PingMs + " ms").ToArray()));
            // When each message came in is read from Steam's own memory, at a place that a new version of Steam could move.
            Say("Steam said when it came in for " + SteamStream.Timed + " messages, and nothing sensible for " + SteamStream.Untimed + "; they lay unread for " + host.Unread.Ms() + " on the host's side");
            Check(SteamStream.Timed > 240 && SteamStream.Untimed == 0, "when messages came in isn't where it should be");
            // All on one PC, so all of them have to say the same time.
            var now = Session.Now;
            var apart = joined.Select(j => (j.At(now) - host.At(now)) * 1000).ToArray();
            Say("The joining players' clocks differ from the host's by " + string.Join(", ", apart.Select(a => a.ToString("F1")).ToArray()) + " ms");
            Check(apart.All(a => Math.Abs(a) < 20), "their clocks don't agree");
            joined[1].Dispose();
            end = Time.realtimeSinceStartup + 5;
            while (host.Others().Length != 2 || joined[0].Others().Length != 2) { Check(Time.realtimeSinceStartup < end, "leaving not noticed"); yield return null; }
            Frame bye = null;
            while (bye == null || bye.Type != Msg.Disconnected) if (!host.TryReceive(out bye)) { bye = null; Check(Time.realtimeSinceStartup < end, "the host wasn't told that one left"); yield return null; }
            Check(bye.Text == "left", "the goodbye didn't come through Steam, the host says: " + bye.Text);
            Check(joined[0].State == Link.Connected && joined[2].State == Link.Connected, "others were dropped");
            Say("One player left with a goodbye, the others stayed");
            host.Dispose();
            joined[0].Dispose();
            joined[2].Dispose();
            Say("Closing works");
        }

        // Presses Disconnect from inside the drawing code, with the panel open, as the real button does.
        bool mPressDisconnect;
        void OnGUI() { if (mPressDisconnect && Event.current.type == EventType.Layout) { mPressDisconnect = false; mCoop.Disconnect(); } }
        IEnumerator ShareShips(List<LevelAsset.LevelData> levels)
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            foreach (var ship in mPlan["ships"].Split(','))
            {
                var words = ship.Trim().Split(' ');
                var level = levels[int.Parse(words[0])];
                level.SetSeed = true;
                level.Seed = int.Parse(words[1]);
                var before = mCoop.Visit;
                SceneLoader.Instance.TearDownAndLoadLevelAsync(level, new ShipPreview.OptionalCreateParams(), false);
                var limit = Time.realtimeSinceStartup + 180;
                while (mCoop.Visit == before || !mCoop.ShipReady || Game.Loading)
                {
                    if (Time.realtimeSinceStartup > limit) throw new TimeoutException("Ship didn't load");
                    yield return null;
                }
                yield return Steps.Seconds(1);
                var players = int.Parse(Get("players", "1"));
                if (players < 2) continue;
                // With several players, also look at the suits in every ship.
                while (mCoop.VisibleCount < players) { if (Time.realtimeSinceStartup > limit) throw new TimeoutException("Players didn't appear"); yield return null; }
                yield return Steps.Seconds(4);
                ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-" + ++mShip + ".png"));
                yield return Steps.Seconds(1);
            }
        }

        // The stand-in player wears a sticker in every place, and prints what it hears of ours.
        IEnumerator StickerTest(Action<string> say)
        {
            var spots = mCoop.Gear.Spots(Tool.Cutter).Concat(mCoop.Gear.Spots(Tool.Grapple)).ToArray();
            StickerShare.Pretend = spots.Take(3).ToDictionary(s => s.Place, s => "GhostShip_Helmet_StickerAsset");
            foreach (var tool in new[] { Tool.Cutter, Tool.Grapple })
            {
                var want = mCoop.Gear.Spots(tool).Length;
                var until = Time.realtimeSinceStartup + 45;
                while (Time.realtimeSinceStartup < until && (want == 0 || mCoop.StickersShown(tool) < want)) yield return null;
                say("STICKERS on another player's " + tool + ": " + mCoop.StickersShown(tool) + " of " + want + (want > 0 && mCoop.StickersShown(tool) == want ? " PASS" : " FAIL"));
            }
            StickerShare.Pretend = new Dictionary<string, string>();   // taken off
            yield return Steps.Seconds(3);
            StickerShare.Pretend = null;
        }

        // C1: disconnects while the host's ship is still loading. The loading screen has to go as it would have, and the player's own
        // setting for it has to come back.
        IEnumerator LeaveWhileLoading()
        {
            var setting = SceneLoader.Instance.LoadScreenToggleEnabled = true;   // as the game has it: press a key after loading
            var limit = Time.realtimeSinceStartup + 120;
            while (!mCoop.Covered || !Game.Loading) { if (Time.realtimeSinceStartup > limit) throw new TimeoutException("The host's ship didn't start to load"); yield return null; }
            yield return Steps.Seconds(1);
            var loading = Game.Loading;
            mCoop.Disconnect();
            Say("Left while loading: " + loading + ". The loading screen is " + (mCoop.Covered ? "still looked after" : "left as it is"));
            limit = Time.realtimeSinceStartup + 120;
            while ((Game.Loading || mCoop.Covered) && Time.realtimeSinceStartup < limit) yield return null;
            yield return Steps.Seconds(3);
            var state = GameSession.CurrentGameState;
            var good = loading && !Game.Loading && !mCoop.Covered && SceneLoader.Instance.LoadScreenToggleEnabled == setting && state == GameSession.GameState.Gameplay;
            ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-1.png"));
            yield return Steps.Seconds(1);
            Say("LEFT WHILE LOADING: loading " + Game.Loading + ", covered " + mCoop.Covered + ", asks for a key again " + SceneLoader.Instance.LoadScreenToggleEnabled + ", state " + state + ". RESULT " + (good ? "PASS" : "FAIL") + ". shot-1.png must show the bay, not a black screen");
        }

        // -HostLeaves: the host leaves while their ship is still loading here. This PC tells them when, as it depends on the PC how long after connecting that is.
        // Behind the loading screen the load goes on without them. Before it, it would stop, and there would be no ship.
        bool mLeftInTime;
        IEnumerator HostLeavesWhileLoading()
        {
            var limit = Time.realtimeSinceStartup + 120;
            while (!mCoop.Covered || !Game.Loading) { if (Time.realtimeSinceStartup > limit) throw new TimeoutException("The host's ship didn't start to load"); yield return null; }
            yield return Steps.Seconds(1);
            HazardTest.Order(mCoop, 35, Vector3.zero, 0);
            while (mCoop.Connected && !mCoop.ShipReady) yield return null;
            mLeftInTime = !mCoop.Connected && !mCoop.ShipReady;
            Say("The host left: " + !mCoop.Connected + ", and the ship was still loading: " + !mCoop.ShipReady);
        }

        // C4: connected, but in the menu, while the host goes on. What is kept for later may not grow with every second.
        IEnumerator StayOut(float seconds)
        {
            var limit = Time.realtimeSinceStartup + 60;
            while (mCoop.Level == null) { if (Time.realtimeSinceStartup > limit) throw new TimeoutException("The host has no ship"); yield return null; }
            var part = Mathf.Min(60, seconds / 2);
            yield return Steps.Seconds(seconds - part);
            var before = mCoop.KeptEarly;
            yield return Steps.Seconds(part);
            var kept = mCoop.KeptEarly;
            Say("Stayed out for " + seconds.ToString("F0") + " s: " + kept + " messages kept, " + (kept - before) + " of them in the last " + part.ToString("F0") + " s");
            mCoop.StayOut = false;
            while (!mCoop.ShipReady || Game.Loading || mCoop.Share == null) yield return null;
            var since = Time.realtimeSinceStartup; float slowest = 0;
            for (limit = since + 120; Time.realtimeSinceStartup < limit && !(mCoop.Share.CaughtUp && Time.realtimeSinceStartup - since > 5); ) { slowest = Mathf.Max(slowest, Time.unscaledDeltaTime); yield return null; }
            var good = kept > 0 && kept - before < part && mCoop.Share.CaughtUp;
            Say("STAYED OUT: caught up " + mCoop.Share.CaughtUp + " after " + (Time.realtimeSinceStartup - since).ToString("F1") + " s, longest frame meanwhile " + (slowest * 1000).ToString("F0") + " ms. RESULT " + (good ? "PASS" : "FAIL") + ". " + mCoop.Share.Summary());
            yield return Steps.Seconds(5);
            ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-1.png"));
            yield return Steps.Seconds(1);
        }

        int mShip;

        IEnumerator RunAll()
        {
            if (Get("role", "host") == "steam") { yield return SteamSelfTest(); yield break; }
            var builder = Get("builder", "");   // the ship builder is in the game too, and what is done with it
            if (Get("role", "host") == "values") { yield return Menu(); yield return UiTest.Kept(mCoop, mFolder, Say); if (builder != "") { BuilderTest.Say(Say); yield return BuilderTest.Menu(mCoop, mFolder, Say); } yield break; }
            var limp = Get("role", "host") == "limp"; var wounds = Get("role", "host") == "wounds"; var smoke = Get("role", "host") == "smoke"; var suffering = smoke || Get("role", "host") == "suffering"; var bodies = limp || wounds || suffering || Get("role", "host") == "bodies";   // the suits that bend, with numbers and pictures, and what becomes of them at a death
            var looks = bodies || Get("role", "host") == "looks";   // photographs the player models
            var host = looks || Get("role", "host") == "host";
            Sharing.TestStuck = Get("share", "0").Contains("j");   // j: joining, let chunks stay joined that came loose on the host's PC
            Say("Test started as " + (host ? "host" : "joining player"));
            // Test settings are used for this launch only, not saved.
            mCoop.Code.ConfigFile.SaveOnConfigSet = false;
            // Whatever the player has changed. Otherwise the parts about a rule that is off would only say SKIP, and nobody would notice.
            Say(Dials.List.Values() + ". RESULT " + (Dials.List.All.Any(d => d.Changed) ? "FAIL" : "PASS"));
            // run-local.ps1 -Values: others, on purpose. In the plan and never in the player's own file, which a run that is killed would leave behind.
            var values = Get("values", "").Replace('|', '\n');
            if (values != "") Say("Values on purpose: " + (Dials.List.Load(values) ? Dials.List.Short() : "can't be read") + (Dials.List.Left.Count == 0 ? "" : ", and " + Dials.List.Left.Count + " that don't count: " + string.Join("; ", Dials.List.Left.Select(l => l.Line + ": " + l.Why)))
                + ". RESULT " + (Dials.List.Tuned > 0 && Dials.List.Left.Count == 0 ? "PASS" : "FAIL"));
            mCoop.Port.Value = int.Parse(Get("port", "27123"));
            mCoop.Code.Value = Get("code", "");
            mCoop.Address.Value = Get("address", "127.0.0.1");
            mCoop.BadConnection.Value = Get("rough", "Off");   // always the plan's, so a test never depends on the player's settings
            mCoop.Record.Value = Get("record", "0") == "1";
            mCoop.StayOut = !host && Get("stayout", "0") != "0";
            CareerTest.Others = int.Parse(Get("players", "1"));
            if (Get("breaksuits", "0") == "1") Wardrobe.SuitKey = "missing on purpose";   // the plain figures must still work
            if (Get("breakbodies", "0") == "1") BodyKit.ModelKey = "missing on purpose";   // and the stiff suits
            var late = Get("late", "0") == "1";   // host only once already in a ship
            var lobby = Get("lobby", "0") == "1";   // two PCs over Steam. The joining one is started with +connect_lobby
            var solo = Get("solo", "0") == "1";   // nobody else, and no session
            if (Get("byhand", "0") == "1") HandTest.Begin(mCoop, mFolder, mPlan.Select(p => p.Key + "=" + p.Value).ToArray());   // it hosts by itself
            else if (!late && !lobby && !solo && Get("kept", "") != "after" && Get("kept", "") != "fromhab" && Get("story", "") == "") mCoop.Connect(host, "127.0.0.1");

            yield return Menu();
            Say("Main menu");
            if (builder != "") BuilderTest.Say(Say);
            yield return Steps.Seconds(5);
            Say("Version on the menu: " + (Plugin.MenuLabel == null ? "none" : Plugin.MenuLabel.text + ", alignment " + Plugin.MenuLabel.alignment + ", shown " + Plugin.MenuLabel.isActiveAndEnabled));
            ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-0.png"));
            yield return null;
            yield return null;

            if (Get("career", "0") == "1")
            {
                var resume = Get("resume", "0") == "1"; var number = int.Parse(Get("seed", "1"));
                ChoosingTest.Old = Get("chooseold", "0") == "1";
                CareerTest.InTraining = Get("training", "0") == "1";
                yield return CareerTest.Prepare(Say);
                if (CareerTest.InTraining) { yield return TrainingTest.Run(mCoop, mFolder, Say); yield break; }
                EveningTest.On = Get("evening", "0") == "1";
                if (EveningTest.On && solo) { yield return EveningTest.Alone(mCoop, mFolder, Say); yield break; }
                if (Get("story", "") != "") { yield return StoryTest.Run(mCoop, Get("story", ""), mFolder, Say); yield break; }
                if (Get("kept", "").StartsWith("own")) { yield return OwnShipTest.Run(mCoop, Get("kept", "") == "ownblocked", mFolder, Say); yield break; }
                if (Get("kept", "") == "fromhab") { yield return FromHabTest.Run(mCoop, mFolder, Say); yield break; }
                if (Get("kept", "") != "") { yield return KeepTest.Run(mCoop, Get("kept", ""), mFolder, Say); yield break; }
                if (mPlan.ContainsKey("checks")) { while (mCoop.Checks < int.Parse(mPlan["checks"])) yield return null; yield return Steps.Seconds(2); Say("Followed the host to " + mCoop.Checks + " ships"); yield break; }
                AwayTest.On = Get("away", "0") == "1"; CareerTest.Hazards = Get("hazards", "0") == "1"; HazardTest.TornOnly = Get("torn", "0") == "1"; CrewTest.On = Get("crew", "0") == "1"; SlowTest.On = Get("slow", "0") == "1"; BoardTest.On = Get("board", "0") == "1"; LeavingTest.On = Get("leaving", "0") == "1";
            CareerTest.UiShots = Get("ui", "0") == "1";
                if (BoardTest.On) yield return MenuPictures.Front(mCoop, mFolder, Say);
                if (host) yield return CareerTest.Load(resume, number, Say);
                yield return CareerTest.Run(mCoop, host, resume, mFolder, number, Say);
                if (EveningTest.On && EveningTest.Scenes == 0) Say("EVENING: this run is over, and no scene was played. RESULT FAIL");
                yield break;
            }
            if (Get("cuts", "0") == "1") mCoop.Features.Without(FeatureId.Sharing);   // that test does its own
            var levels = new List<LevelAsset.LevelData>();
            if (lobby && host)
            {
                mCoop.HostSteam();
                while (mCoop.Session == null) yield return null;
                Say("LOBBY " + mCoop.LobbyId + ", build " + Plugin.Build.Substring(0, 8));
                while (mCoop.Session.Others().Length < int.Parse(Get("players", "1"))) yield return null;
            }
            if (host)
            {
                yield return Game.FindLevels(levels);
                Say("Free Play ships: " + levels.Count);
                if (mPlan.ContainsKey("ships")) { yield return ShareShips(levels); yield break; }
                if (solo && Get("share", "0").Contains("Q")) { yield return ColdTest.Seek(mCoop, levels, Say); yield break; }   // Q: alone, ships with a radioactive part
                if (solo && Get("share", "0").Contains("V")) { yield return ColdTest.Ships(mCoop, levels, Say); yield break; }   // V: alone, what in every Free Play ship can leak, freeze or radiate
                if (solo && Get("share", "0").Contains("E")) { yield return CutoffTest.Ships(mCoop, levels, Say); yield break; }   // E: alone, the fuel cutoffs of five Free Play ships
                if (Get("measure", "0") != "0") { ShipSize.Two = Get("twoships", "0") == "1"; ShipSize.Only = int.Parse(Get("measure", "0")) - 1 == 0 ? -1 : int.Parse(Get("measure", "0")) - 2; yield return ShipSize.Run(mCoop, levels, Say); yield break; }
                // Loads it the way the menu does: no fixed seed, so the mod has to choose one. ship=<seed> takes that ship instead, to compare two runs.
                SceneLoader.Instance.LoadScreenToggleEnabled = false;
                var chosen = levels[int.Parse(Get("level", "0"))];
                if (Get("ship", "0") != "0") { chosen.SetSeed = true; chosen.Seed = int.Parse(Get("ship", "0")); }
                else if (Get("share", "0").Contains("W") || Get("share", "0").Contains("Z") || Get("share", "0").Contains("X") || Get("share", "0").Contains("Y") || Get("share", "0").Contains("F") || Get("share", "0").Contains("H")) { chosen.SetSeed = true; chosen.Seed = int.Parse(Get("seed", "1")); }   // W compares runs, so always the same ship; Z and X need one with a working airlock, H one with canisters
                if (builder == "play") yield return BuilderTest.Play(mCoop, Say);
                else SceneLoader.Instance.TearDownAndLoadLevelAsync(chosen, new ShipPreview.OptionalCreateParams(), false);
            }
            if (!host && Get("away", "0") == "1") { yield return AwayTest.Ships(mCoop, mFolder, Say); yield break; }   // -Away with -Checks: the host changes the ship while this player isn't looking
            if (mPlan.ContainsKey("checks")) { while (mCoop.Checks < int.Parse(mPlan["checks"])) yield return null; yield return Steps.Seconds(2); yield break; }
            if (!host && Get("leaveload", "0") == "1") { yield return LeaveWhileLoading(); yield break; }
            if (!host && Get("hostleaves", "0") != "0" && Get("hostends", "0") == "0") yield return HostLeavesWhileLoading();
            if (mCoop.StayOut) { yield return StayOut(float.Parse(Get("stayout", "0"), System.Globalization.CultureInfo.InvariantCulture)); yield break; }
            while (!mCoop.ShipReady || Game.Loading) yield return null;
            var newRules = Get("newrules", "0") == "1";   // the host's rules change while nobody is connected
            if (late)
            {
                yield return Steps.Seconds(3);
                bool harm = Dials.Cutters.Allowed.On, bump = Dials.Bump.Allowed.On;
                if (newRules) { mCoop.Turn(Dials.Cutters.Allowed, harm ? 0 : 1); mCoop.Turn(Dials.Bump.Allowed, bump ? 0 : 1); }   // as in the F8 menu
                // First as if this ship couldn't be shared, then for real. That first time on another port: the stand-ins try theirs every two seconds, and
                // one that got in now would be told that the host left, and go for good.
                var ship = mCoop.Level; var port = mCoop.Port.Value;
                mCoop.Level = null; mCoop.Port.Value = port + 2;
                mCoop.Connect(true, "127.0.0.1");
                yield return Steps.Seconds(1);
                ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-0.png"));
                yield return null;
                yield return null;
                mCoop.Level = ship; mCoop.Port.Value = port;
                Say("Hosting from inside a ship");
                mCoop.Connect(true, "127.0.0.1");
                if (newRules)
                {
                    yield return Steps.Seconds(1);
                    Say("RULES changed before hosting: cutters hurt players " + harm + " then " + Dials.Cutters.Allowed.On + ", bumping " + bump + " then " + Dials.Bump.Allowed.On + ". RESULT " + (Dials.Cutters.Allowed.On == !harm && Dials.Bump.Allowed.On == !bump ? "PASS" : "FAIL"));
                }
            }
            if (Get("cuts", "0") == "1") { yield return Steps.Seconds(3); yield return CutTest.Run(mCoop, levels, mFolder, Say); yield break; }
            if (looks) { yield return Steps.Seconds(2); yield return limp ? LimpTest.Run(mCoop, mFolder, Say) : wounds ? WoundTest.Run(mCoop, mFolder, Say) : suffering ? SufferingTest.Run(mCoop, mFolder, Say, smoke) : bodies ? BodyTest.Run(mCoop, mFolder, Say) : Gallery.Run(mCoop, mFolder, Say); yield break; }
            Say("In the bay, parts checked: " + (mCoop.Result != null));
            if (Get("byhand", "0") == "1") { yield return Steps.Seconds(2); yield return HandTest.Run(mCoop, mFolder, Get("with", "") == "crew", Say); yield break; }
            if (solo && Get("share", "0").Contains("S")) { yield return SoundTest.Run(mFolder, Say); yield break; }   // S: other players' tools, recorded from known places
            if (solo && Get("share", "0") == "1") { yield return Steps.Seconds(2); yield return OurSoundTest.Run(mFolder, Say); yield break; }   // 1: our own sounds
            if (solo && Get("share", "0") == "2") { yield return Steps.Seconds(2); yield return OurBloodTest.Run(mCoop, mFolder, Say); yield break; }   // 2: blood and debris
            if (solo && Get("share", "0") == "3") { yield return Steps.Seconds(2); yield return HotSpotTest.Run(mCoop, mFolder, Say); yield break; }   // 3: where a stinger heats a suit
            if (solo && Get("share", "0") == "4") { yield return Steps.Seconds(2); yield return DyingScreenTest.Run(mCoop, mFolder, Say); yield break; }   // 4: what somebody who is dying sees and utters
            if (solo && Get("share", "0") == "5") { yield return Steps.Seconds(2); yield return BloodCostTest.Run(mCoop, mFolder, Say); yield break; }   // 5: what blood costs
            if (solo && Get("share", "0") == "9") { yield return Steps.Seconds(2); yield return HullTest.Run(mCoop, mFolder, Say); yield break; }   // 9: bodies against the real hull
            if (Get("share", "0").Contains("M")) { yield return Steps.Seconds(3); yield return SkipTest.Run(mCoop, mFolder, Say); yield break; }   // M: the key that skips dialog
            if (solo && Get("share", "0").Contains("W")) { yield return BargeTest.Run(mCoop, "alone", Say); yield break; }
            if (solo) { yield return Steps.Seconds(2); yield return PlayTest.Alone(mCoop, mFolder, Say); yield break; }
            if (Get("hostends", "0") == "1") { yield return TrainingTest.Ended(mCoop, mFolder, Say); yield break; }
            if (Get("hostleaves", "0") != "0")
            {
                yield return Steps.Seconds(2);
                ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-1.png"));
                yield return Steps.Seconds(2);
                var state = GameSession.CurrentGameState;
                Say("HOST LEFT WHILE LOADING: in time " + mLeftInTime + ", loading " + Game.Loading + ", state " + state + ". RESULT " + (mLeftInTime && !Game.Loading && state == GameSession.GameState.Gameplay ? "PASS" : "FAIL") + ". shot-1.png must show the bay, not a black screen. Session: " + mCoop.Session.State + ", " + mCoop.Session.Status);
                yield break;
            }
            var players = int.Parse(Get("players", "1"));
            while (mCoop.VisibleCount < players) yield return null;
            Say("Other players visible: " + mCoop.VisibleCount);
            if (Get("ui", "0") == "1") { yield return Steps.Seconds(2); yield return UiTest.Menu(mCoop, host, Say); if (host) mCoop.Disconnect(); yield return Steps.Seconds(1); yield break; }   // -UiShots without a career: only the F8 menu
            if (Get("fails", "0") == "1")
            {
                while (mCoop.Share == null) yield return null;
                yield return Steps.Seconds(3);
                yield return host ? FailTest.Host(mCoop, levels[int.Parse(Get("level", "0"))], Say) : FailTest.Guest(mCoop, Say);   // the host's second ship is the same one again, whole
                ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-1.png"));
                yield return Steps.Seconds(1);
                if (host) mCoop.Disconnect();
                yield return Steps.Seconds(1);
                yield break;
            }
            if (Get("share", "0") != "0")
            {
                while (mCoop.Share == null) yield return null;
                yield return Steps.Seconds(2 + float.Parse(Get("delay", "0"), System.Globalization.CultureInfo.InvariantCulture));
                ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-1.png"));
                var turns = Get("share", "0");
                if (Get("misses", "0") != "0") yield return MissTest.Run(mCoop, Get("misses", "0") == "1", Say);
                if (turns.Contains("W")) yield return BargeTest.Run(mCoop, host ? "hosting" : "joining", Say);   // W: frame times alone, hosting and joining, and what the barge costs a joining player
                if (turns.Contains("X") && !host) yield return AirTest.Refused(mCoop, Say);   // X: joining, with -Refuse: presses the host turns down are undone
                if (turns.Contains("Z")) yield return AirTest.Run(mCoop, host, int.Parse(Get("seed", "1")), Say);   // Z: fires, electricity and the air in rooms
                if (turns.Contains("Y")) yield return AirTest.Doors(mCoop, host, Say);   // Y: doors open and rooms empty on the host's PC, then the same for a joining player
                if (turns.Contains("F")) yield return ColdTest.Run(mCoop, host, Say);   // F: cold and radiation: leaks, frozen parts and clouds
                if (turns.Contains("3")) yield return LivingTest.Run(mCoop, mFolder, Say);   // 3: wounds of the living, with a stand-in that can be hurt (-Hurts)
                if (turns.Contains("7")) yield return AwayTest.Run(mCoop, mFolder, Say);   // 7: in the menu, in the shop and in another window, and a PC that hangs (-Hurts)
                if (turns.Contains("5")) yield return PastTest.Run(mCoop, mFolder, Say);   // 5: that stand-in drifts past, and the stinger follows it (-Hurts)
                if (turns.Contains("6")) yield return ReticleTest.Run(mCoop, mFolder, Say);   // 6: the same, and the reticle of each tool turns red on it (-Hurts)
                if (turns.Contains("8")) yield return GraspTest.Run(mCoop, mFolder, Say);   // 8: Z and X take hold of it, it takes hold of this player, and its dead body in the hand. Then its own hand on a hole and on a stump (-Hurts)
                if (turns.Contains("J")) yield return ViewTest.Run(mCoop, Say);   // J: whether jumps of the view are seen, and told apart from turns the player asked for
                if (turns.Contains("T")) yield return StickerTest(Say);   // T: stickers from and to the stand-in player
                if (turns.Contains("u")) UseTest.Survey(Say);   // u: list what can be used
                if (turns.Contains("x")) Say("Set off " + mCoop.Share.BlowUp() + " explosive parts");   // x: on a joining PC this must do nothing
                if (turns.Contains("a")) yield return ShareTest.Act(mCoop, int.Parse(Get("seed", "1")), Say);   // a: take things apart
                ClashTest.Swap = turns.Contains("K");   // K: as k, but the joining player grabs first. Both PCs need the same letter
                if (turns.Contains("K")) yield return ClashTest.Run(mCoop, int.Parse(Get("seed", "1")), Say);
                if (turns.Contains("k")) yield return ClashTest.Run(mCoop, int.Parse(Get("seed", "1")), Say);   // k: both players go for the same parts
                if (turns.Contains("d")) yield return DriftTest.Run(mCoop, int.Parse(Get("seed", "1")), Say);   // d: a part loose on one PC only
                if (turns.Contains("e")) yield return FeatureTest.Use(mCoop, Say);   // e: press every shared switch
                if (turns.Contains("N")) yield return host ? CutoffTest.Asked(mCoop, Say) : CutoffTest.Pulled(mCoop, Say);   // N: a guest pulls the fuel cutoffs, seen as host or as that guest
                if (turns.Contains("R")) yield return host ? ReactorTest.Take(mCoop, Say) : ReactorTest.Watch(mCoop, mFolder, Say);   // R: the reactor, on the barge before someone joins
                if (turns.Contains("h"))   // h: freeze the game, once waiting and once busy, to see what the log says about it
                {
                    System.Threading.Thread.Sleep(700);
                    yield return Steps.Seconds(1);
                    var sum = 0.0;
                    for (var until = Time.realtimeSinceStartup + 0.7f; Time.realtimeSinceStartup < until; ) sum += Math.Sqrt(sum + 1);
                    yield return Steps.Seconds(1);
                    Say("Froze twice" + (sum < 0 ? "!" : ""));
                }
                if (turns.Contains("v")) yield return FeatureTest.Throw(mCoop, Say);   // v: carry a part and let go
                if (turns.Contains("m")) yield return FeatureTest.Hear(mCoop, Say);   // m: alerts and dialog
                if (turns.Contains("U")) yield return FeatureTest.Subtitles(mCoop, mFolder, Say);   // U: the words and portraits of lines another player set off
                if (turns.Contains("z")) yield return FeatureTest.Pause(mCoop, Say);   // z: pause with others in the ship
                if (turns.Contains("t")) yield return FeatureTest.Tie(mCoop, int.Parse(Get("seed", "1")), Say);   // t: use tethers
                if (turns.Contains("q")) yield return PlayTest.Await(mCoop, Say);   // q: two real PCs: wait until the other one is at n
                if (turns.Contains("y")) yield return PlayTest.Pushed(mCoop, Say);   // y: joining, an explosion next to the player
                if (turns.Contains("i")) yield return PlayTest.Ping(mCoop, mFolder, Say);   // i: pings
                if (turns.Contains("l")) yield return PlayTest.Catch(mCoop, mFolder, Say);   // l: grapple the stand-in, then be grappled
                if (turns.Contains("P")) yield return PlayTest.Shove(mCoop, Say);   // P: float into loose parts and lean on them. Same seed: compare host and guest
                if (turns.Contains("B")) yield return PlayTest.Bump(mCoop, mFolder, Say);   // B: bump into the stand-in
                if (turns.Contains("q")) PlayTest.Dismiss(mCoop);
                if (turns.Contains("n")) yield return PlayTest.Obey(mCoop, Say);   // n: two real PCs: do what the other one's i and l ask
                if (turns.Contains("G")) yield return PlayTest.Dropout(mCoop, float.Parse(Get("gap", "15"), System.Globalization.CultureInfo.InvariantCulture), Say);   // G: the connection goes for gap= seconds. Needs rough=
                // D: nothing of its own, to record a ship as it was
                if (turns.Contains("4")) yield return DeadTest.Run(mCoop, mFolder, Say);   // 4: the dead lie in the same place for everybody
                if (builder == "save") yield return BuilderTest.Save(mFolder, Say);
                if (turns.Contains("A")) yield return MendTest.Push(mCoop, Say);   // A: push loose parts away with the grapple
                if (turns.Contains("I")) yield return MendTest.Knock(mCoop, Say);   // I: knocks on parts that are joined
                if (turns.Contains("H")) yield return MendTest.Canister(mCoop, Say);   // H: hosting, a canister is destroyed after it was scrapped
                if (turns.Contains("C")) yield return EarlyTest.Run(mCoop, mFolder, int.Parse(Get("seed", "1")), Say);   // C: joining, own cuts show at once, and loose parts are joined again
                if (turns.Contains("g")) yield return FeatureTest.Grapple(mCoop, int.Parse(Get("seed", "1")), Say);   // g: use the real grapple
                if (Get("prepare", "0") == "1") { for (var until = Time.realtimeSinceStartup + 40; !Warmup.Finished && Time.realtimeSinceStartup < until; ) yield return null; Say("Effects prepared: " + Warmup.Finished); }
                if (turns.Contains("s")) yield return BeamTest.Shoot(mCoop, int.Parse(Get("seed", "1")), Say);   // s: fire the real cutter
                if (turns.Contains("L")) yield return PlayTest.List(mCoop, mFolder, Say);   // L: the checklist
                var wait = float.Parse(Get("seconds", "20"), System.Globalization.CultureInfo.InvariantCulture);
                if (turns.Contains("b")) { yield return BeamTest.Watch(mCoop, mFolder, wait, Say); Say("SOUNDS of others' tools started: " + ToolSounds.Started); } else yield return Steps.Seconds(wait);   // b: photograph the others' beams
                if (turns.Contains("r"))   // r: leave and come back. rr: also change the ship in between, so it has to be loaded again
                {
                    Say("Leaving. " + mCoop.Share.Summary());
                    mCoop.Disconnect();
                    yield return Steps.Seconds(2);
                    if (turns.Contains("rr")) { yield return mCoop.Share.Melt(Cutting.All().First(p => mCoop.Share.GroupSize(p.Key) > 0 && mCoop.Share.GroupSize(p.Key) <= 5).Value, 0.5f); yield return Steps.Seconds(2); }
                    mCoop.Connect(false, null);
                    while (mCoop.Share == null || !mCoop.Share.Follows) yield return null;
                    Say("Back again");
                    yield return Steps.Seconds(float.Parse(Get("seconds", "20"), System.Globalization.CultureInfo.InvariantCulture));
                }
                if (turns.Contains("p")) { mCoop.Report(); yield return Steps.Seconds(5); Say("Reports: " + string.Join(", ", Directory.GetFiles(mCoop.ReportFolder).Select(x => Path.GetFileName(x) + " " + new FileInfo(x).Length).ToArray())); }   // p: report a problem
                if (turns.Contains("w")) { Say("Waiting for the host to finish"); while (mCoop.Session != null && mCoop.Session.State == Link.Connected) yield return null; }   // w: wait
                if (turns.Contains("f")) for (var i = 0; i < 80; i++) { mCoop.Share.Freeze(); yield return Steps.Seconds(0.1f); }   // f: stop everything first
                if (Get("goeson", "0") == "1") Say("The host went on while this player was gone. Following it " + (mCoop.Share != null && mCoop.Share.Follows) + ". RESULT " + (mCoop.Share != null && mCoop.Share.Follows ? "PASS" : "FAIL"));
                ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-2.png"));
                if (!host && turns.Contains("c")) yield return ShareTest.Told(mCoop);   // or it compares with where the host was later
                var file = Path.Combine(mFolder, "ship-" + (host ? "host" : "join") + ".txt");
                ShareTest.Save(mCoop, file, Say);
                Say("DOORS " + FeatureTest.Text(mCoop.Share.Switches));
                if (turns.Contains("c")) Say("COMPARE with the host: " + ShareTest.Compare(File.ReadAllLines(Path.Combine(mFolder, "ship-host.txt")), File.ReadAllLines(file)));   // c: compare
                if (!host && turns.Contains("Z")) yield return AirTest.Alone(mCoop, Say);
                if (host) mCoop.Disconnect();
                yield return Steps.Seconds(1);
                yield break;
            }
            if (Get("levelme", "0") == "1") { yield return LevelTest.Run(mFolder, Say); yield break; }

            var seconds = float.Parse(Get("seconds", "20"), System.Globalization.CultureInfo.InvariantCulture);
            var frames = 0;
            var start = Time.realtimeSinceStartup;
            var shots = 0;
            while (Time.realtimeSinceStartup - start < seconds)
            {
                if (shots < 3 && Time.realtimeSinceStartup - start > (shots + 0.5f) * seconds / 3)
                    ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-" + ++shots + ".png"));
                frames++;
                yield return null;
            }
            if (Get("rejoin", "0") == "1")
            {
                var visit = mCoop.Visit; bool harm = Dials.Cutters.Allowed.On, bump = Dials.Bump.Allowed.On; var told = false;
                var news = "The host changed the rules: friendly fire " + (harm ? "off" : "on") + ", bump into players " + (bump ? "off" : "on") + ".";   // only what the stand-in changes with newrules=1
                mCoop.Disconnect();
                yield return Steps.Seconds(3);
                mCoop.Connect(false, null);
                var since = Time.realtimeSinceStartup;
                while (mCoop.VisibleCount < players) { if (Time.realtimeSinceStartup - since > 20) throw new TimeoutException("Rejoining"); told |= mCoop.Telling(news); yield return null; }
                for (var until = Time.realtimeSinceStartup + 3; Time.realtimeSinceStartup < until; ) { told |= mCoop.Telling(news); yield return null; }
                if (newRules) Say("RULES changed while this player was gone: cutters hurt players " + harm + " then " + Dials.Cutters.Allowed.On + ", bumping " + bump + " then " + Dials.Bump.Allowed.On + ", told that and nothing else " + told + ". RESULT " + (told && Dials.Cutters.Allowed.On == !harm && Dials.Bump.Allowed.On == !bump ? "PASS" : "FAIL"));
                Say("Rejoined the same ship after " + (Time.realtimeSinceStartup - since - 3).ToString("F1") + " s without loading: " + (visit == mCoop.Visit && mCoop.ShipReady && !Game.Loading) + ", checked: " + mCoop.Result);
            }
            if (Get("tomenu", "0") == "1")
            {
                yield return MenuTest.Run(mCoop, Get("rejoin", "0") != "1", mFolder, Say);   // the stand-in waits for them only once, and rejoining was that
                if (Get("rejoin", "0") == "1") yield break;
            }
            Say("Still visible: " + mCoop.VisibleCount + ", " + (frames / seconds).ToString("F0") + " frames/s" + (Get("leave", "0") == "0" ? "" : ", of " + players + " one has left. RESULT " + (mCoop.VisibleCount == players - 1 ? "PASS" : "FAIL")));
            mCoop.PanelOpen = true;
            yield return Steps.Seconds(1);
            ScreenCapture.CaptureScreenshot(Path.Combine(mFolder, "shot-4.png"));
            yield return Steps.Seconds(1);
            mPressDisconnect = true;
            yield return Steps.Seconds(2);
            Say("Disconnected from the panel, visible: " + mCoop.VisibleCount);
        }
    }
}
