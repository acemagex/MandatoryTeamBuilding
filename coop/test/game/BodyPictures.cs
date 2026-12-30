// Test only (part of role=suffering): pictures by which the owner decides what a death does to a body. All in the light, and each body beside what it is to be compared with: a charred one beside one that isn't, a frosted one beside a part
// of the ship that the game itself has frozen, and the ways to be crushed side by side. In the pictures of 27 December 2026 the charred body hung in the shade, so nobody could tell burnt from dark.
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
    public static class BodyPictures
    {
        const float Back = 3, Gap = 1.15f, Up = 0.75f;   // metres: from the eyes to the bodies, from one body to the next, and from the middle of a body up to its eyes
        internal const int Sees = ~(1 << 2 | 1 << 28);                 // not the game's invisible walls: they stop the player and no light
        static readonly int Ice = Shader.PropertyToID("_FreezingIntensity");   // how far a part is frozen, in the game's own shader
        static readonly Vector3[] sWays = (from x in new[] { 0, -1, 1 } from y in new[] { 0, -1, 1 } from z in new[] { 0, -1, 1 } where x != 0 || y != 0 || z != 0 select new Vector3(x, y, z).normalized).ToArray();

        static Coop sCoop; static string sFolder; static Action<string> sSay; static Rigidbody sMe; static Vector3 sEyes, sPlace, sSide; static Quaternion sFacing; static DeadBody[] sLaid; static GameObject sCopy; static Color[] sSeen;
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static EntityManager Manager => World.DefaultGameObjectInjectionWorld.EntityManager;
        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static IEnumerator Shot(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-suffering-" + name + ".png")); yield return Hold(0.1f); }

        public static IEnumerator Run(Coop coop, string folder, List<Avatar> figures, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = BeamTest.Body(); sCopy = null; var from = sMe.position; var turned = sMe.rotation;
            var lamp = Lamp(); yield return Part(); var lit = InTheSun(); sSay("PICTURES: the bodies hang in the sun " + lit + ", and the lamp at the helmet is on " + lamp + Passed(lit || lamp));
            yield return Charred(figures); yield return Frosted(figures); yield return Broken(figures); yield return Crushed(figures); yield return Reactor(figures[2]); yield return Embers(figures[2]);
            if (sCopy != null) UnityEngine.Object.Destroy(sCopy);
            sMe.velocity = sMe.angularVelocity = Vector3.zero; sMe.position = from; sMe.rotation = turned; sMe.transform.SetPositionAndRotation(from, turned); yield return null;
        }

        // ---- Light

        // The player's own lamp. It stays on: what comes after this has pictures too.
        static bool Lamp()
        {
            var switches = Resources.FindObjectsOfTypeAll<HelmetSpotlightToggleSender>().FirstOrDefault(s => s.gameObject.scene.IsValid()); if (switches == null) return false;
            var lamp = new Private<HelmetSpotlightToggleSender, Light>("m_Light").Of(switches); if (lamp == null) return false;
            lamp.gameObject.SetActive(true); lamp.enabled = true; return lamp.isActiveAndEnabled;
        }

        // The nearest place with room around it on which the sun shines, seen from the side that is lit. Without one: right here.
        static bool InTheSun()
        {
            var sun = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional && l.isActiveAndEnabled).OrderByDescending(l => l.intensity).FirstOrDefault(); var shines = sun == null ? Vector3.down : sun.transform.forward;
            var way = Vector3.ProjectOnPlane(shines, Vector3.up); if (way.magnitude < 0.2f) way = Vector3.ProjectOnPlane(Eyes.forward, Vector3.up); way = way.magnitude < 0.01f ? Vector3.forward : way.normalized;
            sSide = Vector3.Cross(Vector3.up, way); var start = Eyes.position; Vector3? found = null;
            for (var far = 4f; sun != null && far <= 40 && found == null; far += 4)
                foreach (var to in sWays)
                {
                    var at = start + to * far; if (Physics.CheckSphere(at, Back + 0.5f, Sees, QueryTriggerInteraction.Ignore)) continue;
                    if (new[] { at, at + sSide * Gap * 1.5f, at - sSide * Gap * 1.5f, at + Vector3.up, at - Vector3.up }.Any(p => Physics.Raycast(p, -shines, 300, Sees, QueryTriggerInteraction.Ignore))) continue;
                    found = at; break;
                }
            sPlace = found ?? start + way * Back; sEyes = sPlace - way * Back; sFacing = Quaternion.LookRotation(-way, Vector3.up);
            var turn = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Inverse(Eyes.rotation) * sMe.rotation; sMe.rotation = turn; sMe.transform.rotation = turn;   // upright, as Aim only turns as far as it has to
            return found != null;
        }

        static IEnumerator Hold(float seconds) { for (var end = Time.time + seconds; Time.time < end; ) { BeamTest.Aim(sMe, sEyes, sPlace); yield return null; } }

        // ---- The bodies

        // Whose bodies, and how far to the side each. Alone in a ship number 0 is this player's own, so nothing that has to stay on somebody may be on that one.
        static IEnumerator Lay(List<Avatar> figures, Quaternion view, Vector3 spin, params (int Who, float Aside)[] all) => Lay(figures, _ => view, spin, all);
        static IEnumerator Lay(List<Avatar> figures, Func<Vector3, Quaternion> view, Vector3 spin, params (int Who, float Aside)[] all)
        {
            yield return BodyTest.Dressed(sCoop, figures, sSay); var these = all.Select(a => figures[a.Who]).ToList();
            for (var i = 0; i < these.Count; i++) { var at = sPlace + sSide * all[i].Aside + Vector3.up * Up; these[i].Root.SetActive(true); these[i].Root.transform.SetPositionAndRotation(at, view(at)); }
            yield return SufferingTest.Stand(these, 0.3f, new PlayerState[these.Count]);
            sLaid = these.Select(a => { var body = a.Release(); Suffering.Hide(a.Player); a.Hide(); return body == null ? null : sCoop.Dead.Add(body, a.Player, Vector3.zero, spin, false); }).ToArray();
        }
        static bool Lies(string what) { if (sLaid.All(d => d != null)) return true; sSay("PICTURES, " + what + ": no body. RESULT FAIL"); Away(); return false; }
        static void Away() { foreach (var dead in sLaid) if (dead != null) sCoop.Dead.Remove(dead); }
        static Vector3 Chest(DeadBody dead) => dead.Pieces[0].Limb(Limbs.Chest).worldCenterOfMass;
        static Vector3 Sleeve(DeadBody dead) => dead.Pieces[0].Limb(Limbs.LeftForearm).worldCenterOfMass;

        static IEnumerator Charred(List<Avatar> figures)
        {
            yield return Lay(figures, sFacing, Vector3.zero, (1, Gap / 2 - 0.3f), (2, -Gap / 2 - 0.3f)); if (!Lies("charred")) yield break;
            sLaid[0].Charred = true; sCoop.Dead.Become(sLaid[0], sLaid[0].Pieces[0], new Fate(Coat.Charred)); yield return Hold(3); yield return Shot("lit-heat"); yield return Seen(Sleeve(sLaid[0]), Sleeve(sLaid[1]));   // the plate on the chest is dark on both
            sSay("PICTURES, charred beside unhurt: at the sleeve the charred one is " + Told(sSeen[0]) + " and the other one " + Told(sSeen[1]) + Passed(sLaid[0].Pieces[0].Fate.Coat == Coat.Charred && sSeen.All(c => c.a > 0) && sSeen[1].maxColorComponent > 0.2f && sSeen[0].maxColorComponent < sSeen[1].maxColorComponent * 0.6f));
            Away(); yield return null; yield return null;
        }

        // Frozen as in the game: frost, and every joint locked. It turns slowly, and there are two pictures of it: frost has to stay where it is on the body, and nothing on it may have moved in the second one.
        static IEnumerator Frosted(List<Avatar> figures)
        {
            yield return Lay(figures, sFacing, Vector3.up * 0.4f, (1, Gap / 2)); if (!Lies("frosted")) yield break; var beside = sPlace - sSide * (Gap / 2 + 0.2f); if (sCopy != null) Put(sCopy, beside);
            sCoop.Dead.Become(sLaid[0], sLaid[0].Pieces[0], new Fate(Coat.Frosted, true)); yield return Hold(1); var froze = sLaid[0].Pieces[0].Pose(out _, out _); yield return Shot("lit-cold"); yield return Seen(Chest(sLaid[0]), beside);
            var block = new MaterialPropertyBlock(); var suit = sLaid[0].Pieces[0].Figure.Root.GetComponentsInChildren<Renderer>().Where(r => r.sharedMaterial != null).Select(r => { r.GetPropertyBlock(block); return r.sharedMaterial.name + " (" + r.sharedMaterial.shader.name + ") " + block.GetFloat(Ice).ToString("F1"); }).Distinct();
            sSay("PICTURES, frosted: at the chest it is " + Told(sSeen[0]) + ", and the frozen part beside it " + (sCopy == null ? "isn't there" : Told(sSeen[1])) + "; the game's own ice on it: " + string.Join(", ", suit) + Passed(sCopy != null && sLaid[0].Pieces[0].Fate.Coat == Coat.Frosted && sSeen.All(c => c.a > 0)));
            yield return Hold(2); yield return Shot("lit-cold-turned"); var bent = sLaid[0].Pieces[0].Pose(out _, out _).Far(froze); sSay("PICTURES, frosted: 2 s later its joints have moved by at most " + bent.ToString("F1") + " degrees" + Passed(sLaid[0].Pieces[0].Fate.Stiff && bent < 1)); Away(); if (sCopy != null) sCopy.SetActive(false); yield return null; yield return null;
        }

        // From the side, beside one who went limp: what three blows make of a body. A wall at the left knee from the front, something heavy at the left shoulder from the left, and at the head from behind.
        static IEnumerator Broken(List<Avatar> figures)
        {
            var stands = new Joints(sCoop.Kit.Body); stands.Set(sCoop.Kit.Body.Standing);
            foreach (var (name, bone, way, speed, view) in new[] { ("knee", Bones.LeftKnee, P3.Ahead * -1, 15f, 90f), ("shoulder", Bones.LeftShoulder, P3.Right, 15f, 180f), ("head", Bones.Head, P3.Ahead, 22f, 90f) })
            {
                yield return Lay(figures, at => Beside(at, view), Vector3.zero, (1, Gap / 2 - 0.3f), (2, -Gap / 2 - 0.3f)); if (!Lies("broken")) yield break;
                var piece = sLaid[0].Pieces[0]; sCoop.Dead.Become(sLaid[0], piece, Fates.Of(HurtCause.Impact, Element.None, speed, stands.At(bone), way, stands)); yield return Hold(0.3f); var soon = WoundTest.Missed(piece, sCoop.Kit.Body); var first = WoundTest.Bent(piece, sCoop.Kit.Body);
                yield return Hold(1.2f); yield return Shot("lit-broken-" + name); var off = WoundTest.Missed(piece, sCoop.Kit.Body);
                sSay("PICTURES, broken by a blow at the " + name + ": " + piece.Fate + ", each joint within " + soon.ToString("F0") + " degrees of where it bends it after 0.3 s, and within " + off.ToString("F0") + " after 1.5 s: " + first + "; then " + WoundTest.Bent(piece, sCoop.Kit.Body) + Passed(piece.Fate.Broken != 0 && soon < WoundTest.Near && off < WoundTest.Near)); Away(); yield return null; yield return null;
            }
        }

        // The same from so near that the body fills the picture: from the side that it turns to these eyes.
        static IEnumerator Near(string name, DeadBody dead)
        {
            Vector3 eyes = sEyes, place = sPlace; sPlace = dead.Pieces[0].Middle() + Vector3.up * 0.15f; sEyes = sPlace + (eyes - sPlace).normalized * 1.6f; yield return Hold(0.4f); yield return Shot(name); sEyes = eyes; sPlace = place; yield return Hold(0.2f);
        }

        // What two things leave of a suit, from the front and from behind: with the least that kills, in the middle, and at the hardest. Three alike beside each other, seen from the front, the side and the back, and then each from close by. The middle ones with the gore off: their suits are as broken.
        static IEnumerator Crushed(List<Avatar> figures)
        {
            var stands = new Joints(sCoop.Kit.Body); stands.Set(sCoop.Kit.Body.Standing); var level = Ends.Level; var chest = stands.At(Bones.Spine3); float plate = 0, pack = 0; var views = new[] { ("front", 15f), ("side", 90f), ("back", 165f) };
            try
            {
                foreach (var (name, might, gore) in new[] { ("light", (byte)0, Gore.Full), ("middle", (byte)128, Gore.Off), ("hard", (byte)255, Gore.Full) })
                {
                    var next = 0; Ends.Level = gore; yield return Lay(figures, at => Beside(at, views[next++].Item2), Vector3.zero, (1, Gap), (2, 0), (3, -Gap)); if (!Lies("crushed")) yield break; var all = sLaid.Select(d => d.Pieces[0]).ToArray();
                    var fate = Fates.Crushed(Fate.Whole, sCoop.Kit.Look.Shape, stands, chest + P3.Ahead * 0.5f, chest - P3.Ahead * 0.6f, P3.Ahead * -1, 5, might); var from = Time.time; foreach (var dead in sLaid) sCoop.Dead.Become(dead, dead.Pieces[0], fate);
                    while (!all.All(Torn) && Time.time < from + 6) yield return Hold(0.02f); var took = Time.time - from; yield return Hold(1); yield return Shot("lit-crushed-" + name); for (var i = 0; i < views.Length; i++) yield return Near("lit-crushed-" + name + "-" + views[i].Item1, sLaid[i]);
                    float front = In(all[0], SuitPart.Plate, 1), back = In(all[0], SuitPart.Pack, -1), dark = Dark(all[0]);
                    sSay("PICTURES, " + name + ", with the gore " + gore + ": " + fate + ". After " + took.ToString("F2") + " s all three suits are broken, the chest plate has gone in by " + (front * 100).ToString("F1") + " cm and the pack by " + (back * 100).ToString("F1") + ", further than before, and " + dark.ToString("F1") + " cm2 of the dark inside lie before its plates" + Passed(dark < Darkness.Most && fate.Crushed != null && fate.Might == might && all.All(Torn) && front > plate + 0.005f && back > pack + 0.005f)); plate = front; pack = back; Away(); yield return null; yield return null;
                }
            }
            finally { Ends.Level = level; }
        }
        // How much less far this stands out on the trunk than on a whole suit, ahead or behind.
        static float In(LimpBody piece, SuitPart kind, int side)
        {
            float Out(BodyShape suit) => suit.Parts.Where(p => p.Kind == kind).SelectMany(p => suit.Tri.Skip(p.First).Take(p.Count)).Where(i => Bones.Limb(suit.Skin.Bone[i * 4]) == 0).Select(i => suit.At[i].Z * side).DefaultIfEmpty(0).Max(); return Out(sCoop.Kit.Look.Shape) - Out(piece.Figure.Look.Shape);
        }
        // How much of the dark behind its cracks lies before its plates, in square centimetres (Darkness.cs): none, or it has black patches.
        internal static float Dark(LimpBody piece) => piece.Fate.Crushed == null ? 0 : Darkness.Before(sCoop.Kit.Body, piece.Figure.Look.Shape, piece.Fate.Crushed);
        internal static bool Torn(LimpBody piece) => piece.Figure.Look.Shape.Parts.Any(p => p.Kind == SuitPart.Broken && p.Count > 0);

        // Turned by so many degrees from the eye, whatever perspective does: 90 is from the side.
        static Quaternion Beside(Vector3 at, float degrees) => Quaternion.LookRotation(Quaternion.AngleAxis(degrees, Vector3.up) * Vector3.ProjectOnPlane(sEyes - at, Vector3.up), Vector3.up);

        // ---- Beside a reactor

        // Another player dies beside a reactor: the body is gone from one picture to the next, and soot and a few burning bits fly on as it flew. Whoever dies of it themselves can't show it, as the blast throws all of that past them.
        // Filmed twice: with the game's own blast, as players see it, and without, as that covers nearly all of it. On 28 December there was only the second, in the dark dock, and it looked as if somebody were switched off.
        static IEnumerator Reactor(Avatar figure)
        {
            var way = (sPlace - sEyes).normalized; var eyes = sEyes; var far = new[] { 7f, 6, 5, 4 }.FirstOrDefault(m => !Physics.CheckSphere(sPlace - way * m, 0.6f, Sees, QueryTriggerInteraction.Ignore) && !Physics.Linecast(sPlace, sPlace - way * m, Sees, QueryTriggerInteraction.Ignore)); if (far > 0) sEyes = sPlace - way * far;
            var fly = (sSide * 0.8f + way * 0.6f).normalized; var blast = OfReactor(); if (blast == null) sSay("SUFFERING: this ship has no reactor whose blast could be shown. RESULT FAIL");
            else { blast.At = Vectors.V(sPlace - way * 400); sCoop.Share.Show(blast); yield return Hold(2); }   // far behind this player: the first one is loaded only now, and would come too late for the film
            foreach (var name in blast == null ? new[] { "reactor-bare" } : new[] { "reactor", "reactor-bare" })
            {
                for (var end = Time.realtimeSinceStartup + 10; figure.Body == null && Time.realtimeSinceStartup < end; ) { figure.Dress(sCoop.Suits, sCoop.Kit, sCoop.Moves); yield return null; }
                if (figure.Body == null) { sSay("SUFFERING: nobody to stand beside a reactor. RESULT FAIL"); break; }
                var loud = name == "reactor"; var many = (loud ? 6 : 4) * SufferingTest.Rate;   // the white light lasts for 2.7 s, and what is left is seen after it
                var at = sPlace + Vector3.up * Up; figure.Root.SetActive(true); figure.Root.transform.SetPositionAndRotation(at, sFacing); yield return Hold(0.5f); yield return SufferingTest.Stand(new List<Avatar> { figure }, 0.5f, new PlayerState());
                SufferingTest.sFilmed = 0; sCoop.StartCoroutine(SufferingTest.Pictures(name, sPlace, many, null, 1280, 960)); yield return Filmed(8);
                var number = figure.Player; var body = figure.Release(); if (body == null) { sSay("SUFFERING: nobody could die beside a reactor. RESULT FAIL"); break; }
                var shown = Effects(); if (loud) { blast.At = Vectors.V(sPlace - fly * 3); sCoop.Share.Show(blast); }
                Suffering.Hide(number); figure.Hide(); var before = SufferingTest.sFilmed; var dead = sCoop.Dead.Add(body, number, fly * Dials.Deaths.ReactorPush, Vector3.zero, false);
                AccessTools.Method(typeof(Bodies), "Vanishes").Invoke(sCoop.Dead, new object[] { dead, dead.Pieces[0] });   // as for every death with this fate (Bodies.Ended)
                yield return Filmed(before + 5); shown = Effects() - shown;
                var burns = OurBlood.Now.Bits.Where(b => b.There && Blood.Glow(b) > 0).Select(b => LynxCameraController.MainCamera.WorldToViewportPoint(Vectors.V(b.At))).ToArray(); var seen = burns.Count(p => p.z > 0 && p.x > 0 && p.x < 1 && p.y > 0 && p.y < 1);
                var soot = OurBlood.Now.Clouds.Any(c => c.There && c.Is == Mist.Soot); yield return Filmed(many);
                sSay("SUFFERING, another player beside a reactor, " + name + ": a film of " + SufferingTest.sFilmed + " pictures, " + SufferingTest.Rate + " a second, from " + (sPlace - sEyes).magnitude.ToString("F0") + " m away. The body is gone after number " + before + ", with " + dead.Pieces.Count + " pieces left; five pictures later " + seen + " of " + burns.Length +
                    " burning bits are in view, soot " + soot + ", effects of the game's more than before " + shown + Passed(SufferingTest.sFilmed == many && dead.Pieces.Count == 0 && seen >= 3 && soot && (!loud || shown > 0)));
                sCoop.Dead.Remove(dead); yield return Hold(loud ? 3 : 0.1f);
            }
            sEyes = eyes;
        }
        // The burning bits from close by, slowly, with three strengths of their glow: 40 is by the numbers a little brighter than the end of a saw's cut, and nobody had ever seen it.
        static IEnumerator Embers(Avatar figure)
        {
            for (var end = Time.realtimeSinceStartup + 10; figure.Body == null && Time.realtimeSinceStartup < end; ) { figure.Dress(sCoop.Suits, sCoop.Kit, sCoop.Moves); yield return null; }
            figure.Root.SetActive(true); figure.Root.transform.SetPositionAndRotation(sPlace + Vector3.up * Up, sFacing); yield return Hold(0.3f); yield return SufferingTest.Stand(new List<Avatar> { figure }, 0.3f, new PlayerState());
            var number = figure.Player; var body = figure.Release(); if (body == null) { sSay("SUFFERING: nobody for the burning bits. RESULT FAIL"); yield break; }
            Suffering.Hide(number); figure.Hide(); var dead = sCoop.Dead.Add(body, number, Vector3.zero, Vector3.zero, false); AccessTools.Method(typeof(Bodies), "Vanishes").Invoke(sCoop.Dead, new object[] { dead, dead.Pieces[0] });
            foreach (var light in new[] { OurBlood.Glows, 15, 5 }) { OurBlood.Embers(light); yield return Hold(0.15f); yield return Shot("embers-" + light.ToString("F0")); }
            OurBlood.Embers(OurBlood.Glows);
            // "soot True" was a PASS on 28 December, and nothing of it could be seen. So: how much of the picture it changes, as with the smoke.
            SufferingTest.sShare = -1; sCoop.StartCoroutine(SufferingTest.Compare(SufferingTest.Ours<ParticleSystem>("mist").Select(p => (Renderer)p.GetComponent<ParticleSystemRenderer>()).ToArray()));
            for (var end = Time.realtimeSinceStartup + 10; SufferingTest.sShare < 0 && Time.realtimeSinceStartup < end; ) { BeamTest.Aim(sMe, sEyes, sPlace); yield return null; }
            sSay("PICTURES, the soot: it changes " + SufferingTest.sShare.ToString("F1") + "% of the picture, while " + SufferingTest.sMoves.ToString("F1") + "% changes by itself" + Passed(SufferingTest.sShare > 2 && SufferingTest.sShare > SufferingTest.sMoves * 2));
            sCoop.Dead.Remove(dead); yield return null;
        }
        static IEnumerator Filmed(int many) { for (var until = Time.realtimeSinceStartup + 30; SufferingTest.sFilmed < many && Time.realtimeSinceStartup < until; ) { BeamTest.Aim(sMe, sEyes, sPlace); yield return null; } }
        static int Effects() => UnityEngine.Object.FindObjectsOfType<Carbon.Core.Unity.FXElement>().Count(e => e.isActiveAndEnabled);

        // What the blast of this ship's reactor looks like, as the game would show it (ExplosionSystem). It pushes and hurts nobody.
        static Blast OfReactor()
        {
            if (sCoop.Share == null) return null; var query = Manager.CreateEntityQuery(ComponentType.ReadOnly<ReactorComponent>(), ComponentType.ReadOnly<ExplosiveComponent>()); var all = query.ToComponentDataArray<ExplosiveComponent>(Unity.Collections.Allocator.TempJob);
            try
            {
                if (all.Length == 0) return null; var one = all[0]; var name = one.FXPrefabGuid; var size = Mathf.Clamp(one.ElementalBounds * 2, 0, 9) / 9 * one.MaxFXScale;
                return new Blast { Visit = sCoop.Share.Log.Visit, Effect = new[] { name.x, name.y, name.z, name.w }, Size = new Vec(size, size, size) };
            }
            finally { all.Dispose(); query.Dispose(); }
        }

        // ---- What the game itself makes of the cold

        static MeshRenderer Drawn(StructurePart part)
        {
            var renderer = part.GetComponent<MeshRenderer>(); if (renderer == null || !renderer.enabled || renderer.GetComponent<MeshFilter>() == null || renderer.GetComponent<MeshFilter>().sharedMesh == null) return null;
            return renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials.All(m => m != null && m.HasProperty(Ice) && !m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) ? renderer : null;
        }
        static float Most(Vector3 of) => Mathf.Max(of.x, of.y, of.z);
        static float Least(Vector3 of) => Mathf.Min(of.x, of.y, of.z);

        // A part of the ship about as large as a body is frozen by the game's own call, and looked at. What hangs beside the frosted body later is a copy of how it looks, with the very numbers that the game has put on it: the part itself is
        // built into the ship, where the light is another one. The part thaws again.
        static IEnumerator Part()
        {
            StructurePart part = null; Vector3 at = Vector3.zero; var saw = Resources.FindObjectsOfTypeAll<CuttingController>().FirstOrDefault(c => c.gameObject.scene.IsValid()); if (saw == null) { sSay("PICTURES: nothing says what a look at a part can meet. RESULT FAIL"); yield break; }
            foreach (var one in Cutting.All().Select(p => p.Value).Where(p => EntityBlueprintComponent.IsValid(p.EntityBlueprintComponent) && Manager.HasComponent<FreezableComponent>(p.Entity) && !Manager.HasComponent<ExplosiveComponent>(p.Entity))
                .Select(p => (Part: p, Drawn: Drawn(p))).Where(p => p.Drawn != null && Most(p.Drawn.bounds.size) > 0.6f && Most(p.Drawn.bounds.size) < 2 && Least(p.Drawn.bounds.size) > 0.2f).OrderBy(p => Mathf.Abs(Most(p.Drawn.bounds.size) - 1.1f)).Take(60).ToArray())
            {
                var spot = BeamTest.Spot(one.Part, saw.RaycastLayerMask.value, out at, 2.2f, 1.6f); if (spot == null) continue;
                part = one.Part; sEyes = spot.Value; sPlace = at; break;
            }
            if (part == null) { sSay("PICTURES: no part of the ship that can be frozen and seen. RESULT FAIL"); yield break; }
            var drawn = Drawn(part); yield return Hold(0.5f); yield return Shot("part-before"); var block = new MaterialPropertyBlock();
            string wrong = null; try { HazardTest.Do("AddFrozenComponent", part.Entity); } catch (Exception e) { wrong = e.GetBaseException().Message; } if (wrong != null) { sSay("PICTURES: couldn't freeze " + part.name + ": " + wrong + ". RESULT FAIL"); yield break; }
            var ice = 0f; for (var end = Time.time + 6; ice < 0.99f && Time.time < end; ) { yield return Hold(0.1f); drawn.GetPropertyBlock(block); ice = block.GetFloat(Ice); }
            yield return Hold(0.5f); yield return Shot("part-frozen"); drawn.GetPropertyBlock(block); ice = block.GetFloat(Ice);
            sCopy = new GameObject("ShipCoop copy of a frozen part") { layer = drawn.gameObject.layer }; sCopy.AddComponent<MeshFilter>().sharedMesh = drawn.GetComponent<MeshFilter>().sharedMesh; var copy = sCopy.AddComponent<MeshRenderer>();
            copy.sharedMaterials = drawn.sharedMaterials; copy.renderingLayerMask = drawn.renderingLayerMask; copy.SetPropertyBlock(block); sCopy.transform.localScale = drawn.transform.lossyScale; sCopy.transform.rotation = drawn.transform.rotation; sCopy.SetActive(false);
            sSay("PICTURES: the game has frozen " + part.name + ", " + drawn.bounds.size.ToString("F1") + " m: its ice is " + ice.ToString("F2") + ", drawn with " + string.Join(", ", drawn.sharedMaterials.Select(m => m.name + " (" + m.shader.name + ")")) + Passed(ice > 0.95f));
            HazardTest.Undo("RemoveFrozenComponent", part.Entity);
        }
        static void Put(GameObject copy, Vector3 at) { copy.SetActive(true); copy.transform.position += at - copy.GetComponent<Renderer>().bounds.center; }

        // ---- What is really in the picture: the color around some places, or nothing (a is 0) where one of them is out of sight

        static IEnumerator Seen(params Vector3[] at)
        {
            sSeen = null; sCoop.StartCoroutine(See(at)); for (var end = Time.realtimeSinceStartup + 5; sSeen == null && Time.realtimeSinceStartup < end; ) { BeamTest.Aim(sMe, sEyes, sPlace); yield return null; }
            sSeen ??= new Color[at.Length];
        }
        static IEnumerator See(Vector3[] at)
        {
            yield return new WaitForEndOfFrame(); const int wide = 40; var picture = new Texture2D(wide, wide, TextureFormat.RGB24, false); var seen = new Color[at.Length];
            for (var i = 0; i < at.Length; i++)
            {
                var on = LynxCameraController.MainCamera.WorldToScreenPoint(at[i]); if (on.z <= 0 || on.x < wide || on.y < wide || on.x > Screen.width - wide || on.y > Screen.height - wide) continue;
                picture.ReadPixels(new Rect(on.x - wide / 2, on.y - wide / 2, wide, wide), 0, 0, false); var all = picture.GetPixels(); var sum = Color.clear; foreach (var c in all) sum += c; seen[i] = sum / all.Length;
            }
            UnityEngine.Object.Destroy(picture); sSeen = seen;
        }
        static string Told(Color c) => c.a <= 0 ? "out of sight" : (c.r * 255).ToString("F0") + " " + (c.g * 255).ToString("F0") + " " + (c.b * 255).ToString("F0");
    }
}
