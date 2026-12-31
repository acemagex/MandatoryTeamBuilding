// The story's scenes in the evening, and the key that skips dialog (SkipTalk.cs). Until such a scene is over, START SHIFT and every
// screen are off. Then the game goes to bed by itself. But it doesn't wait for the end of the voices: it counts up to the length of the
// scene (Hab3DController.Update). So whoever skipped a line of a minute and a half sat there for the rest of it, in silence, and when
// they left, the scene came back, as it had never been counted as seen (it happened to a guest).
//
// Here one press ends the whole scene, and the game goes to bed at once. All that comes then is the game's own: the career saved, the
// sleep with its sounds, the scene counted as seen, and the next morning. The game has three kinds of scene:
// - a single line: its count goes to the end.
// - a timeline, which holds nothing but lines and music: it stops, the music fades out, and the count goes to the end.
// - one that waits until it is told that its line is over. The stopped voice does that. When nothing does, we do.
//
// A scene that is only announced ("you have a message") is started by the key, as by the button at the terminal: else somebody who
// skipped that announcement would wait for something that never begins.
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.Playables;

namespace ShipCoop
{
    public static class Evening
    {
        public const string MusicOff = "mus_narr_underscore_stop";   // the game's own, at the end of some of these scenes. It fades out the music of all of them, also of those in the box of a message
        const string Terminal = "Comms Interact Button";      // what the game puts away once the scene has begun

        static class Its   // filled in by Patch
        {
            public static readonly Private<Hab3DController, bool> Begun = new Private<Hab3DController, bool>("mIsInAfterShiftHab");   // until the next morning
            public static readonly Private<Hab3DController, bool> Over = new Private<Hab3DController, bool>("mHasFinsishedAfterShiftSequence");
            public static readonly Private<Hab3DController, bool> Waits = new Private<Hab3DController, bool>("mPendingEndScenePAT");
            public static readonly Private<Hab3DController, HabAfterShiftAsset> Scene = new Private<Hab3DController, HabAfterShiftAsset>("mCurrentAfterShiftData");
            public static readonly Private<Hab3DController, float> Waited = new Private<Hab3DController, float>("mWaitTimeForFade");
            public static readonly Private<Hab3DController, EntityBlueprintComponent> Player = new Private<Hab3DController, EntityBlueprintComponent>("mAttachedPlayableDirectorEBC");
            public static readonly Private<Hab3DController, DoozyEventSender> Bed = new Private<Hab3DController, DoozyEventSender>("m_GoToFinishAfterShift");
        }

        static bool sAble;
        static Hab3DController sHab;
        static HabAfterShiftAsset sBegins, sEnds;   // since the last press: a scene that is about to begin, and one that was ended
        static float sPressed, sOverAt, sLookAgain;
        static bool sFilm;                          // the last scene goes on to a film, and not to bed
        public static int SentAgain;                // for tests

        // Without these names a skipped line leaves the silence, and the rest of the feature works.
        public static void Patch(PatchSet patches) { sAble = patches.Has(typeof(Its)); }

        // Not while something loads: the host can start the shift between the end of a scene and the next morning. A guest who is taken along then
        // still counts as in the evening, and the game's state can still be the Hab's, so the way to bed would be sent into the loading screen.
        static Hab3DController Hab
        {
            get
            {
                if (!sAble || Game.Loading || GameSession.CurrentGameState != GameSession.GameState.Hab) return null;
                if (sHab == null && Time.unscaledTime >= sLookAgain)
                {
                    sLookAgain = Time.unscaledTime + 1;
                    sHab = HabCrew.InScene<Hab3DController>();
                }
                return sHab == null ? null : sHab;
            }
        }

        // The scene that has begun and isn't over, or null. For tests.
        public static HabAfterShiftAsset Scene { get { var hab = Hab; return hab != null && Its.Begun.Of(hab) ? Its.Scene.Of(hab) : null; } }

        // The key was pressed, and who spoke is stopped.
        public static void Pressed()
        {
            var hab = Hab;
            if (hab == null) return;
            var scene = Its.Scene.Of(hab);
            var does = EveningSkip.Pressed(scene != null, Its.Begun.Of(hab), Its.Over.Of(hab));
            if (does == EveningKey.Nothing || sBegins != null) return;
            sPressed = Time.unscaledTime;
            if (does == EveningKey.Begin) sBegins = scene; else End(hab, scene);
        }

