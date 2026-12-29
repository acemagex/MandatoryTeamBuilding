// Test only (-Role host -Career -Training). The training ends a session and refuses a new one; Free Play goes on in the same career.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class TrainingTest
    {
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            // Hosting on the main menu with the other player there, then a career still in its training. run-local.ps1 judges what the other player is told.
            for (var until = Time.realtimeSinceStartup + 30; (coop.Session == null || coop.Session.State != Link.Connected) && Time.realtimeSinceStartup < until; ) yield return null;
            say("Hosting on the main menu: " + (coop.Session == null ? "no session" : coop.Session.State.ToString()) + Verdict(coop.Session != null && coop.Session.IsHost && coop.Session.State == Link.Connected && !Training.Here));
            yield return CareerTest.LoadTraining();
            yield return Steps.Seconds(3);
            say("Loaded the training: hosting " + (coop.Session != null) + ", in the menu \"" + coop.Note + "\", on screen " + coop.Telling(Training.Ended) + Verdict(Training.Here && coop.Session == null && coop.Note == Training.Ended && coop.Telling(Training.Ended)));
            yield return Shot(folder, 1);

            coop.Connect(true, "127.0.0.1");
            say("Pressed Host in the training: hosting " + (coop.Session != null) + ", in the menu \"" + coop.Note + "\", on screen " + coop.Telling(Training.Refused) + Verdict(coop.Session == null && coop.Note == Training.Refused && coop.Telling(Training.Refused)));
            coop.Note = "";
            coop.HostSteam();
            say("Pressed Host for Steam friends: \"" + coop.Note + "\"" + Verdict(coop.Session == null && coop.Note == Training.Refused));
            yield return Shot(folder, 2);

            // Pressed while the training was still loading, when it isn't refused: it has to end by itself.
            Training.TestGap = true;
            try { coop.Connect(true, "127.0.0.1"); } finally { Training.TestGap = false; }
            var began = coop.Session != null;
            yield return Steps.Seconds(1);
            say("Pressed Host while the training loaded: began " + began + ", a second later hosting " + (coop.Session != null) + ", in the menu \"" + coop.Note + "\"" + Verdict(began && coop.Session == null && coop.Note == Training.Ended));

            // Later training ships are shared: only the career decides. The ship's name and the game's mark on it are for the notes.
            var ship = ModuleService.Instance.CurrentShipPreview; var profile = PlayerProfileService.Instance.Profile;
            profile.TutorialCompleted = true;
            var later = Training.Here;
            profile.TutorialCompleted = false;
            say("The training's ship: " + (ship == null ? "none" : "\"" + ship.ShipName + "\", asset " + ship.ConstructionAssetName + ", marked " + ship.bIsTutorialShip) + ". In a career past the training it counts as the training: " + later + Verdict(!later && Training.Here));

            // Free Play, with the same career still in its training.
            SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false);
            yield return Steps.Seconds(2);
            var end = Time.realtimeSinceStartup + 120;
            while (!Game.AtMainMenu && Time.realtimeSinceStartup < end) yield return null;
            yield return Steps.Seconds(3);
            coop.Connect(true, "127.0.0.1");
            say("Hosting again on the main menu: " + (coop.Session != null) + Verdict(coop.Session != null && coop.Note != Training.Refused));
            var levels = new List<LevelAsset.LevelData>();
            yield return Game.FindLevels(levels);
            SceneLoader.Instance.TearDownAndLoadLevelAsync(levels[0], new ShipPreview.OptionalCreateParams(), false);
            yield return Steps.Seconds(2);
            end = Time.realtimeSinceStartup + 180;
            while ((!coop.ShipReady || Game.Loading) && Time.realtimeSinceStartup < end) yield return null;
            say("Free Play with this career: hosting " + (coop.Session != null) + ", the ship ready " + coop.ShipReady + " and shared " + (coop.Level != null) + ", training " + Training.Here + Verdict(coop.Session != null && coop.ShipReady && coop.Level != null && !Training.Here));
        }

        // -Role join -HostLeaves 30 -HostEnds: the host ends the session with a reason. The guest reads it, and can then share a ship of their own.
        public static IEnumerator Ended(Coop coop, string folder, Action<string> say)
        {
            const string Why = "The test host ended the session";   // FakePeer's words
            for (var until = Time.realtimeSinceStartup + 120; coop.Session != null && Time.realtimeSinceStartup < until; ) yield return null;
            yield return null;
            say("The host ended the session: still connected " + (coop.Session != null) + ", in the menu \"" + coop.Note + "\"" + Verdict(coop.Session == null && coop.Note == Why && coop.Telling(Why + ". You can carry on in your own copy of the ship.")));
            coop.PanelOpen = true;
            yield return Steps.Seconds(1.5f);
            yield return Shot(folder, 1);
            coop.PanelOpen = false;

            SceneLoader.Instance.LoadScreenToggleEnabled = false;   // nobody is there to press a key after loading
            SceneLoader.Instance.TearDownAndLoadFrontEndAsync(false);
            yield return Steps.Seconds(2);
            for (var until = Time.realtimeSinceStartup + 120; !Game.AtMainMenu && Time.realtimeSinceStartup < until; ) yield return null;
            yield return Steps.Seconds(3);
            var levels = new List<LevelAsset.LevelData>();
            yield return Game.FindLevels(levels);
            SceneLoader.Instance.TearDownAndLoadLevelAsync(levels[0], new ShipPreview.OptionalCreateParams(), false);
            yield return Steps.Seconds(2);
            for (var until = Time.realtimeSinceStartup + 180; (!coop.ShipReady || Game.Loading) && Time.realtimeSinceStartup < until; ) yield return null;
            var note = coop.Note;
            coop.Connect(true, "127.0.0.1");
            var ready = coop.ShipReady && !Game.Loading;
            say("A ship of their own: ready " + ready + ", old text gone " + (note == "") + ", hosting it " + (coop.Session != null && coop.Session.IsHost) + ", shared " + (coop.Level != null) + Verdict(ready && note == "" && coop.Session != null && coop.Session.IsHost && coop.Level != null));
        }

        static IEnumerator Shot(string folder, int n) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-" + n + ".png")); yield return null; yield return null; }
    }
}
