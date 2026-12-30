// Test only (share=8, with a stand-in that can be hurt): players in each other's hands (Grasping.cs). The game's own hand does it here, by its own keys. The stand-in stays where it is and isn't pulled, so
// this player does all the moving; how two players pull at each other is tested without the game (test\HandHoldTests.cs). What the stand-in got of it is in its own log. How it looks is for a person to see, in bodies-hand-*.png.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class GraspTest
    {
        const int LeftHand = 20, RightHand = 30, ThrowButton = 70;   // the game's numbers for these keys
        const float Near = 1.2f, Lower = 0.45f;                      // metres: from the eyes, and of the chest below the eyes
        const float Within = 1.05f, Beyond = 0.1f;                   // metres: how far their chest is for a hand that has to find them, and by how much all of them is too far away for one that mustn't

        static Coop sCoop; static Action<string> sSay; static Rigidbody sMe; static int sOther; static string sFolder; static Vector3 sFrom, sLook, sPut;
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static PlayerBody Them => sCoop.FigureOf(sOther);
        static Vector3 Chest => Them == null ? sFrom + sLook * Near : Them.Bone(Bones.Spine2).position;
        static void Check(string what, bool good, string seen) => sSay("GRASP " + what + ": " + seen + ". RESULT " + (good ? "PASS" : "FAIL"));

        static IEnumerator Aim(Func<Vector3> at, float seconds, Func<bool> until = null) { for (var end = Time.time + seconds; Time.time < end && (until == null || !until());) { BeamTest.Aim(sMe, sFrom, at()); yield return null; Note(); } }

        // Why the hand was offered nobody, look by look. A run in which it missed for half a minute couldn't say which of its rules had refused them (26 December 2026).
        static readonly Dictionary<string, int> sWhy = new Dictionary<string, int>(); static int sLooks; static string sBefore;
        static void Forget() { sWhy.Clear(); sLooks = sCoop.Grasp.Looks; sBefore = null; }
        static void Note() { var g = sCoop.Grasp; if (g == null) return; var why = g.Refused ?? "offered"; sWhy.TryGetValue(why, out var n); sWhy[why] = n + 1; if (g.Before != null) sBefore = Name(g.Before); }
        static string Name(Transform it) => it.name + " in " + it.root.name + " on layer " + LayerMask.LayerToName(it.gameObject.layer);

        // The same, with where their chest is, as the view stands now, and all that a line to it goes through: also what the mod's own rays pass by, such as triggers and this player.
        static string Said()
        {
            var to = Chest - Eyes.position;
            var way = Physics.RaycastAll(Eyes.position, to, to.magnitude, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).Select(h => Name(h.collider.transform) + (h.collider.isTrigger ? ", a trigger" : "") + ", at " + h.distance.ToString("F2") + " m").ToArray();
            return "; the hand looked " + (sCoop.Grasp.Looks - sLooks) + " times, in frames: " + string.Join(", ", sWhy.OrderByDescending(w => w.Value).Select(w => w.Key + " " + w.Value).ToArray()) + (sBefore == null ? "" : " (" + sBefore + ")") +
                "; " + Where() + "; on the way to their chest: " + (way.Length == 0 ? "nothing" : string.Join("; ", way));
        }

        // How far the hand reaches, and where each joint is that it looks for: metres ahead along the aim, and beside it.
        static readonly string[] sJoints = { "head", "upper chest", "chest", "belly", "hips", "left knee", "right knee", "left foot", "right foot" };   // as in Avatar.Spots
        static string Where()
        {
            var reach = sCoop.Grasp.Reach; return "the hand reaches " + reach.ToString("F2") + " m, and to a joint " + (reach + Grasping.Deep).ToString("F2") + "; they are, ahead and beside the aim: " +
                string.Join(", ", sCoop.SpotsOf(sOther).Select((s, i) => { var ahead = Ahead(s, out var aside); return (i < sJoints.Length ? sJoints[i] : "joint " + i) + " " + ahead.ToString("F2") + " and " + aside.ToString("F2"); }).ToArray());
        }
        static float Ahead(Vector3 at, out float aside) { var to = at - Eyes.position; var ahead = Vector3.Dot(to, Eyes.forward); aside = (to - Eyes.forward * ahead).magnitude; return ahead; }
        static float ToChest() => Vector3.Distance(Chest, Eyes.position);
        static Vector3 Knee => Them == null ? sFrom + sLook : Them.Bone(Bones.RightKnee).position;
        static float ToKnee() => Vector3.Distance(Knee, Eyes.position);
        static float ToNearest() => sCoop.SpotsOf(sOther).Min(s => Vector3.Distance(s, Eyes.position));

        // Its eyes are at that distance, with its chest about straight ahead, and it may be held.
        static IEnumerator Place(int order, float far)
        {
            yield return Aim(() => sFrom + sLook, 0.3f); sPut = sFrom + sLook * far + Eyes.up * Lower; HazardTest.Order(sCoop, order, sPut, 0);
            yield return Aim(() => sFrom + sLook, 1.5f); yield return Aim(() => sFrom + sLook, 15, () => !sCoop.Catch.SafeNow(sOther) && !sCoop.Catch.SafeNow(sCoop.Me));
        }

        // The same, but it is moved until what a hand goes by is that far away: its chest, or whatever of it is nearest. Put there by its eyes alone, its chest was up to 1.45 m away or less than 1.25, by how the body happened to hang that time,
        // and the hand finds nothing beyond that: two runs out of five failed (26 December 2026). After a push the stand-in needs 6 s to be back in its place.
        static IEnumerator Bring(int order, float far, Func<float> now, Func<Vector3> at = null)
        {
            at ??= () => Chest; yield return Place(order, Near);
            for (var i = 0; i < 6; i++)
            {
                yield return Aim(at, i == 0 ? 8 : 1, () => (sCoop.BodyOf(sOther).position - sPut).magnitude < 0.05f); yield return Aim(at, 0.3f);
                var off = far - now(); if (Mathf.Abs(off) < 0.02f) yield break;
                sPut += (at() - Eyes.position).normalized * off; HazardTest.Order(sCoop, order, sPut, 0); yield return Aim(at, 0.3f);
            }
        }

        static IEnumerator Take(int key, Func<Vector3> at = null) { Forget(); BeamTest.Press(key); yield return Aim(at ?? (() => Chest), 3, () => sCoop.Grasp.Holds > 0); }
        static IEnumerator Leave() { BeamTest.Drop(); BeamTest.Release(); yield return Steps.Seconds(1); }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = BeamTest.Body(); sOther = coop.Visible().FirstOrDefault(); BeamTest.Ready();
            for (var end = Time.time + 60; Them == null && Time.time < end;) yield return null;
            if (Them == null || coop.Grasp == null || coop.Catch == null) { say("GRASP: the stand-in has no figure, or holding by hand is off. RESULT FAIL"); yield break; }
            if (!PastTest.Room(out sFrom, out sLook)) { say("GRASP: no free place for it. RESULT FAIL"); yield break; }
            for (var end = Time.time + 10; Time.time < end && (coop.Grasp.Reach == 0 || !Seen(Chest, out _));) yield return Aim(() => sFrom + sLook, 0.1f);   // the hand has looked once, and the suit is ready to be looked at. Otherwise the first looks go by its rounded shapes
            try { yield return Holding(); yield return Throwing(); yield return Escaping(); yield return Held(); yield return Dead(); yield return WoundHoldTest.Run(coop, folder, say, sMe, sOther, sFrom, sLook); }
            finally { BeamTest.Beside = -1; BeamTest.LetGo(); Catching.TestTap = null; HazardTest.Order(coop, 0, sFrom, 0); }
        }

        // Their suit on the way there. False: there is none, or it isn't ready.
        static bool Seen(Vector3 at, out Under on) => UnderAim.First(sCoop, Eyes.position, Eyes.position + (at - Eyes.position).normalized * 6, out on) && on.Player == sOther && UnderAim.Wrong == null;

        // The hand finds them only within its reach, keeps them at arm's length, and lets go with the key.
        static IEnumerator Holding()
        {
            var g = sCoop.Grasp; yield return Bring(1, g.Reach + Grasping.Deep + Beyond, ToNearest); var far = g.Offered; yield return Aim(() => Chest, 0.5f); far = g.Offered - far; var nearest = ToNearest();
            yield return Bring(1, Within, ToChest);
            var off = Chest + Eyes.right * 2;   // once: a place that is beside them as the view stands runs away from it, and the view spins after it
            yield return Aim(() => off, 0.5f); var beside = g.Offered; yield return Aim(() => off, 0.5f); beside = g.Offered - beside; var at = g.Offered; Forget(); yield return Aim(() => Chest, 0.5f); at = g.Offered - at;
            Check("the hand sees them", far == 0 && nearest > g.Reach + Grasping.Deep && beside == 0 && at > 5, "offered " + far + " times with all of them at least " + nearest.ToString("F2") + " m away, " + beside + " times 2 m beside them, " + at + " times at their chest" + (at > 5 ? "; " + Where() : Said()));
            foreach (var key in new[] { LeftHand, RightHand })
            {
                var name = key == LeftHand ? "Z, the left hand" : "X, the right hand"; int taken = g.Taken, gone = g.LetGoes, shoves = g.Shoves; yield return Bring(1, Within, ToChest); yield return Take(key);
                if (g.Holds == 0) { Check(name, false, "it doesn't take hold" + Said()); yield return Leave(); continue; }
                if (key == LeftHand) { yield return Steps.Seconds(0.5f); ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-hand-holds.png")); }

                // Nobody steers. Then this player drifts away, and the arm brings them back.
                var look = Eyes.rotation; yield return Steps.Seconds(3); var strays = g.Strays; var turned = Quaternion.Angle(look, Eyes.rotation); var speed = sMe.velocity.magnitude;
                sMe.velocity = -Eyes.forward * 1.5f; var most = 0f; for (var end = Time.time + 3; Time.time < end;) { most = Mathf.Max(most, g.Strays); yield return null; }
                var back = g.Strays; var kept = g.Holds; yield return Leave(); var play = Dials.Hands.Play / 100;
                Check(name, kept == 1 && strays < play + 0.05f && back < play + 0.05f && most > play + 0.1f && turned < 2 && speed < 0.1f && g.Taken == taken + 1 && g.LetGoes == gone + 1 && g.Holds == 0 && g.Shoves == shoves,
                    "after 3 s " + strays.ToString("F2") + " m from the hand at " + speed.ToString("F2") + " m/s, the view turned by " + turned.ToString("F1") + " degrees; sent away it went " + most.ToString("F2") + " m, and came back to " + back.ToString("F2") + "; holds " + kept + " then " + g.Holds + ", taken " + (g.Taken - taken) + ", let go " + (g.LetGoes - gone) + ", pushed off " + (g.Shoves - shoves));
            }
        }

        // The game's throw, with its own key, while the hand has them.
        static IEnumerator Throwing()
        {
            var g = sCoop.Grasp; yield return Bring(1, Within, ToChest); yield return Take(LeftHand); var had = g.Holds; var said = had == 1 ? "" : Said(); yield return Steps.Seconds(1); var shoves = g.Shoves; g.LastShove = 0;
            BeamTest.Beside = LeftHand; BeamTest.Press(ThrowButton); yield return Steps.Seconds(0.2f); yield return Leave(); float limit = Dials.Throw.Speed;
            Check("a throw", had == 1 && g.Shoves == shoves + 1 && g.LastShove > 0.5f && g.LastShove <= limit + 0.01f && g.Holds == 0, "held " + had + ", sent off " + (g.Shoves - shoves) + " times at " + g.LastShove.ToString("F1") + " m/s, at most " + limit + said);
        }

        // The stand-in breaks out of this player's hand after a while: the same shock as from a grapple, and nobody takes hold of it for a moment.
        // It begins at a knee, where the hand finds the joint, but the suit before it is still out of reach. Such a hold is on no bone at first, and has to come to the suit. The chest can't show that: its box stands out further than the hand looks for joints behind the suit.
        static IEnumerator Escaping()
        {
            var g = sCoop.Grasp; var c = sCoop.Catch; Func<Vector3> knee = () => Knee; yield return Bring(2, Within, ToKnee, knee); var thick = Seen(Knee, out var on) ? ToKnee() - on.Far : 0; yield return Bring(2, g.Reach + Mathf.Min((thick + Grasping.Deep) / 2, Grasping.Deep - 0.03f), ToKnee, knee);
            var far = ToKnee(); var landed = g.Landed; yield return Take(RightHand, knee); var had = g.Holds; var said = had == 1 ? "" : Said(); var shocks = c.Shocks; var began = Time.time;
            int bone = HandHold.NoBone; var strays = 0f; for (var end = Time.time + 8; Time.time < end && c.Shocks == shocks;) { if (g.Holds > 0) { bone = g.Lies; strays = g.Strays; } yield return null; }   // nobody aims: that would keep this player in place, and they have to be drawn near
            landed = g.Landed - landed;
            var took = Time.time - began; var stunned = c.Stunned; var holds = g.Holds; var safe = c.SafeNow(sOther); BeamTest.Release(); yield return Aim(knee, 0.2f); BeamTest.Press(RightHand); yield return Aim(knee, 0.8f); var again = g.Holds; BeamTest.Release();
            Check("they break out of this player's hand", had == 1 && landed == 1 && bone != HandHold.NoBone && Bones.Limb(bone) == Bones.Limb(Bones.RightKnee) && strays < Dials.Hands.Play / 100 + 0.1f && c.Shocks == shocks + 1 && stunned && safe && holds == 0 && again == 0, "held " + had + " with the knee " + far.ToString("F2") + " m away and " + thick.ToString("F2") + " m inside the suit; the hand came to the suit " + landed + " times, at bone " + bone + (bone != HandHold.NoBone && Bones.Limb(bone) == Bones.Limb(Bones.RightKnee) ? " of that leg" : ", which isn't that leg") + ", which ended " + strays.ToString("F2") + " m from the hand; shocked " + (c.Shocks - shocks) + " times after " + took.ToString("F1") + " s; holds " + holds + ", and " + again + " on trying again at once; stunned " + stunned + ", they are safe " + safe + said);
            yield return Aim(() => sFrom + sLook, 15, () => !c.Stunned); yield return Steps.Seconds(0.5f);
        }

        // The stand-in holds this player, who is pulled to it, keeps their view, and gets free with the up-thrust key.
        static IEnumerator Held()
        {
            const float Far = 2.2f; var c = sCoop.Catch; try { Shows(); } catch (Exception e) { NoPicture(e); } yield return Place(25, Far); var from = Eyes.position; var look = Eyes.rotation; Func<float> apart = () => Vector3.Distance(Eyes.position, sFrom + sLook * Far + look * Vector3.up * Lower);
            var start = apart(); for (var end = Time.time + 5; !c.Held && Time.time < end;) yield return null; var held = c.Held && c.Grasped.Contains(sOther); var fastest = 0f; for (var end = Time.time + 3; Time.time < end;) { fastest = Mathf.Max(fastest, sMe.velocity.magnitude); yield return null; }
            var near = apart(); var turned = Quaternion.Angle(look, Eyes.rotation); var speed = sMe.velocity.magnitude; var up = c.Blocked; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-hand-held.png")); yield return Steps.Seconds(0.3f);
            Check("in somebody's hands", held && near < 1.2f && near > 0.8f && fastest > 0.2f && fastest < 4 && speed < 0.1f && turned < 2 && up > 0, "held " + held + ", drawn from " + start.ToString("F2") + " to " + near.ToString("F2") + " m, where 1.00 is wanted, at up to " + fastest.ToString("F1") + " m/s and " + speed.ToString("F2") + " in the end; the view turned by " + turned.ToString("F1") + " degrees; keys taken " + up);

            var side = FromTheSide(); while (true) { try { if (!side.MoveNext()) break; } catch (Exception e) { NoPicture(e); break; } yield return side.Current; }   // only pictures: they stop no other line
            var breaks = c.Breaks; var began = Time.realtimeSinceStartup; var next = 0f; Catching.TestTap = () => { if (Time.realtimeSinceStartup < next) return false; next = Time.realtimeSinceStartup + 1 / 8f; return true; };
            while (c.Breaks == breaks && Time.realtimeSinceStartup < began + 8) yield return null; var took = Time.realtimeSinceStartup - began; Catching.TestTap = null; yield return Steps.Seconds(0.5f);
            Check("breaking free, 8 taps a second", c.Breaks == breaks + 1 && !c.Held && c.Blocked == 0 && took > 1 && took < 4 && c.SafeNow(sCoop.Me), "after " + took.ToString("F1") + " s; held still " + c.Held + ", keys taken " + c.Blocked + ", safe now " + c.SafeNow(sCoop.Me));
            HazardTest.Order(sCoop, 1, sFrom + sLook * 5, 0); sMe.velocity = Vector3.zero;
        }

        static void NoPicture(Exception e) => sSay("GRASP the hand from the side: no picture, or not a right one: " + e);

        // Tells the stand-in where on the chest its hand goes. It knows no suit, but all of them are alike: a spot on its own chest, which this player can look at, is one on this player's as well.
        // The lower bone first: it is as far below the eyes as the spot that the stand-in pulls at.
        static void Shows()
        {
            foreach (var bone in new[] { Bones.Spine2, Bones.Spine3 })
            {
                var to = Them.Bone(bone).position - Eyes.position; if (!UnderAim.First(sCoop, Eyes.position, Eyes.position + to.normalized * 3, out var on) || on.Player != sOther || UnderAim.Wrong != null) continue;
                if (on.Bone != Bones.Spine3 && on.Bone != Bones.Spine2) continue;   // an arm is in front of it
                HazardTest.Order(sCoop, 27, BodyMeshes.V(on.At), on.Bone); return;
            }
            sSay("GRASP the hand from the side: no spot on the stand-in's chest could be seen" + (UnderAim.Wrong == null ? "" : " (" + UnderAim.Wrong + ")") + ", so its hand goes to the joint in this player's, and the pictures say nothing");
        }

        // The stand-in's hand on this player's chest, from both sides of its arm: whether it lies on the suit, goes into it or stops short of it. From one's own eyes that can't be seen.
        // For the pictures this player is drawn whole, as the others see them, and the game's own arms and the display are away.
        static IEnumerator FromTheSide()
        {
            var own = sCoop.Own.Body; var place = Vector3.zero; Func<bool> held = () => sCoop.Grasp.HandOn(sOther, true, out place, out _);
            if (own == null || Them == null || !held()) { sSay("GRASP the hand from the side: no picture, own body there " + (own != null) + ", held " + sCoop.Catch.Held); yield break; }
            var arms = UnityEngine.Object.FindObjectOfType<GrabController>().GetComponentsInChildren<Renderer>(true).Where(r => !r.forceRenderingOff).ToArray();
            var screens = Resources.FindObjectsOfTypeAll<Canvas>().Where(s => s.enabled && s.gameObject.scene.IsValid()).ToArray();
            var eyes = LynxCameraController.MainCamera; var camera = new GameObject("ShipCoop hand camera").AddComponent<Camera>(); camera.CopyFrom(eyes); camera.depth = eyes.depth + 10; camera.fieldOfView = 40;
            var light = new GameObject("ShipCoop hand light").AddComponent<Light>(); light.type = LightType.Point; light.range = 30; light.intensity = 40;   // BodyTest has 150, from further away: here that burnt out the sleeves
            try
            {
                own.See(SeenBy.Others); foreach (var r in arms) r.forceRenderingOff = true; foreach (var s in screens) s.enabled = false;
                foreach (var side in new[] { "right", "left" })
                {
                    Action look = () =>
                    {
                        held(); camera.transform.position = place + Eyes.right * (side == "right" ? 0.85f : -0.85f) + Eyes.forward * 0.3f + Eyes.up * 0.35f;   // a little to the front, past this player's own shoulder
                        camera.transform.LookAt(place, Eyes.up); light.transform.position = camera.transform.position + Eyes.up * 1.5f;
                    };
                    for (var end = Time.time + 0.4f; Time.time < end;) { look(); yield return null; }
                    look(); ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-hand-held-" + side + ".png")); yield return null; yield return null;
                }
                var wrist = Them.Bone(Bones.LeftHand); var last = Them.Bone(Bones.LeftHand + 6).position; var tip = last + (last - Them.Bone(Bones.LeftHand + 5).position) * 0.8f; var way = (place - Them.Bone(Bones.LeftShoulder).position).normalized;
                sSay("GRASP the hand from the side: its wrist is " + Vector3.Distance(wrist.position, place).ToString("F2") + " m from the spot on the chest, and its longest finger ends " + Vector3.Distance(tip, place).ToString("F2") + " m from it, " +
                    Vector3.Dot(tip - place, way).ToString("F2") + " m past it along the arm. Judged by bodies-hand-held-right.png and -left.png");
                sSay("GRASP the search for its place: at most " + Clasp.Slowest.ToString("F1") + " ms beside the game, and all of it at most " + BodySenses.Longest.ToString("F2") + " ms of a frame");
            }
            finally
            {
                if (!own.Gone) own.See(SeenBy.Alive); foreach (var r in arms) if (r != null) r.forceRenderingOff = false; foreach (var s in screens) if (s != null) s.enabled = true;
                UnityEngine.Object.Destroy(camera.gameObject); UnityEngine.Object.Destroy(light.gameObject);
            }
        }

        // Its body in the hand touches this player no more, and does again a second after they have let go.
        static IEnumerator Dead()
        {
            var g = sCoop.Grasp; yield return Place(1, Near); HazardTest.Order(sCoop, 20, sFrom, 0); for (var end = Time.time + 5; sCoop.Dead.All.Count == 0 && Time.time < end;) yield return Aim(() => sFrom + sLook, 0.1f);
            var dead = sCoop.Dead.All.LastOrDefault(); if (dead == null || dead.Pieces.Count == 0) { Check("a dead body", false, "there is none"); yield break; }
            var limp = dead.Pieces[0]; Func<Vector3> chest = () => limp.Limb(Limbs.Chest).worldCenterOfMass; var mine = sMe.GetComponentsInChildren<Collider>().First(c => c.enabled && !c.isTrigger); var its = limp.Limb(Limbs.Chest).GetComponentsInChildren<Collider>().First();
            Func<IEnumerator> go = () => To(chest, Near); yield return go(); BeamTest.Press(LeftHand); for (var end = Time.time + 3; !limp.Held && Time.time < end;) yield return go();
            var held = limp.Held; var carries = 0; var past = false; var fastest = 0f;   // the hand rests much nearer than the body is thick, so the two lie in each other
            for (var end = Time.time + 3; Time.time < end;) { carries = Math.Max(carries, g.Carries); past |= Physics.GetIgnoreCollision(mine, its); if (Time.time > end - 1) fastest = Mathf.Max(fastest, sMe.velocity.magnitude); yield return null; }
            ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-hand-dead.png")); yield return Steps.Seconds(0.2f);
            BeamTest.Release(); sMe.velocity = -Eyes.forward; yield return Steps.Seconds(2); var again = !Physics.GetIgnoreCollision(mine, its);
            Check("a dead body in the hand", held && carries == 1 && past && again && g.Carries == 0 && fastest < 0.3f, "held " + held + ", passes through its holder " + past + ", who is pushed about at up to " + fastest.ToString("F2") + " m/s; touches them again 2 s after they let go " + again);
            HazardTest.Order(sCoop, 23, sFrom, 0); yield return Steps.Seconds(1);
        }

        static IEnumerator To(Func<Vector3> at, float far) { for (var end = Time.time + 0.5f; Time.time < end;) { BeamTest.Aim(sMe, at() - sLook * far, at()); yield return null; } }
    }
}
