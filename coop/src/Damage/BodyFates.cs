// What the death of this PC's own player makes of their body, and when a frozen one thaws. Which death does what: Core\Body\Fate.cs. How it looks: Players\LimpBody.cs.
// Only the PC of whoever died works it out, as no other one knows what they hit and what came at them from which side. The others get it with the death (Ship\SharedBodies.cs).
using System;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class BodyFates
    {
        const double Again = 3;           // seconds until a piece that is still frozen is asked for once more: it may just have changed hands

        static Coop Coop => Coop.Instance;
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);   // without it they only go limp
        public static int Thawed;         // for tests: how often this PC has asked for it

        public static void Begin() { LetGo(); if (Coop.Dead != null) { Coop.Dead.Makes = Of; Coop.Dead.Burnt += Burnt; } }
        public static void LetGo() { if (Coop != null && Coop.Dead != null) { Coop.Dead.Makes = null; Coop.Dead.Burnt -= Burnt; } }

        // What is left of whoever stood beside a reactor: soot and burning bits of suit, at every gore level. The bits fly on as the body flew, and the soot stays near. Whoever looks out of that place gets no soot: they would see nothing else for 7 s.
        static void Burnt(DeadBody dead, LimpBody piece)
        {
            var at = piece.Middle(); var trunk = piece.Limb(Limbs.Chest); if (trunk == null) trunk = piece.Limb(Limbs.Pelvis);
            OurBlood.Make(Spill.Embers, at, Vector3.zero, dead.Watched ? 0 : 1, AirAt.Is(at), (uint)(dead.Player + 1) * 7919, trunk == null ? Vector3.zero : trunk.velocity, dead.Player);
        }

        // death: of this player, with the pose, the place and the facing with which their body begins.
        static Fate Of(Death death)
        {
            if (sFuse.Blown) return Fate.Whole;
            try
            {
                // The game's own death comes here without a cause, as nobody is told of it before the end of the frame (Noticing.Late). A hit by another player, or a death in Free Play, brings its own.
                var hurt = death.Cause == HurtCause.Unknown ? Noticing.Past.Dying(Session.Now) : null; var cause = hurt == null ? death.Cause : hurt.Cause; var on = Suffering.WasOn(death.Player);
                P3? hit = null; var line = new P3(); var speed = 0f; Joints stands = null; var body = Doing.MyBody();
                if (death.Pose != null)
                {
                    stands = new Joints(Coop.Kit.Body); stands.Set(death.Pose); var back = Quaternion.Inverse(death.Facing);
                    if (hurt != null && hurt.Placed && hurt.Last == HurtCause.Crushed) line = BodyMeshes.P(back * Vectors.V(hurt.Way));
                    else if (hurt != null && hurt.Placed && body != null) { hit = BodyMeshes.P(back * (body.transform.TransformPoint(Vectors.V(hurt.On)) - death.Place)); speed = hurt.Strength; }
                }
                var fate = Fates.Of(cause, on, speed, hit, line, Dials.Deaths.Flat / 100, stands, body != null && Coop.Dead.ByReactor(body.position, Dials.Deaths.Gone));
                if (fate.Any) Coop.Log.LogInfo("Bodies: this death (" + cause + (on == Element.None ? "" : ", with " + on + " on them") + ") leaves a body that is " + fate);
                return fate;
            }
            catch (Exception e) { Coop.Blew(sFuse, e); return Fate.Whole; }
        }

        // In every frame. Whoever moves a piece says when it thaws: if each PC counted for itself, it would be stiff here and limp there. All of them count, as that can be another one by then.
        public static void Thaw()
        {
            if (sFuse.Blown || Coop.Dead == null) return;
            try { var all = Coop.Dead.All; for (var i = 0; i < all.Count; i++) Thaw(all[i], Time.timeAsDouble); }
            catch (Exception e) { Coop.Blew(sFuse, e); }
        }

        static void Thaw(DeadBody dead, double now)
        {
            var stiff = false; foreach (var piece in dead.Pieces) stiff |= piece.Fate.Stiff;
            if (!stiff) { dead.Froze = 0; return; }
            if (dead.Froze == 0) dead.Froze = now;
            if (now - dead.Froze < Dials.Deaths.Thaws || now - dead.Asked < Again) return;
            dead.Asked = now; var moves = Coop.Dead.Moves;
            foreach (var piece in dead.Pieces.ToArray())
            {
                if (!piece.Fate.Stiff || (moves != null && !moves(piece))) continue;
                var thaws = Machines.Gone(piece, CutKind.Thawed); if (thaws == null) continue;
                Coop.Dead.Ask(dead, thaws); Thawed++;
            }
        }
    }
}
