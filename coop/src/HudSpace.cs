// Where the mod's own boxes can go without covering the game's display: between the distance readout and the
// health and fuel bars, or higher while the game shows subtitles there. Heights are in units of 1/1920 of the width, from the bottom.
using System;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.UI;

namespace ShipCoop
{
    public static class HudSpace
    {
        const float Readout = 274, AboveReadout = 290, Apart = 10, Lifted = 64;   // Lifted: how much higher than on their own panel the game shows its subtitles

        static class Its { public static readonly Private<SubtitleUIController, SubtitleEntry[]> Entries = new Private<SubtitleUIController, SubtitleEntry[]>("m_SubtitleEntries"); }
        static SubtitleUIController sSubtitles;
        static float sLookAgain, sTop;
        static int sFrame = -1;
        static bool sFailed;

        // How high the bottom of a box should be.
        public static float Bottom(float normal, float tall)
        {
            var bottom = Math.Max(normal, Subtitles() + Apart);
            return bottom + tall > Readout ? Math.Max(AboveReadout, bottom) : bottom;
        }

        // The top of what the game is saying now. Very low when there is nothing.
        public static float Subtitles()
        {
            if (sFailed || sFrame == Time.frameCount) return sTop;
            sFrame = Time.frameCount;
            sTop = -1000;
            try
            {
                if (sSubtitles == null)
                {
                    if (Time.realtimeSinceStartup < sLookAgain) return sTop;
                    sLookAgain = Time.realtimeSinceStartup + 2;
                    sSubtitles = UnityEngine.Object.FindObjectOfType<SubtitleUIController>();
                    if (sSubtitles == null) return sTop;
                }
                var corners = new Vector3[4];
                foreach (var entry in Its.Entries.Of(sSubtitles).Where(e => e != null && e.gameObject.activeInHierarchy && (e.IsVisible || e.IsHiding)))
                    foreach (var shape in entry.GetComponentsInChildren<Graphic>().Where(g => g.enabled && g.color.a > 0.05f && g.canvas != null && g.name != "Head_Image"))   // the portrait is cut off by its frame, and no higher than the name
                    {
                        var panel = (RectTransform)shape.canvas.rootCanvas.transform;
                        if (panel.rect.width < 1) continue;
                        shape.rectTransform.GetWorldCorners(corners);
                        foreach (var corner in corners) sTop = Math.Max(sTop, (panel.InverseTransformPoint(corner).y - panel.rect.yMin) * 1920 / panel.rect.width + Lifted);
                    }
            }
            catch (Exception e) { sFailed = true; sTop = -1000; LevelMe.Log.LogWarning("Can't see where the subtitles are: " + e.Message); }
            return sTop;
        }

        // For tests: has the station say something.
        public static void TestSay()
        {
            var line = Resources.FindObjectsOfTypeAll<TriggerableSpeechAsset>().FirstOrDefault(a => a.name == "control_furnace_deposit_positive");
            if (line != null) Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, line.Data.TriggeredSpeech, null, null));
        }
    }
}