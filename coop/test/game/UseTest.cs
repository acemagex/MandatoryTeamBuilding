// Test only. Lists everything in a ship that a player can use (doors, switches, breakers...) and what using it does.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    static class UseTest
    {
        static string Path(Transform t, Transform top) { var text = t.name; while (t != top && t.parent != null) { t = t.parent; text = t.name + "/" + text; } return text.Replace("(Clone)", ""); }

        static IEnumerable<string> Calls(GameObject on)
        {
            foreach (var script in on.GetComponents<MonoBehaviour>())
            {
                if (script == null || script is InteractableObject) continue;
                var any = false;
                for (var type = script.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                    foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (!typeof(UnityEventBase).IsAssignableFrom(field.FieldType)) continue;
                        var ev = field.GetValue(script) as UnityEventBase;
                        for (var i = 0; ev != null && i < ev.GetPersistentEventCount(); i++)
                        {
                            any = true;
                            var target = ev.GetPersistentTarget(i);
                            yield return script.GetType().Name + "." + field.Name + " -> " + (target == null ? "nothing" : target.GetType().Name + " " + target.name) + "." + ev.GetPersistentMethodName(i);
                        }
                    }
                if (!any) yield return script.GetType().Name;
            }
        }

        public static void Survey(Action<string> say)
        {
            var all = Resources.FindObjectsOfTypeAll<InteractableObject>().Where(o => o.gameObject.scene.IsValid()).ToArray();
            say("Usable things: " + all.Length);
            foreach (var kind in all.GroupBy(o => (o.Asset == null ? "no asset" : o.Asset.name) + " | " + Path(o.transform, o.StructurePartParent == null ? o.transform.root : o.StructurePartParent.transform)).OrderBy(g => g.Key))
            {
                var one = kind.First();
                var part = one.StructurePartParent;
                var own = one.GetComponent<EntityBlueprintComponent>();
                var text = "USE " + kind.Count() + "x " + kind.Key;
                if (one.Asset != null)
                {
                    var d = one.Asset.Data;
                    text += " | " + d.ActivationType + ", " + d.ProgressType + " " + d.InteractionTime + " s" + (d.HasLimitedUses ? ", uses " + d.Uses : "") + (d.DestroyOnComplete ? ", destroyed" : "") + (d.ChargeCurrencyPerUse ? ", costs " + d.Cost : "");
                }
                text += " | part " + (part == null ? "none" : Cutting.NameOf(part) == 0 ? "not shared" : "shared, " + part.GetComponentsInChildren<InteractableObject>(true).Length + " in it");
                text += " | id " + (own == null ? "none" : own.LastKnownShipMemberID.IsValid().ToString());
                text += " | " + string.Join("; ", Calls(one.gameObject).ToArray());
                say(text);
            }
            var world = Unity.Entities.World.DefaultGameObjectInjectionWorld.EntityManager;
            foreach (var part in Cutting.All())
            {
                if (!EntityBlueprintComponent.IsValid(part.Value.EntityBlueprintComponent) || !world.HasComponent<BBI.Unity.Game.Door>(part.Value.Entity)) continue;
                var door = world.GetComponentData<BBI.Unity.Game.Door>(part.Value.Entity);
                say("DOOR " + part.Key.ToString("x") + " " + part.Value.name + " " + door.CurrentState + " wants " + door.DesiredState + ", locked " + world.HasComponent<DoorLocked>(part.Value.Entity));
            }
            var doors = world.CreateEntityQuery(typeof(BBI.Unity.Game.Door));
            say("Doors in all: " + doors.CalculateEntityCount());
            doors.Dispose();
        }
    }
}
