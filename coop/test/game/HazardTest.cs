// Test only. What hurts this player in a career shift with others: explosions, fire, electricity, radiation, knocks,
// and dying and coming back. Each is measured on this PC's own player; the stand-in plays the other side.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class HazardTest
    {
        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }

        internal static Entity Player()
        {
            var query = Manager.CreateEntityQuery(ComponentType.ReadOnly<PlayerTag>(), ComponentType.ReadOnly<HealthComponent>());
            using (var all = query.ToEntityArray(Unity.Collections.Allocator.TempJob)) return all.Length == 0 ? Entity.Null : all[0];
        }

        internal static float Health() { var me = Player(); return me == Entity.Null ? -1 : Manager.GetComponentData<HealthComponent>(me).Current; }
        static float Oxygen() { var me = Player(); return me == Entity.Null || !Manager.HasComponent<OxygenComponent>(me) ? -1 : Manager.GetComponentData<OxygenComponent>(me).Current; }

        // Back to full, so that each hazard starts alike. Test only.
        internal static float Suit() { var me = Player(); return me == Entity.Null || !Manager.HasComponent<SuitComponent>(me) ? -1 : Manager.GetComponentData<SuitComponent>(me).Current; }
        internal static void Kit() { var me = Player(); if (Suit() < 0) return; var suit = Manager.GetComponentData<SuitComponent>(me); suit.Current = suit.Max; Manager.SetComponentData(me, suit); }   // what a patch kit does
        // The game's broken glass before this player's eyes. And what an impact does to a suit, without the impact.
        static bool Glass() => Resources.FindObjectsOfTypeAll<Transform>().Any(t => t.name.StartsWith("FX_ShatteredGlass_Helmet") && t.gameObject.scene.IsValid() && t.gameObject.activeInHierarchy);
        static void Knock() { var me = Player(); if (me == Entity.Null) return; if (!Manager.HasComponent<ModifySuit>(me)) Manager.AddBuffer<ModifySuit>(me); var one = new ModifySuit(); one.Amount = -1; one.ModType = VitalityData.ModType.Relative; Manager.GetBuffer<ModifySuit>(me).Add(one); }
        // As the game puts on a kit: through its own lists.
        static void Med(float health) { var me = Player(); if (me == Entity.Null) return; if (!Manager.HasComponent<ModifyHealth>(me)) Manager.AddBuffer<ModifyHealth>(me); var one = new ModifyHealth(); one.Amount = health; one.ModType = VitalityData.ModType.Relative; Manager.GetBuffer<ModifyHealth>(me).Add(one); }
        static void Patch() { var me = Player(); if (me == Entity.Null) return; if (!Manager.HasComponent<ModifySuit>(me)) Manager.AddBuffer<ModifySuit>(me); var one = new ModifySuit(); one.Amount = 10; one.ModType = VitalityData.ModType.Relative; Manager.GetBuffer<ModifySuit>(me).Add(one); }
        static void Weak(float left) { var me = Player(); var health = Manager.GetComponentData<HealthComponent>(me); health.Current = left; Manager.SetComponentData(me, health); }
        static void Heal()
        {
            var me = Player();
            if (me == Entity.Null) return;
            Kit();
            var health = Manager.GetComponentData<HealthComponent>(me); health.Current = health.Max; Manager.SetComponentData(me, health);
            if (Manager.HasComponent<OxygenComponent>(me)) { var air = Manager.GetComponentData<OxygenComponent>(me); air.Current = air.Max; Manager.SetComponentData(me, air); }
        }
        // Fills the air when no more than this share of it is left. Gives what there was, or -1 when there was nothing to do.
        internal static float Breathe(float share)
        {
            var me = Player();
            if (me == Entity.Null || !Manager.HasComponent<OxygenComponent>(me)) return -1;
            var air = Manager.GetComponentData<OxygenComponent>(me); var had = air.Current;
            if (had > air.Max * share) return -1;
            air.Current = air.Max; Manager.SetComponentData(me, air);
            return had;
        }

        static readonly Type[] sStates = { typeof(BurningComponent), typeof(ElectrifiedComponent), typeof(IrradiatedComponent), typeof(FrozenComponent), typeof(Invulnerable), typeof(InvulnerableHealth), typeof(InvulnerableOxygen),
                                           typeof(FlammableDamageComponent), typeof(ElectrifiableDamageComponent), typeof(RadiationDamageComponent), typeof(FreezableDamageComponent), typeof(HealthEmpty) };
        static string States(Entity e)
        {
            if (e == Entity.Null) return "no player";
            var on = sStates.Where(t => Manager.HasComponent(e, ComponentType.ReadOnly(t))).Select(t => t.Name.Replace("Component", "")).ToArray();
            return on.Length == 0 ? "none" : string.Join(" ", on);
        }

        // Status effects the game starts or stops, by name.
        static readonly List<string> sEffects = new List<string>();
        static bool sPatched;
        static void OnEffect(StatusEffectEvent __0) { try { sEffects.Add(__0.Operation + " " + (__0.StatusEffect == null ? "?" : __0.StatusEffect.name)); } catch (Exception) { } }
        // Every time an explosion hurts this player on this PC.
        internal static void Listen() { if (!sPatched) { sPatched = true; new Harmony("local.shipcoop.hazardtest").Patch(AccessTools.Method(typeof(StatusEffectProcessor), "OnStatusEffect"), new HarmonyMethod(typeof(HazardTest), "OnEffect")); new Harmony("local.shipcoop.hazardtest2").Patch(AccessTools.Method(typeof(ExplosionSystem), "AddHealthChange"), new HarmonyMethod(typeof(HazardTest), "OnHurt")); new Harmony("local.shipcoop.hazardtest3").Patch(AccessTools.Method(typeof(ExplosionSystem), "DamagePlayer"), new HarmonyMethod(typeof(HazardTest), "OnBlastHits")); } }
        static readonly List<string> sHurt = new List<string>();
        static void OnHurt(Entity __0, float __3) { try { if (World.DefaultGameObjectInjectionWorld.EntityManager.HasComponent<PlayerTag>(__0)) sHurt.Add(__3.ToString("F1")); } catch (Exception) { } }
        static void OnBlastHits(ExplosiveDamageSettings __0) { sHurt.Add("blast " + __0.PlayerExplosionDamage.ToString("F1") + " within " + __0.PlayerDamageRadius.ToString("F1") + " m"); }
        internal static string Hurt() { var text = sHurt.Count == 0 ? "none" : string.Join(" ", sHurt.ToArray()); sHurt.Clear(); return text; }
        // What the mod made of it: the events since the last time.
        static readonly List<Hurt> sNoticed = new List<Hurt>(); static bool sHears;
        static void Hear() { if (!sHears) { sHears = true; Hurts.Listen(FeatureId.Harm, hurt => sNoticed.Add(hurt)); } sNoticed.Clear(); }
        // Right when one of them has this cause and a strength, is by the right player, is the death when there was one, and has a place when it should.
        static void Noticed(string what, Action<string> say, bool placed, bool byOther, bool deadly, params HurtCause[] right)
        {
            var fits = sNoticed.Where(h => right.Contains(h.Cause) && h.Strength > 0 && h.Deadly == deadly && (h.Placed || !placed) && h.By == (byOther ? Coop.Instance.OtherIds().FirstOrDefault() : ShipCoop.Hurt.Nobody)).ToArray();
            say("Noticed, " + what + ": " + (sNoticed.Count == 0 ? "nothing" : string.Join("; ", sNoticed.Take(8).Select(h => h + (h.With != 0 ? " with " + h.With.ToString("x") : "") + (h.Placed ? " placed" : "") + " by " + h.By).ToArray()) + (sNoticed.Count > 8 ? " and " + (sNoticed.Count - 8) + " more" : "")) + Verdict(fits.Length > 0));
            sNoticed.Clear();
        }
        static string Effects() { var text = sEffects.Count == 0 ? "none" : string.Join(", ", sEffects.Distinct().ToArray()); sEffects.Clear(); return text; }

        // The hazard icons on this player's HUD that are showing now.
        static readonly string[] sHudParts = { "m_BurningContainer", "m_FrozenContainer", "m_ElectrifiedContainer", "m_IrradiatedContainer", "m_FireProximityContainer", "m_CoolantProximityContainer", "m_ElectricityProximityContainer" };
        static IEnumerable<string> HudNow()
        {
            foreach (var ui in UnityEngine.Object.FindObjectsOfType<ElementalUIController>())
                foreach (var name in sHudParts)
                {
                    var shown = AccessTools.Field(typeof(ElementalUIController), name).GetValue(ui) as GameObject;
                    if (shown != null && shown.activeInHierarchy) yield return name.Substring(2).Replace("Container", "");
                }
        }
        static readonly HashSet<string> sHud = new HashSet<string>();
        static readonly HashSet<Element> sTold = new HashSet<Element>();   // what the others were told of this player
        static void LookAtHud() { foreach (var shown in HudNow()) sHud.Add(shown); sTold.Add(Suffering.Mine(out _).Element); }
        internal static string Hud() { var text = sHud.Count == 0 ? "none" : string.Join(" ", sHud.OrderBy(s => s).ToArray()); sHud.Clear(); return text; }

        // A picture of the screen, for a person to look at afterwards.
        internal static string sRole = "host";
        static string sShots;
        static string Picture(string what)   // without the .png
        {
            if (sShots == null) { sShots = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "ShipCoop" + System.IO.Path.DirectorySeparatorChar + "shots"); System.IO.Directory.CreateDirectory(sShots); }
            return System.IO.Path.Combine(sShots, sRole + "-" + what.ToLowerInvariant());
        }
        internal static void Shot(string what)
        {
            try
            {
                ScreenCapture.CaptureScreenshot(Picture(what) + ".png");
            }
            catch (Exception) { }
        }

        // Full health, and nothing left over from the hazard before still landing on it.
        internal static IEnumerator Settle() { Undo("RemoveBurningComponent", Player()); Undo("RemoveElectrifiedComponent", Player()); Heal(); yield return Steps.Seconds(2); Heal(); yield return null; }   // nothing left burning from the step before

        // Keeps this player still at a place for a while, as the hazard works on them, and notes the hazard icons that show meanwhile.
        internal static IEnumerator Stay(Rigidbody body, Vector3 at, float seconds)
        {
            for (var until = Time.time + seconds; Time.time < until; )
            {
                body.position = at; body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                LookAtHud();
                yield return new WaitForFixedUpdate();
            }
        }

        // A free place next to a part, or null.
        static Vector3? Beside(StructurePart part, float gap)
        {
            var collider = part.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).OrderByDescending(c => c.bounds.size.sqrMagnitude).FirstOrDefault();
            if (collider == null) return null;
            var bounds = collider.bounds;
            foreach (var way in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var at = bounds.ClosestPoint(bounds.center + way * 100) + way * gap;
                if (!Physics.CheckSphere(at, 0.6f, ~0, QueryTriggerInteraction.Ignore)) return at;
            }
            return null;
        }

        // The nearest part that has the component, and a place next to it.
        static StructurePart Find(Type kind, Vector3 near, float gap, out Vector3 at)
        {
            at = Vector3.zero;
            foreach (var part in Cutting.All().Select(p => p.Value).Where(p => EntityBlueprintComponent.IsValid(p.EntityBlueprintComponent) && (kind == null || Manager.HasComponent(p.Entity, ComponentType.ReadOnly(kind)))).OrderBy(p => Vector3.Distance(p.transform.position, near)).Take(30))
            {
                var spot = Beside(part, gap);
                if (spot.HasValue) { at = spot.Value; return part; }
            }
            return null;
        }

        static ElementalSystemBase sElements;
        static ElementalSystemBase Elements
        {
            get
            {
                if (sElements != null) return sElements;
                var world = World.DefaultGameObjectInjectionWorld;
                for (var i = 0; i < world.Systems.Count && sElements == null; i++) sElements = world.Systems[i] as BurningDamageSystem;
                return sElements;
            }
        }
        // What the game itself calls to freeze a part, to light it and so on (AddFrozenComponent).
        internal static void Do(string name, Entity e) { using (var commands = new EntityCommandBuffer(Unity.Collections.Allocator.TempJob)) { AccessTools.Method(typeof(ElementalSystemBase), name, new[] { typeof(Entity), typeof(Entity), typeof(EntityCommandBuffer) }).Invoke(Elements, new object[] { e, Entity.Null, commands }); commands.Playback(Manager); } }
        internal static void Undo(string name, Entity e) { try { using (var commands = new EntityCommandBuffer(Unity.Collections.Allocator.TempJob)) { AccessTools.Method(typeof(ElementalSystemBase), name, new[] { typeof(Entity), typeof(EntityCommandBuffer) }).Invoke(Elements, new object[] { e, commands }); commands.Playback(Manager); } } catch (Exception) { } }

        // What comes out of this tank when it bursts goes further than that. In meters, from its skin.
        static bool Reaches(StructurePart part, float far) { var tank = Manager.GetComponentData<ExplosiveComponent>(part.Entity); return tank.ElementalBounds > far && tank.ElementalStrength > 0; }

        // All parts that have the component, nearest first, each with a place next to it. What can explode only when that is asked for: then those whose cold or heat comes past that place, and coolant before anything else.
        static List<KeyValuePair<StructurePart, Vector3>> Candidates(Type kind, Vector3 near, float gap, int most)
        {
            var found = new List<KeyValuePair<StructurePart, Vector3>>();
            foreach (var part in Cutting.All().Select(p => p.Value).Where(p => EntityBlueprintComponent.IsValid(p.EntityBlueprintComponent) && Manager.HasComponent(p.Entity, ComponentType.ReadOnly(kind)) && Manager.HasComponent<ExplosiveComponent>(p.Entity) == (kind == typeof(ExplosiveComponent)) && (kind != typeof(ExplosiveComponent) || Reaches(p, gap + 0.2f)))
                .OrderBy(p => kind == typeof(ExplosiveComponent) && Manager.GetComponentData<ExplosiveComponent>(p.Entity).ExplosiveType != ElementalType.Coolant).ThenBy(p => Vector3.Distance(p.transform.position, near)).Take(40))
            {
                var spot = Beside(part, gap);
                if (spot.HasValue) found.Add(new KeyValuePair<StructurePart, Vector3>(part, spot.Value));
                if (found.Count >= most) break;
            }
            return found;
        }

        // One elemental hazard: set a part going next to the player and see what it does to them. Not every part passes it on,
        // so up to five parts are tried. byHost: the host says that the part goes, or none any more when it is null. Then two parts are enough.
        static IEnumerator Element(string what, Type kind, string add, string remove, Type onPlayer, string icon, bool onPart, Rigidbody body, Action<string> say, Action<StructurePart> byHost = null)
        {
            var parts = Candidates(kind, body.position, 0.8f, byHost == null ? 5 : 2);
            if (parts.Count == 0) { say(what + ": no such part in this ship" + (byHost == null ? "" : " that a host could have giving it off: not tested as a guest") + ". RESULT SKIP"); yield break; }
            var tried = new List<string>();
            foreach (var one in parts)
            {
                var part = one.Key; var at = one.Value;
                if (part == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) continue;   // gone meanwhile
                var name = part.name;
                yield return Settle(); Effects(); Hurt(); Hear();
                var before = Health(); var air = Oxygen();
                try
                {
                    if (byHost != null) byHost(part);
                    else using (var commands = new EntityCommandBuffer(Unity.Collections.Allocator.TempJob))
                    {
                        AccessTools.Method(typeof(ElementalSystemBase), add, new[] { typeof(Entity), typeof(Entity), typeof(EntityCommandBuffer) }).Invoke(Elements, new object[] { onPart ? part.Entity : Player(), Entity.Null, commands });
                        commands.Playback(Manager);
                    }
                }
                catch (Exception e) { say(what + ": couldn't start it: " + e.GetBaseException().ToString().Replace("\n", " | ") + ". RESULT FAIL"); yield break; }
                var caught = false; var lowest = before; Hud(); var shot = false;
                for (var until = Time.time + 8; Time.time < until; )
                {
                    body.position = at; body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                    caught |= Manager.HasComponent(Player(), ComponentType.ReadOnly(onPlayer));
                    lowest = Mathf.Min(lowest, Health());
                    LookAtHud();
                    if (!shot && Time.time > until - 4) { shot = true; Shot(what); }
                    yield return new WaitForFixedUpdate();
                }
                var hud = Hud();
                var states = States(Player());
                if (byHost != null) byHost(null); else Undo(remove, part.Entity);
                Undo(remove, Player());
                body.position = at + Vector3.up * 6;
                yield return Steps.Seconds(1);
                if (!caught && tried.Count < parts.Count - 1) { tried.Add(name); continue; }
                say(what + (onPart ? " next to " : " on the player, by ") + name + (byHost == null ? "" : ", by the host's word") + (tried.Count > 0 ? " (didn't pass it on: " + string.Join(", ", tried.ToArray()) + ")" : "") + ": the player caught it " + caught + ", health " + before.ToString("F0") + " down to " + lowest.ToString("F0") +
                    ", oxygen " + air.ToString("F0") + " to " + Oxygen().ToString("F0") + ", player then: " + states + ", effects: " + Effects() + Verdict(caught && lowest < before));
                say(what + " on the HUD: " + hud + Verdict(hud.Contains(icon)));
                Noticed(what, say, false, false, false, what == "Fire" ? HurtCause.Fire : what == "Cold" ? HurtCause.Cold : HurtCause.Current);
                yield break;
            }
        }

        // Parts of the ship that burn or are live: this player goes next to one and must catch it and be hurt, whoever lit it.
        // Hosting, the part is kept going (light). Free Play makes players safe, so that is off meanwhile.
        public static IEnumerator Touch(bool host, Action<Entity, ElementalType> light, Action<string> say)
        {
            var body = BeamTest.Body(); var start = body.position;
            var safe = Manager.HasComponent<Invulnerable>(Player());
            if (safe) BBI.Unity.Game.Player.SetGodMode(Player(), Manager, false);
            if (light != null) yield return Touch("A burning part left alone", typeof(BurningComponent), ElementalType.Fire, null, host, body, say);   // as a guest has it
            yield return Touch("A burning part", typeof(BurningComponent), ElementalType.Fire, light, host, body, say);
            yield return Settle();
            // Fires near by must not count as the current's doing, so meanwhile this player can't burn.
            var burns = Has<FlammableComponent>(); var how = burns ? Manager.GetComponentData<FlammableComponent>(Player()) : new FlammableComponent();
            if (burns) Manager.RemoveComponent<FlammableComponent>(Player());
            yield return Touch("A live part", typeof(ElectrifiedComponent), ElementalType.Electricity, light, host, body, say);
            if (burns) { how.CurrentTime = 0; Manager.AddComponentData(Player(), how); }
            yield return Settle();
            if (safe) BBI.Unity.Game.Player.SetGodMode(Player(), Manager, true);
            body.position = start; body.velocity = Vector3.zero;
        }

        static IEnumerator Touch(string what, Type kind, ElementalType type, Action<Entity, ElementalType> light, bool host, Rigidbody body, Action<string> say)
        {
            var tried = new HashSet<Entity>(); var names = new List<string>();
            var who = what + " hurts the " + (host ? "host" : "guest") + ": ";
            yield return Settle(); Hud();
            for (var end = Time.time + 60; Time.time < end; )
            {
                var next = Candidates(kind, body.position, 0.7f, 12).FirstOrDefault(c => !tried.Contains(c.Key.Entity));
                if (next.Key == null) { yield return Steps.Seconds(0.5f); continue; }
                var part = next.Key.Entity; tried.Add(part);
                // Up against it: a fire reaches only 0.1 to 0.2 m beyond the part.
                var at = next.Value;
                var solid = next.Key.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).OrderByDescending(c => c.bounds.size.sqrMagnitude).FirstOrDefault();
                if (solid != null) { var edge = solid.bounds.ClosestPoint(at); at = edge + (at - edge).normalized * 0.3f; }
                var away = at - next.Key.transform.position;   // a loose part drifts, so this player goes along
                Heal();
                var before = Health(); var lowest = before; var caught = -1f; var start = Time.time; var name = next.Key.name; var lit = 0f; var heat = 0f;
                while (Time.time - start < 12 && !(caught >= 0 && lowest < before) && Manager.Exists(part) && Manager.HasComponent(part, ComponentType.ReadOnly(kind)))
                {
                    if (next.Key != null) at = next.Key.transform.position + away;
                    body.position = at; body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                    if (Manager.HasComponent<FlammableComponent>(Player())) heat = Mathf.Max(heat, Manager.GetComponentData<FlammableComponent>(Player()).CurrentTime);
                    if (caught < 0 && Manager.HasComponent(Player(), ComponentType.ReadOnly(kind))) caught = Time.time - start;
                    lowest = Mathf.Min(lowest, Health());
                    LookAtHud();
                    if (light != null && Time.time > lit) { lit = Time.time + 0.5f; light(part, type); }
                    yield return new WaitForFixedUpdate();
                }
                names.Add(name + " " + (Time.time - start).ToString("F1") + " s");
                if (type == ElementalType.Fire)
                {
                    var text = "gone";
                    if (Manager.Exists(part) && Manager.HasComponent<BurningComponent>(part)) { var b = Manager.GetComponentData<BurningComponent>(part); text = "strength " + b.Strength + ", bounds " + b.Bounds + ", radius " + (bool)b.IsRadius + ", time " + b.CurrentTime.ToString("F1") + " of " + b.ExtinguishTime + (Manager.HasComponent<BurnsOutComponent>(part) ? ", burns out" : "") + (Manager.HasComponent<FlammableComponent>(part) ? "" : ", not flammable"); }
                    var me = Player(); var mine = "not flammable";
                    if (Manager.HasComponent<FlammableComponent>(me)) { var f = Manager.GetComponentData<FlammableComponent>(me); mine = "heat at most " + heat.ToString("F2") + " of " + f.IgnitionTime; }
                    say("BURN " + name + ": " + text + "; player " + mine + ", " + (next.Key == null ? "?" : Vector3.Distance(next.Key.transform.position, at).ToString("F2")) + " m away; " + States(me));
                }
                if (caught < 0 || lowest >= before) continue;   // too far from it, or it went out
                say(who + "next to " + name + " they caught it after " + caught.ToString("F1") + " s, health " + before.ToString("F0") + " down to " + lowest.ToString("F1") + ", on the HUD: " + Hud() + Verdict(true));
                yield break;
            }
            say(who + (tried.Count == 0 ? "none to get next to. RESULT SKIP" : "not by any of " + string.Join(", ", names.ToArray()) + ", on the HUD: " + Hud() + ". RESULT FAIL"));
        }

        // Another player's cutter: the stand-in fires at this player's middle, or just past them, and each must hurt or not. What a hole, a lost arm and a cut
        // through the trunk cost is in docs\design\damage-and-death.md; how they look is in LivingTest.
        public static bool Harming;   // only while this runs do the stand-in's beams hurt (it waves its cutter about otherwise)
        internal static void Order(Coop coop, int order, Vector3 at, float aside) { coop.Session.Send(Msg.Mark, new Mark { Visit = coop.Visit, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(at.x, at.y, at.z), Normal = new Vec(order, aside, 0) } }.ToBytes()); }

        static bool Has<T>() { var me = Player(); return me != Entity.Null && Manager.HasComponent(me, ComponentType.ReadOnly<T>()); }

        static Vector3 sOpen, sMiddle; static Rigidbody sBody;
        static void Hold() { if (GameSession.CurrentGameState == GameSession.GameState.Gameplay) { sBody.position = sOpen; sBody.velocity = Vector3.zero; sBody.angularVelocity = Vector3.zero; } LookAtHud(); }
        // In the open, whole, with nothing open, and no longer safe after a death.
        static IEnumerator Stand()
        {
            yield return Settle(); yield return Unsafe(); Hud();
            Hold(); yield return new WaitForFixedUpdate();
            yield return null; yield return null;   // the view follows the body a frame later
            var eyes = LynxCameraController.MainCameraTransform; sMiddle = eyes.position - eyes.up * 0.5f; Hear();
        }
        // Until that is so, or for so long. The player stays where they are.
        static IEnumerator Until(float seconds, Func<bool> done) { for (var until = Time.time + seconds; Time.time < until && !done(); ) { Hold(); yield return new WaitForFixedUpdate(); } }
        // The stand-in's shots, until one has counted.
        static IEnumerator Shots(Coop coop, int order, float aside, float seconds, Func<bool> done)
        {
            Order(coop, order, sMiddle, aside); yield return Steps.Seconds(0.3f);   // its earlier waving about is over
            Harming = true; yield return Until(seconds, done); Harming = false;
            Order(coop, 0, sMiddle, 0);
        }

        static int Bodies(Coop coop) => coop.Dead.All.Count(d => !d.Limb && d.Player == coop.MyNumber);
        // A kit before the air is gone keeps what is left of it: nobody chokes, nothing more is lost, and they still live when all of it would have been gone.
        static IEnumerator InTime(Coop coop, Action<string> say)
        {
            yield return Stand(); int stings = Harm.Stings, kits = OwnWounds.Kits, deaths = GameSession.NumDeaths; float before = Health(), suit = Suit(), air = Oxygen(), lasts = Dials.Wounds.AirLasts;
            yield return Shots(coop, 5, 0, 8, () => Harm.Stings > stings); yield return Until(0.2f, () => false); var asked = coop.TellingOf("PATCH KIT NEEDED");
            yield return Until(lasts * 0.5f, () => false); float worn = Suit(), left = Oxygen(), share = OwnWounds.Suit.Air.Left, health = Health(); var glass = Glass(); var near = Dying.Now; Shot("Torn");
            Patch(); yield return Until(1, () => OwnWounds.Kits > kits); var closed = !OwnWounds.Mine.Open; var kept = Oxygen(); yield return Until(3, () => false); var hits = Harm.Stings - stings; var soon = Oxygen();
            yield return Until(lasts * 0.5f, () => false); var lives = GameSession.NumDeaths == deaths && Oxygen() > 0 && Dying.Now.Breathless < 0.1f;
            say("A kit in time: hits " + hits + ", asked for it " + asked + ", health " + before.ToString("F0") + " then " + health.ToString("F1") + "; after half of the " + lasts.ToString("F1") + " s suit " + suit + " then " + worn + ", oxygen " + air.ToString("F1") + " then " + left.ToString("F1") + ", where " + share.ToString("F2") + " of the leaking air was left, breath " + near.Breathless.ToString("F2") + ", glass broken " + glass +
                ". The kit closed it " + closed + ": suit " + Suit() + ", oxygen " + kept.ToString("F1") + ", and three seconds later " + soon.ToString("F1") + ". When all of it would have been gone: lives " + lives + ", oxygen " + Oxygen().ToString("F1") + ", health " + Health().ToString("F1") +
                Verdict(hits > 0 && asked && health <= before - 24 && health > before - 25 * hits - 1 && worn > 0 && worn < suit && Mathf.Abs(share - 0.5f) < 0.06f && Mathf.Abs(left / air - share) < 0.05f && near.Breathless < 0.1f && !glass && closed && Suit() == suit && kept > left - 2 && soon > kept - 5 && lives && Health() > health - 0.5f));
        }

        // A hole: 25 health at once, and the suit empties together with the air that shoots out. Then the choking begins. A kit closes it, and nothing more is lost.
        static IEnumerator Hole(Coop coop, Action<string> say)
        {
            yield return Stand(); int stings = Harm.Stings, kits = OwnWounds.Kits, held = OwnVisor.Held; float before = Health(), suit = Suit(), air = Oxygen(), lasts = Dials.Wounds.AirLasts; var glassBefore = Glass();
            yield return Shots(coop, 5, 0, 8, () => Harm.Stings > stings); var torn = Time.time;
            yield return Until(lasts + 3, () => Oxygen() <= 0); float ran = Time.time - torn, hole = before - Health(), empty = Suit(), early = Dying.Now.Breathless; Shot("Hole"); yield return Until(0.1f, () => false); var puffs = Gusts.Blown;
            yield return Until(2, () => false); puffs = Gusts.Blown - puffs; float choked = Health(), noAir = Oxygen(); int holes = OwnWounds.Mine.Holes; var glassHole = Glass(); var near = Dying.Now; held = OwnVisor.Held - held;
            Knock(); yield return Until(1, Glass); var glassKnock = Glass(); Shot("Hole-knock");
            int meds = ShipCoop.Kits.Meds, patches = ShipCoop.Kits.Patches; Med(10); yield return Until(0.5f, () => false); bool warned = coop.TellingOf("SUIT STILL OPEN"), stillOpen = OwnWounds.Mine.Open; meds = ShipCoop.Kits.Meds - meds;
            Patch(); yield return Until(1, () => OwnWounds.Kits > kits); var closed = !OwnWounds.Mine.Open; patches = ShipCoop.Kits.Patches - patches; Heal(); yield return Until(0.5f, () => false); var healed = Health(); yield return Until(2, () => false);
            say("Stinger through the player: hits " + (Harm.Stings - stings) + ", health -" + hole.ToString("F1") + " until the air was gone after " + ran.ToString("F1") + " s of " + lasts.ToString("F1") + ", with a breath of " + early.ToString("F2") + " by then, and " + choked.ToString("F1") + " two seconds later, with " + puffs + " puffs of air in them, suit " + suit + " then " + empty + ", oxygen " + air.ToString("F0") + " then " + noAir.ToString("F0") + ", holes " + holes + ". After a kit closed " + closed + ", health " + healed.ToString("F0") + " and two seconds later " + Health().ToString("F0") +
                Verdict(Harm.Stings > stings && Mathf.Abs(ran - lasts) < 0.7f && early < 0.1f && puffs == 0 && hole >= 24 && hole < 25 * (Harm.Stings - stings) + 6 && empty == 0 && choked < before - hole - 2 && holes > 0 && closed && Health() >= healed - 0.5f));
            say("Kits: a med kit noticed " + meds + " time(s), and told that the suit is still open " + warned + ", which it was " + stillOpen + "; then a patch kit noticed " + patches + " time(s), and the wounds closed " + closed + Verdict(meds == 1 && warned && stillOpen && patches == 1 && closed));
            say("The visor after that hole: broken before " + glassBefore + ", with the hole " + glassHole + ", held back in " + held + " looks of the game, after a knock on the empty suit " + glassKnock + ", after the kit " + Glass() + Verdict(!glassBefore && !glassHole && held > 0 && glassKnock && !Glass()));
            say("How near death was: " + near.Of + ", " + near.Near.ToString("F2") + ", " + near.Left.ToString("F1") + " s left, breath " + near.Breathless.ToString("F2") + "; after the kit " + Dying.Now.Of + ", " + Dying.Now.Near.ToString("F2") + Verdict(near.Of == DyingOf.Air && Mathf.Abs(near.Near - (1 - choked / 100)) < 0.05f && Mathf.Abs(near.Left - choked / OpenWounds.Choking) < 1 && near.Breathless > 0.3f && Dying.Now.Of != DyingOf.Air && Dying.Now.Near < 0.05f));
            Noticed("a hole", say, false, true, false, HurtCause.Stinger);
        }

        // The tool arm, by a claim of the stand-in's that this PC judges: what a stump costs, the tool that goes with it, a kit, and it stays off.
        static IEnumerator Stump(Coop coop, Action<string> say)
        {
            yield return Stand(); var tools = UnityEngine.Object.FindObjectOfType<EquipmentController>(); var other = coop.Visible().FirstOrDefault(); int cuts = Harm.Cuts, kits = OwnWounds.Kits;
            AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(tools, new object[] { EquipmentController.Equipment.CuttingTool }); yield return Until(1.5f, () => false); var had = tools.CurrentEquipment; var before = Health();
            Order(coop, 5, sMiddle, 0.45f); yield return Until(0.7f, () => false); Order(coop, 0, sMiddle, 0);   // it has to hold a cutter
            Harming = true; Hitting.Judge(other, LivingTest.Claim(coop, coop.MyNumber, HitDoes.Limb, Bones.RightElbow, 201)); yield return Until(3, () => Harm.Cuts > cuts); Harming = false;
            var second = Time.time; var at = Health(); yield return Until(4, () => false); var only = (at - Health()) / (Time.time - second); Shot("Stump");   // it bleeds from the first moment, and nobody chokes yet
            yield return Until(Dials.Wounds.AirLasts + 3, () => Oxygen() <= 0); Weak(before); second = Time.time; at = Health(); yield return Until(4, () => false); var rate = (at - Health()) / (Time.time - second);
            var holds = tools.CurrentEquipment; AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(tools, new object[] { EquipmentController.Equipment.GrappleHook }); yield return Until(0.5f, () => false); var drawn = tools.CurrentEquipment;
            Med(10); yield return Until(0.5f, () => false); bool dry = OwnWounds.Mine.Bleeds == 0, unclosed = OwnWounds.Mine.Open; var then = Health(); second = Time.time; yield return Until(2, () => false); var slower = (then - Health()) / (Time.time - second);
            say("A med kit on the stump: bleeds no more " + dry + ", still open " + unclosed + ", health -" + slower.ToString("F1") + " a second from now on, as only the choking goes on" + Verdict(dry && unclosed && slower > 1.5f && slower < 3.5f));
            Kit(); yield return Until(1, () => OwnWounds.Kits > kits); Heal(); yield return Until(0.5f, () => false); var healed = Health(); yield return Until(2, () => false);
            var lost = OwnWounds.Mine.Lost(OpenWounds.ToolArm);
            say("Tool arm off: counted " + (Harm.Cuts > cuts) + ", health " + before.ToString("F0") + ", then -" + only.ToString("F1") + " a second while the air leaked, and -" + rate.ToString("F1") + " once it was gone, suit " + Suit() + ", tool " + had + " then " + holds + ", and after drawing another " + drawn + ". After a kit open " + OwnWounds.Mine.Open + ", health " + healed.ToString("F0") + " and two seconds later " + Health().ToString("F0") + ", the arm still off " + lost +
                Verdict(Harm.Cuts > cuts && only > 3 && only < 5 && rate > 5.5f && rate < 7.5f && holds == EquipmentController.Equipment.None && drawn == EquipmentController.Equipment.None && !OwnWounds.Mine.Open && Health() >= healed - 0.5f && lost));
            yield return Pressed(coop, say); yield return LastHand(coop, other, say);
        }

        // Without the tool arm each press of a tool's key is answered, once, and a key that was down before that isn't a press.
        static IEnumerator Pressed(Coop coop, Action<string> say)
        {
            var answered = LostArms.Answered; Harm.TestFocus = true; LostArms.TestDown = false; yield return Steps.Seconds(0.2f);
            for (var i = 0; i < 2; i++) { LostArms.TestDown = true; yield return Steps.Seconds(0.3f); LostArms.TestDown = false; yield return Steps.Seconds(0.2f); }
            var told = coop.Telling("TOOL ARM LOST"); answered = LostArms.Answered - answered;
            say("Two presses of a tool's key without the arm: answered " + answered + ", on the screen " + told + Verdict(answered == 2 && told));
            // What is clicked in our menu isn't meant for the tool. The button that closes it is still down for a moment after that.
            answered = LostArms.Answered; coop.PanelOpen = true; yield return Steps.Seconds(0.5f); var off = Controls.AreOff;
            for (var i = 0; i < 2; i++) { LostArms.TestDown = true; yield return Steps.Seconds(0.3f); if (i == 1) break; LostArms.TestDown = false; yield return Steps.Seconds(0.2f); }
            coop.PanelOpen = false; yield return Steps.Seconds(0.5f); var clicked = LostArms.Answered - answered;
            LostArms.TestDown = false; yield return Steps.Seconds(0.2f); LostArms.TestDown = true; yield return Steps.Seconds(0.3f); var after = LostArms.Answered - answered; LostArms.TestDown = null; Harm.TestFocus = null;
            say("Two clicks in our menu without the arm: the controls are off " + off + ", answered " + clicked + ", and with the next press after it " + after + Verdict(off && clicked == 0 && after == 1));
        }

        // The other hand goes too, at the kiosk, which stays open. Both arms can be bought there, and whoever cut them off pays. A leg that a blast took goes on this player's own bill. Then, with no hand again: the key that presses
        // buttons is dead in the open, and works at the kiosk. The arms stay off, as the next death has to bring them back.
        static IEnumerator LastHand(Coop coop, int other, Action<string> say)
        {
            var shop = Resources.FindObjectsOfTypeAll<VendingMachineUIController>().FirstOrDefault(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled); if (shop == null) { say("The last hand at the kiosk: none here. RESULT SKIP"); yield break; }
            var cuts = Harm.Cuts; Harm.TestFocus = true; shop.Activate(); yield return Until(2, () => GameSession.CurrentGameState == GameSession.GameState.NIS); var there = GameSession.CurrentGameState;
            yield return CutOff(coop, other, Bones.LeftElbow, 202); yield return Until(3, () => LimbShop.Line != null); yield return Steps.Seconds(0.5f);
            var none = Harm.Cuts > cuts && OwnWounds.Mine.Lost(OpenWounds.ToolArm) && OwnWounds.Mine.Lost(OpenWounds.OtherArm); var open = shop.IsVendingMachineUIControllerActive; var state = GameSession.CurrentGameState;
            say("The last hand goes at the kiosk: state " + there + ", no hand left " + none + ", it stays open " + open + ", state then " + state + ", a line for a new limb " + (LimbShop.Line != null) + Verdict(there == GameSession.GameState.NIS && none && open && state == there && LimbShop.Line != null));

            double had = CareerTest.Credits; int sold = LimbShop.Sold, paid = LimbShop.Paid, price = Mathf.RoundToInt(Dials.Wounds.NewLimb), leg = Bones.Limb(Bones.LeftKnee); Kit(); Heal(); yield return Steps.Seconds(0.3f);
            Func<string, bool> ends = name => coop.Own.Body != null && coop.Own.Body.Root.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterial != null && r.sharedMaterial.name == name);
            yield return Buy(shop, "NewLimb"); var first = sLine; var tool = !OwnWounds.Mine.Lost(OpenWounds.ToolArm); var told = coop.Telling(NewLimbs.Bought(OpenWounds.ToolArm, price, coop.NameOf(other)));
            yield return Until(3, () => ends("ShipCoop cap")); var capped = ends("ShipCoop cap") && !ends("ShipCoop flesh");   // the other stump was closed by the kit, and is made anew on the whole figure
            yield return Buy(shop, null); var second = sLine; var both = !OwnWounds.Mine.Lost(OpenWounds.OtherArm); yield return Until(1, () => LimbShop.Line == null); var gone = LimbShop.Line == null; yield return Until(1, () => !ends("ShipCoop cap")); var clean = !ends("ShipCoop cap"); var took = had - CareerTest.Credits;
            say("Both arms from the kiosk: \"" + first + "\" is back " + tool + " and the other stump still closed " + capped + ", \"" + second + "\" is back " + both + " and no stump left " + clean + ", the line is gone then " + gone + ", sold " + (LimbShop.Sold - sold) + ", told who pays " + told + ", this player paid $" + (LimbShop.Paid - paid) + " and has $" + took.ToString("F0") + " less" +
                Verdict(first == "NEW TOOL ARM" && second == "NEW ARM" && tool && both && capped && clean && gone && LimbShop.Sold == sold + 2 && told && LimbShop.Paid == paid && Math.Abs(took) < Rounded));

            had = CareerTest.Credits; var blast = LivingTest.Claim(coop, coop.MyNumber, HitDoes.Limb, Bones.LeftKnee, 203); blast.Tool = HitTool.Blast;
            cuts = Harm.Cuts; Harming = true; Hitting.Judge(coop.MyNumber, blast); yield return Until(3, () => Harm.Cuts > cuts); Harming = false; yield return Until(3, () => LimbShop.Line != null); var off = OwnWounds.Mine.Lost(leg); Kit(); Heal(); yield return Steps.Seconds(0.3f); yield return Buy(shop, null); took = had - CareerTest.Credits;
            say("A leg that a blast took: off " + off + ", \"" + sLine + "\" is back " + !OwnWounds.Mine.Lost(leg) + ", this player paid $" + (LimbShop.Paid - paid) + " and has $" + took.ToString("F0") + " less" + Verdict(off && sLine == "NEW LEG" && !OwnWounds.Mine.Lost(leg) && LimbShop.Paid == paid + price && Math.Abs(took - price) < Rounded));
            shop.Deactivate(); Main.EventSystem.Post(GameStateChangedEvent.GetEvent(GameSession.GameState.Gameplay)); yield return Until(2, () => GameSession.CurrentGameState == GameSession.GameState.Gameplay);

            cuts = Harm.Cuts; yield return CutOff(coop, other, Bones.RightElbow, 204); yield return CutOff(coop, other, Bones.LeftElbow, 205); Kit(); Heal(); yield return Steps.Seconds(0.5f); none = Harm.Cuts >= cuts + 2 && OwnWounds.Mine.Lost(OpenWounds.ToolArm) && OwnWounds.Mine.Lost(OpenWounds.OtherArm);
            var dead = Blocked; var buttons = Resources.FindObjectsOfTypeAll<InteractableObject>().Where(b => b.gameObject.scene.IsValid() && b.gameObject.activeInHierarchy).ToArray(); var kiosks = buttons.Where(LostArms.IsKiosk).ToArray(); var button = kiosks.FirstOrDefault(b => b.transform.parent == shop.transform.parent || shop.transform.IsChildOf(b.transform.parent));
            bool seen = false, opened = false; var was = sBody.position; int looks = 0, lost = 0;
            if (button != null)
            {
                var collider = button.GetComponentInChildren<Collider>(); var at = collider == null ? button.transform.position : collider.bounds.center; var face = button.transform;
                // In front of it first, where a player stands. Pressed against its narrow side, physics pushed the player out again with every step, and the look left the button: the game then waits until the key is let go.
                const float Away = 1.1f;   // from the button to the eyes, in metres. The game reaches 1.25
                foreach (var way in new[] { face.right, -face.right, -face.forward, face.forward, face.up, -face.up }) { for (var end = Time.time + 0.6f; Time.time < end && !seen; ) { BeamTest.Aim(sBody, at + way * Away, at); yield return null; seen = LostArms.AtKiosk(); } if (seen) { was = at + way * Away; break; } }
                for (var end = Time.time + 0.3f; Time.time < end; ) { BeamTest.Aim(sBody, was, at); yield return null; }
                if (seen && !Blocked) { BeamTest.Ready(); BeamTest.Press((int)GameplayActions.GameplayActionSet.Interact); for (var end = Time.time + 2; Time.time < end && !shop.IsVendingMachineUIControllerActive; ) { BeamTest.Aim(sBody, was, at); yield return null; looks++; if (!shop.IsVendingMachineUIControllerActive && !LostArms.AtKiosk()) lost++; } BeamTest.Release(); }   // a test's press goes around the game's block, so that is asked for
                opened = shop.IsVendingMachineUIControllerActive; Shot("NoHands"); yield return Steps.Seconds(0.5f);
                if (opened) yield return ByKeys(coop, other, shop, was, at, say);
            }
            shop.Deactivate(); Main.EventSystem.Post(GameStateChangedEvent.GetEvent(GameSession.GameState.Gameplay)); yield return Until(2, () => GameSession.CurrentGameState == GameSession.GameState.Gameplay); Kit(); Heal(); Harm.TestFocus = null;
            say("Without hands: both new arms came off " + none + ", the key for buttons is dead in the open " + dead + ", " + kiosks.Length + " of " + buttons.Length + " buttons here are a kiosk's, seen " + seen + ", and its key opens it " + opened + " (the look left the button in " + lost + " of " + looks + " frames while it was held)" + Verdict(none && dead && kiosks.Length >= 1 && kiosks.Length < buttons.Length && seen && opened));
        }

        // Still without a hand, and with real keys: down the list to the new limb and out again with a gamepad, in again and down and buying it with the keyboard. Then the tool arm goes once more, as the next death has to bring it back.
        static IEnumerator ByKeys(Coop coop, int other, VendingMachineUIController shop, Vector3 from, Vector3 at, Action<string> say)
        {
            const NISActions.NISActionSet Down = NISActions.NISActionSet.NavigateDown, Yes = NISActions.NISActionSet.Confirm, Out = NISActions.NISActionSet.Decline; const GameplayActions.GameplayActionSet Use = GameplayActions.GameplayActionSet.Interact;
            Func<bool> there = () => LimbShop.Line != null && LimbShop.Line.IsSelected; Func<bool> shut = () => !shop.IsVendingMachineUIControllerActive && GameSession.CurrentGameState == GameSession.GameState.Gameplay;
            RealKeys.Focus(true); yield return Until(1, () => RealKeys.Has(Yes, false) && LimbShop.Line != null); var bound = RealKeys.Has(Yes, true);
            var byPad = 0; for (; byPad < 12 && !there(); byPad++) yield return RealKeys.Press(Down, true); var chosen = there();
            yield return RealKeys.Press(Out, true); yield return Until(2, shut); var closed = shut();
            for (var end = Time.time + 0.5f; Time.time < end; ) { BeamTest.Aim(sBody, from, at); yield return null; }
            RealKeys.Hold(Use, false); for (var end = Time.time + 2; Time.time < end && !shop.IsVendingMachineUIControllerActive; ) { BeamTest.Aim(sBody, from, at); yield return null; } RealKeys.LetGo(); var again = shop.IsVendingMachineUIControllerActive; yield return Steps.Seconds(0.3f);
            var byKey = 0; for (; byKey < 12 && !there(); byKey++) yield return RealKeys.Press(Down, false);
            var none = OwnWounds.Mine.Lost(OpenWounds.ToolArm) && OwnWounds.Mine.Lost(OpenWounds.OtherArm); var sold = LimbShop.Sold; yield return RealKeys.Press(Yes, false); yield return Until(3, () => LimbShop.Sold > sold); var arm = !OwnWounds.Mine.Lost(OpenWounds.ToolArm); sold = LimbShop.Sold - sold;
            yield return RealKeys.Press(Out, false); yield return Until(2, shut); var left = shut(); RealKeys.Focus(false);
            say("The kiosk by real keys, without hands " + none + ": with a gamepad " + byPad + " steps down to the new limb " + chosen + ", its button to buy is there " + bound + " and it closes " + closed + ", then with the keyboard it opens " + again + ", " + byKey + " steps down, bought " + sold + ", the tool arm is back " + arm + " and it closes " + left +
                Verdict(none && chosen && bound && closed && again && sold == 1 && arm && left));
            if (arm) { yield return CutOff(coop, other, Bones.RightElbow, 206); Kit(); Heal(); }
        }

        const double Rounded = 300;   // $. The game counts a debt of a billion with 7 figures
        static bool Blocked => ActionBlockerService.Instance.IsActionBlocked(GameplayActions.GameplayActionSet.Interact);
        static string sLine;          // what the line said that was pressed
        static IEnumerator CutOff(Coop coop, int other, int bone, int number)
        {
            Order(coop, 5, sMiddle, 0.45f); yield return Until(0.7f, () => false); Order(coop, 0, sMiddle, 0);   // it has to hold a cutter
            var cuts = Harm.Cuts; Harming = true; Hitting.Judge(other, LivingTest.Claim(coop, coop.MyNumber, HitDoes.Limb, bone, number)); yield return Until(3, () => Harm.Cuts > cuts); Harming = false;
        }
        // Chooses the line for a new limb as the keys do, and presses it as the mouse does.
        static IEnumerator Buy(VendingMachineUIController shop, string picture)
        {
            sLine = ""; var line = LimbShop.Line; if (line == null) yield break;
            shop.QueueButtonToSelect(line); yield return Until(1, () => line.IsSelected); yield return Steps.Seconds(0.2f); sLine = new Private<VendingMachineItemUI, LocalizedTextMeshProUGUI>("m_NameLabel").Of(line).TMProText.text; if (picture != null) { Shot(picture); yield return Steps.Seconds(0.3f); }
            var sold = LimbShop.Sold; line.Button.onClick.Invoke(); yield return Until(3, () => LimbShop.Sold > sold); yield return Steps.Seconds(0.3f);
        }

        // Cut in two by the stand-in: dead at once, and the stand-in pays for the clone, not this player. In the shop it closes on that.
        static IEnumerator InTwo(Coop coop, bool inShop, Action<string> say)
        {
            yield return Stand(); int deaths = GameSession.NumDeaths, excused = CloneBill.Excused, charged = CloneBill.ChargedDeaths(), bodies = Bodies(coop);
            var shop = inShop ? Resources.FindObjectsOfTypeAll<VendingMachineUIController>().FirstOrDefault(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled) : null; if (inShop && shop == null) { say("Killed in the shop: no kiosk here. RESULT SKIP"); yield break; }
            bool named() => coop.Session != null && coop.Session.Others().Any(o => ShipCoop.Hud.Says(o.Name)); bool before = named(), over = false;
            if (inShop) { Harm.TestFocus = true; shop.Activate(); yield return Until(2, () => GameSession.CurrentGameState == GameSession.GameState.NIS); yield return Steps.Seconds(1); over = named(); Shot("Shop"); yield return Steps.Seconds(0.3f); }   // its screen needs a moment to come up
            var there = GameSession.CurrentGameState;
            yield return Shots(coop, 6, 0, 10, () => GameSession.NumDeaths > deaths);
            var died = GameSession.NumDeaths > deaths; if (inShop) yield return Until(1, () => !shop.IsVendingMachineUIControllerActive); var closed = !inShop || !shop.IsVendingMachineUIControllerActive; var after = GameSession.CurrentGameState;
            yield return Revive(say); Harm.TestFocus = null;
            if (inShop) say("Killed in the shop: state " + there + ", the shop closed " + closed + ", state then " + after + ", bodies " + bodies + " then " + Bodies(coop) + ", a name shown before " + before + ", over the shop " + over + Verdict(!over && there == GameSession.GameState.NIS && died && closed && after == GameSession.GameState.GameOver && Bodies(coop) == bodies + 1));
            say((inShop ? "In the shop: k" : "K") + "illed by another player's splitsaw: died " + died + ", deaths " + deaths + " then " + GameSession.NumDeaths + ", excused " + excused + " then " + CloneBill.Excused + ", clones charged " + charged + " then " + CloneBill.ChargedDeaths() + ", and whole again " + !OwnWounds.Mine.Lost(OpenWounds.ToolArm) +
                Verdict(died && CloneBill.Excused == excused + 1 && CloneBill.ChargedDeaths() == charged && !OwnWounds.Mine.Lost(OpenWounds.ToolArm)));
            Noticed("cut in two", say, false, true, true, HurtCause.Splitsaw);
            Report("cut in two", say, DeathTexts.Splitsaw);
        }

        // A hole by the stand-in, and the missing air does the rest: the death is still called after the hole.
        static IEnumerator Choked(Coop coop, Action<string> say)
        {
            yield return Stand(); int deaths = GameSession.NumDeaths, excused = CloneBill.Excused, stings = Harm.Stings;
            yield return Shots(coop, 5, 0, 8, () => Harm.Stings > stings);
            yield return Until(Dials.Wounds.AirLasts + 3, () => Oxygen() <= 0); Hear(); if (GameSession.NumDeaths == deaths) Weak(3);
            yield return Until(10, () => GameSession.NumDeaths > deaths); var died = GameSession.NumDeaths > deaths;
            // The game's page comes up in steps, and how long that takes isn't always the same.
            if (died)
            {
                var from = Time.realtimeSinceStartup; while (!DeathReport.Readable && Time.realtimeSinceStartup < from + 25) yield return null;
                say("The report could be read " + (DeathReport.Readable ? "" : "NOT ") + "after " + (Time.realtimeSinceStartup - from).ToString("F1") + " s"); yield return Steps.Seconds(1.5f); Shot("ReportNamed"); yield return Steps.Seconds(0.5f);
            }
            yield return Revive(say);
            say("Bled to death after another player's stinger: died " + died + ", excused " + excused + " then " + CloneBill.Excused + Verdict(died && CloneBill.Excused == excused + 1));
            Noticed("bled to death", say, false, true, true, HurtCause.Stinger);
            Report("bled to death", say, DeathTexts.Holes);
        }

        // -Torn: only what a torn suit costs, with the report of two deaths.
        public static bool TornOnly;
        static Coop sTorn;   // only there: whose names may not lie over the report
        static bool Named() => sTorn.Session != null && sTorn.Session.Others().Any(o => ShipCoop.Hud.Says(o.Name));
        public static IEnumerator Torn(Coop coop, bool host, Action<string> say)
        {
            sTorn = coop;
            sRole = host ? "host" : "guest"; BeamTest.Ready(); Listen(); sBody = BeamTest.Body(); sOpen = sBody.position;
            if (coop.Level == null || !Dials.Cutters.Allowed.On) { say("Cutters: the host's rules don't allow it. RESULT SKIP"); yield break; }
            yield return InTime(coop, say); yield return Hole(coop, say); if (host) yield return Stump(coop, say); yield return InTwo(coop, false, say); yield return Choked(coop, say);
        }

        static IEnumerator Cutters(Coop coop, Rigidbody body, Vector3 open, Action<string> say)
        {
            if (coop.Level == null || !Dials.Cutters.Allowed.On) { say("Cutters: the host's rules don't allow it. RESULT SKIP"); yield break; }
            sBody = body; sOpen = open;
            foreach (var shot in new[] { new { What = "Stinger 0.45 m to the side", Order = 5, Aside = 0.45f }, new { What = "Splitsaw 0.85 m over the middle", Order = 6, Aside = 0.85f } })
            {
                yield return Stand(); int hits = Harm.Stings + Harm.Cuts; var before = Health(); var lowest = before;
                yield return Shots(coop, shot.Order, shot.Aside, 4, () => { lowest = Mathf.Min(lowest, Health()); return false; });
                say(shot.What + ": hits " + (Harm.Stings + Harm.Cuts - hits) + ", health " + before.ToString("F0") + " down to " + lowest.ToString("F0") + ", as nobody claims one" + Verdict(Harm.Stings + Harm.Cuts == hits && lowest >= before - 1));
            }

            yield return InTime(coop, say); yield return Hole(coop, say);

            if (coop.Session.IsHost) yield return Stump(coop, say);

            yield return InTwo(coop, false, say); yield return InTwo(coop, true, say);

            // What is left of this player from that: one body into the furnace, which pays for it, and one into the processor.
            foreach (var by in new[] { CutKind.Furnace, CutKind.Processor })
            {
                var dead = coop.Dead.All.LastOrDefault(d => !d.Limb && d.Player == coop.MyNumber && d.Pieces.Count > 0); if (dead == null) { say("No body for the " + by + ". RESULT SKIP"); break; }
                yield return Stand(); yield return MachineTest.Into(coop, dead, by, Picture(by.ToString()), say);
            }

            yield return Choked(coop, say);

            // Next to a stand-in that burns, and then to one that is live: this player catches both.
            foreach (var has in new[] { ShipCoop.Element.Fire, ShipCoop.Element.Current })
            {
                yield return Settle(); yield return Unsafe();
                body.position = open; body.velocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
                yield return null; yield return null;
                var eyes = LynxCameraController.MainCameraTransform; var fire = has == ShipCoop.Element.Fire; var caught = PassOn.Caught; var got = false; var start = Time.time;
                Order(coop, 13, eyes.position + eyes.forward * (fire ? 0.65f : 1.2f), (int)has);
                Harming = true;
                while (Time.time < start + 10 && !got) { body.position = open; body.velocity = Vector3.zero; got = fire ? Has<BurningComponent>() : Has<ElectrifiedComponent>(); yield return new WaitForFixedUpdate(); }
                Harming = false; var after = Time.time - start;
                yield return Steps.Seconds(0.5f); Shot("Beside" + has);
                Order(coop, 0, open, 0);
                say("Next to a player who " + (fire ? "burns" : "is live") + ": caught it " + got + " after " + after.ToString("F1") + " s, " + (PassOn.Caught - caught) + " times" + Verdict(got && PassOn.Caught == caught + 1));
                yield return Revive(say);
            }

            // The other way round: the stand-in says this player killed it, so this player pays for its clone.
            {
                int owed = CloneBill.Owed, charged = CloneBill.ChargedDeaths();
                Order(coop, 7, body.position, 0);   // twice, so that the clones charged at the Hab differ from the deaths
                yield return Steps.Seconds(2);
                Order(coop, 7, body.position, 0);
                yield return Steps.Seconds(2);
                bool told = coop.TellingOf(": STOPPED BY SHIP\nOPERATOR: "), billed = coop.TellingOf("SPARE BILLED TO YOU: ");
                Shot("Notice");
                say("The notice of another player's death: " + told + ", and that it is on this player's bill: " + billed + Verdict(told && billed));
                yield return Steps.Seconds(1);
                say("Killed another player twice: owed " + owed + " then " + CloneBill.Owed + ", clones charged " + charged + " then " + CloneBill.ChargedDeaths() + Verdict(CloneBill.Owed == owed + 2 && CloneBill.ChargedDeaths() == charged + 2));
            }

            // This player's stinger on the stand-in, which glides to and fro: what is on this screen counts. Then half a metre beside it.
            foreach (var aside in new[] { 0f, 0.6f })
            {
                yield return Settle();
                body.position = open; body.velocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
                yield return null; yield return null;
                var eyes = LynxCameraController.MainCameraTransform;
                var other = coop.Visible().FirstOrDefault();
                Order(coop, 14, eyes.position + eyes.forward * 4, 0);
                yield return Steps.Seconds(1);
                int claimed = Hitting.Claimed, counted = Hitting.Counted, lost = Hitting.Unanswered; var figure = coop.FigureOf(other);
                // One after the other, each until it is burnt through: that is after 1 s in the beam, and what is out of it cools as fast. An arm swings before the chest at times, so each may take three times as long.
                // Then a little longer on the same spot, as it burns through only once. On 28 December each had 1.4 s, and the chest was missed.
                var aims = Bones.Spine2; var met = new Dictionary<int, int>(); var took = new List<string>();
                Hitting.TestStinger = () =>
                {
                    if (figure == null || figure.Gone) return null;
                    Vector3 from = eyes.position - eyes.up * 0.3f, to = figure.Bone(aims).position + eyes.up * aside * 2.5f, end = to + (to - from).normalized * 2;   // aside: over its head
                    var bone = UnderAim.First(coop, from, end, out var on) ? on.Bone : -1; met.TryGetValue(bone, out var times); met[bone] = times + 1;
                    return new KeyValuePair<Vector3, Vector3>(from, end);
                };
                foreach (var turn in new[] { Bones.Spine2, Bones.LeftHip, Bones.RightElbow })
                {
                    aims = turn; met.Clear(); var begun = Time.time; var before = Hitting.Claimed;
                    while (Time.time < begun + Dials.Cutters.Burn * (aside == 0 ? 3 : 1.4f) && Hitting.Claimed == before) { body.position = open; body.velocity = Vector3.zero; yield return new WaitForFixedUpdate(); }
                    took.Add((Hitting.Claimed == before ? "none in " : "after ") + (Time.time - begun).ToString("F1") + " s, in the beam " + string.Join(" ", met.OrderByDescending(m => m.Value).Select(m => (m.Key < 0 ? "nothing" : Bones.Names[m.Key]) + " " + m.Value * 100 / met.Values.Sum() + "%")));
                    for (var until = Time.time + (aside == 0 ? Dials.Cutters.Burn * 0.4f : 0); Time.time < until; ) { body.position = open; body.velocity = Vector3.zero; yield return new WaitForFixedUpdate(); }
                }
                Hitting.TestStinger = null;
                yield return Steps.Seconds(2.5f);   // an answer that never comes is noted after two
                Order(coop, 0, open, 0);
                claimed = Hitting.Claimed - claimed; counted = Hitting.Counted - counted; lost = Hitting.Unanswered - lost;
                say("This player's stinger " + (aside == 0 ? "through" : "over the head of") + " another player who moves: claimed " + claimed + ", counted " + counted + ", without an answer " + lost + ", a suit that bends " + (figure != null) + "; " + string.Join(" | ", took) +
                    (figure == null ? ". RESULT SKIP" : Verdict(aside == 0 ? claimed == 3 && counted == claimed && lost == 0 : claimed == 0)));
            }
        }

        // Until this player can be hit again after coming back.
        static IEnumerator Unsafe() { while (Hitting.SafeLeft > 0) yield return null; }

        // Tethered by the stand-in: pulled toward it, breaks free by tapping, nobody shocked. Then this player tethers the stand-in.
        static IEnumerator Strength(Coop coop, float percent, Vector3 at)
        {
            if (coop.Session.IsHost) { Dials.List.Pretend(Dials.Tether.Strength, percent); yield break; }
            Order(coop, 12, at, percent);
            for (var until = Time.time + 3; Time.time < until && Dials.Tether.Strength != percent; ) yield return null;
        }

        // How hard the tether pulls right now, from what it does to a player who was still: in m/s2.
        static IEnumerator PullOf(Rigidbody body, Vector3 at, Vector3 to, Action<float> got)
        {
            // By the physics' own clock: counted in waits it came out at half of what is set (K 49, 2026-12-25).
            var way = (to - at).normalized; body.position = at; body.velocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            var from = Time.fixedTime; var speed = Vector3.Dot(body.velocity, way);
            for (var i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
            got((Vector3.Dot(body.velocity, way) - speed) / Mathf.Max(Time.fixedTime - from, Time.fixedDeltaTime));
        }

        static IEnumerator Tethers(Coop coop, Rigidbody body, Vector3 open, Action<string> say)
        {
            var c = coop.Catch;
            if (c == null || coop.Level == null || !Dials.Tether.Allowed.On) { say("Tethering: tethering players is off. RESULT SKIP"); yield break; }
            var t = c.Tethers;
            yield return Settle();
            yield return Stay(body, open, 0.5f);
            var eyes = LynxCameraController.MainCameraTransform;
            var standAt = eyes.position + eyes.forward * 8;
            int tethered = t.Tethered, broken = t.Broken, shocks = c.Shocks, breaks = c.Breaks;
            // First with the host's strength at 0: tethered, but not pulled. Then at 100%, while it holds. As a guest it is the host who turns it.
            float strength = Dials.Tether.Strength;
            yield return Strength(coop, 0, open);
            Order(coop, 11, standAt, 0);
            for (var until = Time.time + 6; Time.time < until && !c.Tethered; ) yield return null;
            body.velocity = Vector3.zero;
            var from = Vector3.Distance(body.position, standAt);
            yield return Steps.Seconds(2);
            var came = from - Vector3.Distance(body.position, standAt);
            say("Tethered at strength 0%: tethered " + c.Tethered + ", came " + came.ToString("F2") + " m closer in 2 s" + Verdict(c.Tethered && Mathf.Abs(came) < 0.3f));
            yield return Strength(coop, 100, open);
            if (!coop.Session.IsHost && c.Tethered)
            {
                float usual = 0, twice = 0, after = 99;
                for (var i = 0; i < 3; i++) yield return PullOf(body, open, standAt, p => usual = Mathf.Max(usual, p));
                Order(coop, 12, open, 200);
                var sent = Time.time;
                while (Time.time - sent < 3 && after > 3) yield return PullOf(body, open, standAt, p => { twice = p; if (p > usual * 1.8f) after = Time.time - sent; });
                say("The host turned the tether's strength from 100 to 200%: pulled with " + usual.ToString("F1") + " m/s2, then with " + twice.ToString("F1") + ", after " + after.ToString("F2") + " s" +
                    Verdict(usual > 3 && twice > usual * 1.8f && twice < usual * 2.2f && after < 0.5f));
                yield return Strength(coop, 100, open);
            }
            var wasTethered = false; var nearest = 99f; var started = -1f; var took = 0f; var start = 0f; var next = 0f;
            for (var until = Time.time + 14; Time.time < until && t.Broken == broken; )
            {
                if (c.Tethered && !wasTethered) { wasTethered = true; started = Time.time; start = Vector3.Distance(body.position, standAt); }
                if (wasTethered) nearest = Mathf.Min(nearest, Vector3.Distance(body.position, standAt));
                // Five taps a second, once it has pulled for a moment. By the clock: counted in frames it was 12 a second at 140 frames, and 5 at 60.
                var s = started;
                Catching.TestTap = () => { if (s < 0 || Time.time - s < 1.5f || Time.realtimeSinceStartup < next) return false; next = Time.realtimeSinceStartup + 0.2f; return true; };
                yield return null;
            }
            Catching.TestTap = null;
            yield return Strength(coop, strength, open);
            if (started >= 0) took = Time.time - started - 1.5f;
            yield return Steps.Seconds(1.5f);
            say("Tethered by the other player: tethered " + wasTethered + ", pulled from " + start.ToString("F1") + " m to " + nearest.ToString("F1") + " m of them, broke free " + (t.Broken > broken) + " after " + took.ToString("F1") + " s of tapping, shocked " + (c.Shocks > shocks || c.Stunned) +
                Verdict(t.Tethered > tethered && wasTethered && nearest < start - 1 && t.Broken == broken + 1 && c.Breaks == breaks + 1 && c.Shocks == shocks && !c.Stunned && took < 8));
            Order(coop, 0, open, 0);
            yield return Steps.Seconds(0.5f);

            // This player tethers the stand-in to a point (its own log says it heard), then lets go by recalling.
            {
                var other = coop.OtherIds().FirstOrDefault(); var placed = t.Placed; var letGo = t.LetGoes;
                t.TestTether(other, open + Vector3.up * 3);
                yield return Steps.Seconds(2.5f);
                Tethering.TestRecall = () => true;
                for (var i = 0; i < 5; i++) yield return null;
                Tethering.TestRecall = null;
                yield return Steps.Seconds(0.5f);
                say("Tethering the other player: placed " + (t.Placed - placed) + ", let go by recalling " + (t.LetGoes - letGo) + Verdict(t.Placed == placed + 1 && t.LetGoes == letGo + 1));
            }
            yield return Stay(body, open, 0.5f);   // back where the next tests expect this player, the view with them
        }

        // Throwing and pushing players with the grapple, both ways round.
        static IEnumerator Launching(Coop coop, Rigidbody body, Vector3 open, Action<string> say)
        {
            var c = coop.Catch;
            if (c == null || coop.Level == null || !Dials.Grapple.Allowed.On || !Dials.Throw.Allowed.On) { say("Launching: grappling or throwing players is off. RESULT SKIP"); yield break; }
            var tries = new[] { new { What = "Thrown by the player holding them", Order = 8, Far = 3f, Moves = true, Limit = 10f }, new { What = "Pushed from 4 m", Order = 9, Far = 4f, Moves = true, Limit = 10f }, new { What = "Pushed at 12 m/s where the host allows 4", Order = 9, Far = 4f, Moves = true, Limit = 4f }, new { What = "Pushed where the host allows 0", Order = 9, Far = 4f, Moves = false, Limit = 0f }, new { What = "Pushed from 60 m (too far)", Order = 9, Far = 60f, Moves = false, Limit = 10f } };
            float allowed = Dials.Throw.Speed;
            foreach (var one in tries)
            {
                yield return Settle();
                yield return Stay(body, open, 0.5f);
                var eyes = LynxCameraController.MainCameraTransform;
                int thrown = c.Thrown, pushed = c.Pushed; var held = false;
                Dials.List.Pretend(Dials.Throw.Speed, one.Limit);
                Order(coop, one.Order, eyes.position + eyes.forward * one.Far, 0);
                var fastest = 0f;
                for (var until = Time.time + 5; Time.time < until; )
                {
                    held |= c.Held;
                    var going = c.Thrown > thrown || c.Pushed > pushed;
                    if (!going) { body.position = open; body.velocity = Vector3.zero; } else fastest = Mathf.Max(fastest, body.velocity.magnitude);
                    yield return new WaitForFixedUpdate();
                }
                Order(coop, 0, open, 0);
                var moved = c.Thrown - thrown + c.Pushed - pushed;
                Dials.List.Pretend(Dials.Throw.Speed, allowed);
                say(one.What + ": held first " + held + ", sent off " + moved + ", fastest " + fastest.ToString("F1") + " m/s, at most " + one.Limit + Verdict(one.Moves ? moved == 1 && fastest >= one.Limit * 0.8f && fastest <= one.Limit + 0.5f && (one.Order != 8 || held) : moved == 0 && fastest < 1));
                body.velocity = Vector3.zero;
                yield return Revive(say);
            }

            // Thrown into the ship at full speed, with little health left: the one who threw pays for the clone.
            {
                yield return Settle();
                Vector3 at; var wall = Find(null, open, 6f, out at);
                if (wall == null) say("Thrown into the ship: no place found. RESULT SKIP");
                else
                {
                    var toward = (wall.GetComponentInChildren<Collider>().bounds.ClosestPoint(at) - at).normalized;
                    yield return Stay(body, at, 0.5f);
                    int deaths = GameSession.NumDeaths, excused = CloneBill.Excused, charged = CloneBill.ChargedDeaths(), thrown = c.Thrown;
                    Hear();
                    var me = Player(); var health = Manager.GetComponentData<HealthComponent>(me); health.Current = 30; Manager.SetComponentData(me, health);
                    Dials.List.Pretend(Dials.Throw.Speed, 30);
                    Order(coop, 8, at - toward * 3, 25);
                    var fastest = 0f;
                    for (var until = Time.time + 12; Time.time < until && GameSession.NumDeaths == deaths; )
                    {
                        if (c.Thrown == thrown) { body.position = at; body.velocity = Vector3.zero; } else fastest = Mathf.Max(fastest, body.velocity.magnitude);
                        yield return new WaitForFixedUpdate();
                    }
                    Order(coop, 0, open, 0);
                    var died = GameSession.NumDeaths > deaths;
                    Dials.List.Pretend(Dials.Throw.Speed, allowed);
                    if (died) { yield return Steps.Seconds(11); Shot("Report"); yield return Steps.Seconds(0.5f); }   // the game shows it only after a while
                    yield return Revive(say);
                    say("Thrown into " + wall.name + " at " + fastest.ToString("F1") + " m/s with 30 health: died " + died + ", excused " + excused + " then " + CloneBill.Excused + ", clones charged " + charged + " then " + CloneBill.ChargedDeaths() +
                        Verdict(died && c.Thrown > thrown && CloneBill.Excused == excused + 1 && CloneBill.ChargedDeaths() == charged));
                    Noticed("thrown into the ship", say, true, true, true, HurtCause.Impact);
                    Report("thrown into the ship", say, DeathTexts.Thrown);
                }
            }

            // This player throws and pushes the stand-in. Its own log says what it got.
            {
                yield return Settle();
                AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(UnityEngine.Object.FindObjectOfType<EquipmentController>(), new object[] { EquipmentController.Equipment.GrappleHook });
                yield return Steps.Seconds(1.5f);
                var hook = OwnRopes.Tool; var other = coop.OtherIds().FirstOrDefault();
                if (hook == null) { say("Throwing the other player: no grapple in hand. RESULT FAIL"); yield break; }
                yield return Stay(body, open, 0.3f);
                var eyes = LynxCameraController.MainCameraTransform;
                Order(coop, 1, eyes.position + eyes.forward * 4 + eyes.up * 0.45f, 0);   // its chest at eye height, straight ahead
                yield return Stay(body, open, 1.5f);
                int throws = c.Throws, pushes = c.Pushes;
                hook.PushChargeTime = 100;   // fully charged: the game keeps it to its longest
                var instead = c.TestThrow(hook, other);
                hook.PushChargeTime = 0;
                say("Throwing the other player, fully charged: the game's push skipped " + !instead + ", throws " + (c.Throws - throws) + " at " + c.LastSpeed.ToString("F1") + " m/s" + Verdict(!instead && c.Throws == throws + 1 && Mathf.Abs(c.LastSpeed - allowed) < 0.2f));
                yield return Stay(body, open, 1.5f);
                var game = c.TestThrow(hook, -1);
                say("Area push, not charged, with the other player 4 m ahead: the game's push too " + game + ", pushes " + (c.Pushes - pushes) + " at " + c.LastSpeed.ToString("F1") + " m/s" + Verdict(game && c.Pushes == pushes + 1 && Mathf.Abs(c.LastSpeed - allowed / 2) < 0.2f));
                Order(coop, 0, open, 0);
            }
        }

        // What the game's report says besides its own.
        static void Report(string what, Action<string> say, DeathTexts.Kind kind)
        {
            var written = DeathReport.Written;
            say("The report, " + what + ": " + written.Replace('\n', '/') + Verdict(kind.Reasons.Any(r => written.Contains(r.ToUpperInvariant())) && written.Contains("OPERATOR: ") && written.Contains("BILLED TO: ")));
        }

        // If a shot killed this player: the death screen's button, and back to full health.
        static IEnumerator Revive(Action<string> say)
        {
            if (Health() > 0 && GameSession.CurrentGameState == GameSession.GameState.Gameplay) yield break;
            yield return Steps.Seconds(6);
            var report = sTorn != null && GameSession.CurrentGameState == GameSession.GameState.GameOver; var over = report && Named();
            var screen = Resources.FindObjectsOfTypeAll<GameOverMessageController>().FirstOrDefault(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled) ?? Resources.FindObjectsOfTypeAll<GameOverMessageController>().FirstOrDefault(s => s.gameObject.scene.IsValid());
            if (screen != null) AccessTools.Method(typeof(GameOverMessageController), "RespawnPlayer").Invoke(screen, null);
            for (var until = Time.time + 30; Time.time < until && !(GameSession.CurrentGameState == GameSession.GameState.Gameplay && Health() > 0 && !Game.Loading); ) yield return null;
            yield return Steps.Seconds(2);
            say("(the player died there and came back: " + (Health() > 0) + ")");
            if (!report) yield break;
            for (var until = Time.time + 8; Time.time < until && !Named(); ) yield return null;   // the display starts anew with the clone
            say("BOXES: the name of the other player lies over the report after a death: " + over + ", and is there again afterwards: " + Named() + Verdict(!over && Named()));
        }

        // Radiation reaches a player only from the cloud of a leaking reactor, and the test ships carry none. So a stand-in
        // cloud is made, with the game's own radiation damage, and the player is irradiated by it the way the game does when
        // they float in one: the game's own systems then do the damage. The HUD's icon it can't test: the game lights that only for a
        // real cloud close by (ElementalUIController reads PlayerElementalHistory), so ColdTest looks at it (-Share F).
        static RadiationDamageComponent sDoseBefore;
        static IEnumerator Radiation(Rigidbody body, Action<string> say)
        {
            yield return Settle(); Effects(); Hurt(); Hear();
            var kind = Resources.FindObjectsOfTypeAll<DamageTypeAsset>().FirstOrDefault(d => d.name.ToLowerInvariant().Contains("radiat"));
            if (kind == null) { say("Radiation: the game's radiation damage isn't loaded. RESULT SKIP"); yield break; }
            var at = body.position; var before = Health();
            // What the game leaves on a player inside a cloud: the cloud's damage, on the player's own radiation damage. Below zero, as the game adds it to the health.
            // (A whole cloud can't be made here: the game's radiation spreading crashed on a stand-in one.)
            try
            {
                var me = Player();
                var dose = Manager.GetComponentData<RadiationDamageComponent>(me); sDoseBefore = dose;
                dose.DamageID = kind.ID; dose.Instigator = Entity.Null; dose.Tick = 1f; dose.DamagePerTick = -5f; dose.MinHealthThreshold = 0f; dose.LastDamageTime = 0f;
                Manager.SetComponentData(me, dose);
            }
            catch (Exception e) { say("Radiation: could not give the player a dose: " + e.GetBaseException().ToString().Replace("\n", " | ") + ". RESULT FAIL"); yield break; }
            var nextDose = 0f;
            var caught = false; var lowest = before; Hud(); var shot = false;
            for (var until = Time.time + 12; Time.time < until; )
            {
                body.position = at; body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                if (Time.time > nextDose)   // as the game does each moment a player is inside a cloud
                {
                    nextDose = Time.time + 0.5f;
                    try { using (var commands = new EntityCommandBuffer(Unity.Collections.Allocator.TempJob)) { AccessTools.Method(typeof(ElementalSystemBase), "AddIrradiatedComponent", new[] { typeof(Entity), typeof(Entity), typeof(EntityCommandBuffer), typeof(int) }).Invoke(Elements, new object[] { Player(), Entity.Null, commands, 1 }); commands.Playback(Manager); } }
                    catch (Exception e) { say("Radiation: could not irradiate the player: " + e.GetBaseException().Message + ". RESULT FAIL"); yield break; }
                }
                caught |= Manager.HasComponent<IrradiatedComponent>(Player());
                lowest = Mathf.Min(lowest, Health());
                LookAtHud();
                if (!shot && caught && Time.time > until - 5) { shot = true; Shot("Radiation"); }
                yield return new WaitForFixedUpdate();
            }
            var hud = Hud(); var states = States(Player());
            say("Radiation as from a cloud (" + kind.name + ", 5 a second): the player caught it " + caught + ", health " + before.ToString("F0") + " down to " + lowest.ToString("F0") + ", player then: " + states + Verdict(caught && lowest < before - 20));
            Noticed("radiation", say, false, false, false, HurtCause.Radiation);
            say("Radiation on the HUD: " + hud + " (not judged: a dose without a cloud lights no icon, see -Share F)");
            Undo("RemoveIrradiatedComponent", Player());
            try { Manager.SetComponentData(Player(), sDoseBefore); } catch (Exception) { }
            body.position = at + Vector3.up * 30;
            yield return Steps.Seconds(2);
        }

        public static IEnumerator Run(Coop coop, bool host, Action<string> say)
        {
            sRole = host ? "host" : "guest";
            BeamTest.Ready();
            Listen();
            var body = BeamTest.Body();
            var me = Player();
            var start = body.position;
            yield return Launching(coop, body, start, say);
            yield return Tethers(coop, body, start, say);
            yield return Cutters(coop, body, start, say);
            say("HAZARDS as " + (host ? "host" : "guest") + ". Elemental system: " + (Elements == null ? "none" : Elements.GetType().Name) + ". Health " + Health().ToString("F0") + ", oxygen " + Oxygen().ToString("F0") + ", player: " + States(me) + ", deaths cost money: " + Main.Instance.MainSettings.SessionSettings.PenalizeDeath);

            sTold.Clear();
            yield return Element("Fire", typeof(FlammableComponent), "AddBurningComponent", "RemoveBurningComponent", typeof(BurningComponent), "Burning", false, body, say);   // forcing fire onto parts crashed the game in its fire spreading, so straight onto the player
            yield return Element("Electricity", typeof(ElectrifiableComponent), "AddElectrifiedComponent", "RemoveElectrifiedComponent", typeof(ElectrifiedComponent), "Electrified", false, body, say);
            if (host) yield return Element("Cold", typeof(FreezableComponent), "AddFreezingComponent", "RemoveFrozenComponent", typeof(FrozenComponent), "Frozen", true, body, say);
            // Which parts give off cold is the host's to say (Cold.FollowChills): what a guest's own PC makes cold is warm again within half a second. So the stand-in says it, and of a tank that can burst, as a guest's PC takes it for no other part. The name of the game's own way is here only for the check of the names: byHost goes instead of it.
            else yield return Element("Cold", typeof(ExplosiveComponent), "AddFreezingComponent", "RemoveFrozenComponent", typeof(FrozenComponent), "Frozen", true, body, say, part =>
            {
                var its = part == null ? 0 : Cutting.NameEver(part); Order(coop, 36, new Vector3(its >> 48, its >> 32 & 0xffff, its >> 16 & 0xffff), its & 0xffff);
            });
            say("What the others were told of this player: " + string.Join(", ", sTold.OrderBy(e => e).Select(e => e.ToString()).ToArray()) + Verdict(sTold.Contains(ShipCoop.Element.Fire) && sTold.Contains(ShipCoop.Element.Current)));   // not every ship has something cold

            // A knock: flying fast into the ship.
            {
                yield return Settle(); Effects(); Hurt(); Hear();
                Vector3 at; var wall = Find(null, body.position, 5f, out at);
                if (wall == null) say("Knock: no place found. RESULT SKIP");
                else
                {
                    var before = Health();
                    body.position = at; body.velocity = (wall.GetComponentInChildren<Collider>().bounds.ClosestPoint(at) - at).normalized * 25;
                    var lowest = before;
                    for (var until = Time.time + 3; Time.time < until; ) { lowest = Mathf.Min(lowest, Health()); yield return new WaitForFixedUpdate(); }
                    say("Knock into " + wall.name + " at 25 m/s: health " + before.ToString("F0") + " down to " + lowest.ToString("F0") + ", effects: " + Effects() + Verdict(lowest < before));
                    Noticed("the knock", say, true, false, false, HurtCause.Impact);
                }
            }

            // Explosions. First what health does with none, as the game may take a little after it was put back to full.
            {
                yield return Settle(); Effects(); Hurt(); Hear();
                var calm = Health(); var calmLow = calm;
                for (var until = Time.time + 4; Time.time < until; ) { calmLow = Mathf.Min(calmLow, Health()); yield return new WaitForFixedUpdate(); }
                say("Explosion baseline: with no explosion health went from " + calm.ToString("F0") + " to " + calmLow.ToString("F0") + " in 4 s");
                if (host)
                {
                    // The one the game says hurts players most, with the player well inside its reach.
                    var bombs = Cutting.All().Select(p => p.Value).Where(p => EntityBlueprintComponent.IsValid(p.EntityBlueprintComponent) && Manager.HasComponent<ExplosiveComponent>(p.Entity) && Manager.HasComponent<ExplosiveDamageSettings>(p.Entity))
                        .OrderByDescending(p => Manager.GetComponentData<ExplosiveDamageSettings>(p.Entity).PlayerExplosionDamage).ToArray();
                    say("Explosives: " + string.Join(", ", bombs.Take(6).Select(p => { var d = Manager.GetComponentData<ExplosiveDamageSettings>(p.Entity); return p.name + " " + d.PlayerExplosionDamage.ToString("F0") + " within " + d.PlayerDamageRadius.ToString("F1") + " m"; }).ToArray()));
                    StructurePart bomb = null; var at = Vector3.zero; var settings = new ExplosiveDamageSettings();
                    foreach (var one in bombs)
                    {
                        settings = Manager.GetComponentData<ExplosiveDamageSettings>(one.Entity);
                        var spot = Beside(one, 0.65f);
                        if (spot.HasValue) { bomb = one; at = spot.Value; break; }
                    }
                    if (bomb == null) say("Explosion: nothing explosive with a place next to it. RESULT SKIP");
                    else
                    {
                        yield return Settle(); Hurt(); Hear();
                        var before = Health(); var lowest = before; var bombName = bomb.name; var gap = Vector3.Distance(at, bomb.transform.position);
                        for (var until = Time.time + 1; Time.time < until; ) { body.position = at; body.velocity = Vector3.zero; yield return new WaitForFixedUpdate(); }
                        var mid = (Vector3)bomb.WorldCenterOfMass; var seen = (Vector3)Manager.GetComponentData<Unity.Transforms.LocalToWorld>(Player()).Position;
                        say("Explosion placing: the body " + Vector3.Distance(body.position, mid).ToString("F2") + " m from the part's middle, the game's player " + Vector3.Distance(seen, mid).ToString("F2") + " m, reach " + settings.PlayerDamageRadius.ToString("F1") + " m");
                        Manager.AddComponentData(bomb.Entity, new ExplodedComponent { Time = Time.time });
                        for (var until = Time.time + 4; Time.time < until; ) { lowest = Mathf.Min(lowest, Health()); if (Time.time < until - 3.7f) { body.position = at; body.velocity = Vector3.zero; } yield return new WaitForFixedUpdate(); }
                        say("Explosion of " + bombName + " (" + settings.PlayerExplosionDamage.ToString("F0") + " within " + settings.PlayerDamageRadius.ToString("F1") + " m), the player " + gap.ToString("F1") + " m from its middle: health " + before.ToString("F0") + " down to " + lowest.ToString("F0") +
                            ", explosion damage here: " + Hurt() + ", effects: " + Effects() + Verdict(lowest < calmLow - 1));
                        Noticed("the explosion", say, false, false, false, HurtCause.Explosion, HurtCause.Reactor);
                    }
                }
                else
                {
                    for (var until = Time.time + 60; coop.Share.Blasts == 0 && Time.time < until; ) yield return null;   // the stand-in can only repeat an explosion it has seen from the host
                    yield return Steps.Seconds(3);
                    foreach (var far in new[] { 60f, 1f })
                    {
                        yield return Settle(); Hurt(); Hear(); var before = Health(); var lowest = before;
                        var blasts = coop.Share.Blasts; var pushed = coop.Share.Pushed; var hurt = coop.Share.Hurt;
                        coop.Session.Send(Msg.Mark, new Mark { Visit = coop.Visit, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(body.position.x + far, body.position.y, body.position.z), Normal = new Vec(4, 0, 0) } }.ToBytes());
                        for (var until = Time.time + 4; Time.time < until; ) { lowest = Mathf.Min(lowest, Health()); yield return new WaitForFixedUpdate(); }
                        say("Explosion from the host " + far + " m away: shown " + (coop.Share.Blasts - blasts) + ", pushed " + (coop.Share.Pushed - pushed) + ", hurt " + (coop.Share.Hurt - hurt) + ", health " + before.ToString("F0") + " down to " + lowest.ToString("F0") + ", explosion damage here: " + Hurt() + ", effects: " + Effects() +
                            Verdict(coop.Share.Blasts > blasts && (far > 50 ? lowest >= calmLow - 1 : lowest < calmLow - 1)));
                        if (far < 50) Noticed("the host's explosion", say, false, false, false, HurtCause.Explosion, HurtCause.Reactor);
                    }
                }
            }

            yield return Revive(say);   // an explosion can be the end of them
            yield return Radiation(body, say);

            // Dying, and coming back as a clone. The host's ledger and the others hear about it.
            {
                yield return Settle(); Effects(); Hurt(); Hear();
                var deaths = GameSession.NumDeaths;
                me = Player();
                var health = Manager.GetComponentData<HealthComponent>(me); health.Current = 0; Manager.SetComponentData(me, health);
                var died = false; var back = false; var pressed = false; var diedAt = 0f; var states = new List<string>();
                for (var until = Time.time + 40; Time.time < until && !back; )
                {
                    var state = GameSession.CurrentGameState.ToString(); if (states.Count == 0 || states[states.Count - 1] != state) states.Add(state);
                    died |= GameSession.NumDeaths > deaths;
                    back = died && GameSession.CurrentGameState == GameSession.GameState.Gameplay && Health() > 0 && !Game.Loading;
                    if (died && !pressed && GameSession.CurrentGameState == GameSession.GameState.GameOver && Time.time > diedAt + 5)
                    {
                        // As the player pressing the button on the death screen.
                        var screen = Resources.FindObjectsOfTypeAll<GameOverMessageController>().FirstOrDefault(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled) ?? Resources.FindObjectsOfTypeAll<GameOverMessageController>().FirstOrDefault(s => s.gameObject.scene.IsValid());
                        pressed = true;
                        if (screen == null) states.Add("no death screen"); else { states.Add("button"); AccessTools.Method(typeof(GameOverMessageController), "RespawnPlayer").Invoke(screen, null); }
                    }
                    if (died && diedAt == 0) diedAt = Time.time;
                    yield return null;
                }
                yield return Steps.Seconds(3);
                say("Death: deaths " + deaths + " then " + GameSession.NumDeaths + ", came back " + back + ", health " + Health().ToString("F0") + ", states " + string.Join(" > ", states.ToArray()) + ", effects: " + Effects() + Verdict(died && back));
            }
            Heal();
            body.position = start; body.velocity = Vector3.zero;
            yield return Steps.Seconds(1);
        }
    }
}