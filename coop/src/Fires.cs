// What is on fire and what is live. Every PC picks its own random times for fires and electricity, so left alone they drift
// apart. The host tells which parts burn and which are live, and a joining player's game has exactly those: it lights what is
// missing, puts out the rest, and lets neither spread by itself. They hurt whoever comes near, as in the game.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;

namespace ShipCoop
{
    public sealed class Fires
    {
        const float Every = 0.5f, Grace = 2;
        internal const float Heat = 10000;   // enough to set anything off at once
        static Fires sNow;
        static readonly System.Reflection.MethodInfo sPutOut = AccessTools.Method(typeof(ElementalSystemBase), "RemoveBurningComponent", new[] { typeof(Entity), typeof(EntityCommandBuffer) });
        static readonly System.Reflection.MethodInfo sSwitchOff = AccessTools.Method(typeof(ElementalSystemBase), "RemoveElectrifiedComponent", new[] { typeof(Entity), typeof(EntityCommandBuffer) });

        readonly int mVisit;
        readonly Action<Msg, byte[]> mSend;
        readonly Journal mLog;
        readonly Dictionary<ulong, float> mSurplus = new Dictionary<ulong, float>();   // burning or live here only, since when
        ulong[] mSentBurning = new ulong[0], mSentLive = new ulong[0];
        HashSet<ulong> mBurning, mLive;   // the host's; null until told
        float mNext, mNextLook;
        bool mFailed;
        bool mSpared, mKeptOut;   // some parts here are kept from wearing down, or from going as they are far out
        // A pipe can only catch fire while there is fuel in it, but one that burns goes on without. So for parts the host has
        // burning, what makes them flammable is kept from when the ship loaded, and given back while they burn.
        readonly Dictionary<ulong, FlammableComponent> mFlammable = new Dictionary<ulong, FlammableComponent>();
        readonly Dictionary<string, FlammableComponent> mAlike = new Dictionary<string, FlammableComponent>();
        readonly HashSet<ulong> mLent = new HashSet<ulong>();
        readonly Dictionary<ulong, float> mLacking = new Dictionary<ulong, float>();   // the host has it burning or live, this PC not, since when
        public bool Follows;
        public int Lit, Ended;

        public Fires(int visit, bool follows, Action<Msg, byte[]> send, Journal log) { mVisit = visit; Follows = follows; mSend = send; mLog = log; sNow = this; }
        public void Stop() { if (sNow == this) sNow = null; }
        public void Forget() { if (mSpared) foreach (var one in With<FlammableDamageComponent>().Concat(With<ElectrifiableDamageComponent>())) Spare(Manager, one.Value, 0); mSpared = false; if (mKeptOut) LetOut(); mKeptOut = false; mBurning = mLive = null; mSurplus.Clear(); mLent.Clear(); mLacking.Clear(); mSentBurning = mSentLive = new ulong[0]; }

        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        // Before anything in the ship changes.
        public void Look()
        {
            if (mFlammable.Count > 0 || Time.time < mNextLook) return;
            mNextLook = Time.time + 1;
            var manager = Manager;
            foreach (var one in With<FlammableComponent>())
            {
                var what = manager.GetComponentData<FlammableComponent>(one.Value);
                what.CurrentTime = 0;
                mFlammable[one.Key] = what;
                mAlike[Cutting.Find(one.Key).name] = what;
            }
        }

        internal static ulong NameOf(EntityManager manager, Entity entity)
        {
            StructurePart part;
            return manager.Exists(entity) && manager.HasComponent<StructurePart>(entity) && (part = manager.GetComponentObject<StructurePart>(entity)) != null ? Cutting.NameOf(part) : 0;
        }

        internal static Dictionary<ulong, Entity> With<T>() where T : struct, IComponentData
        {
            var found = new Dictionary<ulong, Entity>();
            var manager = Manager;
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<T>(), ComponentType.ReadOnly<StructurePart>());
            var all = query.ToEntityArray(Allocator.TempJob);
            try { foreach (var entity in all.ToArray()) { var name = NameOf(manager, entity); if (name != 0) found[name] = entity; } }
            finally { all.Dispose(); query.Dispose(); }
            return found;
        }

        // ---- The host

        static HazardsNow Now(int visit)
        {
            return new HazardsNow { Visit = visit, Burning = With<BurningComponent>().Keys.OrderBy(n => n).Take(HazardsNow.Max).ToArray(), Live = With<ElectrifiedComponent>().Keys.OrderBy(n => n).Take(HazardsNow.Max).ToArray() };
        }

        public IEnumerable<KeyValuePair<Msg, byte[]>> Story() { yield return new KeyValuePair<Msg, byte[]>(Msg.Hazards, Now(mVisit).ToBytes()); }

