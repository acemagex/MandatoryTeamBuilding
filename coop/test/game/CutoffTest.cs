// Tests the fuel cutoffs: which ships have them and what one pull does (-Share E, alone), that a guest's
// pull counts for the host (-Share N, hosting), and that a guest's game tells of every step of its own (-Share N, joining).
// There are two kinds. One stops a fuel line as the press starts. The other, on the Mistral engines, does its work as the press
// completes, and seconds later turns off what would make the fuel tank blow up.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    static class CutoffTest
    {
        static readonly System.Reflection.FieldInfo sEvent = AccessTools.Field(typeof(TriggerableBase), "m_TriggerUnityEvent");
        static readonly System.Reflection.MethodInfo sShould = AccessTools.Method(typeof(TriggerableOnInteractBase), "ShouldTriggerInteraction");

        static IEnumerable<ToggleMachineElementFlowState> Lines(InteractableObject thing)
        {
            foreach (var trigger in thing.GetComponents<TriggerableOnInteractBase>())
            {
                var ev = sEvent.GetValue(trigger) as UnityEventBase;
                for (var i = 0; ev != null && i < ev.GetPersistentEventCount(); i++) { var line = ev.GetPersistentTarget(i) as ToggleMachineElementFlowState; if (line != null) yield return line; }
            }
        }

        static readonly System.Reflection.FieldInfo sDone = AccessTools.Field(typeof(DelayAction), "m_OnDelayComplete");

        // What a pull turns off some seconds later: the handle's delay starts the engine's own, which does it.
        static TriggerableComponent[] Dangers(InteractableObject thing)
        {
            var found = new List<TriggerableComponent>();
            foreach (var first in thing.GetComponents<DelayAction>())
                foreach (var second in Aims(first).OfType<DelayAction>())
                    found.AddRange(Aims(second).OfType<TriggerableComponent>().Where(t => t.name.StartsWith("FuelTankFail")));
            return found.Distinct().ToArray();
        }

        static IEnumerable<UnityEngine.Object> Aims(DelayAction delay)
        {
            var ev = sDone.GetValue(delay) as UnityEventBase;
            for (var i = 0; ev != null && i < ev.GetPersistentEventCount(); i++) yield return ev.GetPersistentTarget(i);
        }

        static InteractableObject[] Cutoffs() { return Resources.FindObjectsOfTypeAll<InteractableObject>().Where(o => o.gameObject.scene.IsValid() && o.Asset != null && (Lines(o).Any() || Dangers(o).Any())).ToArray(); }

        static string Flow(ToggleMachineElementFlowState line)
        {
            var ebc = line == null ? null : line.GetComponent<EntityBlueprintComponent>();
            if (ebc == null || !EntityBlueprintComponent.IsValid(ebc)) return "gone";
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            if (!manager.HasComponent<MachinePartComponent>(ebc.Entity)) return "no machine part";
            return (bool)manager.GetComponentData<MachinePartComponent>(ebc.Entity).ElementFlowEnabled ? "on" : "off";
        }

        static string Flows(ToggleMachineElementFlowState[] lines) { return string.Join(",", lines.Select(l => (l == null ? "" : l.name.Replace("(Clone)", "") + " ") + Flow(l)).ToArray()); }

        static readonly System.Reflection.FieldInfo sEntries = AccessTools.Field(typeof(ChanceAction), "m_Entries");

        static class Entry
        {
            static readonly Type sType = AccessTools.Inner(typeof(ChanceAction), "ChanceEntry");   // the game keeps it to itself
            public static readonly Private<UnityEventBase> Event = new Private<UnityEventBase>(sType, "Event");
            public static readonly Private<float> Weight = new Private<float>(sType, "Weight");
        }

        static string Chances(ChanceAction chance)
        {
            var words = new List<string>();
            foreach (var entry in (IEnumerable)sEntries.GetValue(chance))
            {
                var ev = Entry.Event.Of(entry); var calls = new List<string>();
                for (var i = 0; ev != null && i < ev.GetPersistentEventCount(); i++) { var t = ev.GetPersistentTarget(i); calls.Add((t == null ? "nothing" : t.GetType().Name + " " + t.name) + "." + ev.GetPersistentMethodName(i)); }
                words.Add(Entry.Weight.Of(entry) + ": " + (calls.Count == 0 ? "nothing" : string.Join(", ", calls.ToArray())));
            }
            return "chance on " + chance.name + " { " + string.Join("; ", words.ToArray()) + " }";
        }

        static string Describe(InteractableObject thing)
        {
            var words = new List<string>();
            foreach (var trigger in thing.GetComponents<TriggerableOnInteractBase>())
            {
                var steps = Enumerable.Range(0, 6).Where(s => (bool)sShould.Invoke(trigger, new object[] { InteractionEvent.GetEvent((InteractionEvent.InteractionType)s, thing) })).Select(s => ((InteractionEvent.InteractionType)s).ToString()).ToArray();
                var ev = sEvent.GetValue(trigger) as UnityEventBase; var calls = new List<string>();
                for (var i = 0; ev != null && i < ev.GetPersistentEventCount(); i++) { var t = ev.GetPersistentTarget(i); calls.Add((t == null ? "nothing" : t.GetType().Name) + "." + ev.GetPersistentMethodName(i)); }
                words.Add("on " + string.Join("+", steps) + " after " + trigger.Delay + " s" + (trigger.TriggersOnlyOnce ? " once" : "") + ": " + string.Join(", ", calls.ToArray()));
            }
            foreach (var chance in thing.GetComponentsInChildren<ChanceAction>(true).Concat(thing.GetComponentsInParent<ChanceAction>(true)).Distinct()) words.Add(Chances(chance));
            var d = thing.Asset.Data;
            return thing.Asset.name + " on " + (thing.StructurePartParent == null ? "no part" : thing.StructurePartParent.name) + ", " + d.ActivationType + " " + d.ProgressType + " " + d.InteractionTime + " s" + (d.HasLimitedUses ? ", uses " + d.Uses : "") + " | " + string.Join(" | ", words.ToArray());
        }

        // One pull, in the order the game sends its steps: the last two come in the same frame (InteractionController.HandleInteractionProgress).
        public static IEnumerator Pull(InteractableObject thing, Action<string> say)
        {
            var lines = Lines(thing).Distinct().ToArray();   // the handle goes, the fuel lines stay
            var line = "PULL " + thing.Asset.name + ": " + Flows(lines);
            foreach (var step in new[] { InteractionEvent.InteractionType.Init, InteractionEvent.InteractionType.ProgressStart })
            {
                Main.EventSystem.Post(InteractionEvent.GetEvent(step, thing));
                yield return Steps.Seconds(0.5f);
                line += ", after " + step + " " + Flows(lines) + (thing == null ? " (handle gone)" : "");
            }
            if (thing != null)
            {
                Main.EventSystem.Post(InteractionEvent.GetEvent(InteractionEvent.InteractionType.ProgressComplete, thing));
                Main.EventSystem.Post(InteractionEvent.GetEvent(InteractionEvent.InteractionType.End, thing));
            }
            foreach (var wait in new[] { 0.1f, 0.4f, 1.5f }) { yield return Steps.Seconds(wait); line += ", then " + Flows(lines); }
            say(line);
        }

        // N, hosting: another player's game tells of its pulls. A press starts and completes in the same frame, so both steps come together.
        public static IEnumerator Asked(Coop coop, Action<string> say)
        {
            var switches = coop.Share.Switches;
            var all = Cutoffs();
            say("Cutoffs on this ship: " + all.Length + (all.Length == 0 ? ". RESULT FAIL" : "")); var done = 0;
            for (var i = 0; i < all.Length; i++)
            {
                var thing = all[i]; var twice = i % 2 == 1;   // every other one with each step sent twice, which must count once
                if (thing == null) { say("  cutoff " + i + " is gone already"); continue; }
                var lines = Lines(thing).Distinct().ToArray(); var dangers = Dangers(thing);
                var steps = new[] { InteractionEvent.InteractionType.ProgressStart, InteractionEvent.InteractionType.ProgressComplete }.Where(s => switches.Uses(thing, s)).ToArray();
                var presses = steps.Select(s => switches.PressOf(thing, s, 1)).ToArray();
                if (presses.Length == 0 || presses.Any(p => p == null)) { say("  cutoff " + i + " isn't shared. RESULT FAIL"); continue; }
                var text = "Guest's pull of " + thing.Asset.name + (twice ? ", each step twice" : "") + ": " + Flows(lines) + " " + dangers.Count(d => d.enabled) + " of " + dangers.Length + " dangers";
                var before = lines.Count(l => Flow(l) == "on") + dangers.Count(d => d.enabled);
                int replayed = switches.Replayed, refused = switches.Refused;
                foreach (var press in presses) for (var n = 0; n < (twice ? 2 : 1); n++) switches.Receive(press, 1);
                yield return Steps.Seconds(6);
                var left = lines.Count(l => Flow(l) == "on") + dangers.Count(d => d != null && d.enabled);
                int did = switches.Replayed - replayed, not = switches.Refused - refused; done += did;
                say(text + ", after it " + Flows(lines) + " " + dangers.Count(d => d != null && d.enabled) + "; steps " + steps.Length + ", done " + did + ", refused " + not + (thing == null ? ", handle gone" : ", handle still there") + ". RESULT " + (before > 0 && left == 0 && did == steps.Length && not == (twice ? steps.Length : 0) ? "PASS" : "FAIL"));
            }
            var told = Enumerable.Range(0, coop.Share.Log.Steps + 1).Sum(n => switches.Story(n).Count());
            say("Whoever joins later hears of " + told + " of the " + done + " steps that were done here. RESULT " + (done > 0 && told == done ? "PASS" : "FAIL"));
        }

        // N, joining: this player pulls them. The host must be asked for each step that does something, and what the host then passes on must not undo it.
        // The last one was pulled before this player came: they hear of it as whoever joins later does, twice, as whoever comes back does.
        public static IEnumerator Pulled(Coop coop, Action<string> say)
        {
            var switches = coop.Share.Switches;
            var all = Cutoffs();
            say("Cutoffs on this ship: " + all.Length + (all.Length == 0 ? ". RESULT FAIL" : ""));
            foreach (var thing in all)
            {
                if (thing == null) continue;
                var lines = Lines(thing).Distinct().ToArray(); var dangers = Dangers(thing); var name = thing.Asset.name;
                var steps = new[] { InteractionEvent.InteractionType.ProgressStart, InteractionEvent.InteractionType.ProgressComplete }.Count(s => switches.Uses(thing, s));
                var before = lines.Count(l => Flow(l) == "on") + dangers.Count(d => d.enabled); int pressed = switches.Pressed, replayed = switches.Replayed; var late = all.Length > 1 && thing == all.Last();
                var earlier = !late ? new Use[0] : new[] { InteractionEvent.InteractionType.ProgressStart, InteractionEvent.InteractionType.ProgressComplete }.Where(s => switches.Uses(thing, s)).Select(s => switches.PressOf(thing, s, 0)).ToArray();
                for (var n = 0; n < 2; n++) foreach (var press in earlier) switches.CatchUp(press);
                if (!late) foreach (var step in new[] { InteractionEvent.InteractionType.Init, InteractionEvent.InteractionType.ProgressStart, InteractionEvent.InteractionType.ProgressComplete, InteractionEvent.InteractionType.End }) if (thing != null) Main.EventSystem.Post(InteractionEvent.GetEvent(step, thing));
                yield return Steps.Seconds(10);   // the stand-in host's answer included
                var left = lines.Count(l => Flow(l) == "on") + dangers.Count(d => d != null && d.enabled); int told = switches.Pressed - pressed, did = switches.Replayed - replayed;
                say((late ? "Pulled before this player came, " + did + " steps done here: " : "Own pull of ") + name + ": " + before + " on before, " + left + " after it; steps " + steps + ", told the host of " + told + (thing == null ? ", handle gone" : ", handle still there") + ". RESULT " + (before > 0 && left == 0 && steps > 0 && told == (late ? 0 : steps) && (!late || did == steps) ? "PASS" : "FAIL"));
            }
        }

        // E, alone: some Free Play ships.
        public static IEnumerator Ships(Coop coop, List<LevelAsset.LevelData> levels, Action<string> say)
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            var took = new float[1];
            foreach (var i in new[] { 0, 4, 7, 9, 12 }.Where(n => n < levels.Count))   // one of each kind
            {
                yield return ShipSize.Load(coop, levels[i], 1, say, took);
                if (took[0] < 0) continue;
                yield return Steps.Seconds(1.5f);
                var all = Cutoffs();
                say("CUTOFFS level " + i + ", " + Cutting.All().Count() + " parts: " + all.Length);
                foreach (var kind in all.GroupBy(t => Describe(t))) say("  " + kind.Count() + "x " + kind.Key);
                foreach (var kind in all.GroupBy(t => t.Asset.name)) yield return Pull(kind.First(), say);
            }
        }
    }
}
