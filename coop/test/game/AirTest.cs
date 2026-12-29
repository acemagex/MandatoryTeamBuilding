// Tests what guests share of fires, electricity and air (-Share Z). Run it as host first, on a ship with an airlock that has
// air, then as a joining player with -Refuse: the stand-in host then turns every press of a switch down.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class AirTest
    {
        // The game looks at rank and progress only in a career. This does the same here.
        static bool sCareer;
        static void AsInCareer(TriggerableBase __instance, ref bool __result) { if (sCareer && __result) __result = (bool)HarmonyLib.AccessTools.Method(typeof(TriggerableBase), "ProfileMeetsRequirements").Invoke(__instance, new object[] { PlayerProfileService.Instance.Profile }); }

        static readonly System.Reflection.MethodInfo sCan = HarmonyLib.AccessTools.Method(typeof(TriggerableBase), "CanTrigger");
        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        static List<KeyValuePair<ulong, Entity>> With<T>() where T : struct, IComponentData
        {
            var found = new List<KeyValuePair<ulong, Entity>>();
            var query = Manager.CreateEntityQuery(ComponentType.ReadOnly<T>(), ComponentType.ReadOnly<StructurePart>());
            var all = query.ToEntityArray(Allocator.TempJob);
            try { foreach (var e in all.ToArray()) { var name = Cutting.NameEver(Manager.GetComponentObject<StructurePart>(e)); if (name != 0) found.Add(new KeyValuePair<ulong, Entity>(name, e)); } }
            finally { all.Dispose(); query.Dispose(); }
            return found.OrderBy(f => f.Key).ToList();
        }

        // The switch of an airlock, and its room.
        static InteractableObject Panel(out Entity room)
        {
            room = Entity.Null;
            foreach (var probe in UnityEngine.Object.FindObjectsOfType<RoomProbe>())
            {
                var at = probe.RoomEntity;
                if (probe.InteractableObject == null || at == Entity.Null || !Manager.Exists(at) || !Manager.HasComponent<RoomComponent>(at) || !Manager.GetComponentData<RoomComponent>(at).IsAirlock) continue;
                room = at;
                return probe.InteractableObject;
            }
            return null;
        }

        static IEnumerator Press(InteractableObject thing)
        {
            foreach (var step in new[] { InteractionEvent.InteractionType.Init, InteractionEvent.InteractionType.ProgressStart, InteractionEvent.InteractionType.ProgressComplete, InteractionEvent.InteractionType.End })
            {
                Main.EventSystem.Post(InteractionEvent.GetEvent(step, thing));
                yield return null;
            }
        }

        static RoomAir State(Coop coop, Entity room) { return coop.Share.Air.All().First(r => r.Key == room).Value; }
        static float Pressure(Entity room) { return Manager.Exists(room) ? Manager.GetComponentData<RoomComponent>(room).AirPressure : -1; }

        // Waits until the room's pressure stops at what its state says.
        static IEnumerator Settled(Coop coop, Entity room, float most)
        {
            for (var until = Time.time + most; Time.time < until; )
            {
                yield return Steps.Seconds(0.5f);
                var state = State(coop, room);
                if (state == RoomAir.Air && Pressure(room) >= 1 || state == RoomAir.None && Pressure(room) <= 0) yield break;
            }
        }

        // Everything about the room, whenever it changes.
        static IEnumerator Trace(Coop coop, Entity room, float seconds, Action<string> say)
        {
            var last = ""; var start = Time.time;
            while (Time.time - start < seconds && Manager.Exists(room))
            {
                var r = Manager.GetComponentData<RoomComponent>(room);
                var now = r.AirPressureState + " ask " + r.AirPressureChangeRequest + " sealed " + (bool)r.Sealed + " doors " + r.SealedDoorCount + "/" + r.InitialDoorCount;
                var air = r.AirPressure;
                if (r.RoomGroupEntity != Entity.Null && Manager.Exists(r.RoomGroupEntity) && Manager.HasComponent<RoomGroup>(r.RoomGroupEntity))
                {
                    var g = Manager.GetComponentData<RoomGroup>(r.RoomGroupEntity);
                    now += ", group " + r.RoomGroupEntity.Index + " of " + g.InitialRoomCount + " " + g.AirPressureState + " ask " + g.AirPressureChangeRequest + " sealed " + (bool)g.Sealed + " hole " + (bool)g.Breached + " unsealed opening " + (bool)g.HasUnsealedImbalancedOpening;
                    air = g.AirPressure;
                }
                if (now != last) say("TRACE " + (Time.time - start).ToString("F2") + " s: " + now + ", pressure " + air.ToString("F2") + " = " + State(coop, room));
                last = now;
                yield return null;
            }
        }

        // Parts that are about to go, and why as far as can be seen.
        static readonly HashSet<Entity> sGoing = new HashSet<Entity>();
        static void Going<T>(Action<string> say) where T : struct, IComponentData
        {
            foreach (var one in With<T>()) if (sGoing.Add(one.Value) && sGoing.Count < 400) say("GOING " + typeof(T).Name + " " + Describe(one.Key, one.Value));
        }

        static string Describe(ulong name, Entity e)
        {
            var types = Manager.GetComponentTypes(e, Allocator.Temp);
            var words = types.ToArray().Select(t => t.GetManagedType().Name).Where(t => new[] { "Burn", "Flam", "Elec", "Expl", "Dissol", "Integrity", "Destr", "Vapor", "Frozen", "Ignit" }.Any(w => t.Contains(w))).ToArray();
            types.Dispose();
            var part = Cutting.Find(name);
            var group = Manager.HasComponent<StructureGroupMember>(e) ? Manager.GetComponentData<StructureGroupMember>(e).GroupEntity.Index : -1;
            return name.ToString("x") + " " + (part == null ? "?" : part.name) + ", group " + group + (Manager.HasComponent<ObjectIntegrityComponent>(e) ? ", strength " + Manager.GetComponentData<ObjectIntegrityComponent>(e).Value + " of " + Manager.GetComponentData<ObjectIntegrityComponent>(e).ValueMax : "") + ": " + string.Join(" ", words);
        }

        static string Tell(Coop coop, Entity room) { return State(coop, room) + " at " + Pressure(room).ToString("F2"); }

        static void Heat(Entity e, ElementalType kind) { ECSExtensions.GetOrCreateBuffer<ElementalModificationBuffer>(Manager, e).Add(new ElementalModificationBuffer { ModType = kind, ModAmount = 10000, Instigator = Entity.Null }); }

        public static IEnumerator Run(Coop coop, bool host, int seed, Action<string> say)
        {
            BeamTest.Ready();
            Entity room;
            var panel = Panel(out room);
            say("Air: " + coop.Share.Air.All().Length + " rooms, " + coop.Share.Air.All().Count(r => r.Value == RoomAir.Air) + " with air. " + (panel == null ? "No airlock with a switch. RESULT SKIP" : "Airlock " + Tell(coop, room)));
            if (host) yield return Hosting(coop, panel, room, seed, say); else yield return Joining(coop, panel, room, say);
        }

        // ---- Hosting. The stand-in player presses again whatever this player pressed, 8 seconds later.
        static IEnumerator Hosting(Coop coop, InteractableObject panel, Entity room, int seed, Action<string> say)
        {
            var all = coop.Share.Switches;
            if (panel != null)
            {
                var first = State(coop, room);
                yield return Press(panel);
                yield return Trace(coop, room, 6.9f, say);
                var mine = State(coop, room);
                if (panel == null || mine == RoomAir.Hole) { say("Air: this ship's airlock opens to space. Pick another -Seed. RESULT SKIP"); goto fires; }
                // From here on this player may not press it, as someone who hasn't got that far in the career.
                var rank = new Private<TriggerableBase, bool>("m_RequirePlayerLevel"); var level = new Private<TriggerableBase, int>("m_RequiredLevel");
                var compare = new Private<TriggerableBase, MathUtility.ComparisonType>("m_RequiredLevelComparison");
                var triggers = panel.GetComponents<TriggerableOnInteractBase>();
                var old = triggers.Select(t => new { t, r = rank.Of(t), l = level.Of(t), c = compare.Of(t) }).ToArray();
                new HarmonyLib.Harmony("local.shipcoop.airtest").Patch(sCan, null, new HarmonyLib.HarmonyMethod(typeof(AirTest), "AsInCareer"));
                sCareer = true;
                foreach (var t in triggers) { rank.Set(t, true); level.Set(t, -5); compare.Set(t, MathUtility.ComparisonType.EqualTo); }   // nobody has that rank
                say("Air: this player may press it now: " + string.Join(", ", triggers.Select(t => t.GetType().Name + " " + sCan.Invoke(t, null)).ToArray()));
                var pressed = all.Pressed;
                yield return Press(panel);
                yield return Steps.Seconds(0.2f);
                var still = all.Pressed == pressed;
                int replayed = all.Replayed, refused = all.Refused;
                yield return Steps.Seconds(8);
                yield return Settled(coop, room, 20);
                var theirs = State(coop, room);
                var open = theirs == RoomAir.Hole;   // the ship broke open meanwhile, and the game switches the airlock off
                say("Air: airlock was " + first + ", this player's press made it " + mine + ", their own press without the rank " + (still ? "did nothing" : "WORKED") + ", another player's press then made it " + Tell(coop, room) + ", " + (all.Replayed - replayed) + " replayed, " + (all.Refused - refused) + " refused. RESULT " + (open ? "SKIP, it opened to space" : still && theirs != mine && all.Replayed > replayed && all.Refused == refused ? "OK" : "FAIL"));
                sCareer = false;
                foreach (var o in old) { rank.Set(o.t, o.r); level.Set(o.t, o.l); compare.Set(o.t, o.c); }

                // A switch that works only once, and has.
                var once = new Private<TriggerableBase, bool>("m_OnlyTriggersOnce");
                var was = triggers.Select(t => once.Of(t)).ToArray();
                foreach (var t in triggers) once.Set(t, true);
                refused = all.Refused; replayed = all.Replayed;
                yield return Press(panel);
                yield return Steps.Seconds(10);
                say("Air: a switch that has worked its only time: " + (all.Replayed - replayed) + " replayed, " + (all.Refused - refused) + " refused. RESULT " + (open || State(coop, room) == RoomAir.Hole ? "SKIP, it opened to space" : all.Replayed == replayed && all.Refused > refused ? "OK" : "FAIL"));
                for (var i = 0; i < triggers.Length; i++) once.Set(triggers[i], was[i]);
            }
            fires:
            foreach (var f in ShareTest.Spread(With<FlammableComponent>().ToArray(), 10, 3)) Heat(f.Value, ElementalType.Fire);
            foreach (var f in ShareTest.Spread(With<ElectrifiableComponent>().ToArray(), 8, 5)) Heat(f.Value, ElementalType.Electricity);
            var most = 0; var live = 0;
            for (var i = 0; i < 20; i++) { yield return Steps.Seconds(1); most = Math.Max(most, With<BurningComponent>().Count); live = Math.Max(live, With<ElectrifiedComponent>().Count); }
            say("Fires: at most " + most + " parts on fire and " + live + " live. RESULT " + (most > 0 && live > 0 ? "OK" : "FAIL"));
            yield return HazardTest.Touch(true, Heat, say);
            yield return ShareTest.Act(coop, seed, say);
            // What still burns or breaks up now would be gone on the other PCs and not here.
            var calm = 0; var began = Time.time;
            while (calm < 6 && Time.time - began < 60)
            {
                yield return Steps.Seconds(0.5f);
                var busy = With<BurningComponent>().Count + With<DissolvingComponent>().Count + With<VaporizationComponent>().Count + With<ExplodingComponent>().Count + With<PendingDestruction>().Count;
                calm = busy == 0 ? calm + 1 : 0;
            }
            say("Quiet after " + (Time.time - began).ToString("F0") + " s: " + With<BurningComponent>().Count + " burning, " + With<DissolvingComponent>().Count + " dissolving, " + With<VaporizationComponent>().Count + " breaking up, " + With<ExplodingComponent>().Count + " about to explode");
            say("Air: after taking the ship apart " + string.Join(", ", coop.Share.Air.All().GroupBy(r => r.Value).Select(g => g.Count() + " " + g.Key).ToArray()));
        }

        // ---- Joining. What the host did above comes in again, at the same pace.
        static IEnumerator Joining(Coop coop, InteractableObject panel, Entity room, Action<string> say)
        {
            var fires = coop.Share.Fires; var air = coop.Share.Air;
            int most = 0, live = 0, samples = 0, missing = 0, changes = 0; float wrong = 0, longest = 0;
            var before = new HashSet<ulong>();
            var quiet = 0; var seen = ""; var touched = false; var steps = coop.Share.Log.Steps;
            var told = new HashSet<ulong>();
            var strength = new Dictionary<ulong, float>(); var weaker = 0;
            var places = new Dictionary<ulong, KeyValuePair<string, Vector3>>(); var home = new Dictionary<ulong, Vector3>(); var vanished = 0;
            for (var end = Time.time + 200; Time.time < end && quiet < (coop.Share.Log.Steps == steps ? 24 : 80); )
            {
                for (var next = Time.time + 0.5f; Time.time < next; ) { Going<ObjectIntegrityEmpty>(say); Going<ExplodedComponent>(say); Going<VaporizationComponent>(say); Going<PendingDestruction>(say); Going<DissolvingComponent>(say); Going<BurntComponent>(say); yield return null; }
                var burning = With<BurningComponent>().Select(b => b.Key).ToArray();
                foreach (var one in With<ObjectIntegrityComponent>())
                {
                    var now = Manager.GetComponentData<ObjectIntegrityComponent>(one.Value).Value; float was;
                    if (strength.TryGetValue(one.Key, out was) && now < was && weaker++ < 200) say("WEAKER " + was.ToString("F0") + " to " + now.ToString("F0") + (Manager.HasComponent<BurningComponent>(one.Value) ? " burning" : "") + (Manager.HasComponent<ElectrifiedComponent>(one.Value) ? " live" : "") + " " + one.Key.ToString("x"));
                    strength[one.Key] = now;
                }
                // Where each part was just before it was gone, and how far it had come since the first look.
                var here = new Dictionary<ulong, KeyValuePair<string, Vector3>>();
                foreach (var one in Cutting.All()) if (one.Value != null) { here[one.Key] = new KeyValuePair<string, Vector3>(one.Value.name, one.Value.transform.position); if (!home.ContainsKey(one.Key)) home[one.Key] = one.Value.transform.position; }
                foreach (var one in places) if (!here.ContainsKey(one.Key) && vanished++ < 300) say("VANISHED " + one.Key.ToString("x") + " " + one.Value.Key + " at " + one.Value.Value.ToString("F0") + ", " + Vector3.Distance(one.Value.Value, home[one.Key]).ToString("F0") + " m from where it was");
                places = here;
                most = Math.Max(most, burning.Length); live = Math.Max(live, With<ElectrifiedComponent>().Count);
                changes += before.Except(burning).Count(); before = new HashSet<ulong>(burning);
                var cold = new HashSet<ulong>(fires.Lacking(true));
                foreach (var n in cold.Concat(fires.Lacking(false)).ToArray())
                    if (Cutting.Find(n) != null && before.Count > 0 && told.Add(n) && told.Count < 40) say("LACKS " + (cold.Contains(n) ? "fire " : "current ") + Describe(n, Cutting.Find(n).Entity));
                samples++; missing += fires.Missing() > 0 ? 1 : 0;
                wrong = air.Wrong() > 0 ? wrong + 0.5f : 0; longest = Math.Max(longest, wrong);
                if (!touched && most > 0 && live > 0) { touched = true; yield return HazardTest.Touch(false, null, say); }
                var same = burning.Length + " " + coop.Share.Log.Steps + " " + cold.Count;
                quiet = most > 0 && same == seen && coop.Share.CaughtUp ? quiet + 1 : 0;   // nothing has changed for a while
                seen = same;
            }
            say("Fires: at most " + most + " parts on fire and " + live + " live here, some missing in " + missing + " of " + samples + " looks, went out " + changes + " times, " + fires.Summary() + ". RESULT " + (most > 0 && live > 0 && missing * 5 < samples ? "OK" : "FAIL"));
            say("Air: " + air.All().Length + " rooms, " + air.Wrong() + " unlike the host's at the end, longest unlike " + longest.ToString("F1") + " s, " + air.Fixed + " put right. RESULT " + (air.Wrong() == 0 ? "OK" : "FAIL"));
        }

        // The host is gone, so this PC decides for itself: what floats far out must go again, as in the game without the mod.
        static Dictionary<ulong, float> Out() { return With<OutOfBounds>().ToDictionary(p => p.Key, p => Manager.GetComponentData<OutOfBounds>(p.Value).RemainingTime); }
        public static IEnumerator Alone(Coop coop, Action<string> say)
        {
            yield return Steps.Seconds(1);
            var kept = Out(); var longest = kept.Count == 0 ? 0 : kept.Values.Max();
            coop.Disconnect();
            yield return Steps.Seconds(2);
            var now = Out(); var after = now.Count == 0 ? 0 : now.Values.Max();
            for (var until = Time.time + 60; Time.time < until && kept.Keys.Any(n => Cutting.Find(n) != null); ) yield return Steps.Seconds(1);
            var left = kept.Keys.Count(n => Cutting.Find(n) != null);
            say("Out: " + kept.Count + " parts far out were kept (at most " + longest.ToString("F0") + " s to go); without the host " + now.Count + ", at most " + after.ToString("F0") + " s to go, and " + left + " left at the end. RESULT " + (kept.Count == 0 ? "SKIP" : longest > 1e6f && after < 1e6f && left == 0 ? "OK" : "FAIL"));
        }

        // Hosting, with -Refuse so that the stand-in presses nothing back: empty the airlock and open doors, so that whoever joins later has both to catch up with.
        public static IEnumerator Doors(Coop coop, bool host, Action<string> say)
        {
            BeamTest.Ready();
            if (host)
            {
                Entity room;
                var panel = Panel(out room);
                if (panel != null) { yield return Press(panel); yield return Steps.Seconds(12); }
                foreach (var thing in coop.Share.Switches.DoorThings().Take(8)) { if (thing != null) yield return Press(thing); yield return Steps.Seconds(1); }
                yield return Steps.Seconds(12);
                say("Doors: rooms on the host's PC " + string.Join(", ", coop.Share.Air.All().GroupBy(r => r.Value).Select(g => g.Count() + " " + g.Key).ToArray()));
                yield break;
            }
            var air = coop.Share.Air; var last = ""; var start = Time.time;
            while (Time.time - start < 45)
            {
                yield return Steps.Seconds(0.25f);
                var now = air.Wrong() + " rooms unlike the host's, " + coop.Share.Switches.Doorway();
                if (now != last) say("Doors: " + (Time.time - start).ToString("F1") + " s: " + now + (air.Settling() ? ", doors wait" : ""));
                last = now;
            }
            say("Doors: at the end " + last + ", " + air.Fixed + " rooms put right. RESULT " + (air.Wrong() == 0 && last.EndsWith(" 0 unlike that") && !last.Contains(", 0 open ") && !last.Contains(" 0 doors") ? "OK" : "FAIL"));
        }

        // Joining, before the host has done anything: presses the host turns down must be undone here, however often.
        public static IEnumerator Refused(Coop coop, Action<string> say)
        {
            Entity room;
            var panel = Panel(out room);
            if (panel == null) { say("Air: no airlock with a switch. RESULT SKIP"); yield break; }
            BeamTest.Ready();
            var first = State(coop, room); var good = 0;
            for (var i = 0; i < 4; i++)
            {
                yield return Press(panel);
                yield return Steps.Seconds(0.5f);
                var pressed = State(coop, room);
                var start = Time.time;
                while (Time.time - start < 15 && State(coop, room) != first) yield return null;
                var took = Time.time - start;
                yield return Settled(coop, room, 15);
                say("Air: press " + (i + 1) + " made the airlock " + pressed + ", the host refused, back after " + took.ToString("F1") + " s: " + Tell(coop, room));
                if (pressed != first && State(coop, room) == first) good++;
            }
            say("Air: " + good + " of 4 refused presses undone, " + coop.Share.Air.Fixed + " put right. RESULT " + (good == 4 ? "OK" : "FAIL"));
        }
    }
}