        public void Tell()
        {
            if (Time.time < mNext) return;
            mNext = Time.time + Every;
            var now = Now(mVisit);
            if (now.Burning.SequenceEqual(mSentBurning) && now.Live.SequenceEqual(mSentLive)) return;
            mSentBurning = now.Burning; mSentLive = now.Live;
            mSend(Msg.Hazards, now.ToBytes());
        }

        // ---- A joining player

        public void Receive(HazardsNow news)
        {
            if (news.Visit != mVisit) return;
            mBurning = new HashSet<ulong>(news.Burning); mLive = new HashSet<ulong>(news.Live);
        }

        public void Follow()
        {
            if (mBurning == null || Time.time < mNext) return;
            mNext = Time.time + Every;
            var manager = Manager;
            var burning = With<BurningComponent>(); var live = With<ElectrifiedComponent>();
            foreach (var name in mBurning) if (!burning.ContainsKey(name)) Light<FlammableComponent>(manager, name, ElementalType.Fire);
            foreach (var name in mLive) if (!live.ContainsKey(name)) Light<ElectrifiableComponent>(manager, name, ElementalType.Electricity);

            foreach (var name in mLent.Where(n => !mBurning.Contains(n) && !burning.ContainsKey(n)).ToArray())
            {
                var part = Cutting.Find(name);
                if (part != null && EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent) && manager.HasComponent<FlammableComponent>(part.Entity)) manager.RemoveComponent<FlammableComponent>(part.Entity);
                mLent.Remove(name);
            }

            var lacking = mBurning.Where(n => !burning.ContainsKey(n)).Concat(mLive.Where(n => !live.ContainsKey(n))).ToArray();
            foreach (var name in mLacking.Keys.Except(lacking).ToArray()) mLacking.Remove(name);
            foreach (var name in lacking) if (!mLacking.ContainsKey(name)) mLacking[name] = Time.time;

