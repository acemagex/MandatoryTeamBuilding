// Explosions happen on the host's PC only. The others see and hear them, and are pushed and hurt by them.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using static ShipCoop.Vectors;

namespace ShipCoop
{
    public sealed partial class Sharing
    {
        public int Defused;                                // for the log

        // Tanks and reactors only explode on the host's PC. What that does to the ship arrives like any other change.
        static void BeforeExplosions(ExplosionSystem __instance)
        {
            if (sNow == null || !sNow.Follows) return;
            try { sNow.Defuse(__instance.EntityManager, Its.Exploded.Of(__instance)); sNow.Defuse(__instance.EntityManager, Its.ExplodedReactors.Of(__instance)); }
            catch (Exception e) { sNow.mLog.LogWarning("Sharing: couldn't stop an explosion: " + e); }
        }

        void Defuse(EntityManager manager, EntityQuery query)
        {
            if (query.IsEmptyIgnoreFilter) return;
            var entities = query.ToEntityArray(Allocator.TempJob);
            try
            {
                foreach (var entity in entities.ToArray())
                {
                    if (!manager.HasComponent<StructurePart>(entity) || Cutting.NameOf(manager.GetComponentObject<StructurePart>(entity)) == 0) continue;
                    manager.RemoveComponent<ExplodedComponent>(entity);
                    if (manager.HasComponent<FreezingComponent>(entity)) manager.RemoveComponent<FreezingComponent>(entity);   // or it would go on giving off cold
                    Defused++;
                }
            }
            finally { entities.Dispose(); }
        }

        // The flash and the bang come from the host, as a joining PC often doesn't know that something exploded.
        public int Blasts, Pushed;
        static ExplosiveForceSettings sForce;   // of the explosion the game is working on; it does one at a time
        static ExplosiveDamageSettings sDamage;
        static ExplosiveComponent sTank;
        static readonly System.Reflection.MethodInfo sDamagePlayer = AccessTools.Method(typeof(ExplosionSystem), "DamagePlayer");
        public int Hurt;

        static void BeforeExploded(ExplosionSystem __instance, Entity __0)
        {
            sForce = new ExplosiveForceSettings(); sDamage = new ExplosiveDamageSettings(); sTank = new ExplosiveComponent();
            if (sNow == null || sNow.Follows) return;
            if (__instance.EntityManager.HasComponent<ExplosiveForceSettings>(__0)) sForce = __instance.EntityManager.GetComponentData<ExplosiveForceSettings>(__0);
            if (__instance.EntityManager.HasComponent<ExplosiveDamageSettings>(__0)) sDamage = __instance.EntityManager.GetComponentData<ExplosiveDamageSettings>(__0);
            if (__instance.EntityManager.HasComponent<ExplosiveComponent>(__0)) sTank = __instance.EntityManager.GetComponentData<ExplosiveComponent>(__0);
        }

        // As the game does to its own player.
        void PushPlayer(Blast blast)
        {
            var me = blast.Push <= 0 ? null : Doing.MyBody();
            if (me == null || Vector3.Distance(me.position, V(blast.At)) > blast.Reach) return;
            me.AddExplosionForce(blast.Push, V(blast.At), blast.Reach, 0, ForceMode.Impulse);
            View.Did(Cause.Blast, blast.Push);
            if (Pushed++ < 5) mLog.LogInfo("Sharing: an explosion pushed this player, force " + blast.Push.ToString("F0") + " from " + Vector3.Distance(me.position, V(blast.At)).ToString("F1") + " of " + blast.Reach.ToString("F0") + " m");
        }

        // The game's kind of damage, by its number. Its own ways of making one are not open to mods.
        internal static AssetTypeID<DamageTypeAsset> Kind(int[] n)
        {
            object kind = default(AssetTypeID<DamageTypeAsset>);
            Blazes.Kind.Set(kind, new Unity.Mathematics.int4(n[0], n[1], n[2], n[3]));
            return (AssetTypeID<DamageTypeAsset>)kind;
        }

        // The explosion happened on the host's PC only, so this player's own game never hurts them for it: done here the way
        // the game does it, by the game's own damage, so that suits, careers and the death screen work as usual.
        void HurtPlayer(Blast blast, ExplosionSystem system)
        {
            if (blast.Hurt == 0 || blast.HurtReach <= 0 || sDamagePlayer == null) return;
            var me = Doing.MyBody();
            if (me == null || Vector3.Distance(me.position, V(blast.At)) > blast.HurtReach) return;
            Entity player;
            if (!system.TryGetSingletonEntity<SingletonLocalPlayer>(out player)) return;
            var settings = new ExplosiveDamageSettings { PlayerExplosionDamage = blast.Hurt, PlayerDamageRadius = blast.HurtReach, DamageType = Kind(blast.HurtKind) };
            // The game's own damage goes into a list that the explosion system hands on only as it works through explosions
            // of its own, which a joining PC never has: taken from there and put on the player as the game does.
            var commands = new EntityCommandBuffer(Allocator.TempJob);
            try
            {
                sDamagePlayer.Invoke(system, new object[] { settings, Entity.Null, player });
                var pending = Blazes.PendingHealth.Of(system);
                List<ModifyHealth> changes;
                if (pending == null || !pending.TryGetValue(player, out changes)) return;
                pending.Remove(player);
                var buffer = ECSExtensions.GetOrCreateBuffer<ModifyHealth>(commands, system.EntityManager, player);
                foreach (var change in changes) buffer.Add(change);
                commands.Playback(system.EntityManager);
            }
            catch (Exception e) { mLog.LogWarning("Sharing: couldn't hurt this player by an explosion: " + e.GetBaseException()); return; }
            finally { commands.Dispose(); }
            if (Hurt++ < 5) mLog.LogInfo("Sharing: an explosion hurt this player, " + blast.Hurt.ToString("F0") + " from " + Vector3.Distance(me.position, V(blast.At)).ToString("F1") + " of " + blast.HurtReach.ToString("F1") + " m");
        }

