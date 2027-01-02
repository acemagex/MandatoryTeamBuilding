// Test only. Plays our own sounds in the game, alone in a ship, and measures what comes out of its sound engine. What that engine
// does with our bank is proved without the game (test\BankTest.cs). This is about the mod: that the bank gets into the game, that
// the right sound is chosen for the air and the gore level, and that the game's mix treats ours like its own.
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class OurSoundTest
    {
        static string sInto;
        static double[] sHeard;
        static Action<string> sSay;

        public static IEnumerator Run(string folder, Action<string> say)
        {
            sSay = say;
            sInto = Path.Combine(folder, "sounds");
            Directory.CreateDirectory(sInto);
            var watch = Stopwatch.StartNew();
            while (!OurSounds.Ready && watch.Elapsed.TotalSeconds < 30) yield return null;
            Check("our bank is in the game's sound engine", OurSounds.Ready, watch.Elapsed.TotalSeconds.ToString("F1") + " s after the ship was there");
            if (!OurSounds.Ready) yield break;
            say("OUR SOUNDS recording: " + AkSoundEngine.AddBasePath(sInto) + ", air at the start: " + Air());
            var level = Ends.Level;
            Alone();

            Ends.Level = Gore.Off;
            var before = OurSounds.Played;
            OurSounds.Own(Heard.Break, Heard.Spurt); OurSounds.At(Ahead(2), true, Heard.Cut, Heard.Spurt); OurSounds.KeepOwn(Heard.Boiling);
            Check("nothing of it at Off", OurSounds.Played == before, OurSounds.Last);
            OurSounds.Own(Heard.Tear);
            Check("but a torn suit", OurSounds.Played == before + 1 && OurSounds.Last.StartsWith("shipcoop_tear"), OurSounds.Last);
            yield return Steps.Seconds(2);
            Ends.Level = Gore.Reduced;
            OurSounds.Own(Heard.Break);
            Check("a dry crack at Reduced", OurSounds.Last.StartsWith("shipcoop_dry_crack"), OurSounds.Last);
            yield return Steps.Seconds(2);
            Ends.Level = Gore.Full;

            yield return SetAir(true);
            yield return Record("nothing", () => { });
            var nothing = Most;
            yield return Record("own", () => OurSounds.Own(Heard.Break));
            var own = Most; var bone = OurSounds.Last;
            Check("a bone of one's own is heard", own > nothing + 6 && OurSounds.Last.EndsWith("_own"), Db(own) + ", and " + Db(nothing) + " without it");
            // The game makes effects 6 dB softer at half the volume (the curve in Init.bnk, and BankTest hears it too). But it also turns one's own
            // sounds down by 4 dB while somebody speaks, and may do so when speech is muted. So full volume is heard before the half and after it,
            // and a half only counts between two that are equally loud.
            double full = 0, half = 0, after = 0; var heard = "";
            for (var tries = 0; tries < 6 && (tries == 0 || Math.Abs(full - after) >= 1); tries++)
            {
                yield return Record("own-full", () => Again(bone)); full = Most;
                Set("settings_vol_sfx", 0.5f); yield return Record("own-half", () => Again(bone)); half = Most;
                Set("settings_vol_sfx", 1); yield return Record("own-after", () => Again(bone)); after = Most;
                heard += (heard == "" ? "" : "; ") + Db(full) + ", half " + Db(half) + ", full again " + Db(after);
            }
            Check("softer at half the volume for effects", Math.Abs(full - after) < 1 && Math.Abs(full - half - 6) < 1.5, heard);
            Set("settings_vol_sfx", 0);
            yield return Record("own-off", () => OurSounds.Own(Heard.Break));
            Check("silent without effects", Most < own - 20, Db(Most));
            Set("settings_vol_sfx", 1);
            yield return Record("ahead-2", () => OurSounds.At(Ahead(2), true, Heard.Break));
            var near = Most;
            Check("somebody else's bone is heard", near > nothing + 6 && !OurSounds.Last.Contains("dull"), Db(near) + ", " + OurSounds.Last);
            yield return Record("left-5", () => OurSounds.At(From(new Vector3(-5, 0, 0)), true, Heard.Break));
            Check("from the left", sHeard[0] > sHeard[1] + 3, Db(sHeard[0]) + " and " + Db(sHeard[1]));
            before = OurSounds.Played;
            OurSounds.At(Ahead(SoundList.BodyReach + 1), true, Heard.Break);
            Check("nothing from too far away", OurSounds.Played == before, OurSounds.Last);

            yield return SetAir(false);
            yield return Record("ahead-2-no-air", () => OurSounds.At(Ahead(2), true, Heard.Break));
            Check("without air it is dull and softer", OurSounds.Last.Contains("dull") && Most < near - 4 && Most > near - 18, Db(Most) + ", " + OurSounds.Last);
            before = OurSounds.Played;
            for (var until = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < until;) { OurSounds.KeepOwn(Heard.Boiling); yield return null; }
            Check("one that goes on starts once", OurSounds.Played == before + 1, OurSounds.Played - before + " started, " + OurSounds.Last);
            yield return Steps.Seconds(1);
            yield return Record("after", () => { });
            Check("and ends by itself", Most < near - 10, Db(Most));
            yield return SetAir(true);

            // Ten injuries in one second
            before = OurSounds.Played;
            var worst = 0f;
            for (var i = 0; i < 40; i++) { OurSounds.At(Ahead(2 + i % 5), true, Heard.Break, Heard.Cut, Heard.Spurt, Heard.Drop); yield return null; if (i > 0) worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            say("OUR SOUNDS 160 in 40 frames: " + (OurSounds.Played - before) + " started, longest frame " + (worst * 1000).ToString("F0") + " ms");
            Check("still on after all of that", OurSounds.Ready);
            Ends.Level = level;
        }

        // Only effects are left. Until the game closes: these aren't the player's settings.
        static void Alone()
        {
            foreach (var other in new[] { "music", "speech", "breathing", "suitAmb", "cinematics" }) Set("settings_vol_" + other, 0);
            Set("settings_vol_master", 1); Set("settings_vol_sfx", 1);
        }

        // For the test of the blood: the hiss of a suit that leaks, one's own and somebody else's.
        public static IEnumerator Hisses(Coop coop, string folder, Action<string> say)
        {
            sSay = say; sInto = Path.Combine(folder, "sounds"); Directory.CreateDirectory(sInto); AkSoundEngine.AddBasePath(sInto); Alone();
            yield return Record("hiss-none", () => { });
            var nothing = Most; var before = OurSounds.Hissed;
            yield return Record("hiss-own", () => coop.StartCoroutine(Keep(900001, true)));
            var own = Most;
            yield return Record("hiss-ahead-2", () => coop.StartCoroutine(Keep(900002, false)));
            Check("a suit that leaks is heard", OurSounds.Hissed == before + 2 && own > nothing + 3 && Most > nothing + 1, "one's own " + Db(own) + ", 2 m ahead " + Db(Most) + ", without " + Db(nothing));
            yield return Record("hiss-own-thin", () => coop.StartCoroutine(Keep(900003, true, 0.2f)));
            Check("thin air is softer", Most < own - 6, Db(Most));
        }
        static IEnumerator Keep(uint who, bool own, float strong = 1) { for (var until = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < until;) { OurSounds.KeepHiss(who, Ahead(own ? 0.5f : 2), own, strong); yield return null; } }

        static double Most => Math.Max(sHeard[0], sHeard[1]);
        static string Db(double x) => x.ToString("F1") + " dB";
        static void Check(string what, bool good, string seen = "") { sSay("OUR SOUNDS " + what + ": " + (good ? "PASS" : "FAIL") + (seen == "" ? "" : ", " + seen)); }
        static void Set(string name, float value) { AkSoundEngine.SetRTPCValue(SoundBank.Hash(name), value); }
        static Vector3 From(Vector3 away) { var eyes = LynxCameraController.MainCameraTransform; return eyes.position + eyes.rotation * away; }
        static Vector3 Ahead(float metres) => From(new Vector3(0, 0, metres));

        static string Air()
        {
            AkSoundEngine.GetState(SoundBank.Hash("In_Pressurised_Area"), out var now);
            return now == SoundBank.Hash("true") ? "yes" : now == SoundBank.Hash("false") ? "no" : "not said, " + now;
        }

        // As the game does when the player goes through an airlock. It takes 2 seconds.
        static IEnumerator SetAir(bool there)
        {
            AkSoundEngine.SetState(SoundBank.Hash("In_Pressurised_Area"), SoundBank.Hash(there ? "true" : "false"));
            yield return Steps.Seconds(2.5f);
        }

        // The same recording once more, on this player's own body. The mod never picks one twice in a row, and they aren't equally loud.
        static void Again(string name) { AkSoundEngine.PostEvent(SoundBank.Hash(name), (GameObject)AccessTools.Method(typeof(OurSounds), "Body").Invoke(null, null)); }

        static IEnumerator Record(string name, Action play)
        {
            var file = Path.Combine(sInto, "ours-" + name + ".wav");
            if (File.Exists(file)) File.Delete(file);
            yield return null;
            AkSoundEngine.StartOutputCapture("ours-" + name + ".wav");
            yield return Steps.Seconds(0.1f);
            play();
            yield return Steps.Seconds(1.6f);
            AkSoundEngine.StopOutputCapture();
            sHeard = null;
            for (var tries = 0; sHeard == null && tries < 100; tries++)   // it is written on another thread
            {
                yield return null;
                try { sHeard = Loudness.Of(File.ReadAllBytes(file)); } catch (IOException) { }
            }
            if (sHeard == null) throw new IOException("no recording: " + file);
        }
    }
}
