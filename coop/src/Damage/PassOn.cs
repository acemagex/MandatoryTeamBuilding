// This player catches fire or current from another one next to them, where the host allows that players hurt each other. The game then does the rest, as with
// anything else that burns or is live.
using System.Collections.Generic;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class PassOn
    {
        static readonly Spreading sSpreading = new Spreading();
        static readonly List<Spreading.Near> sNear = new List<Spreading.Near>();

        public static int Caught;   // for tests

        // In every frame in which this player can be hurt.
        public static void Update(Entity me)
        {
            var coop = Coop.Instance; var eyes = LynxCameraController.MainCameraTransform; if (eyes == null || Hitting.SafeLeft > 0) return;
            sNear.Clear();
            foreach (var id in coop.Visible())
            {
                var has = Suffering.Shown(id).Element;
                if (has == Element.Fire || has == Element.Current) sNear.Add(new Spreading.Near { Player = id, Has = has, Gap = Bumping.Gap(eyes, coop.BodyOf(id)) });
            }
            var m = World.DefaultGameObjectInjectionWorld.EntityManager;
            var from = sSpreading.Step(m.HasComponent<BurningComponent>(me), m.HasComponent<ElectrifiedComponent>(me), sNear, Session.Now, out var what);
            if (from == Hurt.Nobody) return;
            Caught++; Noticing.Caught(what, from); Injury.Catch(me, what);
            coop.Log.LogInfo("Harm: this player catches " + (what == Element.Fire ? "fire" : "a shock") + " from " + coop.NameOf(from));
            coop.Tell(what == Element.Fire ? coop.NameOf(from) + " set you on fire." : "You got a shock from " + coop.NameOf(from) + ".", 3);
        }

        public static void Forget() { sSpreading.Forget(); }
    }
}