        // In every frame.
        public static void Update()
        {
            var hab = Hab;
            if (hab == null) { sBegins = sEnds = null; sOverAt = 0; return; }
            var scene = Its.Scene.Of(hab); var since = Time.unscaledTime - sPressed;
            if (scene != null) sFilm = scene.GoToIndustrialActionAnimatic;
            if (sBegins != null && since > 0 && (since >= EveningSkip.Patience || !SkipTalk.Speaks()))   // the game turns down a line of somebody who still speaks
            {
                if (scene == sBegins && !Its.Begun.Of(hab)) Begin(hab, scene);
                sBegins = null;
            }
            if (sEnds != null)
            {
                if (since < EveningSkip.Hush && since > 0 && SkipTalk.Speaks()) SkipTalk.Skip();   // it was about to begin when the key was pressed
                if (scene == sEnds && scene.SceneType == HabAfterShiftAsset.AfterShiftSceneType.UnityEvent && EveningSkip.Tell(Its.Waits.Of(hab), since)) Tell(hab, scene);
                if (since >= EveningSkip.Hush && scene != sEnds) sEnds = null;
            }
            Watch(hab, Its.Begun.Of(hab) && scene == null && !sFilm);
        }

        // As the button at the terminal does it.
        static void Begin(Hab3DController hab, HabAfterShiftAsset scene)
        {
            hab.TryStartAfterShiftSequence();
            foreach (var button in Resources.FindObjectsOfTypeAll<Transform>().Where(t => t.name == Terminal && t.gameObject.scene.IsValid()).ToArray()) button.gameObject.SetActive(false);
            SkipTalk.Log.LogInfo("Evening scene " + scene.name + ": started by the key");
        }

        static void End(Hab3DController hab, HabAfterShiftAsset scene)
        {
            if (hab.IsHabPaused) Main.EventSystem.Post(HabPauseEvent.GetEvent(false));   // its count stands still then, and the pause menu isn't there
            var length = 0.0;   // as the game reckons it
            if (scene.SceneType == HabAfterShiftAsset.AfterShiftSceneType.Speech) length = scene.SpeechToPlay == null ? 0 : scene.SpeechToPlay.SpeechLength;
            else if (scene.SceneType == HabAfterShiftAsset.AfterShiftSceneType.PlayableDirector)
            {
                length = scene.PlayableDirector == null ? 0 : scene.PlayableDirector.duration;
                var holder = Its.Player.Of(hab); var player = holder == null ? null : holder.GetComponent<PlayableDirector>();
                if (player != null) player.Stop();
                Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id(MusicOff)));
            }
            SkipTalk.Log.LogInfo("Evening scene " + scene.name + " (" + scene.SceneType + "): ended by the key after " + Its.Waited.Of(hab).ToString("F1") + " of " + length.ToString("F1") + " s");
            Its.Waited.Set(hab, EveningSkip.Past(length, scene.TimeAfterSpeechPlays));
            sEnds = scene;
        }

        // What the game sends at the end of the line.
        static void Tell(Hab3DController hab, HabAfterShiftAsset scene)
        {
            SkipTalk.Log.LogInfo("Evening scene " + scene.name + ": nothing told it that it is over, so we do");
            if (scene.EndScenePAT != null) Main.EventSystem.Post(PlayerActionTrackerEvent.GetEvent(scene.EndScenePAT, MathUtility.OperationType.Add, 1));
            if (Its.Waits.Of(hab)) Its.Waits.Set(hab, false);
        }

        // The way to bed is an event that only one place in the Hab's menus listens to. Sent while they are somewhere else, it is lost, and
        // START SHIFT stays off for good. The film after some scenes has its own way, and takes as long as it takes.
        static void Watch(Hab3DController hab, bool over)
        {
            if (!over) { sOverAt = 0; return; }
            if (sOverAt == 0) sOverAt = Time.unscaledTime;
            if (!EveningSkip.Again(over, Time.unscaledTime - sOverAt)) return;
            sOverAt = Time.unscaledTime; SentAgain++;
            SkipTalk.Log.LogWarning("The evening scene is over, but the Hab didn't go to bed: sent it there again");
            var bed = Its.Bed.Of(hab);
            if (bed != null) bed.SendEvent();
        }
    }
}
