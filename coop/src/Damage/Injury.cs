// This PC's own player gets hurt by what the mod found out (OwnWounds.cs). The damage goes in as the game's own, so the suit, the HUD and
// the death screen work as usual.
using System;
using System.Linq;
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class Injury
    {
        static Coop Coop { get { return Coop.Instance; } }
        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        // One for each world: the game keeps every query until it is disposed, and this is asked many times a second.
        static EntityQuery sPlayer; static World sPlayerWorld;
        public static Entity Me()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (sPlayerWorld != world) { sPlayer = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PlayerTag>(), ComponentType.ReadOnly<HealthComponent>()); sPlayerWorld = world; }
            using (var all = sPlayer.ToEntityArray(Allocator.TempJob)) return all.Length == 0 ? Entity.Null : all[0];
        }

        // Whether this player is alive: not between a death and the next spare.
        public static bool Living() { var me = Me(); return !ShortDeath.Now && me != Entity.Null && !Manager.HasComponent<HealthEmpty>(me) && Manager.GetComponentData<HealthComponent>(me).Current > 0; }

        // Whether this player has less than full health now: something hurt them.
        public static bool Hurting()
        {
            var me = Me();
            if (me == Entity.Null) return false;
            var health = Manager.GetComponentData<HealthComponent>(me);
            return health.Current < health.Max - 0.5f;
        }

        // ---- Hurting

        // The game's kinds of damage, by what stands before their common ending.
        static readonly System.Collections.Generic.Dictionary<string, AssetTypeID<DamageTypeAsset>> sKinds = new System.Collections.Generic.Dictionary<string, AssetTypeID<DamageTypeAsset>>();
        static AssetTypeID<DamageTypeAsset> Kind(string name)
        {
            if (sKinds.TryGetValue(name, out var known)) return known;
            var asset = Resources.FindObjectsOfTypeAll<DamageTypeAsset>().FirstOrDefault(d => d.name == name + "_DamageTypeAsset");
            return asset == null ? default(AssetTypeID<DamageTypeAsset>) : sKinds[name] = asset.ID;
        }

        // Health, as damage of this kind.
        public static void Take(Entity me, string kind, float health)
        {
            var change = new ModifyHealth(); change.DamageType = Kind(kind); change.Instigator = Entity.Null; change.Amount = -health; change.DamageDirection = Unity.Mathematics.float3.zero;
            Do("couldn't hurt this player", commands => ECSExtensions.GetOrCreateBuffer<ModifyHealth>(commands, Manager, me).Add(change));
        }

        // Fire or current from another player, as the game gives it. It ends by itself.
        static readonly System.Reflection.MethodInfo sIgnite = HarmonyLib.AccessTools.Method(typeof(ElementalSystemBase), "AddBurningComponent", new[] { typeof(Entity), typeof(Entity), typeof(EntityCommandBuffer) });
        static readonly System.Reflection.MethodInfo sShock = HarmonyLib.AccessTools.Method(typeof(ElementalSystemBase), "AddElectrifiedComponent", new[] { typeof(Entity), typeof(Entity), typeof(EntityCommandBuffer) });
        public static void Catch(Entity me, Element what)
        {
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<BurningDamageSystem>(); var give = what == Element.Fire ? sIgnite : sShock; if (system == null || give == null) return;
            Do("couldn't pass on " + what, commands => give.Invoke(system, new object[] { me, Entity.Null, commands }));
        }

        static void Do(string failed, Action<EntityCommandBuffer> what)
        {
            var commands = new EntityCommandBuffer(Allocator.TempJob);
            try { what(commands); commands.Playback(Manager); }
            catch (Exception e) { Coop.Log.LogWarning("Harm: " + failed + ": " + e.GetBaseException()); }
            finally { commands.Dispose(); }
        }
    }
}
