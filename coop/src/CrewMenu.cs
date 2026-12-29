// The crew in the main menu: a second card beside the player's profile, for a guest who is there while the others are in the Hab. It is a
// copy of the profile's own, with other lines. There is nothing to press: to come along they choose or start a career.
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    sealed class CrewMenu : CrewPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<FrontEndProfileUIController, FrontEndProfileInfo> Card = new Private<FrontEndProfileUIController, FrontEndProfileInfo>("m_ProfileInfoBox");
            public static readonly Private<FrontEndProfileInfo, GameObject> Filled = new Private<FrontEndProfileInfo, GameObject>("m_ExistingProfileContainer");
            public static readonly Private<FrontEndProfileInfo, TextMeshProUGUI> User = new Private<FrontEndProfileInfo, TextMeshProUGUI>("m_UserNameText");
        }

        const float Left = 14, Across = 432;   // on a card of 460 by 290

        FrontEndProfileInfo mLike;
        GameObject mCard;
        TextMeshProUGUI[] mLabels, mNames, mStates;

        public override string Name => "crew's card in the main menu";
        public override bool InMenu => true;
        public string Says => mCard == null || !mCard.activeInHierarchy ? "" : string.Join("; ", System.Array.ConvertAll(System.Array.FindAll(new[] { 0, 1, 2, 3 }, i => mLabels[i].gameObject.activeSelf), i => mLabels[i].text + " " + mNames[i].text + " " + mStates[i].text));   // for tests

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        protected override bool Found => mLike != null;

        protected override bool Look()
        {
            mCard = null;
            var menu = HabCrew.InScene<FrontEndProfileUIController>();
            if (menu == null) return false;
            var like = There(Its.Card.Of(menu), "card of the player's profile");
            There(Its.User.Of(like), "name on the card of the player's profile"); There(like.transform.parent, "place for the card of the player's profile");
            Header(There(Its.Filled.Of(like), "side of the profile's card with a career").transform);
            mLike = like;   // last: until then nothing was found
            return true;
        }

        static Transform Header(Transform filled) { return There(filled.Find("Card Header"), "header on the card of the player's profile"); }

        protected override void Keep(CrewSeen seen, bool news)
        {
            if (mCard == null) { mCard = GameCopy.Of(mLike.gameObject, mLike.transform.parent, "Ship Co-op crew", Shape); mCard.transform.SetAsLastSibling(); mCard.SetActive(true); news = true; }
            if (!news) return;
            var rows = CrewWords.Menu(seen);
            for (var i = 0; i < mLabels.Length; i++)
            {
                var on = i < rows.Length; var y = rows.Length > 3 ? 46 + 38 * i : 52 + 46 * i;   // four of them end at 194
                foreach (var text in new[] { mLabels[i], mNames[i], mStates[i] }) text.gameObject.SetActive(on);
                if (!on) continue;
                mLabels[i].text = rows[i].Label; mNames[i].text = rows[i].Name; mStates[i].text = rows[i].Says;
                mStates[i].color = rows[i].Ready ? mNames[i].color : mLabels[i].color;
                Ui.Place(mLabels[i], Left, y, Across, 14); Ui.Place(mNames[i], Left, y + 14, 250, 20); Ui.Place(mStates[i], Left + 250, y + 14, Across - 250, 20);
            }
        }

        // The header, with another word, and the strip at the bottom stay. Between them our lines take the place of the game's.
        void Shape(GameObject part)
        {
            var info = part.GetComponent<FrontEndProfileInfo>(); var filled = Its.Filled.Of(info).transform; var name = Its.User.Of(info);
            GameCopy.Only(part.transform, filled);
            There(Header(filled).GetComponentInChildren<TextMeshProUGUI>(true), "text on the header of the profile's card").text = CrewWords.Title;
            var content = There(filled.Find("Card Content"), "middle of the profile's card"); var label = There(name.transform.parent.Find("Name Label"), "label on the profile's card").GetComponent<TextMeshProUGUI>();
            mLabels = new TextMeshProUGUI[Session.MaxPlayers]; mNames = new TextMeshProUGUI[Session.MaxPlayers]; mStates = new TextMeshProUGUI[Session.MaxPlayers];
            for (var i = 0; i < Session.MaxPlayers; i++)
            {
                mLabels[i] = Line(label, filled, TextAlignmentOptions.MidlineLeft); mLabels[i].fontSize = 13;
                mNames[i] = Line(name, filled, TextAlignmentOptions.MidlineLeft); mStates[i] = Line(name, filled, TextAlignmentOptions.MidlineRight);
            }
            var foot = Line(name, filled, TextAlignmentOptions.MidlineLeft);
            foot.text = CrewWords.JoinFirst; foot.fontSize = 14; foot.fontStyle = FontStyles.Normal;
            Ui.Place(foot, Left, 204, Across, 18);   // the strip at the bottom begins at 231
            GameCopy.Only(content);   // it goes on taking up the space
        }

        static TextMeshProUGUI Line(TextMeshProUGUI like, Transform to, TextAlignmentOptions align)
        {
            var text = Object.Instantiate(like.gameObject, to, false).GetComponent<TextMeshProUGUI>();
            text.name = "Ship Co-op text"; text.gameObject.SetActive(true);
            var element = text.GetComponent<LayoutElement>(); if (element == null) element = text.gameObject.AddComponent<LayoutElement>();
            element.ignoreLayout = true;
            GameCopy.Plain(text, align);
            return text;
        }

        protected override void GiveBack()
        {
            if (mCard != null) Object.Destroy(mCard);
            mCard = null;
        }
    }
}
