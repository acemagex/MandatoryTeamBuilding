// The green line at the top of the Hab: START SHIFT in the views of the room, with how many are ready, and the seconds of a countdown. The
// job board and a few views have none of the game's, so there a copy of it stands at the same place. Its key is held, as the game has it: in
// the room it leads to the board, and on the board the host starts with it, or stops the countdown.
using System;
using System.Collections.Generic;
using BBI.Unity.Game;
using Doozy.Engine.UI;
using TMPro;
using UnityEngine;

namespace ShipCoop
{
    sealed class CrewLine : CrewPlace
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<Hab3DController, List<GameObject>> Lines = new Private<Hab3DController, List<GameObject>>("m_GlobalStartShiftObjects");
            public static readonly Private<PressAndHoldButton, bool> Spent = new Private<PressAndHoldButton, bool>("mDisabled");   // a key that is down doesn't count until it is pressed anew
        }

        sealed class One
        {
            public GameObject Part, Key;                 // Key: the picture of it, with the ring that fills
            public UIButton Button;
            public Vector2 Place;                        // as the game has it
            public LocalizedTextMeshProUGUI Label;       // after the key. Null on our copy, on which the game writes nothing
            public TextMeshProUGUI After, Before, More;  // the last two are ours, and only made once something is to stand there
        }

        const string Ours = "Ship Co-op ";               // what we add to the line begins with it
        readonly List<One> mLines = new List<One>();     // the game's
        One mCopy;
        PressAndHoldButton mCopyKey;
        Transform mRoom;                                 // what the views of the room are in
        GameObject mTerminal;                            // the view of standing at the terminal
        LineWords mSays;
        bool mOnBoard, mKeyFree;
        readonly GameLabels mLabels = new GameLabels();

        public override string Name => "line for starting the shift";
        public string Says => mSays == null ? "the game's" : mSays.Before + " [" + mSays.Does + "] " + mSays.After + (mSays.After != "" && mSays.More != "" ? ", " : "") + mSays.More;   // for tests

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(UIButton), "ExecuteLongClick", before: "BeforeHeld");
        }

        protected override bool Found => mLines.Count > 0 && mLines[0].Part != null;

        protected override bool Look()
        {
            mLines.Clear(); mCopy = null; mCopyKey = null; mSays = null;
            var hab = HabCrew.InScene<Hab3DController>();
            if (hab == null) return false;
            var found = new List<One>();
            foreach (var part in There(Its.Lines.Of(hab), "list of the lines for starting the shift")) if (part != null) found.Add(Parts(part));
            var first = There(found.Count == 0 ? null : found[0], "line for starting the shift");
            var canvases = first.Part.GetComponentsInParent<Canvas>(true);
            mRoom = There(canvases.Length == 0 ? null : canvases[0], "canvas for the views of the Hab").transform;
            mTerminal = There(mRoom.Find("Workstation_Screen"), "view of the terminal").gameObject;
            mLines.AddRange(found);   // last: until then nothing was found
            return true;
        }

        static One Parts(GameObject part)
        {
            var label = There(GameLabels.In(part), "text on the line for starting the shift");
            return new One { Part = part, Place = ((RectTransform)part.transform).anchoredPosition, Button = There(part.GetComponent<UIButton>(), "button on the line for starting the shift"), Label = label, After = There(label.TMProText, "text on the line for starting the shift"), Key = There(part.transform.Find("Button Prompt"), "key on the line for starting the shift").gameObject };
        }

        protected override void Keep(CrewSeen seen, bool news)
        {
            var onBoard = CrewScreens.Board.Open; var keyFree = onBoard || !mTerminal.activeInHierarchy;   // elsewhere on the terminal the same key does other things
            if (news || onBoard != mOnBoard || keyFree != mKeyFree) { mOnBoard = onBoard; mKeyFree = keyFree; mSays = CrewWords.Line(seen, onBoard, keyFree); }
            var there = false;
            foreach (var one in mLines) if (one.Part != null && one.Part.activeInHierarchy) { there = true; Write(one); Place(one, onBoard); }
            var copy = mSays != null && !there && (onBoard || seen.Left >= 0);
            if (copy && mCopy == null) mCopy = Copy();
            if (mCopy == null) return;
            if (copy) { Write(mCopy); Place(mCopy, onBoard); }
            // The key that led to the board can still be down when the copy comes on there, and would start the countdown without anybody wanting that.
            if (copy && !mCopy.Part.activeInHierarchy) Its.Spent.Set(mCopyKey, true);
            if (mCopy.Part.activeSelf != copy) mCopy.Part.SetActive(copy);
        }

        // Over the board's yellow bar there is a little less room than in the room. It goes by where the line is, and not by where we put it last:
        // whenever it goes off, the game's button puts itself back to where it first came on.
        static void Place(One one, bool onBoard)
        {
            var at = (RectTransform)one.Part.transform; var size = onBoard ? 0.9f : 1; var place = onBoard ? new Vector2(one.Place.x, -15) : one.Place;
            if (at.anchoredPosition == place) return;
            at.anchoredPosition = place;
            at.localScale = new Vector3(size, size, 1);
        }

        // For tests: the key of the line that shows was held for long enough.
        public void Hold()
        {
            var one = mCopy != null && mCopy.Part.activeInHierarchy ? mCopy : mLines.Find(o => o.Part != null && o.Part.activeInHierarchy);
            if (one != null) one.Button.ExecuteLongClick(false);
        }

        void Write(One one)
        {
            var before = mSays == null ? "" : mSays.Before; var more = mSays == null ? "" : mSays.More; var after = mSays == null || mSays.After != "";
            if (one.After.gameObject.activeSelf != after) one.After.gameObject.SetActive(after);
            if (after && one.Label != null) mLabels.Write(one.Label, mSays?.After);
            else if (after && one.After.text != mSays.After) one.After.text = mSays.After;
            if (before != "" && one.Before == null) { one.Before = Beside(one); one.Before.transform.SetSiblingIndex(0); }
            if (more != "" && one.More == null)
            {
                one.More = Beside(one); one.More.transform.SetSiblingIndex(one.After.transform.GetSiblingIndex() + 1);
                var color = one.After.color; color.a *= 0.72f;
                GameCopy.Plain(one.More, one.More.alignment);
                one.More.color = color; one.More.fontSize = one.After.fontSize * 0.88f; one.More.fontStyle &= ~FontStyles.Bold;
            }
            Fill(one.Before, before); Fill(one.More, more);
            var key = mSays == null || mSays.Does != CrewDoes.Nothing;
            if (one.Key.activeSelf != key) one.Key.SetActive(key);
        }

        static void Fill(TextMeshProUGUI text, string says)
        {
            if (text == null) return;
            if (text.text != says) text.text = says;
            if (text.gameObject.activeSelf != (says != "")) text.gameObject.SetActive(says != "");
        }

        // One more text on the line, like the one after the key.
        static TextMeshProUGUI Beside(One one) { return GameCopy.Of(one.After.gameObject, one.Part.transform, Ours + "text").GetComponent<TextMeshProUGUI>(); }

        One Copy()
        {
            // Made where nothing is on, so that nothing of it runs before it is ours.
            var aside = new GameObject("Ship Co-op"); aside.SetActive(false);
            try
            {
                var part = UnityEngine.Object.Instantiate(mLines[0].Part, aside.transform, false);
                part.name = Ours + "start line";
                var copy = Parts(part);
                copy.Label = null;
                foreach (var label in part.GetComponentsInChildren<LocalizedTextMeshProUGUI>(true)) UnityEngine.Object.DestroyImmediate(label);   // the game writes nothing on it
                for (var i = part.transform.childCount - 1; i >= 0; i--)
                {
                    var child = part.transform.GetChild(i).gameObject;
                    if (child.name == "Button State Controller" || child.name.StartsWith(Ours)) UnityEngine.Object.DestroyImmediate(child);   // the story hides the game's line with the first one. The first line may have texts of ours already
                }
                copy.Place = mLines[0].Place;
                mCopyKey = There(part.GetComponent<PressAndHoldButton>(), "key to hold on the line for starting the shift");
                part.SetActive(false);
                part.transform.SetParent(mRoom, false);
                return copy;
            }
            finally { UnityEngine.Object.Destroy(aside); }
        }

        // The key was held for long enough.
        static bool BeforeHeld(UIButton __instance)
        {
            var it = CrewScreens.Line;
            if (!it.On || HabCrew.TestOld) return true;
            var ours = it.mCopy != null && it.mCopy.Button == __instance;
            if (!ours && !it.mLines.Exists(o => o.Button == __instance)) return true;
            try
            {
                if (CrewScreens.Ask.Up) return false;   // the question is open
                var does = it.mSays == null ? CrewDoes.Game : it.mSays.Does;
                if (does == CrewDoes.Start || does == CrewDoes.Stop) { HabCrew.Do(does, 0); CrewScreens.Again(); return false; }
            }
            catch (Exception e) { CrewScreens.Broke(e); }
            return !ours;   // the game's own lead to the job board
        }

        protected override void GiveBack()
        {
            mSays = null;
            if (mCopy != null && mCopy.Part != null) UnityEngine.Object.Destroy(mCopy.Part);
            mCopy = null; mCopyKey = null;
            foreach (var one in mLines)
            {
                foreach (var ours in new[] { one.Before, one.More }) if (ours != null) UnityEngine.Object.Destroy(ours.gameObject);
                one.Before = one.More = null;
                if (one.Key != null) one.Key.SetActive(true);
                if (one.After != null) one.After.gameObject.SetActive(true);
                if (one.Part != null) Place(one, false);
            }
            mLabels.GiveBack();
        }
    }
}
