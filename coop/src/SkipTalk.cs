// A key that skips dialog, which the game doesn't have. It stops what is being said on this PC only: nothing is sent, so the
// others hear it to the end. The suit's own warnings can't be skipped.
//
// The game's own way to stop everybody (TriggerableCancelSpeechEvent with cancelAllSpeech) isn't used: it also stops every scene
// that has speech in it, and throws lines that still wait away without telling whoever waits for their end. Here only the
// recording is stopped, which the game takes for the line's ordinary end, so lessons and scenes go on from there. The scenes in the
// evening and in the box of a message go by the clock instead: Evening.cs and BoxScene.cs move that on. SkipHint.cs shows the key while it does
// something.
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Carbon.Audio;
using Carbon.Audio.Unity;
using UnityEngine;

namespace ShipCoop
{
    public static class SkipTalk
    {
        const string SuitVoice = "suitVoice";
        public static KeyCode Key = KeyCode.N;
        public static Journal Log;
        public static bool TestPress;   // for tests: as if the key were pressed
        static bool sCanHide;

        static class Its   // how the game keeps its voices. Filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<LynxSpeechEventController, Dictionary<WwiseShortID, GameObject>> Voices = new Private<LynxSpeechEventController, Dictionary<WwiseShortID, GameObject>>("mSpeechObjectMap");
            public static readonly Private<LynxSpeechEventController, List<LynxSpeechSequenceController>> Sequences = new Private<LynxSpeechEventController, List<LynxSpeechSequenceController>>("mLynxSpeechSequenceControllers");
            public static readonly Private<LynxSpeechSequenceController, AudioTagCollection> Words = new Private<LynxSpeechSequenceController, AudioTagCollection>("mAudioTagsQuery");
            public static readonly Private<LynxSpeechEventController, Dictionary<WwiseShortID, WwiseShortID>> Renamed = new Private<LynxSpeechEventController, Dictionary<WwiseShortID, WwiseShortID>>("mCharacterIDRemapping");
            public static readonly Private<LynxSpeechEventController, SpeechService> Service = new Private<LynxSpeechEventController, SpeechService>("mSpeechService");
        }
        static class Box   // the comms box, whose words go too
        {
            public static readonly Private<SubtitleUIController, Queue<SubtitleEntry>> Shown = new Private<SubtitleUIController, Queue<SubtitleEntry>>("mSubtitleEntries");
            public static readonly Private<SubtitleUIController, Queue<SubtitleUIController.SubtitleSegment>> Waiting = new Private<SubtitleUIController, Queue<SubtitleUIController.SubtitleSegment>>("mSubtitleSegmentQueue");
        }

        // Nothing of the game is patched for this; it only looks whether the names are there.
        public static void Patch(PatchSet patches) { patches.Needs(typeof(Its)); sCanHide = patches.Has(typeof(Box)); Evening.Patch(patches.Of(typeof(Evening))); BoxScene.Patch(patches.Of(typeof(BoxScene))); }

        // Not while typing, and not in a menu.
        public static bool Allowed(Coop coop)
        {
            if (Talk.Typing || coop.MenuTyping || coop.PanelOpen || Game.Loading) return false;
            var state = GameSession.CurrentGameState;
            if (state != GameSession.GameState.Gameplay && state != GameSession.GameState.Hab && state != GameSession.GameState.NIS) return false;
            var events = UnityEngine.EventSystems.EventSystem.current;
            var chosen = events == null ? null : events.currentSelectedGameObject;
            if (chosen == null) return true;
            var field = chosen.GetComponent<TMPro.TMP_InputField>();
            var old = chosen.GetComponent<UnityEngine.UI.InputField>();
            return !(field != null && field.isFocused) && !(old != null && old.isFocused);
        }

        public static void Update(Coop coop)
        {
            var pressed = TestPress || (Key != KeyCode.None && Input.GetKeyDown(Key));
            TestPress = false;
            Evening.Update(); BoxScene.Update();
            if (pressed && Allowed(coop)) { Skip(); if (!BoxScene.Pressed()) Evening.Pressed(); }
        }

