// Tests cold (coolant) and radiation: what in the ships can leak, freeze or radiate (-Share V, alone), and what happens to the
// parts and the player when some of it breaks (-Share F, hosting first, then joining to compare).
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
    static class ColdTest
    {
        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        static Entity[] All(params ComponentType[] types)
        {
            var query = Manager.CreateEntityQuery(types);
            var all = query.ToEntityArray(Allocator.TempJob);
            try { return all.ToArray(); } finally { all.Dispose(); query.Dispose(); }
        }

        static StructurePart Part(Entity e) { return Manager.HasComponent<StructurePart>(e) ? Manager.GetComponentObject<StructurePart>(e) : null; }
        static ulong Name(Entity e) { var part = Part(e); return part == null ? 0 : Cutting.NameEver(part); }
        static List<KeyValuePair<ulong, Entity>> Named(ComponentType type) { return All(type, ComponentType.ReadOnly<StructurePart>()).Select(e => new KeyValuePair<ulong, Entity>(Name(e), e)).Where(p => p.Key != 0).OrderBy(p => p.Key).ToList(); }
        static string N(float f) { return f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }

        // ---- V: alone, every Free Play ship

        static string Kind(Entity e) { var name = Part(e) == null ? "?" : Part(e).name; var at = name.IndexOf('('); return (at < 0 ? name : name.Substring(0, at)).Trim(); }

        // The same line for the same kind of part, with how many there are. All of them: a list that stops somewhere looks like a whole one.
        static void Count(string what, IEnumerable<string> lines, Action<string> say) { foreach (var g in lines.GroupBy(l => l).OrderByDescending(g => g.Count())) say("HAS " + what + " " + g.Count() + "x " + g.Key); }

        static string Harm(float tick, float damage, float threshold) { return N(damage) + " every " + N(tick) + " s down to " + N(threshold); }

        static string Acts(Entity e)
        {
            var acts = Manager.GetBuffer<ElementalActionElement>(e);
            var words = new List<string>();
            for (var i = 0; i < acts.Length; i++) if (acts[i].Action != ElementalAction.None) words.Add(acts[i].Action + " at " + N(acts[i].IntegrityPercent) + ((bool)acts[i].IsForReactorMeltdown ? " in a meltdown" : "") + ((bool)acts[i].HasBeenTriggered ? " (done)" : ""));
            return string.Join(", ", words.ToArray());
        }

        public static void Survey(Action<string> say)
        {
            Count("actions", All(ComponentType.ReadOnly<ElementalActionElement>()).Select(e => new { e, a = Acts(e) }).Where(x => x.a != "").Select(x => Kind(x.e) + ": " + x.a + (Manager.HasComponent<ObjectIntegrityComponent>(x.e) ? ", strength " + N(Manager.GetComponentData<ObjectIntegrityComponent>(x.e).ValueMax) : ", no strength") + (Manager.HasComponent<ExplosiveComponent>(x.e) ? ", explosive " + Manager.GetComponentData<ExplosiveComponent>(x.e).ExplosiveType : "")), say);
            Count("leakable", All(ComponentType.ReadOnly<LeakableComponent>()).Select(e => { var l = Manager.GetComponentData<LeakableComponent>(e); return Kind(e) + ": " + N(l.Length) + " m long, radius " + N(l.Radius) + ", push " + N(l.ForcePerSecond) + (Manager.HasComponent<LeakVaporizationSettings>(e) ? ", melts parts" : "") + (Manager.HasComponent<LeakLifetimeComponent>(e) ? ", runs out" : ""); }), say);
            foreach (var e in All(ComponentType.ReadOnly<RadioactiveComponent>()))
            {
                var r = Manager.GetComponentData<RadioactiveComponent>(e);
                say("HAS radioactive " + Name(e).ToString("x") + " " + Kind(e) + ": disperses " + (bool)r.CloudsDisperse + " after " + N(r.CloudDispersionTime) + ", grows " + (bool)r.CloudRadiusGrowsOverTime + " " + N(r.CloudRadiusGrowthRate) + "/s to " + N(r.CloudMaximumRadius) + ", wears when loose " + (bool)r.DepleteIntegrityOnDejoint + " " + N(r.DepletionPerTick) + "/" + N(r.DepletionTick) + " s, strength " + (Manager.HasComponent<ObjectIntegrityComponent>(e) ? N(Manager.GetComponentData<ObjectIntegrityComponent>(e).ValueMax) : "none"));
                if (!Manager.HasComponent<RadioactiveDecayStage>(e)) continue;
                var stages = Manager.GetBuffer<RadioactiveDecayStage>(e);
                for (var i = 0; i < stages.Length; i++) { var s = stages[i]; say("HAS   stage at " + s.IntegrityPercent + "%, chance " + s.ChanceToTrigger + ": radius " + N(s.NormalEffectRadius) + ", parts " + Harm(s.NormalObjectDamageTick, s.NormalObjectDamagePerTick, s.NormalObjectDamageMinIntegrityThreshold) + ", players " + Harm(s.NormalPlayerDamageTick, s.NormalPlayerDamagePerTick, s.NormalPlayerDamageMinHealthThreshold) + "; burning radius " + N(s.BurningEffectRadius) + ", players " + Harm(s.BurningPlayerDamageTick, s.BurningPlayerDamagePerTick, s.BurningPlayerDamageMinHealthThreshold)); }
            }
            Count("cold wear", All(ComponentType.ReadOnly<FreezableDamageComponent>()).Select(e => { var d = Manager.GetComponentData<FreezableDamageComponent>(e); return (Part(e) == null ? "no part, player " + Manager.HasComponent<PlayerTag>(e) : "parts") + ": " + Harm(d.Tick, d.DamagePerTick, d.MinHealthThreshold); }), say);
            Count("radiation wear", All(ComponentType.ReadOnly<RadiationDamageComponent>()).Select(e => { var d = Manager.GetComponentData<RadiationDamageComponent>(e); return (Part(e) == null ? "no part, player " + Manager.HasComponent<PlayerTag>(e) : "parts") + ": " + Harm(d.Tick, d.DamagePerTick, d.MinHealthThreshold); }), say);
            Count("leakable parts switched off", All(ComponentType.ReadOnly<LeakableComponent>(), ComponentType.ReadOnly<DisableAuxiliaryElementalEffects>()).Select(e => Kind(e)), say);
            Count("states", new[] { Now() }, say);
        }

        public static IEnumerator Ships(Coop coop, List<LevelAsset.LevelData> levels, Action<string> say)
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            var took = new float[1];
            for (var i = 0; i < levels.Count; i++)
            {
                yield return ShipSize.Load(coop, levels[i], 1, say, took);
                if (took[0] < 0) continue;
                yield return Steps.Seconds(2);
                say("SHIP level " + i + ", " + Cutting.All().Count() + " parts");
                Survey(say);
            }
        }

        // Which ships have a radioactive part: other makes of each ship, the biggest first, until a few are found.
        public static IEnumerator Seek(Coop coop, List<LevelAsset.LevelData> levels, Action<string> say)
        {
            SceneLoader.Instance.LoadScreenToggleEnabled = false;
            var took = new float[1]; var found = 0;
            for (var seed = 2; seed <= 5 && found < 3; seed++)
                for (var i = levels.Count - 1; i >= 0 && found < 3; i--)
                {
                    yield return ShipSize.Load(coop, levels[i], seed, say, took);
                    if (took[0] < 0) continue;
                    yield return Steps.Seconds(1);
                    var hot = All(ComponentType.ReadOnly<RadioactiveComponent>()).Length;
                    say("SEEK level " + i + ", seed " + seed + ": " + hot + " radioactive");
                    if (hot == 0) continue;
                    found++;
                    Survey(say);
                }
        }

        // ---- F: break some of it, and look

        static string Hex(IEnumerable<ulong> names) { var all = names.OrderBy(n => n).ToArray(); return all.Length + (all.Length == 0 ? "" : " (" + string.Join(" ", all.Take(6).Select(n => n.ToString("x")).ToArray()) + (all.Length > 6 ? " ..." : "") + ")"); }

        static int Points(Entity e)
        {
            var points = Manager.GetBuffer<LeakPointElement>(e); var open = 0;
            for (var i = 0; i < points.Length; i++) if (points[i].Entity != Entity.Null && Manager.Exists(points[i].Entity)) open++;
            return open;
        }

        static string Now()
        {
            var leaks = Named(ComponentType.ReadOnly<LeakPointElement>()).Where(p => Manager.HasComponent<LeakableComponent>(p.Value)).Select(p => new { p.Key, n = Points(p.Value) }).Where(p => p.n > 0).ToArray();
            var clouds = All(ComponentType.ReadOnly<RadioactiveCloudComponent>()).Where(e => !Manager.HasComponent<ElementalShutdownComponent>(e)).ToArray();
            return "frozen " + Hex(Named(ComponentType.ReadOnly<FrozenComponent>()).Select(p => p.Key)) + ", cold " + Hex(Named(ComponentType.ReadOnly<FreezingComponent>()).Select(p => p.Key))
                + ", leaks " + leaks.Sum(l => l.n) + " on " + Hex(leaks.Select(l => l.Key)) + ", irradiated " + Named(ComponentType.ReadOnly<IrradiatedComponent>()).Count
                + ", clouds " + string.Join(" ", clouds.Select(e => { var c = Manager.GetComponentData<RadioactiveCloudComponent>(e); var t = Manager.HasComponent<Transform>(e) ? Manager.GetComponentObject<Transform>(e) : null; return c.CurrentState + "/" + c.Bounds.ToString("F0") + "m@" + (t == null ? "?" : t.position.ToString("F1")); }).ToArray());
        }

        // Everything that changes, for a while. Parts that lose strength are named, with what was at work on them.
        static readonly Dictionary<ulong, float> sStrength = new Dictionary<ulong, float>();
        static readonly Dictionary<string, int> sWorn = new Dictionary<string, int>();
        static readonly Dictionary<string, float> sLost = new Dictionary<string, float>();
        static void Weigh()
        {
            foreach (var one in Named(ComponentType.ReadOnly<ObjectIntegrityComponent>()))
            {
                var now = Manager.GetComponentData<ObjectIntegrityComponent>(one.Value).Value; float was;
                if (sStrength.TryGetValue(one.Key, out was) && now < was)
                {
                    var why = (Manager.HasComponent<FrozenComponent>(one.Value) ? "frozen " : "") + (Manager.HasComponent<IrradiatedComponent>(one.Value) ? "irradiated " : "") + (Manager.HasComponent<RadioactiveComponent>(one.Value) ? "radioactive " : "") + (Manager.HasComponent<BurningComponent>(one.Value) ? "burning " : "") + (Manager.HasComponent<ElectrifiedComponent>(one.Value) ? "live " : "");
                    if (why == "") why = "nothing seen ";
                    int n; float lost; sWorn.TryGetValue(why, out n); sLost.TryGetValue(why, out lost);
                    sWorn[why] = n + 1; sLost[why] = lost + was - now;
                }
                sStrength[one.Key] = now;
            }
        }

        static string Worn() { var text = sWorn.Count == 0 ? "nothing lost strength" : string.Join(", ", sWorn.Select(w => w.Key + w.Value + " times, " + N(sLost[w.Key]) + " in all").ToArray()); sWorn.Clear(); sLost.Clear(); return text; }

        static IEnumerator Look(string when, float seconds, Action<string> say)
        {
            var last = "";
            for (var start = Time.time; Time.time - start < seconds; )
            {
                Weigh();
                var now = Now();
                if (now != last) say("COLD " + when + " " + N(Time.time - start) + " s: " + now);
                last = now;
                yield return Steps.Seconds(0.5f);
            }
            say("COLD " + when + ": worn: " + Worn());
        }

        // Puts this player in a leak of coolant and in a radioactive cloud: it hurts a guest as it does the host, and the HUD
        // shows its icon. Before that, away from it, the icon must be off, or seeing it would prove nothing.
        static IEnumerator Stand(Action<string> say)
        {
            var body = BeamTest.Body(); var start = body.position; var me = HazardTest.Player();
            var safe = Manager.HasComponent<Invulnerable>(me);
            if (safe) BBI.Unity.Game.Player.SetGodMode(me, Manager, false);
            foreach (var what in new[] { "a coolant leak", "a radioactive cloud" })
            {
                var at = Vector3.zero; var found = false;
                if (what == "a coolant leak")
                    foreach (var part in Named(ComponentType.ReadOnly<LeakPointElement>()))
                    {
                        var points = Manager.GetBuffer<LeakPointElement>(part.Value);
                        for (var i = 0; i < points.Length && !found; i++)
                            if (points[i].Entity != Entity.Null && Manager.Exists(points[i].Entity) && Manager.HasComponent<FreezingComponent>(points[i].Entity))
                            {
                                var t = Manager.GetComponentObject<Transform>(part.Value);
                                at = t.TransformPoint((Vector3)points[i].LocalPosition) + t.TransformDirection((Vector3)points[i].LocalNormal) * Manager.GetComponentData<LeakComponent>(points[i].Entity).Length * 0.5f; found = true;
                            }
                    }
                else foreach (var cloud in All(ComponentType.ReadOnly<RadioactiveCloudComponent>(), ComponentType.ReadOnly<Transform>()).OrderBy(c => Manager.GetComponentObject<Transform>(c).position.x)) if (!found && !Manager.HasComponent<ElementalShutdownComponent>(cloud)) { at = Manager.GetComponentObject<Transform>(cloud).position; found = true; }
                if (!found) { say("STAND in " + what + ": there is none. RESULT SKIP"); continue; }
                yield return HazardTest.Settle();
                var icon = what == "a coolant leak" ? "CoolantProximity" : "Irradiated";
                HazardTest.Hud(); yield return HazardTest.Stay(body, start, 1); var away = HazardTest.Hud();
                HazardTest.Listen(); HazardTest.Hurt();
                var before = HazardTest.Health();
                yield return HazardTest.Stay(body, at, 5);
                HazardTest.Shot(what.Substring(2).Replace(' ', '-'));
                yield return HazardTest.Stay(body, at, 3);
                var lost = before - HazardTest.Health(); var hud = HazardTest.Hud();
                say("STAND in " + what + " at " + at.ToString("F1") + " for 8 s: hurt by " + HazardTest.Hurt() + "; lost " + N(lost) + " health, frozen " + Manager.HasComponent<FrozenComponent>(me) + ", irradiated " + Manager.HasComponent<IrradiatedComponent>(me) + ". RESULT " + (lost > 0 ? "PASS" : "FAIL"));
                say("ICON for " + what + ": away from it " + away + ", in it " + hud + ". RESULT " + (away.Contains(icon) ? "SKIP, it already showed away from it" : hud.Contains(icon) ? "PASS" : "FAIL"));
                body.position = start;
                yield return HazardTest.Settle();
            }
            // What a guest's game does with the news of a coolant tank's blast: nothing out of its reach, ice within it.
            foreach (var far in new[] { 6f, 2f })
            {
                yield return HazardTest.Settle();
                var before = HazardTest.Health(); var by = body.position + Vector3.up * far;
                Cold.Splash(new Blast { At = new Vec(by.x, by.y, by.z), Splash = Element.Cold, SplashReach = 4 }, body.position);
                var froze = false;
                for (var i = 0; i < 6; i++) { yield return Steps.Seconds(0.5f); froze |= Manager.HasComponent<FrozenComponent>(me); }
                say("BLAST of coolant reaching 4 m, " + N(far) + " m away: frozen " + froze + ", lost " + N(before - HazardTest.Health()) + " health. RESULT " + (froze == far < 4 ? "PASS" : "FAIL"));
            }
            yield return HazardTest.Settle();
            if (safe) BBI.Unity.Game.Player.SetGodMode(me, Manager, true);
        }

        // Brings a part's strength just under a share (0 to 1) of the most it can have, as a hit would.
        static void Weaken(Entity e, float share)
        {
            var strength = Manager.GetComponentData<ObjectIntegrityComponent>(e);
            var to = strength.ValueMin + (strength.ValueMax - strength.ValueMin) * Mathf.Max(0.005f, share - 0.005f);
            if (strength.Value <= to) return;
            VitalitySystem.TryModifyObjectIntegrity(e, new ModifyObjectIntegrity { DamageType = AssetTypeID<DamageTypeAsset>.None, Amount = to - strength.Value, ModType = VitalityData.ModType.Relative });
        }

        static List<KeyValuePair<ulong, Entity>> Doing(ElementalAction what)
        {
            return Named(ComponentType.ReadOnly<ElementalActionElement>()).Where(p => !Manager.HasComponent<DisableAuxiliaryElementalEffects>(p.Value) && !Manager.HasComponent<FrozenComponent>(p.Value)).Where(p => { var acts = Manager.GetBuffer<ElementalActionElement>(p.Value); for (var i = 0; i < acts.Length; i++) if (acts[i].Action == what && !(bool)acts[i].IsForReactorMeltdown) return Weakest(p.Value) != Entity.Null; return false; }).ToList();
        }

        // The part whose strength counts: the part itself, or one that is joined to it, as coolant cans have no strength of their own.
        static Entity Weakest(Entity e)
        {
            if (Manager.HasComponent<ObjectIntegrityComponent>(e)) return e;
            foreach (var other in All(ComponentType.ReadOnly<PartConnection>(), ComponentType.ReadOnly<ObjectIntegrityComponent>()))
            {
                var joined = Manager.GetBuffer<PartConnection>(other);
                for (var i = 0; i < joined.Length; i++) if (joined[i].Value == e) return other;
            }
            return Entity.Null;
        }

        static float Threshold(Entity e, ElementalAction what)
        {
            var acts = Manager.GetBuffer<ElementalActionElement>(e); var at = 0f;
            for (var i = 0; i < acts.Length; i++) if (acts[i].Action == what) at = Mathf.Max(at, acts[i].IntegrityPercent);
            return at;
        }

        static float Percent(Entity e) { var s = Manager.GetComponentData<ObjectIntegrityComponent>(e); return s.ValueMax <= s.ValueMin ? 0 : 100 * (s.Value - s.ValueMin) / (s.ValueMax - s.ValueMin); }

        public static IEnumerator Run(Coop coop, bool host, Action<string> say)
        {
            HazardTest.sRole = host ? "host" : "guest";
            BeamTest.Ready();
            Survey(say);
            sStrength.Clear(); Weigh();
            say("COLD start: " + Now());
            if (host)
            {
                yield return Look("before", 5, say);
                foreach (var what in new[] { ElementalAction.CreateLeak, ElementalAction.BecomeFreezing, ElementalAction.BecomeFrozen })
                {
                    var some = ShareTest.Spread(Doing(what).ToArray(), 5, 3);
                    foreach (var one in some) { say("BREAK " + what + " " + one.Key.ToString("x") + " " + Kind(one.Value) + " through " + Kind(Weakest(one.Value)) + " at " + N(Percent(Weakest(one.Value))) + "%"); Weaken(Weakest(one.Value), Threshold(one.Value, what)); }
                    if (some.Length > 0) yield return Look(what.ToString(), 15, say);
                }
                // Coolant tanks, by cutting the strength they have left.
                foreach (var one in Named(ComponentType.ReadOnly<ExplosiveComponent>()).Where(p => Manager.GetComponentData<ExplosiveComponent>(p.Value).ExplosiveType == ElementalType.Coolant && Manager.HasComponent<ObjectIntegrityComponent>(p.Value)).Take(1).ToArray())
                {
                    say("BREAK coolant tank " + one.Key.ToString("x") + " " + Kind(one.Value));
                    var strength = Manager.GetComponentData<ObjectIntegrityComponent>(one.Value);
                    VitalitySystem.TryModifyObjectIntegrity(one.Value, new ModifyObjectIntegrity { DamageType = AssetTypeID<DamageTypeAsset>.None, Amount = -strength.ValueMax * 2, ModType = VitalityData.ModType.Relative });
                    yield return Look("tank", 15, say);
                }
                var hot = Named(ComponentType.ReadOnly<RadioactiveComponent>()).Where(p => Manager.HasComponent<ObjectIntegrityComponent>(p.Value)).Take(2).ToArray();
                foreach (var one in hot)
                    foreach (var percent in new[] { 75f, 50f, 25f, 10f })
                    {
                        if (!Manager.Exists(one.Value) || !Manager.HasComponent<ObjectIntegrityComponent>(one.Value)) break;
                        say("BREAK radioactive " + one.Key.ToString("x") + " " + Kind(one.Value) + " to " + N(percent) + "%");
                        Weaken(one.Value, percent / 100);
                        yield return Look("radioactive " + N(percent), 6, say);
                    }
            }
            yield return Look("after", host ? 15 : 90, say);
            if (!host) { var differ = coop.Share.Cold.Differences(); say("COLD against the host: " + differ + "; " + coop.Share.Cold.Summary() + ". RESULT " + (System.Text.RegularExpressions.Regex.IsMatch(differ, "^0 of \\d+ frozen missing, 0 extra; 0 of \\d+ leaks missing, 0 extra; clouds (\\d+) of \\1; giving off cold (\\d+) of \\2$") ? "PASS" : "FAIL")); }
            yield return Stand(say);
        }
    }
}
