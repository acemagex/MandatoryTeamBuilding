// "[N] SKIP" beside the speaker's name in the game's comms box, for as long as the key that skips dialog (SkipTalk.cs) would stop them.
// It is made of the game's own parts: its picture of the key, and the font and the yellow of that line. Chat and the suit's warnings
// come in the same box and can't be skipped, so they don't have it. With the subtitles turned off there is no box, and no hint.
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    public static class SkipHint
    {
        const string Ours = "Ship Co-op skip", Says = "SKIP";
        const float Every = 0.1f;                       // seconds between two looks at who speaks
        const float KeyTall = 1.5f, Apart = 0.4f;       // in heights of the letters

        static class Its   // filled in by Patch
        {
            public static readonly Private<SubtitleEntry, SubtitleHeaderContainer> Line = new Private<SubtitleEntry, SubtitleHeaderContainer>("m_SubtitleHeader");
            public static readonly Private<SubtitleHeaderContainer, LocalizedTextMeshProUGUI> Who = new Private<SubtitleHeaderContainer, LocalizedTextMeshProUGUI>("m_LocCharacterName");
            public static readonly Private<SubtitleHeaderContainer, LocalizedTextMeshProUGUI> Where = new Private<SubtitleHeaderContainer, LocalizedTextMeshProUGUI>("m_LocCharacterLocation");
        }

        sealed class One
        {
            public SubtitleEntry Box;       // the game's, for one speaker
            public bool New = true;         // the game has filled it again since we last looked at its letters
            public LayoutElement Part;      // ours. Null until it is first shown
            public Image Key;
            public TextMeshProUGUI Text;
        }

        static readonly List<One> sOnes = new List<One>();   // only those that something was said in
        static float sNext;

        // For tests: in so many boxes the player sees it. The end screen has a comms box of its own. That one stays in the Hab and goes on working there, but nothing draws it.
        public static int Showing => sOnes.Count(o => o.Part != null && o.Part.isActiveAndEnabled && o.Part.GetComponentsInParent<Canvas>(true).All(c => c.enabled));

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(SubtitleEntry), "ShowSubtitleSegment", after: "AfterSegment");
        }

        static void AfterSegment(SubtitleEntry __instance)
        {
            var one = sOnes.Find(o => o.Box == __instance);
            if (one == null)
            {
                sOnes.RemoveAll(o => o.Box == null);   // gone with their scene
                sOnes.Add(one = new One { Box = __instance });
            }
            one.New = true;
            sNext = 0;
        }

        public static void Update(Coop coop)
        {
            if (sOnes.Count == 0 || Time.unscaledTime < sNext) return;
            sNext = Time.unscaledTime + Every;
            foreach (var one in sOnes)
            {
                if (one.Box == null) continue;
                var who = one.Box.IsVisible ? one.Box.Character : null;
                var show = who != null && SkipTalk.Speaks(who) && SkipTalk.Allowed(coop);
                if (show && one.Part == null) Make(one);
                if (show && one.New) { Fit(one); one.New = false; }
                if (one.Part != null && one.Part.gameObject.activeSelf != show) one.Part.gameObject.SetActive(show);
            }
        }

        public static void End()
        {
            foreach (var one in sOnes) if (one.Part != null) UnityEngine.Object.Destroy(one.Part.gameObject);
            sOnes.Clear();
        }

        static void Make(One one)
        {
            one.Part = Ui.Rect(Its.Line.Of(one.Box).transform, Ours).gameObject.AddComponent<LayoutElement>();
            one.Key = Ui.Fill(one.Part.transform, "Key", Color.white);
            one.Text = Ui.Label(one.Part.transform, "", 12, Color.white, "SemiBold", TextAlignmentOptions.Left);
            one.Text.enableWordWrapping = false;
        }

        // The player can choose how big the subtitles are, and some speakers have their portrait and their name on the right.
        static void Fit(One one)
        {
            var line = Its.Line.Of(one.Box); var name = Its.Who.Of(line).TMProText;
            var its = KeyPictures.Of(SkipTalk.Key); var picture = its.Sprite; var tall = name.fontSize; var key = picture == null ? 0 : tall * KeyTall;
            one.Text.font = name.font; one.Text.fontSharedMaterial = name.fontSharedMaterial; one.Text.fontStyle = name.fontStyle; one.Text.fontSize = tall;
            one.Text.text = picture == null ? its.Letters.ToUpperInvariant() + " " + Says : Says;
            one.Text.color = one.Key.color = Its.Where.Of(line).TMProText.color;
            one.Key.sprite = picture; one.Key.enabled = picture != null;
            var wide = one.Text.GetPreferredValues(one.Text.text).x; var from = picture == null ? 0 : key + tall * Apart;
            Put(one.Key, 0, key, key); Put(one.Text, from, wide, key);
            one.Part.preferredWidth = from + wide; one.Part.preferredHeight = tall;   // the key stands out a little above and below: the line gets no taller, and nothing moves
            if (name.transform.GetSiblingIndex() == 0) one.Part.transform.SetAsLastSibling(); else one.Part.transform.SetAsFirstSibling();   // the name stays next to the portrait
        }

        static void Put(Component part, float x, float wide, float tall)
        {
            var at = (RectTransform)part.transform;
            at.anchorMin = at.anchorMax = at.pivot = new Vector2(0, 0.5f);
            at.anchoredPosition = new Vector2(x, 0); at.sizeDelta = new Vector2(wide, tall);
        }
    }

    sealed class SkipHintFeature : Feature
    {
        readonly Coop mCoop;
        public SkipHintFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.SkipHint;
        public override When Runs => When.Always;
        public override bool Wanted => SkipTalk.Key != KeyCode.None && mCoop.Features.IsOn(FeatureId.SkipDialog);
        public override string WithoutPatches => "The comms box won't show the key that skips dialog";
        public override void Patch(PatchSet patches) { SkipHint.Patch(patches.Of(typeof(SkipHint))); }
        public override void Update() { SkipHint.Update(mCoop); }
        public override void End() { SkipHint.End(); }
    }
}
