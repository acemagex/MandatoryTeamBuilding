// The host's ships on every guest's job board (docs\design\host-board.md): the game's own cards, filled with the ships that are on the
// host's board. They are only looked at. Picking one is a vote (HabCrew.cs).
//
// None of them may get into this player's career. The game saves a career from the lists in its profile, never from the cards, so only
// the cards get them. For the same reason the player's own ships are back as soon as the game fills its board again.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BBI.Unity.Game;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ShipCoop
{
    static class ShipBoard
    {
        static Coop Coop { get { return ShipCoop.Coop.Instance; } }
        static bool Hosting { get { return Coop.Session != null && Coop.Session.IsHost; } }

        static class Its   // filled in by Patch
        {
            public static readonly Private<JobBoardScreenController, int> Index = new Private<JobBoardScreenController, int>("mShipCardIndex"), Count = new Private<JobBoardScreenController, int>("mCurrentlyAvailableShips");
            public static readonly Private<JobBoardScreenController, List<ShipCardController>> Cards = new Private<JobBoardScreenController, List<ShipCardController>>("m_AvailableShipsCardControllers");
            public static readonly Private<JobBoardScreenController, ShipCardController> InBay = new Private<JobBoardScreenController, ShipCardController>("m_CurrentShipCardController"), Selected = new Private<JobBoardScreenController, ShipCardController>("mCurrentlySelectedShip");
            public static readonly Private<JobBoardScreenController, List<ModulePropertyAsset>> Ghosts = new Private<JobBoardScreenController, List<ModulePropertyAsset>>("m_GhostShipModuleProperties");
            public static readonly Private<JobBoardScreenController, Transform> Parent = new Private<JobBoardScreenController, Transform>("m_ShipCardParent");
            public static readonly Private<JobBoardScreenController, GameObject> Updated = new Private<JobBoardScreenController, GameObject>("m_UpdatedBoardDisplayContainer"), Until = new Private<JobBoardScreenController, GameObject>("m_RefreshCounterDisplayContainer");
            public static readonly Private<JobBoardScreenController, GameObject> Button = new Private<JobBoardScreenController, GameObject>("mSelectShipButtonParent");
            public static readonly Private<ShipCardController, GameObject> CardButton = new Private<ShipCardController, GameObject>("m_SelectShipButton");
            public static readonly Private<ShipCardController, TextMeshProUGUI> NewShip = new Private<ShipCardController, TextMeshProUGUI>("m_NewShipHeaderText");
            public static readonly Private<ShipCardController, ShipPreview> Ship = new Private<ShipCardController, ShipPreview>("<ShipPreview>k__BackingField");
        }

        // What ShowJobBoard calls. The build looks whether they exist.
        static readonly MethodInfo sCurrent = AccessTools.Method(typeof(JobBoardScreenController), "DisplayCurrentShip"), sEmpty = AccessTools.Method(typeof(JobBoardScreenController), "ShowEmptyBay"),
            sNoStory = AccessTools.Method(typeof(JobBoardScreenController), "DisableExcessIndustrialActionCards"), sAdd = AccessTools.Method(typeof(JobBoardScreenController), "AddCard"),
            sNoMore = AccessTools.Method(typeof(JobBoardScreenController), "DisableExcessCardControllers"), sHowMany = AccessTools.Method(typeof(JobBoardScreenController), "DisplayShipCountInfo");

        // All of it or nothing: without the lock, a host's ship could be claimed, and the game sells the player's own for it.
        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(JobBoardScreenController), "SetupCurrentlySelectedShipForSpawn", before: "BeforeTaken");
            patches.Add(typeof(JobBoardScreenController), "ClaimNewShipButtonClicked", before: "BeforeClaim");
            patches.Add(typeof(JobBoardScreenController), "ShowJobBoard", before: "BeforeShow");
        }

        public static void Update()
        {
            if (Hosting) Lead();
            if (Coop.Session == null) sTold = null;
            if (Coop.Session == null || Coop.Session.State == Link.Failed || Hosting) { sSaid = null; if (sBoard != null) { sBoard = null; sStale = true; } sBroken = false; }
            if (Wanted != sWanted) { sWanted = !sWanted; sStale = true; }
            if (sStale && !Game.Loading && (Campaign.InHab || !sWanted) && Read()) { sStale = false; Refresh(); }
            Labels();
        }

        // Nobody asks for Update after this, so a ship that is being read right now stays with the game.
        public static void LetGo()
        {
            sBoard = sSaid = null; sPacked.Clear();
            try { if (Hosting) Say(new HostBoard { Career = InCareer }); }   // they see their own ships again, and still can't claim one
            finally
            {
                sTold = null;
                try { Refresh(); sSeen = null; }   // if that fails, the cards may still have the host's ships. So those stay known (BeforeTaken)
                finally { sOurs = sWanted = sStale = sBroken = false; }
            }
        }

        // ---- The host

        static readonly Dictionary<ShipPreview, byte[]> sPacked = new Dictionary<ShipPreview, byte[]>();
        static HostBoard sTold;   // null: nothing yet. Until they hear something, the others take it that the host is in a career (Claims)
        static float sNextLook;

        static bool InCareer { get { return Campaign.InCareer && !Game.AtMainMenu; } }

        // Looked at once a second; the others hear of it when it has changed.
        static void Lead()
        {
            if (Time.realtimeSinceStartup < sNextLook || !Coop.OtherIds().Any()) return;
            sNextLook = Time.realtimeSinceStartup + 1;
            var career = InCareer;
            if (Game.Loading) { if (career && (sTold == null || !sTold.Career)) Say(new HostBoard { Career = true }); }   // before the ships are there, so that nobody claims one meanwhile
            else if (!career || !HabCrew.Able) { sPacked.Clear(); Say(new HostBoard { Career = career }); }   // there is nothing to vote for, so everyone sees their own
            else if (HabCrew.OnTheBoard != null) Say(Mine(HabCrew.OnTheBoard));   // at work it stays as it was
            else if (sTold == null || !sTold.Career) Say(new HostBoard { Career = true });   // at work since they began to host: the ships come once they are in the Hab
        }

        static HostBoard Mine(KeyValuePair<ShipPreview, Listed>[] board)
        {
            var bay = ModuleService.Instance;
            var here = bay == null || bay.NextShipPreview != null ? null : bay.CurrentShipPreview;
            if (here != null && !(here.IsManifestValid && here.ConstructionAsset.Data.IsContinueable)) here = null;   // as DisplayCurrentShip decides it
            var ships = here == null ? board : new[] { new KeyValuePair<ShipPreview, Listed>(here, Listed.InBay) }.Concat(board).ToArray();
            var all = new List<BoardShip>();
            foreach (var ship in ships)
            {
                var one = new BoardShip { Key = HabCrew.KeyOf(ship.Key), As = ship.Value, Layout = Packed(ship.Key) };
                if (all.Count < HostBoard.Most && all.All(s => s.Key != one.Key) && (one.Layout.Length > 0 || one.As == Listed.InBay)) all.Add(one);
            }
            foreach (var gone in sPacked.Keys.Except(ships.Select(s => s.Key)).ToArray()) sPacked.Remove(gone);
            return new HostBoard { Career = true, There = true, Rank = Math.Max(0, Math.Min(PlayerProfileService.Instance.Profile.CurrentCertificationRank, HostBoard.MaxRank)), Ships = all.ToArray() };
        }

        static void Say(HostBoard board)
        {
            if (sTold != null && board.Same(sTold)) return;
            sTold = board;
            var bytes = board.ToBytes();
            Coop.Log.LogInfo(board.There ? "Job board: telling the others of " + board.Ships.Length + " ships, " + bytes.Length + " bytes" : "Job board: the others see their own ships" + (board.Career ? ", and can't claim one" : ""));
            Coop.Session.Send(Msg.Board, bytes);
        }

        // While nobody was there, nothing was said. Then the next look says it.
        public static void Joined(int player) { if (Hosting && sTold != null && sTold.Career == InCareer) Coop.Session.SendTo(player, Msg.Board, sTold.ToBytes()); }

        static byte[] Packed(ShipPreview ship)
        {
            byte[] had;
            if (sPacked.TryGetValue(ship, out had)) return had;
            try
            {
                had = LevelInfo.Zip(Game.WriteLayout(ship));
                if (had.Length > HostBoard.MaxShip) throw new InvalidDataException("it has " + had.Length + " bytes");
            }
            catch (Exception e) { had = new byte[0]; Coop.Log.LogWarning("Job board: the others can't be shown " + ship.ShipName + ": " + e); }
            return sPacked[ship] = had;
        }

        // ---- A guest

        sealed class One
        {
            public BoardShip Ship;
            public Task<ShipPreview> Reading;
            public ShipPreview Preview;
            public bool Bad;
            public bool Done { get { return Bad || Preview != null; } }
        }

        static HostBoard sSaid;                                              // what the host said last; null: nothing yet
        static HostBoard sBoard;                                             // the same if it has ships to show, or else null
        static readonly Dictionary<int, One> sShips = new Dictionary<int, One>();
        static JobBoardScreenController sSeen;                               // the screen, once it was opened in this stay in the Hab
        static bool sOurs, sWanted, sStale, sBroken;

        // The cards on this PC's job board are the host's.
        public static bool Shown { get { return sOurs && sSeen != null; } }
        // For Choosing.cs: the host's last word, and whether their ships can come on this board at all.
        public static HostBoard Said { get { return Coop.HostIsWithout(FeatureId.ShipBoard) ? null : sSaid; } }
        public static bool Coming { get { return Coop.Features.IsOn(FeatureId.ShipBoard) && !sBroken && HabCrew.Able && !Coop.HostIsWithout(FeatureId.ShipBoard); } }
        public static int Ships { get { return Shown ? Its.Count.Of(sSeen) : 0; } }   // for tests

        // Also for a guest who isn't in the host's ship yet, as before the first shift. Without the ready-up nobody could vote.
        static bool Wanted { get { return sBoard != null && !sBroken && HabCrew.Able && Campaign.InCareer; } }

        public static void Receive(HostBoard board)
        {
            sSaid = board; sBoard = board.There ? board : null;
            foreach (var ship in board.Ships) if (!sShips.ContainsKey(ship.Key)) sShips[ship.Key] = new One { Ship = ship, Bad = ship.Layout.Length == 0 };
            sStale = true;
        }

        // One after the other, as each loads its picture and its last owner's logo. True: there is none left to read.
        static bool Read()
        {
            var one = sShips.Values.FirstOrDefault(s => s.Reading != null && !s.Done) ?? (sWanted ? sShips.Values.FirstOrDefault(s => !s.Done) : null);
            if (one == null) return true;
            try
            {
                if (one.Reading == null) one.Reading = ShipPreview.CreateFromStreamAsync(new LynxBinaryReader(new MemoryStream(LevelInfo.Unzip(one.Ship.Layout))));
                else if (one.Reading.IsCompleted)
                {
                    one.Preview = one.Reading.Result;   // throws what went wrong
                    if (one.Preview == null) throw new InvalidDataException("the game couldn't read it");
                }
            }
            catch (Exception e) { one.Bad = true; Coop.Log.LogWarning("Job board: a ship of the host's can't be shown: " + e); }
            return false;
        }

        // Fills the board again, whoever's ships it gets now, and then lets go of those that are on it no longer.
        static void Refresh()
        {
            var gone = sShips.Where(s => sBoard == null || sBoard.Ships.All(b => b.Key != s.Key)).ToArray();
            if (sSeen == null) sOurs = false;
            else
            {
                var card = Its.Selected.Of(sSeen);
                var key = card == null || card.ShipPreview == null ? 0 : HabCrew.KeyOf(card.ShipPreview);
                sSeen.ShowJobBoard();
                // The game goes through its hidden cards too, so none may keep a ship whose pictures are gone.
                foreach (var hidden in Its.Cards.Of(sSeen)) if (hidden != null && !hidden.gameObject.activeSelf && gone.Any(g => g.Value.Preview != null && g.Value.Preview == hidden.ShipPreview)) Its.Ship.Set(hidden, null);
                if (card != null && sSeen.isActiveAndEnabled)   // what was selected, or else the ship in the bay
                    (Its.Cards.Of(sSeen).FirstOrDefault(c => c != null && c.gameObject.activeSelf && c.ShipPreview != null && HabCrew.KeyOf(c.ShipPreview) == key) ?? Its.InBay.Of(sSeen)).OnClick();
            }
            foreach (var ship in gone)
            {
                sShips.Remove(ship.Key);
                if (ship.Value.Preview != null) ship.Value.Preview.UnloadModuleAssets();
            }
        }

        // The board opens, or is filled again. False: it has the host's ships. If those can't be shown, the game fills it from the start.
        static bool BeforeShow(JobBoardScreenController __instance)
        {
            sSeen = __instance;
            var was = sOurs; sOurs = false;
            try
            {
                if (Wanted && sBoard.Ships.All(s => sShips.ContainsKey(s.Key) && sShips[s.Key].Done)) { Fill(__instance); sOurs = true; }
            }
            catch (Exception e) { sBroken = true; Coop.Log.LogWarning("Job board: the host's ships can't be shown, so this one has the player's own: " + e); }
            if (was && !sOurs) OwnLabels();
            return !sOurs;
        }

        // As ShowJobBoard does it, with the host's ships.
        static void Fill(JobBoardScreenController board)
        {
            Its.Index.Set(board, 0); Its.Count.Set(board, 0);
            Bay(board);
            sNoStory.Invoke(board, new object[] { 0 });
            foreach (var ship in sBoard.Ships.Where(s => s.As != Listed.InBay))
            {
                var preview = sShips[ship.Key].Preview;
                if (preview == null) continue;
                sAdd.Invoke(board, new object[] { preview, preview.ShipClassAsset, ship.As == Listed.New ? ShipCardController.ShipCardType.NewShip : ShipCardController.ShipCardType.AvailableShip, ship.As == Listed.Lower });
                if (ship.As == Listed.New) Its.NewShip.Of(Its.Cards.Of(board)[Its.Index.Of(board) - 1]).text = "New Ship : Rank " + sBoard.Rank;   // the card says this player's own
            }
            sNoMore.Invoke(board, null);
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Its.Parent.Of(board));
            foreach (var card in Its.Cards.Of(board)) card.UpdateCardDisplayAfterLayoutRebuild();
            board.ShowTrainingShip(false);
            foreach (var own in new[] { Its.Updated.Of(board), Its.Until.Of(board) }) if (own != null) own.SetActive(false);   // when this player's own board changes
            sHowMany.Invoke(board, null);
        }

        // The ship the host is working on. Whoever has been in it has the game's own card, with what is salvaged.
        static void Bay(JobBoardScreenController board)
        {
            var theirs = sBoard.Ships.FirstOrDefault(s => s.As == Listed.InBay);
            var here = ModuleService.Instance == null ? null : ModuleService.Instance.CurrentShipPreview;
            if (theirs != null && here != null && HabCrew.KeyOf(here) == theirs.Key) { sCurrent.Invoke(board, null); return; }
            var preview = theirs == null ? null : sShips[theirs.Key].Preview;
            if (preview == null) { sEmpty.Invoke(board, null); return; }
            var card = Its.InBay.Of(board);
            card.SetShipPreview(preview, preview.ShipClassAsset, ShipCardController.ShipCardType.AvailableShip, board, ShipCardController.ShipCardButtonState.Unselected, false, preview.Properties.ContainsAny(Its.Ghosts.Of(board)), null);
            card.SetCardDisplayState(true);
            card.UpdateCardDisplayAfterLayoutRebuild();
        }

        // Picking a card is a vote. The host's ship in the bay can't be voted for: it is what the next shift is on anyway.
        static bool BeforeClaim(JobBoardScreenController __instance)
        {
            if (!Shown || __instance != sSeen) return true;
            var card = Its.Selected.Of(sSeen);
            if (card == Its.InBay.Of(sSeen)) { if (!CrewBoard.Pressed(sSeen)) HabCrew.Set(true); }   // also from a career of their own, which is their yes to leave it
            else if (card != null && card.ShipPreview != null) HabCrew.Vote(HabCrew.KeyOf(card.ShipPreview));
            HabCrew.CloseSoon(sSeen);
            return false;
        }

        // The lock: whatever way led here, a ship of the host's never becomes this player's, and theirs isn't sold for it. Not for the card of
        // the ship in the bay either: the game sells for every card. The card itself is asked too, for when the board couldn't be filled again.
        static bool BeforeTaken(JobBoardScreenController __instance)
        {
            var card = Its.Selected.Of(__instance); var ship = card == null ? null : card.ShipPreview;
            if ((!Shown || __instance != sSeen) && (ship == null || sShips.Values.All(s => s.Preview != ship))) return true;
            Coop.Log.LogWarning("Job board: a ship of the host's was about to be claimed. Nothing was changed");
            return false;
        }

        // ---- What the buttons say

        static readonly GameLabels sLabels = new GameLabels();
        static ShipCardController sLabelled;
        static LocalizedTextMeshProUGUI sBoardLabel, sCardLabel;

        // The game writes its own text again whenever a button comes on, so this is looked at in every frame.
        static void Labels()
        {
            if (!Shown || CrewBoard.Writes) return;
            var card = Its.Selected.Of(sSeen);
            if (card == null || card.ShipPreview == null) return;
            if (sBoardLabel == null) sBoardLabel = GameLabels.In(Its.Button.Of(sSeen));
            if (sLabelled != card) { sLabelled = card; sCardLabel = GameLabels.In(Its.CardButton.Of(card)); }
            var says = card == Its.InBay.Of(sSeen) ? "THE HOST'S SHIP" : HabCrew.Voted == HabCrew.KeyOf(card.ShipPreview) ? "TAKE VOTE BACK" : "VOTE FOR SHIP";
            sLabels.Write(sBoardLabel, says); sLabels.Write(sCardLabel, says);
        }

        static void OwnLabels() { sLabels.GiveBack(); sLabelled = null; sBoardLabel = sCardLabel = null; }
    }

    // When it breaks, everyone has their own board again, and votes from the list in the crew display.
    sealed class ShipBoardFeature : Feature
    {
        public override FeatureId Is => FeatureId.ShipBoard;
        public override When Runs => When.Always;
        public override string WithoutPatches => "Guests see their own ships on the job board, and can't vote there";
        public override void Patch(PatchSet patches) { ShipBoard.Patch(patches.Of(typeof(ShipBoard))); }
        public override void Receive(Inbox on) { on.Receive(Messages.Board, (frame, board) => ShipBoard.Receive(board)); }
        public override void Update() { ShipBoard.Update(); }
        public override void Joined(int player, bool another) { ShipBoard.Joined(player); }
        public override void End() { ShipBoard.LetGo(); }
    }
}