            var surplus = burning.Where(b => !mBurning.Contains(b.Key)).Concat(live.Where(l => !mLive.Contains(l.Key))).ToArray();
            foreach (var name in mSurplus.Keys.Except(surplus.Select(s => s.Key)).ToArray()) mSurplus.Remove(name);
            foreach (var one in surplus) if (!mSurplus.ContainsKey(one.Key)) mSurplus[one.Key] = Time.time;
            var over = surplus.Where(s => Time.time - mSurplus[s.Key] > Grace).ToArray();
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<BurningDamageSystem>();
            if (over.Length == 0 || system == null || sPutOut == null || sSwitchOff == null) return;
            var commands = new EntityCommandBuffer(Allocator.TempJob);
            try
            {
                foreach (var one in over)
                {
                    if (burning.ContainsKey(one.Key) && !mBurning.Contains(one.Key)) { Cool(manager, one.Value, true); sPutOut.Invoke(system, new object[] { one.Value, commands }); Ended++; }
                    if (live.ContainsKey(one.Key) && !mLive.Contains(one.Key)) { Cool(manager, one.Value, false); sSwitchOff.Invoke(system, new object[] { one.Value, commands }); Ended++; }
                    mSurplus.Remove(one.Key);
                }
                commands.Playback(manager);
            }
            catch (Exception e) { if (!mFailed) mLog.LogWarning("Fires: couldn't put something out: " + e.GetBaseException()); mFailed = true; }
            finally { commands.Dispose(); }
        }

        // By heating it, as the game does. Adding fire to a part directly has crashed the game.
        void Light<T>(EntityManager manager, ulong name, ElementalType kind) where T : struct, IComponentData
        {
            var part = Cutting.Find(name);
            var blueprint = part == null ? null : part.EntityBlueprintComponent;
            if (blueprint == null || !EntityBlueprintComponent.IsValid(blueprint)) return;   // not cut loose here yet
            var entity = blueprint.Entity;
            if (kind == ElementalType.Fire && manager.HasComponent<ExplosiveComponent>(entity)) return;   // it would blow up. Current only wears it down, and that is for the host to say
            if (kind == ElementalType.Fire && !manager.HasComponent<FlammableComponent>(entity))
            {
                FlammableComponent what;
                if (!mFlammable.TryGetValue(name, out what) && !mAlike.TryGetValue(part.name, out what)) return;
                manager.AddComponentData(entity, what);
                mLent.Add(name);
            }
            if (!manager.HasComponent<T>(entity)) return;
            ECSExtensions.GetOrCreateBuffer<ElementalModificationBuffer>(manager, entity).Add(new ElementalModificationBuffer { ModType = kind, ModAmount = Heat, Instigator = Entity.Null });
            Lit++;
        }

        // Fire and current wear a part down until it breaks. That is for the host to say, so here the next time they do is never.
        // Players are hurt as always. The game sets the time anew whenever a part catches, so this comes right before it looks.
        static void BeforeFireHarms(ComponentSystemBase __instance) { SpareAll<BurningComponent>(__instance); }
        static void BeforeCurrentHarms(ComponentSystemBase __instance) { SpareAll<ElectrifiedComponent>(__instance); }
        static void SpareAll<T>(ComponentSystemBase system) where T : struct, IComponentData
        {
            if (sNow == null || !sNow.Follows) return;
            try
            {
                sNow.mSpared = true;
                var manager = system.EntityManager;
                var query = manager.CreateEntityQuery(ComponentType.ReadOnly<T>(), ComponentType.ReadOnly<StructurePart>());
                var all = query.ToEntityArray(Allocator.TempJob);
                try { foreach (var entity in all.ToArray()) Spare(manager, entity, Never); }
                finally { all.Dispose(); query.Dispose(); }
            }
            catch (Exception e) { if (!sNow.mFailed) sNow.mLog.LogWarning("Fires: couldn't keep parts whole: " + e.GetBaseException()); sNow.mFailed = true; }
        }

        // An electric arc hit something: only this player is this PC's business.
        static bool BeforeArcHarms(Entity __0, Entity __1) { return sNow == null || !sNow.Follows || __0 == __1; }

        // Knocks, a reactor giving way and the like also wear parts down, and those too are for the host to say.
        public int Kept;
        static bool BeforeWorn(Entity __0, ref bool __result)
        {
            if (sNow == null || !sNow.Follows) return true;
            ulong name;
            try { name = Campaign.AnyName(Manager, __0); }   // a knock on a part that is joined to others counts for all of them together, as one thing of its own
            catch (Exception e) { if (!sNow.mFailed) sNow.mLog.LogWarning("Fires: couldn't tell what was worn: " + e.GetBaseException()); sNow.mFailed = true; return true; }
            if (name == 0) return true;   // a player, for one
            if (sNow.Kept++ < 5) sNow.mLog.LogInfo("Fires: kept " + name.ToString("x") + Joined(__0) + " whole, worn by " + string.Join(" < ", new System.Diagnostics.StackTrace(1).GetFrames().Select(f => f.GetMethod()).Where(m => m != null).Take(5).Select(m => (m.DeclaringType == null ? "" : m.DeclaringType.Name + ".") + m.Name).ToArray()));
            __result = false;
            return false;
        }

        static string Joined(Entity thing) { var all = Campaign.Names(Manager, thing).Count; return all > 1 ? " and " + (all - 1) + " joined to it" : ""; }

        // What floats out of the work area for a while is gone. Also only when it is so on the host's PC.
        static void BeforeOut(ComponentSystemBase __instance)
        {
            if (sNow == null || !sNow.Follows) return;
            try
            {
                sNow.mKeptOut = true;
                var manager = __instance.EntityManager;
                var query = manager.CreateEntityQuery(ComponentType.ReadOnly<OutOfBounds>());
                var all = query.ToEntityArray(Allocator.TempJob);
                try { foreach (var entity in all.ToArray()) if (!manager.HasComponent<StructurePart>(entity) || NameOf(manager, entity) != 0) manager.SetComponentData(entity, new OutOfBounds { RemainingTime = Never }); }
                finally { all.Dispose(); query.Dispose(); }
            }
            catch (Exception e) { if (!sNow.mFailed) sNow.mLog.LogWarning("Fires: couldn't keep parts that are far out: " + e.GetBaseException()); sNow.mFailed = true; }
        }

        // This PC decides for itself from now on: the game marks what is far out again, with its usual delay.
        static void LetOut()
        {
            var manager = Manager;
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<OutOfBounds>());
            var all = query.ToEntityArray(Allocator.TempJob);
            try { foreach (var entity in all.ToArray()) manager.RemoveComponent<OutOfBounds>(entity); }
            finally { all.Dispose(); query.Dispose(); }
        }

        const float Never = 1e9f;
        static void Spare(EntityManager manager, Entity entity, float last)
        {
            if (manager.HasComponent<FlammableDamageComponent>(entity)) { var harm = manager.GetComponentData<FlammableDamageComponent>(entity); harm.LastDamageTime = last; manager.SetComponentData(entity, harm); }
            if (manager.HasComponent<ElectrifiableDamageComponent>(entity)) { var harm = manager.GetComponentData<ElectrifiableDamageComponent>(entity); harm.LastDamageTime = last; manager.SetComponentData(entity, harm); }
        }

        static void Cool(EntityManager manager, Entity entity, bool fire)
        {
            if (fire && manager.HasComponent<FlammableComponent>(entity)) { var heat = manager.GetComponentData<FlammableComponent>(entity); heat.CurrentTime = 0; manager.SetComponentData(entity, heat); }
            if (!fire && manager.HasComponent<ElectrifiableComponent>(entity)) { var charge = manager.GetComponentData<ElectrifiableComponent>(entity); charge.CurrentTime = 0; manager.SetComponentData(entity, charge); }
        }

        public string Summary() { return Lit + " fires and live parts lit for the host, " + Ended + " put out"; }
        public int Missing() { return mLacking.Count(l => Time.time - l.Value > Grace && Cutting.Find(l.Key) != null && !(mBurning.Contains(l.Key) && Manager.HasComponent<ExplosiveComponent>(Cutting.Find(l.Key).Entity))); }   // for tests

        // For tests: what the host has burning or live that isn't here.
        public ulong[] Lacking(bool fire) { if (mBurning == null) return new ulong[0]; var here = fire ? With<BurningComponent>() : With<ElectrifiedComponent>(); return (fire ? mBurning : mLive).Where(n => !here.ContainsKey(n)).ToArray(); }

        // Whether the host has this part on fire. False too when that isn't known or this PC decides.
        public static bool HostBurns(ulong name) { return sNow != null && sNow.Follows && sNow.mBurning != null && sNow.mBurning.Contains(name); }

        // ---- What the game does by itself

        // Something got hot enough. That includes tanks, which would take everything around them along: those go when the host says.
        // Being live lights no fuse. A live reactor also shows its box, with the strength that the host tells (Cold.cs).
        static bool BeforeCatches(ComponentSystemBase __instance, Entity __0) { return May(__instance, __0, true); }
        static bool BeforeCharged(ComponentSystemBase __instance, Entity __0) { return May(__instance, __0, false); }
        static bool May(ComponentSystemBase system, Entity entity, bool fire)
        {
            if (sNow == null || !sNow.Follows || sNow.mBurning == null) return true;
            var name = NameOf(system.EntityManager, entity);
            return name == 0 ? !fire || Cold.Allows(entity, Element.Fire) : (fire ? sNow.mBurning : sNow.mLive).Contains(name) && !(fire && system.EntityManager.HasComponent<ExplosiveComponent>(entity));
        }

        // Time is up here, but not on the host's PC.
        static bool BeforeDischarged(ComponentSystemBase __instance, Entity __0)
        {
            if (sNow == null || !sNow.Follows || sNow.mLive == null) return true;
            var manager = __instance.EntityManager;
            var name = NameOf(manager, __0);
            if (name == 0 || !sNow.mLive.Contains(name) || !manager.HasComponent<ElectrifiedTimerComponent>(__0)) return true;
            var timer = manager.GetComponentData<ElectrifiedTimerComponent>(__0);
            timer.RemainingTime = timer.InitialTime;
            manager.SetComponentData(__0, timer);
            return false;
        }

        // A haunted ship picks its tricks at random. Only the host's counts; what it does arrives like anything else.
        static bool BeforeHaunting(JobHandle __0, ref JobHandle __result)
        {
            if (sNow == null || !sNow.Follows) return true;
            __result = __0;
            return false;
        }

        // Each can do without the others. Not one that the game's class inherits: that would be a patch on more than this.
        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(FlammableProximityResolverSystem), "OnEntityBurned", before: "BeforeCatches", declared: true, optional: true);
            patches.Add(typeof(ElectrifiableProximityResolverSystem), "OnEntityElectrified", before: "BeforeCharged", declared: true, optional: true);
            patches.Add(typeof(ElectrifiedTimerSystem), "OnElectrifiedComplete", before: "BeforeDischarged", declared: true, optional: true);
            patches.Add(typeof(UpdateHauntingThresholdsSystem), "OnUpdate", before: "BeforeHaunting", declared: true, optional: true);
            patches.Add(typeof(BurningDamageSystem), "OnUpdate", before: "BeforeFireHarms", declared: true, optional: true);
            patches.Add(typeof(ElectrifiedDamageSystem), "OnUpdate", before: "BeforeCurrentHarms", declared: true, optional: true);
            patches.Add(typeof(ElementalArcSpawnerSystem), "ApplyDamageToTarget", before: "BeforeArcHarms", declared: true, optional: true);
            patches.Add(typeof(VitalitySystem), "TryModifyObjectIntegrity", before: "BeforeWorn", declared: true, optional: true);
            patches.Add(typeof(OutOfBoundsSystem), "OnUpdate", before: "BeforeOut", declared: true, optional: true);
            if (sPutOut == null || sSwitchOff == null) patches.Log.LogWarning("Fires: this version of the game puts fires out in another way, so extra ones stay");
        }
    }
}
