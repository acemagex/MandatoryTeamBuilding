// Whom the grapple and the tether point at, within their reach and in plain sight. The press asks this, and so does whatever shows it before the press.
// It may be asked in every frame, so all of its rays use one list.
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class Aiming
    {
        static RaycastHit[] sHits = new RaycastHit[32];

        // -1 for nobody. spot: the place in SpotsOf(them) that is closest to the aim. wide: in metres.
        public static int At(Coop coop, float reach, float wide, out int spot)
        {
            spot = -1;
            var eyes = LynxCameraController.MainCameraTransform;
            if (eyes == null) return -1;
            Vector3 from = eyes.position, way = eyes.forward;
            var pick = new AimPick(reach, wide);
            foreach (var id in coop.Visible())
            {
                var spots = coop.SpotsOf(id);
                for (var i = 0; i < spots.Length; i++)
                {
                    var to = spots[i] - from;
                    var ahead = Vector3.Dot(to, way);
                    var aside = (to - way * ahead).magnitude;
                    if (pick.Wants(id, ahead, aside) && InSight(from, to)) pick.Take(id, i, ahead, aside);
                }
            }
            spot = pick.Spot;
            return pick.Who;
        }

        // Nothing but players on the way there. It ends a little before it, as somebody may lean on something.
        static bool InSight(Vector3 from, Vector3 to)
        {
            var far = to.magnitude;
            int count;
            // A full list may have left out the very wall that is in the way, as it comes in no order.
            while ((count = Physics.RaycastNonAlloc(from, to / far, sHits, far - 0.4f, ~0, QueryTriggerInteraction.Ignore)) == sHits.Length) sHits = new RaycastHit[count * 2];
            var me = Doing.MyBody();
            for (var i = 0; i < count; i++) if (sHits[i].rigidbody != me && sHits[i].collider.GetComponentInParent<Player>() == null) return false;
            return true;
        }
    }
}
