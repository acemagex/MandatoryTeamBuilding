// The paper for our boxes on the helmet display: in the display's font, its units and its colours. Whoever has something to show says so again in every frame (Feature.Boxes and App\Boxes.cs), and what is
// said goes onto a canvas of ours at the end. The canvas keeps its objects and only touches what has changed. Until the game has loaded a font of its own, the same is drawn with Unity's plain one.
// Units: 1920 wide and 1080 high on an ordinary screen, from the top left corner. Where the game has what: docs\design\sound-and-ui.md.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace ShipCoop
{
    public enum Lies { Left, Middle, Right }

    static class Hud
    {
        const int Order = 300;               // of our canvas: above the game's display, and below the crew's boxes (400), the F8 menu (500) and the boxes to type in (600)
        const string DisplayFont = "PrintChar21 SDF";

        public static readonly Color Amber = Rgb(0xE7BA29), DarkAmber = Rgb(0xA67D00), Red = Rgb(0xFF6C6C), Dark = Rgb(0x181818), Pale = Rgb(0xE8E8E0);
        static Color Rgb(int all) => new Color((all >> 16 & 255) / 255f, (all >> 8 & 255) / 255f, (all & 255) / 255f);
        public static Color With(Color color, float alpha) { color.a = alpha; return color; }

        public static float Width { get; private set; } = 1920;
        public static float Height { get; private set; } = 1080;
        public static float Unit { get; private set; } = 1;     // pixels
        public static float Fade = 1;                           // everything that is said from now on is this much there

        // The suit starts anew, as after a power cut, and the game's own display is dark meanwhile.
        public static bool Off { get; private set; }
        internal static void Patch(PatchSet patches) { patches.Add(typeof(HUDRebootController), "SetRebootState", after: "Restarting"); }
        static void Restarting(HUDRebootController.RebootState __0) { Off = __0 == HUDRebootController.RebootState.Off || __0 == HUDRebootController.RebootState.Rebooting; }
        internal static void Anew() { Off = false; }

        // ---- What is said in this frame

        enum Kind { Area, Picture, Words }
        struct Mark
        {
            public Kind Is; public float X, Y, W, H, Turn, Size; public Color Color; public Texture Texture; public Rect Part; public Sprite Sprite; public string Text; public Lies Lies; public bool Wraps;
        }
        static readonly List<Mark> sMarks = new List<Mark>();
        static readonly TakenPlaces sTaken = new TakenPlaces();
        static readonly Rect sWhole = new Rect(0, 0, 1, 1);

        public static int Count => sMarks.Count;                // for tests
        public static bool Says(string text) => sMarks.Any(m => m.Is == Kind.Words && m.Text == text);
        public static bool Where(string text, out Rect at) { foreach (var m in sMarks) if (m.Is == Kind.Words && m.Text == text) { at = new Rect(m.X, m.Y, m.W, m.H); return true; } at = new Rect(); return false; }

        static void Say(Mark mark) { mark.Color.a *= Fade; if (mark.Color.a > 0.004f) sMarks.Add(mark); }

        public static void Fill(float x, float y, float w, float h, Color color) { if (w > 0 && h > 0) Say(new Mark { Is = Kind.Area, X = x, Y = y, W = w, H = h, Color = color, Part = sWhole }); }

        // One of our own shapes. turn: degrees, clockwise. repeats: how often it is there from left to right, and from top to bottom.
        public static void Shape(Texture shape, float x, float y, float w, float h, Color color, float turn = 0, float across = 1, float down = 1)
        {
            Say(new Mark { Is = Kind.Area, X = x, Y = y, W = w, H = h, Color = color, Texture = shape, Turn = turn, Part = new Rect(0, 0, across, down) });
        }

        public static void Picture(Sprite sprite, float x, float y, float w, float h, Color color) { Say(new Mark { Is = Kind.Picture, X = x, Y = y, W = w, H = h, Color = color, Sprite = sprite }); }

        // In capitals, as all of the display. They stand in the middle of the height, and longer ones than the width go on past it; wraps: they begin a new line, from the top.
        public static void Words(string text, float x, float y, float w, float h, float size, Color color, Lies lies = Lies.Left, bool wraps = false, bool shadow = false)
        {
            if (shadow) Say(new Mark { Is = Kind.Words, X = x + 1.2f, Y = y + 1.2f, W = w, H = h, Size = size, Color = With(Color.black, color.a * 0.85f), Text = text, Lies = lies, Wraps = wraps });
            Say(new Mark { Is = Kind.Words, X = x, Y = y, W = w, H = h, Size = size, Color = color, Text = text, Lies = lies, Wraps = wraps });
        }

        public static void Frame(float x, float y, float w, float h, float thick, Color color)
        {
            Fill(x, y, w, thick, color); Fill(x, y + h - thick, w, thick, color); Fill(x, y + thick, thick, h - 2 * thick, color); Fill(x + w - thick, y + thick, thick, h - 2 * thick, color);
        }

        // Four corners around something, each of these lengths.
        public static void Corners(float left, float top, float right, float bottom, float length, float thick, Color color)
        {
            for (var i = 0; i < 4; i++)
            {
                bool aside = (i & 1) != 0, below = (i & 2) != 0;
                Fill(aside ? right - length : left, below ? bottom - thick : top, length, thick, color);
                Fill(aside ? right - thick : left, below ? bottom - length : top + thick, thick, length - thick, color);
            }
        }

        // The brackets at both sides of a box, as at the game's own prompts.
        static void Brackets(float x, float y, float w, float h)
        {
            for (var from = x; from <= x + w - 12; from += w - 12) { Fill(from, y, 12, 2, DarkAmber); Fill(from, y + h - 2, 12, 2, DarkAmber); }
            Fill(x, y + 2, 2, h - 4, DarkAmber); Fill(x + w - 2, y + 2, 2, h - 4, DarkAmber);
        }

        // A place for words that nothing else has yet in this frame, going up from this one, or down. owner: whose own helmet isn't in the way.
        public static ScreenSpot Free(ScreenSpot spot, float wide, float high, bool up = true, int owner = TakenPlaces.Nobody) => sTaken.Free(spot, wide, high, up, owner, Height);
        public static void Take(SeenBox seen, int owner) { sTaken.Add(seen.Left, seen.Top, seen.Right, seen.Bottom, owner); }

        // ---- Boxes that more than one uses

        // A notice like the game's own for something salvaged. Returns where the next one goes.
        public static float Notice(string text, float x, float y, bool red)
        {
            const float wide = 480, size = 14, aside = 10;
            var high = Mathf.Max(25, Mathf.Ceil(SizeOf(text, size, wide - 2 * aside).y) + 8);
            Fill(x, y, wide, high, red ? new Color(0.94f, 0.39f, 0.38f, 0.93f) : With(Amber, 0.93f));
            Words(text, x + aside, y + 4, wide - 2 * aside, high - 8, size, Dark, Lies.Left, wraps: true);
            return y + high + 5;
        }

        // Somebody, or what they point at: who (and what), how far, and above that a red sign when something is wrong. at: the middle of the lower edge.
        public const float NameSize = 14, FarSize = 12, SignSize = 11, NameHigh = 33, SignHigh = 20;
        public static float NameWide(string name, string sign) => Mathf.Max(SizeOf(name, NameSize).x, sign == null ? 0 : SizeOf(sign, SignSize).x + 12, 40);
        public static void Name(ScreenSpot at, string name, string far, string sign, Color color)
        {
            Words(far, at.X - 100, at.Y - 15, 200, 15, FarSize, With(Pale, color.a), Lies.Middle, shadow: true);
            Words(name, at.X - 200, at.Y - NameHigh, 400, 18, NameSize, color, Lies.Middle, shadow: true);
            if (sign == null) return;
            var wide = SizeOf(sign, SignSize).x + 12;
            Fill(at.X - wide / 2, at.Y - NameHigh - SignHigh, wide, 17, With(Red, 0.92f * color.a));
            Words(sign, at.X - wide / 2, at.Y - NameHigh - SignHigh, wide, 17, SignSize, With(Color.white, color.a), Lies.Middle);
        }

        // Outside the picture: an arrow that points the shortest way to turn, with the words beside it.
        public static void Arrow(Camera camera, Vector3 place, string name, string far, string sign, Color color)
        {
            var local = camera.transform.InverseTransformPoint(place); float right = local.x, down = -local.y;
            var tip = BoxPlaces.Edge(ref right, ref down, Width, Height);
            Shape(HudShapes.Arrow, tip.X - 20, tip.Y - 20, 40, 40, color, Mathf.Atan2(down, right) * Mathf.Rad2Deg);
            float wide = NameWide(name, sign), high = NameHigh + (sign == null ? 0 : SignHigh);
            Name(Free(BoxPlaces.Beside(tip, right, down, wide, high), wide, high, down > 0), name, far, sign, color);
        }

        // Where something is in the picture. deep: how far in front of the camera; behind it when that is less than 0.
        public static Vector2 At(Camera camera, Vector3 place, out float deep) { var s = camera.WorldToScreenPoint(place); deep = s.z; return new Vector2(s.x / Unit, Height - s.y / Unit); }
        public static bool InPicture(Vector2 at, float deep) => deep > 0 && at.x > 0 && at.x < Width && at.y > 0 && at.y < Height;

        // A prompt to hold a key, like the game's own: the key as a picture, what it does, and a bar that fills. low: how far its lower edge is from the bottom of the screen. full: less than 0 for no bar.
        public const float PromptHigh = 62;
        public static void Prompt(float low, IList<KeyPicture> keys, string text, float full)
        {
            var wide = Mathf.Max(330, LineWide("", keys, text, 16, 25) + 48); float x = (Width - wide) / 2, y = Height - low - PromptHigh;
            Fill(x, y, wide, PromptHigh, With(Color.black, 0.72f)); Brackets(x, y, wide, PromptHigh);
            Line("", keys, text, Width / 2, full < 0 ? y + 18 : y + 9, 26, 16, 25, Amber);
            if (full >= 0) Bar(x + 24, y + 43, wide - 48, 9, full, Amber);
        }

        public static void Bar(float x, float y, float w, float h, float full, Color color)
        {
            Frame(x, y, w, h, 1, DarkAmber); Fill(x + 1, y + 1, (w - 2) * Mathf.Clamp01(full), h - 2, color);
        }

        // Words with keys between them. A key that the game has no picture for stands there in letters.
        static readonly KeyPicture[] sNoKeys = new KeyPicture[0];
        static float Gap(float size) => size * 0.6f;
        static float KeyWide(KeyPicture one, float size, float key) => one.Sprite == null ? SizeOf(one.Letters, size).x : key * one.Sprite.rect.width / Mathf.Max(1, one.Sprite.rect.height);

        public static float LineWide(string before, IList<KeyPicture> keys, string after, float size, float key)
        {
            float wide = before == "" ? 0 : SizeOf(before, size).x + Gap(size);
            foreach (var one in keys ?? sNoKeys) wide += KeyWide(one, size, key) + Gap(size);
            return after == "" ? wide - Gap(size) : wide + SizeOf(after, size).x;
        }

        // middle: of all of it. high: of the line, and key of the pictures.
        public static void Line(string before, IList<KeyPicture> keys, string after, float middle, float y, float high, float size, float key, Color color)
        {
            var x = middle - LineWide(before, keys, after, size, key) / 2;
            if (before != "") { var w = SizeOf(before, size).x; Words(before, x, y, w, high, size, color); x += w + Gap(size); }
            foreach (var one in keys ?? sNoKeys)
            {
                var w = KeyWide(one, size, key);
                if (one.Sprite == null) Words(one.Letters, x, y, w, high, size, color); else Picture(one.Sprite, x, y + (high - key) / 2, w, key, Color.white);
                x += w + Gap(size);
            }
            if (after != "") Words(after, x, y, SizeOf(after, size).x, high, size, color);
        }

        // ---- How large words are

        struct Asked : IEquatable<Asked>
        {
            public string Text; public float Size, Wide;
            public bool Equals(Asked other) => Size == other.Size && Wide == other.Wide && Text == other.Text;
            public override bool Equals(object other) => other is Asked asked && Equals(asked);
            public override int GetHashCode() => Text.GetHashCode() ^ Size.GetHashCode() * 31 ^ Wide.GetHashCode() * 17;
        }
        static readonly Dictionary<Asked, Vector2> sSizes = new Dictionary<Asked, Vector2>();
        static TextMeshProUGUI sRuler;
        const float Between = 28;      // more room between two lines, in hundredths of their size: the display's font has none of its own, and they touched

        // wide: where they begin a new line; 0 for all on one.
        public static Vector2 SizeOf(string text, float size, float wide = 0)
        {
            if (string.IsNullOrEmpty(text)) return new Vector2();
            var asked = new Asked { Text = text, Size = size, Wide = wide };
            if (sSizes.TryGetValue(asked, out var known)) return known;
            if (sSizes.Count > 300) sSizes.Clear();
            if (sFont == null || sRuler == null)   // every letter of the display's font is as wide as the others
            {
                var letter = size * 0.62f; var lines = text.Split('\n').Sum(l => wide <= 0 ? 1 : Mathf.Max(1, Mathf.CeilToInt(l.Length * letter / wide)));
                return new Vector2(Mathf.Min(wide <= 0 ? float.MaxValue : wide, text.Split('\n').Max(l => l.Length) * letter), lines * size * 1.35f);   // not kept: it is another one once there is a font
            }
            sRuler.fontSize = size; sRuler.enableWordWrapping = wide > 0;
            var it = sRuler.GetPreferredValues(text, wide > 0 ? wide : 10000, 10000);
            return sSizes[asked] = new Vector2(Mathf.Ceil(it.x) + 1, it.y);
        }

        // ---- The canvas

        static TMP_FontAsset sFont;
        static float sNextFont;
        static Canvas sCanvas;
        static readonly List<Slot> sSlots = new List<Slot>();
        static int sShown;

        public static TMP_FontAsset Font => sFont;
        public static bool HasFont => sFont != null;
        public static bool OwnFont => sFont != null && sFont.name == DisplayFont;   // for tests

        static void FindFont()
        {
            if (OwnFont || Time.realtimeSinceStartup < sNextFont) return;
            sNextFont = Time.realtimeSinceStartup + 3;   // it goes through everything that is loaded
            var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            var font = all.FirstOrDefault(f => f.name == DisplayFont) ?? sFont ?? all.FirstOrDefault(f => f.name == "Rajdhani-Bold SDF") ?? all.FirstOrDefault(f => f.name.StartsWith("Rajdhani", StringComparison.Ordinal));
            if (font == sFont) return;
            sFont = font; sSizes.Clear();
            if (sRuler != null) sRuler.font = sFont;
            foreach (var slot in sSlots) slot.Font(sFont);
        }

        public static void Begin()
        {
            sMarks.Clear(); sTaken.Clear(); Fade = 1;
            Unit = Mathf.Max(0.1f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f)); Width = Screen.width / Unit; Height = Screen.height / Unit;
            FindFont();
            if (sCanvas != null || sFont == null) return;
            sCanvas = Ui.MakeCanvas("Ship Co-op display", Order);
            sCanvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // by the width of the screen or by its height, as the display is
            sRuler = Ui.Rect(sCanvas.transform, "Ruler").gameObject.AddComponent<TextMeshProUGUI>();
            sRuler.font = sFont; sRuler.fontStyle = FontStyles.UpperCase; sRuler.lineSpacing = Between; sRuler.richText = false; sRuler.raycastTarget = false; sRuler.enabled = false;
        }

        public static void End()
        {
            if (sCanvas == null) return;
            for (var i = 0; i < sMarks.Count; i++)
            {
                if (i == sSlots.Count) sSlots.Add(new Slot(sCanvas.transform, i));
                sSlots[i].Show(sMarks[i]);
            }
            for (var i = sMarks.Count; i < sShown; i++) sSlots[i].Hide();
            sShown = sMarks.Count;
        }

        // One thing on the canvas. What isn't said any more is put away and kept for the next one.
        sealed class Slot
        {
            readonly RectTransform mAt;
            RawImage mArea; Image mPicture; TextMeshProUGUI mWords;
            Mark mWas; bool mOn;

            public Slot(Transform parent, int number) { mAt = Ui.Rect(parent, "Box " + number); mAt.anchorMin = mAt.anchorMax = new Vector2(0, 1); mAt.pivot = new Vector2(0.5f, 0.5f); mAt.gameObject.SetActive(false); }

            public void Font(TMP_FontAsset font) { if (mWords != null) mWords.font = font; }
            public void Hide() { if (mOn) mAt.gameObject.SetActive(false); mOn = false; }

            public void Show(Mark m)
            {
                if (!mOn || m.X != mWas.X || m.Y != mWas.Y || m.W != mWas.W || m.H != mWas.H) { mAt.sizeDelta = new Vector2(m.W, m.H); mAt.anchoredPosition = new Vector2(m.X + m.W / 2, -m.Y - m.H / 2); }
                if (!mOn || m.Turn != mWas.Turn) mAt.localRotation = Quaternion.Euler(0, 0, -m.Turn);
                if (m.Is == Kind.Area) { if (mArea == null) mArea = Make<RawImage>("Area"); mArea.color = m.Color; mArea.texture = m.Texture; mArea.uvRect = m.Part; }
                else if (m.Is == Kind.Picture) { if (mPicture == null) mPicture = Make<Image>("Picture"); mPicture.color = m.Color; mPicture.sprite = m.Sprite; }
                else Write(m);
                if (!mOn || m.Is != mWas.Is) { On(mArea, m.Is == Kind.Area); On(mPicture, m.Is == Kind.Picture); On(mWords, m.Is == Kind.Words); }
                if (!mOn) mAt.gameObject.SetActive(true);
                mWas = m; mOn = true;
            }

            void Write(Mark m)
            {
                var anew = mWords == null;
                if (anew) { mWords = Make<TextMeshProUGUI>("Words"); mWords.font = sFont; mWords.fontStyle = FontStyles.UpperCase; mWords.lineSpacing = Between; mWords.richText = false; mWords.overflowMode = TextOverflowModes.Overflow; }
                if (anew || mWords.fontSize != m.Size) mWords.fontSize = m.Size;
                if (anew || mWords.enableWordWrapping != m.Wraps) mWords.enableWordWrapping = m.Wraps;
                var lies = m.Wraps ? (m.Lies == Lies.Left ? TextAlignmentOptions.TopLeft : m.Lies == Lies.Middle ? TextAlignmentOptions.Top : TextAlignmentOptions.TopRight)
                    : m.Lies == Lies.Left ? TextAlignmentOptions.Left : m.Lies == Lies.Middle ? TextAlignmentOptions.Center : TextAlignmentOptions.Right;
                if (anew || mWords.alignment != lies) mWords.alignment = lies;
                if (anew || mWords.text != m.Text) mWords.text = m.Text;
                mWords.color = m.Color;
            }

            T Make<T>(string name) where T : Graphic { var made = Ui.Rect(mAt, name).gameObject.AddComponent<T>(); made.raycastTarget = false; Ui.Stretch(made); return made; }
            static void On(Behaviour part, bool on) { if (part != null && part.enabled != on) part.enabled = on; }
        }

        // ---- Without any font of the game's: the same with Unity's, from OnGUI, which has set the matrix to our units

        static GUIStyle sPlain;
        public static void Plainly(GUIStyle like)
        {
            if (sFont != null || Event.current.type != EventType.Repaint) return;
            if (sPlain == null) sPlain = new GUIStyle(like) { padding = new RectOffset() };
            var before = GUI.matrix;
            foreach (var m in sMarks)
            {
                var at = new Rect(m.X, m.Y, m.W, m.H); GUI.color = m.Color;
                if (m.Turn != 0) GUI.matrix = before * Matrix4x4.TRS(at.center, Quaternion.Euler(0, 0, m.Turn), Vector3.one) * Matrix4x4.Translate(-at.center);
                if (m.Is == Kind.Words)
                {
                    sPlain.fontSize = Mathf.RoundToInt(m.Size); sPlain.wordWrap = m.Wraps;
                    sPlain.alignment = m.Wraps ? TextAnchor.UpperLeft : m.Lies == Lies.Left ? TextAnchor.MiddleLeft : m.Lies == Lies.Middle ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
                    GUI.Label(at, m.Text.ToUpperInvariant(), sPlain);
                }
                else if (m.Is == Kind.Picture)
                {
                    if (m.Sprite == null) continue;
                    var uv = DataUtility.GetOuterUV(m.Sprite); GUI.DrawTextureWithTexCoords(at, m.Sprite.texture, new Rect(uv.x, uv.y, uv.z - uv.x, uv.w - uv.y));
                }
                else GUI.DrawTextureWithTexCoords(at, m.Texture == null ? Texture2D.whiteTexture : m.Texture, m.Part);
                if (m.Turn != 0) GUI.matrix = before;
            }
            GUI.color = Color.white;
        }
    }

    // Our own shapes, white, each made once.
    static class HudShapes
    {
        static Texture2D sArrow, sDiamond, sDot, sStripes;
        public static Texture2D Arrow => sArrow != null ? sArrow : sArrow = Make((x, y) => 4.8f - Mathf.Abs(x + Mathf.Abs(y) - 13) / 1.414f - Mathf.Max(0, Mathf.Abs(y) - 22) * 2);    // to the right: a corner without a shaft
        public static Texture2D Diamond => sDiamond != null ? sDiamond : sDiamond = Make((x, y) => 3.2f - Mathf.Abs(Mathf.Abs(x) + Mathf.Abs(y) - 26) / 1.414f);
        public static Texture2D Dot => sDot != null ? sDot : sDot = Make((x, y) => (28 - Mathf.Abs(x) - Mathf.Abs(y)) / 1.414f);

        // Amber and black, from the lower left to the upper right, as the game's own warning tape. It repeats.
        public static Texture2D Stripes
        {
            get
            {
                if (sStripes != null) return sStripes;
                const int size = 32; sStripes = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color[size * size]; for (var i = 0; i < pixels.Length; i++) pixels[i] = (i % size + size - i / size) % size < size / 2 ? Color.white : Color.black;
                sStripes.SetPixels(pixels); sStripes.Apply(); return sStripes;
            }
        }

        static Texture2D Make(Func<float, float, float> inside) => Pings.Shape(inside);   // how far inside its edge a point is, in pixels, from the middle of 64 x 64
    }
}
