// Pushing parts with the body.
//
// This player floats into a part, leans on it, or is hit by it. On a joining PC the part is then ours for a moment, like one
// we threw, or it would be pulled back to where the host has it. The host has nothing solid where the others are.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Sharing
    {
        const float Heaviest = 10000;                      // kg: nobody moves more than this by floating into it, and the hull has to stay the host's
        internal const float Nudge = 0.02f; const float Fades = 2;              // m/s a part has to gain from us, and over how many seconds that adds up
        public static bool TestNoNudge;                    // for tests: as it was before 0.12.0
        static readonly Fuse sNudging = new Fuse(FeatureId.Nudges);
        public Rigidbody LastFelt;                         // for tests
        public int Nudges;                                 // for the log
        readonly Dictionary<Rigidbody, Vector2> mGained = new Dictionary<Rigidbody, Vector2>();   // speed and when
        Feeler mFeeler;

        sealed class Feeler : MonoBehaviour
        {
            void OnCollisionEnter(Collision hit) { Feel(hit); }
            void OnCollisionStay(Collision hit) { Feel(hit); }
            static void Feel(Collision hit)
            {
                View.Did(Cause.Hit, hit.impulse.magnitude, hit.collider);
                if (sNow == null || hit.rigidbody == null || hit.rigidbody.isKinematic) return;
                try { sNow.Felt(hit.rigidbody, hit.impulse.magnitude); }
                catch (Exception e) { Coop.Instance.Blew(sNudging, e); }
            }
        }

        void FeelParts()
        {
            var body = Doing.MyBody();
            if (body == null || (mFeeler != null && mFeeler.gameObject == body.gameObject)) return;
            mFeeler = body.GetComponent<Feeler>() ?? body.gameObject.AddComponent<Feeler>();
        }

        void Felt(Rigidbody body, float impulse)
        {
            Group group;
            LastFelt = body;
            if (TestNoNudge || sNudging.Blown || !mGroups.TryGetValue(body, out group)) return;
            Vector2 had;
            var gained = impulse / body.mass;
            if (mGained.TryGetValue(body, out had)) gained += had.x * Mathf.Exp((had.y - Time.time) / Fades);
            mGained[body] = new Vector2(gained, Time.time);
            if (gained < Nudge || body.mass > Heaviest) return;
            if (!Follows) { Nudges++; TouchGroup(group.Name, 0); return; }
            if (Hold.Mine(group.Name)) { Hold.Touched(group.Name); return; }
            if (Hold.Free(group.Name) && Hold.Bumped(group.Name)) Nudges++;   // another player's moves as they want
        }
    }
}
