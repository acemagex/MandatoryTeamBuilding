// A field to type a line in: for the chat, and for what goes with a problem report. It has the keyboard as soon as it is there, and the game's controls are off
// meanwhile. It asks for no ship and no session, so it works in the main menu too.
// The report's stands in the box in which the game asks something, in the middle of the screen, with the same buttons. The chat's is a prompt on the helmet display, above what the
// crew say, and it stays there while they begin and end. The field is the same in both.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    public sealed class TypeBox
    {
        public enum Did { Nothing, Enter, Escape }

        static readonly List<TypeBox> sOpen = new List<TypeBox>();   // the last one has the keyboard
        static int sClosed = -1;

        // Whether what the player types goes into a box. Also for the rest of the frame in which one closed: its Enter would open the chat.
        public static bool Any { get { return sOpen.Count > 0 || sClosed == Time.frameCount; } }

        readonly string mName; readonly int mLongest; readonly bool mAsks;
        TypedLine mTyped;
        string mHint;
        int mBegan;
        bool mFresh;
        GameObject mBox;
        TextMeshProUGUI mLine, mEmpty;

        public string Test;                                  // for tests: typed instead of the keyboard
        public bool GameLook { get; private set; }           // it has the display's font
        public bool Open { get { return sOpen.Contains(this); } }
        public string Text { get { return mTyped == null ? "" : mTyped.Text; } }

        // asks: like a question of the game. Otherwise it stands on the display.
        public TypeBox(string name, int longest, bool asks = false) { mName = name; mLongest = longest; mAsks = asks; }

        // What Enter and Escape do, for the player to read.
        public string Yes = "", No = "";

        // On the display: how far its lower edge is from the bottom of the screen, and its upper one.
        public float Low;
        public float Top => Low + mHigh;
        float mHigh;

        // hint: the question in one that asks, else what stands in the field while it is empty. False when there is no box to see. It takes the keyboard all the same, until End.
        public bool Begin(string title, string hint)
        {
            if (Open) return true;
            mTyped = new TypedLine(mLongest); mHint = hint; mBegan = Time.frameCount; mFresh = false; Test = null;
            sOpen.Add(this);
            Controls.Off(mName, true);
            try { GameLook = Hud.OwnFont; mFits = null; if (mAsks) Ask(title); else Stand(title); Show(); return true; }
            catch (Exception e) { Coop.Instance.Log.LogWarning("No box to type in (" + mName + "): " + e.GetBaseException().Message); return false; }
        }

        public void End()
        {
            if (sOpen.Remove(this)) sClosed = Time.frameCount;
            Controls.Off(mName, false);
            if (mBox != null) UnityEngine.Object.Destroy(mBox);
            mBox = null; mLine = mEmpty = null; mFrame = null;
        }

        // Every frame while it is open.
        public Did Update()
        {
            if (!Open) return Did.Nothing;
            var typed = Test; Test = null;
            if (typed == null && sOpen[sOpen.Count - 1] == this && sClosed != Time.frameCount && mBegan != Time.frameCount)   // not the key that opened it as the first letter
            {
                if (Input.GetKeyDown(KeyCode.Escape)) return Did.Escape;
                if (mFrame != null && Cursor.visible && Ui.Pressed) { if (Ui.Under(mYes)) return Did.Enter; if (Ui.Under(mNo)) return Did.Escape; }   // in the menus there is a mouse
                // A key that was down already, such as the one to fly on with, goes on giving its letter. That ends when another goes down, or none is.
                mFresh |= !Input.anyKey || (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2));
                if (mFresh) typed = Input.inputString;
            }
            if (typed != null && typed.IndexOf(Ui.Esc) >= 0) return Did.Escape;   // a test's
            if (typed != null && mTyped.Add(typed)) return Did.Enter;
            Controls.Keep();
            Show();
            return Did.Nothing;
        }

        // ---- The field, as the one in which a new profile gets its name

        Image mField, mWell;
        string mFits;

        void MakeField(float size)
        {
            mField = Ui.Fill(mFrame.transform, "Field", Hud.DarkAmber); mWell = Ui.Fill(mField.transform, "Well", new Color(0.05f, 0.047f, 0.03f));
            mLine = Ui.Label(mWell.transform, "", size, Hud.Amber, "SemiBold", TextAlignmentOptions.MidlineLeft);
        }

        // As high as the text needs, and at least this. Returns how high.
        float FitField(float x, float y, float wide, float least)
        {
            const float aside = 14; float inside = wide - 4 - 2 * aside, high = least;
            if (Text != "") high = Mathf.Max(least, Mathf.Ceil(mLine.GetPreferredValues(Text + "|", inside, 10000).y) + 16);
            Ui.Place(mField, x, y, wide, high); Ui.Place(mWell, 2, 2, wide - 4, high - 4); Ui.Place(mLine, aside, 0, inside, high - 4);
            return high;
        }

        void Show()
        {
            if (mLine == null) return;
            mLine.text = Text + (Time.unscaledTime % 1 < 0.5f ? "|" : " ");
            if (mEmpty != null) mEmpty.enabled = Text == "";
            if (mFits != Text) { mFits = Text; if (mAsks) FitQuestion(); else FitPrompt(); }
            if (!mAsks) mFrame.rectTransform.anchoredPosition = new Vector2(0, Low);
        }

        // ---- On the display: what it is for and the keys, and below that the field

        const float PromptWide = 720, Aside = 24, RowAt = 12, RowHigh = 22, PromptField = RowAt + RowHigh + 8;

        void Stand(string title)
        {
            var canvas = Ui.MakeCanvas("Ship Co-op " + mName, 590); mBox = canvas.gameObject;       // below one that asks
            canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // in the display's units, on every shape of screen
            mFrame = Ui.Fill(canvas.transform, "Back", new Color(0, 0, 0, 0.72f));
            var at = mFrame.rectTransform; at.anchorMin = at.anchorMax = at.pivot = new Vector2(0.5f, 0);
            for (var side = 0; side < 2; side++)
            {
                Bracket(new Vector2(side, 0), new Vector2(side, 1), new Vector2(2, 0));
                for (var end = 0; end < 2; end++) Bracket(new Vector2(side, end), new Vector2(side, end), new Vector2(12, 2));
            }
            Say(mFrame.transform, title, 14, Color.white, Aside, RowAt, PromptWide / 2, RowHigh).alignment = TextAlignmentOptions.Left;
            Key(KeyCode.Return, Yes, Key(KeyCode.Escape, No, PromptWide - Aside) - 22);
            MakeField(20);
            mEmpty = Ui.Label(mWell.transform, mHint, 20, new Color(1, 1, 1, 0.49f), "SemiBold", TextAlignmentOptions.MidlineLeft); mEmpty.fontStyle = FontStyles.UpperCase; Ui.Place(mEmpty, 22, 0, PromptWide / 2, 36);
        }

        void FitPrompt()
        {
            mHigh = PromptField + FitField(Aside, PromptField, PromptWide - 2 * Aside, 40) + 14;
            mFrame.rectTransform.sizeDelta = new Vector2(PromptWide, mHigh);
        }

        // One line of the brackets at both sides, as at the game's own prompts. from, to: its ends, as parts of the box.
        void Bracket(Vector2 from, Vector2 to, Vector2 size)
        {
            var line = Ui.Fill(mFrame.transform, "Bracket", Hud.DarkAmber).rectTransform;
            line.anchorMin = from; line.anchorMax = to; line.pivot = new Vector2(from.x, (from.y + to.y) / 2); line.anchoredPosition = Vector2.zero; line.sizeDelta = size;
        }

        // A key and what it does, up to this right edge. Returns its left one.
        float Key(KeyCode key, string does, float right)
        {
            var its = KeyPictures.Of(key); if (its.Sprite == null) does = its.Letters + " " + does;
            var label = Say(mFrame.transform, does, 14, Hud.Amber, 0, RowAt, 0, RowHigh); var wide = Mathf.Ceil(label.GetPreferredValues().x) + 1;
            right -= wide; Ui.Place(label, right, RowAt, wide, RowHigh);
            if (its.Sprite == null) return right;
            wide = RowHigh * its.Sprite.rect.width / Mathf.Max(1, its.Sprite.rect.height); right -= wide + 8;
            var picture = Ui.Fill(mFrame.transform, "Key", Color.white); picture.sprite = its.Sprite; Ui.Place(picture, right, RowAt, wide, RowHigh);
            return right;
        }

        // ---- One that asks

        const float Wide = 720, Bar = 47, Edge = 8, FieldAt = 132, Side = 40, ButtonWide = 300, ButtonHigh = 44;
        Image mFrame, mInside, mYes, mNo;

        void Ask(string title)
        {
            var canvas = Ui.MakeCanvas("Ship Co-op " + mName, 600); mBox = canvas.gameObject;   // above the F8 menu
            canvas.gameObject.AddComponent<GraphicRaycaster>();     // so that a click on it doesn't also press what lies behind it
            var behind = Ui.Fill(canvas.transform, "Behind", new Color(0, 0, 0, 0.45f)); Ui.Stretch(behind); behind.raycastTarget = true;
            mFrame = Ui.Fill(canvas.transform, "Frame", Hud.DarkAmber);
            mFrame.rectTransform.anchorMin = mFrame.rectTransform.anchorMax = mFrame.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            mInside = Ui.Fill(mFrame.transform, "Inside", new Color(0.02f, 0.02f, 0.02f));
            Say(mFrame.transform, title, 24, Hud.Dark, 0, 0, Wide, Bar);
            Say(mFrame.transform, mHint, 16, Color.white, 0, 66, Wide, 24);
            Say(mFrame.transform, "Work goes on behind this box", 13, new Color(0.66f, 0.64f, 0.56f), 0, 90, Wide, 24);
            MakeField(24);
            mNo = Button(No, KeyPictures.Of(KeyCode.Escape), false); mYes = Button(Yes, KeyPictures.Of(KeyCode.Return), true);
        }

        static TextMeshProUGUI Say(Transform parent, string text, float size, Color color, float x, float y, float w, float h)
        {
            var label = Ui.Label(parent, text, size, color, "Bold", TextAlignmentOptions.Center);
            if (Hud.Font != null) label.font = Hud.Font;
            label.fontStyle = FontStyles.UpperCase; label.enableWordWrapping = false; Ui.Place(label, x, y, w, h);
            return label;
        }

        // The one for Enter is filled, as the game's own.
        Image Button(string text, KeyPicture key, bool filled)
        {
            var button = Ui.Fill(mFrame.transform, text, Hud.Amber);
            if (!filled) Ui.Place(Ui.Fill(button.transform, "Inside", new Color(0.02f, 0.02f, 0.02f)), 2, 2, ButtonWide - 4, ButtonHigh - 4);
            const float high = 25, gap = 10; var color = filled ? Hud.Dark : Hud.Amber; var wide = 0f;
            if (key.Sprite != null) wide = high * key.Sprite.rect.width / Mathf.Max(1, key.Sprite.rect.height) + gap; else text = key.Letters + " " + text;
            var label = Say(button.transform, text, 18, color, 0, 0, ButtonWide, ButtonHigh);
            var from = (ButtonWide - wide - Mathf.Min(label.GetPreferredValues().x, ButtonWide - wide - 16)) / 2;
            label.alignment = TextAlignmentOptions.Left; label.enableAutoSizing = true; label.fontSizeMax = 18; label.fontSizeMin = 11;
            Ui.Place(label, from + wide, 0, ButtonWide - from - wide - 8, ButtonHigh);
            if (key.Sprite == null) return button;
            var picture = Ui.Fill(button.transform, "Key", Color.white); picture.sprite = key.Sprite; Ui.Place(picture, from, (ButtonHigh - high) / 2, wide - gap, high);
            return button;
        }

        // All that is below the field goes down with it.
        void FitQuestion()
        {
            var high = FitField(Side, FieldAt, Wide - 2 * Side, 46); var all = FieldAt + high + 30 + ButtonHigh + 38;
            mFrame.rectTransform.sizeDelta = new Vector2(Wide, all); Ui.Place(mInside, Edge, Bar, Wide - 2 * Edge, all - Bar - Edge);
            Ui.Place(mNo, Side, FieldAt + high + 30, ButtonWide, ButtonHigh); Ui.Place(mYes, Wide - Side - ButtonWide, FieldAt + high + 30, ButtonWide, ButtonHigh);
        }
    }
}
