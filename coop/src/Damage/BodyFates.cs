// What the death of this PC's own player makes of their body. Which death does what: Core\Body\Fate.cs. How it looks: Players\LimpBody.cs.
// Only the PC of whoever died works it out, as no other one knows what they hit and what came at them from which side. The others get it with the death (Ship\SharedBodies.cs).
using System;
using UnityEngine;

namespace ShipCoop
{
    static class BodyFates
    {

        static Coop Coop => Coop.Instance;
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);   // without it they only go limp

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
                P3? hit = null; var against = new P3(); var way = new P3(); var speed = 0f; Joints stands = null; var body = Doing.MyBody(); var crushed = hurt != null && hurt.Placed && hurt.Last == HurtCause.Crushed && body != null;
                if (death.Pose != null)
                {
                    stands = new Joints(Coop.Kit.Body); stands.Set(death.Pose); var back = Quaternion.Inverse(death.Facing);
                    P3 At(Vec on_) => BodyMeshes.P(back * (body.transform.TransformPoint(Vectors.V(on_)) - death.Place));
                    if (hurt != null && hurt.Placed && body != null) { hit = At(hurt.On); way = BodyMeshes.P(back * Vectors.V(hurt.Way)); speed = hurt.Strength; }
                    if (crushed) against = At(hurt.Against);
                }
                var fate = Fates.Of(cause, on, speed, hit, way, stands, body != null && Coop.Dead.ByReactor(body.position, Dials.Deaths.Gone));
                if (crushed && stands != null) fate = Fates.Crushed(fate, Coop.Kit.Look.Shape, stands, hit.Value, against, way, hurt.Fast, Might.Of(hurt.Push, Dials.Deaths.CrushHard));
                fate = Wire.Parse(Wire.Write(fate.Write), Fate.Read);   // as the others get it, or the suit would break in another way here
                if (fate.Any) Coop.Log.LogInfo("Bodies: this death (" + cause + (on == Element.None ? "" : ", with " + on + " on them") + (crushed ? ", with " + hurt.Push.ToString("F0") + " kg m/s" : "") + ") leaves a body that is " + fate);
                return fate;
            }
            catch (Exception e) { Coop.Blew(sFuse, e); return Fate.Whole; }
        }
    }
}