        struct Voice { public WwiseShortID Is; public GameObject From; public LynxSpeechViewComponent View; public uint? Recording; public string Who; }   // the last two: when the game can say

        // Who says something now that can be skipped: everybody but the suit.
        static IEnumerable<Voice> Voices()
        {
            var speaker = Listening.Speaker;
            if (speaker == null) yield break;
            var service = Its.Service.Of(speaker);
            var suit = Listening.Id(SuitVoice).ObjectID;
            WwiseShortID other;
            var suitToo = Its.Renamed.Of(speaker).TryGetValue(Listening.Id(SuitVoice), out other) ? other.ObjectID : suit;
            // A copy: the end of one line can set off another.
            foreach (var voice in Its.Voices.Of(speaker).ToArray())
            {
                if (voice.Key.ObjectID == suit || voice.Key.ObjectID == suitToo || voice.Value == null) continue;
                var view = voice.Value.GetComponent<LynxSpeechViewComponent>();
                if (view == null || view.SpeechObject == null) continue;
                var playing = view.SpeechObject.CurrentlyPlayingPlaybackID;
                if (!playing.IsValid) continue;
                SpeechLine line;
                var known = service.TryGetSpeechLineFromPlayingID(playing, out line);
                yield return new Voice { Is = voice.Key, From = voice.Value, View = view, Recording = known ? line.FileID.ObjectID : (uint?)null, Who = known ? line.Character : null };
            }
        }

        // Whether this one speaks now, or without a name, anybody. The suit never counts.
        public static bool Speaks(string who = null) => Voices().Any(v => who == null || v.Who == who);

        // How many lines it stopped.
        public static int Skip()
        {
            var speaker = Listening.Speaker;
            var stopped = 0;
            foreach (var voice in Voices())
            {
                var service = Its.Service.Of(speaker);
                // Something said in several recordings ends here as a whole. The game reports its end when this recording stops.
                // Another of the same speaker's may be waiting for this one to finish: that one is still said in full.
                if (voice.Recording != null)
                    foreach (var sequence in Its.Sequences.Of(speaker))
                        if (sequence.SourceObject == voice.From && Has(service, sequence, voice.Recording.Value)) sequence.Cancelled = true;
                if (voice.Is.ObjectID == Listening.Id(Listening.LogVoice).ObjectID) Listening.KeepLogForOthers();
                service.StopPlayingSpeech(voice.View.SpeechObject);
                if (voice.Who != null) Hide(voice.Who);
                stopped++;
            }
            if (stopped > 0) Log.LogInfo("Dialog skipped here: " + stopped);
            return stopped;
        }

        static bool Has(SpeechService service, LynxSpeechSequenceController sequence, uint recording)
        {
            SpeechLineSet set;
            if (!service.LineSetDB.CreateFilteredQueryThenFindEntries(Its.Words.Of(sequence), out set) || set == null) return false;
            for (var i = 0; i < set.Lines.Count; i++) if (set.Lines[i].FileID.ObjectID == recording) return true;
            return false;
        }

        // Only this speaker's words and portrait: chat and the suit's warnings use the same box.
        static void Hide(string who)
        {
            if (!sCanHide) return;
            foreach (var box in UnityEngine.Object.FindObjectsOfType<SubtitleUIController>())
            {
                var waiting = Box.Waiting.Of(box);
                if (waiting != null)
                {
                    var rest = waiting.Where(s => s.Character != who).ToArray();
                    waiting.Clear();
                    foreach (var s in rest) waiting.Enqueue(s);
                }
                var shown = Box.Shown.Of(box);
                if (shown != null) foreach (var entry in shown.ToArray()) if (entry != null && entry.isActiveAndEnabled && entry.IsVisible && entry.Character == who) entry.HideSubtitle();
            }
        }
    }

    sealed class SkipDialogFeature : Feature
    {
        readonly Coop mCoop;
        public SkipDialogFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.SkipDialog;
        public override When Runs => When.Always;
        public override string WithoutPatches => "Dialog can't be skipped";
        public override void Patch(PatchSet patches) { SkipTalk.Patch(patches.Of(typeof(SkipTalk))); }
        public override void Update() { SkipTalk.Update(mCoop); }
    }
}
