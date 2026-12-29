// Who gets the credit for a part, and what the furnace, processor and barge may take.
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Sharing
    {
        // ---- Who did it. Hosting only: whoever last held, cut or melted a part, or pulled it loose.

        struct Touched { public int Player; public float At; }
        readonly Dictionary<ulong, Touched> mTouched = new Dictionary<ulong, Touched>();
        float mNextTouch;

        public void Untouch(int player) { foreach (var part in mTouched.Where(t => t.Value.Player == player).Select(t => t.Key).ToArray()) mTouched.Remove(part); }
        public void Touch(ulong part, int player) { mTouched[part] = new Touched { Player = player, At = Time.time }; }

        void TouchGroup(ulong part, int player)
        {
            Touched last;
            if (mTouched.TryGetValue(part, out last) && last.Player == player && Time.time - last.At < 1) return;   // many times a second while they hold it
            Touch(part, player);
            var group = GroupOf(part);
            if (group != null && !group.Body.isKinematic) foreach (var name in group.Parts) Touch(name, player);
        }

        // -1: nobody, such as what drifted off by itself.
        public int Who(List<ulong> parts)
        {
            var who = -1; var at = float.MinValue;
            foreach (var part in parts) { Touched by; if (mTouched.TryGetValue(part, out by) && by.At > at) { who = by.Player; at = by.At; } }
            return who;
        }

        // The furnace, processor and barge only take parts on the host's PC; they disappear here when the host says so.
        static bool BeforeSalvage(Collider __0)
        {
            if (sNow == null || !sNow.Follows) return true;
            var blueprint = __0.GetComponentInParent<EntityBlueprintComponent>();
            return blueprint == null || Cutting.NameOf(blueprint.GetComponent<StructurePart>()) == 0;
        }
    }
}
