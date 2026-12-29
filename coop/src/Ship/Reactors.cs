// Reactors, and catching up with what happened before this player came.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Sharing
    {
        // Whoever joins late gets every cut and broken joint at once, as if it all happened now. The game then sounds the alarm
        // for things that were over long ago. Worse, a reactor that comes loose starts to melt down, and only putting it on the
        // barge stops that, which a joining PC never does itself. So the host tells which reactors are fine and what is on the barge.
        HashSet<ulong> mSafe = new HashSet<ulong>();
        ulong[] mSafeSent = new ulong[0];
        readonly HashSet<ulong> mCooled = new HashSet<ulong>();
        readonly Dictionary<ulong, float> mMeltsSince = new Dictionary<ulong, float>();
        bool mQuiet, mToldSafe, mCaughtOnce;
        float mNextSafe, mQuietFrom, mBusyAt;
        public int Calmed, Hushed;
        const float QuietAfter = 3, QuietMost = 60, MeltGrace = 3;   // seconds. Grace: a reactor may start here a little before it does on the host
        static readonly System.Reflection.MethodInfo sCool = AccessTools.Method(typeof(ElementalSalvageableSystem), "RemoveElementalComponents", new[] { typeof(Entity), typeof(EntityCommandBuffer) });

        void GoQuiet() { mQuiet = true; mToldSafe = mCaughtOnce = false; mQuietFrom = mBusyAt = Time.realtimeSinceStartup; }

        // Catching up with the ship as it is on the host: nothing that goes off now is news.
        public static bool Quiet { get { return sNow != null && sNow.Follows && sNow.mQuiet; } }
        public static void Hush() { if (sNow != null) sNow.Hushed++; }

        static List<KeyValuePair<ulong, bool>> Reactors()   // by name, and whether it is melting down
        {
            var found = new List<KeyValuePair<ulong, bool>>();
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<ReactorComponent>(), ComponentType.ReadOnly<StructurePart>());
            var entities = query.ToEntityArray(Allocator.TempJob);
            try
            {
                foreach (var entity in entities.ToArray())
                {
                    var name = NameOf(manager, entity);
                    if (name != 0) found.Add(new KeyValuePair<ulong, bool>(name, manager.HasComponent<ActiveReactorComponent>(entity)));
                }
            }
            finally { entities.Dispose(); query.Dispose(); }
            return found;
        }

        static ulong[] FindSafe()
        {
            return Reactors().Where(r => !r.Value).Select(r => r.Key).Concat(Campaign.OnBarge.Where(n => Cutting.Find(n) != null)).Concat(new[] { 0ul }).Distinct().OrderBy(n => n).Take(5000).ToArray();   // 0 is no part: a list can't be empty
        }

        void SendSafe()
        {
            if (Time.realtimeSinceStartup < mNextSafe) return;
            mNextSafe = Time.realtimeSinceStartup + 0.5f;
            var safe = FindSafe();
            if (safe.SequenceEqual(mSafeSent)) return;
            mSafeSent = safe;
            mSend(Msg.Safe, new PartsGone { Visit = Log.Visit, Parts = safe }.ToBytes());
        }

        void KeepSafe()
        {
            var now = Time.realtimeSinceStartup;
            if (!CaughtUp && !mCaughtOnce || !mToldSafe) mBusyAt = now; else mCaughtOnce = true;   // only the first time: someone may well go on cutting
            if (mQuiet && (now - mBusyAt > QuietAfter || now - mQuietFrom > QuietMost))
            {
                mQuiet = false;
                mLog.LogInfo("Sharing: caught up after " + (now - mQuietFrom).ToString("F0") + " s, " + Hushed + " alarms and notices of the past not shown, " + Calmed + " parts calmed down");
            }
            if (now < mNextSafe || !CaughtUp || mSafe.Count == 0) return;
            mNextSafe = now + 0.5f;
            var reactors = Reactors();
            foreach (var reactor in reactors)
            {
                float since;
                if (!reactor.Value || !mSafe.Contains(reactor.Key)) { mMeltsSince.Remove(reactor.Key); continue; }
                if (!mMeltsSince.TryGetValue(reactor.Key, out since)) mMeltsSince[reactor.Key] = since = now;
                if (mQuiet || now - since > MeltGrace) Cool(reactor.Key, "a reactor that isn't melting down on the host's PC");
            }
            foreach (var name in mSafe) if (!mCooled.Contains(name) && !reactors.Any(r => r.Key == name) && Cutting.Find(name) != null) Cool(name, null);   // on the barge: no longer on fire, electrified or leaking
        }

        void Cool(ulong name, string why)
        {
            var part = Cutting.Find(name);
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<ElementalSalvageableSystem>();
            mCooled.Add(name); mMeltsSince.Remove(name);
            if (part == null || system == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) return;
            var commands = new EntityCommandBuffer(Allocator.TempJob);
            try { sCool.Invoke(system, new object[] { part.Entity, commands }); commands.Playback(part.EntityManager); Calmed++; }
            catch (Exception e) { mLog.LogWarning("Sharing: couldn't calm " + name.ToString("x") + " down: " + e); }
            finally { commands.Dispose(); }
            if (why != null) mLog.LogInfo("Sharing: calmed down " + name.ToString("x") + ", " + why);
        }

        static bool BeforeNotice(ref bool __result) { if (!Quiet) return true; Hush(); __result = false; return false; }
        static bool BeforeReactorBox() { return !Quiet; }
    }
}
