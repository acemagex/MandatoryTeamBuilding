// The story's scenes that play in the box of a message in the Hab, and the key that skips dialog (SkipTalk.cs). There are four: Calyssia's
// speech, Hal Rhodes arrives, the union is clamped down on, and what Lou says to the first data drive. While one plays, CONTINUE is grey and
// the keys that would close the box do nothing. The scene goes by its own clock, up to 280 seconds, and doesn't hear of a voice that is
// stopped. So whoever skipped the lines sat there before a grey button, and the next line began all the same.
//
// Here one press ends the scene, as in the evening (Evening.cs). What gives the button back is a counter that the scene adds near its end.
// So we add the counters that it still has ahead of it, and move it behind the last one. What comes after that still plays: it leads back to
// the message. The scene of the data drive adds none itself: the game does that when it stops.
using System.Linq;
using BBI.Unity.Game;
using Doozy.Engine.UI;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ShipCoop
{
    public static class BoxScene
    {
        static class Its   // filled in by Patch
        {
            public static readonly Private<HabCustomGreetingController, UIButton> Continue = new Private<HabCustomGreetingController, UIButton>("m_ContinueButton");
            public static readonly Private<TriggerablePATControlAsset, PlayerActionTrackerAsset> Counter = new Private<TriggerablePATControlAsset, PlayerActionTrackerAsset>("PATAsset");
        }

        static bool sAble;
        static HabCustomGreetingController sBox;
        static PlayableDirector sScene;    // the one that the key was pressed for, until it is ended
        static float sEnded = -EveningSkip.Hush;

        // Without these names a skipped line leaves the silence, and the rest of the feature works.
        public static void Patch(PatchSet patches) { sAble = patches.Has(typeof(Its)); }

        // The key was pressed, and who spoke is stopped. False when no such scene plays.
        public static bool Pressed()
        {
            if (!sAble || Game.Loading || GameSession.CurrentGameState != GameSession.GameState.Hab || !HabCustomGreetingController.HabGreetingShowing) return false;
            foreach (var box in Object.FindObjectsOfType<HabCustomGreetingController>())
                foreach (var scene in box.GetComponentsInChildren<PlayableDirector>())
                    if (scene.state == PlayState.Playing) { sBox = box; sScene = scene; return true; }
            return false;
        }

        // In every frame.
        public static void Update()
        {
            var waits = sScene != null;
            if ((waits || Time.unscaledTime - sEnded < EveningSkip.Hush) && SkipTalk.Speaks()) SkipTalk.Skip();   // it was about to begin when the key was pressed
            if (!waits) return;
            if (sBox == null || sScene.state != PlayState.Playing) { sScene = null; return; }
            var button = Its.Continue.Of(sBox);
            if (!BoxSkip.Ready(button != null && !button.Interactable, sScene.time)) return;
            var scene = sScene;
            sScene = null; sEnded = Time.unscaledTime;
            End(scene);
        }

        static void End(PlayableDirector scene)
        {
            var film = scene.playableAsset as TimelineAsset; var at = scene.time;
            var counters = film == null ? new TimelineClip[0]
                : film.GetOutputTracks().Where(t => !t.muted).SelectMany(t => t.GetClips()).Where(c => c.asset is TriggerablePATControlAsset).OrderBy(c => c.start).ToArray();
            var starts = counters.Select(c => c.start).ToArray();
            if (BoxSkip.Told(starts, at)) return;
            SkipTalk.Log.LogInfo("Scene " + (film == null ? scene.name : film.name) + " in the box of a message: ended by the key after " + at.ToString("F1") + " of " + scene.duration.ToString("F1") + " s");
            Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id(Evening.MusicOff)));
            if (counters.Length == 0) { scene.Stop(); return; }
            scene.time = counters[counters.Length - 1].end;   // first, so that none of them is added twice
            for (var i = BoxSkip.Next(starts, at); i < counters.Length; i++)
            {
                var counter = Its.Counter.Of((TriggerablePATControlAsset)counters[i].asset);
                if (counter != null) Main.EventSystem.Post(PlayerActionTrackerEvent.GetEvent(counter, MathUtility.OperationType.Add, 1));   // as the scene itself does it
            }
        }
    }
}
