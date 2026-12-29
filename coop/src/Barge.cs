// Joining: keeps the game from asking about the same thing on the barge in every frame.
//
// The game salvages whatever lies on the barge, and asks for it again in every frame until it has been counted, once for
// every part of a group. On a joining PC only the host's game counts, so the answer is no (Campaign.BeforeMark), and some
// things are never counted there at all. The asking then went on for the rest of the shift: 47 times a frame on average in
// the biggest ship of the 0.17.2 play test, and each time the names of the whole group were looked up. So here it may ask
// about each thing once a second.
// Before each ask the game also looks through everything that blocks salvage on the whole ship, for every part on the barge.
// That was most of the cost (150 parts: 2.7 of 3.2 ms a frame), so a "not blocked" is remembered for a second as well.
// A "blocked" isn't, so its end shows at once; its start may show up to a second late.
// With each ask the game also makes the player let go of the thing, so that too happens once a second, as long as it lies there.
using System.Collections.Generic;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    public static class Barge
    {
        const float Again = 1;   // seconds
        const int Most = 5000;   // things remembered

        public static bool On = true;   // tests turn it off, to compare
        public static int Asked, Held;  // for tests: let through, and not

        static readonly Dictionary<long, float> sNext = new Dictionary<long, float>();
        static readonly Dictionary<Entity, float> sFree = new Dictionary<Entity, float>();   // not blocked, until when

        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(BargeSystem), "SalvageObject", before: "BeforeSalvage");
            patches.Add(typeof(SalvageBlockerService), "IsBargeBlocked", before: "BeforeBlocked", after: "AfterBlocked");
        }

        static bool Joined { get { var share = Sharing.Current; return On && share != null && share.Follows; } }

        // __state: the game looked it up itself, so the answer is new.
        static bool BeforeBlocked(Entity __0, ref bool __result, out bool __state)
        {
            float until;
            __state = Joined;
            if (!__state) { if (sFree.Count > 0) sFree.Clear(); return true; }
            if (!sFree.TryGetValue(__0, out until) || Time.unscaledTime >= until) return true;
            __state = false;
            __result = false;
            return false;
        }

        static void AfterBlocked(Entity __0, bool __result, bool __state)
        {
            if (!__state) return;
            if (sFree.Count >= Most) sFree.Clear();
            if (__result) sFree.Remove(__0); else sFree[__0] = Time.unscaledTime + Again;
        }

        // __2 is what to salvage: a part, or the group it belongs to. __3 is the loose piece it is in.
        static bool BeforeSalvage(Entity __2, GameObject __3)
        {
            if (!Joined) { if (sNext.Count > 0) sNext.Clear(); Asked++; return true; }
            var key = ((long)__2.Index << 32) | (uint)(ReferenceEquals(__3, null) ? 0 : __3.GetInstanceID());
            var now = Time.unscaledTime;
            float next;
            if (sNext.TryGetValue(key, out next) && now < next) { Held++; return false; }
            if (sNext.Count >= Most) sNext.Clear();
            sNext[key] = now + Again;
            Asked++;
            return true;
        }
    }
}
