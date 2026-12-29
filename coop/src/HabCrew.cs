// Ready-up in the Hab (decision 0007): who is ready, votes for the next ship and the countdown.
// The rules are in ReadyUp.cs. The host starts the shift as before (Campaign.cs), which starts everyone's. It shows on the game's own
// screens (CrewScreens.cs), or in the panel at the end of this file when those can't have it.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class HabCrew
    {
        const float Wide = 380, SendEvery = 2;
        const string CountSound = "sfx_hud_alert_shift_countdown";   // the game's own, for the last ten seconds of a shift
        const string ShortSound = "sfx_ui_hud_btn_select";           // each second of a countdown that is too short for that one
        static readonly ReadyUp sUp = new ReadyUp();   // hosting
        static Crew sCrew;                             // as the host has it, on every PC
        static Sign sMine = new Sign();                // what this guest has told the host
        static double sEnds = -1;                      // on this PC's clock, so that it counts smoothly between messages
        // What the host confirmed on the job board. It is held back and done when the countdown is over, so nothing fades, no ship is
        // sold and no shift is counted before then. It counts for as long as the host is ready (ReadyUp.Holds). sShip: the ship claimed there, if
        // any. Never its card, as the game fills those anew each time the board opens.
        static PromptPopupData sAsked;
        static ShipPreview sShip;
        static bool sChoosing;                          // a prompt of the job board is being confirmed, which chooses and doesn't start (CrewScreens.cs)
        static bool sStarting;                          // the countdown is over: until the host leaves the Hab, the start is let through. The story's ship shows a scene of over a minute first
        static JobBoardScreenController sClosing;       // its prompt was refused in the frame sClosed
        static int sClosed;
        static double sBlocked = -1;                    // since when the game blocks all keys
        static int sRefused = -1;                       // the frame in which a start was refused
        static bool sAtWork;                            // this guest counts as ready, as they are in the bay already
        static bool sAway;                              // this guest isn't back in the Hab yet from the last shift
        static bool sComes;                             // READY in the Hab of a career of their own: they go into the host's ship when the shift there is on
        static HabScreenController sAlong;              // this guest pressed START while the host's shift is on. It begins in the frame after sAlongAt
        static int sAlongAt;
        static float sNextSend, sMaySend, sNextOffers, sSaid;
        static Offer[] sOffers = new Offer[0];
        const int PageSize = 5;
        static int sPage;
        static bool sVoting;
        public static bool Able;                        // the feature is on. Without it the host's Start works as it did before
        static string sSent = "";

        static Coop Coop { get { return ShipCoop.Coop.Instance; } }
        public static bool Hosting { get { return Coop.Session != null && Coop.Session.IsHost; } }

        public static int Voted { get { return Hosting ? 0 : sMine.Vote; } }   // this guest's vote

        // For tests
        public static Crew Now { get { return sCrew; } }
        public static bool SaysReady { get { return sMine.Ready; } }
        public static bool SaysAway { get { return sMine.Away; } }
        public static bool InCall { get { return Hosting ? sCrew != null && Array.IndexOf(sCrew.Calls, 0) >= 0 : sMine.Call; } }
        public static bool Asking { get { return sUp.Asking; } }   // the host is asked whether to start anyway
        public static int Started, Counted;            // shifts begun by a countdown; countdowns heard
        public static bool Panel { get { return sCanvas != null && sCanvas.gameObject.activeSelf; } }
        public static bool Shown { get { return Panel || CrewScreens.Shown; } }

        // ---- A guest in a career of their own. Nobody is taken out of it without their word, which is READY on the job board.

        static bool Own { get { return Coop.Session != null && !Hosting && Coop.Visit == 0 && Campaign.InHab && Campaign.InCareer && !Training.Here; } }
        public static bool AtHome { get { return Able && sCrew != null && Own && !Game.Loading; } }   // and the crew is there to be asked. For ShipFlow
        public static bool Unheard { get { return Able && sCrew == null && Own && !Game.Loading; } }  // there, and the host hasn't said a word about the crew yet
        public static bool Comes { get { return sComes; } }

        // Not after all: they went elsewhere, or the way to the host's ship is closed.
        public static void StayHome()
        {
            if (!sComes) return;
            sComes = false;
            if (sCrew == null || !sMine.Ready) return;
            sMine.Ready = false;
            Say();
        }

        static HabGuest Guest() { return new HabGuest { Own = Own, Shared = Coop.Level != null, Follows = Campaign.Following, Home = sCrew != null && sCrew.Round != 0, Working = Campaign.StartsNow, Call = HabScene.On }; }

        public static void Update()
        {
            if (sClosing != null && Time.frameCount > sClosed) { var board = sClosing; sClosing = null; Close(board); }
            if (sAlong != null && Time.frameCount > sAlongAt) { var hab = sAlong; sAlong = null; if (Campaign.InHab && !Game.Loading) Campaign.GoAlong(hab); }
            if (!Campaign.InHab) sStarting = false;   // whatever the connection does meanwhile
            if (Coop.Session == null || Coop.Session.State != Link.Connected)
            {
                if (sUp.Alone()) Coop.Tell("Nobody else is connected any more. Start from the job board to go alone.", 10);
                if (Hosting) Stay(); else if (sUp.Round != 0) sUp.Begin(0);
                sCrew = null; sEnds = -1; Drop();
                if (Coop.Session == null) { sMine = new Sign(); sAtWork = false; }   // after a mere break the mark still counts: Receive says it again
            }
            else if (Hosting) Lead();
            else Follow();
            if (sComes && Coop.Visit != 0) sComes = false;   // there
            else if (sComes && !Game.Loading && !Own) StayHome();
            Listen();
            Draw();
            Marks();
            Note();
        }

        public static void LetGo()
        {
            Able = sStarting = sAtWork = sComes = false; sAlong = null;
            sUp.Begin(0); sCrew = null; sMine = new Sign(); sEnds = -1; Drop();
            if (sCanvas != null) sCanvas.gameObject.SetActive(false);
            sSeen = null;
            try { if (Hosting) Coop.Session.Send(Msg.Crew, new Crew().ToBytes()); }   // the others' panels go too
            finally
            {
                try { sNextMarks = 0; Marks(); }   // takes the diamonds off the job board
                finally { Listen(); }              // ends the countdown's sound
            }
        }

        static class Its   // the game's job board. Filled in by Patch
        {
            public static readonly Private<JobBoardScreenController, ShipCardController> Selected = new Private<JobBoardScreenController, ShipCardController>("mCurrentlySelectedShip");
            public static readonly Private<JobBoardScreenController, List<PATConditionAsset>> Trainings = new Private<JobBoardScreenController, List<PATConditionAsset>>("m_TrainingConditionAssets");
            public static readonly Private<JobBoardScreenController, List<ShipCardController>> Cards = new Private<JobBoardScreenController, List<ShipCardController>>("m_AvailableShipsCardControllers"), Story = new Private<JobBoardScreenController, List<ShipCardController>>("m_IndustrialActionShipCardControllers");
            public static readonly Private<PromptPopupSender, PromptPopupData> Asks = new Private<PromptPopupSender, PromptPopupData>("m_PopupActions");
            public static readonly Private<JobBoardScreenController, PromptPopupSender>[] Prompts =   // from the third on they claim a ship
            {
                new Private<JobBoardScreenController, PromptPopupSender>("m_ContinueShipPopup"), new Private<JobBoardScreenController, PromptPopupSender>("m_StartTrainingPopup"),
                new Private<JobBoardScreenController, PromptPopupSender>("m_ClaimShipPopup"), new Private<JobBoardScreenController, PromptPopupSender>("m_ClaimLowerHazardShipPopup"),
                new Private<JobBoardScreenController, PromptPopupSender>("m_IndustrialActionShipPopup")
            };
        }

        // ---- The host

        // Is the host at home? Each stay in the Hab has its number, also when the others lose their connection meanwhile.
        static bool Stay()
        {
            var home = Campaign.InCareer && Campaign.InHab && !Game.Loading;
            if (home != (sUp.Round != 0)) { sUp.Begin(home ? BitConverter.ToInt32(Login.Random(4), 0) | 1 : 0); sOffers = new Offer[0]; OnTheBoard = null; sNextOffers = 0; Drop(); }
            return home;
        }

        static void Lead()
        {
            var home = Stay();
            if (!sUp.Holds) Drop();
            if (home && Time.realtimeSinceStartup >= sNextOffers)
            {
                sNextOffers = Time.realtimeSinceStartup + 1;
                var all = OnBoard().Where(s => s.Key != null).ToArray();
                OnTheBoard = all.Where(s => !string.IsNullOrEmpty(s.Key.ShipName)).ToArray();
                sOffers = Offers(OnTheBoard.Select(s => s.Key));
                if (sShip != null && !all.Any(s => s.Key == sShip) && !PlayerProfileService.Instance.Profile.IndustrialActionShips.ContainsValue(sShip)) Gone();
            }
            var ship = home ? Ship() : null;
            if (!home && sCrew != null && sCrew.Round == 0 && Time.realtimeSinceStartup < sNextSend) return;   // at work, and everyone knows
            sUp.InCall(0, home && HabScene.On);
            var asked_ = sUp.Asking;
            var go = sUp.Update(Session.Now, Coop.OtherIds(), ship != null, home && Busy());
            if (asked_ && sUp.Counting) Announce("Everybody can get ready now. ");
            var left = sUp.Left(Session.Now);
            sCrew = new Crew { Round = sUp.Round, Left = (float)left, Auto = sUp.Auto, Ship = ship == null ? "" : Wire.Text(ship.ShipName ?? "", Offer.MaxText), Ready = sUp.Ready, Away = sUp.Away, Calls = sUp.Calls, Votes = sUp.Votes, Offers = sOffers };
            sEnds = left < 0 ? -1 : Session.Now + left;
            var text = State(sCrew);
            // Ten times a second at most, as a guest can change their vote in every frame. That the host is at work goes at once, as nothing more is sent after it for a while.
            if ((text != sSent && (sCrew.Round == 0 || Time.realtimeSinceStartup >= sMaySend)) || Time.realtimeSinceStartup >= sNextSend)
            {
                sSent = text; sNextSend = Time.realtimeSinceStartup + (sUp.Counting ? 1 : SendEvery); sMaySend = Time.realtimeSinceStartup + 0.1f;
                Coop.Session.Send(Msg.Crew, sCrew.ToBytes());
            }
            if (!go) return;
            var hab = InScene<HabScreenController>(); var board = InScene<JobBoardScreenController>();
            if (hab == null) { Coop.Tell("The shift couldn't be started by itself. Start it from the job board once more.", 10); return; }
            sStarting = true;
            var asked = sAsked; var chosen = sShip;
            Drop();
            if (Game.ClearHab(Coop.Log) && board != null) Close(board);   // what is still open here decides nothing. Before the ship is set below, as it may be about another
            if (chosen != null && !Select(board, chosen)) { sStarting = false; Gone(); return; }   // or the game would claim whatever is selected
            Coop.Log.LogInfo("Ready-up: the countdown is over, starting the shift" + (chosen != null ? " on the ship claimed" : asked != null ? ", as confirmed" : ""));
            Started++;
            if (asked == null && board != null && ModuleService.Instance.NextShipPreview == null) asked = Popup(board, 0);   // as if the host had pressed it, so the game counts the shift too
            if (asked == null) { hab.StartShift(); return; }
            asked.OnConfirm();
        }

        static void Drop() { sAsked = null; sShip = null; }

        const string ChooseFirst = "Choose a ship on the job board first.";

        // The ship that the host chose was taken off their board.
        static void Gone() { Drop(); sUp.Cancel(); Coop.Tell("The ship you chose isn't on the job board any more. Choose another one.", 10); }

        // Selects the card that shows this ship now. False when there is none.
        static bool Select(JobBoardScreenController board, ShipPreview ship)
        {
            if (board == null) return false;
            var card = CardOf(board, ship);
            if (card == null) { sFill.Invoke(board, null); card = CardOf(board, ship); }
            if (card == null) return false;
            Its.Selected.Set(board, card);
            return Its.Selected.Of(board).ShipPreview == ship;
        }

        static readonly System.Reflection.MethodInfo sFill = AccessTools.Method(typeof(JobBoardScreenController), "ShowJobBoard");   // as when it opens

        static ShipCardController CardOf(JobBoardScreenController board, ShipPreview ship)
        {
            foreach (var cards in new[] { Its.Cards.Of(board), Its.Story.Of(board) })
                if (cards != null) foreach (var card in cards) if (card != null && card.gameObject.activeSelf && card.ShipPreview == ship) return card;   // one that is off may still have a ship from before
            return null;
        }

        public static T InScene<T>() where T : Component { return Resources.FindObjectsOfTypeAll<T>().FirstOrDefault(c => c.gameObject.scene.IsValid()); }

        // The costs of the last shift come first, unless the host starts anyway. And a shift started while the game blocks all keys (it moves
        // the camera, or shows a scene) might leave them blocked in the bay.
        static bool Owing { get { return PlayerProfileService.Instance.Profile.HasPendingShiftExpenses; } }   // until the host wakes up and the game shows the costs
        static bool Busy()
        {
            if (sStarting) return true;   // no second countdown during the story's scene
            if ((sUp.Auto || !sUp.Counting) && Owing) return true;
            if (!ActionBlockerService.Instance.IsBlockingAnyAndAllActions()) { sBlocked = -1; return false; }
            if (sBlocked < 0) sBlocked = Session.Now;
            return Session.Now - sBlocked < 10;
        }

        // ---- The job board's prompts

        static PromptPopupData Popup(JobBoardScreenController board, int which)
        {
            var sender = Its.Prompts[which].Of(board);
            return sender == null ? null : Its.Asks.Of(sender);
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(PromptPopupData), "OnConfirm", before: "BeforeConfirm");
            patches.Add(typeof(DoozyEventSender), "SendEvent", before: "BeforeEvent");
        }

        // The game's prompt starts the shift and then hides the whole Hab behind black. So a start that has to wait is refused here, before
        // any of it, and the prompt closes as if it had been declined.
        static bool BeforeConfirm(PromptPopupData __instance)
        {
            if (TestOld || !Able || Coop == null || !Campaign.InHab || !Campaign.InCareer || (!Campaign.Following && sStarting)) return true;
            try
            {
                var board = InScene<JobBoardScreenController>(); var hab = InScene<HabScreenController>();
                if (board == null || hab == null) return true;
                var which = -1;
                for (var i = 0; i < Its.Prompts.Length && which < 0; i++) if (Popup(board, i) == __instance) which = i;
                if (which < 0) return true;
                if (Choosing.Now != Claim.Free && (which > 1 || (which == 1 && (Campaign.Following || ShipBoard.Shown)))) Choosing.Tell();   // 1: a training of their own
                else
                {
                    var card = which > 1 ? Its.Selected.Of(board) : null; var ship = card == null ? null : card.ShipPreview;
                    if (which > 1 && ship == null) { Coop.Tell(ChooseFirst, 8); CloseSoon(board); return false; }   // the game would claim nothing. What was chosen before stays
                    Drop();
                    sAsked = __instance; sShip = ship;
                    bool go;
                    sChoosing = Hosting && Native;
                    try { go = Campaign.MayStart(hab); } finally { sChoosing = false; }
                    if (go || !Hosting) Drop();
                    if (go && !Hosting && Campaign.Following)
                    {
                        // The game's own way would count one more shift in this player's career, for a shift that is the host's. The host's news starts
                        // it without that, so the same is done here, once this prompt is closed.
                        sAlong = hab; sAlongAt = Time.frameCount;
                        CloseSoon(board);
                        return false;
                    }
                    if (go) return true;
                }
                CloseSoon(board);
                return false;
            }
            catch (Exception e) { Drop(); Coop.Log.LogWarning("Ready-up: starting at once, as the job board couldn't be read: " + e.Message); return true; }
        }

        // The board takes the confirm key again. Once more a frame later: with no prompt to ask, the key confirms at once, and the board then
        // waits for the prompt it thinks it opened.
        public static void CloseSoon(JobBoardScreenController board) { Close(board); sClosing = board; sClosed = Time.frameCount; }

        // The same after a question of ours was answered with that key: the board must not see it any more in this frame.
        public static void CloseLater(JobBoardScreenController board) { sClosing = board; sClosed = Time.frameCount; }

        static void Close(JobBoardScreenController board)
        {
            var closed = AccessTools.Method(typeof(JobBoardScreenController), "PopupCancelButtonClicked");
            if (closed != null && board != null) closed.Invoke(board, null);
        }

        // For a start that came another way and was refused: the Hab stays.
        public static void Refused() { sRefused = Time.frameCount; }
        static bool BeforeEvent(DoozyEventSender __instance) { return TestOld || Time.frameCount != sRefused || (__instance.GameEvent != "GoToStartShift" && __instance.GameEvent != "GoToLoadShip"); }
        public static bool TestOld;   // for tests: without the two above

        // The next ship: the one the host chose, or else the one in the bay.
        static ShipPreview Ship()
        {
            var bay = ModuleService.Instance;
            if (sShip != null) return sShip;
            if (bay == null) return null;
            if (bay.NextShipPreview != null) return bay.NextShipPreview;
            return bay.CurrentShipPreview != null && bay.CurrentShipPreview.IsManifestValid && bay.CurrentShipPreview.ConstructionAsset.Data.IsContinueable ? bay.CurrentShipPreview : null;
        }

        // The ships on the host's job board, in its order: those of a new rank, the current ones and the less dangerous ones
        // (JobBoardScreenController.ShowJobBoard). Not the story's ships or the training, which the host's own game decides about;
        // while a training is due the board shows nothing else (DisplayTrainingShip).
        static IEnumerable<KeyValuePair<ShipPreview, Listed>> OnBoard()
        {
            var profile = PlayerProfileService.Instance.Profile;
            var board = InScene<JobBoardScreenController>();
            var due = board == null ? null : Its.Trainings.Of(board);
            if (due != null && due.Any(c => c != null && c.AreConditionsMet())) yield break;
            ShipClassAsset highest, listed;
            JobBoardUtils.GetCurrentlyAccessibleShipClasses(out highest, out listed);
            ShipPreview[] ships;
            if (highest != listed && highest != null && profile.ShipClassToAvailablePreviewsMap.TryGetValue(highest, out ships) && ships != null)
                foreach (var i in profile.HigherRankShipIndicesToShow) if (i >= 0 && i < ships.Length) yield return new KeyValuePair<ShipPreview, Listed>(ships[i], Listed.New);
            if (listed == null) yield break;
            if (profile.ShipClassToAvailablePreviewsMap.TryGetValue(listed, out ships) && ships != null) foreach (var ship in ships) yield return new KeyValuePair<ShipPreview, Listed>(ship, Listed.Usual);
            if (profile.ShipClassToLowerHazardLevelPreviewsMap.TryGetValue(listed, out ships) && ships != null) foreach (var ship in ships) yield return new KeyValuePair<ShipPreview, Listed>(ship, Listed.Lower);
        }

        public static int KeyOf(ShipPreview ship) { return ship.Seed == 0 ? 1 : ship.Seed; }   // 0 is no vote

        // The host's board as it was last looked at, for the guests' cards (ShipBoard.cs). Null: not yet in this stay in the Hab.
        public static KeyValuePair<ShipPreview, Listed>[] OnTheBoard { get; private set; }

        static Offer[] Offers(IEnumerable<ShipPreview> ships)
        {
            var all = new List<Offer>();
            foreach (var ship in ships)
            {
                if (all.Count == Offer.Most) break;
                var key = KeyOf(ship);
                if (all.Any(o => o.Key == key)) continue;
                var value = ship.TotalCreditValue;
                all.Add(new Offer { Key = key, Name = Wire.Text(ship.ShipName, Offer.MaxText), Kind = Wire.Text((ship.Archetype ?? "") + "|" + (ship.Role ?? "") + "|" + (ship.DifficultyShortHand ?? ""), Offer.MaxText), Value = value >= 0 && value < 1e12f ? value : 0 });
            }
            return all.ToArray();
        }

        // Start was pressed on this PC, where nobody else's shift decides about it. True: it starts now.
        public static bool BeforeStart(HabScreenController hab)
        {
            if (sStarting || !Able || !Hosting || !Coop.OtherIds().Any() || !Campaign.InCareer || sUp.Round == 0 || Ship() == null) { sStarting = Campaign.InHab; return true; }   // also alone: a friend may join during the scene
            if (sAsked != null) sUp.Hold();                      // confirmed on the board: this one next, and the host is ready
            if (sChoosing) CrewScreens.Again(); else Press();
            return false;
        }

        // The host wants to start. While a guest is still on the end screen of the last shift they are asked first (the author's choice, B-036).
        static void Press()
        {
            sUp.Press(Session.Now);
            if (!sUp.Asking) Announce("");
            else if (!Native || !CrewScreens.Board.Open) Coop.Tell(CrewWords.AskInARow(Missing, MissingInCall), 15);
        }

        static void Announce(string before)
        {
            if (Native) return;   // the green line and the crew's rows say it
            var late = sUp.Waiting;
            Coop.Tell(before + "Your shift starts in " + (int)Math.Ceiling(sUp.Left(Session.Now)) + " seconds." + (late.Length > 0 ? " Not ready: " + Names(late) + "." : ""), 8);
        }

        static string Names(int[] players) { return string.Join(", ", players.Select(i => Coop.NameOf(i)).ToArray()); }

        public static void Receive(int from, Sign sign) { sUp.Take(from, sign); }
        public static void Left(int player) { sUp.Forget(player); }

        // ---- Guests

        public static void Receive(Crew crew, double at)
        {
            var call = sMine.Call && Campaign.Following && !Own;
            if ((sAway || call) && crew.Left >= 0 && (sCrew == null || sCrew.Left < 0)) Coop.Tell("The next shift starts in " + (int)Math.Ceiling(crew.Left) + " seconds. You'll be brought along " + (call ? "out of this call." : "from here."), 10);
            // The countdown is over, but this player's shift doesn't begin with the host's, as something that it needs broke on one of the two PCs.
            if (sCrew != null && sCrew.Left >= 0 && crew.Left < 0 && sEnds - at < 0.5 && Campaign.InHab && Campaign.InCareer && (!Campaign.Following || Own))
            {
                var here = Guest(); here.CanCome = here.Own && Coop.Flow.CanCome;
                var word = here.Started(sComes);
                if (word != null) Coop.Tell(word, 12);
            }
            sCrew = crew;
            sEnds = crew.Left < 0 ? -1 : at + crew.Left;
            if (crew.Round == sMine.Round)
            {
                // After a short break the host may have it otherwise.
                int vote; crew.Votes.TryGetValue(Coop.Session.Me, out vote);
                if (crew.Round != 0 && (vote != sMine.Vote || Array.IndexOf(crew.Ready, Coop.Session.Me) >= 0 != sMine.Ready || Array.IndexOf(crew.Away, Coop.Session.Me) >= 0 != sMine.Away || Array.IndexOf(crew.Calls, Coop.Session.Me) >= 0 != sMine.Call) && Time.realtimeSinceStartup - sSaid > 1.5f) Say();
                return;
            }
            sAtWork = false;
            sMine = new Sign { Round = crew.Round, Ready = crew.Round != 0 && (Campaign.StartsWithHost || sComes) };   // pressed Start, or READY, before the host was in the Hab
            if (sMine.Ready) Say();
        }

        static void Say() { sSaid = Time.realtimeSinceStartup; Coop.Session.Send(Msg.Ready, sMine.ToBytes()); }

        // Someone already in the bay, as after joining while the host is at home, has nothing to press: they are ready until they come home too.
        static void Follow()
        {
            // Not back in the Hab from the end of a shift until it is there, however the player gets on from the end screen.
            if (!Campaign.InCareer || Coop.Visit == 0) sAway = false;   // 0: a ship of their own
            else if (GameSession.CurrentGameState == GameSession.GameState.GameComplete) sAway = true;
            else if (!Game.Loading && (Campaign.InHab || Campaign.AtWork || Game.AtMainMenu)) sAway = false;
            if (sCrew == null || sCrew.Round == 0) return;
            if (sMine.Ready && CrewScreens.Able && Game.AtMainMenu) { sMine.Ready = false; Say(); }   // they can't come along from there, and nothing there could take it back
            var atWork = Campaign.InCareer && Campaign.AtWork && !Game.Loading && Coop.Visit != 0 && Coop.Level != null && Coop.Level.Visit == Coop.Visit;
            var call = HabScene.On;
            if (atWork == sAtWork && sAway == sMine.Away && call == sMine.Call) return;
            if (atWork != sAtWork) { sAtWork = atWork; sMine.Ready = atWork; }
            if (call) sMine.Ready = false;   // nobody is ready in there, and until it is over they couldn't take it back
            sMine.Away = sAway; sMine.Call = call;
            Say();
        }

        public static void Set(bool ready)
        {
            if (sCrew == null) return;
            if (ready && !Hosting && HabScene.On) { Coop.Tell("You can get ready when this call is over.", 8); return; }   // only our panel can still be pressed in one
            if (Own)
            {
                if (ready && !sComes && !Coop.Flow.MayCome()) return;
                sComes = ready;
            }
            if (sCrew.Round == 0) return;
            if (Hosting) { if (ready) sUp.Set(0, true); else { sUp.Cancel(); Drop(); } return; }
            sMine.Ready = ready;
            Say();
            if (!ready) Campaign.StopWaiting();
        }

        // A press on one of the game's screens. key: the ship's on that page. False: the game goes on with it as always.
        public static bool Do(CrewDoes does, int key)
        {
            switch (does)
            {
                case CrewDoes.Game: return false;
                case CrewDoes.Ready:
                    if (Hosting || Own || (sCrew != null && sCrew.Round != 0)) { Set(true); return true; }
                    var hab = InScene<HabScreenController>();   // the host is at work: this player's shift starts with their next one
                    return hab == null || !Campaign.MayStart(hab);
                case CrewDoes.NotReady: Set(false); if (!Hosting) Campaign.StopWaiting(); return true;
                case CrewDoes.Vote: case CrewDoes.Unvote: Vote(key); return true;
                case CrewDoes.Start:
                    if (Hosting && Ship() != null) Press();
                    else if (Hosting) Coop.Tell(ChooseFirst, 8);   // it went in this moment, as the line has no key without a ship
                    return true;
                case CrewDoes.Stop: if (Hosting) Set(false); return true;
                default: return true;
            }
        }

        public static void Vote(int offer)
        {
            if (Hosting) return;
            if (sCrew == null || sCrew.Round == 0) { Coop.Tell("The host isn't in the Hab now. You can vote when they are back.", 8); return; }
            sMine.Vote = sMine.Vote == offer ? 0 : offer;
            Say();
        }

        // ---- The countdown's sound

        static GameObject sSource;
        static uint sPlaying;
        static int sTone;   // the last second that had a short tone; 0 for none in this countdown

        // One that drops to 3 s keeps the long sound, which ends with the countdown. Tones on top of it would only be a muddle.
        static void Listen()
        {
            var on = sCrew != null && sEnds >= 0 && Here;
            if (!on)
            {
                if (sPlaying != 0 && sPlaying != uint.MaxValue) AkSoundEngine.StopPlayingID(sPlaying, 200);
                sPlaying = 0; sTone = 0;
                return;
            }
            var left = sEnds - Session.Now;
            if (sPlaying == 0 && left > 8)
            {
                sPlaying = Play(CountSound);
                if (sPlaying == 0) { sPlaying = uint.MaxValue; Coop.Log.LogWarning("Ready-up: the game didn't play the countdown's sound"); } else Counted++;
            }
            var second = (int)Math.Ceiling(left);
            if ((sPlaying != 0 && sPlaying != uint.MaxValue) || second < 1 || second > ReadyUp.Soon || (sTone != 0 && second >= sTone)) return;
            var first = sTone == 0;
            sTone = second;
            var heard = Play(ShortSound) != 0;
            if (first && heard) Counted++;
            else if (first) Coop.Log.LogWarning("Ready-up: the game didn't play the countdown's short sound");
        }

        static uint Play(string sound)
        {
            if (sSource == null) { sSource = new GameObject("Ship Co-op countdown") { hideFlags = HideFlags.HideAndDontSave }; UnityEngine.Object.DontDestroyOnLoad(sSource); sSource.AddComponent<AkGameObj>(); }
            var ears = UnityEngine.Object.FindObjectOfType<AkAudioListener>();
            if (ears != null) sSource.transform.position = ears.transform.position;
            return AkSoundEngine.PostEvent(Listening.Id(sound).ObjectID, sSource);
        }

        // ---- What there is to show

        // On the game's own screens, or else in the panel below. Both ask here, so it is never both. A guest whose shift doesn't start with the
        // host's, as something that it needs is off, has the game's own buttons for that, and says in the panel whether they are ready.
        public static bool Native { get { return Able && CrewScreens.Able && (Campaign.InHab ? Hosting || (Coop.Session != null && Guest().Screens) : !Hosting && Game.AtMainMenu); } }

        // Null: nothing of the crew belongs on the game's screens now.
        public static CrewSeen Look() { return sCrew != null && Native && Here && Coop.OtherIds().Any() ? Know() : null; }

        public static int Seconds { get { return sEnds < 0 ? -1 : (int)Math.Ceiling(Math.Max(0, sEnds - Session.Now)); } }

        static CrewSeen Know()
        {
            var guest = Hosting ? default : Guest();
            guest.CanCome = guest.Own && Coop.Flow.CanCome;
            var seen = new CrewSeen { Crew = sCrew, Hosting = Hosting, Me = Me, Left = Seconds, Vote = sMine.Vote, Joins = !Hosting && guest.Starts, Own = guest.Own, Shared = Coop.Level != null, InShip = Coop.InShip(2).Select(o => o.Key).ToArray() };
            foreach (var id in Coop.OtherIds()) seen.Names[id] = Coop.NameOf(id);
            seen.Names[seen.Me] = Coop.MyName;
            seen.Ready = Hosting ? Array.IndexOf(sCrew.Ready, 0) >= 0 : sMine.Ready || (sCrew.Round == 0 && (Campaign.StartsWithHost || sComes));
            var ship = Hosting && sCrew.Round != 0 ? Ship() : null;
            if (ship != null && ship != ModuleService.Instance.CurrentShipPreview) seen.Next = KeyOf(ship);
            return seen;
        }

        // Hosting: who can't get ready yet, and how many of them a scene of the story holds.
        public static string[] Missing { get { return sUp.Held.Select(i => Coop.NameOf(i)).ToArray(); } }
        public static int MissingInCall { get { return sUp.Held.Count(i => Array.IndexOf(sUp.Calls, i) >= 0); } }

        // ---- For the log: what a guest has of the crew in their Hab, and why, each time that it changes. So a report tells by itself why somebody saw no cards.

        static string sNoted;
        static float sNextNote;
        static bool sOpened;   // the job board, in this stay in the Hab
        static void Note()
        {
            if (Hosting || Coop.Session == null || Coop.Session.State != Link.Connected || !Campaign.InHab || !Campaign.InCareer || Game.Loading) { sNoted = null; sOpened = false; return; }
            if (CrewScreens.Board.Open) sOpened = true;
            if (Time.unscaledTime < sNextNote) return;
            sNextNote = Time.unscaledTime + 1;
            var where = Look() != null ? "on the game's screens" + (CrewScreens.Shown ? "" : ", but not yet " + CrewScreens.Late) : Panel ? "in our panel" : null;
            var note = Guest().Log(where, sCrew != null, sOpened, sCrew == null ? 0 : sCrew.Round, Coop.Visit);
            if (note == sNoted) return;
            sNoted = note;
            Coop.Log.LogInfo(note);
        }

        // ---- The panel

        static Canvas sCanvas;
        static RectTransform sPanel;
        static Sheet sSheet;
        static string sSeen;

        // Guests can also wait in the main menu, before the host's first shift.
        static bool Here { get { return !Game.Loading && ((Campaign.InHab && Campaign.InCareer && (Hosting || Coop.Visit != 0 || Own)) || (!Hosting && Game.AtMainMenu)); } }

        static string State(Crew c) { return c.Round + "|" + (c.Left >= 0) + (c.Left > ReadyUp.Soon) + c.Auto + "|" + c.Ship + "|" + string.Join(",", c.Ready.Select(i => i.ToString()).ToArray()) + "|" + string.Join(",", c.Away.Select(i => i.ToString()).ToArray()) + "|" + string.Join(",", c.Calls.Select(i => i.ToString()).ToArray()) + "|" + string.Join(",", c.Votes.OrderBy(v => v.Key).Select(v => v.Key + ":" + v.Value).ToArray()) + "|" + string.Join(",", c.Offers.Select(o => o.Key + o.Name + o.Kind + o.Value).ToArray()); }

        static void Draw()
        {
            var show = sCrew != null && (sCrew.Round != 0 || (!Hosting && Campaign.InHab)) && !Native && Coop.OtherIds().Any() && Here && Ui.Ready;
            if (!show) { if (sCanvas != null) sCanvas.gameObject.SetActive(false); sSeen = null; return; }
            if (sCanvas == null || sSheet == null)   // without the sheet, an error stopped it halfway: from the start again
            {
                if (sCanvas != null) UnityEngine.Object.Destroy(sCanvas.gameObject);
                sSheet = null;
                sCanvas = Ui.MakeCanvas("Ship Co-op crew", 400);   // below the F8 menu
                sCanvas.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();   // so that a click here doesn't also press what the game has underneath
                var back = Ui.Fill(sCanvas.transform, "Panel", new Color(Ui.Back.r, Ui.Back.g, Ui.Back.b, 1));   // the job board's bright yellow shows through anything less
                back.raycastTarget = true;
                sPanel = back.rectTransform;
                Ui.Place(back, 0, 40, Wide, 200);
                sPanel.anchorMin = sPanel.anchorMax = sPanel.pivot = new Vector2(1, 1);
                sPanel.anchoredPosition = new Vector2(-20, -190);   // under the Hab screens' header (debt, rank) and right of the job board's lists, over its empty arrows
                sSheet = new Sheet(sPanel, Wide);
            }
            if (!sCanvas.gameObject.activeSelf) sCanvas.gameObject.SetActive(true);
            var left = Seconds;
            var players = string.Join(",", Coop.OtherIds().OrderBy(i => i).Select(i => i + Coop.NameOf(i)).ToArray());
            var seen = State(sCrew) + "|" + left + "|" + players + "|" + sVoting + sPage + sMine.Ready + sMine.Vote + (Hosting && Owing) + sUp.Asking + ShipBoard.Shown + sComes + (Coop.Level != null) + (sCrew.Round == 0 ? string.Join(",", Coop.InShip(2).Select(o => o.Key.ToString()).ToArray()) : "");
            if (seen != sSeen)
            {
                sSeen = seen;
                sSheet.Clear();
                Build(Know());
                sPanel.sizeDelta = new Vector2(Wide, sSheet.Height);
            }
            var picked = Coop.MenuShown ? null : sSheet.Update();
            if (picked != null) { picked(); sSeen = null; }
        }

        // ---- Who voted for what

        // The colour of the player's suit, as over their head and in the menu.
        public static Color ColorOf(int player) { return player >= 0 && player < Avatar.Suits.Length ? Color.Lerp(Avatar.Suits[player], Color.white, 0.2f) : Color.white; }

        // Diamonds on the ships of the host's job board, on every PC that shows it. A guest whose board has other ships sees them in the panel's list.
        const string MarkName = "Ship Co-op votes";
        static readonly Dictionary<ShipCardController, string> sMarked = new Dictionary<ShipCardController, string>();
        static JobBoardScreenController sBoard;
        static float sNextMarks;
        static bool sNoMarks;

        static void Marks()
        {
            if (sNoMarks || Time.unscaledTime < sNextMarks) return;
            sNextMarks = Time.unscaledTime + 0.3f;
            var on = (Hosting || ShipBoard.Shown) && sCrew != null && sCrew.Round != 0 && Campaign.InHab;
            if (!on && sMarked.Count == 0) return;
            try
            {
                foreach (var card in sMarked.Keys.ToArray()) if (card == null) sMarked.Remove(card); else if (!on) Mark(card, new int[0]);
                if (!on) { sMarked.Clear(); return; }
                if (sBoard == null) sBoard = InScene<JobBoardScreenController>();
                var cards = sBoard == null ? null : Its.Cards.Of(sBoard);   // they aren't under the board itself
                if (cards == null) return;
                var seen = Know();
                foreach (var card in cards.Where(c => c != null)) Mark(card, card.ShipPreview == null ? new int[0] : seen.Voters(KeyOf(card.ShipPreview)));
            }
            catch (Exception e) { sNoMarks = true; Coop.Log.LogWarning("The votes can't be marked on the job board: " + e); }   // the panel still names them
        }

        static void Mark(ShipCardController card, int[] voters)
        {
            string old; var now = string.Join(",", voters.Select(v => v.ToString()).ToArray());
            if ((sMarked.TryGetValue(card, out old) ? old : "") == now) return;
            sMarked[card] = now;
            Diamonds(card.transform, voters);
        }

        // A diamond for each player on the upper edge of a card, at its right end, in place of those from before.
        public static void Diamonds(Transform card, int[] players)
        {
            var before = card.Find(MarkName);
            if (before != null) { before.name = "Gone"; UnityEngine.Object.Destroy(before.gameObject); }
            if (players.Length == 0) return;
            var root = Ui.Fill(card, MarkName, new Color(0, 0, 0, 0));
            root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
            var wide = 30f * players.Length;
            root.rectTransform.anchorMin = root.rectTransform.anchorMax = root.rectTransform.pivot = new Vector2(1, 1);
            root.rectTransform.anchoredPosition = new Vector2(-12, 0);
            root.rectTransform.sizeDelta = new Vector2(wide, 30);
            for (var i = 0; i < players.Length; i++) Ui.Diamond(root.transform, ColorOf(players[i]), 15 + 30 * i, 0, 20);
            foreach (var part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = card.gameObject.layer;
        }

        // For the test: the marked ships and who marked them.
        public static string Marked { get { return string.Join("; ", sMarked.Where(m => m.Key != null && m.Value != "" && m.Key.transform.Find(MarkName) != null).Select(m => m.Key.ShipPreview.ShipName + " by " + m.Value).ToArray()); } }

        static int Me { get { return Hosting ? 0 : Coop.Session.Me; } }

        // The list to vote from is for a guest without the host's ships on their job board, as in the main menu.
        static bool Listing(Crew c) { return sVoting && !Hosting && !ShipBoard.Shown && c.Offers.Length > 0; }

        static void Build(CrewSeen seen)
        {
            var c = seen.Crew; var left = seen.Left;
            var pages = (c.Offers.Length + PageSize - 1) / PageSize;
            if (sPage >= pages) sPage = 0;
            sSheet.Title(CrewWords.Title, !seen.Home ? CrewWords.Of(seen.Is(0)) : c.Ship == "" ? "NO SHIP YET" : c.Ship.ToUpperInvariant());
            foreach (var row in CrewWords.Rows(seen))
            {
                var vote = seen.VoteOf(row.Player);
                var wish = Array.FindIndex(c.Offers, o => o.Key == vote);
                sSheet.Player(row.Name + (row.Tag == "" ? "" : " (" + row.Tag.ToLowerInvariant() + ")"), ColorOf(row.Player), row.Says, row.Is == Standing.Ready);
                if (wish >= 0 && (!Listing(c) || wish / PageSize != sPage)) sSheet.Text("Would like " + c.Offers[wish].Name, 16, Ui.Dim);   // otherwise the list below says it
            }
            if (!seen.Home && !seen.Own) return;   // the game's own Start waits for the host, or begins a shift of their own
            sSheet.Space(6);
            if (left >= 0)
            {
                sSheet.Text("SHIFT STARTS IN " + left, 30, Ui.Orange, "Bold");
                if (Hosting) { sSheet.Button("Stop the countdown", () => Set(false)); return; }
            }
            if (Hosting && sUp.Asking)
            {
                sSheet.Text(CrewWords.Question, 26, Ui.Orange, "Bold");
                sSheet.Text(string.Join(" ", CrewWords.Ask(Missing, MissingInCall)).Replace(" --- ", " "), 16, Ui.Text);
                sSheet.Buttons(new[] { "Start anyway", "Wait" }, new Action[] { Press, () => Set(false) });
                return;
            }
            var ready = seen.Ready;
            var list = Listing(c);
            if (list) sSheet.Buttons(new[] { ready ? "Unready" : "Ready", "Hide ships" }, new Action[] { () => Set(!ready), () => sVoting = false });   // one row: with four players the list is long
            else sSheet.Button(ready ? "Unready" : "Ready", () => Set(!ready));
            if (!seen.Home) { sSheet.Text(ready ? "You go along as soon as the host's shift is on." : "Get ready to leave your own Hab and go along with the host.", 15, Ui.Dim); return; }
            if (left < 0) sSheet.Text(c.Ship == "" ? (Hosting ? ChooseFirst : "The host hasn't chosen a ship yet.") : Hosting && Owing ? "Wake up first: the last shift's costs are due before the next one starts." : Hosting ? "It starts by itself once everyone is ready, or when you start from the job board." : "It starts once everyone is ready, or when the host starts it.", 15, Ui.Dim);
            if (Hosting || c.Offers.Length == 0) return;
            if (ShipBoard.Shown) { sSheet.Text("Pick a ship on the job board to vote for it. The host decides.", 16, Ui.Text); return; }
            if (!list) { sSheet.Button("Vote for the next ship (" + c.Offers.Length + ")", () => sVoting = true); return; }
            sSheet.Text("From the host's job board. The host decides.", 15, Ui.Dim);
            foreach (var offer in c.Offers.Skip(sPage * PageSize).Take(PageSize))
            {
                var o = offer;
                sSheet.Choice(o.Name, Kind(o), o.Key == sMine.Vote, seen.Voters(o.Key).Select(id => new KeyValuePair<string, Color>(seen.Names[id], ColorOf(id))).ToArray(), () => Vote(o.Key));
            }
            if (pages > 1) sSheet.Button("More ships (page " + (sPage + 1) + " of " + pages + ")", () => sPage++);
        }

        // ---- The game's words, in this player's language

        static string Kind(Offer o)
        {
            var parts = o.Kind.Split('|');
            var said = parts.Take(2).Select(Word).Where(w => w != "").ToList();
            if (parts.Length > 2 && parts[2] != "") said.Add("hazard" + (char)160 + parts[2]);   // kept on one line
            return string.Join(", ", said.ToArray());
        }

        public static string Word(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            string said;
            return Main.Instance.LocalizationService.TryLocalize(id, out said) && said != null ? said : id;
        }
    }

    sealed class ReadyUpFeature : Feature
    {
        public override FeatureId Is => FeatureId.ReadyUp;
        public override When Runs => When.Always;       // guests also see it in the main menu
        public override string WithoutPatches => "Stopping a countdown may leave the Hab black";
        public override bool GoesUnpatched => true;
        public override void Patch(PatchSet patches) { HabCrew.Patch(patches.Of(typeof(HabCrew))); HabScene.Patch(patches.Of(typeof(HabScene))); }

        public override void Receive(Inbox on)
        {
            on.Receive(Messages.Ready, (frame, sign) => HabCrew.Receive(frame.From, sign));
            on.Receive(Messages.Crew, (frame, crew) => HabCrew.Receive(crew, frame.At));
        }

        public override void Begin(int visit) { HabCrew.Able = true; }
        public override void Update() { HabCrew.Update(); }
        public override void Left(int player, bool onPurpose) { HabCrew.Left(player); }
        public override void End() { HabCrew.LetGo(); }
    }
}
