// Shows a player that they are dying, for as long as something takes their life: Core\DyingLook.cs says what, and how strongly. The edges, the ice and the trace of the heart lie under the
// game's own display, so its warnings and the crosshair stay as they are. The colours go from the picture itself, with the game's own means for that (HDRP volumes), so the display keeps its own.
// There is no blood in it, so it shows at every gore level. How: docs\dying.md.
using System;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.UI;
using BBI.Unity.Game;
using Set = ShipCoop.Dials.DyingScreen;

namespace ShipCoop
{
    static class DyingScreen
    {
        const int Order = -100;              // of our canvas: the game's have 0 and more
        const float Line = 40, Under = 214;  // the trace: how high it is, and how far from the bottom. That is above the boxes for level me and a grapple, and below the distance
        const float Beats = 2.5f;            // on it at once. The newest is at its right end, and the spike comes out there with the sound

        static readonly DyingLook sLook = new DyingLook();
        static Canvas sCanvas; static RawImage sDark, sIce, sTrace; static RectTransform sLine; static TextMeshProUGUI sWord, sClock;
        static Volume sAir, sBlood; static Texture2D sEdges, sFrost, sBeat; static Task<byte[][]> sPainting; static int sSaid;

        public static DyingLook Look => sLook;   // for tests
        public static bool Ready => sEdges != null;
        public static bool Shown => sCanvas != null && sCanvas.gameObject.activeSelf;
        public static float Top => Low + Line;     // of the trace and its clock, from the bottom, in the display's units
        static float Low => HudSpace.Bottom(Under, Line + 6);

        internal static void Begin() { sLook.Clear(); if (!Ready && sPainting == null) sPainting = Task.Run(() => new[] { DyingPaint.Edge(), DyingPaint.Ice(), DyingPaint.Trace() }); }

        internal static void Late()
        {
            if (sPainting != null && sPainting.IsCompleted)
            {
                var done = sPainting; sPainting = null; var all = done.Result;
                sFrost = Paint(DyingPaint.IceWide, DyingPaint.IceHigh, all[1], TextureWrapMode.Clamp); sBeat = Paint(DyingPaint.TraceWide, DyingPaint.TraceHigh, all[2], TextureWrapMode.Repeat); sEdges = Paint(DyingPaint.EdgeWide, DyingPaint.EdgeHigh, all[0], TextureWrapMode.Clamp);
            }
            if (Ready) Show();
        }

        static void Show()
        {
            sLook.Step(Dying.Now, Time.deltaTime);
            if (!sLook.Shows || sLook.Air + sLook.Blood <= 0) { Hide(); return; }
            if (sCanvas == null) Make();
            if (!sCanvas.gameObject.activeSelf) { sCanvas.gameObject.SetActive(true); sSaid = int.MinValue; }

            float strong = Set.Strong / 100, air = sLook.Air, blood = sLook.Blood, both = air + blood, pulse = sLook.Pulse;
            Weigh(sAir, air * strong); Weigh(sBlood, blood * strong);

            // One texture for the edges of both, in a colour between the two
            var dark = Color.Lerp(new Color(0.20f, 0, 0.008f), new Color(0.004f, 0.010f, 0.022f), air / both);
            dark.a = Mathf.Clamp01(((0.35f + 0.6f * both) + 0.06f * pulse * blood) * strong); sDark.color = dark; sDark.uvRect = Middle(0.72f + 0.42f * both + 0.015f * pulse * blood);
            sIce.enabled = air > 0; if (air > 0) { sIce.color = new Color(0.78f, 0.90f, 1, Mathf.Clamp01((0.15f + 0.6f * air) * strong)); sIce.uvRect = Middle(0.76f + 0.24f * air); }

            // The trace, in the colours of the game's display
            var color = Color.Lerp(Ui.Orange, new Color(1, 0.22f, 0.14f), sLook.Near * 1.4f); sTrace.color = color; sTrace.uvRect = new Rect((float)(sLook.Beats % 1) + DyingPaint.Spike - Beats, 0, Beats, 1);
            sTrace.rectTransform.sizeDelta = new Vector2(170, Line * sLook.High);
            var left = DyingLook.Whole(sLook.Left); if (left != sSaid) { sSaid = left; sClock.text = DyingLook.Clock(left); }
            if (sWord.text != sLook.Word) sWord.text = sLook.Word;
            sWord.color = sClock.color = color;
            var unit = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f) / (Screen.height / 1080f);   // the display goes by the width when the screen is narrow, and our canvas by the height
            sLine.anchoredPosition = new Vector2(0, Low * unit); sLine.localScale = new Vector3(unit, unit, 1);

            if (sLook.Beat && sLook.Heart > 0) OurSounds.Own(Heard.Heart, sLook.Heart * Set.Heart / 100);
        }

