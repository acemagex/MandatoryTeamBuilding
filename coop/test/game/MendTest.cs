// Test only. Three mends that nobody has seen in the game yet. Two are in a guest's game: I, knocks on parts that are joined, and A, the
// grapple's push at a loose part. A host does the same to compare: there the game's own way has to go on. The third is a host's: H, a
// canister that is destroyed after it was scrapped.
using System;
using System.Collections;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class MendTest
    {
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }

        // I: wears down three joined pieces the way a knock does. A guest's have to keep their strength, a host's lose some.
        public static IEnumerator Knock(Coop coop, Action<string> say)
        {
            var guest = coop.Share.Follows;
            if (guest) yield return Steps.Seconds(20);   // until the host's explosions and cuts have come through
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var pieces = Cutting.All().Where(p => p.Value != null && EntityBlueprintComponent.IsValid(p.Value.EntityBlueprintComponent) && manager.HasComponent<StructureGroupMember>(p.Value.Entity))
                .Select(p => manager.GetComponentData<StructureGroupMember>(p.Value.Entity)).Where(m => m.GroupIsValid).Select(m => m.GroupEntity).Distinct().ToArray()
                .Where(e => manager.Exists(e) && manager.HasComponent<ObjectIntegrityComponent>(e)).Select(e => new { Entity = e, Names = Campaign.Names(manager, e) }).Where(p => p.Names.Count >= 2)
                .OrderBy(p => p.Names.Count).ThenBy(p => p.Names.Min()).Take(3).ToArray();
            if (pieces.Length == 0) say("KNOCK: NOTHING, no joined piece here has a strength of its own");
            foreach (var piece in pieces)
            {
                if (!manager.Exists(piece.Entity)) { say("KNOCK: a piece is gone already"); continue; }
                var strength = manager.GetComponentData<ObjectIntegrityComponent>(piece.Entity); var kept = coop.Share.Fires.Kept;
                var took = VitalitySystem.TryModifyObjectIntegrity(piece.Entity, new ModifyObjectIntegrity { DamageType = AssetTypeID<DamageTypeAsset>.None, Amount = (strength.ValueMin - strength.Value) / 4, ModType = VitalityData.ModType.Relative });
                yield return Steps.Seconds(1);
                var now = manager.Exists(piece.Entity) && manager.HasComponent<ObjectIntegrityComponent>(piece.Entity) ? manager.GetComponentData<ObjectIntegrityComponent>(piece.Entity).Value : float.NaN;
                say("KNOCK on " + piece.Names.Count + " joined parts, one of them " + piece.Names[0].ToString("x") + ": the game took it " + took + ", strength " + strength.Value.ToString("F1") + " then " + now.ToString("F1") + ", kept whole " + (coop.Share.Fires.Kept - kept)
                    + Verdict(guest ? !took && now == strength.Value && coop.Share.Fires.Kept > kept : took && !(now >= strength.Value)));
            }
        }

        static int Rewards(EntityManager manager, Entity entity) { return manager.Exists(entity) && manager.HasComponent<SalvageableRewardBuffer>(entity) ? manager.GetBuffer<SalvageableRewardBuffer>(entity).Length : 0; }

        // In H these come first: only ten things are tried, and others that lie around are worth nothing too.
        static bool IsCanister(string name) { return new[] { "Fuel", "Oxygen", "O2" }.Any(name.Contains); }

        // H: scraps a thing that is worth nothing whole, as a canister of fuel is, and then destroys the scrap in the same frame as a joined
        // piece. The game alone has an error in every frame from there on, and doesn't count the piece (Campaign.BeforeLostValue).
        public static IEnumerator Canister(Coop coop, Action<string> say)
        {
            if (coop.Share.Follows) { say("CANISTER: NOTHING, a guest's game counts what the host's says"); yield break; }
            var system = World.DefaultGameObjectInjectionWorld.GetExistingSystem<SalvageableSystem>(); var manager = system.EntityManager;
            var whole = Cutting.All().Where(p => p.Value != null && EntityBlueprintComponent.IsValid(p.Value.EntityBlueprintComponent)).Select(p => new { Name = p.Key, What = p.Value.name, p.Value.Entity })
                .Where(p => manager.Exists(p.Entity) && manager.HasComponent<SalvageableComponent>(p.Entity) && Rewards(manager, p.Entity) == 0 && !(manager.HasComponent<StructureGroupMember>(p.Entity) && manager.GetComponentData<StructureGroupMember>(p.Entity).GroupIsValid)).OrderByDescending(p => IsCanister(p.What)).ToArray();
            say("CANISTER: " + whole.Length + " loose things here are worth nothing, " + whole.Count(p => IsCanister(p.What)) + " of them are canisters of fuel or oxygen");
            var tried = 0; var done = 0;
            foreach (var one in whole)
            {
                if (tried == 10 || done == 2) break;
                if (!manager.Exists(one.Entity)) continue;
                tried++;
                using (var commands = new EntityCommandBuffer(Unity.Collections.Allocator.TempJob)) { SalvageableUtility.MarkStructurePartAsScrapped(commands, manager, one.Entity, SalvagedBy.Other); commands.Playback(manager); }
                yield return Steps.Seconds(0.5f);
                SalvageableSystem.ProcessedSalvageableInfo record;
                if (Rewards(manager, one.Entity) == 0 || !system.DestroyedSalvageables.TryGetValue(one.Entity, out record) || record.Rewards != null) { say("CANISTER: " + one.What + " didn't get to the place that matters, exists " + manager.Exists(one.Entity)); continue; }
                var piece = Cutting.All().Where(p => p.Value != null && EntityBlueprintComponent.IsValid(p.Value.EntityBlueprintComponent) && manager.HasComponent<StructureGroupMember>(p.Value.Entity))
                    .Select(p => manager.GetComponentData<StructureGroupMember>(p.Value.Entity)).Where(m => m.GroupIsValid).Select(m => m.GroupEntity).Distinct().ToArray()
                    .Where(e => manager.Exists(e) && manager.HasComponent<SalvageableComponent>(e) && !system.DestroyedSalvageables.ContainsKey(e)).Select(e => new { Entity = e, Names = Campaign.Names(manager, e) }).Where(p => p.Names.Count >= 2)
                    .OrderBy(p => p.Names.Count).ThenBy(p => p.Names.Min()).FirstOrDefault();
                if (piece == null) { say("CANISTER: NOTHING, no joined piece is left"); yield break; }
                using (var commands = new EntityCommandBuffer(Unity.Collections.Allocator.TempJob))
                {
                    SalvageableUtility.MarkStructurePartAsDestroyed(commands, manager, one.Entity, SalvagedBy.Other);
                    SalvageableUtility.MarkStructureGroupAsDestroyed(commands, manager, piece.Entity, SalvagedBy.Other);
                    commands.Playback(manager);
                }
                for (var i = 0; i < 5; i++) yield return null;
                done++;
                var counted = system.DestroyedSalvageables.ContainsKey(piece.Entity); var waits = manager.Exists(one.Entity) && manager.HasComponent<PendingDestroySalvageable>(one.Entity);
                say("CANISTER " + one.What + " " + one.Name.ToString("x") + " and a piece of " + piece.Names.Count + " joined parts, five frames after: the piece is counted " + counted + ", the canister still waits " + waits + Verdict(counted && !waits));
            }
            if (done == 0) say("CANISTER: NOTHING, none of " + tried + " got to the place that matters");
        }

        const int PushButton = 70;   // the game's own number for it
        static class Its { public static readonly Private<GrapplingHook, bool> Can = new Private<GrapplingHook, bool>("mPushUnlocked"), Charged = new Private<GrapplingHook, bool>("mChargedPushUnlocked"); }   // upgrades, which a player may not have

        // A: pushes light loose parts away from 3 m off, with nothing on the rope and the push fully charged. They have to stay on their way.
        public static IEnumerator Push(Coop coop, Action<string> say)
        {
            if (coop.Share.Follows) yield return Steps.Seconds(20);
            BeamTest.Ready();
            AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(UnityEngine.Object.FindObjectOfType<EquipmentController>(), new object[] { EquipmentController.Equipment.GrappleHook });
            yield return Steps.Seconds(1.5f);
            var me = BeamTest.Body();
            if (OwnRopes.Tool == null || me == null) { say("PUSH: no grapple in hand" + Verdict(false)); yield break; }
            var can = Its.Can.Of(OwnRopes.Tool); var charged = Its.Charged.Of(OwnRopes.Tool);
            say("PUSH: this grapple can push " + can + ", with a charge " + charged);
            if (!can) { say("PUSH: NOTHING, this player hasn't the upgrade for it"); yield break; }
            var tried = 0;
            var loose = Cutting.All().Where(p => p.Value != null).Select(p => coop.Share.BodyOf(p.Key)).Where(b => b != null && !b.isKinematic && b.velocity.magnitude < 0.2f && b.mass > 2 && b.mass < 200).Distinct().OrderBy(b => Mathf.Abs(Mathf.Log(b.mass / 30))).Take(60).ToArray();
            foreach (var body in loose)
            {
                if (tried == 3) break;
                Vector3 way, from;
                if (body == null || body.velocity.magnitude > 0.2f || !Clear(body, out way, out from)) continue;   // again, as it has had time to get going
                tried++;
                for (var until = Time.time + 0.5f; Time.time < until && body != null; ) { from = body.worldCenterOfMass - way * 3; BeamTest.Aim(me, from, from + way); yield return null; }
                if (body == null) { say("PUSH: the part went away before it was pushed"); continue; }
                var name = coop.Share.NameOf(body); var kilos = body.mass; var turn = coop.Share.Hold.Turn(name);
                BeamTest.Press(PushButton);
                for (var until = Time.time + 1.5f; Time.time < until; ) { if (body != null) from = body.worldCenterOfMass - way * 3; BeamTest.Aim(me, from, from + way); yield return null; }
                if (body == null) { BeamTest.Release(); say("PUSH: the part went away before it was pushed"); continue; }
                var start = body.worldCenterOfMass; var speed = body.velocity.magnitude; var aside = Vector3.Cross(start - from, way).magnitude;   // so that a miss can be told from a push that did nothing
                BeamTest.Release();   // now it pushes: it looks for what is in front in the next frames
                for (var until = Time.time + 0.3f; Time.time < until; ) { BeamTest.Aim(me, from, from + way); yield return null; }
                var went = new float[3];
                for (var i = 0; i < went.Length; i++) { yield return Steps.Seconds(i == 0 ? 0.7f : 1); went[i] = body == null ? float.NaN : Vector3.Dot(body.worldCenterOfMass - start, way); }
                say("PUSH at " + name.ToString("x") + ", " + kilos.ToString("F0") + " kg, at " + speed.ToString("F1") + " m/s and " + aside.ToString("F1") + " m beside the aim: went " + went[0].ToString("F1") + " m in 1 s, " + went[1].ToString("F1") + " in 2, " + went[2].ToString("F1") + " in 3; the host has given it to this player: " + (coop.Share.Hold.Turn(name) != turn)
                    + Verdict(went[0] > 0.5f && went[1] > went[0] && went[2] > went[1] && (!coop.Share.Follows || coop.Share.Hold.Turn(name) != turn)));
            }
            if (tried == 0) say("PUSH: NOTHING, none of " + loose.Length + " light loose parts has room around it");
        }

        // A place 3 m from the part with a free line to it, and 8 m of room behind it.
        static bool Clear(Rigidbody body, out Vector3 way, out Vector3 from)
        {
            way = from = Vector3.zero; RaycastHit hit;
            for (var i = 0; i < 40; i++)
            {
                var turn = i * 2.399963f; var up = 1 - 2 * (i + 0.5f) / 40; var flat = Mathf.Sqrt(1 - up * up);
                way = new Vector3(Mathf.Cos(turn) * flat, up, Mathf.Sin(turn) * flat); from = body.worldCenterOfMass - way * 3;
                if (Physics.CheckSphere(from, 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(from, way, out hit, 3.5f, ~0, QueryTriggerInteraction.Ignore) || hit.rigidbody != body) continue;
                if (!body.SweepTest(way, out hit, 8, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }
    }
}
