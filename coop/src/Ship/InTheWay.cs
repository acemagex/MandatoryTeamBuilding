// For the log: what is in the way of a part on this PC. It looks at everything around the part, so it is only asked a few times in half a minute (Movement.HeldUp).
using System.Collections.Generic;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class InTheWay
    {
        const float Further = 0.05f;                       // metres that it is moved in thought. What stops it touches it by then
        const int Most = 3, Pairs = 300;                   // things that are named, and pairs of shapes that are looked at: a big group among many small things would hold up the frame

        static readonly Collider[] sNear = new Collider[64];

        // way: to where it should be.
        public static string Of(Rigidbody body, Vector3 way)
        {
            var found = new List<string>(); var step = way.normalized * Further; var left = Pairs; var all = true;
            foreach (var own in body.GetComponentsInChildren<Collider>())
            {
                if (found.Count >= Most) break; if (!own.enabled || own.isTrigger || own.attachedRigidbody != body) continue; if (left <= 0) { all = false; break; } left--;
                var box = own.bounds; var count = Physics.OverlapBoxNonAlloc(box.center + step, box.extents, sNear, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore); if (count == sNear.Length) all = false;   // there may be more
                for (var i = 0; i < count && found.Count < Most; i++)
                {
                    var other = sNear[i]; if (other.attachedRigidbody == body || Physics.GetIgnoreLayerCollision(own.gameObject.layer, other.gameObject.layer) || Physics.GetIgnoreCollision(own, other)) continue;
                    if (left-- <= 0) { all = false; break; }
                    if (!Physics.ComputePenetration(own, own.transform.position + step, own.transform.rotation, other, other.transform.position, other.transform.rotation, out _, out _)) continue;
                    var what = Name(other); if (!found.Contains(what)) found.Add(what);
                }
            }
            System.Array.Clear(sNear, 0, sNear.Length);
            return (found.Count == 0 ? "nothing that it touches" : string.Join(", ", found)) + (all || found.Count >= Most ? "" : " (there was more than could be looked at)");
        }

        static string Name(Collider other)
        {
            var body = other.attachedRigidbody; if (body != null && body == Doing.MyBody()) return "this player";
            var part = other.GetComponentInParent<StructurePart>(); var name = (part == null ? other.name : part.name).Replace("(Clone)", "");
            return name + " (" + LayerMask.LayerToName(other.gameObject.layer) + ", " + (body == null || body.isKinematic ? "fixed" : body.mass.ToString("F0") + " kg") + ")";
        }
    }
}
