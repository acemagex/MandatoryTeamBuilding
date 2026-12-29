// Screens in the game's own look: its font (Rajdhani, as on the HUD and in the menus), dark see-through panels and the
// orange of its highlights. Built from the game's own UI pieces (TextMeshPro), drawn over everything else.
//
// The mouse and keyboard are handled here, not by the game's UI system, so nothing depends on how a scene set that up.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    public static class Ui
    {
        public static readonly Color Back = new Color(0.025f, 0.035f, 0.045f, 0.93f);
        public static readonly Color Orange = new Color(1f, 0.58f, 0.12f);
        public static readonly Color Text = new Color(0.88f, 0.91f, 0.93f);
        public static readonly Color Dim = new Color(0.55f, 0.6f, 0.63f);
        public static readonly Color Cell = new Color(1f, 1f, 1f, 0.07f);
        public static readonly Color CellHover = new Color(1f, 0.58f, 0.12f, 0.28f);
        public static readonly Color CellOff = new Color(1f, 1f, 1f, 0.03f);

        static readonly Dictionary<string, TMP_FontAsset> sFonts = new Dictionary<string, TMP_FontAsset>();

        // The game's font in this weight (Light, Regular, Medium, SemiBold, Bold), or any of it, or null before it is loaded.
        public static TMP_FontAsset Font(string weight)
        {
            TMP_FontAsset font;
            if (sFonts.TryGetValue(weight, out font) && font != null) return font;
            var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            font = all.FirstOrDefault(a => a.name == "Rajdhani-" + weight + " SDF") ?? all.FirstOrDefault(a => a.name.StartsWith("Rajdhani"));
            if (font != null) sFonts[weight] = font;
            return font;
        }

        public static bool Ready { get { return Font("SemiBold") != null; } }

        public static Canvas MakeCanvas(string name, int order)
        {
            var thing = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(thing);
            var canvas = thing.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = thing.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var thing = new GameObject(name, typeof(RectTransform));
            thing.transform.SetParent(parent, false);
            return (RectTransform)thing.transform;
        }

        public static Image Fill(Transform parent, string name, Color color)
        {
            var image = Rect(parent, name).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, Color color, string weight, TextAlignmentOptions align)
        {
            var label = Rect(parent, "Text").gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font(weight) ?? Font("SemiBold");
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.richText = false;
            label.raycastTarget = false;
            label.enableWordWrapping = true;
            label.overflowMode = TextOverflowModes.Overflow;
            label.text = text;
            return label;
        }

        // From the top left corner of the parent, in its units.
        public static void Place(Component c, float x, float y, float w, float h)
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        // A small diamond in a player's colour, around a point from the top left corner of the parent. The dark edge keeps it visible on anything.
        public static Image Diamond(Transform parent, Color color, float x, float y, float size)
        {
            var edge = Fill(parent, "Diamond", new Color(0.02f, 0.02f, 0.03f, 1));
            Place(edge, x, y, size, size);
            edge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            edge.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            var inside = size * 0.15f;
            Place(Fill(edge.transform, "Inside", color), inside, inside, size - 2 * inside, size - 2 * inside);
            return edge;
        }

        // As big as its parent.
        public static void Stretch(Component c)
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        // The mouse, or a test's: where it is, whether its button just went down, and whether it is down.
        public static Vector3? TestMouse;
        public static bool TestDown, TestHeld;
        public static float TestWheel;          // one turn, taken once
        public static string TestTyped = "";    // the same
        public const char Esc = '\u001b';
        public static float Wheel { get { var by = TestMouse != null ? TestWheel : Input.mouseScrollDelta.y; TestWheel = 0; return by; } }
        public static string Typed { get { var text = TestTyped != "" ? TestTyped : Input.GetKeyDown(KeyCode.Escape) ? "" + Esc : Input.inputString; TestTyped = ""; return text; } }
        public static Vector3 Mouse { get { return TestMouse ?? Input.mousePosition; } }
        public static bool Pressed { get { return TestMouse != null ? TestDown : Input.GetMouseButtonDown(0); } }
        public static bool Held { get { return TestMouse != null ? TestHeld : Input.GetMouseButton(0); } }

        public static bool Under(Component c) { return c != null && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)c.transform, Mouse, null); }
    }

    // A panel filled in rows from the top, with buttons, switches and text fields it looks after itself.
    public sealed class Sheet
    {
        public const float Pad = 22;
        readonly RectTransform mRoot;
        public float Width { get; private set; }
        public RectTransform Root { get { return mRoot; } }
        public float At { get { return mY; } set { mY = value; } }   // where the next row goes, for a page that places its own things
        float mY;

        sealed class Click { public Image Back; public Color Normal; public Action Do; }
        // AtEnter: what is typed counts at Enter and not at each key. Live: the page follows while somebody types, and is built again around this field.
        sealed class Field { public string Name, Hint = "", Draft = ""; public Color Color; public bool AtEnter, Live; public Image Back; public TextMeshProUGUI Text; public Func<string> Get; public Action<string> Set; public int Max; }
        sealed class Slide { public string Name; public Image Area, Fill, Knob; public TextMeshProUGUI Label; public float Min, Max, Step, Was, Now; public Func<float, string> Show; public Action<float> Set; }
        readonly List<Slide> mSlides = new List<Slide>();
        Slide mDrag;
        readonly List<Click> mClicks = new List<Click>();
        readonly List<Field> mFields = new List<Field>();
        Field mFocus;
        string mKeep;   // the live field that had the keyboard before the page was built again

        public Sheet(RectTransform root, float width) { mRoot = root; Width = width; }

        public float Height { get { return mY + Pad; } }
        public float Bottom { get { var corners = new Vector3[4]; mRoot.GetWorldCorners(corners); return corners[0].y; } }   // for tests: in pixels from the bottom of the screen
        public bool Typing { get { return mFocus != null; } }
        public bool Sliding { get { return mDrag != null; } }
        public bool Busy { get { return mDrag != null || (mFocus != null && !mFocus.Live); } }   // not to be built again now
        public void Drop() { mDrag = null; }   // lets go of a slider without setting it

        public void Clear()
        {
            for (var i = mRoot.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(mRoot.GetChild(i).gameObject);
            mKeep = mFocus != null && mFocus.Live ? mFocus.Name : null;
            mClicks.Clear(); mFields.Clear(); mFocus = null; mSlides.Clear(); mDrag = null;
            mY = Pad;
        }

        public void Clear(float width) { Width = width; Clear(); }

        // ---- Pieces for a page that places its own things. The place is within the parent, from its top left corner

        public void Hit(Image back, Color normal, Action act) { mClicks.Add(new Click { Back = back, Normal = normal, Do = act }); }

        // on: false shows it, but it does nothing. marked: it is the one that counts now.
        public TextMeshProUGUI Small(Transform parent, string text, float x, float y, float w, float h, Action act, bool on = true, bool marked = false)
        {
            var normal = marked ? new Color(1f, 0.58f, 0.12f, 0.16f) : on ? Ui.Cell : Ui.CellOff;
            var back = Ui.Fill(parent, "Button", normal);
            Ui.Place(back, x, y, w, h);
            Ui.Place(Ui.Fill(back.transform, "Edge", on ? Ui.Orange : Ui.Dim), 0, 0, marked ? 5 : 3, h);
            var label = Ui.Label(back.transform, text.ToUpperInvariant(), 15, marked ? Ui.Orange : on ? Ui.Text : Ui.Dim, "Bold", TextAlignmentOptions.Center);
            label.characterSpacing = 2; label.enableWordWrapping = false; label.overflowMode = TextOverflowModes.Ellipsis;
            Ui.Place(label, 8, 0, w - 12, h);
            if (on) Hit(back, normal, act);
            return label;
        }

        // hint: what stands there while it is empty.
        public TextMeshProUGUI Type(Transform parent, string name, float x, float y, float w, float h, Func<string> get, Action<string> set, int max, bool atEnter, Color color, string hint = "")
        {
            var back = Ui.Fill(parent, "Field", Ui.Cell);
            Ui.Place(back, x, y, w, h);
            var text = Ui.Label(back.transform, get(), 17, color, atEnter ? "Bold" : "SemiBold", atEnter ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
            text.enableWordWrapping = false; text.overflowMode = TextOverflowModes.Ellipsis;
            Ui.Place(text, 8, 0, w - 16, h);
            var field = new Field { Name = name, Hint = hint, Color = color, AtEnter = atEnter, Live = !atEnter, Back = back, Text = text, Get = get, Set = set, Max = max };
            mFields.Add(field);
            if (mKeep == name) { mFocus = field; mKeep = null; } else Rest(field);
            return text;
        }

        static void Rest(Field field)
        {
            var hint = field.Hint != "" && field.Get() == "";
            field.Text.text = hint ? field.Hint : field.Get();
            field.Text.color = hint ? Ui.Dim : field.Color;
        }

        // A bar to drag, 26 high. label shows the number while it moves.
        public void Bar(Transform parent, string name, float x, float y, float w, TextMeshProUGUI label, float value, float min, float max, float step, Func<float, string> show, Action<float> set, bool on)
        {
            var area = Ui.Fill(parent, "Area", new Color(0, 0, 0, 0));   // easier to hit than the thin bar in it
            Ui.Place(area, x, y, w, 26);
            Ui.Place(Ui.Fill(area.transform, "Bar", new Color(1, 1, 1, on ? 0.12f : 0.05f)), 0, 9, w, 8);
            var slide = new Slide { Name = name, Area = area, Label = label, Min = min, Max = max, Step = step, Was = value, Now = value, Show = show, Set = set };
            slide.Fill = Ui.Fill(area.transform, "Fill", new Color(1f, 0.58f, 0.12f, on ? 0.9f : 0.35f));
            slide.Knob = Ui.Fill(area.transform, "Knob", on ? Ui.Text : Ui.Dim);
            Draw(slide);
            if (on) mSlides.Add(slide);
        }

        // Shows another value at once, without building the page again.
        public void Put(string name, float value)
        {
            var slide = mSlides.Find(s => s.Name == name);
            if (slide != null && slide != mDrag) { slide.Was = slide.Now = value; Draw(slide); }
        }

        public Vector3? FieldAt(string name) { var field = mFields.Find(f => f.Name == name); return field == null ? (Vector3?)null : Middle(field.Back); }   // for tests, like SliderAt
        public static Vector3 Middle(Image image) { return image.transform.TransformPoint(image.rectTransform.rect.center); }

        // ---- Rows from the top down

        public void Space(float h) { mY += h; }

        public TextMeshProUGUI Text(string text, float size, Color color, string weight = "Medium")
        {
            var label = Ui.Label(mRoot, text, size, color, weight, TextAlignmentOptions.TopLeft);
            var w = Width - 2 * Pad;
            var h = Mathf.Ceil(label.GetPreferredValues(text, w, 0).y);
            Ui.Place(label, Pad, mY, w, h);
            mY += h + 6;
            return label;
        }

        // A big title, with something smaller on the same line at the right.
        public void Title(string text, string right)
        {
            var title = Ui.Label(mRoot, text, 32, Ui.Orange, "Bold", TextAlignmentOptions.BottomLeft);
            title.characterSpacing = 3;
            title.enableWordWrapping = false;
            var small = Ui.Label(mRoot, right, 15, Ui.Dim, "Medium", TextAlignmentOptions.BottomRight);
            small.characterSpacing = 2;
            var room = Width - 2 * Pad - small.preferredWidth - 16; var wide = title.preferredWidth;
            if (wide > room) title.fontSize = Mathf.Max(20, title.fontSize * room / wide);   // a long name gets smaller letters, and doesn't run into the text at its right
            Ui.Place(title, Pad, mY, Width - 2 * Pad, 40);
            Ui.Place(small, Pad, mY, Width - 2 * Pad, 34);
            mY += 46;
            Line(Ui.Orange, 2);
        }

        public void Line(Color color, float thick)
        {
            Ui.Place(Ui.Fill(mRoot, "Line", color), Pad, mY, Width - 2 * Pad, thick);
            mY += thick + 10;
        }

        public void Heading(string text)
        {
            mY += 8;
            var label = Ui.Label(mRoot, text.ToUpperInvariant(), 16, Ui.Orange, "Bold", TextAlignmentOptions.TopLeft);
            label.characterSpacing = 5;
            Ui.Place(label, Pad, mY, Width - 2 * Pad, 20);
            mY += 22;
            Line(new Color(Ui.Orange.r, Ui.Orange.g, Ui.Orange.b, 0.35f), 1);
        }

        // Side by side, filling the width. The one picked is marked.
        public void Tabs(string[] names, string current, Action<string> pick)
        {
            var w = (Width - 2 * Pad) / names.Length;
            for (var i = 0; i < names.Length; i++)
            {
                var name = names[i];
                var on = name == current;
                var back = Ui.Fill(mRoot, "Tab", on ? new Color(1f, 0.58f, 0.12f, 0.16f) : Ui.CellOff);
                Ui.Place(back, Pad + i * w, mY, w - 4, 36);
                var label = Ui.Label(back.transform, name.ToUpperInvariant(), 18, on ? Ui.Orange : Ui.Dim, "Bold", TextAlignmentOptions.Center);
                label.characterSpacing = 4;
                Stretch(label);
                if (on) Ui.Place(Ui.Fill(back.transform, "Mark", Ui.Orange), 0, 33, w - 4, 3);
                else mClicks.Add(new Click { Back = back, Normal = Ui.CellOff, Do = () => pick(name) });
            }
            mY += 48;
        }

        // A player's diamond and name with their state at the right, marked when it is on.
        public void Player(string text, Color color, string state, bool marked)
        {
            const float pip = 24;
            var w = Width - 2 * Pad;
            var back = Ui.Fill(mRoot, "Row", Ui.CellOff);
            var right = Ui.Label(back.transform, state, 15, marked ? Ui.Orange : Ui.Dim, "Bold", TextAlignmentOptions.TopRight);
            var side = Mathf.Min(w * 0.55f, Mathf.Ceil(right.GetPreferredValues(state, 0, 0).x) + 2);
            var left = Ui.Label(back.transform, text, 19, marked ? Ui.Text : Ui.Dim, "SemiBold", TextAlignmentOptions.TopLeft);
            var high = Mathf.Max(24, Mathf.Ceil(left.GetPreferredValues(text, w - side - 36 - pip, 0).y), Mathf.Ceil(right.GetPreferredValues(state, side, 0).y)) + 12;
            Ui.Place(back, Pad, mY, w, high);
            Ui.Diamond(back.transform, color, 20, 18, 13);
            Ui.Place(left, 12 + pip, 6, w - side - 36 - pip, high - 12);
            Ui.Place(right, w - side - 12, 8, side, high - 12);
            if (marked) Ui.Place(Ui.Fill(back.transform, "Mark", Ui.Orange), 0, 0, 3, high);
            mY += high + 5;
        }

        // Something to choose, with what it is underneath and then who chose it: a diamond and a name each.
        public void Choice(string text, string about, bool marked, KeyValuePair<string, Color>[] by, Action act)
        {
            var w = Width - 2 * Pad;
            var back = Ui.Fill(mRoot, "Choice", Ui.Cell);
            var y = 5f;
            foreach (var line in new[] { Ui.Label(back.transform, text, 19, marked ? Ui.Text : Ui.Dim, "SemiBold", TextAlignmentOptions.TopLeft), Ui.Label(back.transform, about, 15, marked ? Ui.Orange : Ui.Dim, "Bold", TextAlignmentOptions.TopLeft) })
            {
                var high = Mathf.Ceil(line.GetPreferredValues(line.text, w - 24, 0).y);
                Ui.Place(line, 12, y, w - 24, high);
                y += high;
            }
            var x = 12f;
            if (by.Length > 0) y += 3;
            foreach (var who in by)
            {
                var name = Ui.Label(back.transform, who.Key, 15, Ui.Text, "SemiBold", TextAlignmentOptions.TopLeft);
                name.enableWordWrapping = false; name.overflowMode = TextOverflowModes.Ellipsis;
                var wide = Mathf.Min(w - 42, Mathf.Ceil(name.GetPreferredValues(who.Key, 0, 0).x) + 2);
                if (x > 12 && x + 18 + wide > w - 12) { x = 12; y += 20; }
                Ui.Diamond(back.transform, who.Value, x + 7, y + 9, 10);
                Ui.Place(name, x + 18, y, wide, 20);
                x += 18 + wide + 14;
            }
            if (by.Length > 0) y += 20;
            y += 5;
            Ui.Place(back, Pad, mY, w, y);
            if (marked) Ui.Place(Ui.Fill(back.transform, "Mark", Ui.Orange), 0, 0, 3, y);
            mClicks.Add(new Click { Back = back, Normal = Ui.Cell, Do = act });
            mY += y + 5;
        }

        public void Button(string text, Action act, bool on = true) { Buttons(new[] { text }, new[] { act }, on); }

        public void Buttons(string[] texts, Action[] acts, bool on = true)
        {
            const float gap = 8, high = 40;
            var w = (Width - 2 * Pad - gap * (texts.Length - 1)) / texts.Length;
            for (var i = 0; i < texts.Length; i++)
            {
                var back = Ui.Fill(mRoot, "Button", on ? Ui.Cell : Ui.CellOff);
                Ui.Place(back, Pad + i * (w + gap), mY, w, high);
                Ui.Place(Ui.Fill(back.transform, "Edge", on ? Ui.Orange : Ui.Dim), 0, 0, 3, high);
                var label = Ui.Label(back.transform, texts[i].ToUpperInvariant(), 17, on ? Ui.Text : Ui.Dim, "Bold", TextAlignmentOptions.Center);
                label.characterSpacing = 3;
                label.enableWordWrapping = false;
                Stretch(label);
                if (on) mClicks.Add(new Click { Back = back, Normal = Ui.Cell, Do = acts[i] });
            }
            mY += high + gap;
        }

        // A switch with what it does underneath. Off: shown, but it can't be changed here.
        public void Toggle(string text, string about, bool value, Action<bool> set, bool on = true)
        {
            var w = Width - 2 * Pad;
            var aboutLabel = Ui.Label(mRoot, about, 15, Ui.Dim, "Medium", TextAlignmentOptions.TopLeft);
            var aboutHigh = Mathf.Ceil(aboutLabel.GetPreferredValues(about, w - 120, 0).y);
            var high = 30 + aboutHigh + 12;
            var back = Ui.Fill(mRoot, "Toggle", on ? Ui.CellOff : new Color(0, 0, 0, 0));
            Ui.Place(back, Pad, mY, w, high);
            aboutLabel.transform.SetParent(back.transform, false);
            var title = Ui.Label(back.transform, text, 20, on ? Ui.Text : Ui.Dim, "SemiBold", TextAlignmentOptions.TopLeft);
            Ui.Place(title, 12, 7, w - 120, 26);
            Ui.Place(aboutLabel, 12, 34, w - 120, aboutHigh);
            // ON / OFF, like the game's own settings
            var box = Ui.Fill(back.transform, "Switch", value ? new Color(1f, 0.58f, 0.12f, on ? 0.9f : 0.35f) : new Color(1, 1, 1, on ? 0.1f : 0.05f));
            Ui.Place(box, w - 92, 10, 80, 30);
            var state = Ui.Label(box.transform, value ? "ON" : "OFF", 17, value ? new Color(0.05f, 0.05f, 0.05f) : (on ? Ui.Text : Ui.Dim), "Bold", TextAlignmentOptions.Center);
            state.characterSpacing = 3;
            Stretch(state);
            if (on) mClicks.Add(new Click { Back = back, Normal = Ui.CellOff, Do = () => set(!value) });
            mY += high + 6;
        }

        // A number to drag, with what it does above it. It is set once the mouse lets go. Off: shown, but it can't be changed here.
        public void Slider(string text, string about, float value, float min, float max, float step, Func<float, string> show, Action<float> set, bool on = true)
        {
            var w = Width - 2 * Pad;
            var aboutLabel = Ui.Label(mRoot, about, 15, Ui.Dim, "Medium", TextAlignmentOptions.TopLeft);
            var aboutHigh = Mathf.Ceil(aboutLabel.GetPreferredValues(about, w - 24, 0).y);
            var high = 34 + aboutHigh + 34;
            var back = Ui.Fill(mRoot, "Slider", on ? Ui.CellOff : new Color(0, 0, 0, 0));
            Ui.Place(back, Pad, mY, w, high);
            aboutLabel.transform.SetParent(back.transform, false);
            Ui.Place(Ui.Label(back.transform, text, 20, on ? Ui.Text : Ui.Dim, "SemiBold", TextAlignmentOptions.TopLeft), 12, 7, w - 120, 26);
            Ui.Place(aboutLabel, 12, 34, w - 24, aboutHigh);
            var label = Ui.Label(back.transform, show(value), 17, on ? Ui.Orange : Ui.Dim, "Bold", TextAlignmentOptions.TopRight);
            Ui.Place(label, w - 112, 9, 100, 26);
            Bar(back.transform, text, 12, high - 30, w - 24, label, value, min, max, step, show, set, on);
            mY += high + 6;
        }

        static void Draw(Slide s)
        {
            var wide = s.Area.rectTransform.sizeDelta.x;
            var at = wide * Mathf.InverseLerp(s.Min, s.Max, s.Now);
            Ui.Place(s.Fill, 0, 9, at, 8);
            Ui.Place(s.Knob, Mathf.Clamp(at - 4, 0, wide - 8), 3, 8, 20);
            s.Label.text = s.Show(s.Now);
        }

        // For tests: where on the screen a slider stands at this share of its length, or null when it can't be changed.
        public Vector3? SliderAt(string name, float share)
        {
            var s = mSlides.Find(x => x.Name == name);
            if (s == null) return null;
            var r = s.Area.rectTransform.rect;
            return s.Area.transform.TransformPoint(new Vector3(r.xMin + r.width * share, r.center.y, 0));
        }

        // A line of text to type in, kept in Get/Set.
        public void Input(string label, Func<string> get, Action<string> set, int max)
        {
            var w = Width - 2 * Pad;
            var name = Ui.Label(mRoot, label, 16, Ui.Dim, "SemiBold", TextAlignmentOptions.Left);
            Ui.Place(name, Pad, mY, 170, 34);
            var back = Ui.Fill(mRoot, "Field", Ui.Cell);
            Ui.Place(back, Pad + 175, mY, w - 175, 34);
            var text = Ui.Label(back.transform, get(), 18, Ui.Text, "Medium", TextAlignmentOptions.Left);
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            Ui.Place(text, 10, 0, w - 195, 34);
            mFields.Add(new Field { Name = label, Color = Ui.Text, Back = back, Text = text, Get = get, Set = set, Max = max });
            mY += 40;
        }

        static void Stretch(Component c)
        {
            var r = (RectTransform)c.transform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        // Every frame while shown: the mouse over things, clicks, typing. Returns what was clicked, to be done after.
        public Action Update()
        {
            Action picked = null;
            foreach (var c in mClicks)
            {
                var over = Ui.Under(c.Back);
                c.Back.color = over ? Ui.CellHover : c.Normal;
                if (over && Ui.Pressed) picked = c.Do;
            }
            if (mDrag == null && Ui.Pressed) mDrag = mSlides.Find(s => Ui.Under(s.Area));
            if (mDrag != null)
            {
                Vector2 at;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(mDrag.Area.rectTransform, Ui.Mouse, null, out at))
                {
                    var r = mDrag.Area.rectTransform.rect;
                    var value = Mathf.Lerp(mDrag.Min, mDrag.Max, (at.x - r.xMin) / r.width);
                    mDrag.Now = Mathf.Clamp(Mathf.Round(value / mDrag.Step) * mDrag.Step, mDrag.Min, mDrag.Max);
                    Draw(mDrag);
                }
                if (!Ui.Held)
                {
                    var done = mDrag; mDrag = null;
                    if (done.Now != done.Was) picked = () => done.Set(done.Now);
                }
            }
            foreach (var f in mFields)
            {
                var over = Ui.Under(f.Back);
                if (over && Ui.Pressed && mFocus != f) { Leave(); mFocus = f; f.Draft = ""; f.Text.color = Ui.Text; }
                else if (!over && Ui.Pressed && mFocus == f) Leave();
                f.Back.color = mFocus == f ? new Color(1f, 0.58f, 0.12f, 0.2f) : over ? new Color(1, 1, 1, 0.12f) : Ui.Cell;
            }
            if (mFocus == null) return picked;
            var on = mFocus; var text = on.AtEnter ? on.Draft : on.Get();
            foreach (var c in Ui.Typed)
            {
                if (c == Ui.Esc) { Leave(); return picked; }
                else if (c == '\b') { if (text.Length > 0) text = text.Substring(0, text.Length - 1); }
                else if (c == '\n' || c == '\r')
                {
                    if (!on.AtEnter) on.Set(text);
                    Leave();
                    return on.AtEnter ? () => on.Set(text) : picked;
                }
                else if (!char.IsControl(c) && text.Length < on.Max) text += c;
            }
            if (on.AtEnter) on.Draft = text;
            else if (text != on.Get()) on.Set(text);
            on.Text.text = text + (Time.unscaledTime % 1 < 0.5f ? "|" : " ");
            return picked;
        }

        // Lets go of the keyboard. What was typed without Enter is dropped, where only Enter counts.
        void Leave()
        {
            if (mFocus == null) return;
            Rest(mFocus);
            mFocus = null;
        }
    }
}
