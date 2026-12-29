// Test only. What somebody who is dying sees and utters, alone in a ship (run Senses 153): six pictures of the screen, three moments without air and three of bleeding, and one after each rescue. Then
// the cries: a sample of each in the player's own voice, to oneself and as the others hear it over the radio, and fifteen seconds from a lost limb to death. Its recordings are in dying\.
// When what is uttered, and how the look grows, is proved without the game (test\CryTests.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class DyingScreenTest
    {
        static Action<string> sSay; static string sInto; static double sLoud;

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sSay = say; sInto = Path.Combine(folder, "dying"); Directory.CreateDirectory(sInto); var level = Ends.Level; Ends.Level = Gore.Off;   // nothing of it hangs on the gore level
            try
            {
                for (var end = Time.realtimeSinceStartup + 30; !(DyingScreen.Ready && Cries.Ready) && Time.realtimeSinceStartup < end;) yield return null;
                Check("the pictures of it are painted", DyingScreen.Ready); Check("the game's cries were found, and its sound engine has our bank of them", Cries.Ready);
                if (DyingScreen.Ready) yield return Pictures(folder);
                if (Cries.Ready) { yield return Steps.Seconds(6); yield return Sounds(); }   // by then nobody groans any more because of the pictures
            }
            finally { OwnDying.Test = null; Ends.Level = level; }
        }

        static IEnumerator Pictures(string folder)
        {
            yield return Shot(folder, "none"); Check("nothing shows to somebody who is well", !DyingScreen.Shown);
            foreach (var of in new[] { DyingOf.Air, DyingOf.Blood })
            {
                // A career's health goes in 40 s without air, and Free Play gives 15 s after a limb
                var whole = of == DyingOf.Air ? 40f : 15; var worst = 0f;
                foreach (var one in new[] { ("early", 0.15f), ("late", 0.6f), ("last", 0.95f) })
                {
                    OwnDying.Test = () => new Dying { Of = of, Near = one.Item2, Left = whole * (1 - one.Item2), Breathless = of == DyingOf.Air ? 1 : 0 };
                    for (var end = Time.realtimeSinceStartup + 2; Time.realtimeSinceStartup < end;) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                    Check(of + ", " + one.Item1 + ": it shows", DyingScreen.Shown, "air " + DyingScreen.Look.Air.ToString("F2") + ", blood " + DyingScreen.Look.Blood.ToString("F2") + ", " + DyingScreen.Look.Word + " " + DyingLook.Clock(DyingLook.Whole(DyingScreen.Look.Left)));
                    yield return Shot(folder, of.ToString().ToLowerInvariant() + "-" + one.Item1);
                }
                OwnDying.Test = () => Dying.Well; yield return null; yield return null; Check(of + ": gone at once when they are saved", !DyingScreen.Shown);
                sSay("DYING " + of + ": the longest frame of it took " + (worst * 1000).ToString("F0") + " ms"); yield return Shot(folder, of.ToString().ToLowerInvariant() + "-saved");
            }
        }

        static IEnumerator Shot(string folder, string name) { for (var f = 0; f < 4; f++) yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(folder, "dying-" + name + ".png")); yield return null; yield return null; }

        static IEnumerator Sounds()
        {
            AkSoundEngine.AddBasePath(sInto); foreach (var other in new[] { "music", "suitAmb", "cinematics" }) AkSoundEngine.SetRTPCValue(SoundBank.Hash("settings_vol_" + other), 0);   // until the game closes: these aren't the player's settings
            foreach (var one in new[] { "master", "sfx", "speech" }) AkSoundEngine.SetRTPCValue(SoundBank.Hash("settings_vol_" + one), 1);
            yield return Record("nothing", () => 1.5); var nothing = sLoud; var service = PlayerProfileService.Instance; var voice = service == null || service.Profile == null ? 0 : Mathf.Clamp(service.Profile.VoiceIndex, 0, 3);
            sSay("DYING the player's voice is number " + (voice + 1) + ", and without a cry it is " + nothing.ToString("F1") + " dB");
            foreach (var own in new[] { true, false })
                foreach (var what in Utter.All)
                {
                    yield return Record(what.ToString().ToLowerInvariant() + (own ? "-own" : "-radio"), () => Cries.TestPlay(what, voice, own));
                    Check(what + (own ? " is heard in the helmet" : " is heard over the radio"), sLoud > nothing + 6, sLoud.ToString("F1") + " dB, " + Cries.Last);
                }

            // From a lost limb to death, as in Free Play
            var began = Time.realtimeSinceStartup; int cried = Cries.Cried, gave = Cries.Yielded; const float lasts = 15;
            OwnDying.Test = () => { var part = (Time.realtimeSinceStartup - began) / lasts; return new Dying { Of = DyingOf.Blood, Near = Mathf.Min(1, part), Left = Mathf.Max(0, lasts * (1 - part)), Dead = part >= 1 }; };
            yield return Record("bleeding-to-death", () =>
            {
                began = Time.realtimeSinceStartup; Check("a wound asks for our cry", OwnWounds.Wounded != null); if (OwnWounds.Wounded != null) OwnWounds.Wounded(true, HurtCause.LimbOff);
                Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id("vo_player_grunt_impact_major")));   // the game's own, as for the health that a wound costs
                return lasts + 1.5;
            });
            Check("a scream, and groans until the end", Cries.Cried - cried >= 3, (Cries.Cried - cried) + " cries, the last one " + Cries.Last); Check("the game's grunt didn't cut it off", Cries.Yielded == gave + 1, (Cries.Yielded - gave) + " held back");
            cried = Cries.Cried; yield return Record("dead", () => 3); Check("the dead are silent", Cries.Cried == cried && sLoud < nothing + 6, sLoud.ToString("F1") + " dB");
        }

        // play gives back how long it takes.
        static IEnumerator Record(string name, Func<double> play)
        {
            var file = Path.Combine(sInto, "dying-" + name + ".wav"); if (File.Exists(file)) File.Delete(file); yield return null;
            AkSoundEngine.StartOutputCapture("dying-" + name + ".wav"); yield return Steps.Seconds(0.1f); var lasts = play(); yield return Steps.Seconds((float)lasts + 0.3f); AkSoundEngine.StopOutputCapture(); byte[] heard = null;
            for (var tries = 0; heard == null && tries < 100; tries++) { yield return null; try { heard = File.ReadAllBytes(file); } catch (IOException) { } }   // it is written on another thread
            if (heard == null) throw new IOException("no recording: " + file); sLoud = Loudness.Of(heard).Max();
        }

        static void Check(string what, bool good, string seen = "") { sSay("DYING " + what + ": " + (good ? "PASS" : "FAIL") + (seen == "" ? "" : ", " + seen)); }
    }
}
