// The story's scenes in the evening, as the crew has to know of them. From the moment one is due until the next morning the game has START
// SHIFT switched off, and it opens no screen: neither the job board nor what we have on it. So whoever is in one can't get ready. The others
// see it on their card (IN A CALL, by the rules in ReadyUp.cs), and when the host's shift begins meanwhile, the scene is cut short here
// before this player goes along (Campaign.cs).
using System;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.Playables;

namespace ShipCoop
{
    static class HabScene
    {
        const float LookEvery = 0.2f;
        const string MusicOff = "mus_narr_underscore_stop";   // the game's own, at the end of some of these scenes

        static class Its   // filled in by Patch
        {
            public static readonly Private<Hab3DController, HabAfterShiftAsset> Scene = new Private<Hab3DController, HabAfterShiftAsset>("mCurrentAfterShiftData");   // from when it is due until it is over
            public static readonly Private<Hab3DController, bool> Begun = new Private<Hab3DController, bool>("mIsInAfterShiftHab");                                  // from when it begins until the next morning
            public static readonly Private<Hab3DController, EntityBlueprintComponent> Player = new Private<Hab3DController, EntityBlueprintComponent>("mAttachedPlayableDirectorEBC");
        }

        static bool sAble, sOn;
        static Hab3DController sHab;
        static float sNext;

        // Without these names nobody is IN A CALL, and everything else works.
        public static void Patch(PatchSet patches) { sAble = patches.Has(typeof(Its)); }

        // This player is held by one now.
        public static bool On
        {
            get
            {
                if (!sAble || !Campaign.InHab || !Campaign.InCareer || Game.Loading) { sOn = false; sNext = 0; return false; }
                if (Time.unscaledTime < sNext) return sOn;
                sNext = Time.unscaledTime + LookEvery;
                if (sHab == null) sHab = HabCrew.InScene<Hab3DController>();
                return sOn = sHab != null && (Its.Scene.Of(sHab) != null || Its.Begun.Of(sHab));
            }
        }

        // Cut short now, it isn't counted as seen, so the game shows it again. One kind counts by the end of its line, and that comes in any case
        // once it has begun: the loading stops everybody who speaks, and a stopped line ends too. The host's scenes don't come again either: their story goes on.
        public static bool Returns { get { return On && !Story.Away && Its.Scene.Of(sHab) != null && !(Its.Begun.Of(sHab) && Its.Scene.Of(sHab).SceneType == HabAfterShiftAsset.AfterShiftSceneType.UnityEvent); } }

        // Just before the shift starts from the Hab. False: there was none.
        public static bool Cut()
        {
            sNext = 0;
            if (!On) return false;
            var hab = sHab; var scene = Its.Scene.Of(hab); var begun = Its.Begun.Of(hab); var returns = Returns;
            Coop.Instance.Log.LogInfo("Ready-up: the shift starts in the middle of the evening scene " + (scene == null ? "(on the way to bed)" : scene.name + " (" + scene.SceneType + (begun ? ")" : ", not begun yet)")));
            if (hab.GoToSleepBlock)
            {
                // Between the end of a scene and the bed the game has the pause key blocked. Nothing but the bed would give it back before the main menu.
                hab.GoToSleepBlock = false;
                ActionBlockerService.Instance.UnBlockAction(LynxControls.ActionSetAndId.FromEnum(FrontEndActions.FrontEndActionSet.Pause), true);
            }
            if (scene != null && begun && scene.SceneType == HabAfterShiftAsset.AfterShiftSceneType.PlayableDirector)
            {
                // It isn't a part of the Hab, so it would go on in the bay.
                var holder = Its.Player.Of(hab); var player = holder == null ? null : holder.GetComponent<PlayableDirector>();
                if (player != null) player.Stop();
                Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id(MusicOff)));
            }
            if (returns) SkipTalk.Skip();
            return true;
        }

        // The shift is loading. Until the Hab is gone its scene would still run on, and if it came to its end in there, the game would save, block
        // the pause key and send to bed. Only now, as it is the scene that leads to the morning: if no shift came, this player would be stuck.
        public static void Gone() { if (sAble && sHab != null && Its.Scene.Of(sHab) != null) Its.Scene.Set(sHab, null); }
    }
}
