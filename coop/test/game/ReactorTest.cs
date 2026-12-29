// Tests with the ship's reactor: taken loose, put on the barge, and what someone who joins afterwards sees of it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class ReactorTest
    {
        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        static StructurePart[] Parts(bool active)
        {
            var manager = Manager;
            var query = active ? manager.CreateEntityQuery(ComponentType.ReadOnly<ReactorComponent>(), ComponentType.ReadOnly<ActiveReactorComponent>(), ComponentType.ReadOnly<StructurePart>())
                               : manager.CreateEntityQuery(ComponentType.ReadOnly<ReactorComponent>(), ComponentType.ReadOnly<StructurePart>());
            var found = new List<StructurePart>();
            var entities = query.ToEntityArray(Allocator.TempJob);
            try { foreach (var entity in entities.ToArray()) { var part = manager.GetComponentObject<StructurePart>(entity); if (part != null && Cutting.NameOf(part) != 0) found.Add(part); } }
            finally { entities.Dispose(); query.Dispose(); }
            return found.ToArray();
        }

        static string State()
        {
            var text = "reactors " + Parts(false).Length + ", melting down " + Parts(true).Length;
            foreach (var part in Parts(false).Take(1))
            {
                var group = Sharing.Current == null ? 0 : Sharing.Current.GroupSize(Cutting.NameOf(part));
                text += ", in a group of " + group + ", gone from its joint: " + (part.BreakableJoint == null);
                if (!Manager.HasComponent<ReactorDisconnectDataComponent>(part.Entity)) { text += ", no connections"; continue; }
                var c = Manager.GetComponentData<ReactorDisconnectDataComponent>(part.Entity);
                text += ", power " + (bool)c.ReceivesElectricity + " waiting " + (bool)c.AwaitingElectricalConnection + ", coolant " + (bool)c.ReceivesCryo + " waiting " + (bool)c.AwaitingCryoConnection + ", fuel " + (bool)c.ReceivesFuel + " waiting " + (bool)c.AwaitingFuelConnection + ", both " + (bool)c.MeltdownWhenDisconnectedFromCryoAndFuel;
            }
            return text;
        }

        // How much strength it has left, from 0 to 1. That is what its box shows.
        static float Left(StructurePart part)
        {
            if (!Manager.HasComponent<ObjectIntegrityComponent>(part.Entity)) return 1;
            var strength = Manager.GetComponentData<ObjectIntegrityComponent>(part.Entity);
            return strength.ValueMax <= strength.ValueMin ? 1 : (strength.Value - strength.ValueMin) / (strength.ValueMax - strength.ValueMin);
        }

        static class Its { public static readonly Private<ReactorUIController, bool> Shown = new Private<ReactorUIController, bool>("mIsActive"); }

        // Hosting: takes every reactor loose and puts it on the barge, as a good shipbreaker does.
        public static IEnumerator Take(Coop coop, Action<string> say)
        {
            yield return Steps.Seconds(10);   // a guest who is played this in time (run 280) has to be there before it happens
            say("Reactor at first: " + State());
            foreach (var part in Parts(false)) say("Near the reactor: " + string.Join(", ", Cutting.All().Where(p => p.Value != null).OrderBy(p => Vector3.Distance(p.Value.transform.position, part.transform.position)).Take(16).Select(p => p.Value.name).ToArray()));
            foreach (var part in Parts(false))
            {
                if (part.BreakableJoint == null) { say("This reactor has no joints to break"); continue; }
                var commands = new EntityCommandBuffer(Allocator.TempJob);
                try { part.BreakableJoint.BreakAllJoints(BreakableJointComponent.ForceAppliedBy.Grapple, commands); commands.Playback(part.EntityManager); }
                finally { commands.Dispose(); }
                yield return Steps.Seconds(2);
                for (var until = Time.time + 20; Time.time < until && part != null && Left(part) > 0.97f; ) yield return null;   // until a guest can see it going down
                say("Reactor taken loose: " + State() + ", " + (100 * Left(part)).ToString("F1") + " percent left");
                var name = Cutting.NameOf(part);
                commands = new EntityCommandBuffer(Allocator.TempJob);
                try { SalvageableUtility.MarkStructurePartAsSalvaged(commands, Manager, part.Entity, false, SalvagedBy.Barge, null); commands.Playback(Manager); }
                finally { commands.Dispose(); }
                yield return Steps.Seconds(4);
                say("Reactor on the barge, still there: " + (Cutting.Find(name) != null) + ", " + State());
            }
        }

        // Joining afterwards (-AllAtOnce): it is on the barge by then, and keeps calm. Or being there: then it melts down here as well,
        // with its box and the host's strength, until it is on the barge.
        public static IEnumerator Watch(Coop coop, string folder, Action<string> say)
        {
            var there = Environment.GetEnvironmentVariable("SHIPCOOP_ATONCE") != "1"; var melted = false; var box = false; var least = 1f;
            for (var i = 0; i < (there ? 50 : 25); i++)
            {
                if (i == 20) { BeamTest.Ready(); var body = BeamTest.Body(); body.rotation = Quaternion.Euler(0, 40, 0) * body.rotation; say("Turned the view by 40 degrees"); }   // the log should say so
                if (i < 12 || i % 6 == 0) say("Reactor after " + i + " s: " + State() + ", steps " + coop.Share.Log.Steps);
                if (i == 1 || i == 12 || i == 23) ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-" + (i == 1 ? 3 : i == 12 ? 4 : 5) + ".png"));
                for (var j = 0; j < 4; j++)
                {
                    foreach (var part in Parts(true)) { if (!melted) say("Reactor melts down here after " + i + " s"); melted = true; least = Mathf.Min(least, Left(part)); }
                    var shows = UnityEngine.Object.FindObjectOfType<ReactorUIController>();
                    if (shows != null && Its.Shown.Of(shows) && !box) { box = true; yield return Steps.Seconds(1); ScreenCapture.CaptureScreenshot(Path.Combine(folder, "shot-reactor.png")); }
                    yield return Steps.Seconds(0.25f);
                }
            }
            var seen = !there || melted && box && least < 0.99f;
            if (there) say("Reactor for a guest who was there: melted down " + melted + ", its box " + box + ", " + (100 * least).ToString("F1") + " percent left at the least");
            say("Reactor in the end: " + State() + ". RESULT " + (Parts(true).Length == 0 && seen ? "PASS" : "FAIL"));
        }
    }
}
