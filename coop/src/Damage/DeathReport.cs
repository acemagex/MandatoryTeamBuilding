// The game's own report for the one who died, "Spare Replacement Notice". It stays as it is, with the game's reason and tip. Where another
// player is named it also says who and that they pay, and where the game has no words for the cause it gets ours (Core\DeathTexts.cs).
using System;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class DeathReport
    {
        static class Its
        {
            public static readonly Private<GameOverMessageController, LocalizedTextMeshProUGUI> Reason = new Private<GameOverMessageController, LocalizedTextMeshProUGUI>("m_LocDeathMessageTextField");
            public static readonly Private<GameOverMessageController, LocalizedTextMeshProUGUI> Tip = new Private<GameOverMessageController, LocalizedTextMeshProUGUI>("m_AvoidDeathTipTextField");
        }

        const float Together = 5;   // seconds between the game filling its page and the mod knowing why, whichever comes first
        static GameOverMessageController sPage; static float sPageAt = float.MinValue;
        static Killed sDeath; static string sBy; static float sDeathAt = float.MinValue;

        public static bool Able;                  // else the player reads it in a notice
        public static string Written = "";        // for tests: what was added last
        static LocalizedTextMeshProUGUI sOn;

        // For tests: whether the player can read it by now. The game's page comes up in steps, and this is one of the last.
        public static bool Readable
        {
            get
            {
                var text = sOn == null ? null : sOn.TMProText; if (text == null || !text.isActiveAndEnabled || Written == "" || !text.text.Contains(Written)) return false;
                return text.color.a * text.canvasRenderer.GetInheritedAlpha() > 0.9f && text.maxVisibleCharacters >= text.text.Length;
            }
        }

        public static void Patch(PatchSet patches)
        {
            if (!patches.Has(typeof(Its))) return;
            patches.Add(typeof(GameOverMessageController), "OnPlayerDeath", after: "AfterFilled", optional: true);
            Able = true;
        }

        static void AfterFilled(GameOverMessageController __instance) { sPage = __instance; sPageAt = Time.realtimeSinceStartup; Write(); }

        // by: the name of who did it, or null.
        public static void Take(Killed death, string by) { sDeath = death; sBy = by; sDeathAt = Time.realtimeSinceStartup; Write(); }

        static void Write()
        {
            if (sDeath == null || sPage == null || Mathf.Abs(sPageAt - sDeathAt) > Together) return;
            var death = sDeath; var page = sPage; sDeath = null; sPage = null;
            try
            {
                var reason = Its.Reason.Of(page); var tip = Its.Tip.Of(page); var named = sBy == null ? "" : DeathTexts.Named(sBy);
                Written = ""; sOn = reason;
                if (DeathTexts.Reason(death, Coop.Instance.Session != null && !Coop.Instance.Session.IsHost, out var why, out var hint))
                {
                    reason.ClearLocalizedID(Written = why.ToUpperInvariant() + named);
                    tip.ClearLocalizedID(hint.ToUpperInvariant());
                }
                else if (named != "") reason.PostfixWith(Written = named);
            }
            catch (Exception e) { Coop.Instance.Log.LogWarning("Harm: couldn't write into the report of a death, so it stays the game's: " + e.GetBaseException()); }
        }
    }
}
