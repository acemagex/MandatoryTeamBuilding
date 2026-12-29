// Which ship this PC is in, and how it gets into the host's. What a guest does next is decided in Core\Following.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed class ShipFlow
    {
        readonly Coop mCoop;
        public readonly Cover Cover;

        public LevelInfo Level;          // the ship that the session is about: the host's, or one that this player could share
        public Ship Here;                // the one this PC is in, or null
        public string Stuck = "";        // joining: why they aren't in the host's ship (Level), when only they can change it
        public int Checks;               // for tests: ships compared so far
        public bool StayOut;             // for tests: don't follow the host into the ship yet

        readonly Early mEarly = new Early();   // changes that came while this player isn't in the ship
        ShipParts mHosts;                // joining: the parts of the host's ship
        ShipPreview mOurs;               // joining: the copy of the host's ship that is being loaded
        int mOursVisit;                  // and that ship's number. The host may be in the next one by the time it comes
        bool mAgain;                     // joining: our copy was changed while we were on our own, so it has to be loaded again
        readonly Queue<float> mReloads = new Queue<float>();   // when that was because of a change that never came
        Steps mLoad;
        int mTried, mToldCareer, mToldWay;   // the last: the host's ship for which this player was told how to get there
        float mMenuSince = -1, mAskedAt = -1;   // the last: when the host was asked to tell all about a ship that this player has been in before
        float mHostsShipAt;                     // when the host last told which ship they are in
        List<LevelAsset.LevelData> mKnown = new List<LevelAsset.LevelData>();

        const string OnTheWay = "Loading the host's ship...";
        internal static string JoinAgain => CoopScreens.Works ? CoopWords.JoinAgain(Game.NoCareerYet) : CoopWords.ByF8;
        const float Patience = 15;       // seconds for the host's answer

        public ShipFlow(Coop coop) { mCoop = coop; Cover = new Cover(coop); }

        public int Visit { get { return Here == null ? 0 : Here.Visit; } }   // which shared ship this PC has loaded, or 0
        public bool Ready { get { return Here != null && Here.Ready; } }
        public bool Loading { get { return mLoad != null; } }
        public bool Fetching { get { return mAgain || mLoad != null; } }   // joining: the host's ship is on its way, or has to be loaded again
        public bool Astray => Level != null && Stuck != "" && !Fetching;                         // joining: out of the host's ship, until this player does something about it
        public int KeptEarly { get { return mEarly.Count; } }

        Session Session { get { return mCoop.Session; } }
        Features Features { get { return mCoop.Features; } }
        Sharing Share { get { return mCoop.Share; } }
        Journal Log { get { return mCoop.Log; } }
        string Note { get { return mCoop.Note; } set { mCoop.Note = value; } }
        void Tell(string text, float seconds = 7) { mCoop.Tell(text, seconds); }

        // ---- A session begins and ends

        public void Begin(bool host)
        {
            mTried = 0; Stuck = ""; mAskedAt = -1; mToldWay = 0;
            Campaign.Heard.Anew();
            // A host shares the ship they're already in. Someone joining keeps theirs only if it came from a host.
            if (!host && Here != null && Here.Own) { Forget(); Dials.List.Apart(true); }   // they are still in it until the host's comes
        }

        // After Session = null, so nothing here can be sent any more.
        public void Disconnected()
        {
            mHosts = null; Stuck = "";
            if (Here != null) Here.Result = null;
            if (Level == null || Level.Visit != Visit) Forget();   // otherwise remember it, to host or rejoin without loading it again
            mLoad = null;
            mEarly.Clear();
            Decide();
        }

        public void HostGone() { mEarly.Clear(); Campaign.Heard.Broken(); }

        void Forget() { StopSharing(); Level = null; Here = null; Dials.List.Mine(); }   // only without a session

        // ---- What the others say

        public void Receive(Inbox on)
        {
            on.Receive(Messages.Level, (frame, level) => HostsShip(level));
            on.Receive(Messages.LeftBay, frame => HostLeftBay());
            on.Receive(Messages.ShipParts, (frame, parts) => { mHosts = parts; Compare(); });
        }

        // Hosting: the ship and all that has happened to it, for someone who has just come.
        public void Welcome(int player)
        {
            if (Level == null) return;
            Session.SendTo(player, Msg.Level, Level.ToBytes());
            if (Here != null && Here.Parts != null && Share != null) Session.SendTo(player, Msg.ShipParts, Here.Parts.ToBytes());
            Features.Do(FeatureId.Sharing, f => ((SharingFeature)f).Tell(player));
        }

        public void Change(Frame frame)
        {
            // News of the host's next ship can come while this player still follows in the last one. That is kept.
            if (Share != null && (Session.IsHost || (Share.Follows && (Level == null || Level.Visit == Visit)))) Share.Receive(frame);
            else if (!Session.IsHost && Level != null && Features.May(FeatureId.Sharing, Level.Visit)) mEarly.Keep(frame);
        }

        void HostsShip(LevelInfo level)
        {
            mHosts = null;    // their list comes after this, if they share the ship. With the one from before, this player would follow a host who doesn't answer
            mEarly.Clear();   // the whole story comes after this. What came before is in it, and its first change isn't the ship's first
            mHostsShipAt = Time.realtimeSinceStartup;
            mAskedAt = -1;
            if (Level != null && Level.Visit == level.Visit)   // rejoining, or it came twice when joining just as a ship loads
            {
                if (Visit != level.Visit && mLoad == null) { mTried = 0; Stuck = ""; }   // not in it, and its whole history comes now: the way back in is open
                if (Share == null || Share.Follows || !Share.Changed || mCoop.HostIsWithout(FeatureId.Sharing)) return;   // the last: they keep what they did in their own copy
                var wasAgain = mAgain;            // it is told already
                mAgain = true; mTried = 0; Stuck = "";
                if (!wasAgain) Tell("The ship changed while you were on your own. Loading the host's again.");
            }
            Level = level; Stuck = "";
            Log.LogInfo("Host is in ship " + Level.Ship + ", layout " + Level.Layout.Length + " bytes");
        }

        // Joining: this copy has missed a change, and asking for it didn't help. False: loading the ship has mended that twice in the last hour, so
        // there is something wrong that it doesn't mend.
        public int Reloads => mReloads.Count;
        public bool LoadAgain()
        {
            while (mReloads.Count > 0 && Time.realtimeSinceStartup - mReloads.Peek() > 3600) mReloads.Dequeue();
            if (mReloads.Count >= 2) return false;
            mReloads.Enqueue(Time.realtimeSinceStartup);
            mAgain = true; mTried = 0; Stuck = "";
            Log.LogWarning("Loading the host's ship again");
            Tell("Your ship got out of step with the host's. Loading it again.");
            return true;
        }

        // Joining, in the Hab of a career of their own, where READY on the job board is their yes: whether the host's ship can be loaded from there.
        // If not, they are told why. When it is loaded is decided in Follow.
        public bool MayCome()
        {
            var level = Level;
            if (level == null) return true;   // the host has none yet. Whether this player can go into it is seen when there is one
            var why = level.Career ? WhyNot(level) : null;
            if (why != null) { Tell(why, 12); return false; }
            if (level.Visit != mTried || Asked) return true;
            // They have been in it and left, or it couldn't be loaded. What happened there meanwhile went past them, so the host has to tell all of it
            // once more. The answer begins with the ship itself (HostsShip).
            if (mCoop.HostIsWithout(FeatureId.Sharing, level.Visit)) { mTried = 0; Stuck = ""; return true; }
            Log.LogInfo("Asking the host for their ship once more");
            mAskedAt = Time.realtimeSinceStartup;
            Session.Send(Msg.Again, new Again { Visit = level.Visit, From = -1 }.ToBytes());
            return true;
        }

        // The host tells of the crew every 2 s, and of their ship at once. Longer than this: their PC does without the crew on the job board.
        bool CrewSoon => HabCrew.Unheard && Time.realtimeSinceStartup - mHostsShipAt < 5;

        bool Asked => mAskedAt >= 0 && Time.realtimeSinceStartup - mAskedAt < Patience;

        // Whether the way from this player's own career into the host's ship is open. In every frame of the job board, so nothing is told.
        public bool CanCome => Level == null || !Level.Career || WhyNot(Level) == null;

        void HostLeftBay()
        {
            Level = null; Stuck = "";
            Decide();   // whoever is still in the ship can carry on in their own copy
            Note = "The host left the bay.";
            Tell("The host left the bay." + (HabCrew.AtHome && !HabCrew.Comes ? "" : " You'll follow when they start another ship."), 10);
        }

        public Frame[] TakeEarly() { return mEarly.Take(); }

        // ---- Sharing it

        void StopSharing() { Features.End(FeatureId.Sharing); mAgain = false; }

        // hosts: the parts of the host whose ship this is, or null when this PC decides.
        void StartSharing(Part[] hosts)
        {
            if (Share != null && Share.Log.Visit == Visit && hosts != null) Features.Do(FeatureId.Sharing, f => ((SharingFeature)f).Again());
            else
            {
                StopSharing();
                ((SharingFeature)Features[FeatureId.Sharing]).Hosts = hosts;
                Features.Begin(FeatureId.Sharing, Visit);
            }
            mCoop.Obey();
        }

        // From here on this PC decides about the ship for itself.
        public void Decide() { Features.Do(FeatureId.Sharing, f => Share.Decide()); }

        // ---- The game loads a ship

        public static void Patch(PatchSet patches) { patches.Add(typeof(SceneLoader), "TearDownAndLoadLevelWithShipPreviewAsync_Internal", before: "BeforeShip"); }

        // Runs once the game has decided what is in a ship, just before it loads the bay.
        public static void BeforeShip(LevelAsset.LevelData __0, ShipPreview __1, bool __3)
        {
            var coop = Coop.Instance;
            if (coop == null) return;
            try { coop.Flow.OnShip(__0, __1, __3); }
            catch (Exception e)
            {
                coop.Log.LogError("This ship can't be shared: " + e);
                try { coop.Flow.LeaveBay(); } catch (Exception also) { coop.Log.LogError(also); }
                if (coop.Session != null) coop.Tell("This ship isn't shared, because of an error.", 15);
            }
        }

        void OnShip(LevelAsset.LevelData data, ShipPreview ship, bool habStart)
        {
            Fuse.Ships++;   // also one that isn't shared is a next ship
            var was = Visit; var again = mAgain;   // before StopSharing clears it
            StopSharing();
            var career = data.SessionType == GameSession.SessionType.Career;
            Here = null;
            mCoop.ForgetPositions();
            if (Session != null && !Session.IsHost && Session.State == Link.Failed && mLoad == null) mCoop.Disconnect();   // nobody to follow any more: this ship is theirs
            if (Session != null && !Session.IsHost)
            {
                var ours = ship != null && ReferenceEquals(ship, mOurs);
                mOurs = null;
                if (!ours)
                {
                    var left = Left(was, again);
                    // Without a ship it is their own Hab, which can come before the news that the host has left the bay. Then nothing is wrong.
                    var board = HabCrew.Able && career && !Training.In(data.SessionType);
                    Tell("This ship is only yours: it isn't shared." + (board ? " To go along with the host, get ready on the job board in the Hab." : left && ship != null ? JoinAgain : " Go to the main menu to follow the host."), 12);
                    mToldWay = Level == null ? 0 : Level.Visit;
                }
                if (ours && mOursVisit == was) Campaign.SameShip();
                Here = new Ship(ours ? mOursVisit : 0, !ours);
                Dials.List.Apart(!ours);
                return;
            }
            if (Training.In(data.SessionType))
            {
                if (Session != null) mCoop.EndHosting();
                LeaveBay();
                return;
            }
            // Also without a session, so that hosting later can still share this ship.
            var saved = false; byte[] layout = null;
            if (ship != null && career && Features.MayNext(FeatureId.Pay) && Campaign.CantJoin() == null) layout = Campaign.Pack(ship, out saved);
            else if (ship != null && data.SessionType == GameSession.SessionType.FreeMode && data.StartingShipRef != null) layout = Game.WriteLayout(ship);
            if (layout == null)
            {
                LeaveBay();
                if (Session != null && career && ship == null) { Note = "Choose a ship in the Hab. The others follow when you start the shift."; Tell(Note, 12); }
                else if (Session != null && career && !Features.MayNext(FeatureId.Pay)) { Note = "The career isn't shared until you restart the game."; Tell("This ship isn't shared: your career can't be until you restart the game, because of an error.", 12); }
                else if (Session != null) { Note = "Only career and Free Play ships are shared."; Tell("This ship won't be shared. Only career and Free Play ships are.", 12); }
                return;
            }
            Level = new LevelInfo
            {
                Visit = BitConverter.ToInt32(Login.Random(4), 0) | 1, Ship = career ? LevelInfo.NoShip : data.StartingShipRef.AssetGUID, Career = career, Saved = saved,
                Title = data.LevelDisplayName ?? "", HabStart = habStart, Layout = layout
            };
            Dials.List.Mine();   // a ship of one's own, or as the host
            Here = new Ship(Level.Visit, true);
            Note = "";
            if (Session == null) return;
            Log.LogInfo("Sharing " + (career ? "career " : "") + "ship " + Level.Ship + ", seed " + ship.Seed + ", layout " + Level.Layout.Length + " bytes");
            Session.Send(Msg.Level, Level.ToBytes());
        }

        void LeaveBay()
        {
            if (Session == null) Forget();
            else if (Session.IsHost && Level != null) { Level = null; Session.Send(Msg.LeftBay, null); }
            else if (!Session.IsHost) { Left(Visit, mAgain); Dials.List.Apart(false); }
            StopSharing();
            Here = null;
            mCoop.ForgetPositions();
        }

        // Joining: whoever leaves the host's ship has tried it. Loading it again would bring it back without what happened before, so the
        // host's next change wouldn't fit. A new connection brings the whole history.
        bool Left(int was, bool again)
        {
            if (Level == null || !Following.Left(Level.Visit, was, mTried, again)) return false;
            mTried = Level.Visit;
            if (Stuck == "") Stuck = "You're not in the host's ship any more." + JoinAgain;
            return true;
        }

        void RunLoad()
        {
            try { if (mLoad.Run()) return; }
            catch (Exception e) { Log.LogError("Couldn't load the host's ship: " + e); GiveUp("The host's ship couldn't be loaded, because of an error."); }
            mLoad = null;
            if (Note == OnTheWay) Note = "";   // and nothing that was said meanwhile
        }

        void GiveUp(string why, bool forGood = false)
        {
            mOurs = null;
            Stuck = why + (forGood ? "" : HabCrew.AtHome ? " Get ready on the job board to try again." : JoinAgain);
            Tell(Stuck, 15);
            HabCrew.StayHome();
        }

        IEnumerator Load(LevelInfo level)
        {
            LevelAsset.LevelData match = default;
            if (!level.Career)
            {
                var found = new List<LevelAsset.LevelData>();
                if (Game.Scene == SceneLoader.SceneType.FrontEnd || mKnown.Count == 0) { yield return Game.FindLevels(found); mKnown = found; }
                var matches = mKnown.Where(l => l.StartingShipRef.AssetGUID == level.Ship).ToArray();
                if (matches.Length == 0) { Log.LogWarning("There is no ship type " + level.Ship + " here"); GiveUp("This PC doesn't have the host's ship type.", true); yield break; }
                match = matches[0];
                if (MovedOn(level)) yield break;
            }
            Task<ShipPreview> reading = null;
            try { reading = Read(level); } catch (Exception e) { Log.LogError("The host's ship can't be unpacked: " + e); }
            while (reading != null && !reading.IsCompleted) yield return null;
            if (reading == null || reading.IsFaulted || reading.Result == null)
            {
                if (reading != null) Log.LogError("The host's ship can't be read: " + reading.Exception);
                GiveUp("Couldn't read the host's ship.");
                yield break;
            }
            if (MovedOn(level)) yield break;
            if (Session.State != Link.Connected) { mTried = 0; yield break; }   // the host left meanwhile
            Campaign.ChargeFees();   // from the Hab, if they haven't seen them yet
            Game.LeavePause(Log, "the host's ship is loaded");
            Cover.Begin();
            mOurs = reading.Result; mOursVisit = level.Visit;
            if (level.Career)
            {
                Campaign.Theirs(reading.Result);   // in this player's own career
                SceneLoader.Instance.TearDownAndLoadLevelRefWithShipPreviewAsync(Main.Instance.MainSettings.CareerLevelSettings.CareerLevelAssetRef, reading.Result, level.HabStart, false);
            }
            else SceneLoader.Instance.TearDownAndLoadLevelWithShipPreviewAsync(match, reading.Result, level.HabStart);
            while (Cover.On) yield return null;
        }

        bool MovedOn(LevelInfo level) { return Level == null || Level.Visit != level.Visit; }

        static Task<ShipPreview> Read(LevelInfo level)
        {
            if (!level.Career) return ShipPreview.CreateFromStreamAsync(new LynxBinaryReader(new MemoryStream(level.Layout)));
            var bytes = LevelInfo.Unzip(level.Layout);
            if (!level.Saved) return ShipPreview.CreateFromStreamAsync(new LynxBinaryReader(new MemoryStream(bytes)));
            // The game reads a half-finished ship from its file again while it is built, so it needs one. Not among the saves.
            var folder = Path.Combine(Application.persistentDataPath, "Ship Co-op host ship");
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.GetFiles(folder, "*.ship")) try { File.Delete(old); } catch (IOException) { }
            var file = Path.Combine(folder, level.Visit.ToString("x8") + ".ship");
            File.WriteAllBytes(file, bytes);
            return ShipPreview.CreateFromFileAsync(file, false);
        }

        // Every frame, also alone: whoever joins after a while in the menu is loaded at once.
        public void Watch()
        {
            mMenuSince = Game.AtMainMenu ? (mMenuSince < 0 ? Time.realtimeSinceStartup : mMenuSince) : -1;
            var ship = Here;
            if (ship == null) { if (mMenuSince >= 0) Dials.List.Apart(false); return; }
            if (Game.Loading) ship.SawLoading = true;
            if (ship.SawLoading && Game.AtMainMenu) { if (ship.Visit != 0) LeaveBay(); else Here = null; return; }
            if (ship.Visit == 0 || ship.Ready) return;
            var state = Game.ShipState();
            if (state == ShipSpawnSystem.EState.Spawning) ship.SawSpawning = true;
            if (!ship.SawSpawning || state != ShipSpawnSystem.EState.Spawned) return;
            ship.Ready = true;
            try { Log.LogInfo("Timing " + Timing.WatchStages() + " stages of every frame"); } catch (Exception e) { Log.LogWarning("The stages of a frame won't be timed: " + e.Message); }
            ship.Parts = new ShipParts { Visit = ship.Visit, Parts = Game.ShipParts() };
            Log.LogInfo("Ship ready, " + ship.Parts.Parts.Length + " parts");
            if (Level != null && Level.Visit == Visit && (Session == null || Session.IsHost)) StartSharing(null);
            if (Session == null) return;
            // Whoever gets the list follows this PC, so without sharing it stays here: guests then play on in their own copy.
            if (!Session.IsHost) Compare(); else if (Share != null) Session.Send(Msg.ShipParts, ship.Parts.ToBytes());
        }

        void Compare()
        {
            if (mAgain || Here == null || Here.Parts == null || mHosts == null || Here.Visit != mHosts.Visit) return;
            if (Level == null || Level.Visit != Visit) return;   // the host has left it, or moved on, during the load: nobody would answer
            var result = Here.Result = ShipResult.Compare(mHosts, Here.Parts);
            Checks++;
            Log.LogInfo("Ship check: " + result);
            if (Session.State != Link.Connected) return;   // the host left while we were loading, and that message matters more
            if (result.Match) StartSharing(mHosts.Parts);
            if (result.Match) Tell("You have the same ship as the host. " + (Share != null && Share.Follows ? "Cuts and moved parts are shared." : "Cuts and moved parts aren't shared."));
            else Tell("Your ship is different from the host's. Leave and join again.", 15);
            Session.Send(Msg.ShipResult, result.ToBytes());
        }

        // ---- Following the host

        // Every frame, joining: into the ship that the host is in. What to do next is decided in Core\Following.cs.
        public void Follow()
        {
            if (mLoad != null) { RunLoad(); return; }
            var level = Level;
            if (level == null) return;
            // The game is asked about their career only when it matters, and not in every frame in the ship.
            var why = level.Career && level.Visit != mTried && (level.Visit != Visit || mAgain) && !Game.Loading ? WhyNot(level) : null;
            var home = HabCrew.AtHome; var told = Campaign.Heard.About(level.Visit, out var working);
            switch (Following.Decide(new Whereabouts
            {
                Connected = Session.State == Link.Connected, Moving = Game.Loading || Game.Starting || Cover.On, StayOut = StayOut,
                Host = level.Visit, Career = level.Career, Here = Visit, Ready = Ready, Again = mAgain, Tried = mTried,
                AtMenu = Game.AtMainMenu, MenuFor = mMenuSince < 0 ? -1 : Time.realtimeSinceStartup - mMenuSince,
                Pay = GameSession.CurrentGameState == GameSession.GameState.GameComplete, LastLife = RunsOn.LastLife,
                // The last: what they do in a shift that began without the host, or in a copy that was never shared, is only paid at its end. In a shift of the host's their pay is kept.
                OwnShift = Campaign.InCareer && Campaign.AtWork && (mCoop.HostIsWithout(FeatureId.Pay) || mCoop.HostIsWithout(FeatureId.Sharing) || (Campaign.AnySalvaged && (Keeping.Own(Visit) || (Ready && Share == null && Keeping.Number(Visit) < 0)))),
                KnowsShips = mKnown.Count > 0, InCareer = Campaign.InCareer, CanJoin = why == null,
                OwnHab = home, CrewSoon = CrewSoon, Comes = HabCrew.Comes, Asked = Asked,
                Begun = home && Following.Begun(HabCrew.Now != null, HabCrew.Now != null && HabCrew.Now.Round != 0, told, working, level.HabStart, mCoop.HostIsWithout(FeatureId.Pay, level.Visit) || mCoop.HostIsWithout(FeatureId.Sharing, level.Visit))
            }))
            {
                case NextStep.AskForMenu: TellWay("The host is in a ship. Go to the main menu to join."); break;
                case NextStep.AskForReady: TellWay("The host is in a ship. Get ready on the job board to go along."); break;
                case NextStep.OpenMenu: SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false); mMenuSince = -1; break;
                case NextStep.SayStuck:
                    if (HabCrew.Comes) { Stuck = "The host's PC didn't send their ship. Get ready on the job board to try again."; Tell(Stuck, 15); HabCrew.StayHome(); }
                    if (Stuck != "") Note = Stuck;   // again and again, so that nothing else takes its place
                    break;
                case NextStep.FinishFirst: TellWay("The host is in another ship. You'll follow when you end your shift."); break;
                case NextStep.SayWhyNot:
                    if (mToldCareer != level.Visit || HabCrew.Comes) { mToldCareer = level.Visit; Tell(why, 15); }
                    HabCrew.StayHome();
                    Note = why;
                    break;
                case NextStep.Load:
                    mTried = level.Visit; Stuck = "";
                    mCoop.Untell("The host is playing their career"); mCoop.Untell("The host is in a ship");   // no longer true: they are on their way
                    Log.LogInfo("Loading the host's ship");
                    Note = OnTheWay;
                    mLoad = new Steps(Load(level));
                    break;
            }
        }

        // What this player can do to get to the host. Said once for each ship of the host, and in F8 for as long as it is so.
        // Not while the parts of a shared ship are still coming: then they follow by themselves in a moment.
        void TellWay(string text)
        {
            Note = text;
            if (mToldWay == Level.Visit || (Visit != 0 && !Ready)) return;
            mToldWay = Level.Visit;
            Tell(text, 12);
        }

        // Why this player can't go into the host's career, or null.
        string WhyNot(LevelInfo level) { return Features.May(FeatureId.Pay, level.Visit) ? Campaign.CantJoin() : "The host is playing their career, which doesn't work on this PC because of an error."; }
    }
}
