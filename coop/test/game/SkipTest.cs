// Test only (-Share M): the key that skips dialog. Which keys the game uses, whether a line that is cut off still reports its end,
// whether something said in several recordings ends as a whole, that the subtitle goes and the suit's warnings stay,
// and that the comms box shows the key for all but the suit (src/SkipHint.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using Carbon.Audio;
using Carbon.Audio.Unity;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class SkipTest
    {
        sealed class Spoken { public string Who; public bool Parts; public int Count; public float Length; public List<LynxSpeechEventController.SpeechQueryKeyValuePair> Words; public string Name; }

        static int sBegan, sEnded, sCancels;
        static float sEndedAt;

        static SpeechService Service { get { return (SpeechService)AccessTools.Field(typeof(LynxSpeechEventController), "mSpeechService").GetValue(Listening.Speaker); } }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            Keys(say);
            if (Listening.Speaker == null) { say("SKIP no speaker found: FAIL"); yield break; }
            var all = Find(say);
            var ordinary = all.Where(s => !s.Parts && s.Who != "suitVoice" && s.Who != Listening.LogVoice && s.Length > 4).OrderBy(s => s.Length).ToArray();
            var parts = all.Where(s => s.Parts && s.Count > 1 && s.Who != "suitVoice" && s.Who != Listening.LogVoice).OrderBy(s => s.Count).ToArray();
            var suit = all.Where(s => s.Who == "suitVoice" && !s.Parts && s.Length > 1.5f).OrderByDescending(s => s.Length).ToArray();
            var logs = all.Where(s => s.Who == Listening.LogVoice && s.Length > 6).OrderBy(s => s.Length).ToArray();
            Carbon.Core.Events.EventHandler<LynxSpeechCancelEvent> cancelled = e => sCancels++;
            Main.EventSystem.AddHandler(cancelled);
            yield return Quiet();
            yield return One("left alone", ordinary, false, false, folder, say);
            yield return One("one line", ordinary, true, true, folder, say);
            yield return One("several parts", parts, true, true, folder, say);
            yield return Behind(ordinary, parts, say);
            yield return One("suit", suit, true, false, folder, say);
            var sent = Listening.HushesSent;
            yield return One("audio log", logs, true, true, folder, say);
            // What the game's log players do once a log has ended.
            Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Listening.Id(Listening.LogVoice), true));
            yield return Steps.Seconds(0.5f);
            say("SKIP audio log: stops told to the others " + (Listening.HushesSent - sent) + ": " + (Listening.HushesSent == sent ? "PASS" : "FAIL"));
            if (coop.Session != null) yield return Stopped(logs, say);
            Main.EventSystem.RemoveHandler(cancelled);

            yield return Quiet();
            var nothing = SkipTalk.Skip();
            say("SKIP with nobody speaking: " + nothing + ": " + (nothing == 0 ? "PASS" : "FAIL"));
            var open = SkipTalk.Allowed(coop);
            coop.PanelOpen = true;
            var shut = SkipTalk.Allowed(coop);
            coop.PanelOpen = false;
            say("SKIP allowed in the ship " + open + ", with the menu open " + shut + ": " + (open && !shut ? "PASS" : "FAIL"));
        }

        // The other way round: a log stopped with the game's own button does stop for the others, so the count above can fail.
        static IEnumerator Stopped(Spoken[] logs, Action<string> say)
        {
            foreach (var log in logs.Skip(1).Take(6))
            {
                var began = 0;
                var sent = Listening.HushesSent;
                Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, log.Words, (a, b) => began++, (a, b) => { }));
                for (var until = Time.realtimeSinceStartup + 2; began == 0 && Time.realtimeSinceStartup < until; ) yield return null;
                if (began == 0) continue;
                yield return Steps.Seconds(1);
                Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Listening.Id(Listening.LogVoice), true));
                yield return Steps.Seconds(0.5f);
                var told = Listening.HushesSent - sent;
                say("SKIP audio log stopped with the game's own button: stops told to the others " + told + ": " + (told == 1 ? "PASS" : "FAIL"));
                yield break;
            }
            say("SKIP audio log stopped with the game's own button: none could be said: FAIL");
        }

        static IEnumerator Quiet() { for (var until = Time.realtimeSinceStartup + 40; Time.realtimeSinceStartup < until && Speaking() > 0; ) yield return null; yield return Steps.Seconds(1); }

        static int Speaking() { return Playing().Count(); }

        // Whoever else speaks now, but for the suit. The game's own CONTROL can begin at any moment, as when something is salvaged. Then there are two boxes with the key, one press ends both, and nothing here can be counted.
        static int Others(string who) { var known = Ids(who, "suitVoice"); return Playing(id => !known.Contains(id)).Count(); }

        // The game keeps each voice by the id of its speaker's name, or of the one that this speaker is given instead.
        static HashSet<uint> Ids(params string[] names)
        {
            var renamed = (Dictionary<WwiseShortID, WwiseShortID>)AccessTools.Field(typeof(LynxSpeechEventController), "mCharacterIDRemapping").GetValue(Listening.Speaker);
            var ids = new HashSet<uint>();
            foreach (var name in names) { var id = Listening.Id(name); ids.Add(id.ObjectID); if (renamed.TryGetValue(id, out var other)) ids.Add(other.ObjectID); }
            return ids;
        }

        // speaker: only of those. Without it, everybody's.
        static IEnumerable<uint> Playing(Func<uint, bool> speaker = null)
        {
            var voices = (Dictionary<WwiseShortID, GameObject>)AccessTools.Field(typeof(LynxSpeechEventController), "mSpeechObjectMap").GetValue(Listening.Speaker);
            return voices.Where(v => v.Value != null && (speaker == null || speaker(v.Key.ObjectID))).Select(v => v.Value.GetComponent<LynxSpeechViewComponent>().SpeechObject.CurrentlyPlayingPlaybackID).Where(id => id.IsValid).Select(id => id.ObjectID).ToArray();
        }

        static int Boxes() { return UnityEngine.Object.FindObjectsOfType<SubtitleEntry>().Count(e => e.IsVisible && !e.IsHiding); }

        // Says it, presses the key after 1.5 s if asked to, and watches for its end.
        static IEnumerator One(string name, Spoken[] choice, bool press, bool stops, string folder, Action<string> say)
        {
            foreach (var spoken in choice.Take(12))
            {
                sBegan = sEnded = sCancels = 0;
                Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, spoken.Words, (a, b) => sBegan++, (a, b) => { sEnded++; sEndedAt = Time.realtimeSinceStartup; }));
                for (var until = Time.realtimeSinceStartup + 2; sBegan == 0 && Time.realtimeSinceStartup < until; ) yield return null;
                if (sBegan == 0) continue;   // turned down: chance, or said too recently
                var began = Time.realtimeSinceStartup;
                yield return Steps.Seconds(1.5f);
                var boxes = Boxes(); var hint = SkipHint.Showing;
                if (Others(spoken.Who) > 0) { say("SKIP " + name + " (" + spoken.Name + "): somebody else speaks as well, the key shown " + hint + ". Another line instead"); yield return Quiet(); continue; }
                var early = sEnded;
                var shot = "skip-" + name.Replace(' ', '-');
                if (press) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot + "-before.png")); yield return null; yield return null; }
                var pressed = Time.realtimeSinceStartup;
                if (press) { SkipTalk.TestPress = true; yield return Steps.Seconds(1); }
                var speaking = Speaking(); var others = Others(spoken.Who);
                var endedSoon = sEnded;
                var left = Boxes(); var hintLeft = SkipHint.Showing;
                if (press) ScreenCapture.CaptureScreenshot(Path.Combine(folder, shot + "-after.png"));
                for (var until = began + spoken.Length * Math.Max(1, spoken.Parts ? spoken.Count : 1) + 6; Time.realtimeSinceStartup < until && (sEnded == 0 || stops); )
                {
                    if (stops && Time.realtimeSinceStartup > pressed + 6) break;
                    yield return null;
                }
                var later = Speaking(); others += Others(spoken.Who);
                bool good;
                if (stops) good = early == 0 && endedSoon == 1 && sEnded == 1 && speaking == 0 && later == 0 && boxes > 0 && left == 0 && (sCancels == 0 || name == "audio log");
                else good = sEnded == 1 && sEndedAt - began > Math.Min(spoken.Length * 0.7f, 2.4f) && (!press || speaking == 1);
                good &= hint == (spoken.Who == "suitVoice" ? 0 : 1) && (!stops || hintLeft == 0);
                if (!good && others > 0) { say("SKIP " + name + " (" + spoken.Name + "): somebody else began to speak after the key. Another line instead"); yield return Quiet(); continue; }
                say("SKIP " + name + " (" + spoken.Who + ", " + spoken.Name + ", " + spoken.Count + " recordings, " + spoken.Length.ToString("0.0") + " s): " + (press ? "pressed after " + (pressed - began).ToString("0.0") + " s, " : "")
                    + "ended " + (sEnded == 0 ? "never" : (sEndedAt - began).ToString("0.00") + " s in, " + sEnded + " time(s)") + ", still speaking " + speaking + " then " + later + ", boxes " + boxes + " then " + left + ", the key shown " + hint + " then " + hintLeft + ", game cancels " + sCancels + ": " + (good ? "PASS" : "FAIL"));
                yield return Quiet();
                yield break;
            }
            say("SKIP " + name + ": none of " + choice.Length + " could be said: FAIL");
        }

        // Something in several recordings waits behind a line of the same speaker. Skipping the line must leave all of it.
        static IEnumerator Behind(Spoken[] lines, Spoken[] parts, Action<string> say)
        {
            var tried = 0;
            foreach (var part in parts.Where(p => p.Count <= 4).Take(8))
                foreach (var line in lines.Where(l => l.Who == part.Who).Take(2))
                {
                    tried++;
                    int lineBegan = 0, lineEnded = 0, partBegan = 0, partEnded = 0;
                    Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, line.Words, (a, b) => lineBegan++, (a, b) => lineEnded++));
                    for (var until = Time.realtimeSinceStartup + 2; lineBegan == 0 && Time.realtimeSinceStartup < until; ) yield return null;
                    if (lineBegan == 0) continue;
                    yield return Steps.Seconds(0.5f);
                    Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, part.Words, (a, b) => partBegan++, (a, b) => partEnded++));
                    yield return Steps.Seconds(0.5f);
                    if (partBegan > 0 || lineEnded > 0) { yield return Quiet(); continue; }   // it didn't wait
                    SkipTalk.TestPress = true;
                    for (var until = Time.realtimeSinceStartup + 3; partBegan == 0 && Time.realtimeSinceStartup < until; ) yield return null;
                    if (partBegan == 0) { yield return Quiet(); continue; }   // the game gave it up by itself
                    var heard = new HashSet<uint>(); var its = Ids(part.Who);
                    for (var until = Time.realtimeSinceStartup + part.Length * part.Count * 2 + 10; partEnded == 0 && Time.realtimeSinceStartup < until; )
                    {
                        foreach (var id in Playing(its.Contains)) heard.Add(id);
                        yield return null;
                    }
                    say("SKIP waiting behind a line (" + part.Who + ", " + part.Name + "): line ended " + lineEnded + " time(s), then heard " + heard.Count + " of " + part.Count + " recordings, ended " + partEnded + " time(s): " + (lineEnded == 1 && partEnded == 1 && heard.Count == part.Count ? "PASS" : "FAIL"));
                    yield return Quiet();
                    yield break;
                }
            say("SKIP waiting behind a line: NOT TESTED, none of " + tried + " pairs waited");
        }

        static List<Spoken> Find(Action<string> say)
        {
            var found = new List<Spoken>();
            var key = AccessTools.Field(typeof(LynxSpeechEventController.SpeechQueryKeyValuePair), "m_Key");
            var value = AccessTools.Field(typeof(LynxSpeechEventController.SpeechQueryKeyValuePair), "m_Value");
            foreach (var asset in Resources.FindObjectsOfTypeAll<TriggerableSpeechAsset>())
            {
                var words = asset.Data.TriggeredSpeech;
                if (words == null || words.Count == 0) continue;
                var tags = new AudioTagCollection(8);
                var who = "";
                foreach (var w in words) { tags.Add(new AudioTag(w.Key, w.Value)); if ((string)key.GetValue(w) == "character") who = (string)value.GetValue(w); }
                SpeechLineSet set;
                if (!Service.LineSetDB.CreateFilteredQueryThenFindEntries(tags, out set) || set == null || set.Lines.Count == 0) continue;
                found.Add(new Spoken { Who = who, Parts = set.Playback.ToString() == "Sequential" || (int)set.Playback == 2, Count = set.Lines.Count, Length = set.Lines[0].Length, Words = words, Name = asset.name });
            }
            foreach (var g in found.GroupBy(f => f.Who)) say("SKIP voice " + g.Key + ": " + g.Count() + " lines loaded, " + g.Count(f => f.Parts) + " in parts. " + (g.Key == "suitVoice" ? string.Join(", ", g.Select(f => f.Name).ToArray()) : ""));
            return found;
        }

        // Every key the game has bound now, in all its sets of controls, and what the skip key does there.
        static void Keys(Action<string> say)
        {
            var used = new SortedDictionary<string, string>();
            foreach (var type in LynxControls.AllPlayerActionSetTypes)
            {
                var set = LynxControls.Instance.TryGetLoadedActionSet(type);
                if (set == null) { say("SKIP keys: " + type + " not loaded now"); continue; }
                foreach (var action in set.Actions)
                    foreach (var binding in action.Bindings.OfType<InControl.KeyBindingSource>())
                        used[binding.Name] = (used.ContainsKey(binding.Name) ? used[binding.Name] + "+" : "") + action.Name;
            }
            say("SKIP keys the game uses: " + string.Join(", ", used.Select(u => u.Key + "=" + u.Value).ToArray()));
            say("SKIP key " + SkipTalk.Key + ": " + (used.ContainsKey(SkipTalk.Key.ToString()) || SkipTalk.Key == Pings.Key ? "FAIL, taken" : "free, PASS"));
        }
    }
}
