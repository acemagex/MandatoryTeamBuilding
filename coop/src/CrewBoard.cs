// The job board: its big button at the bottom right, and the small text under the ship's card that says the same. READY on the page of the
// ship in the bay, for the host too, and no question comes first, as it can be taken back.
using System;
using BBI.Unity.Game;
using Doozy.Engine.UI;
using UnityEngine;

namespace ShipCoop
{
    sealed class CrewBoard : CrewPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<JobBoardScreenController, ShipCardController> Selected = new Private<JobBoardScreenController, ShipCardController>("mCurrentlySelectedShip"), InBay = new Private<JobBoardScreenController, ShipCardController>("m_CurrentShipCardController");
            public static readonly Private<JobBoardScreenController, UIButton> Go = new Private<JobBoardScreenController, UIButton>("m_ContinueShipButton"), Pick = new Private<JobBoardScreenController, UIButton>("m_SelectShipButton");
            public static readonly Private<ShipCardController, GameObject> CardGo = new Private<ShipCardController, GameObject>("m_ContinueShipButton"), CardPick = new Private<ShipCardController, GameObject>("m_SelectShipButton");
            public static readonly Private<object> State = new Private<object>(typeof(JobBoardScreenController), "mJobBoardScreenState");   // 0: no question is open
        }

        JobBoardScreenController mBoard;
        UIView mView;
        GameObject mGo;   // the big button as it is on the page of the ship in the bay
        LocalizedTextMeshProUGUI mGoLabel, mPickLabel, mCardGo, mCardPick;
        ShipCardController mCard;
        CrewPage mPage;
        int mKey;
        ButtonWords mSays;
        bool mSwitched;   // the empty bay's page has no button of its own, so this one was switched on
        readonly GameLabels mLabels = new GameLabels();

        public override string Name => "job board";
        public bool Open => On && (mView.IsVisible || mView.IsShowing) && mView.gameObject.activeInHierarchy;
        public CrewPage Page => mPage;     // the one that is open
        public int Key => mKey;            // of the ship on it, or 0

        public static bool Writes => CrewScreens.Board.On;   // the board's labels say what is worked out here, and not what ShipBoard.cs has for them
        public string Says => mSays == null ? "" : mSays.Says ?? "the game's";   // for tests

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(JobBoardScreenController), "ContinueShipButtonClicked", before: "BeforeContinue");
            patches.Add(typeof(JobBoardScreenController), "ClaimNewShipButtonClicked", before: "BeforeClaim");
        }

        protected override bool Found => mBoard != null;

        protected override bool Look()
        {
            var board = HabCrew.InScene<JobBoardScreenController>();
            if (board == null) return false;
            var views = board.GetComponentsInParent<UIView>(true);
            mView = There(views.Length == 0 ? null : views[0], "view around the job board");
            var go = There(Its.Go.Of(board), "button to continue a ship"); var pick = There(Its.Pick.Of(board), "button to select a ship");
            mGo = go.transform.parent.gameObject;
            mGoLabel = There(GameLabels.In(go.gameObject), "text on the button to continue a ship");
            mPickLabel = There(GameLabels.In(pick.gameObject), "text on the button to select a ship");
            There(Its.InBay.Of(board), "card of the ship in the bay");
            mCard = null; mSays = null; mSwitched = false;
            mBoard = board;
            return true;
        }

        protected override void Keep(CrewSeen seen, bool news)
        {
            if (!Open) return;
            var card = Its.Selected.Of(mBoard);
            var page = PageOf(mBoard, card, out var key);
            if (card != mCard)
            {
                mLabels.Write(mCardGo, null); mLabels.Write(mCardPick, null);   // the card from before
                mCard = card;
                mCardGo = card == null ? null : GameLabels.In(Its.CardGo.Of(card)); mCardPick = card == null ? null : GameLabels.In(Its.CardPick.Of(card));
                news = true;
            }
            if (news || mSays == null || page != mPage || key != mKey) { mPage = page; mKey = key; mSays = CrewWords.Button(seen, page, key); }
            mLabels.Write(mGoLabel, mSays.Says); mLabels.Write(mPickLabel, mSays.Says); mLabels.Write(mCardGo, mSays.Says); mLabels.Write(mCardPick, mSays.Says);
            Empty(page == CrewPage.Empty && mSays.Shown);
        }

        // A guest gets ready with an empty bay too, as the host may choose a ship any time. The game's page has neither a button nor a key for it.
        void Empty(bool on)
        {
            if (on && !mGo.activeSelf) { mGo.SetActive(true); mSwitched = true; }
            if (!on) { SwitchOff(); return; }
            if (!mSwitched || Convert.ToInt32(Its.State.Of(mBoard)) != 0 || !LynxControlExtensions.GetInputWasPressed(LynxControls.Instance, FrontEndActions.FrontEndActionSet.Confirm)) return;
            LynxControlExtensions.ClearInputState(LynxControls.Instance, FrontEndActions.FrontEndActionSet.Confirm);
            Pressed(mBoard);
        }

        // On every other page the game has switched it as it should be.
        void SwitchOff()
        {
            if (!mSwitched) return;
            mSwitched = false;
            if (mPage == CrewPage.Empty && mGo != null) mGo.SetActive(false);
        }

        static CrewPage PageOf(JobBoardScreenController board, ShipCardController card, out int key)
        {
            key = 0;
            if (card == null) return CrewPage.Own;   // nothing is selected yet
            if (card.ShipPreview != null) key = HabCrew.KeyOf(card.ShipPreview);   // a story's ship too, as the host may have chosen it. The training has none
            switch (card.CardType)
            {
                case ShipCardController.ShipCardType.EmptyBay: return CrewPage.Empty;
                case ShipCardController.ShipCardType.TutorialShip: case ShipCardController.ShipCardType.IndustrialAction: return CrewPage.Own;
            }
            if (card == Its.InBay.Of(board)) return CrewPage.Bay;
            return HabCrew.Hosting || ShipBoard.Shown ? CrewPage.Listed : CrewPage.Own;
        }

        // The game would ask whether to continue with this ship, and then start.
        static bool BeforeContinue(JobBoardScreenController __instance)
        {
            if (!Pressed(__instance)) return true;
            if (!HabCrew.Asking) HabCrew.CloseSoon(__instance);   // while the question is open, the board goes on waiting
            return false;
        }

        // The same button on the page of another ship. The host may take back there what they have chosen. A guest's votes are ShipBoard.cs's.
        static bool BeforeClaim(JobBoardScreenController __instance) { return !HabCrew.Hosting || BeforeContinue(__instance); }

        // The big button of the page that is open. True: it was about the crew, and is done.
        public static bool Pressed(JobBoardScreenController board)
        {
            if (HabCrew.TestOld || !CrewScreens.Board.On || board != CrewScreens.Board.mBoard) return false;
            try
            {
                var seen = HabCrew.Look();
                if (seen == null) return false;
                if (HabCrew.Asking) return true;   // the question is open, and has the same key
                var page = PageOf(board, Its.Selected.Of(board), out var key);
                if (!HabCrew.Do(CrewWords.Button(seen, page, key).Does, key)) return false;
                CrewScreens.Again();
                return true;
            }
            catch (Exception e) { CrewScreens.Broke(e); return false; }   // the game goes on as it does without us
        }

        protected override void GiveBack()
        {
            SwitchOff();
            mCard = null; mCardGo = mCardPick = null; mSays = null;
            mLabels.GiveBack();
        }
    }
}
