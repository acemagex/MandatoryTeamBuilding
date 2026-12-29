// Works out in every frame how near this PC's own player is to death: Core\Dying.cs has what it means. It only looks.
using System;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class OwnDying
    {
        static Coop Coop => Coop.Instance;
        static EntityManager Manager => World.DefaultGameObjectInjectionWorld.EntityManager;
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);   // the cutters go on hurting without it
        static float sBreath, sSame;                             // sBreath: in Free Play, where the game has no panic. sSame: seconds since it was of something else
        public static Func<Dying> Test;                          // for tests: this instead, wherever the player is

        // Before everybody's Late, so that the picture and the sounds of a frame go by the same.
        public static void Update()
        {
            if (Test != null) { Dying.Now = Test(); return; }
            if (!Harm.Here || sFuse.Blown) { if (sBreath != 0 || Dying.Now.Any) LetGo(); return; }
            try { Look(); }
            catch (Exception e) { LetGo(); if (sFuse.Blow()) Coop.Log.LogError("Harm: couldn't tell how near this player is to death, so nothing shows it until the next ship: " + e); }
        }

        static void Look()
        {
            var me = Injury.Me();
            if (me == Entity.Null) { if (!Dying.Now.Dead) LetGo(); return; }   // after a death there is nobody for a moment
            if (!Injury.Living() || Hitting.Down) { if (!Dying.Now.Dead) Dying.Now = Dying.Now.Dies(); return; }   // Down: they lie there already, and the game's own death follows
            if (Dying.Now.Dead) { sBreath = 0; OwnVisor.Mend(); }

            var m = Manager; var mine = OwnWounds.Mine;
            var air = m.HasComponent<AirPressure>(me) ? m.GetComponentData<AirPressure>(me).Value : 0;
            if (Harm.FreePlay)
            {
                sBreath = Dying.Breath(sBreath, mine.Open && OwnWounds.Suit.Empty && air < 0.5f, Time.deltaTime);
                Set(Dying.InFreePlay(mine.Since(Session.Now), Dials.FreePlay.Limb, sBreath));
                return;
            }
            var health = m.GetComponentData<HealthComponent>(me);
            var chokes = air <= 0 && m.HasComponent<OxygenEmpty>(me);
            Set(Dying.InCareer(health.Current, health.Max, chokes ? OpenWounds.Choking : 0, mine.Bleeds, m.HasComponent<Panic>(me) ? m.GetComponentData<Panic>(me).Value : 0, mine.Open && OwnWounds.Outside ? OwnWounds.Suit.Until(Dials.Wounds.AirLasts) : float.PositiveInfinity));
        }

        static void Set(Dying now) { sSame += Time.deltaTime; now.Of = Dying.Steady(now.Of, Dying.Now.Of, sSame); if (now.Of != Dying.Now.Of) sSame = 0; Dying.Now = now; }

        public static void LetGo() { sBreath = 0; OwnVisor.Mend(); Dying.Now = Dying.Well; }
    }
}
