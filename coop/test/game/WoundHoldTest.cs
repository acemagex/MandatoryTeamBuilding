// Test only (at the end of share=8, with a stand-in that can be hurt): how somebody bends round a hole and holds a stump, and lets go after a kit (WoundHold.cs). Both wounds are real claims, so all of the
// way is in it: the host's yes, the message, the figure, the move for the belly or the search beside the game. Whether it looks right is for a person to see, in bodies-hurt-*.png. That it lies well for every cut is tested without the game.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class WoundHoldTest
    {
        const float Far = 2.4f, Lower = 0.45f;   // metres: to the stand-in, and how much higher than this player's its eyes are, so that all of it is in the picture
        const float Near = 0.27f;                // metres from the middle of the palm to the wound: the worst of the films with a tool in the other hand. Only for the stump
        const float InFront = 0.2f;              // and to the hole in the belly. A hand on the hip is 30 cm away
        const float Pressed = 0.03f;             // metres that the palm may be in the suit or off it. Only for the stump
        const float Folded = 15;                 // degrees that the chest comes forward over the hips at least: 30 in the films. For a hole in the back it goes back by as many

        static Coop sCoop; static string sFolder; static Action<string> sSay; static Rigidbody sMe; static int sOther; static Vector3 sFrom, sLook; static Camera sCamera; static Light sLight;
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static PlayerBody Them => sCoop.FigureOf(sOther);
        static void Check(string what, bool good, string seen) => sSay("HURT, " + what + ": " + seen + ". RESULT " + (good ? "PASS" : "FAIL"));
        static void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-hurt-" + name + ".png"));

        // This player stays where they are, and time goes on.
        static IEnumerator For(float seconds, Func<bool> until = null, Func<Vector3> at = null) { for (var end = Time.time + seconds; Time.time < end && (until == null || !until());) { BeamTest.Aim(sMe, sFrom, at == null ? sFrom + sLook : at()); yield return null; } }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say, Rigidbody me, int other, Vector3 from, Vector3 look)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = me; sOther = other; sFrom = from; sLook = look; WoundHold.Slowest = 0;
            HazardTest.Order(coop, 1, from + look * Far + Eyes.up * Lower, 0); yield return For(12, () => Them != null); yield return For(3);
            if (Them == null || !Them.Hurts.Can) { Check("before", false, Them == null ? "the stand-in has no figure" : "its body can't do it, so the poses or the map of the suit are missing"); yield break; }
            var arms = UnityEngine.Object.FindObjectOfType<GrabController>().GetComponentsInChildren<Renderer>(true).Where(r => !r.forceRenderingOff).ToArray();
            var screens = Resources.FindObjectsOfTypeAll<Canvas>().Where(s => s.enabled && s.gameObject.scene.IsValid()).ToArray();
            // The game's signs hang in the room, as large as somebody: the wrench over the kiosk. Whatever can be seen through and isn't on a body.
            var signs = UnityEngine.Object.FindObjectsOfType<MeshRenderer>().Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterials.Any(m => m != null && m.renderQueue > 2500) && r.bounds.SqrDistance(from + look * 3) < 64
                && !r.transform.IsChildOf(Them.Root.transform.root) && (coop.Own.Body == null || !r.transform.IsChildOf(coop.Own.Body.Root.transform.root))).ToArray();
            var eyes = LynxCameraController.MainCamera; sCamera = new GameObject("ShipCoop hurt camera").AddComponent<Camera>(); sCamera.CopyFrom(eyes); sCamera.depth = eyes.depth + 10; sCamera.fieldOfView = 45;
            sLight = new GameObject("ShipCoop hurt light").AddComponent<Light>(); sLight.type = LightType.Point; sLight.range = 30; sLight.intensity = 40;   // as in GraspTest
            try
            {
                foreach (var r in arms.Concat(signs)) r.forceRenderingOff = true; foreach (var s in screens) s.enabled = false; sSay("HURT, not in the pictures: " + string.Join(", ", signs.Select(r => r.name).Distinct().Take(12)));
                yield return Hole(); yield return Stump();
                // Two other figures take the stand-in's place, before the same camera.
                HazardTest.Order(coop, 1, from - look * 6, 0); yield return For(12, () => (coop.BodyOf(other).position - from - look * Far).magnitude > 5); Func<float, Func<bool>, IEnumerator> hold = (seconds, each) => For(seconds, each); yield return RollTest.Run(coop, folder, say, sCamera, sLight, from, look, hold); yield return StomachTest.Run(coop, folder, say, sCamera, sLight, from, look, hold);
            }
            finally
            {
                foreach (var r in arms.Concat(signs)) if (r != null) r.forceRenderingOff = false; foreach (var s in screens) if (s != null) s.enabled = true;
                UnityEngine.Object.Destroy(sCamera.gameObject); UnityEngine.Object.Destroy(sLight.gameObject);
            }
            sSay("HURT, the search for a hand's place: at most " + WoundHold.Slowest.ToString("F0") + " ms beside the game");
            yield return OwnView();
        }

        // Which way a bone looks when they float there, in the world.
        static Vector3 Ahead(PlayerBody body, int bone) => body.Bone(bone).rotation * BodyMeshes.V(sCoop.Kit.Body.SkinTurned[bone].Back * P3.Ahead);

        // The camera stands still from here on: in front of them, and to their left, where the hand is.
        static void Stands()
        {
            var t = Them.Bone(Bones.Spine1); Vector3 up = Them.Bone(Bones.Spine3).position - Them.Bone(Bones.Pelvis).position, ahead = Ahead(Them, Bones.Pelvis); up.Normalize(); var left = Vector3.Cross(ahead, up).normalized;
            sCamera.transform.position = t.position + (ahead * 0.8f + left * 0.6f).normalized * 2.3f + up * 0.35f; sCamera.transform.LookAt(t.position + ahead * 0.15f + up * 0.08f, up); sLight.transform.position = sCamera.transform.position + up * 1.5f;
        }

        // As if it had come from another PC, through its own bytes: Judge alone doesn't look at what a message may say, and what it lets through ends the stand-in's program.
        static bool Claims(string what, HitDoes does, HitTool tool, int bone, P3 at, P3 way, int number)
        {
            var claim = new HitClaim { Visit = sCoop.Visit, Number = (ushort)number, Victim = (byte)sOther, Tool = tool, Does = does, Bone = (byte)bone, At = new Vec(at.X, at.Y, at.Z), Way = new Vec(way.X, way.Y, way.Z), When = sCoop.SessionTime(Session.Now) };
            try { claim = HitClaim.From(claim.ToBytes()); } catch (InvalidDataException e) { Check(what, false, "no PC would take this claim (" + e.Message + "), " + at.Length.ToString("F3") + " m from the joint"); return false; }
            Hitting.Judge(sCoop.MyNumber, claim); return true;
        }

        // The left hand, as it is drawn: how far the middle of its palm is from that place on a bone, and how deep it is in what it lies on. False: no hand is there, or it is on its way back.
        static bool Palm(int bone, P3 at, out float off, out float deep)
        {
            off = deep = 0; var press = Them?.Hurts.Flinch.Hand(false); if (press == null || press.Lets) return false; var j = Them.Motion.Joints; var hand = j.Turned(Bones.LeftHand);
            var palm = j.At(Bones.LeftHand) + hand * new P3(-0.085f, -0.036f, 0); off = (palm - j.At(bone) - j.Turned(bone) * at).Length; deep = sCoop.Kit.Girth.Depth(j, Girth.Of(press.Bone), palm); return true;
        }
        // How far the chest is folded forward over the hips, in degrees. Below 0 they arch. How far the chest itself has turned says little: the hips swing forward under it.
        static float Folds() { var j = Them.Motion.Joints; var up = j.Turned(Bones.Pelvis).Back * (j.Turned(Bones.Spine3) * P3.Up); return Mathf.Atan2(up.Z, up.Y) * Mathf.Rad2Deg; }
        static string Cm(float metres) => (metres * 100).ToString("F1") + " cm";

        // Until the hand lies still: it has come when it is as near to its place as it gets.
        static bool There() { var press = Them?.Hurts.Flinch.Hand(false); if (press == null) return false; var j = Them.Motion.Joints; return (j.At(Bones.LeftHand) - j.At(press.Bone) - j.Turned(press.Bone) * press.At).Length < 0.01f; }

        static IEnumerator Hole()
        {
            const int Bone = StomachTest.Bone; Stands();
            // From the spot on the suit, as a real shot does it. From the joint, which is inside, the pack on their back is nearer than the belly, and they got the hole there (SuitAim.Enters).
            if (!StomachTest.Spot(sCoop.Kit, out var spot, out var along)) { Check("a hole in the belly", false, "the map of the suit has no belly"); yield break; } var start = HitRules.Before(spot, along);
            var at = Them.Enters(Bone, start, along); var inside = -P3.Dot(at, along); var straight = Folds(); if (!Claims("a hole in the belly", HitDoes.Hole, HitTool.Stinger, Bone, start, along, 60001)) yield break; var began = Time.time;
            yield return For(2, () => Them.Hurts.Flinch.On); var reacts = Them.Hurts.Flinch.On ? Time.time - began : -1; var whole = Them.Hurts.Flinch.Whole; yield return For(0.2f); Shot("hole-1"); yield return For(3, There); var came = There() ? Time.time - began - reacts : -1; yield return For(0.4f); Shot("hole-2");
            // Where the palm lies is the clip's, in the middle of the belly. So the test asks whether it is there, and not how near the hole.
            float off = 0, bent = -180; int frames = 0, moved = 0; yield return For(1.2f, () => { if (Palm(Bone, at, out var o, out _)) { frames++; off = Mathf.Max(off, o); if (!There()) moved++; } bent = Mathf.Max(bent, Folds() - straight); return false; }); Shot("hole-3");
            yield return For(8, () => Them.Hurts.Flinch.Hand(false) == null); Shot("hole-4"); yield return For(5, () => !Them.Hurts.Flinch.On); var over = Time.time - began;
            Check("a hole in the belly", reacts >= 0 && whole && came > 0 && came < 0.8f && frames > 10 && moved == 0 && off < InFront && inside > 0.1f && bent > Folded && !Them.Hurts.Flinch.On && over < 7,
                "it is " + Cm(inside) + " ahead of the joint; reacts after " + reacts.ToString("F2") + " s with " + (whole ? "the whole move" : "the six poses") + ", and folds " + bent.ToString("F0") + " degrees forward over the hips; the left hand is there " + came.ToString("F2") + " s later, at most " + Cm(off) + " from the hole, in " + frames + " frames and off its place in " + moved + "; all over after " + over.ToString("F1") + " s");
            HazardTest.Order(sCoop, 16, Vector3.zero, 0); yield return For(0.5f);
        }

        static IEnumerator Stump()
        {
            const int Bone = Bones.RightHip; Stands(); var kit = sCoop.Kit.Body; P3 way = kit.SkinTurned[Bone].Back * (kit.SkinAt[Bone + 1] - kit.SkinAt[Bone]), cut = way * 0.5f; Wound.Stump(kit, Bone, way.Unit, cut.Length, out var end);
            if (!Claims("a leg is off", HitDoes.Limb, HitTool.Splitsaw, Bone, cut, way.Unit, 60002)) yield break; var began = Time.time; yield return For(2, () => Them.Hurts.Flinch.Holds); yield return For(0.3f); Shot("stump-1"); yield return For(4, There); var came = There() ? Time.time - began : -1; yield return For(0.4f); Shot("stump-2");
            float off = 0, deep = 0; var frames = 0; yield return For(1.5f, () => { if (Palm(Bone, end, out var o, out var d)) { frames++; off = Mathf.Max(off, o); if (Mathf.Abs(d) > Mathf.Abs(deep)) deep = d; } return false; }); Shot("stump-3");
            HazardTest.Order(sCoop, 16, Vector3.zero, 0); var kits = Time.time; yield return For(4, () => !Them.Hurts.Flinch.Holds); var closed = !Them.Hurts.Flinch.Holds; var told = Time.time - kits;
            yield return For(5, () => Them.Hurts.Flinch.Hand(false) == null); var left = Them.Hurts.Flinch.Hand(false) == null ? Time.time - kits : -1; yield return For(8, () => !Them.Hurts.Flinch.On); Shot("stump-4");
            Check("a leg is off", came > 0 && came < 3 && frames > 10 && off < Near && Mathf.Abs(deep) < Pressed && closed && left > 0 && left < 5 && !Them.Hurts.Flinch.On,
                "the left hand is there after " + came.ToString("F2") + " s, at most " + Cm(off) + " from the end and " + Cm(deep) + " in the suit, in " + frames + " frames; the kit is known after " + told.ToString("F2") + " s, the hand is away after " + left.ToString("F1") + " and all is over after " + (Time.time - kits).ToString("F1"));
        }

        // What this player sees of their own body when it does that. Only the look of it: nothing hurts them.
        static IEnumerator OwnView()
        {
            var own = sCoop.Own.Body; if (own == null) { Check("the own view", false, "there is no own body"); yield break; } if (!StomachTest.Spot(sCoop.Kit, out var hole, out var along)) yield break; Func<Vector3> down = () => sFrom + sLook - Eyes.up * 1.2f;
            foreach (var ahead in new[] { true, false })
            {
                Func<Vector3> at = ahead ? () => sFrom + sLook : (Func<Vector3>)null; var floor = down(); if (at == null) at = () => floor; yield return For(1, null, at);
                own.Flinches(StomachTest.Bone, hole, along); yield return For(1.6f, null, at); Shot(ahead ? "own-ahead" : "own-down"); yield return For(9, () => !own.Hurts.Flinch.On, at);
            }
            sSay("HURT, the own view: judged by bodies-hurt-own-ahead.png, where nothing of the body may be in the way, and -own-down.png");
        }
    }
}
