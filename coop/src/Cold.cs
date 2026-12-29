// Cold and radiation are the same for everyone: the host says which parts are frozen, where something leaks, which radioactive
// clouds there are and how weak parts have become (Msg.Cold), and the other PCs follow. What it does to a player is worked out on
// that player's own PC, as in the game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BBI.Unity.Game;
using Carbon.Core.Unity;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace ShipCoop
{
    public sealed class Cold
    {
        const float Every = 0.5f, Near = 0.05f, Patience = 5, Never = 1e9f;
        const float Weakest = 0.02f;   // at nothing left a part breaks, and that is for the host to say

        static Cold sNow;
        static readonly System.Reflection.MethodInfo sThaw = AccessTools.Method(typeof(ElementalSystemBase), "RemoveFrozenComponent", new[] { typeof(Entity), typeof(EntityCommandBuffer) });
        static readonly System.Reflection.MethodInfo sPutOut = AccessTools.Method(typeof(ElementalSystemBase), "RemoveBurningComponent", new[] { typeof(Entity), typeof(EntityCommandBuffer) });
        static readonly System.Reflection.MethodInfo sLeak = AccessTools.Method(typeof(ElementalLeakSystem), "SpawnLeakPointAsync");
        static readonly System.Reflection.MethodInfo sCloud = AccessTools.Method(typeof(RadioactiveCloudSpawnerSystem), "SpawnCloudAsync");

        readonly int mVisit;
        readonly Action<Msg, byte[]> mSend;
        readonly Journal mLog;
        public bool Follows;
        float mNext;
        int mFailures;

        // The host
        ColdNow mSent;
        sealed class Known { public int Number; public float Since; }
        readonly Dictionary<Entity, Known> mNumbers = new Dictionary<Entity, Known>();   // the clouds
        int mLastNumber;

        // A joining player
        sealed class Coming { public ulong Part; public Vec At; public float Until; }
        ColdNow mHost;                 // null until told
        float mToldAt;
        HashSet<ulong> mFrozen;
        bool mCaughtUp;                // what was weak already when this player came is no news
        readonly List<Coming> mComing = new List<Coming>();   // leaks that are being made: that takes a moment
        readonly Dictionary<Entity, Element> mStates = new Dictionary<Entity, Element>();   // what the host's leaks and clouds are doing, by the ones here
        readonly Dictionary<int, Entity> mClouds = new Dictionary<int, Entity>();
        readonly Dictionary<int, Task<FXElement>> mCloudsComing = new Dictionary<int, Task<FXElement>>();
        readonly HashSet<int> mCloudsMade = new HashSet<int>();
        readonly Dictionary<Entity, float> mLifetimes = new Dictionary<Entity, float>();   // how long parts could leak here by themselves
        bool mSpared;
        public int Froze, Thawed, Chilling, Leaked, Stopped, Clouded;

        public Cold(int visit, bool follows, Action<Msg, byte[]> send, Journal log) { mVisit = visit; Follows = follows; mSend = send; mLog = log; sNow = this; }
        public void Stop() { if (sNow == this) sNow = null; }

        // Someone else decides from now on, or nobody does yet.
        public void Forget()
        {
            try
            {
                var manager = Manager;
                foreach (var one in mLifetimes) if (manager.Exists(one.Key) && manager.HasComponent<LeakLifetimeComponent>(one.Key)) manager.SetComponentData(one.Key, new LeakLifetimeComponent { Value = one.Value });
                if (mSpared) foreach (var one in Fires.With<RadiationDamageComponent>()) Spare(manager, one.Value, 0);
            }
            catch (Exception e) { Failed("couldn't let go", e); }
            mLifetimes.Clear(); mSpared = false; mSent = null; mHost = null; mFrozen = null; mCaughtUp = false; mNext = 0;
            mComing.Clear(); mStates.Clear(); mClouds.Clear(); mCloudsComing.Clear(); mCloudsMade.Clear();
        }

        void Failed(string what, Exception e) { if (mFailures++ < 5) mLog.LogWarning("Cold: " + what + ": " + e.GetBaseException()); }

        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }
        static Vec V(float3 v) { return new Vec(v.x, v.y, v.z); }
        static Vector3 V(Vec v) { return new Vector3(v.X, v.Y, v.Z); }

        static Entity[] All(params ComponentType[] types)
        {
            var query = Manager.CreateEntityQuery(types);
            var all = query.ToEntityArray(Allocator.TempJob);
            try { return all.ToArray(); } finally { all.Dispose(); query.Dispose(); }
        }

        static bool Ending(EntityManager manager, Entity entity) { return manager.HasComponent<ElementalShutdownComponent>(entity); }

        static float Sound(float f) { return float.IsNaN(f) || float.IsInfinity(f) ? 0 : f; }

        // How much strength is left, from 0 to 1.
        static float Left(ObjectIntegrityComponent strength)
        {
            var most = strength.ValueMax - strength.ValueMin;
            return most <= 0 ? 1 : Mathf.Clamp01(Sound((strength.Value - strength.ValueMin) / most));
        }

        static Element Doing(EntityManager manager, Entity entity)
        {
            return manager.HasComponent<BurningComponent>(entity) ? Element.Fire : manager.HasComponent<FrozenComponent>(entity) ? Element.Cold : Element.None;
        }

        struct Spot { public ulong Part; public Entity Owner, Leak; public Vec At, Way; }

        // The leaks there are, by the named parts they are on.
        static List<Spot> Leaks(EntityManager manager)
        {
            var found = new List<Spot>();
            foreach (var one in All(ComponentType.ReadOnly<LeakPointElement>(), ComponentType.ReadOnly<StructurePart>()))
            {
                var name = Fires.NameOf(manager, one);
                if (name == 0) continue;
                var points = manager.GetBuffer<LeakPointElement>(one);
                for (var i = 0; i < points.Length; i++)
                    if (points[i].Entity != Entity.Null && manager.Exists(points[i].Entity) && !Ending(manager, points[i].Entity))
                        found.Add(new Spot { Part = name, Owner = one, Leak = points[i].Entity, At = V(points[i].LocalPosition), Way = V(points[i].LocalNormal) });
            }
            return found;
        }

        // The parts whose strength makes the game do something: they spark, smoke or leak at set points, or a part joined to them does.
        static IEnumerable<Entity> Acting(EntityManager manager, Entity entity)
        {
            if (manager.HasComponent<ElementalActionElement>(entity)) yield return entity;
            if (!manager.HasComponent<PartConnection>(entity)) yield break;
            var joined = manager.GetBuffer<PartConnection>(entity).ToNativeArray(Allocator.Temp).ToArray();
            foreach (var other in joined) if (manager.Exists(other.Value) && manager.HasComponent<ElementalActionElement>(other.Value)) yield return other.Value;
        }

        // ---- The host

        ColdNow Now()
        {
            var manager = Manager;
            var now = new ColdNow { Visit = mVisit };
            now.Frozen = Fires.With<FrozenComponent>().Where(f => !Ending(manager, f.Value)).Select(f => f.Key).OrderBy(n => n).Take(ColdNow.Max).ToArray();
            now.Chills = Fires.With<FreezingComponent>().Keys.OrderBy(n => n).Take(ColdNow.Max).ToArray();
            now.Weak = Fires.With<ObjectIntegrityComponent>().Select(p => new { p.Key, p.Value, Left = Mathf.Round(100 * Left(manager.GetComponentData<ObjectIntegrityComponent>(p.Value))) / 100 })
                .Where(p => p.Left < 1 && (manager.HasComponent<ActiveReactorComponent>(p.Value) || Acting(manager, p.Value).Any())).OrderBy(p => p.Key).Take(ColdNow.Max).Select(p => new WeakPart { Part = p.Key, Left = p.Left }).ToArray();
            now.Leaks = Leaks(manager).Where(l => Vec.Sane(l.At.X + l.At.Y + l.At.Z + l.Way.X + l.Way.Y + l.Way.Z)).OrderBy(l => l.Part).ThenBy(l => l.At.X).ThenBy(l => l.At.Y).ThenBy(l => l.At.Z).Take(ColdNow.Max)
                .Select(l => new Leak { Part = l.Part, At = l.At, Way = l.Way, State = Doing(manager, l.Leak) }).ToArray();
            var clouds = new List<Cloud>();
            foreach (var one in All(ComponentType.ReadOnly<RadioactiveCloudComponent>(), ComponentType.ReadOnly<Transform>()))
            {
                if (Ending(manager, one) || clouds.Count == ColdNow.MaxClouds) continue;
                Known known;
                if (!mNumbers.TryGetValue(one, out known)) mNumbers[one] = known = new Known { Number = ++mLastNumber, Since = Time.time };
                clouds.Add(Read(manager, one, known));
            }
            foreach (var gone in mNumbers.Keys.Where(e => !manager.Exists(e)).ToArray()) mNumbers.Remove(gone);
            now.Clouds = clouds.OrderBy(c => c.Number).ToArray();
            return now;
        }

        static Cloud Read(EntityManager manager, Entity entity, Known known)
        {
            var c = manager.GetComponentData<RadioactiveCloudComponent>(entity);
            var cloud = new Cloud { Number = known.Number, At = V(manager.GetComponentObject<Transform>(entity).position), State = Doing(manager, entity), Grows = c.GrowRadiusOverTime, Grown = Sound(c.CurrentRadiusGrowth), Left = -1 };
            if (manager.HasComponent<RadioactiveCloudDispersalData>(entity)) cloud.Left = Mathf.Max(0, Sound(manager.GetComponentData<RadioactiveCloudDispersalData>(entity).DispersionTime) - (Time.time - known.Since));
            if (manager.HasComponent<RadioactiveComponent>(entity))
            {
                var from = manager.GetComponentData<RadioactiveComponent>(entity);
                cloud.Look = new[] { from.FXContainerPrefabGuid.x, from.FXContainerPrefabGuid.y, from.FXContainerPrefabGuid.z, from.FXContainerPrefabGuid.w };
                cloud.Harm = new[] { from.DamageTypeID.AssetID.x, from.DamageTypeID.AssetID.y, from.DamageTypeID.AssetID.z, from.DamageTypeID.AssetID.w };
            }
            cloud.Sizes = new[] { c.RadiusGrowthRate, c.MaximumRadius, c.NormalRadius,
                c.NormalObjectDamageTick, c.NormalObjectDamagePerTick, c.NormalObjectDamageMinIntegrityThreshold, c.NormalPlayerDamageTick, c.NormalPlayerDamagePerTick, c.NormalPlayerDamageMinHealthThreshold,
                c.BurningRadius, c.BurningObjectDamageTick, c.BurningObjectDamagePerTick, c.BurningObjectDamageMinIntegrityThreshold, c.BurningPlayerDamageTick, c.BurningPlayerDamagePerTick, c.BurningPlayerDamageMinHealthThreshold }.Select(Sound).ToArray();
            return cloud;
        }

        static Vec V(Vector3 v) { return new Vec(v.x, v.y, v.z); }

        public IEnumerable<KeyValuePair<Msg, byte[]>> Story()
        {
            byte[] bytes;
            try { bytes = Now().ToBytes(); }
            catch (Exception e) { Failed("couldn't tell a new player", e); bytes = new ColdNow { Visit = mVisit }.ToBytes(); }
            yield return new KeyValuePair<Msg, byte[]>(Msg.Cold, bytes);
        }

        public void Tell()
        {
            if (Time.time < mNext) return;
            mNext = Time.time + Every;
            try
            {
                var now = Now();
                if (now.Same(mSent)) return;
                mSent = now;
                mSend(Msg.Cold, now.ToBytes());
            }
            catch (Exception e) { Failed("couldn't tell the others", e); }
        }

        // ---- A joining player

        public void Receive(ColdNow news)
        {
            if (news.Visit != mVisit) return;
            mHost = news; mToldAt = Time.time; mNext = 0;
            mFrozen = new HashSet<ulong>(news.Frozen);
        }

        public void Follow()
        {
            if (mHost == null) return;
            try
            {
                FinishClouds();
                if (Time.time < mNext) return;
                mNext = Time.time + Every;
                var manager = Manager;
                FollowStrength(manager);
                FollowFrozen(manager);
                FollowChills(manager);
                FollowLeaks(manager);
                FollowClouds(manager);
            }
            catch (Exception e) { Failed("couldn't follow the host", e); mNext = Time.time + Every; }
        }

        static Entity Find(ulong name)
        {
            var part = Cutting.Find(name);
            var blueprint = part == null ? null : part.EntityBlueprintComponent;
            return blueprint == null || !EntityBlueprintComponent.IsValid(blueprint) || !Manager.Exists(blueprint.Entity) ? Entity.Null : blueprint.Entity;
        }

        // With the host's strength, the game sparks, smokes and sounds here as it does there. What had happened before this player
        // came stays quiet.
        void FollowStrength(EntityManager manager)
        {
            foreach (var weak in mHost.Weak)
            {
                var entity = Find(weak.Part);
                if (entity == Entity.Null || !manager.HasComponent<ObjectIntegrityComponent>(entity)) continue;
                var strength = manager.GetComponentData<ObjectIntegrityComponent>(entity);
                var left = Mathf.Max(Weakest, weak.Left);
                if (Mathf.Abs(Left(strength) - left) < 0.005f) continue;
                strength.Value = strength.ValueMin + (strength.ValueMax - strength.ValueMin) * left;
                manager.SetComponentData(entity, strength);
                if (mCaughtUp) continue;
                if (manager.HasComponent<PreviousObjectIntegrity>(entity)) { var before = manager.GetComponentData<PreviousObjectIntegrity>(entity); before.Value = strength.Value; manager.SetComponentData(entity, before); }
                // The game keeps a reactor's own actions until it melts down, and so does this.
                foreach (var acting in Acting(manager, entity).ToArray())
                {
                    var acts = manager.GetBuffer<ElementalActionElement>(acting);
                    for (var i = 0; i < acts.Length; i++) if (left <= acts[i].IntegrityPercent && !acts[i].IsForReactorMeltdown) { var act = acts[i]; act.HasBeenTriggered = true; acts[i] = act; }
                }
            }
            mCaughtUp = true;
        }

        void FollowFrozen(EntityManager manager)
        {
            var frozen = Fires.With<FrozenComponent>();
            foreach (var name in mFrozen) if (!frozen.ContainsKey(name)) { var entity = Find(name); if (entity != Entity.Null && Chill(manager, entity, ElementalType.Coolant)) Froze++; }
            foreach (var one in frozen) if (!mFrozen.Contains(one.Key) && !Ending(manager, one.Value)) { Undo(manager, one.Value, true); Thawed++; }   // at once: a tank that looks frozen but isn't would blow up when cut
        }

        // A coolant part that is about to burst gives off cold. The game bursts one at a time, so with many of them that lasts for
        // seconds. Which parts around it freeze is in the host's list; this is for the player who is near.
        void FollowChills(EntityManager manager)
        {
            var here = Fires.With<FreezingComponent>();
            foreach (var name in mHost.Chills)
            {
                var entity = here.ContainsKey(name) ? Entity.Null : Find(name);
                if (entity == Entity.Null || !manager.HasComponent<ExplosiveComponent>(entity) || mFrozen.Contains(name) && !manager.HasComponent<FrozenComponent>(entity)) continue;   // the game freezes nothing that gives off cold
                var tank = manager.GetComponentData<ExplosiveComponent>(entity);
                manager.AddComponentData(entity, new FreezingComponent { ShouldSet = true, Bounds = tank.ElementalBounds, IsRadius = true, Strength = tank.ElementalStrength });
                Chilling++;
            }
            foreach (var one in here) if (!mHost.Chills.Contains(one.Key)) manager.RemoveComponent<FreezingComponent>(one.Value);
        }

        // By cooling or heating it, as the game does: then the game's own systems do the rest.
        static bool Chill(EntityManager manager, Entity entity, ElementalType kind)
        {
            if (Ending(manager, entity) || manager.HasComponent<ElementalInitComponent>(entity)) return false;
            if (kind == ElementalType.Coolant ? !manager.HasComponent<FreezableComponent>(entity) : !manager.HasComponent<FlammableComponent>(entity)) return false;
            ECSExtensions.GetOrCreateBuffer<ElementalModificationBuffer>(manager, entity).Add(new ElementalModificationBuffer { ModType = kind, ModAmount = Fires.Heat, Instigator = Entity.Null });
            return true;
        }

        static void Undo(EntityManager manager, Entity entity, bool cold)
        {
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<ElementalLeakSystem>();
            var how = cold ? sThaw : sPutOut;
            if (system == null || how == null) return;
            if (cold && manager.HasComponent<FreezableComponent>(entity)) { var was = manager.GetComponentData<FreezableComponent>(entity); was.CurrentTime = 0; manager.SetComponentData(entity, was); }
            if (!cold && manager.HasComponent<FlammableComponent>(entity)) { var was = manager.GetComponentData<FlammableComponent>(entity); was.CurrentTime = 0; manager.SetComponentData(entity, was); }
            if (cold && manager.HasComponent<FrozenTimerComponent>(entity)) manager.RemoveComponent<FrozenTimerComponent>(entity);
            var commands = new EntityCommandBuffer(Allocator.TempJob);
            try { how.Invoke(system, new object[] { entity, commands }); commands.Playback(manager); }
            finally { commands.Dispose(); }
        }

        // The host has a leak or a cloud burning or frozen, or not.
        void Match(EntityManager manager, Entity entity, Element state)
        {
            mStates[entity] = state;
            var here = Doing(manager, entity);
            if (here == state || Ending(manager, entity)) return;
            if (here != Element.None) Undo(manager, entity, here == Element.Cold);
            else Chill(manager, entity, state == Element.Cold ? ElementalType.Coolant : ElementalType.Fire);
        }

        // As the game ends them when a part freezes. Its other way, for when a leak runs dry, takes from the part what a new leak needs.
        static void End(EntityManager manager, Entity entity, ElementalType kind)
        {
            if (!manager.Exists(entity)) return;
            if (!Ending(manager, entity)) manager.AddComponentData(entity, new ElementalShutdownComponent { ElementalType = kind });
            if (!manager.HasComponent<DetachFXComponent>(entity)) manager.AddComponentData(entity, new DetachFXComponent());
        }

        static bool Close(Vec a, Vec b) { return Vector3.Distance(V(a), V(b)) < Near; }

        void FollowLeaks(EntityManager manager)
        {
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<ElementalLeakSystem>();
            if (system == null || sLeak == null) return;
            var here = Leaks(manager);
            var left = here.ToList();
            mComing.RemoveAll(c => Time.time > c.Until);
            foreach (var leak in mHost.Leaks)
            {
                var at = left.FindIndex(l => l.Part == leak.Part && Close(l.At, leak.At));
                if (at >= 0) { mComing.RemoveAll(c => c.Part == leak.Part && Close(c.At, leak.At)); Match(manager, left[at].Leak, leak.State); left.RemoveAt(at); continue; }
                if (mComing.Any(c => c.Part == leak.Part && Close(c.At, leak.At))) continue;
                var entity = Find(leak.Part);
                if (entity == Entity.Null || !manager.HasComponent<LeakableComponent>(entity) || !manager.HasComponent<Transform>(entity)) continue;
                if (manager.HasComponent<FrozenComponent>(entity) || manager.HasComponent<DisableAuxiliaryElementalEffects>(entity) || manager.HasComponent<PendingDestruction>(entity)) continue;   // the game would end it again
                if (manager.HasComponent<LeakLifetimeComponent>(entity) && !mLifetimes.ContainsKey(entity)) { mLifetimes[entity] = manager.GetComponentData<LeakLifetimeComponent>(entity).Value; manager.SetComponentData(entity, new LeakLifetimeComponent { Value = Never }); }
                var part = manager.GetComponentObject<Transform>(entity);
                mComing.Add(new Coming { Part = leak.Part, At = leak.At, Until = Time.time + Patience });
                sLeak.Invoke(system, new object[] { entity, (float3)V(leak.At), (float3)V(leak.Way), (float3)part.TransformPoint(V(leak.At)), (float3)part.TransformDirection(V(leak.Way)) });
                Leaked++;
            }
            foreach (var extra in left)
            {
                var points = manager.GetBuffer<LeakPointElement>(extra.Owner);
                for (var i = points.Length - 1; i >= 0; i--) if (points[i].Entity == extra.Leak) points.RemoveAt(i);
                End(manager, extra.Leak, system.GetElementalFXType(extra.Leak));
                Stopped++;
            }
            foreach (var gone in mStates.Keys.Where(e => !manager.Exists(e)).ToArray()) mStates.Remove(gone);
        }

        void FollowClouds(EntityManager manager)
        {
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<RadioactiveCloudSpawnerSystem>();
            if (system == null || sCloud == null) return;
            foreach (var cloud in mHost.Clouds)
            {
                Entity entity;
                if (mClouds.TryGetValue(cloud.Number, out entity)) { if (manager.Exists(entity)) Match(manager, entity, cloud.State); continue; }
                if (!mCloudsMade.Add(cloud.Number)) continue;
                // It appears at a part, so any part will do; then it goes to its own place.
                var from = Cutting.All().Select(p => Find(p.Key)).FirstOrDefault(e => e != Entity.Null && manager.HasComponent<Transform>(e));
                if (from == Entity.Null) { mCloudsMade.Remove(cloud.Number); continue; }
                var s = cloud.Sizes;
                var pending = new RadioactiveDecaySystem.PendingCloud
                {
                    Source = from, FXContainerPrefabGuid = new int4(cloud.Look[0], cloud.Look[1], cloud.Look[2], cloud.Look[3]), SpawnPosition = V(cloud.At),
                    Disperses = cloud.Left >= 0, DispersionTime = Mathf.Max(0, cloud.Left - (Time.time - mToldAt)) + 10,   // the host ends it; this is only in case that news never comes
                    GrowRadiusOverTime = cloud.Grows, RadiusGrowthRate = s[0], MaximumRadius = s[1], NormalRadius = s[2],
                    NormalObjectDamageTick = s[3], NormalObjectDamagePerTick = s[4], NormalObjectDamageMinIntegrityThreshold = s[5], NormalPlayerDamageTick = s[6], NormalPlayerDamagePerTick = s[7], NormalPlayerDamageMinHealthThreshold = s[8],
                    BurningRadius = s[9], BurningObjectDamageTick = s[10], BurningObjectDamagePerTick = s[11], BurningObjectDamageMinIntegrityThreshold = s[12], BurningPlayerDamageTick = s[13], BurningPlayerDamagePerTick = s[14], BurningPlayerDamageMinHealthThreshold = s[15]
                };
                mCloudsComing[cloud.Number] = (Task<FXElement>)sCloud.Invoke(system, new object[] { pending });
            }
            // Those the host no longer has, and any this PC made by itself.
            var wanted = new HashSet<int>(mHost.Clouds.Select(c => c.Number));
            foreach (var number in mClouds.Keys.Where(n => !wanted.Contains(n)).ToArray()) mClouds.Remove(number);
            if (mCloudsComing.Count > 0) return;   // one of them could be here already without being known
            var known = new HashSet<Entity>(mClouds.Values);
            foreach (var one in All(ComponentType.ReadOnly<RadioactiveCloudComponent>())) if (!known.Contains(one) && !Ending(manager, one)) { End(manager, one, ElementalType.Radiation); Stopped++; }
        }

        // Clouds take a moment to appear.
        void FinishClouds()
        {
            if (mCloudsComing.Count == 0) return;
            var manager = Manager;
            foreach (var one in mCloudsComing.Where(c => c.Value == null || c.Value.IsCompleted).ToArray())
            {
                mCloudsComing.Remove(one.Key);
                if (one.Value != null && one.Value.IsFaulted) { Failed("a cloud didn't appear", one.Value.Exception); continue; }
                var cloud = mHost.Clouds.FirstOrDefault(c => c.Number == one.Key);
                var shown = one.Value == null || one.Value.IsCanceled ? null : one.Value.Result;
                var blueprint = shown == null ? null : shown.GetComponent<EntityBlueprintComponent>();
                if (cloud == null || blueprint == null || !EntityBlueprintComponent.IsValid(blueprint)) continue;   // the host's has gone meanwhile: the next look ends this one
                var entity = blueprint.Entity;
                shown.transform.position = V(cloud.At);
                if (manager.HasComponent<Unity.Transforms.LocalToWorld>(entity)) manager.SetComponentData(entity, new Unity.Transforms.LocalToWorld { Value = shown.transform.localToWorldMatrix });
                // What the game copies from the part it came from. Without it a cloud hurts nobody.
                var from = new RadioactiveComponent { DamageTypeID = Sharing.Kind(cloud.Harm), FXContainerPrefabGuid = new int4(cloud.Look[0], cloud.Look[1], cloud.Look[2], cloud.Look[3]), Random = new Unity.Mathematics.Random(1) };
                if (manager.HasComponent<RadioactiveComponent>(entity)) manager.SetComponentData(entity, from); else manager.AddComponentData(entity, from);
                if (manager.HasComponent<RadioactiveCloudComponent>(entity))
                {
                    var c = manager.GetComponentData<RadioactiveCloudComponent>(entity);
                    c.CurrentRadiusGrowth = cloud.Grown + (cloud.Grows ? cloud.Sizes[0] * (Time.time - mToldAt) : 0);
                    manager.SetComponentData(entity, c);
                }
                mClouds[one.Key] = entity;
                Clouded++;
            }
        }

        // An explosion can freeze a player, set them on fire or give them a shock, and not only knock them about.
        public static void Splash(Blast blast, Vector3 player)
        {
            if (blast.Splash == Element.None || Vector3.Distance(player, V(blast.At)) > blast.SplashReach) return;
            var manager = Manager;
            foreach (var me in All(ComponentType.ReadOnly<PlayerTag>(), ComponentType.ReadOnly<HealthComponent>()))
                ECSExtensions.GetOrCreateBuffer<ElementalModificationBuffer>(manager, me).Add(new ElementalModificationBuffer { ModType = blast.Splash == Element.Cold ? ElementalType.Coolant : blast.Splash == Element.Fire ? ElementalType.Fire : ElementalType.Electricity, ModAmount = Fires.Heat, Instigator = Entity.Null });
        }

        public static Element Kind(ElementalType type) { return type == ElementalType.Coolant ? Element.Cold : type == ElementalType.Fire ? Element.Fire : type == ElementalType.Electricity ? Element.Current : Element.None; }

        public string Summary() { return Froze + " parts frozen for the host, " + Thawed + " thawed, " + Chilling + " gave off cold, " + Leaked + " leaks and " + Clouded + " clouds made, " + Stopped + " ended"; }

        // For tests: what the host has that isn't here, or the other way around.
        public string Differences()
        {
            if (mHost == null) return "not told yet";
            var manager = Manager;
            var frozen = Fires.With<FrozenComponent>(); var leaks = Leaks(manager);
            var clouds = All(ComponentType.ReadOnly<RadioactiveCloudComponent>()).Count(e => !Ending(manager, e));
            return mFrozen.Count(n => !frozen.ContainsKey(n)) + " of " + mFrozen.Count + " frozen missing, " + frozen.Keys.Count(n => !mFrozen.Contains(n)) + " extra; " +
                mHost.Leaks.Count(h => !leaks.Any(l => l.Part == h.Part && Close(l.At, h.At))) + " of " + mHost.Leaks.Length + " leaks missing, " + leaks.Count(l => !mHost.Leaks.Any(h => l.Part == h.Part && Close(l.At, h.At))) + " extra; clouds " + clouds + " of " + mHost.Clouds.Length + "; giving off cold " + Fires.With<FreezingComponent>().Count + " of " + mHost.Chills.Length;
        }

        // ---- What the game does by itself

        static bool Mine(Entity entity) { return sNow != null && sNow.Follows && Fires.NameOf(Manager, entity) != 0; }

        // Whether the host has this leak or cloud in that state. True for anything that isn't one of the host's.
        public static bool Allows(Entity entity, Element state)
        {
            Element hosts;
            return sNow == null || !sNow.Follows || !sNow.mStates.TryGetValue(entity, out hosts) || hosts == state;
        }

        static bool BeforeFreezes(Entity __0)
        {
            if (sNow == null || !sNow.Follows || sNow.mFrozen == null) return true;
            var name = Fires.NameOf(Manager, __0);
            return name == 0 ? Allows(__0, Element.Cold) : sNow.mFrozen.Contains(name);
        }

        static bool StaysFrozen(Entity entity)
        {
            if (sNow == null || !sNow.Follows || sNow.mFrozen == null) return false;
            var name = Fires.NameOf(Manager, entity); Element state;
            return name != 0 ? sNow.mFrozen.Contains(name) : sNow.mStates.TryGetValue(entity, out state) && state == Element.Cold;
        }

        static bool BeforeThaws(Entity __0)
        {
            if (!StaysFrozen(__0)) return true;
            var manager = Manager;
            if (manager.HasComponent<FrozenComponent>(__0)) { var frozen = manager.GetComponentData<FrozenComponent>(__0); frozen.CurrentTime = 0; manager.SetComponentData(__0, frozen); }
            return false;
        }

        static bool BeforeMelts(Entity __0)
        {
            if (!StaysFrozen(__0)) return true;
            var manager = Manager;
            if (manager.HasComponent<FrozenTimerComponent>(__0)) { var timer = manager.GetComponentData<FrozenTimerComponent>(__0); timer.RemainingTime = timer.InitialTime; manager.SetComponentData(__0, timer); }
            return false;
        }

        static bool BeforeLeaks(Entity __0) { return !Mine(__0); }
        static bool BeforeActs(Entity __0) { return !Mine(__0); }   // a weak part catching fire, freezing and so on: the host's list says so
        static bool BeforeMeltsOthers() { return sNow == null || !sNow.Follows; }

        // This PC's own clouds would be extra ones. A job fills the list, so that has to be done first.
        static bool BeforeClouds()
        {
            if (sNow == null || !sNow.Follows) return true;
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<RadioactiveDecaySystem>();
            if (system == null) return true;
            system.PendingCloudBufferJobHandle.Complete();
            var pending = system.PendingCloudBuffer;
            if (pending.IsCreated) pending.Clear();
            return false;
        }

        static void Spare(EntityManager manager, Entity entity, float last) { var harm = manager.GetComponentData<RadiationDamageComponent>(entity); harm.LastDamageTime = last; manager.SetComponentData(entity, harm); }

        // Radiation wears parts down too, and some radioactive ones wear themselves down once loose. That is for the host to say; players are hurt as always.
        static void BeforeRadiationHarms()
        {
            if (sNow == null || !sNow.Follows) return;
            try
            {
                sNow.mSpared = true;
                var manager = Manager;
                foreach (var one in All(ComponentType.ReadOnly<RadiationDamageComponent>(), ComponentType.ReadOnly<StructurePart>())) Spare(manager, one, Never);
            }
            catch (Exception e) { sNow.Failed("couldn't keep parts whole", e); }
        }

        // Each on its own, as with the fires: most of it is worth having without the rest.
        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(FreezableProximityResolverSystem), "OnEntityFrozen", before: "BeforeFreezes", declared: true, optional: true);
            patches.Add(typeof(FrozenProximityResolverSystem), "OnEntityThawed", before: "BeforeThaws", declared: true, optional: true);
            patches.Add(typeof(FrozenTimerSystem), "OnMeltingComplete", before: "BeforeMelts", declared: true, optional: true);
            patches.Add(typeof(ElementalLeakSystem), "SpawnLeakPoint", before: "BeforeLeaks", declared: true, optional: true);
            patches.Add(typeof(ElementalLeakSystem), "RespawnLeaksForEntity", before: "BeforeLeaks", declared: true, optional: true);
            patches.Add(typeof(LeakSpherecastResolverSystem), "HandleVaporization", before: "BeforeMeltsOthers", declared: true, optional: true);
            var both = new[] { typeof(Entity), typeof(Entity) };   // before the loop: NameCheck can't follow an array that is made in one
            foreach (var act in new[] { "MakeEntityBurning", "MakeEntityElectrified", "MakeEntityFreezing", "MakeEntityFrozen" })
                patches.Add(typeof(ElementalVitalityActionSystem), act, before: "BeforeActs", takes: both, declared: true, optional: true);
            patches.Add(typeof(RadioactiveCloudSpawnerSystem), "OnUpdate", before: "BeforeClouds", declared: true, optional: true);
            patches.Add(typeof(RadiationDamageSystem), "OnUpdate", before: "BeforeRadiationHarms", declared: true, optional: true);
            if (sThaw == null || sPutOut == null || sLeak == null || sCloud == null) patches.Log.LogWarning("Cold: this version of the game makes leaks, clouds or ice in another way, so some won't be the host's");
        }
    }
}