        // The part of a picture that is shown: 1 all of it, and less only what is around its middle, where there is less of it.
        static Rect Middle(float part) => new Rect(0.5f - part / 2, 0.5f - part / 2, part, part);

        static void Weigh(Volume volume, float weight) { if (volume == null) return; volume.weight = Mathf.Clamp01(weight); volume.enabled = weight > 0; }

        static void Hide()
        {
            if (sCanvas != null && sCanvas.gameObject.activeSelf) sCanvas.gameObject.SetActive(false);
            Weigh(sAir, 0); Weigh(sBlood, 0);
        }

        // ---- Making it, once

        static void Make()
        {
            sCanvas = Ui.MakeCanvas("ShipCoop dying", Order);
            sDark = Picture(sCanvas.transform, "Edges", sEdges); Ui.Stretch(sDark); sIce = Picture(sCanvas.transform, "Ice", sFrost); Ui.Stretch(sIce);
            sLine = Ui.Rect(sCanvas.transform, "Heart"); sLine.anchorMin = sLine.anchorMax = new Vector2(0.5f, 0); sLine.pivot = new Vector2(0.5f, 0); sLine.sizeDelta = new Vector2(520, Line);
            sTrace = Picture(sLine, "Trace", sBeat); sTrace.rectTransform.anchorMin = sTrace.rectTransform.anchorMax = sTrace.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            sWord = Words("", TextAlignmentOptions.MidlineRight, 0); sClock = Words("", TextAlignmentOptions.MidlineLeft, 355);
            try { sAir = Colours("without air", -35, -1.1f, 12, new Color(0.62f, 0.78f, 1)); sBlood = Colours("bleeding", -92, -0.7f, 18, new Color(1, 0.93f, 0.90f)); }
            catch (Exception e) { Coop.Instance.Log.LogWarning("The dying screen keeps its colours: " + e); }   // the rest shows it as well
        }

        static RawImage Picture(Transform parent, string name, Texture2D of) { var image = Ui.Rect(parent, name).gameObject.AddComponent<RawImage>(); image.texture = of; image.raycastTarget = false; return image; }
        static TextMeshProUGUI Words(string text, TextAlignmentOptions align, float x) { var words = Ui.Label(sLine, text, 25, Ui.Orange, "SemiBold", align); words.enableWordWrapping = false; Ui.Place(words, x, 0, 165, Line); return words; }

        // For the whole view, where the game's own blur of somebody without oxygen is. In between, the game's own values and these are mixed by its weight.
        static Volume Colours(string name, float colours, float light, float contrast, Color tint)
        {
            var controller = OwnCutter.Own<PlayerVitalityController>(); var like = controller == null ? null : controller.AsphyxiationBlurVolume;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.hideFlags = HideFlags.HideAndDontSave;
            var look = profile.Add<ColorAdjustments>(); look.saturation.Override(colours); look.postExposure.Override(light); look.contrast.Override(contrast); look.colorFilter.Override(tint);
            var volume = new GameObject("ShipCoop dying, " + name) { hideFlags = HideFlags.HideAndDontSave, layer = like == null ? 0 : like.gameObject.layer }.AddComponent<Volume>();
            UnityEngine.Object.DontDestroyOnLoad(volume.gameObject); volume.isGlobal = true; volume.priority = 900; volume.weight = 0; volume.sharedProfile = profile; volume.enabled = false;
            return volume;
        }

        static Texture2D Paint(int wide, int high, byte[] opaque, TextureWrapMode wrap)
        {
            var made = new Texture2D(wide, high, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = wrap, filterMode = FilterMode.Bilinear }; var all = new Color32[opaque.Length];
            for (var i = 0; i < all.Length; i++) all[i] = new Color32(255, 255, 255, opaque[i]);
            made.SetPixels32(all); made.Apply(false, true); return made;
        }

        // The three textures stay for the next ship.
        internal static void End()
        {
            sLook.Clear(); if (sCanvas != null) UnityEngine.Object.Destroy(sCanvas.gameObject); sCanvas = null;
            foreach (var volume in new[] { sAir, sBlood }) if (volume != null) { if (volume.sharedProfile != null) { foreach (var part in volume.sharedProfile.components) UnityEngine.Object.Destroy(part); UnityEngine.Object.Destroy(volume.sharedProfile); } UnityEngine.Object.Destroy(volume.gameObject); }
            sAir = sBlood = null;
        }
    }

    sealed class DyingScreenFeature : Feature
    {
        public override FeatureId Is => FeatureId.DyingScreen;
        public override When Runs => When.InShip;
        public override void Begin(int visit) { DyingScreen.Begin(); }
        public override void Late() { DyingScreen.Late(); }   // after it is known how near death is
        public override void End() { DyingScreen.End(); }
    }
}
