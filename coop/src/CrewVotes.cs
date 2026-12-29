// The votes on the job board. On a ship's page a line below its last owner says who would like it, and the card of the ship that the host
// has chosen for the next shift has the tab that the game puts on new ships.
using System.Collections.Generic;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    sealed class CrewVotes : CrewPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<JobBoardScreenController, LocalizedTextMeshProUGUI> Owner = new Private<JobBoardScreenController, LocalizedTextMeshProUGUI>("m_ShipLastOwnerField");
            public static readonly Private<JobBoardScreenController, GameObject> Page = new Private<JobBoardScreenController, GameObject>("m_RegularShipContentContainer");
            public static readonly Private<JobBoardScreenController, List<ShipCardController>> Cards = new Private<JobBoardScreenController, List<ShipCardController>>("m_AvailableShipsCardControllers"), Story = new Private<JobBoardScreenController, List<ShipCardController>>("m_IndustrialActionShipCardControllers");
            public static readonly Private<ShipCardController, GameObject> Tab = new Private<ShipCardController, GameObject>("m_NewShipHeader");
            public static readonly Private<ShipCardController, TextMeshProUGUI> TabText = new Private<ShipCardController, TextMeshProUGUI>("m_NewShipHeaderText");
        }

        const float Wide = 690;                // up to the hazards

        JobBoardScreenController mBoard;
        RectTransform mLike;                   // the line of the last owner
        GameObject mPage;
        RectTransform mLine;
        TextMeshProUGUI mNames;
        string mSays = "";
        int mKey = -1;
        ShipCardController mNext;              // the card with the tab
        string mWas;                           // what the game has on that tab

        public override string Name => "votes";
        public string Says => mLine != null && mLine.gameObject.activeInHierarchy ? mSays : "";   // for tests
        public string Next => mNext == null || mNext.ShipPreview == null ? "" : mNext.ShipPreview.ShipName;   // the same

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        protected override bool Found => mBoard != null;

        protected override bool Look()
        {
            mLine = null; mNames = null; mNext = null; mKey = -1; mSays = "";
            var board = HabCrew.InScene<JobBoardScreenController>();
            if (board == null) return false;
            mLike = (RectTransform)There(There(Its.Owner.Of(board), "last owner on a ship's page").transform.parent, "line for the last owner");
            There(mLike.GetComponent<HorizontalLayoutGroup>(), "layout of the line for the last owner");
            mPage = There(Its.Page.Of(board), "page of a ship");
            There(Its.Cards.Of(board), "list of the ships' cards");
            mBoard = board;   // last: until then nothing was found
            return true;
        }

        protected override void Keep(CrewSeen seen, bool news)
        {
            var board = CrewScreens.Board;
            if (!board.Open) return;
            Tab(seen.Chosen);
            if (news || board.Key != mKey) { mKey = board.Key; mSays = CrewWords.Votes(seen, mKey); if (mNames != null) mNames.text = mSays; }
            var shown = mSays != "" && mPage.activeInHierarchy;
            if (shown && mLine == null) Make();
            if (mLine == null) return;
            if (mLine.gameObject.activeSelf != shown) mLine.gameObject.SetActive(shown);
            if (shown) mLine.position = mLike.TransformPoint(new Vector3(mLike.rect.xMin, mLike.rect.yMin));
        }

        // Last on the page, so that the ship's picture is behind it, and out of its layout, so that nothing moves for it.
        void Make()
        {
            mLine = (RectTransform)GameCopy.Of(mLike.gameObject, mPage.transform, "Ship Co-op votes for this ship").transform;
            var element = mLine.GetComponent<LayoutElement>(); if (element == null) element = mLine.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = true;
            mLine.anchorMin = mLine.anchorMax = mLine.pivot = new Vector2(0, 1);
            mLine.sizeDelta = new Vector2(Wide, 31);
            var texts = mLine.GetComponentsInChildren<TextMeshProUGUI>(true);
            if (texts.Length < 2) throw new System.InvalidOperationException("the line for the last owner has only " + texts.Length + " texts");
            texts[0].text = "Votes:";
            mNames = texts[1];
            GameCopy.Plain(mNames, mNames.alignment);
            mNames.enableAutoSizing = true; mNames.fontSizeMin = 16; mNames.fontSizeMax = mNames.fontSize;   // four long names: smaller first, and then dots
            var room = mNames.GetComponent<LayoutElement>(); if (room == null) room = mNames.gameObject.AddComponent<LayoutElement>();
            room.minWidth = room.preferredWidth = 0; room.flexibleWidth = 1; room.minHeight = room.preferredHeight = 31;
            mNames.text = mSays;
        }

        // The game writes its cards again whenever the board changes, so this looks at them in every frame.
        void Tab(int chosen)
        {
            var next = chosen == 0 ? null : Card(Its.Cards.Of(mBoard), chosen) ?? Card(Its.Story.Of(mBoard), chosen);
            if (next != mNext) { TabBack(); mNext = next; mWas = null; }
            if (mNext == null) return;
            var tab = Its.Tab.Of(mNext); var text = Its.TabText.Of(mNext);
            if (text.text != CrewWords.NextShift) { mWas = text.text; text.text = CrewWords.NextShift; }
            if (!tab.activeSelf) tab.SetActive(true);
        }

        static ShipCardController Card(List<ShipCardController> cards, int key)
        {
            if (cards != null) foreach (var card in cards) if (card != null && card.gameObject.activeSelf && card.ShipPreview != null && HabCrew.KeyOf(card.ShipPreview) == key) return card;
            return null;
        }

        void TabBack()
        {
            if (mNext == null) return;
            var text = Its.TabText.Of(mNext);
            if (mWas != null && text.text == CrewWords.NextShift) text.text = mWas;
            Its.Tab.Of(mNext).SetActive(mNext.CardType == ShipCardController.ShipCardType.NewShip);
            mNext = null;
        }

        protected override void GiveBack()
        {
            TabBack();
            if (mLine != null) Object.Destroy(mLine.gameObject);
            mLine = null; mNames = null; mKey = -1; mSays = "";
        }
    }
}