        static void BeforeEffects(ExplosionSystem __instance)
        {
            if (sNow == null || sNow.Follows) return;
            try
            {
                foreach (var effect in Blazes.Effects.Of(__instance))
                {
                    var name = Blazes.Prefab.Of(effect);
                    sNow.Blasts++;
                    sNow.mSend(Msg.Blast, new Blast { Visit = sNow.Log.Visit, Effect = new[] { name.x, name.y, name.z, name.w }, At = V(Blazes.At.Of(effect)), Size = V(Blazes.Size.Of(effect)), Push = sForce.PlayerExplosionForce, Reach = sForce.PlayerForceRadius,
                        Splash = Cold.Kind(sTank.ExplosiveType), SplashReach = Mathf.Clamp(sTank.ElementalBounds, 0, 100),
                        Hurt = sDamage.PlayerExplosionDamage, HurtReach = sDamage.PlayerDamageRadius, HurtKind = new[] { sDamage.DamageType.AssetID.x, sDamage.DamageType.AssetID.y, sDamage.DamageType.AssetID.z, sDamage.DamageType.AssetID.w } }.ToBytes());
                }
            }
            catch (Exception e) { sNow.mLog.LogWarning("Sharing: couldn't tell the others about an explosion: " + e); }
        }

        public void Show(Blast blast)
        {
            if (blast.Visit != Log.Visit) return;
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<ExplosionSystem>();
            if (system == null) return;
            Blasts++;
            PushPlayer(blast);
            HurtPlayer(blast, system);
            var me = Doing.MyBody();
            if (me != null) Cold.Splash(blast, me.position);
            var effect = Activator.CreateInstance(Blazes.Effect);
            Blazes.Prefab.Set(effect, new Unity.Mathematics.int4(blast.Effect[0], blast.Effect[1], blast.Effect[2], blast.Effect[3]));
            Blazes.At.Set(effect, V(blast.At));
            Blazes.Turn.Set(effect, Quaternion.identity);
            Blazes.Size.Set(effect, V(blast.Size));
            var shown = AccessTools.Method(typeof(ExplosionSystem), "SpawnExplosionAsync").Invoke(system, new[] { effect }) as System.Threading.Tasks.Task<Carbon.Core.Unity.FXElement>;
            if (Blasts <= 3 && shown != null) shown.ContinueWith(t => mLog.LogInfo("Sharing: an explosion " + (t.IsFaulted ? "couldn't be shown: " + t.Exception.InnerException : "was " + (ReferenceEquals(t.Result, null) ? "not " : "") + "shown")));
        }

        // For tests: sets off everything that can explode. Returns how many.
        public int BlowUp()
        {
            var count = 0;
            foreach (var part in Cutting.All().ToArray())
            {
                if (!EntityBlueprintComponent.IsValid(part.Value.EntityBlueprintComponent)) continue;
                var manager = part.Value.EntityManager;
                if (!manager.HasComponent<ExplosiveComponent>(part.Value.Entity) || manager.HasComponent<ExplodedComponent>(part.Value.Entity)) continue;
                manager.AddComponentData(part.Value.Entity, new ExplodedComponent { Time = Time.time });
                count++;
            }
            return count;
        }

        static class Blazes   // what explosions look like and do to a player. Without these, cuts and parts can still be shared
        {
            public static readonly Private<System.Collections.IList> Effects = new Private<System.Collections.IList>(typeof(ExplosionSystem), "mPendingExplosionFXs");
            public static readonly Type Effect = AccessTools.Inner(typeof(ExplosionSystem), "PendingExplosionFX");   // the game keeps it to itself
            public static readonly Private<Unity.Mathematics.int4> Prefab = new Private<Unity.Mathematics.int4>(Effect, "FXPrefabGuid");
            public static readonly Private<Vector3> At = new Private<Vector3>(Effect, "Position"), Size = new Private<Vector3>(Effect, "Size");
            public static readonly Private<Quaternion> Turn = new Private<Quaternion>(Effect, "Rotation");
            public static readonly Private<ExplosionSystem, Dictionary<Entity, List<ModifyHealth>>> PendingHealth = new Private<ExplosionSystem, Dictionary<Entity, List<ModifyHealth>>>("mPendingHealthChanges");
            public static readonly Private<Unity.Mathematics.int4> Kind = new Private<Unity.Mathematics.int4>(typeof(AssetTypeID<DamageTypeAsset>), "AssetID");
        }
    }
}
