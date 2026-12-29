// The game's two menus with CO-OP in them: our button among the game's, and what becomes of those while our page lies over them. The button
// is a copy of the game's OPTIONS, with its looks, sounds and keys, that the game itself knows nothing of.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using BBI.Unity.Game.UI.Config.Controllers;
using Doozy.Engine.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ShipCoop
{
    abstract class MenuPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<ButtonTextSelectionOptions, TextMeshProUGUI> Words = new Private<ButtonTextSelectionOptions, TextMeshProUGUI>("m_ButtonText");
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            MainPlace.Patch(patches.Of(typeof(MainPlace)));
            PausePlace.Patch(patches.Of(typeof(PausePlace)));
        }

        float mNextLook, mNextKept;
        Selectable mAbove, mBelow;              // with a way to ours, when the game has laid down the ways between its buttons
        Selectable mWasDown, mWasUp;
        protected Button Like;                  // the game's OPTIONS

        public UnifiedOptionsScreen Options { get; protected set; }
        public Button Ours { get; private set; }
        public bool On => Ours != null;
        public abstract string Name { get; }
        public abstract bool Here { get; }      // this menu can be there now
        public abstract bool Shows { get; }     // and the player can press ours
        public abstract bool Stays { get; }     // our page can stay open over it
        public Transform Beside => Like.transform;
        public bool Without { get; private set; }          // it isn't as we know it, and does without CO-OP until it is left. The other menu goes on

        protected abstract bool Look();         // finds the game's parts. False: not there yet. An error when one is gone
        protected abstract Transform After { get; }        // the game's button that ours goes under
        public abstract void Cover(bool ours);  // the game's own buttons go to rest while something of ours is open, and come back
        protected virtual void Added() { }
        protected virtual void Kept() { }       // a few times a second
        protected virtual void GiveBack() { }

        protected static T There<T>(T part, string what) where T : UnityEngine.Object => part != null ? part : throw new InvalidOperationException("the game's menu has no " + what + " any more");
        protected static UnifiedOptionsScreen OptionsOf(Component menu) => Resources.FindObjectsOfTypeAll<UnifiedOptionsScreen>().FirstOrDefault(o => o.gameObject.scene.IsValid() && o.transform.root == menu.transform.root);

        // In every frame while this menu can be there. pressed: what our button does.
        public void Keep(Action<MenuPlace> pressed)
        {
            if (Without) return;
            try { if (!Ready(pressed)) return; }
            catch (InvalidOperationException e) { Without = true; Coop.Instance.Log.LogWarning("The " + Name + " has no CO-OP until it is left: " + e.Message); return; }   // from There
            if (Time.unscaledTime < mNextKept) return;
            mNextKept = Time.unscaledTime + 0.3f;
            Link(); Kept();
        }

        public void Left() { Without = false; }

        // The game's parts are found, and our button is among them.
        bool Ready(Action<MenuPlace> pressed)
        {
            if (Like == null || Options == null)
            {
                if (Time.unscaledTime < mNextLook) return false;
                mNextLook = Time.unscaledTime + 1;     // it goes through everything that is loaded
                if (!Look()) return false;
            }
            if (Ours != null) return true;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == Like.gameObject) return false;   // a copy of it would always look chosen: it takes its colours from what it is at first
            Add(pressed); Added();
            return true;
        }

        void Add(Action<MenuPlace> pressed)
        {
            var aside = new GameObject("Ship Co-op"); aside.SetActive(false);
            try
            {
                var copy = UnityEngine.Object.Instantiate(Like.gameObject, aside.transform, false);
                copy.name = "Button - CO-OP";
                foreach (var words in copy.GetComponentsInChildren<LocalizedTextMeshProUGUI>(true)) UnityEngine.Object.DestroyImmediate(words);
                There(Its.Words.Of(There(copy.GetComponent<ButtonTextSelectionOptions>(), "text on its OPTIONS")), "text on its OPTIONS").text = CoopWords.Button;
                var its = There(copy.GetComponent<UIButton>(), "OPTIONS");
                its.ButtonCategory = its.ButtonName = "Ship Co-op";        // the game goes to its pages by these names
                foreach (var does in new[] { its.OnClick, its.OnDoubleClick, its.OnLongClick }) Quiet(does.OnTrigger);
                var button = copy.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent(); button.onClick.AddListener(() => pressed(this)); button.interactable = true;
                copy.transform.SetParent(Like.transform.parent, false);
                copy.transform.SetSiblingIndex(After.GetSiblingIndex() + 1);
                copy.SetActive(true);
                Ours = button;
            }
            finally { UnityEngine.Object.Destroy(aside); }
        }

        // Its sounds stay, and everything else that a click on it does goes.
        static void Quiet(Doozy.Engine.UI.Base.UIAction does)
        {
            if (does == null) return;
            if (does.GameEvents != null) does.GameEvents.Clear();
            if (does.Event == null) return;
            for (var i = 0; i < does.Event.GetPersistentEventCount(); i++)
            {
                var on = does.Event.GetPersistentTarget(i);
                if (on == null || on.GetType().Name != "TriggerableAudioTableAction") does.Event.SetPersistentListenerState(i, UnityEventCallState.Off);
            }
        }

        // The way with the keys. Usually they find the next button by where it is, but the game can also say for each where up and down lead.
        void Link()
        {
            if (Like.navigation.mode != Navigation.Mode.Explicit) return;
            var all = Ours.transform.parent.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.GetComponent<Selectable>()).Where(b => b != null).ToList();
            var at = all.IndexOf(Ours); if (at < 0) return;
            Selectable above = at > 0 ? all[at - 1] : null, below = at < all.Count - 1 ? all[at + 1] : null;
            if (above == mAbove && below == mBelow) return;
            Unlink();
            mAbove = above; mBelow = below;
            if (above != null) { mWasDown = above.navigation.selectOnDown; Way(above, n => { n.selectOnDown = Ours; return n; }); }
            if (below != null) { mWasUp = below.navigation.selectOnUp; Way(below, n => { n.selectOnUp = Ours; return n; }); }
            Way(Ours, n => { n.mode = Navigation.Mode.Explicit; n.selectOnUp = above; n.selectOnDown = below; return n; });
        }

        static void Way(Selectable of, Func<Navigation, Navigation> change) { of.navigation = change(of.navigation); }

        void Unlink()
        {
            if (mAbove != null) Way(mAbove, n => { n.selectOnDown = mWasDown; return n; });
            if (mBelow != null) Way(mBelow, n => { n.selectOnUp = mWasUp; return n; });
            mAbove = mBelow = mWasDown = mWasUp = null;
        }

        public void LetGo()
        {
            if (Ours == null) { Ours = null; return; }
            Unlink();
            GiveBack();
            UnityEngine.Object.Destroy(Ours.gameObject);
            Ours = null;
        }

        // The key that opens a page works on whatever is chosen. So ours is again, once the page is gone.
        public void Choose() { if (Ours != null && Ours.isActiveAndEnabled && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(Ours.gameObject); }
    }

    // The main menu, once a career has been chosen.
    sealed class MainPlace : MenuPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<DoozyUIViewButtonManager, GameObject> Column = new Private<DoozyUIViewButtonManager, GameObject>("m_ButtonLayout");
        }

        public static new void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        const string OptionsName = "Button - OPTIONS", FreePlay = "Button - FREE PLAY", ViewName = "MainMenu";

        UIView mView;
        CanvasGroup mGroup;
        VerticalLayoutGroup mColumn; float mGap;
        bool mCovered, mWasOpen;
        TextMeshProUGUI mLine;

        public override string Name => "main menu";
        public override bool Here => Game.AtMainMenu;
        public override bool Shows => On && mView.IsVisible && Ours.gameObject.activeInHierarchy && Options != null && !Options.isActiveAndEnabled;   // the game's options open beside this menu, which stays in sight
        public override bool Stays => Here && Options != null;
        protected override Transform After { get { var free = Like.transform.parent.Find(FreePlay); return free != null ? free : Like.transform; } }

        protected override bool Look()
        {
            var menus = Resources.FindObjectsOfTypeAll<DoozyUIViewButtonManager>().Where(m => m.gameObject.scene.IsValid() && Its.Column.Of(m) != null).ToArray();
            var menu = menus.FirstOrDefault(m => Its.Column.Of(m).transform.Find(OptionsName) != null);
            if (menu == null) return menus.Any(Open) ? throw new InvalidOperationException("the game's menu has no OPTIONS any more") : false;
            var column = Its.Column.Of(menu).transform;
            var like = There(column.Find(OptionsName).GetComponent<Button>(), "OPTIONS");
            mView = There(menu.GetComponent<UIView>(), "view"); mGroup = There(mView.GetComponent<CanvasGroup>(), "group for its buttons"); mColumn = There(column.GetComponent<VerticalLayoutGroup>(), "column of buttons");
            Options = There(OptionsOf(menu), "page of options");
            Like = like;   // last: until then nothing was found
            return true;
        }

        static bool Open(DoozyUIViewButtonManager menu) { var view = menu.GetComponent<UIView>(); return view != null && view.ViewName == ViewName && view.IsVisible; }

        protected override void Added() { mGap = mColumn.spacing; mCovered = false; }

        // Another mod can add a button to the same column, at any time.
        protected override void Kept()
        {
            var many = 0;
            foreach (Transform part in mColumn.transform) if (part.gameObject.activeSelf && part.GetComponent<Selectable>() != null) many++;
            var gap = Mathf.Min(mGap, CoopChoices.Gap(many));
            if (mColumn.spacing != gap) mColumn.spacing = gap;
            if (CoopChoices.LineInMainMenu) Line();
        }

        void Line()
        {
            if (mLine == null)
            {
                mLine = Ui.Label(Ours.transform, "", 21, Color.white, "SemiBold", TextAlignmentOptions.MidlineLeft);
                mLine.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; mLine.enableWordWrapping = false; mLine.fontStyle = FontStyles.UpperCase;
                Ui.Place(mLine, 120, 0, 900, 36);
            }
            var says = Coop.Instance.Connected || Coop.Instance.Session != null ? CoopWords.Line(Coop.Instance.CoopNow()) : "";
            if (mLine.text != says) mLine.text = says;
        }

        // They stay in sight beside our page, as beside the game's options. The keys work only on what is chosen, and that is nothing while our page is open. This keeps the mouse off them.
        public override void Cover(bool ours)
        {
            if (mGroup == null || mCovered == ours) return;
            mCovered = ours;
            if (ours) mWasOpen = mGroup.blocksRaycasts;
            mGroup.blocksRaycasts = !ours && mWasOpen;
        }

        protected override void GiveBack() { if (mColumn != null) mColumn.spacing = mGap; }
    }

    // The pause menu, in a ship and in the Hab.
    sealed class PausePlace : MenuPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<PauseMenuController, Button[]> Resting = new Private<PauseMenuController, Button[]>("mMainInteractionButtons");   // all of its buttons: they rest while one of its pages is open
            public static readonly Private<PauseMenuController, bool> Rests = new Private<PauseMenuController, bool>("mControlsLocked");   // and that is now. A button alone doesn't tell: each one also rests for a moment when it is clicked
        }

        public static new void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        const string OptionsName = "Options_Button";   // the game's own m_PauseMenuButtons says for each what it is, but it is always empty: no button has that script any more
        const string DarkName = "Black Overlay";       // over all of this menu but its buttons. The game puts it on for as long as one of its pages is open

        PauseMenuController mMenu;
        GameObject mDark;                              // or null: then our page goes without
        TextMeshProUGUI mGoesOn, mLine, mValues;

        public override string Name => "pause menu";
        public override bool Here => !Game.Loading && !Game.AtMainMenu && PauseMenuController.Instance != null;
        public override bool Shows => On && mMenu.IsShowing && !Its.Rests.Of(mMenu) && Ours.gameObject.activeInHierarchy;
        public override bool Stays => Here && mMenu != null && mMenu.IsShowing;
        protected override Transform After { get { var at = Like.transform.GetSiblingIndex(); return at > 0 ? Like.transform.parent.GetChild(at - 1) : Like.transform; } }   // above OPTIONS

        protected override bool Look()
        {
            var menu = PauseMenuController.Instance; var all = Its.Resting.Of(menu);
            if (all == null) return false;   // it hasn't been on yet
            var like = There(all.FirstOrDefault(b => b != null && b.name == OptionsName), "OPTIONS");
            Options = There(OptionsOf(menu), "page of options");
            var dark = Column(like).parent.Find(DarkName); mDark = dark == null ? null : dark.gameObject;
            mMenu = menu;
            Like = like;
            return true;
        }

        static Transform Column(Button like) => like.transform.parent.parent;

        protected override void Added() { Ours.interactable = !Its.Rests.Of(mMenu); Its.Resting.Set(mMenu, Its.Resting.Of(mMenu).Concat(new[] { Ours }).ToArray()); }

        // As the game does it for a page of its own: it waits for no other key meanwhile, none of its buttons can be clicked, and the rest of the menu lies in the dark.
        public override void Cover(bool ours)
        {
            if (mMenu == null) return;
            if (ours) mMenu.DisableMainButtonNavigation(); else mMenu.EnableMainButtonNavigation();
            if (mDark != null) mDark.SetActive(ours);
        }

        public void Close() { if (mMenu != null && mMenu.IsShowing) mMenu.HidePauseMenu(); }

        public bool SaysGoesOn => mGoesOn != null && mGoesOn.isActiveAndEnabled && mGoesOn.text != "";

        // Under the player's money: that the work goes on, who is there, and that values aren't as usual. As texts of the menu itself, under its pages.
        protected override void Kept()
        {
            if (!mMenu.IsShowing || !Ui.Ready) return;
            if (mLine == null)
            {
                var over = mDark != null ? mDark.transform : Column(Like);
                mGoesOn = Text(over, 22, new Color32(0xe7, 0xba, 0x29, 255), "Bold", 176); mLine = Text(over, 18, new Color32(0xc9, 0xc2, 0xa8, 255), "Medium", 206); mValues = Text(over, 18, new Color32(0x7d, 0x6a, 0x2a, 255), "Medium", 230);
            }
            var coop = Coop.Instance; var tuned = Dials.List.Tuned;
            Say(mGoesOn, RunsOn.Together ? CoopWords.GoesOn : "");
            Say(mLine, coop.Session == null ? "" : CoopWords.Button + ": " + CoopWords.Line(coop.CoopNow()));
            Say(mValues, tuned == 0 ? "" : DialList.Many(tuned));
        }

        static void Say(TextMeshProUGUI text, string says) { if (text.text != says) text.text = says; }

        // From the right end of the screen, where the money is. over: what lies over it, so that it is in the dark behind the menu's pages, like the money.
        static TextMeshProUGUI Text(Transform over, float size, Color color, string weight, float down)
        {
            var text = Ui.Label(over.parent, "", size, color, weight, TextAlignmentOptions.MidlineLeft);
            text.name = "Ship Co-op line"; text.enableWordWrapping = false; text.overflowMode = TextOverflowModes.Ellipsis; text.fontStyle = FontStyles.UpperCase;
            text.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var at = text.rectTransform; at.anchorMin = at.anchorMax = Vector2.one; at.pivot = new Vector2(0, 1); at.anchoredPosition = new Vector2(-618, -down); at.sizeDelta = new Vector2(590, 28);
            text.margin = new Vector4(0, -8, 0, -8);   // a line that is higher than its box isn't shown at all, and at 22 it is
            text.transform.SetSiblingIndex(over.GetSiblingIndex());
            return text;
        }

        protected override void GiveBack()
        {
            if (mMenu != null) Its.Resting.Set(mMenu, Its.Resting.Of(mMenu).Where(b => b != Ours).ToArray());
            foreach (var text in new[] { mGoesOn, mLine, mValues }) if (text != null) UnityEngine.Object.Destroy(text.gameObject);
            mGoesOn = mLine = mValues = null;
        }
    }
}
