// Alerts, crew calls and audio logs that everyone should hear. Whoever sets something off hears it as in the game, and the
// others are told which recording it was. What a player's own suit, a shop or their career says stays with them.
// Music isn't shared: every game plays its own.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using Carbon.Audio;
using Carbon.Audio.Unity;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    public sealed class Listening
    {
        public const string LogVoice = "voiceLog";
        const float Echo = 10;   // seconds in which the same line isn't said again
        static readonly string[] sOwnVoices = { "suitVoice", "machineVoice", "shippy", "concierge" };
        static readonly string[] sOwnEvents = { "ftue", "certification", "work_order", "salvage_tier", "hab_greeting", "hab_message" };
        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<string> Key = new Private<string>(typeof(LynxSpeechEventController.SpeechQueryKeyValuePair), "m_Key");
            public static readonly Private<string> Value = new Private<string>(typeof(LynxSpeechEventController.SpeechQueryKeyValuePair), "m_Value");
            public static readonly Private<LynxSpeechEventController, AudioTagCollection> Query = new Private<LynxSpeechEventController, AudioTagCollection>("mQuery");
        }
        static readonly MethodInfo sControl = AccessTools.Method(typeof(LynxSpeechEventController), "RequestControlSpeech");
        static LynxSpeechEventController sSpeaker;
        static Listening sNow;
        static bool sOurs;           // we are posting this one ourselves
        public static int HushesSent;   // for tests
        public static LynxSpeechEventController Speaker { get { return sSpeaker; } }

        // Skipped here with the key (SkipTalk.cs): the game stops its log player too, which must not reach the others.
        public static void KeepLogForOthers() { if (sNow != null && sNow.mLogFrom == -2) sNow.mLogFrom = -1; }

        readonly int mVisit;
        readonly Action<Msg, byte[]> mSend;
        readonly Journal mLog;
        readonly Dictionary<string, float> mSaid = new Dictionary<string, float>();
        readonly Dictionary<object, Sound> mWaiting = new Dictionary<object, Sound>();   // asked for, not started yet
        readonly Dictionary<string, float> mAskedAt = new Dictionary<string, float>();
        Sound mAsking;        // the line the game is asking for now
        uint mForced;         // the recording to use for it
        int mLogFrom = -1;    // whose audio log is playing. Me: -2
        readonly Dictionary<string, float> mMine = new Dictionary<string, float>();
        public int Me, Sent, Played;

        public Listening(int visit, Action<Msg, byte[]> send, Journal log) { mVisit = visit; mSend = send; mLog = log; sNow = this; }

        public void Stop() { if (sNow == this) sNow = null; }

        public static WwiseShortID Id(string name) { return new WwiseShortID(Hash(name)); }
        static uint Hash(string name) { var h = 2166136261u; foreach (var c in name.ToLowerInvariant()) h = unchecked(h * 16777619u) ^ (byte)c; return h; }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(LynxSpeechEventController), "Carbon.Core.Services.ISetUp.SetUp", after: "AfterSetUp");
            patches.Add(typeof(LynxSpeechEventController), "OnTriggeredSpeechEvent", before: "BeforeLine", after: "AfterLine");
            patches.Add(typeof(LynxSpeechEventController), "RequestControlSpeech", before: "BeforeControl", after: "AfterLine");
            patches.Add(typeof(LynxSpeechEventController), "OnTriggeredCancelSpeakerEvent", before: "BeforeHush");
            patches.Add(typeof(SpeechService), "RequestSpeech", before: "BeforeRequest", after: "AfterRequest",
                takes: new[] { typeof(AudioTagCollection), typeof(AudioTagCollection), typeof(SpeechObject), typeof(IAudioObject), typeof(IAudioEventCallback) });
            patches.Add(typeof(SpeechService), "CanPlayOrQueueSpeech", after: "AfterMay");
            patches.Add(typeof(SpeechService), "PlayQueuedSpeechRequest", before: "BeforeStart");
            // Without it, lines that others set off show without words or a portrait.
            patches.Add(typeof(SpeechService), "ResolveSpeechRequest", after: "AfterNamed", optional: true,
                takes: new[] { typeof(AudioTagCollection), typeof(WwiseShortID), typeof(SpeechObject), typeof(SpeechService.ResolvedSpeechRequest).MakeByRefType() });
        }

        static void AfterSetUp(LynxSpeechEventController __instance) { sSpeaker = __instance; }

        static void Safely(Action action) { try { action(); } catch (Exception e) { if (sNow != null) sNow.mLog.LogWarning("Sound: " + e); } }

        // ---- Voices

        static Sound Read(TriggerableSpeechEvent ev)
        {
            var list = ev.TriggeredSpeech;
            return new Sound { Visit = sNow.mVisit, Kind = Sounds.Say, Keys = list.Select(p => Its.Key.Of(p) ?? "").ToArray(), Values = list.Select(p => Its.Value.Of(p) ?? "").ToArray() };
        }

        static string Get(Sound s, string key) { var i = Array.IndexOf(s.Keys, key); return i < 0 ? "" : s.Values[i]; }
        static bool Shared(Sound s) { return s.Keys.Length > 0 && s.Keys.Length <= 8 && !s.Keys.Concat(s.Values).Any(t => t.Length > 120) && Array.IndexOf(sOwnVoices, Get(s, "character")) < 0 && Array.IndexOf(sOwnEvents, Get(s, "event")) < 0; }

        bool JustSaid(string line) { float at; return mSaid.TryGetValue(line, out at) && Time.realtimeSinceStartup - at < Echo; }

        static bool BeforeLine(LynxSpeechEventController __instance, TriggerableSpeechEvent __0)
        {
            sSpeaker = __instance;
            if (sNow == null || sOurs) return true;
            var go = true;
            Safely(() =>
            {
                var s = Read(__0);
                if (!Shared(s)) return;
                if (Get(s, "character") != LogVoice && Sharing.Quiet) { go = false; Sharing.Hush(); return; }   // it happened before we joined
                if (Get(s, "character") != LogVoice && sNow.JustSaid(s.Line)) { go = false; return; }   // another player set the same thing off, and we heard it from them
                sNow.mAsking = s;
            });
            return go;
        }

        // Control's words about the furnace, the processor and explosions take a shorter way.
        static readonly Dictionary<uint, string> sWords = new[] { "event", "character", "outcome", "processor_outcome", "object_category", "furnace_deposit", "general_explosion", "salvage_destroyed", "barge_deposit", "processor_deposit", "destroy_salvaged", "control", "positive", "negative", "proc_positive", "proc_negative" }.ToDictionary(Hash);

        static bool BeforeControl(LynxSpeechEventController __instance, AudioTagCollection __0)
        {
            sSpeaker = __instance;
            if (sNow == null || sOurs) return true;
            var go = true;
            Safely(() =>
            {
                var keys = new List<string> { "character" }; var values = new List<string> { "control" };
                foreach (AudioTag tag in __0)
                {
                    string k, v;
                    if (!sWords.TryGetValue(tag.Key.ObjectID, out k) || !sWords.TryGetValue(tag.Value.ObjectID, out v) || k == "character") continue;
                    keys.Add(k); values.Add(v);
                }
                var s = new Sound { Visit = sNow.mVisit, Kind = Sounds.Say, Keys = keys.ToArray(), Values = values.ToArray() };
                if (keys.Count < 2) return;
                if (Sharing.Quiet) { go = false; Sharing.Hush(); return; }
                if (sNow.JustSaid(s.Line)) { go = false; return; }
                sNow.mAsking = s;
            });
            return go;
        }

        static void AfterLine() { if (sNow != null) sNow.mAsking = null; }

        // Use the recording the other player heard, with everything else as usual, such as the subtitles.
        static bool BeforeRequest(SpeechService __instance, AudioTagCollection __0, AudioTagCollection __1, SpeechObject __2, IAudioObject __3, IAudioEventCallback __4, ref SpeechService.SpeechRequestResult __result)
        {
            if (sNow == null || sNow.mForced == 0) return true;
            sReal = null;
            if (!TestNameless) Safely(() => sReal = RealLine(__instance, __1, sNow.mForced));
            __result = __instance.RequestSpeech(__0, new WwiseShortID(sNow.mForced), __2, __3, __4);
            sReal = null;
            return false;
        }

        public static bool TestNameless;   // for tests: as it was before B-016
        static SpeechLine? sReal;          // the line that goes with the recording being asked for

        // Asked for a recording by its number, the game doesn't look up whose it is or what is said: the subtitle read
        // "No Text Available For This FileID", without a portrait. The same words as the other player's lead to the set it is from.
        static SpeechLine? RealLine(SpeechService service, AudioTagCollection tags, uint recording)
        {
            SpeechLineSet set;
            if (service.LineSetDB.CreateFilteredQueryThenFindEntries(tags, out set) && set != null)
                for (var i = 0; i < set.Lines.Count; i++) if (set.Lines[i].FileID.ObjectID == recording) return set.Lines[i];
            sNow.mLog.LogInfo("Sound: no words found for recording " + recording);
            return null;
        }

        static void AfterNamed(WwiseShortID __1, ref SpeechService.ResolvedSpeechRequest __3)
        {
            if (sReal.HasValue && sReal.Value.FileID.ObjectID == __1.ObjectID) __3 = new SpeechService.ResolvedSpeechRequest(sReal.Value, __3.Properties, __3.Tags);
        }

        public SpeechService.SpeechRequestResult Last;
        static void AfterRequest(IAudioEventCallback __4, SpeechService.SpeechRequestResult __result)
        {
            if (sNow != null) sNow.Last = __result;
            if (sNow == null || sNow.mAsking == null || __result != SpeechService.SpeechRequestResult.Success) return;
            if (sNow.mWaiting.Count > 50) sNow.mWaiting.Clear();
            if (__4 != null) { sNow.mWaiting[__4] = sNow.mAsking; sNow.mAskedAt[sNow.mAsking.Line] = Time.realtimeSinceStartup; }
        }

        // It was said for the other player, so chance and waiting times were already decided there.
        static void AfterMay(ref SpeechService.SpeechRequestResult __2, ref bool __result)
        {
            if (sNow == null || sNow.mForced == 0 || __result) return;
            if (__2 != SpeechService.SpeechRequestResult.DeniedChance && __2 != SpeechService.SpeechRequestResult.DeniedInCooldown) return;
            __2 = SpeechService.SpeechRequestResult.Success;
            __result = true;
        }

        // The game's own way for Control, which shows no portrait. The usual way looks for one that doesn't exist.
        static bool Control(Sound s)
        {
            if (sSpeaker == null || Get(s, "character") != "control") return false;
            var query = Its.Query.Of(sSpeaker);
            query.Clear();
            for (var i = 0; i < s.Keys.Length; i++) if (s.Keys[i] != "character") query.Add(new AudioTag(Id(s.Keys[i]), Id(s.Values[i])));
            sControl.Invoke(sSpeaker, new object[] { query, null });
            query.Clear();
            return true;
        }

        static void BeforeStart(QueuedSpeechRequest __0)
        {
            if (sNow == null) return;
            Safely(() =>
            {
                Sound s;
                if (__0.Callback == null || !sNow.mWaiting.TryGetValue(__0.Callback, out s)) return;
                sNow.mWaiting.Remove(__0.Callback);
                s.Id = __0.ResolvedRequest.Line.FileID.ObjectID;
                sNow.mSaid[s.Line] = sNow.mMine[s.Line] = Time.realtimeSinceStartup;
                if (Get(s, "character") == LogVoice) sNow.mLogFrom = -2;
                sNow.Sent++;
                sNow.mLog.LogInfo("Sound: telling the others: " + s.Line + ", recording " + s.Id);
                sNow.mSend(Msg.Sound, s.ToBytes());
            });
        }

        static void BeforeHush(TriggerableCancelSpeakerEvent __0)
        {
            if (sNow == null || sOurs) return;
            Safely(() =>
            {
                if (sNow.mLogFrom != -2 || __0.CharacterID.ObjectID != Id(LogVoice).ObjectID) return;
                sNow.mLogFrom = -1;
                HushesSent++;
                sNow.mSend(Msg.Sound, new Sound { Visit = sNow.mVisit, Kind = Sounds.Hush, Keys = new[] { "character" }, Values = new[] { LogVoice } }.ToBytes());
            });
        }

        void Ours(Action action) { sOurs = true; try { action(); } finally { sOurs = false; mForced = 0; } }

        public void Receive(int from, Sound s)
        {
            if (s.Visit != mVisit) return;
            if (s.Kind == Sounds.Hush)
            {
                if (mLogFrom != from) return;
                mLogFrom = -1;
                Ours(() => Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Id(LogVoice), true)));
                return;
            }
            if (!Shared(s)) return;
            var log = Get(s, "character") == LogVoice;
            var both = mMine.ContainsKey(s.Line) && Time.realtimeSinceStartup - mMine[s.Line] < 1 && from < Me;   // we both set it off: the host's words count
            if (!log && !both && JustSaid(s.Line)) return;
            // We set the same thing off and it is about to be said here. Saying the other one too would be twice.
            float asked;
            if (!log && mAskedAt.TryGetValue(s.Line, out asked) && Time.realtimeSinceStartup - asked < 1 && !JustSaid(s.Line)) { mSaid[s.Line] = Time.realtimeSinceStartup; mLog.LogInfo("Sound: player " + from + " set off the same line, it is said once: " + s.Line); return; }
            mSaid[s.Line] = Time.realtimeSinceStartup;
            Played++;
            mLog.LogInfo("Sound: player " + from + " set off " + s.Line + ", recording " + s.Id);
            Ours(() =>
            {
                if (log) { mLogFrom = from; Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Id(LogVoice), true)); }
                else if (both) Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Id(Get(s, "character")), false));
                mForced = s.Id;
                if (!Control(s)) Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, s.Keys.Select((k, i) => new LynxSpeechEventController.SpeechQueryKeyValuePair(k, s.Values[i])).ToList(), null, null));
            });
        }
    }

    sealed class AlertsFeature : Feature
    {
        readonly Coop mCoop;
        public AlertsFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Alerts;
        public override When Runs => When.Together;
        public override string WithoutPatches => "Alerts and dialog won't be shared";
        public override void Patch(PatchSet patches) { Listening.Patch(patches.Of(typeof(Listening))); }
        public override void Receive(Inbox on) { on.Receive(Messages.Sound, (frame, sound) => mCoop.Sounds.Receive(frame.From, sound)); }
        public override void Begin(int visit) { mCoop.Sounds = new Listening(visit, mCoop.Send, mCoop.Log); }
        public override void Update() { mCoop.Sounds.Me = mCoop.Me; }
        public override void End() { if (mCoop.Sounds != null) mCoop.Sounds.Stop(); mCoop.Sounds = null; }
    }
}
