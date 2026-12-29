// Test only. Blood and debris in the game, alone in a ship. How much there is, where it goes and what each gore level shows is
// proved without the game (test\BloodTests.cs, BleedingTests.cs). This is about what is drawn: that it can be seen at Full, that there is no red point
// at Reduced and Off, and that stains stay on what they are on. Its cost isn't measured: that is for when it is tuned.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class OurBloodTest
    {
        static Action<string> sSay;
        static string sFolder;
        static int sRed;
        static readonly Private<HelmetSpotlightToggleSender, Light> sLight = new Private<HelmetSpotlightToggleSender, Light>("m_Light");

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sSay = say; sFolder = folder;
            var from = Time.realtimeSinceStartup;
            while (!OurBlood.Ready && Time.realtimeSinceStartup < from + 30) yield return null;
            Check("ready", OurBlood.Ready, (Time.realtimeSinceStartup - from).ToString("F1") + " s after the ship was there");
            if (!OurBlood.Ready) yield break;
            yield return Steps.Seconds(1);   // what is solid is known once the cutter is there
            var room = AirAt.Somewhere();
            AkSoundEngine.GetState(SoundBank.Hash("In_Pressurised_Area"), out var heard);
            var here = AirAt.Is(LynxCameraController.MainCameraTransform.position);
            Check("where there is air", room != null && !AirAt.Is(room.Value + Vector3.up * 1000) && here == (heard == SoundBank.Hash("true")), "a room with it " + (room != null) + ", around the player " + here);
            var level = Ends.Level; yield return Shapes();
            Check("the shapes of spurts are there", BloodLook.All, BloodLook.Told);
            var layer = 0;
            while (layer < 31 && (OurBlood.Solid & 1 << layer) == 0) layer++;
            say("OUR BLOOD lands on the layers " + Convert.ToString(OurBlood.Solid, 2));

            // A wall of our own, as blue as a suit
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.layer = layer;
            var paint = OurBlood.Plain(Avatar.Suits[1] * 0.6f, 0.3f);
            wall.GetComponent<MeshRenderer>().sharedMaterial = paint;
            var eyes = LynxCameraController.MainCameraTransform;
            wall.transform.SetPositionAndRotation(Ahead(3), eyes.rotation);
            wall.transform.localScale = new Vector3(3, 2, 0.1f);
            var lamp = Lamp();
            yield return Steps.Seconds(0.5f);

            yield return Look(coop, "none");
            var none = sRed;
            foreach (var other in new[] { Gore.Off, Gore.Reduced })
            {
                Ends.Level = other;
                Everything(true); Everything(false);
                yield return Steps.Seconds(0.4f);
                yield return Look(coop, other.ToString().ToLowerInvariant());
                Check("no red point at " + other, OurBlood.RedShown == 0 && sRed <= none + 20, sRed + " points, " + none + " without anything");
                Check("but bits of suit at " + other, OurBlood.Now.FlyingBits > 0, OurBlood.Now.FlyingBits + " bits");
                OurBlood.Now.Clear();
            }

            Ends.Level = Gore.Full;
            Everything(true); yield return null; yield return null;
            Check("spurts are drawn in air", OurBlood.SpurtsShown >= 8, OurBlood.SpurtsShown + " of " + Blood.RoomForSpurts);
            yield return Steps.Seconds(0.4f);
            yield return Look(coop, "air");
            Check("blood in air", OurBlood.RedShown > 20 && sRed > none + 500, OurBlood.RedShown + " things, " + sRed + " points");
            yield return Steps.Seconds(3);
            yield return Look(coop, "stains");
            Check("it leaves stains", OurBlood.Now.Stained > 0 && sRed > none + 500, OurBlood.Now.Stained + " stains, " + sRed + " points");
            Stain one = null; foreach (var s in OurBlood.Now.Stains) if (s.There && (Transform)s.On == wall.transform) { one = s; break; }
            if (one != null)
            {
                var before = new Vector3(one.At.X, one.At.Y, one.At.Z);
                wall.transform.position += eyes.up * 0.5f;
                yield return null; yield return null;
                var moved = new Vector3(one.At.X, one.At.Y, one.At.Z) - before;
                Check("a stain goes along with what it is on", (moved - eyes.up * 0.5f).magnitude < 0.01f, moved.magnitude.ToString("F2") + " m");
            }
            else Check("a stain on the wall", false);
            Ends.Level = Gore.Reduced;
            yield return null; yield return null;
            Check("it is gone as soon as the player doesn't want to see it", OurBlood.RedShown == 0, OurBlood.RedShown + " things");
            Ends.Level = Gore.Full;

            OurBlood.Now.Clear();
            Everything(false); yield return null; yield return null;
            Check("and without", OurBlood.SpurtsShown >= 8, OurBlood.SpurtsShown + " of " + Blood.RoomForSpurts);
            yield return Steps.Seconds(1.5f);
            yield return Look(coop, "vacuum");
            var frozen = 0; foreach (var g in OurBlood.Now.Globules) if (g.There && g.Frozen) frozen++;
            Check("without air it freezes", frozen > 20 && sRed > none + 200, frozen + " beads, " + sRed + " points");   // no stains there: it is the beads that are seen

            Everything(true);
            yield return Steps.Seconds(2);
            UnityEngine.Object.Destroy(wall);
            yield return null; yield return null;
            var left = 0; foreach (var s in OurBlood.Now.Stains) if (s.There && s.On is Transform t && t == null) left++;
            Check("stains go with what they were on", left == 0, left + " left");
            UnityEngine.Object.Destroy(paint);

            OurBlood.Now.Clear();
            yield return FromWounds(coop, none);
            yield return OurSoundTest.Hisses(coop, folder, say);
            OurBlood.Now.Clear();
            UnityEngine.Object.Destroy(lamp);
            Ends.Level = level;
        }

        // Until the shapes are there that a second thread makes, which begins only when this player wants to see blood. Without them all of it is single drops, and a run would pass without a spurt.
        internal static IEnumerator Shapes()
        {
            Ends.Level = Gore.Full; for (var end = Time.realtimeSinceStartup + 120; !BloodLook.All && Time.realtimeSinceStartup < end;) yield return null;
        }

        // Another player's figure, standing there with nothing in its hands. Null when it didn't come.
        internal static PlayerBody sFigure;
        internal static IEnumerator Stands(Coop coop, Vector3 at, Quaternion view)
        {
            var stands = new Avatar(1);
            for (var end = Time.realtimeSinceStartup + 30; stands.Body == null && Time.realtimeSinceStartup < end;) { coop.Gear.Update(coop.Suits.Prefab); stands.Dress(coop.Suits, coop.Kit, coop.Moves); yield return null; }   // the paint of another player comes some frames after the first time that somebody asks
            stands.Root.SetActive(true); stands.Root.transform.SetPositionAndRotation(at, view);
            for (var f = 0; f < 40; f++) stands.Move(new Pose { X = at.x, Y = at.y, Z = at.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = Tool.None, Push = Push.None, Time = 100 + f / 60.0 }, 100 + f / 60.0, null, 0);
            stands.Act(coop.Gear, Tool.None, Push.None);
            sFigure = stands.Release(); stands.Hide();
        }

        // A body and the player themselves are wounded as the mod does it, and nobody here calls the blood.
        static IEnumerator FromWounds(Coop coop, int none)
        {
            for (var end = Time.realtimeSinceStartup + 60; coop.Own.Body == null && Time.realtimeSinceStartup < end;) yield return null;
            var eyes = LynxCameraController.MainCameraTransform; var at = Ahead(2.4f) + eyes.up * 0.5f; var view = Quaternion.LookRotation(-eyes.forward, eyes.up);
            yield return Stands(coop, at, view); var figure = sFigure;
            Check("a body to bleed", figure != null && coop.Own.Body != null, "a figure " + (figure != null) + ", the player's own " + (coop.Own.Body != null));
            if (figure == null || coop.Own.Body == null) { if (figure != null) figure.Destroy(); yield break; }
            var dead = coop.Dead.Add(figure, 1, Vector3.zero, Vector3.zero, false); var piece = dead.Pieces[0];
            yield return Steps.Seconds(0.3f);

            var chest = figure.Bone(Bones.Spine2); var from = chest.position + (eyes.position - chest.position).normalized * 1.5f; var back = Quaternion.Inverse(chest.rotation);
            int played = OurSounds.Played, hissed = OurSounds.Hissed; float holed = Time.time, lasts = Dials.Wounds.AirLasts;   // by the game's clock, as a suit's air is (SuitAir)
            coop.Dead.Hole(dead, piece, Bones.Spine2, BodyMeshes.P(back * (from - chest.position)), BodyMeshes.P(back * (chest.position - from)));
            yield return Burst(coop); var many = OurBlood.Now.Flying; yield return Look(coop, "hole");
            Check("a hole bleeds", many >= 18 && OurBlood.Now.FlyingBits >= 4 && sRed > none + 50, sWhen + many + " globules, " + OurBlood.Now.FlyingBits + " bits, " + sRed + " points");
            Check("a hole is heard, and the air that leaves", OurSounds.Played >= played + 2 && OurSounds.Hissed == hissed + 1, OurSounds.Played - played + " sounds, " + (OurSounds.Hissed - hissed) + " hisses");
            var empty = Time.time + lasts;   // by then its air is gone for sure, as it has been leaving for a moment already
            OurBlood.Now.Clear(); yield return Steps.Seconds(2.2f);
            many = OurBlood.Now.Flying; Check("and goes on dripping", many >= 3 && many <= 6, many + " drops in 2.2 s");

            OurBlood.Now.Clear(); var arm = Bones.LeftElbow; var fine = Plane(coop, figure, ref arm, out var normal, out var away);
            played = OurSounds.Played; hissed = OurSounds.Hissed; var air = holed + lasts - Time.time; if (fine) coop.Dead.Off(dead, piece, arm, normal, away);
            yield return Burst(coop); var hisses = OurSounds.Hissed - hissed;   // the suit's air comes out of the stump too, as long as there is some. On a slow PC there may be none any more
            Check("a limb that comes off is heard, and the air that is left", OurSounds.Played >= played + 3 && (hisses == 1 || hisses == 0 && air < 0.5f), OurSounds.Played - played + " sounds, " + hisses + " hisses, with air for " + air.ToString("F1") + " s more");
            many = OurBlood.Now.Flying; yield return Look(coop, "limb"); Check("a forearm that comes off bleeds", fine && many >= 20 && sPieces == 2, sWhen + many + " globules");
            yield return Steps.Seconds(1); for (var until = Time.realtimeSinceStartup + 20; Time.time < empty && Time.realtimeSinceStartup < until;) yield return null;

            OurBlood.Now.Clear(); var pose = piece.Pose(out var place, out var facing); var waist = figure.Bone(Bones.Spine1); var up = BodyMeshes.P(Quaternion.Inverse(facing) * waist.up).Unit;
            played = OurSounds.Played; hissed = OurSounds.Hissed; coop.Dead.InTwo(dead, piece, pose, up, P3.Dot(up, BodyMeshes.P(Quaternion.Inverse(facing) * (waist.position - place))) + 0.03f);
            yield return Burst(coop);
            many = OurBlood.Now.Flying; yield return Look(coop, "in-two"); Check("a body cut in two bleeds", many >= 50 && sPieces >= 3, sWhen + many + " globules");
            Check("a cut through a suit is heard, and an empty one doesn't hiss", OurSounds.Played >= played + 3 && OurSounds.Hissed == hissed, OurSounds.Played - played + " sounds, " + (OurSounds.Hissed - hissed) + " hisses");
            yield return Steps.Seconds(1); yield return Look(coop, "apart");
            foreach (var one in coop.Dead.All) foreach (var part in one.Pieces) part.Figure.Root.SetActive(false);   // as the figure of a player who is in the Hab
            OurBlood.Now.Clear(); yield return Steps.Seconds(2.2f);
            Check("nobody bleeds while they are hidden", OurBlood.Now.Flying == 0, OurBlood.Now.Flying + " drops");
            while (coop.Dead.All.Count > 0) coop.Dead.Remove(coop.Dead.All[0]);
            OurBlood.Now.Clear(); yield return Steps.Seconds(2.2f);
            Check("a body that is gone bleeds no more", OurBlood.Now.Flying == 0, OurBlood.Now.Flying + " drops");

            var me = coop.Own.Player; var leg = Bones.RightKnee; fine = Plane(coop, coop.Own.Body, ref leg, out normal, out away);
            played = OurSounds.Played; hissed = OurSounds.Hissed; if (fine) coop.Wounds.Limb(me, 1, leg, normal, away, Vector3.zero);
            yield return Steps.Seconds(0.5f); OurBlood.Now.Clear(); yield return Steps.Seconds(3);
            Check("the player's own stump is heard, beat by beat, and the air", OurSounds.Played >= played + 6 && OurSounds.Hissed == hissed + 1, OurSounds.Played - played + " sounds, " + (OurSounds.Hissed - hissed) + " hisses");
            many = OurBlood.Now.Flying; Check("the player's own stump bleeds in beats", fine && many >= 12 && many <= 24, many + " globules in 3 s");
            coop.Wounds.Patched(me, 1); OurBlood.Now.Clear(); yield return Steps.Seconds(2.2f);
            Check("until a patch kit closes it", OurBlood.Now.Flying == 0, OurBlood.Now.Flying + " globules");
            coop.Wounds.NewLife(me); while (coop.Dead.All.Count > 0) coop.Dead.Remove(coop.Dead.All[0]);
        }

        // Until the first blood of a wound flies, and a little longer. How many pieces of bodies there were by then.
        static int sPieces; static string sWhen;
        static IEnumerator Burst(Coop coop)
        {
            var from = Time.realtimeSinceStartup;
            while (OurBlood.Now.Flying < 10 && Time.realtimeSinceStartup < from + 3) yield return null;   // a drop out of an older wound is none
            sPieces = coop.Dead.Pieces.Count(); sWhen = "after " + (Time.realtimeSinceStartup - from).ToString("F2") + " s, " + sPieces + " pieces, ";
            yield return Steps.Seconds(0.2f);
        }

        // Across the middle of a limb
        static bool Plane(Coop coop, PlayerBody body, ref int bone, out P3 normal, out float away)
        {
            var kit = coop.Kit.Body; var axis = kit.SkinTurned[bone].Back * (kit.SkinAt[bone + 1] - kit.SkinAt[bone]); normal = axis.Unit;
            return Wound.Across(kit, body.Look.Shape, ref bone, axis * 0.5f, ref normal, out away);
        }

        // One of each, between the player and the wall. Embers only at Full: they glow red at every level, and the red points are counted
        static void Everything(bool air)
        {
            uint seed = air ? 10u : 50u;
            var eyes = LynxCameraController.MainCameraTransform;
            foreach (Spill what in Enum.GetValues(typeof(Spill)))
                if (what != Spill.Embers || Ends.Level == Gore.Full) OurBlood.Make(what, eyes.position + eyes.rotation * new Vector3((int)what % 5 * 0.4f - 0.8f, (int)what / 5 * 0.35f - 0.35f, 2.2f), eyes.forward + eyes.up * 0.4f, 1, air, ++seed, default, (int)what % 4);
            OurBlood.Hit(Ahead(2.4f), -eyes.forward, 10, 12, false, air, ++seed, default, 1);
        }

        static Vector3 Ahead(float metres) { var eyes = LynxCameraController.MainCameraTransform; return eyes.position + eyes.forward * metres; }
        static void Check(string what, bool good, string seen = "") { sSay("OUR BLOOD " + what + ": " + (good ? "PASS" : "FAIL") + (seen == "" ? "" : ", " + seen)); }

        // A copy of the helmet's light, from the eyes. Without one this corner of the dock is so dim that everything dark has the same colour.
        internal static GameObject Lamp()
        {
            var helmet = Resources.FindObjectsOfTypeAll<HelmetSpotlightToggleSender>().FirstOrDefault(h => h.gameObject.scene.IsValid());
            var its = helmet == null ? null : sLight.Of(helmet);
            sSay?.Invoke("OUR BLOOD is looked at by " + (its == null ? "no light of ours" : "the helmet's light, of " + its.intensity + " and " + its.range + " m"));
            if (its == null) return null;
            var lamp = UnityEngine.Object.Instantiate(its.gameObject);
            foreach (var tells in lamp.GetComponentsInChildren<HelmetSpotlightToggleSender>(true)) UnityEngine.Object.DestroyImmediate(tells);   // before it tells the game that the player's light is on
            var eyes = LynxCameraController.MainCameraTransform; lamp.transform.SetPositionAndRotation(eyes.position, eyes.rotation);
            lamp.SetActive(true); lamp.GetComponent<Light>().enabled = true;
            return lamp;
        }

        // The picture that the player sees: kept for a look at it, and its red points counted.
        static IEnumerator Look(Coop coop, string name)
        {
            sRed = -1;
            coop.StartCoroutine(Count());
            for (var until = Time.realtimeSinceStartup + 5; sRed < 0 && Time.realtimeSinceStartup < until;) yield return null;
            if (sRed < 0) throw new TimeoutException("no picture");
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "blood-" + name + ".png"));
            yield return null; yield return null;
        }

        static IEnumerator Count()
        {
            yield return new WaitForEndOfFrame();
            var picture = ScreenCapture.CaptureScreenshotAsTexture();
            var red = 0;
            foreach (var p in picture.GetPixels32()) if (p.r > 25 && p.r > 2.2f * p.g && p.r > 2.2f * p.b) red++;
            UnityEngine.Object.Destroy(picture);
            sRed = red;
        }
    }
}
