// Test only (-Share 4): the dead with somebody else in the ship. This player dies, and the stand-in takes hold of the body, carries it off and tears limbs off it. This player takes hold of it as well and cuts
// it in two. Then the stand-in dies too, in two, and is back. That body goes into the furnace, and one more into the processor (MachineTest.cs). At the end, whoever comes later sees what still lies there. Hosting, this PC puts the cuts in order, and joining the stand-in does.
using System;
using System.Collections;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class DeadTest
    {
        static Coop sCoop; static string sFolder; static Action<string> sSay;

        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static void Order(int order, Vector3 at, float aside) { sCoop.Session.Send(Msg.Mark, new Mark { Visit = sCoop.Visit, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = Vectors.V(at), Normal = new Vec(order, aside, 0) } }.ToBytes()); }
        static int Blood() { return OurBlood.Now.Flying; }
        // For a second after a cut, whoever made it: its first blood comes with the piece. before: what flew before it.
        static IEnumerator Bleeds(string what, int before)
        {
            var most = 0; for (var end = Time.time + 1; Time.time < end; ) { most = Mathf.Max(most, Blood() - before); yield return null; }
            sSay("DEAD, " + what + " bleeds: " + most + " more globules within a second, " + before + " before" + Passed(most >= 20));
        }
        static Vector3 Centre(Collider[] shapes) { var sum = Vector3.zero; foreach (var shape in shapes) sum += shape.bounds.center; return sum / Mathf.Max(1, shapes.Length); }

        // This player is inside that piece, and neither pushes the other. lies: where it was put.
        static void Inside(string how, LimpBody piece, Vector3 lies, Collider[] solid, Rigidbody body)
        {
            var inside = piece.Within(solid); var went = Vector3.Distance(piece.Middle(), lies); var drifts = body.velocity.magnitude;
            sSay("DEAD, and " + how + " where their body lies: in each other " + inside + ", the body went " + (went * 100).ToString("F1") + " cm, and this player moves at " + drifts.ToString("F2") + " m/s" + Passed(inside && went < 0.05f && drifts < 0.05f));
        }

        // Of a piece that somebody else moves, this PC never says that it rests.
        static bool Still(LimpBody piece) => piece.Calming.Rests || (sCoop.SharedDead.MoverOf(piece) != sCoop.Me && Enumerable.Range(0, Limbs.Count).Select(piece.Limb).All(l => l == null || l.velocity.magnitude < Calming.SlowMove));

        static IEnumerator Until(Func<bool> so, float most) { for (var end = Time.realtimeSinceStartup + most; !so() && Time.realtimeSinceStartup < end; ) yield return null; }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; var shared = coop.SharedDead; BeamTest.Ready(); var eyes = LynxCameraController.MainCameraTransform;
            yield return Until(() => coop.Own.Body != null && coop.Visible().Length > 0 && coop.FigureOf(coop.Visible()[0]) != null, 60);
            if (coop.Own.Body == null || coop.Visible().Length == 0) { say("DEAD: no own body, or nobody else is there. RESULT FAIL"); yield break; }
            var other = coop.Visible()[0]; Order(1, eyes.position + eyes.forward * 4 + eyes.right * 2, 0); yield return Steps.Seconds(2);

            // This player dies. The others hear of it, and where each limb is.
            var body = BeamTest.Body(); var solid = body.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray(); var middle = Quaternion.Inverse(body.rotation) * (Centre(solid) - body.position);
            body.velocity = eyes.right * 0.3f; yield return new WaitForFixedUpdate();
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager; var me = manager.CreateEntityQuery(typeof(SingletonLocalPlayer)).GetSingletonEntity();
            Player.SetGodMode(me, manager, false);   // in Free Play nobody can die
            var health = manager.GetComponentData<HealthComponent>(me); health.Current = 0; manager.SetComponentData(me, health);
            yield return Until(() => coop.Dead.Watching, 5); var dead = coop.Dead.All.LastOrDefault(); var told = shared.Told; yield return Steps.Seconds(2);
            say("DEAD, this player: a body " + (dead != null) + ", looking out of it " + coop.Dead.Watching + ", moved by player " + (dead == null ? -1 : shared.MoverOf(dead.Pieces[0])) + ", told " + (shared.Told - told) + " times in 2 s"
                + Passed(dead != null && coop.Dead.Watching && shared.MoverOf(dead.Pieces[0]) == coop.Me && shared.Told - told >= 10)); if (dead == null) yield break;
            // Their body is put where the game brings them back, which is where they began. They come back inside it, and neither pushes the other.
            var first = dead.Pieces[0]; var lay = first.Middle(); var home = manager.GetComponentData<RespawnLocation>(me); var lies = (Vector3)home.Position + (Quaternion)home.Rotation * middle; MachineTest.Put(first, lies);
            var screen = Resources.FindObjectsOfTypeAll<GameOverMessageController>().OrderByDescending(s => s.isActiveAndEnabled).FirstOrDefault(s => s.gameObject.scene.IsValid());
            if (screen != null) AccessTools.Method(typeof(GameOverMessageController), "RespawnPlayer").Invoke(screen, null);
            yield return Until(() => !coop.Dead.Watching && Injury.Living() && !Game.Loading && GameSession.CurrentGameState == GameSession.GameState.Gameplay, 30); yield return Steps.Seconds(2);
            Inside("back", first, lies, solid, body);

            // Put back while they live, by what the game does with whoever stays outside too long, and the mod after a death in Free Play. Once to learn where that is, and once more with the body there.
            var area = OwnCutter.Own<PlayableAreaUIController>(); Action back = () => area.StartCoroutine((IEnumerator)AccessTools.Method(typeof(PlayableAreaUIController), "TeleportPlayer").Invoke(area, new object[] { manager }));
            if (area == null) say("DEAD, and put back where their body lies: the game can't be asked for it. RESULT FAIL");
            else
            {
                MachineTest.Put(first, lay); back(); yield return Steps.Seconds(1); lies = Centre(solid); body.position += Vector3.up * 3; yield return Steps.Seconds(0.2f); MachineTest.Put(first, lies); yield return Steps.Seconds(0.2f);
                back(); yield return Steps.Seconds(2); Inside("put back", first, lies, solid, body);
            }
            // Where it was: what follows goes on as if nobody had moved it. The stand-in takes hold of it at the place that it heard of last, so it has to know of this one first.
            // That a body rests is told in order, as the stand-in's orders are, so none that comes after it can overtake it.
            MachineTest.Put(first, lay); yield return Until(() => first.Calming.Rests, 5); var rested = shared.Told; yield return Until(() => shared.Told > rested, 2);

            // The stand-in takes hold of it and carries it 1.5 m up.
            var limp = dead.Pieces[0]; var from = limp.Middle(); Order(21, from, 0); yield return Until(() => shared.MoverOf(limp) == other, 5); var taken = shared.MoverOf(limp) == other; var worst = 0f; var sum = 0f; var frames = 0; var apart = 0f;
            for (var end = Time.time + 3; Time.time < end; ) { yield return null; var off = shared.Off(limp); worst = Mathf.Max(worst, off); sum += off; frames++; apart = Mathf.Max(apart, limp.Apart()); }
            yield return Steps.Seconds(2); var up = limp.Middle() - from; var left = shared.Off(limp);
            say("DEAD, carried by another player: they have it " + taken + ", off by " + (sum / frames * 100).ToString("F1") + " cm and at most " + (worst * 100).ToString("F1") + ", joints open by at most " + (apart * 1000).ToString("F0") + " mm; it went " + up.y.ToString("F2") + " m up of 1.5, and lies "
                + (left * 1000).ToString("F1") + " mm from where they said" + Passed(taken && worst < 0.25f && sum / frames < 0.05f && Mathf.Abs(up.y - 1.5f) < 0.1f && left >= 0 && left < 0.005f && apart < 0.08f));

            // They tear an arm and a shin off.
            var bled = Blood(); Order(22, limp.Middle(), 0); yield return Until(() => dead.Pieces.Count >= 3, 6); yield return Bleeds("torn by another player, it", bled);
            say("DEAD, torn by another player: " + dead.Pieces.Count + " pieces, moved by " + string.Join(", ", dead.Pieces.Select(p => shared.MoverOf(p).ToString()).ToArray()) + ", with the limbs " + string.Join(" ", dead.Pieces.Select(p => Convert.ToString(p.Plan.Has, 2)).ToArray())
                + Passed(dead.Pieces.Count == 3 && dead.Pieces.All(p => shared.MoverOf(p) == other)));

            yield return Hold(dead, other);

            // In two through the belly, by the one entry that this player's own cutter uses.
            var whole = dead.Pieces.First(p => p.Plan.Limb[Bones.Pelvis] >= 0); var pose = whole.Pose(out var place, out var facing); var waist = whole.Figure.Bone(Bones.Spine1); var way = BodyMeshes.P(Quaternion.Inverse(facing) * waist.up).Unit; var pieces = dead.Pieces.Count; bled = Blood();
            coop.Dead.Ask(dead, new BodyCut { Is = CutKind.InTwo, Bone = Bones.Spine2, Way = way, Away = P3.Dot(way, BodyMeshes.P(Quaternion.Inverse(facing) * (waist.position - place))) + 0.03f, Pose = pose });
            yield return Until(() => dead.Pieces.Count > pieces, 6); yield return Bleeds("cut in two, it", bled); say("DEAD, cut in two: " + dead.Pieces.Count + " pieces of " + pieces + Passed(dead.Pieces.Count == pieces + 1));

            // Now the other one dies, in two through the chest.
            Order(1, eyes.position + eyes.forward * 4, 0); yield return Steps.Seconds(2); var made = shared.Made; var stood = coop.BodyOf(other).position; var lines = Cries.LinesCut; var opened = Cries.LinesOpened; bled = Blood(); Order(20, stood, 1);
            yield return Until(() => shared.Made > made && coop.Dead.All.Last().Pieces.Count > 1, 8); var theirs = coop.Dead.All.Last(); var near = theirs.Pieces.Min(p => Vector3.Distance(p.Middle(), stood)); var hidden = coop.Dead.Fallen(other) && !coop.Visible().Contains(other);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(sFolder, "bodies-dead-theirs.png")); yield return Bleeds("another player, cut in two,", bled); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(sFolder, "bodies-dead-bled.png")); yield return null;
            say("DEAD, another player: a body " + (shared.Made > made) + " in " + theirs.Pieces.Count + " pieces, " + near.ToString("F1") + " m from where they were, moved by " + string.Join(", ", theirs.Pieces.Select(p => shared.MoverOf(p).ToString()).ToArray()) + ", their figure hidden " + hidden
                + Passed(shared.Made > made && theirs.Player == other && theirs.Pieces.Count == 2 && near < 1.5f && hidden && theirs.Pieces.All(p => shared.MoverOf(p) == coop.Me)));
            // The shortest scream that we have, cut off just before its end, and a twentieth of a second for the frames.
            var least = Utter.CutAt(0, true, 0, CryCuts.Screams.Min(c => c.To - c.From), 1) - 0.05;
            yield return Until(() => Cries.LinesCut > lines, 3); say("DEAD, another player: their line opened " + (Cries.LinesOpened - opened) + " time(s) and went dead " + (Cries.LinesCut - lines) + " time(s), after " + Cries.LastLine.ToString("F2") + " s of " + Cries.Last + ", at least " + least.ToString("F2")
                + Passed(Cries.LinesOpened == opened + 1 && Cries.LinesCut == lines + 1 && Cries.LastCried == Uttered.Scream && Cries.LastLine > least && Cries.LastLine < 1.3));
            Order(23, stood, 0); yield return Until(() => coop.Visible().Contains(other), 4); say("DEAD, they are back: shown again " + coop.Visible().Contains(other) + ", their body still there " + coop.Dead.All.Contains(theirs) + Passed(coop.Visible().Contains(other) && coop.Dead.All.Contains(theirs)));

            // Both halves of that into the furnace. Then they die once more, whole, and go into the processor: that body stays known for as long as they are dead.
            yield return MachineTest.Into(coop, theirs, CutKind.Furnace, System.IO.Path.Combine(sFolder, "bodies-dead-furnace"), say);
            made = shared.Made; Order(20, stood, 0); yield return Until(() => shared.Made > made, 8); var last = coop.Dead.All.Last();
            if (shared.Made > made) yield return MachineTest.Into(coop, last, CutKind.Processor, System.IO.Path.Combine(sFolder, "bodies-dead-processor"), say);
            var known = shared.Made > made && coop.Dead.All.Contains(last); Order(23, stood, 0); yield return Until(() => !coop.Dead.All.Contains(last), 5);
            say("DEAD, with nothing left of them: still known while they are dead " + known + ", and once they are back " + coop.Dead.All.Contains(last) + Passed(known && !coop.Dead.All.Contains(last) && !coop.Dead.All.Contains(theirs)));

            // And once frozen. This PC moves that body, so it says when it thaws, and whoever hosts tells that to all.
            made = shared.Made; var usual = Dials.Deaths.Thaws.Now; Dials.Deaths.Thaws.Now = 5; Order(20, stood, 2); yield return Until(() => shared.Made > made, 8); last = coop.Dead.All.Last(); yield return Steps.Seconds(2);
            var ice = last.Pieces[0]; var froze = ice.Fate.ToString(); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(sFolder, "bodies-dead-frozen.png")); var asked = BodyFates.Thawed; yield return Until(() => !ice.Fate.Any, 8); Dials.Deaths.Thaws.Now = usual;
            say("DEAD, frozen: another player's body was " + froze + ", and is " + ice.Fate + " after this PC has asked " + (BodyFates.Thawed - asked) + " time(s) for it to thaw" + Passed(shared.Made > made && froze == "frosted, stiff" && !ice.Fate.Any && BodyFates.Thawed == asked + 1));
            Order(23, stood, 0); yield return Until(() => coop.Visible().Contains(other), 4);
            yield return OldLimb(other);

            // Settled, as the mod itself waits for it before it tells anybody who lies here: the last cut is noted only after its pieces are there.
            yield return Until(() => coop.Dead.Settled && coop.Dead.Pieces.All(Still), 40); say("DEAD at the end: " + shared.Summary()); Order(0, stood, 0);
            yield return Later();
        }

        static bool Plane(ref int bone, out P3 normal, out float away)
        {
            var kit = sCoop.Kit.Body; var axis = kit.SkinTurned[bone].Back * (kit.SkinAt[bone + 1] - kit.SkinAt[bone]); normal = axis.Unit;
            return Wound.Across(kit, sCoop.Own.Body.Look.Shape, ref bone, axis * 0.5f, ref normal, out away);
        }

        // This player's leg comes off, and they get a new one, as from the kiosk. The old one is still the same for everybody: the stand-in carries it off, and then it is cut through the shin.
        static IEnumerator OldLimb(int other)
        {
            const int Number = 9001; var shared = sCoop.SharedDead; var me = sCoop.Me; var eyes = LynxCameraController.MainCameraTransform; int hip = Bones.LeftHip, knee = Bones.LeftKnee;
            if (!Plane(ref hip, out var normal, out var away) || !Plane(ref knee, out var way, out var far)) { sSay("DEAD, a leg of an earlier life: no cut through it. RESULT FAIL"); yield break; }
            sCoop.Wounds.Limb(me, Number, hip, normal, away, Vector3.zero); yield return Until(() => sCoop.Dead.All.Any(d => d.Limb && d.Wound == Number), 5);
            var leg = sCoop.Dead.All.LastOrDefault(d => d.Limb && d.Wound == Number); if (leg == null) { sSay("DEAD, a leg of an earlier life: it didn't come off. RESULT FAIL"); yield break; }
            sCoop.Wounds.NewLimb(me, new[] { Number }); var piece = leg.Pieces[0]; MachineTest.Put(piece, eyes.position + eyes.forward * 2.5f + eyes.right);
            yield return Until(() => piece.Calming.Rests, 10); var told = shared.Told; yield return Until(() => shared.Told > told, 2);   // the stand-in has to know where it lies, as above

            var from = piece.Middle(); Order(21, from, 0); yield return Until(() => shared.MoverOf(piece) == other, 5); var taken = shared.MoverOf(piece) == other; yield return Steps.Seconds(5);
            var up = piece.Middle().y - from.y; var left = shared.Off(piece); sCoop.Dead.Ask(leg, new BodyCut { Is = CutKind.Limb, Bone = (byte)knee, Way = way, Away = far }); yield return Until(() => leg.Pieces.Count > 1, 6);
            sSay("DEAD, a leg of an earlier life: marked as that " + leg.Old + ", another player has it " + taken + ", it went " + up.ToString("F2") + " m up of 1.5 and lies " + (left * 1000).ToString("F1") + " mm from where they said, and a cut makes " + leg.Pieces.Count + " pieces of it"
                + Passed(leg.Old && taken && Mathf.Abs(up - 1.5f) < 0.1f && left >= 0 && left < 0.005f && leg.Pieces.Count == 2));
        }

        // For who comes later. Hosting, the stand-in asks. As a guest, this player leaves and is back. The stand-in can't say what was done to a body, so it is told that here and gives it back.
        static IEnumerator Later()
        {
            var shared = sCoop.SharedDead; var lists = shared.Lists; var was = StayTest.Places(sCoop);
            if (sCoop.Session.IsHost) { Order(28, Vector3.zero, 0); yield return Until(() => shared.Lists > lists, 5); sSay("DEAD, for who comes later: told of " + shared.Here().All.Length + " bodies, " + (shared.Lists - lists) + " times" + Passed(shared.Lists == lists + 1 && shared.Here().All.Length == sCoop.Dead.All.Count)); yield break; }
            sCoop.Session.Send(Msg.Bodies, shared.Here().ToBytes()); yield return Steps.Seconds(1); sCoop.Disconnect(); yield return Steps.Seconds(2); sCoop.Connect(false, null);
            yield return Until(() => shared.Lists > lists && sCoop.Share != null && sCoop.Share.Follows, 40); if (shared.Lists == lists) { sSay("DEAD, for who comes later: nobody has said who lies here. RESULT FAIL"); yield break; }
            yield return StayTest.Look(sCoop, was, "for who comes later", sSay);
        }

        // This player's own hand.
        static IEnumerator Hold(DeadBody dead, int other)
        {
            const int LeftHand = 20; const float Reach = 1.2f; var shared = sCoop.SharedDead; var limp = dead.Pieces.First(p => p.Plan.Limb[Bones.Spine2] >= 0);
            var hands = UnityEngine.Object.FindObjectOfType<GrabController>(); var me = BeamTest.Body(); Func<Vector3> chest = () => limp.Limb(Limbs.Chest).worldCenterOfMass; var way = (chest() - me.position).normalized;
            for (var end = Time.time + 1; Time.time < end; ) { BeamTest.Aim(me, chest() - way * Reach, chest()); yield return null; }
            BeamTest.Press(LeftHand); for (var end = Time.time + 3; !limp.Held && Time.time < end; ) { BeamTest.Aim(me, chest() - way * Reach, chest()); yield return null; }
            var held = limp.Held; var began = limp.Middle(); for (var end = Time.time + 2; Time.time < end; ) { me.velocity = -way * 0.5f; yield return null; }
            var moved = Vector3.Dot(limp.Middle() - began, -way); var mover = shared.MoverOf(limp); BeamTest.LetGo(); hands.ReleaseHands(true); me.velocity = Vector3.zero; yield return Steps.Seconds(0.5f);
            sSay("DEAD, in this player's hand: held " + held + ", came along " + moved.ToString("F1") + " m, moved by player " + mover + ", before by " + other + Passed(held && moved > 0.3f && mover == sCoop.Me));
        }
    }
}
