// A question in the game's own question box, over one of its menus. It is a copy of that box, and not the box itself: the game's stops time
// and changes what state the game is in, and while others are working in the ship it may do neither.
using System;
using System.Linq;
using BBI.Unity.Game;
using BBI.Unity.Game.UI.Config.Controllers;
using Doozy.Engine.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    sealed class MenuBox
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<UnifiedOptionsScreen, PromptPopupSender> Sender = new Private<UnifiedOptionsScreen, PromptPopupSender>("m_UnsavedChangesPrompt");
            public static readonly Private<PromptPopupSender, PromptPopup> Box = new Private<PromptPopupSender, PromptPopup>("m_PopupPrefab");
            public static readonly Private<LynxPopup, LocalizedTextMeshProUGUI> Title = new Private<LynxPopup, LocalizedTextMeshProUGUI>("m_TitleText"), Text = new Private<LynxPopup, LocalizedTextMeshProUGUI>("m_MessageText");
            public static readonly Private<PromptPopup, LocalizedTextMeshProUGUI> Yes = new Private<PromptPopup, LocalizedTextMeshProUGUI>("m_OnConfirmLabel"), No = new Private<PromptPopup, LocalizedTextMeshProUGUI>("m_OnDeclineLabel");
            public static readonly Private<PromptPopup, Image> Filling = new Private<PromptPopup, Image>("m_PressAndHoldFillImage");
            public static readonly Private<PromptPopup, float> Long = new Private<PromptPopup, float>("m_TimeForPressAndHold");
        }

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        const int Over = 450;   // above the game's menus and the page that asks, and below the F8 menu (500) and F9's box (600), which can be opened over it

        public readonly CoopQuestion Asks;
        readonly GameObject mBox;
        readonly Canvas mCanvas;
        readonly MenuKeyPicture[] mKeys;
        RectTransform mYes, mNo; Image mYesKey, mNoKey, mFilling;   // not the buttons themselves: GameCopy takes those off
        float mLong = 1, mHeld;
        bool mDown;              // the mouse went down on Yes, and hasn't let go
        bool mFree;              // the key for Yes has been let go since the box is there: it may be what opened it

        public bool There => mBox != null;   // it goes with the scene that it is in
        public float Held => mHeld;          // for tests: how much of the time to hold is over, 0 to 1
        public Vector3 YesAt => Middle(mYes);   // the same: where it is on the screen
        public Vector3 NoAt => Middle(mNo);     // the same

        public MenuBox(UnifiedOptionsScreen options, Transform beside, CoopQuestion asks)
        {
            Asks = asks;
            var like = Its.Sender.Of(options) ?? throw new InvalidOperationException("the game has no question about changes that aren't saved any more"); var box = Need(Its.Box.Of(like), "question box");
            var root = beside.GetComponentsInParent<Canvas>(true)[0].rootCanvas;
            mBox = new GameObject("Ship Co-op question", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster)) { layer = root.gameObject.layer };
            try
            {
                mBox.transform.SetParent(root.transform, false); Ui.Stretch(mBox.transform);
                mCanvas = mBox.GetComponent<Canvas>(); mCanvas.overrideSorting = true; mCanvas.sortingLayerID = root.sortingLayerID; mCanvas.sortingOrder = Over;
                mCanvas.additionalShaderChannels = root.additionalShaderChannels;
                var behind = Ui.Fill(mBox.transform, "Behind", new Color(0, 0, 0, 0.55f)); Ui.Stretch(behind); behind.raycastTarget = true;   // nothing behind it is clicked
                GameCopy.Of(box.gameObject, mBox.transform, "Question", Shape).SetActive(true);
                mCanvas = root;
                mKeys = new[] { new MenuKeyPicture(mYesKey, MenuKeys.Key.Yes), new MenuKeyPicture(mNoKey, MenuKeys.Key.No) };
            }
            catch { UnityEngine.Object.Destroy(mBox); throw; }
        }

        static T Need<T>(T part, string what) where T : UnityEngine.Object => part != null ? part : throw new InvalidOperationException("the game has no " + what + " any more");

        void Shape(GameObject copy)
        {
            var its = copy.GetComponent<PromptPopup>();
            var title = Label(Its.Title.Of(its), "title"); var text = Label(Its.Text.Of(its), "text");
            var yes = Label(Its.Yes.Of(its), "Yes"); var no = Label(Its.No.Of(its), "No");
            mYes = (RectTransform)Need(yes.GetComponentsInParent<Button>(true).FirstOrDefault(), "button for Yes").transform; mNo = (RectTransform)Need(no.GetComponentsInParent<Button>(true).FirstOrDefault(), "button for No").transform;
            mYesKey = Key(mYes); mNoKey = Key(mNo);
            mFilling = Its.Filling.Of(its); mLong = Mathf.Max(0.3f, Its.Long.Of(its));
            MenuPage.Bare(mYes.gameObject); MenuPage.Bare(mNo.gameObject);
            foreach (var words in copy.GetComponentsInChildren<LocalizedTextMeshProUGUI>(true)) UnityEngine.Object.DestroyImmediate(words);
            foreach (var label in new[] { title, text, yes, no }) label.richText = false;
            title.text = Asks.Title; text.text = Asks.Text; yes.text = Asks.Yes; no.text = Asks.No;
            mYes.gameObject.SetActive(Asks.Yes != ""); mNo.gameObject.SetActive(true);
            if (mFilling != null) { mFilling.gameObject.SetActive(Asks.Hold); mFilling.fillAmount = 0; }
            foreach (var view in copy.GetComponentsInChildren<UIView>(true)) { var group = view.GetComponent<CanvasGroup>(); if (group != null) group.alpha = 1; var on = view.GetComponent<Canvas>(); if (on != null) on.enabled = true; }
            var place = (RectTransform)copy.transform; place.anchoredPosition3D = Vector3.zero; place.localRotation = Quaternion.identity; place.localScale = Vector3.one;   // as the game does before it shows one
        }

        static TextMeshProUGUI Label(LocalizedTextMeshProUGUI words, string what) => Need(Need(words, what + " in its question box").GetComponent<TextMeshProUGUI>(), "text for " + what + " in its question box");
        static Image Key(Component button) => Need(MenuKeys.On(button), "picture of a key in its question box");

        Camera Eye => mCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : mCanvas.worldCamera;
        bool On(RectTransform part) => part.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(part, Ui.Mouse, Eye);
        Vector3 Middle(RectTransform part) => RectTransformUtility.WorldToScreenPoint(Eye, part.TransformPoint(part.rect.center));

        // Null until there is an answer. counts: whether a click does by now, and a key that is held.
        public bool? Update(MenuPress press, bool counts)
        {
            foreach (var key in mKeys) key.Update();
            var click = counts && Ui.Pressed;
            if (click && On(mNo)) return false;
            if (click && On(mYes)) mDown = true;
            if (!Ui.Held) mDown = false;
            if (press.No) return false;
            if (Asks.Yes == "") return press.Yes ? false : (bool?)null;    // there is only one button, and either key closes it
            if (!Asks.Hold) return press.Yes || mDown ? true : (bool?)null;
            mFree |= counts && !press.Holds;
            mHeld = (press.Holds && mFree) || (mDown && On(mYes)) ? mHeld + Time.unscaledDeltaTime / mLong : 0;
            if (mFilling != null) mFilling.fillAmount = mHeld;
            return mHeld >= 1 ? true : (bool?)null;
        }

        public void Close() { if (mBox != null) UnityEngine.Object.Destroy(mBox); }
    }
}
