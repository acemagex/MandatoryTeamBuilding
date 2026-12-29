// A page in the game's menus that looks like its options: a copy of that page, with tabs and rows of ours. The rows are copies of the
// game's four kinds, and nothing of the game's runs on them. What they say is in Core\CoopWords.cs, and CoopScreens.cs does what is pressed.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using BBI.Unity.Game.UI.Config.Controllers;
using Carbon.Audio.Unity;
using Doozy.Engine.Themes;
using Doozy.Engine.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    enum MenuPart { None, Row, Less, More, Slider, Tab, Before, Next, Back }

    sealed class MenuPage
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<UnifiedOptionsScreen, GenericTab[]> Tabs = new Private<UnifiedOptionsScreen, GenericTab[]>("m_OptionTabs");
            public static readonly Private<UnifiedOptionsScreen, UIView[]> Screens = new Private<UnifiedOptionsScreen, UIView[]>("m_OptionScreenUIViews");
            public static readonly Private<UnifiedOptionsScreen, UnityWwiseObjectIDWrapper> TabSound = new Private<UnifiedOptionsScreen, UnityWwiseObjectIDWrapper>("m_OnTabAudioEvent");
            public static readonly Private<GenericTab, TextMeshProUGUI> TabText = new Private<GenericTab, TextMeshProUGUI>("m_TabText");
            public static readonly Private<GenericTab, Image> TabFill = new Private<GenericTab, Image>("m_ButtonImage");
            public static readonly Private<OptionEntry, TextMeshProUGUI> Name = new Private<OptionEntry, TextMeshProUGUI>("m_OptionNameText"), Restart = new Private<OptionEntry, TextMeshProUGUI>("m_RequiredText"),
                TitleOnly = new Private<OptionEntry, TextMeshProUGUI>("m_TitleScreenOnlyText");
            public static readonly Private<OptionEntry, UIButton> Behind = new Private<OptionEntry, UIButton>("m_BackgroundButton");
            public static readonly Private<OptionEntryBool, TextMeshProUGUI> OnOff = new Private<OptionEntryBool, TextMeshProUGUI>("m_EnabledDisabledText");
            public static readonly Private<OptionEntryBool, Image> Frame = new Private<OptionEntryBool, Image>("m_ToggleFrame"), Fill = new Private<OptionEntryBool, Image>("m_ToggleFill");
            public static readonly Private<OptionEntryList, TextMeshProUGUI> Chosen = new Private<OptionEntryList, TextMeshProUGUI>("m_ListText");
            public static readonly Private<OptionEntryList, Button> Left = new Private<OptionEntryList, Button>("m_LeftButton"), Right = new Private<OptionEntryList, Button>("m_RightButton");
            public static readonly Private<OptionEntryList, UnityWwiseObjectIDWrapper> TurnSound = new Private<OptionEntryList, UnityWwiseObjectIDWrapper>("m_OptionCycledSFX");
            public static readonly Private<OptionEntrySlider, TextMeshProUGUI> Value = new Private<OptionEntrySlider, TextMeshProUGUI>("m_ValueText");
            public static readonly Private<OptionEntrySlider, Image> Line = new Private<OptionEntrySlider, Image>("m_SliderBGGraphic"), Knob = new Private<OptionEntrySlider, Image>("m_SliderHandleGraphic");
        }

        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); }

        const float High = 50, Step = 65, Inset = 40, KnobWide = 10, PressWide = 157;   // of the game's rows. Inset: at the right, for the bar that shows how far down one is
        static readonly Color sYellow = Rgb(0xe7ba29), sGrey = Rgb(0x7d6a2a), sDark = Rgb(0x181818), sPale = Rgb(0xc9c2a8), sOnYellow = Rgb(0x3a3010), sSlow = Rgb(0xe08a3c);
        static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        // One place on the page, in one of the shapes.
        sealed class Row
        {
            public GameObject It;
            public Image Lit, Suit, Frame, Fill, Black, Left, Right, Line, Knob;
            public TextMeshProUGUI Name, Tag, Says, Signal, Press;
            public string State;
        }

        readonly UnifiedOptionsScreen mLike;
        readonly Dictionary<CoopShape, GameObject> mLikes = new Dictionary<CoopShape, GameObject>();
        readonly Dictionary<CoopShape, Row>[] mRows = new Dictionary<CoopShape, Row>[CoopCursor.Fits];
        readonly Row[] mShown = new Row[CoopCursor.Fits];
        readonly List<MenuKeyPicture> mKeys = new List<MenuKeyPicture>();
        GameObject mPage;
        RectTransform mList, mBar, mGrip;
        Image[] mTabs; TextMeshProUGUI[] mTabWords; Transform[] mTabPlaces;
        Image mFrame;
        Component mBack, mBefore, mNext;
        TextMeshProUGUI mAbout, mStamp;
        Canvas mCanvas;

        public bool There => mPage != null;                 // it goes with the scene that it is in
        public Transform Root => mPage.transform;
        public string Says => string.Join("\n", mShown.Where(r => r != null).Select(r => string.Join(" ", new[] { r.Name, r.Tag, r.Signal, r.Says, r.Press }.Where(t => t != null && t.gameObject.activeSelf).Select(t => t.text).ToArray())).ToArray());   // for tests
        public string About => mAbout.text;                 // the same

        // like: the game's options in this menu. menu: one of the buttons beside them, which isn't to be copied with them.
        public MenuPage(UnifiedOptionsScreen like, Transform menu)
        {
            mLike = like;
            Kinds();
            var top = like.GetComponentsInParent<UIView>(true).Last(v => !menu.IsChildOf(v.transform));   // with what the game puts behind them
            mPage = GameCopy.Of(top.gameObject, top.transform.parent, "Ship Co-op page", copy => Shape(copy, top.gameObject));
            mPage.SetActive(true);
            mCanvas = mPage.GetComponentsInParent<Canvas>(true)[0].rootCanvas;
            mPage.AddComponent<GraphicRaycaster>(); mFrame.raycastTarget = true;   // so that nothing behind it is clicked
        }

        static T Need<T>(T part, string what) where T : UnityEngine.Object => part != null ? part : throw new InvalidOperationException("the game's options have no " + what + " any more");

        // One of each of the game's kinds of rows, from whichever tab has it.
        void Kinds()
        {
            var all = Need(mLike.transform.parent, "page").gameObject;
            mLikes[CoopShape.Switch] = Need(all.GetComponentInChildren<OptionEntryBool>(true), "switch").gameObject;
            mLikes[CoopShape.List] = mLikes[CoopShape.Words] = Need(all.GetComponentInChildren<OptionEntryList>(true), "list").gameObject;
            mLikes[CoopShape.Slider] = Need(all.GetComponentInChildren<OptionEntrySlider>(true), "slider").gameObject;
            mLikes[CoopShape.Button] = Need(all.GetComponentInChildren<OptionEntryButton>(true), "row with a button").gameObject;
            var rows = mLikes[CoopShape.Switch].transform.parent;
            mLikes[CoopShape.Head] = Need(rows.Cast<Transform>().FirstOrDefault(r => r.GetComponent<OptionEntry>() == null && r.GetComponentInChildren<TextMeshProUGUI>(true) != null), "head over its rows").gameObject;
        }

        // ---- The page

        void Shape(GameObject copy, GameObject like)
        {
            Settle(copy, like);
            var its = copy.GetComponentInChildren<UnifiedOptionsScreen>(true); var group = its.transform.parent;
            var tabs = Its.Tabs.Of(its); var screen = Need(Its.Screens.Of(its)[0], "first page").transform; var body = screen.parent;
            if (tabs == null || tabs.Length < CoopWords.Tabs.Length) throw new InvalidOperationException("the game's options have fewer tabs");
            var row = tabs[0].transform.parent; var arrows = row.Cast<Transform>().Where(t => t.GetComponent<GenericTab>() == null && t.GetComponent<Button>() != null).ToArray();
            if (arrows.Length != 2) throw new InvalidOperationException("the game's options have no arrows beside their tabs any more");
            var frame = Need(group.Find("Background"), "frame"); var back = Need(group.Find("Control Prompt Row/Button Prompt - Back"), "word for going back"); var foot = back.parent;
            mTabs = new Image[CoopWords.Tabs.Length]; mTabWords = new TextMeshProUGUI[mTabs.Length]; mTabPlaces = new Transform[mTabs.Length];
            var wide = (((RectTransform)tabs[0].transform).sizeDelta.x * tabs.Length + 14 * (tabs.Length - mTabs.Length)) / mTabs.Length;   // ours take up the same room
            for (var i = 0; i < mTabs.Length; i++)
            {
                var tab = (RectTransform)tabs[i].transform; mTabPlaces[i] = tab;
                mTabs[i] = Need(Its.TabFill.Of(tabs[i]), "background of a tab"); mTabWords[i] = Need(Its.TabText.Of(tabs[i]), "text on a tab");
                tab.sizeDelta = new Vector2(wide, tab.sizeDelta.y);
                var edge = tab.GetComponent<Image>();
                if (edge != null && edge != mTabs[i]) edge.enabled = false;   // the game's button makes it see-through
                Bare(tab.gameObject); GameCopy.Plain(mTabWords[i], mTabWords[i].alignment);
                mTabWords[i].fontSize = 24; mTabWords[i].text = CoopWords.Tabs[i]; mTabs[i].color = sYellow; mTabs[i].gameObject.SetActive(true);
            }
            mBefore = arrows[0]; mNext = arrows[1]; mBack = back;
            Key(arrows[0], MenuKeys.Key.Before); Key(arrows[1], MenuKeys.Key.Next); Key(back, MenuKeys.Key.No);
            Need(back.GetComponentInChildren<TextMeshProUGUI>(true), "text for going back").color = sYellow;

            mList = Ui.Rect(body, "Ship Co-op rows");       // the body's own layout makes it as big as the game's lists
            Bar(screen);
            var behind = group.GetComponentsInParent<Transform>(true).TakeWhile(t => t != copy.transform.parent).SelectMany(t => t.Cast<Transform>()).Where(t => !group.IsChildOf(t) && !t.IsChildOf(group) && t.gameObject.activeSelf && t.GetComponent<Image>() != null).ToArray();
            GameCopy.Only(copy.transform, tabs.Take(mTabs.Length).Select(t => t.transform).Concat(arrows).Concat(behind).Concat(new[] { frame, mList, back }).ToArray());

            mAbout = Ui.Label(foot, "", 20, sPale, "Medium", TextAlignmentOptions.MidlineLeft);
            mAbout.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            mAbout.overflowMode = TextOverflowModes.Ellipsis; mAbout.lineSpacing = -8;
            Ui.Stretch(mAbout); mAbout.rectTransform.offsetMin = new Vector2(54, 0); mAbout.rectTransform.offsetMax = new Vector2(-184, 0);   // from under the rows to the word for going back
            mStamp = Ui.Label(mList, Plugin.Name.ToUpperInvariant() + " " + Plugin.Version, 14, sGrey, "SemiBold", TextAlignmentOptions.MidlineRight);
            mStamp.characterSpacing = 4; mStamp.enableWordWrapping = false;
            RowAt(mStamp.rectTransform, 0);
            mFrame = Need(frame.GetComponent<Image>(), "dark page behind the rows");
        }

        // As the game shows it. Until its options are opened they are off, see-through, or at the place where they come from.
        static void Settle(GameObject copy, GameObject like)
        {
            var from = like.GetComponentsInChildren<UIView>(true); var to = copy.GetComponentsInChildren<UIView>(true);
            for (var i = 0; i < from.Length && i < to.Length; i++)
            {
                var place = (RectTransform)to[i].transform;
                if (UIView.Database.Contains(from[i])) { place.anchoredPosition3D = from[i].StartPosition; place.localScale = from[i].StartScale; }   // else it hasn't been on, and is where the scene has it
                var canvas = to[i].GetComponent<Canvas>(); if (canvas != null) canvas.enabled = true;
                var group = to[i].GetComponent<CanvasGroup>(); if (group != null) group.alpha = 1;
            }
        }

        // The bar at the right of the game's list, which shows how far down it is.
        void Bar(Transform screen)
        {
            var scroll = screen.GetComponent<ScrollRect>(); var bar = scroll == null ? null : scroll.verticalScrollbar;
            if (bar == null || bar.handleRect == null) return;   // it can do without
            mBar = (RectTransform)bar.transform; mGrip = bar.handleRect;
            mBar.SetParent(mList, false);
            var line = mBar.GetComponent<Image>(); if (line != null) line.enabled = true;
        }

        // Its texts and pictures have our colours and words from now on.
        public static void Bare(GameObject part)
        {
            foreach (var key in part.GetComponentsInChildren(MenuKeys.Prompt, true)) UnityEngine.Object.DestroyImmediate(key);   // first, as it needs one of the others
            foreach (var theme in part.GetComponentsInChildren<ThemeTarget>(true)) UnityEngine.Object.DestroyImmediate(theme);
            foreach (var words in part.GetComponentsInChildren<LocalizedTextMeshProUGUI>(true)) UnityEngine.Object.DestroyImmediate(words);
        }

        void Key(Transform on, MenuKeys.Key key)
        {
            var image = Need(MenuKeys.On(on), "picture of a key");
            Bare(on.gameObject);
            image.color = sYellow; image.preserveAspect = true;
            mKeys.Add(new MenuKeyPicture(image, key));
        }

        static void RowAt(RectTransform row, int place)
        {
            row.anchorMin = new Vector2(0, 1); row.anchorMax = new Vector2(1, 1); row.pivot = new Vector2(0, 1);
            row.anchoredPosition = new Vector2(0, -Step * place); row.sizeDelta = new Vector2(-Inset, High);
        }

        // ---- Its rows

        Row Make(CoopShape shape, int place)
        {
            var row = new Row();
            row.It = GameCopy.Of(mLikes[shape], mList, "Ship Co-op " + shape, part => Fill(row, shape, part));
            RowAt((RectTransform)row.It.transform, place);
            return row;
        }

        void Fill(Row row, CoopShape shape, GameObject part)
        {
            if (shape == CoopShape.Head)
            {
                row.Name = Need(part.GetComponentInChildren<TextMeshProUGUI>(true), "text in the head over its rows");
                Bare(part); Line(row.Name, 24); row.Name.color = sYellow;
                return;
            }
            var entry = part.GetComponent<OptionEntry>();
            row.Name = Need(Its.Name.Of(entry), "name of a row"); row.Tag = Need(Its.Restart.Of(entry), "second text of a row");
            row.Lit = Need(Need(Its.Behind.Of(entry), "background of a row").GetComponent<Image>(), "picture behind a row");
            if (entry is OptionEntryBool toggle) { row.Says = Its.OnOff.Of(toggle); row.Frame = Its.Frame.Of(toggle); row.Fill = Its.Fill.Of(toggle); }
            else if (entry is OptionEntryList list) { row.Says = Its.Chosen.Of(list); row.Left = Need(Its.Left.Of(list), "left arrow").GetComponent<Image>(); row.Right = Need(Its.Right.Of(list), "right arrow").GetComponent<Image>(); }
            else if (entry is OptionEntrySlider slider) { row.Says = Its.Value.Of(slider); row.Line = Its.Line.Of(slider); row.Knob = Its.Knob.Of(slider); }
            var title = Its.TitleOnly.Of(entry);
            if (title != null) UnityEngine.Object.DestroyImmediate(title.gameObject);
            Bare(part);
            Line(row.Name, 24); Line(row.Tag, 18);
            row.Tag.font = row.Name.font; row.Tag.fontStyle = row.Name.fontStyle;
            row.Lit.gameObject.SetActive(true); row.Lit.color = sYellow;
            var room = part.GetComponent<HorizontalLayoutGroup>(); if (room != null) room.padding = new RectOffset(10, 20, 10, 10);   // the game's differ from tab to tab
            if (shape != CoopShape.Button) Line(row.Says, shape == CoopShape.Words ? 22 : 24);

            if (shape == CoopShape.Button)
            {
                row.Press = Need(part.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t != row.Name && t != row.Tag), "text on the button in a row");
                row.Frame = Need(row.Press.transform.parent.GetComponent<Image>(), "button in a row");
                Line(row.Press, 24);
                row.Black = Ui.Fill(row.Frame.transform, "Inside", Color.black); Ui.Stretch(row.Black); row.Black.transform.SetAsFirstSibling();
            }
            else if (shape == CoopShape.Words)
            {
                row.Left.gameObject.SetActive(false); row.Right.gameObject.SetActive(false);
                var suit = Ui.Rect(row.Name.transform.parent, "Suit"); suit.sizeDelta = new Vector2(30, 30); suit.SetAsFirstSibling();
                suit.gameObject.AddComponent<LayoutElement>().preferredWidth = 30;
                row.Suit = Ui.Fill(suit, "Colour", Color.white); Ui.Place(row.Suit, 4, 4, 22, 22);
                row.Signal = Ui.Label(part.transform, "", 22, sYellow, "SemiBold", TextAlignmentOptions.MidlineLeft);
                row.Signal.font = row.Name.font; row.Signal.fontStyle = row.Name.fontStyle; row.Signal.enableWordWrapping = false;
                row.Signal.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var at = row.Signal.rectTransform; at.anchorMin = at.anchorMax = new Vector2(1, 0.5f); at.pivot = new Vector2(0, 0.5f); at.anchoredPosition = new Vector2(-350, 0); at.sizeDelta = new Vector2(100, 30);
            }
        }

        static void Line(TextMeshProUGUI text, float size) { GameCopy.Plain(text, text.alignment); text.fontSize = size; }

        // Everything on the page, as it is now. Whatever is the same already isn't written again.
        public void Show(int tab, CoopCursor at, string about)
        {
            foreach (var key in mKeys) key.Update();
            for (var i = 0; i < mTabs.Length; i++) { if (mTabs[i].enabled != (i == tab)) mTabs[i].enabled = i == tab; var color = i == tab ? sDark : sYellow; if (mTabWords[i].color != color) mTabWords[i].color = color; }
            if (mAbout.text != about) mAbout.text = about;
            var top = at.Top == 0; if (mStamp.gameObject.activeSelf != top) mStamp.gameObject.SetActive(top);   // it stands beside the first head
            for (var i = 0; i < mShown.Length; i++)
            {
                var from = at.Top + i; var said = from < at.Rows.Length ? at.Rows[from] : null; Row row = null;
                if (said != null)
                {
                    var made = mRows[i] ?? (mRows[i] = new Dictionary<CoopShape, Row>());
                    if (!made.TryGetValue(said.Shape, out row)) made[said.Shape] = row = Make(said.Shape, i);
                }
                if (mShown[i] != row) { if (mShown[i] != null) mShown[i].It.SetActive(false); if (row != null) row.It.SetActive(true); mShown[i] = row; }
                if (row != null) Write(row, said, from == at.At);
            }
            if (mBar == null) return;
            if (mBar.gameObject.activeSelf != at.Scrolls) mBar.gameObject.SetActive(at.Scrolls);
            if (!at.Scrolls) return;
            var low = new Vector2(0, 1 - (at.Top + CoopCursor.Fits) / (float)at.Rows.Length); var high = new Vector2(1, 1 - at.Top / (float)at.Rows.Length);
            if (mGrip.anchorMin == low && mGrip.anchorMax == high) return;
            mGrip.anchorMin = low; mGrip.anchorMax = high; mGrip.offsetMin = mGrip.offsetMax = Vector2.zero;
        }

        static void Write(Row row, CoopRow said, bool chosen)
        {
            var state = said.State + chosen;
            if (row.State == state) return;
            row.State = state;
            row.Name.text = said.Name;
            if (said.Shape == CoopShape.Head) return;
            var color = chosen ? sDark : said.Grey ? sGrey : sYellow;
            row.Lit.enabled = chosen; row.Lit.color = said.Grey ? sGrey : sYellow;   // a grey row can be chosen, so that one can read what it is about
            row.Name.color = color;
            row.Tag.text = said.Tag; row.Tag.color = chosen ? sOnYellow : sGrey; row.Tag.gameObject.SetActive(said.Tag != "");
            if (row.Says != null) { row.Says.text = said.Says; row.Says.color = color; }
            if (row.Frame != null) row.Frame.color = color;
            if (row.Fill != null) { row.Fill.color = color; row.Fill.enabled = said.On; }
            if (row.Left != null) row.Left.color = row.Right.color = color;
            if (row.Line != null) row.Line.color = color;
            if (row.Knob != null)
            {
                row.Knob.color = color;
                var knob = row.Knob.rectTransform; knob.anchorMin = new Vector2(said.Share, 0); knob.anchorMax = new Vector2(said.Share, 1); knob.anchoredPosition = Vector2.zero; knob.sizeDelta = new Vector2(KnobWide, 0);
            }
            if (row.Press != null)
            {
                row.Press.text = said.Button; row.Press.color = chosen ? row.Lit.color : color; row.Black.enabled = chosen;
                var wide = Mathf.Max(PressWide, row.Press.GetPreferredValues(said.Button.ToUpperInvariant()).x + 40);
                var button = row.Frame.rectTransform; button.sizeDelta = new Vector2(wide, button.sizeDelta.y); row.Press.rectTransform.sizeDelta = new Vector2(wide, row.Press.rectTransform.sizeDelta.y);
            }
            if (row.Signal == null) return;
            row.Suit.transform.parent.gameObject.SetActive(said.Suit >= 0);
            if (said.Suit >= 0) row.Suit.color = Color.Lerp(Avatar.Suits[said.Suit], Color.white, 0.22f);
            row.Signal.text = said.Signal == CoopSignal.None ? "" : said.Signal.ToString();
            row.Signal.color = !chosen && said.Signal == CoopSignal.Slow ? sSlow : color;
        }

        // ---- The mouse

        Camera Eye => mCanvas == null || mCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : mCanvas.worldCamera;
        bool On(Component part) => part != null && part.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)part.transform, Ui.Mouse, Eye);

        // What lies under it. place: which tab, or which of the rows on the page. share: where on the slider, also beside its ends.
        public MenuPart Under(out int place, out float share)
        {
            share = 0;
            for (place = 0; place < mTabs.Length; place++) if (On(mTabPlaces[place])) return MenuPart.Tab;
            for (place = 0; place < mShown.Length; place++)
            {
                var row = mShown[place];
                if (row == null || !On(row.It.transform)) continue;
                if (row.Left != null && row.Left.gameObject.activeSelf) return On(row.Left) ? MenuPart.Less : On(row.Right) ? MenuPart.More : MenuPart.Row;
                if (row.Line == null || !On(row.Line.transform.parent)) return MenuPart.Row;
                share = Share(place);
                return MenuPart.Slider;
            }
            place = 0;
            return On(mBefore) ? MenuPart.Before : On(mNext) ? MenuPart.Next : On(mBack) ? MenuPart.Back : MenuPart.None;
        }

        // Where the mouse is along the slider in this row, 0 to 1, also while it is dragged past its ends.
        public float Share(int place)
        {
            var row = mShown[place];
            if (row == null || row.Line == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)row.Line.transform.parent, Ui.Mouse, Eye, out var at)) return 0;
            var all = ((RectTransform)row.Line.transform.parent).rect;
            return Mathf.Clamp01((at.x - all.xMin - KnobWide / 2) / Mathf.Max(1, all.width - KnobWide));
        }

        public Vector3 Middle(int place)   // for tests: where a click hits this row
        {
            var row = (RectTransform)mShown[place].It.transform;
            return RectTransformUtility.WorldToScreenPoint(Eye, row.TransformPoint(row.rect.center));
        }

        // The same for any part of the page. place and share: as Under has them. A row is clicked on its button or its box when it has one, and otherwise at its name.
        public Vector3 Spot(MenuPart part, int place, float share)
        {
            var row = part == MenuPart.Row || part == MenuPart.Less || part == MenuPart.More || part == MenuPart.Slider ? mShown[place] : null;
            Component on = part switch
            {
                MenuPart.Tab => mTabPlaces[place], MenuPart.Before => mBefore, MenuPart.Next => mNext, MenuPart.Back => mBack,
                MenuPart.Less => row.Left, MenuPart.More => row.Right, MenuPart.Slider => row.Line.transform.parent,
                _ => row.Frame != null ? row.Frame.transform : row.It.transform
            };
            var at = (RectTransform)on.transform; var all = at.rect;
            var x = part == MenuPart.Slider ? all.xMin + KnobWide / 2 + share * Mathf.Max(1, all.width - KnobWide) : part == MenuPart.Row && row.Frame == null ? all.xMin + 40 : all.center.x;
            return RectTransformUtility.WorldToScreenPoint(Eye, at.TransformPoint(new Vector3(x, all.center.y)));
        }

        public bool Lit(int place)   // for tests: the yellow behind this row can be seen. A script of the game can hide a picture without changing its colour
        {
            var lit = mShown[place] == null ? null : mShown[place].Lit;
            return lit != null && lit.isActiveAndEnabled && lit.color.a * lit.canvasRenderer.GetColor().a > 0.99f;
        }

        // ---- The game's own sounds

        public void TabSound() { Play(Its.TabSound.Of(mLike)); }
        public void TurnSound() { Play(Its.TurnSound.Of(mLikes[CoopShape.List].GetComponent<OptionEntryList>())); }
        static void Play(UnityWwiseObjectIDWrapper sound) { Main.EventSystem.Post(MasterSFXEvent.GetEvent(sound.WwiseObjectIDWrapper)); }

        public void Close()
        {
            if (mPage != null) UnityEngine.Object.Destroy(mPage);
            mPage = null;
        }
    }
}
