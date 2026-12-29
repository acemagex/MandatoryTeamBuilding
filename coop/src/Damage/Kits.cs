// Every kit that this player buys at the kiosk or takes from the ship goes into the log: which one, what it did to the suit and to the health, and how many wounds were open before and after it. The owner saw
// kits that didn't seem to close wounds, and the logs said nothing about them (25 December 2026). Only a patch kit closes any. A med kit stops stumps from bleeding, and whoever takes one with a wound open is told
// that the suit still is.
using System.Collections.Generic;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class Kits
    {
        const float Least = 1;            // health: anything smaller is no kit

        struct One { public bool Patch, Bought; public float Health; public int Pips, Open, Frame; }
        static readonly List<One> sGiven = new List<One>();
        public static int Patches, Meds;  // for tests

        static Coop Coop => Coop.Instance;
        static int Wounds => OwnWounds.Mine.Stumps + OwnWounds.Mine.Holes;

        // The game has just put this on: so much health, and so many pips of the suit. had: what there was until now.
        public static void Given(float health, int pips, float hadHealth, int hadPips)
        {
            if (pips > 0) Add(true, hadHealth, hadPips);
            if (health >= Least) Add(false, hadHealth, hadPips);
        }

        static void Add(bool patch, float health, int pips)
        {
            if (patch) Patches++; else Meds++;
            sGiven.Add(new One { Patch = patch, Bought = GameSession.CurrentGameState == GameSession.GameState.NIS, Health = health, Pips = pips, Open = Wounds, Frame = Time.frameCount });
        }

        // In every frame, after OwnWounds has looked whether the suit holds again. What a kit did is there in the next one.
        public static void Update()
        {
            if (sGiven.Count == 0 || sGiven[sGiven.Count - 1].Frame == Time.frameCount) return;
            var me = Injury.Me(); var m = World.DefaultGameObjectInjectionWorld.EntityManager;
            foreach (var one in sGiven)
            {
                if (me == Entity.Null) break;
                var suit = m.HasComponent<SuitComponent>(me) ? m.GetComponentData<SuitComponent>(me).Current : -1; var health = m.GetComponentData<HealthComponent>(me).Current;
                var said = "Harm: this player " + (one.Bought ? "bought" : "took") + " a " + (one.Patch ? "patch" : "med") + " kit: suit " + one.Pips + ", then " + suit + "; health " + one.Health.ToString("F0") + ", then " + health.ToString("F0") + "; open wounds " + one.Open + ", then " + Wounds;
                if (one.Patch && Wounds > 0) Coop.Log.LogWarning(said); else Coop.Log.LogInfo(said);
                if (!one.Patch && Wounds > 0) Coop.Tell((OwnWounds.Stop() ? "BLEEDING STOPPED. " : "") + "SUIT STILL OPEN. PATCH KIT NEEDED", 8);
            }
            sGiven.Clear();
        }

        public static void LetGo() { sGiven.Clear(); }
    }
}
