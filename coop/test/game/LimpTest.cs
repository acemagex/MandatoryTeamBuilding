// Test only (role=limp): bodies that go limp, in a real bay. The player's own death seen from its head, eight bodies at once and what they cost, a blast, the grapple, and which one goes for the ninth.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    public static class LimpTest
    {
        static Coop sCoop; static string sFolder; static Action<string> sSay;

        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static IEnumerator Shot(string name) { yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-limp-" + name + ".png")); yield return null; yield return null; }
        // Which limbs of these have their middle in the player's picture right now, whatever is in front of them.
        // past: a body that may hide them, or null. Its round shapes are a little thinner than the suit, so what is looked along is 6 cm wide.
        public static string[] InPicture(IEnumerable<LimpBody> pieces, LimpBody past = null)
        {
            var camera = LynxCameraController.MainCamera; var all = new List<string>();
            foreach (var piece in pieces) for (var i = 0; i < Limbs.Count; i++)
            {
                var limb = piece.Limb(i); if (limb == null || i == Limbs.Head) continue; var at = camera.WorldToViewportPoint(limb.worldCenterOfMass);
                if (!(at.z > 0.1f && at.x > 0 && at.x < 1 && at.y > 0 && at.y < 1)) continue;
                var from = camera.transform.position; var to = limb.worldCenterOfMass - from; if (past != null && Physics.SphereCastAll(from, 0.06f, to, to.magnitude, ~0, QueryTriggerInteraction.Ignore).Any(h => past.Has(h.collider))) continue;
                all.Add(Bones.Names[Limbs.Bone[i]].Replace("rig_", ""));
            }
            return all.ToArray();
        }

        static float Middle(List<float> l) { return l.Count == 0 ? 0 : l.OrderBy(t => t).ElementAt(l.Count / 2); }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say;
            for (var end = Time.realtimeSinceStartup + 60; coop.Own.Body == null && Time.realtimeSinceStartup < end; ) yield return null;
            say("LIMP: own body there " + (coop.Own.Body != null) + Passed(coop.Own.Body != null)); if (coop.Own.Body == null) yield break;
            yield return Death();
            yield return BodyTest.Dressed(coop, sFigures, say);
            yield return Eight();
            yield return Blown();
            yield return Pulled();
            yield return ByHand();
            yield return Halved();
            yield return Struck();
            yield return Ninth();
        }

        // Bodies that fly at the player, each aimed by where its own chest is, as they lean in different ways: whichever limbs touch them, each body is one hit. Free Play takes no health for it, but the game asks all the same whether it would hurt. That starts at 7.5 kg
        // and 10 m/s, so an arm alone never does. What touches the player is heard from Unity itself: a hit that BodyMissile misses shows then, and so does a body that flew past.
        static IEnumerator Struck()
        {
            while (sCoop.Dead.All.Count > 0) sCoop.Dead.Remove(sCoop.Dead.All[0]);
            const int Thrown = 4; const float Heavy = 7.5f, Fast = 10, Chest = 0.4f;   // Chest: how far below the eyes it is, in metres, more or less
            var me = BeamTest.Body(); var eyes = LynxCameraController.MainCameraTransform; var from = eyes.position; var ahead = eyes.forward; var felt = me.gameObject.AddComponent<Touches>().All; int hits = 0, twice = 0, never = 0, past = 0, more = 0;
            for (var i = 0; i < Thrown; i++)
            {
                BeamTest.Aim(me, from, from + ahead); yield return new WaitForFixedUpdate(); yield return null;   // the one before pushed this player away and turned them
                felt.Clear(); int had = BodyMissile.Counted, spared = BodyMissile.Spared;
                var dead = Die(i % 4, me.worldCenterOfMass + ahead * 4 + Facing(i % 4) * Vector3.up * Chest, Vector3.zero, Vector3.zero); if (dead == null) { sSay("STRUCK: no body. RESULT FAIL"); break; }
                var piece = dead.Pieces[0]; piece.Push((me.worldCenterOfMass - piece.Limb(Limbs.Chest).worldCenterOfMass).normalized * 16);
                yield return Steps.Seconds(0.6f); sCoop.Dead.Remove(dead);
                var counted = BodyMissile.Counted - had; var hard = felt.Count(t => t.Kg >= Heavy && t.Speed >= Fast); more += BodyMissile.Spared - spared;
                if (counted > 0) hits++; if (counted > 1) twice++; if (counted == 0 && hard > 0) never++; if (felt.Count == 0) past++;
                sSay("  body " + (i + 1) + (felt.Count == 0 ? " flew past" : " touched with " + string.Join(", ", felt.Select(t => t.Limb + " (" + t.Kg.ToString("F0") + " kg, " + t.Speed.ToString("F1") + " m/s)").ToArray()) + "; " + hard + " of these can hurt") + ", counted " + counted + " times");
            }
            UnityEngine.Object.Destroy(me.GetComponent<Touches>()); me.velocity = me.angularVelocity = Vector3.zero;
            sSay("STRUCK by " + Thrown + " bodies at 16 m/s: " + hits + " hit, " + twice + " of them counted more than once, " + never + " touched hard enough to hurt and never counted, " + past + " flew past, " + more + " touches of other limbs didn't count" + Passed(hits >= 2 && twice == 0 && never == 0 && past == 0 && more > 0));
        }

        sealed class Touches : MonoBehaviour
        {
            public readonly List<(string Limb, float Kg, float Speed)> All = new List<(string Limb, float Kg, float Speed)>();
            public void OnCollisionEnter(Collision hit) { if (hit.rigidbody != null && hit.collider.gameObject.layer == LimpBody.Layer) All.Add((hit.rigidbody.name.Replace("rig_", ""), hit.rigidbody.mass, hit.relativeVelocity.magnitude)); }
        }

        // ---- The player's own death

        static IEnumerator Death()
        {
            yield return Steps.Seconds(2);
            var body = BeamTest.Body(); var game = UnityEngine.Object.FindObjectOfType<GrabController>(); Func<int> grey = () => game.GetComponentsInChildren<Renderer>().Count(r => r.enabled && !r.forceRenderingOff);
            // Drifting and turning a little, so that it shows whether the body goes on with it.
            var speed = body.transform.forward * 1.5f + body.transform.right * 0.5f; body.velocity = speed; yield return new WaitForFixedUpdate(); yield return null;
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager; var me = manager.CreateEntityQuery(typeof(SingletonLocalPlayer)).GetSingletonEntity();
            if (manager.HasComponent<Invulnerable>(me) || manager.HasComponent<InvulnerableHealth>(me)) sSay("(the game keeps this player from harm, so the test may not be able to let them die)");
            var from = LynxCameraController.MainCameraTransform.position; var deaths = GameSession.NumDeaths;
            var health = manager.GetComponentData<HealthComponent>(me); health.Current = 0; manager.SetComponentData(me, health);
            for (var end = Time.time + 5; !sCoop.Dead.Watching && Time.time < end; ) yield return null;
            var dead = sCoop.Dead.All.FirstOrDefault(); sSay("DEATH: deaths " + deaths + " then " + GameSession.NumDeaths + ", a body " + (dead != null) + ", looking out of it " + sCoop.Dead.Watching + Passed(dead != null && sCoop.Dead.Watching)); if (dead == null) yield break;

            var limp = dead.Pieces[0]; var start = Time.time; float off = 0, turned = 0, apart = 0, jump = 0, before = 0; int seen = 0, behind = 0, pictures = 0; var shots = new Queue<float>(new[] { 0.3f, 1f, 2f }); var camera = LynxCameraController.MainCameraTransform; var last = camera.rotation; var lastAt = camera.position;
            sSay("DEATH, the body begins at " + limp.Limb(Limbs.Chest).velocity.magnitude.ToString("F1") + " m/s of the player's " + speed.magnitude.ToString("F1") + ", its head " + (limp.Eyes - from).magnitude.ToString("F2") + " m from where the eyes were" + Passed((limp.Eyes - from).magnitude < 0.3f && (limp.Limb(Limbs.Chest).velocity - speed).magnitude < 1.5f));
            // The turning is measured in the picture, too, by the game's clock. A WaitForEndOfFrame in these steps goes on in the next Update (Steps.Run): the turn of one frame then stood beside the time of the next, and 24 ms worth of it beside 6 ms.
            // Unity takes two turns less than 0.16 degrees apart for the same, so RotateTowards jumps there at once.
            float outside = 0, lookedAt = 0, lastTime = 0; int lastFrame = -1, worst = -1; var steps = new List<(int Frame, float Ms, float UnityMs, float Turned, float Moved)>();
            // What counts is where the camera is as it draws. Right before that only says what still moves then.
            var camDrawn = Vector3.zero; var headDrawn = Vector3.zero; UnityEngine.Events.UnityAction ready = () => before = Mathf.Max(before, Vector3.Distance(LynxCameraController.MainCameraTransform.position, sCoop.Dead.From(limp)));
            Action<UnityEngine.Rendering.ScriptableRenderContext, Camera> draws = (context, by) =>
            {
                if (by.transform != LynxCameraController.MainCameraTransform) return;
                camDrawn = by.transform.position; headDrawn = sCoop.Dead.From(limp); outside = Mathf.Max(outside, Vector3.Distance(camDrawn, limp.Eyes)); var beside = Vector3.Distance(camDrawn, headDrawn); pictures++; off = Mathf.Max(off, beside); if (beside > 0.01f) behind++;
                if (Time.frameCount == lastFrame) return;
                if (lastFrame >= 0)
                {
                    var step = (Frame: Time.frameCount - lastFrame, Ms: (Time.time - lastTime) * 1000, UnityMs: Time.deltaTime * 1000, Turned: Q4.Apart(BodyMeshes.P(last), BodyMeshes.P(by.transform.rotation)), Moved: Vector3.Distance(lastAt, camDrawn) * 100); steps.Add(step);
                    var over = step.Turned - Dials.Deaths.ViewTurn * step.Ms / 1000; lookedAt = Mathf.Max(lookedAt, step.Turned); jump = Mathf.Max(jump, step.Moved / 100); if (over > turned) { turned = over; worst = steps.Count - 1; }
                }
                last = by.transform.rotation; lastAt = camDrawn; lastTime = Time.time; lastFrame = Time.frameCount;
            };
            Application.onBeforeRender += ready; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += draws;
            try { while (Time.time < start + 5)
            {
                yield return null;
                apart = Mathf.Max(apart, limp.Apart()); seen = Mathf.Max(seen, grey());
                if (shots.Count > 0 && Time.time > start + shots.Peek()) { var at = shots.Dequeue(); ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-limp-death-" + (at * 10).ToString("F0") + ".png")); }
            } } finally { Application.onBeforeRender -= ready; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= draws; }
            sSay("DEATH, the view: at most " + (off * 100).ToString("F1") + " cm from where the head has it in the picture, which leans out of the eyes by up to " + (outside * 100).ToString("F0") + " cm; more than 1 cm in " + behind + " of " + pictures + " pictures (right before: " + (before * 100).ToString("F1") + " cm), turning at most " + lookedAt.ToString("F2") + " degrees in one frame, the one furthest above " + Dials.Deaths.ViewTurn.Whole + " a second: " + turned.ToString("F2") + " more, " + (jump * 100).ToString("F1") + " cm in one frame; shapes of the game's own figure to be seen " + seen + "; joints open by at most " + (apart * 1000).ToString("F0") + " mm" + Passed(off < 0.02f && outside < Dials.Deaths.ViewOut + 0.02f && turned < 0.2f && lookedAt > 0 && seen == 0 && apart < 0.05f));

            if (worst >= 0) sSay("DEATH, the frames around the fastest turn: " + string.Join("; ", steps.Skip(worst - 2).Take(5).Select(f => f.Turned.ToString("F2") + " degrees and " + f.Moved.ToString("F1") + " cm in " + f.Ms.ToString("F1") + " ms, by Unity " + f.UnityMs.ToString("F1") + (f.Frame == 1 ? "" : ", " + f.Frame + " frames"))));
            var drift = InPicture(dead.Pieces); sSay("DEATH, own limbs in the picture: " + (drift.Length == 0 ? "none" : string.Join(", ", drift)) + Passed(drift.Length >= 2));

            // The button on the death screen.
            var screen = Resources.FindObjectsOfTypeAll<GameOverMessageController>().OrderByDescending(s => s.isActiveAndEnabled).FirstOrDefault(s => s.gameObject.scene.IsValid());
            if (screen != null) AccessTools.Method(typeof(GameOverMessageController), "RespawnPlayer").Invoke(screen, null);
            for (var end = Time.time + 30; Time.time < end && !(GameSession.CurrentGameState == GameSession.GameState.Gameplay && manager.GetComponentData<HealthComponent>(me).Current > 0 && !Game.Loading); ) yield return null;
            yield return Steps.Seconds(2);
            camera = LynxCameraController.MainCameraTransform; var near = Vector3.Distance(camera.position, body.position); var own = sCoop.Own.Body;
            sSay("BACK: looking out of the old body " + sCoop.Dead.Watching + ", the view is " + near.ToString("F1") + " m from the player, a new own body " + (own != null && own.Root.activeSelf && own != limp.Figure) + ", the old one still there " + sCoop.Dead.All.Contains(dead) + ", as others see it " + !limp.Figure.Own +
                Passed(!sCoop.Dead.Watching && near < 1.5f && own != null && own.Root.activeSelf && own != limp.Figure && sCoop.Dead.All.Contains(dead) && !limp.Figure.Own));
            sCoop.Dead.Remove(dead);
        }

        // ---- Bodies of the others

        static readonly List<Avatar> sFigures = new List<Avatar>();
        static Vector3 Stage() { var eyes = LynxCameraController.MainCameraTransform; return eyes.position + eyes.forward * 7; }

        static Quaternion Facing(int player) => Quaternion.Euler(player * 20, 180 + player * 30, 0);   // each lies differently

        // One that floats there and dies, as if a message had said so.
        static DeadBody Die(int player, Vector3 at, Vector3 speed, Vector3 spin)
        {
            while (sFigures.Count <= player) sFigures.Add(new Avatar(sFigures.Count));
            var a = sFigures[player]; if (sCoop.Suits.Prefab != null) sCoop.Gear.Update(sCoop.Suits.Prefab); a.Dress(sCoop.Suits, sCoop.Kit, sCoop.Moves); if (a.Body == null) return null;
            var view = Facing(player); a.Root.SetActive(true); a.Root.transform.SetPositionAndRotation(at, view); var push = player % 2 == 0 ? Push.Forward : Push.None;
            for (var f = 0; f < 40; f++) { var time = 100 + f / 60.0; a.Move(new Pose { X = at.x, Y = at.y, Z = at.z, Qx = view.x, Qy = view.y, Qz = view.z, Qw = view.w, Tool = (Tool)(player % 3), Push = push, Time = time }, time, null, 0); }
            a.Act(sCoop.Gear, (Tool)(player % 3), push);
            var figure = a.Release(); a.Hide(); return figure == null ? null : sCoop.Dead.Add(figure, player, speed, spin, false);
        }

        // For the version to test (HandPlay.cs): one that floats in front of the player. Null while the suit's paint isn't there yet: ask again in the next frame.
        internal static DeadBody Float(Coop coop, int nth, float aside = 0)
        {
            sCoop = coop; var eyes = LynxCameraController.MainCameraTransform;
            return eyes == null ? null : Die(nth % 4, eyes.position + eyes.forward * 3 + eyes.up * 0.6f + eyes.right * aside, Vector3.zero, new Vector3(0.05f, 0.2f, 0.05f));
        }

        static IEnumerator Eight()
        {
            int sync = QualitySettings.vSyncCount, limit = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            List<float> none = new List<float>(), moving = new List<float>(), resting = new List<float>(); yield return Steps.Seconds(1);
            for (var end = Time.time + 3; Time.time < end; ) { yield return null; none.Add(Time.unscaledDeltaTime * 1000); }
            var middle = Stage(); var all = new List<DeadBody>(); var making = new List<float>(); var random = new System.Random(3); Func<Vector3> any = () => new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
            for (var i = 0; i < 8; i++) { var began = Time.realtimeSinceStartup; var one = Die(i % 4, middle + new Vector3((i % 4 - 1.5f) * 1.6f, i < 4 ? 1.2f : -1.2f, 0), any() * 1.2f, any() * 3); if (one != null) all.Add(one); making.Add((Time.realtimeSinceStartup - began) * 1000); yield return null; }
            sSay("EIGHT bodies: " + all.Count + " made, the slowest took " + making.Max().ToString("F0") + " ms with its suit" + Passed(all.Count == 8)); if (all.Count == 0) yield break;
            yield return Steps.Seconds(0.5f); yield return Shot("eight-1");

            var apart = 0f; var start = Time.time; var rested = -1f; var energy = new List<string>(); var next = 0f; Func<float> now = () => all.SelectMany(d => d.Pieces).Sum(p => Enumerable.Range(0, Limbs.Count).Sum(i => p.Limb(i).mass * p.Limb(i).velocity.sqrMagnitude / 2));
            while (Time.time < start + 40 && rested < 0)
            {
                yield return null; var gone = Time.time - start; if (gone < 4) moving.Add(Time.unscaledDeltaTime * 1000);
                apart = Mathf.Max(apart, all.SelectMany(d => d.Pieces).Max(p => p.Apart())); if (gone >= next) { energy.Add(now().ToString("F0")); next += 4; }
                if (all.All(d => d.Pieces.All(p => p.Calming.Rests))) rested = gone;
            }
            sSay("EIGHT, coming to rest: all at rest after " + (rested < 0 ? "NEVER" : rested.ToString("F0") + " s") + ", joules every 4 s: " + string.Join(" ", energy) + "; joints open by at most " + (apart * 1000).ToString("F0") + " mm" + Passed(rested > 0 && rested < 30 && apart < 0.05f)); yield return Shot("eight-2");
            for (var end = Time.time + 3; Time.time < end; ) { yield return null; resting.Add(Time.unscaledDeltaTime * 1000); }
            QualitySettings.vSyncCount = sync; Application.targetFrameRate = limit; float a = Middle(none), b = Middle(moving), c = Middle(resting);
            sSay("EIGHT cost: nobody " + a.ToString("F2") + " ms a frame, moving " + (b - a).ToString("F2") + " more, at rest " + (c - a).ToString("F2") + " more" + ". RESULT only written down" + BodyTest.Hoped(b - a <= 3 && c - a <= 1.5f, "3 ms moving, or 1.5 ms at rest"));
            // Nothing of the game's, and nothing that the game takes for a part of the ship.
            var odd = all.SelectMany(d => d.Pieces).SelectMany(p => p.Figure.Root.GetComponentsInChildren<MonoBehaviour>(true)).Select(m => m.GetType().Name).Distinct().ToArray(); sSay("Scripts on the bodies: " + (odd.Length == 0 ? "none" : string.Join(", ", odd)) + Passed(odd.Length == 0));
        }

        static IEnumerator Blown()
        {
            var pieces = sCoop.Dead.All.SelectMany(d => d.Pieces).ToArray(); if (pieces.Length == 0) { sSay("BLAST: no bodies. RESULT FAIL"); yield break; }
            var at = pieces[0].Middle() + Vector3.down * 0.8f; sCoop.Dead.Blast(at, 10, 8); float fastest = 0, apart = 0;
            for (var end = Time.time + 3; Time.time < end; ) { yield return null; foreach (var p in pieces) { apart = Mathf.Max(apart, p.Apart()); for (var i = 0; i < Limbs.Count; i++) fastest = Mathf.Max(fastest, p.Limb(i).velocity.magnitude); } }
            var awake = pieces.Count(p => !p.Calming.Rests); sSay("BLAST of 10 m/s: the fastest limb " + fastest.ToString("F1") + " m/s, " + awake + " of " + pieces.Length + " bodies woke, joints open by at most " + (apart * 1000).ToString("F0") + " mm" + Passed(fastest > 3 && fastest < 30 && awake > 0 && apart < 0.08f)); yield return Shot("blast");
        }

        // The game's own grapple, with the player at its controls as far as a test can.
        static IEnumerator Pulled()
        {
            while (sCoop.Dead.All.Count > 0) sCoop.Dead.Remove(sCoop.Dead.All[0]);
            BeamTest.Ready(); var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>(); AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(hands, new object[] { EquipmentController.Equipment.GrappleHook }); yield return Steps.Seconds(1);
            var hook = UnityEngine.Object.FindObjectOfType<GrapplingHook>(); var me = BeamTest.Body(); var dead = Die(0, Stage(), Vector3.zero, Vector3.zero); if (hook == null || dead == null) { sSay("GRAPPLE: no tool or no body. RESULT FAIL"); yield break; }
            var limp = dead.Pieces[0]; var from = me.position; for (var end = Time.time + 0.7f; Time.time < end; ) { BeamTest.Aim(me, from, limp.Middle()); yield return null; }
            BeamTest.Press(10); yield return Steps.Seconds(1); var has = hook.GrappledRigidbody; var ours = Of(limp, has); var held = limp.Held;
            // The player turns to the side: what hangs on the rope comes along.
            var far = Vector3.Distance(limp.Middle(), from); var began = limp.Middle(); var side = me.transform.right; float apart = 0; for (float gone = 0; gone < 3; gone += Time.deltaTime) { BeamTest.Aim(me, from, from + (began - from).normalized * far + side * Mathf.Min(4, gone * 2)); apart = Mathf.Max(apart, limp.Apart()); yield return null; }
            var moved = Vector3.Dot(limp.Middle() - began, side); yield return Shot("grapple"); BeamTest.LetGo(); yield return Steps.Seconds(0.5f);
            sSay("GRAPPLE: hooked on " + (has == null ? "nothing" : has.name) + ", counts as held " + held + ", came along " + moved.ToString("F1") + " m to the side while the player turned by 4 m, " + Vector3.Distance(limp.Middle(), from).ToString("F1") + " m away of " + far.ToString("F1") + ", joints open by at most " + (apart * 1000).ToString("F0") + " mm" + Passed(ours && held && moved > 0.5f && apart < 0.08f));
            // Another body, straight ahead, and gone while it hangs there with the button still down. Then the line has to be gone too, and the grapple takes hold of the next one.
            sCoop.Dead.Remove(dead); dead = Die(0, Stage(), Vector3.zero, Vector3.zero); yield return Hooks(hook, me, from, dead.Pieces[0]);
            var rope = new Private<GrapplingHook, LaserRope>("m_GrapplingRope").Of(hook); var line = rope.IsInitialized;
            yield return Burnt("GRAPPLE", dead, () => hook.GrappledRigidbody); var stays = rope.IsInitialized; BeamTest.LetGo(); yield return Steps.Seconds(0.5f); sCoop.Dead.Remove(dead);
            dead = Die(0, Stage(), Vector3.zero, Vector3.zero); yield return Hooks(hook, me, from, dead.Pieces[0]); var next = hook.GrappledRigidbody; var takes = Of(dead.Pieces[0], next);
            sSay("GRAPPLE, after the furnace: a line before " + line + ", still there " + stays + ", takes hold of the next body " + takes + " (" + (next == null ? "nothing" : next.name) + ")" + Passed(line && !stays && takes)); BeamTest.LetGo(); yield return Steps.Seconds(0.5f); sCoop.Dead.Remove(dead);
        }

        static bool Of(LimpBody limp, Rigidbody has) => has != null && Enumerable.Range(0, Limbs.Count).Any(i => limp.Limb(i) == has);

        // First the aim, and then the press: the grapple goes for what the game's look has found before. Pressed right after a turn, it took hold of something else in run 132.
        static IEnumerator Hooks(GrapplingHook hook, Rigidbody me, Vector3 from, LimpBody limp)
        {
            for (var end = Time.time + 0.7f; Time.time < end; ) { BeamTest.Aim(me, from, limp.Middle()); yield return null; }
            BeamTest.Press(10); for (var end = Time.time + 1.5f; Time.time < end && !Of(limp, hook.GrappledRigidbody); ) { BeamTest.Aim(me, from, limp.Middle()); yield return null; }
        }

        // The furnace takes what this player is holding, as it may at any moment. Nothing is held then, and the game goes on without an error.
        static IEnumerator Burnt(string with, DeadBody dead, Func<Rigidbody> has)
        {
            var errors = 0; var first = ""; Application.LogCallback heard = (text, where, kind) => { if (kind != LogType.Exception) return; errors++; if (first == "") first = text; }; Application.logMessageReceived += heard;
            try
            {
                Func<string> what = () => has() == null ? "nothing" : has().name; var held = Of(dead.Pieces[0], has()); var before = what();
                sCoop.Dead.Ask(dead, Machines.Gone(dead.Pieces[0], CutKind.Furnace)); yield return Steps.Seconds(2); bool left = dead.Pieces.Count > 0, still = has() != null;
                sSay(with + ", and the furnace takes it: held before " + before + (held ? "" : ", which isn't the body") + ", something left of it " + left + ", held afterwards " + what() + "; errors in the log " + errors + (first == "" ? "" : ", the first: " + first) + Passed(held && !left && !still && errors == 0));
            }
            finally { Application.logMessageReceived -= heard; }
        }

        // The game's own hand. It lets go of what is no ship part, so there is a patch for it (Bodies.AfterLetsGo).
        static IEnumerator ByHand()
        {
            const int LeftHand = 20; const float Reach = 1.2f;
            var hands = UnityEngine.Object.FindObjectOfType<GrabController>(); var me = BeamTest.Body(); var from = me.position; var dead = Die(1, Stage(), Vector3.zero, Vector3.zero); if (hands == null || dead == null) { sSay("HAND: no hands or no body. RESULT FAIL"); yield break; }
            var limp = dead.Pieces[0]; Func<Rigidbody> has = () => hands.LeftHand == null ? null : hands.LeftHand.GrabbedRigidbody; Func<bool> ours = () => has() != null && Enumerable.Range(0, Limbs.Count).Any(i => limp.Limb(i) == has());
            var errors = 0; var first = ""; Application.LogCallback heard = (text, where, kind) => { if (kind != LogType.Exception) return; errors++; if (first == "") first = text; }; Application.logMessageReceived += heard;
            try
            {
                Func<Vector3> chest = () => limp.Limb(Limbs.Chest).worldCenterOfMass; var way = (chest() - from).normalized; for (var end = Time.time + 0.7f; Time.time < end; ) { BeamTest.Aim(me, chest() - way * Reach, chest()); yield return null; }
                BeamTest.Press(LeftHand); var start = Time.time; while (!ours() && Time.time < start + 3) { BeamTest.Aim(me, chest() - way * Reach, chest()); yield return null; }
                var got = ours(); var name = has() == null ? "nothing" : has().name; yield return Shot("hand");
                // The player drifts back, and what they hold comes along.
                var began = limp.Middle(); start = Time.time; var kept = 0f; var apart = 0f; while (Time.time < start + 2) { me.velocity = -way * 0.5f; if (ours()) kept = Time.time - start; apart = Mathf.Max(apart, limp.Apart()); yield return null; }
                var moved = Vector3.Dot(limp.Middle() - began, -way); var held = limp.Held; BeamTest.LetGo(); hands.ReleaseHands(true); yield return Steps.Seconds(0.5f);
                sSay("HAND: took hold of " + name + ", had it for " + kept.ToString("F1") + " s of 2, counts as held " + held + ", came along " + moved.ToString("F1") + " m, joints open by at most " + (apart * 1000).ToString("F0") + " mm; let go afterwards " + !ours() + "; errors in the log " + errors + (first == "" ? "" : ", the first: " + first) +
                    Passed(got && kept > 1 && held && moved > 0.3f && apart < 0.08f && !ours() && errors == 0));
            }
            finally { Application.logMessageReceived -= heard; }
            BeamTest.Press(LeftHand); for (var end = Time.time + 3; Time.time < end && !ours(); ) { var chest = limp.Limb(Limbs.Chest).worldCenterOfMass; BeamTest.Aim(me, chest - (chest - me.position).normalized * Reach, chest); yield return null; }
            yield return Burnt("HAND", dead, has); BeamTest.LetGo(); hands.ReleaseHands(true); me.velocity = Vector3.zero; sCoop.Dead.Remove(dead);
        }

        // Cut in two, and the furnace has one half before this PC has made the cut: the other half stays.
        static IEnumerator Halved()
        {
            var dead = Die(2, Stage(), Vector3.zero, Vector3.zero); if (dead == null) { sSay("HALVED: no body. RESULT FAIL"); yield break; }
            var whole = dead.Pieces[0]; var mass = whole.Mass; var pose = whole.Pose(out var place, out var facing); var waist = whole.Figure.Bone(Bones.Spine1); var way = BodyMeshes.P(Quaternion.Inverse(facing) * waist.up).Unit; var took = Machines.Took;
            var into = Machines.Gone(whole, CutKind.Furnace);
            sCoop.Dead.Ask(dead, new BodyCut { Is = CutKind.InTwo, Bone = Bones.Spine2, Way = way, Away = P3.Dot(way, BodyMeshes.P(Quaternion.Inverse(facing) * (waist.position - place))) + 0.03f, Pose = pose });
            sCoop.Dead.Ask(dead, into);
            for (var end = Time.time + 6; Time.time < end && Machines.Took == took; ) yield return null; yield return Steps.Seconds(0.5f);
            var left = dead.Pieces.Count; var share = left == 0 ? 0 : dead.Pieces.Sum(p => p.Mass) / mass;
            sSay("HALVED, and the furnace takes one half in the same moment: " + left + " pieces left with " + (share * 100).ToString("F0") + "% of the body, taken " + (Machines.Took - took) + Passed(left == 1 && Machines.Took == took + 1 && share > 0.2f && share < 0.8f));
            sCoop.Dead.Remove(dead);
        }

        static IEnumerator Ninth()
        {
            var eyes = LynxCameraController.MainCameraTransform; var all = new List<DeadBody>(); for (var i = 0; i < 9; i++) { var one = Die(i % 4, eyes.position - eyes.forward * (5 + i * 2), Vector3.zero, Vector3.zero); if (one != null) all.Add(one); yield return null; }
            for (var end = Time.time + 6; Time.time < end && sCoop.Dead.All.Count > 8; ) yield return null;
            sSay("NINTH body: " + sCoop.Dead.All.Count + " are left, the oldest is " + (all.Count > 0 && sCoop.Dead.All.Contains(all[0]) ? "STILL THERE" : "gone") + Passed(all.Count == 9 && sCoop.Dead.All.Count == 8 && !sCoop.Dead.All.Contains(all[0])));
            while (sCoop.Dead.All.Count > 0) sCoop.Dead.Remove(sCoop.Dead.All[0]);
            foreach (var a in sFigures) UnityEngine.Object.Destroy(a.Root); sFigures.Clear();
        }
    }
}
