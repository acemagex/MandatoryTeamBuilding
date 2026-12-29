// Parts that burn up or are melted by the stinger. What is gone is the host's decision.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Sharing
    {
        // Fire spreads by itself on every PC, and not quite alike. Only what burns up on the host's PC is gone; here it goes out.
        static readonly System.Reflection.MethodInfo sPutOut = AccessTools.Method(typeof(ElementalSystemBase), "RemoveBurningComponent", new[] { typeof(Entity) });
        public int PutOut;
        static bool BeforeBurnt(BurningTimerSystem __instance, Entity __0)
        {
            if (sNow == null || !sNow.Follows) return true;
            try
            {
                var name = NameOf(__instance.EntityManager, __0);
                if (name == 0) return true;
                var burns = Fires.HostBurns(name);   // then it goes on here as well, until the host says otherwise
                if (!burns) sPutOut.Invoke(__instance, new object[] { __0 });
                var timer = __instance.EntityManager.GetComponentData<BurningTimerComponent>(__0);
                timer.RemainingTime = timer.InitialTime;   // it may still be hot enough to catch fire again
                __instance.EntityManager.SetComponentData(__0, timer);
                if (!burns && sNow.PutOut++ < 5) sNow.mLog.LogInfo("Sharing: " + name.ToString("x") + " burned up here, but not on the host's PC, so it stays");
                var part = Cutting.Find(name);
                var skin = part == null ? null : part.GetComponent<MeshRenderer>();
                if (skin == null) return false;
                var looks = new MaterialPropertyBlock();
                skin.GetPropertyBlock(looks);
                foreach (var look in Burns.Looks) looks.SetFloat(look.Of(null), 0);
                skin.SetPropertyBlock(looks);
                return false;
            }
            catch (Exception e) { sNow.mLog.LogWarning("Sharing: couldn't put out a fire: " + e); return true; }
        }

        // ---- Burning with the stinger

        ulong mBurning, mDone;
        float mBurnedAt, mNextBurn;
        static void AfterStinger(ScalpelController __instance) { try { var target = __instance.Target; if (sNow != null && target != null && target.IsValid) sNow.WatchBurn(target.Part); } catch (Exception e) { sNow.mLog.LogWarning("Sharing: " + e); } }

        // The stinger melts the whole group a part is in, so the game keeps count on the group.
        static Entity Melts(StructurePart part)
        {
            var manager = part.EntityManager;
            if (manager.HasComponent<StructureGroupMember>(part.Entity))
            {
                var group = manager.GetComponentData<StructureGroupMember>(part.Entity).GroupEntity;
                if (manager.Exists(group)) return group;
            }
            return part.Entity;
        }

        void WatchBurn(StructurePart part)
        {
            var name = Cutting.NameOf(part);
            if (name == 0 || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) return;
            var manager = part.EntityManager;
            var entity = Melts(part);
            if (!manager.HasComponent<VaporizationComponent>(entity)) return;
            var burn = manager.GetComponentData<VaporizationComponent>(entity);
            if (burn.IsDissolving || !(burn.MaxVaporization > 0)) return;   // already said
            mBurning = name; mBurnedAt = Time.time;
            if (!Follows) TouchGroup(name, 0);
            var done = burn.VaporizationAmount >= burn.MaxVaporization;
            if (Time.time < mNextBurn && !(done && name != mDone)) return;
            mDone = done ? name : 0;
            mNextBurn = Time.time + 0.05f;
            if (done && Follows && !mMelting.ContainsKey(name)) mMelting[name] = new Melting { Until = Time.realtimeSinceStartup + MeltTimeout, Latest = Time.realtimeSinceStartup + MeltLatest };   // only with a question the host will get
            if (Follows) mBurns[0]++;
            if (done && Coop.Instance.List != null) Coop.Instance.List.Melted();
            mSend(Msg.Burn, new Burning { Visit = Log.Visit, Part = name, Amount = burn.VaporizationAmount, Max = burn.MaxVaporization }.ToBytes());
        }

        // Joining: what this player has melted through starts to dissolve at once, as it would on the host's PC. That takes
        // longer than an answer from the host, who may have cut it up or lost it meanwhile. It is only really gone once the
        // host agrees, and it comes back if the host doesn't.
        sealed class Melting { public float Until, Latest; public bool Agreed; }
        const float MeltTimeout = 4, MeltLatest = 30;
        readonly Dictionary<ulong, Melting> mMelting = new Dictionary<ulong, Melting>();
        int mMelted, mMeltWaits, mMeltsBack;

        void HoldMelting()
        {
            if (mMelting.Count == 0) return;
            foreach (var name in mMelting.Keys.ToArray())
            {
                var melting = mMelting[name];
                var part = Cutting.Find(name);
                // The answer may be behind other news that this PC is still working through.
                if (mWaiting.Behind) melting.Until = Mathf.Min(melting.Latest, Mathf.Max(melting.Until, Time.realtimeSinceStartup + 1.5f));
                var late = Time.realtimeSinceStartup > melting.Until;
                if (melting.Agreed || part == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) { if (melting.Agreed) mMelted++; mMelting.Remove(name); continue; }
                var manager = part.EntityManager;
                var entity = Melts(part);
                if (!manager.HasComponent<VaporizationComponent>(entity)) { if (late) mMelting.Remove(name); continue; }
                var now = manager.GetComponentData<VaporizationComponent>(entity);
                if (!now.IsDissolving) { if (late) mMelting.Remove(name); continue; }
                if (late)
                {
                    // The game cools it down and tidies up.
                    now.IsDissolving = false; now.DissolveAmount = 0; now.VaporizationAmount = now.MaxVaporization * 0.5f;
                    manager.SetComponentData(entity, now);
                    mMelting.Remove(name);
                    mMeltsBack++;
                    mLog.LogInfo("Sharing: the host didn't agree that " + name.ToString("x") + " melted, so it stays. " + mWaiting.Count + " messages waiting" + string.Concat(mWaiting.All().Take(1).Select(f => ", first " + f.Type).ToArray()) + ", " + mExpected.Count + " cuts going on");
                    continue;
                }
                var last = DissolveTime(now.Type) - Time.deltaTime * 1.01f;   // the game adds this frame's time after us
                if (now.DissolveAmount < last) continue;
                now.DissolveAmount = last;
                manager.SetComponentData(entity, now);
                mMeltWaits++;
            }
        }

        static float DissolveTime(BBI.Unity.VaporizationType type)
        {
            BBI.Unity.VaporizationDefinition definition;
            return Main.Instance.MainSettings.VaporizationSettings.TryGetVaporizationDefinition(type, out definition) ? definition.DissolveTime : 0;
        }

        bool Burn(Burning burn)
        {
            var part = Cutting.Find(burn.Part);
            if (part == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) { if (!Follows) Refused++; return false; }
            var manager = part.EntityManager;
            var entity = Melts(part);
            var had = manager.HasComponent<VaporizationComponent>(entity);
            var now = had ? manager.GetComponentData<VaporizationComponent>(entity) : new VaporizationComponent { Type = BBI.Unity.VaporizationType.Scalpel };
            if (now.IsDissolving) return true;
            now.ModifiedThisFrame = true;
            now.MaxVaporization = burn.Max;
            now.VaporizationAmount = Mathf.Max(now.VaporizationAmount, burn.Amount);
            if (had) manager.SetComponentData(entity, now); else manager.AddComponentData(entity, now);
            return true;
        }

        // For tests: melts a part, or the group it is in, the way the stinger does.
        public System.Collections.IEnumerator Melt(StructurePart part, float seconds)
        {
            for (var left = seconds * 2; left > 0 && part != null && EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent); left -= Time.deltaTime)
            {
                var manager = part.EntityManager;
                var entity = Melts(part);
                var had = manager.HasComponent<VaporizationComponent>(entity);
                var now = had ? manager.GetComponentData<VaporizationComponent>(entity) : new VaporizationComponent { Type = BBI.Unity.VaporizationType.Scalpel };
                if (now.IsDissolving) yield break;
                now.ModifiedThisFrame = true;
                now.VaporizationAmount += Time.deltaTime;
                now.MaxVaporization = seconds;
                if (had) manager.SetComponentData(entity, now); else manager.AddComponentData(entity, now);
                WatchBurn(part);
                yield return null;
            }
        }

        static class Burns   // what a part looks like that burns up. By itself, or a missing name for explosions would let parts burn up here
        {
            public static readonly Private<int>[] Looks = { new Private<int>(typeof(BurningTimerSystem), "sDissolveBlendID"), new Private<int>(typeof(BurningTimerSystem), "sEmissiveDissolveID") };   // static ones, so of nobody
        }
    }
}
