// A dead body that hits this player: one hit, however many of its limbs touch them (Core\BodyHits.cs). Which of them hurts, and how much, stays the game's to say, by the weight of that limb and by the speed.
// The touches that don't count are heard and felt as before.
using System;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class BodyMissile
    {
        static Coop Coop => Coop.Instance;
        static readonly BodyHits sHits = new BodyHits();
        static LimpBody sPiece; static Rigidbody sLimb; static bool sAgain, sTold;   // while the game works out what a touch of this piece costs
        public static int Touched, Counted, Spared;   // for tests: all touches of bodies, those that hurt, and those that belonged to one that had hurt already

        // Without them a body hits as often as it has limbs.
        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(PlayerMotion), "OnCollisionEnter", before: "BeforeTouch", always: "AfterTouch", declared: true, optional: true);
            patches.Add(typeof(ImpactDamageRangeAsset), "CanDamageEntity", before: "BeforeAsked", after: "AfterAsked", takes: new[] { typeof(float), typeof(float) }, optional: true);
        }

        static void BeforeTouch(Collision __0)
        {
            sPiece = Bodies.Of(__0.collider); sTold = false; if (sPiece == null) return;
            sLimb = __0.rigidbody; Touched++; sAgain = sHits.Again(sPiece, Time.time); if (sAgain) Spared++;
        }

        static void AfterTouch() { sPiece = null; sLimb = null; }

        // The game asks once whether it hurts, and then again for each kind of damage. Something that weighs nothing hurts nobody.
        static void BeforeAsked(ref float __0) { if (sPiece != null && sAgain) __0 = 0; }

        static void AfterAsked(float __0, float __1, bool __result)
        {
            if (sPiece == null || !__result || sTold) return;
            sTold = true; Counted++; sHits.Hurt(sPiece, Time.time);
            try { Coop.Log.LogInfo("Bodies: one hit this player at " + __1.ToString("F1") + " m/s with a limb of " + __0.ToString("F0") + " kg, " + (Coop.SharedDead == null ? "alone here" : Coop.SharedDead.Moved(sPiece, sLimb))); }
            catch (Exception e) { Coop.Log.LogWarning("Bodies: couldn't say what hit this player: " + e.GetBaseException()); }
        }
    }
}
