// Test only (role=suffering): what the others see on somebody who burns, freezes, leaks or chokes. Four figures stand there and go through all of it, with pictures. With role=smoke only the part in which three of them die, for the smoke of the burnt one.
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
    public static class SufferingTest
    {
        static Coop sCoop; static string sFolder;
        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static IEnumerator Shot(string name) { ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-suffering-" + name + ".png")); yield return null; }

        static readonly PlayerState Fire = new PlayerState { Element = Element.Fire }, Current = new PlayerState { Element = Element.Current }, Cold = new PlayerState { Element = Element.Cold }, Nothing = new PlayerState(),
            Leaks = new PlayerState { Leaking = true, Visor = HelmetState.Shattered }, Chokes = new PlayerState { Choking = true, Visor = HelmetState.Gone }, Ill = new PlayerState { Irradiated = true, Fog = true }, Dead = new PlayerState { Dead = true },
            Small = new PlayerState { Visor = HelmetState.Cracked }, Large = new PlayerState { Visor = HelmetState.Shattered }, Open = new PlayerState { Visor = HelmetState.Gone }, Misty = new PlayerState { Fog = true };

        public static IEnumerator Run(Coop coop, string folder, Action<string> say, bool smoke = false)
        {
            sCoop = coop; sFolder = folder; var figures = new List<Avatar>();
            for (var end = Time.realtimeSinceStartup + 60; coop.Own.Body == null && Time.realtimeSinceStartup < end; ) yield return null;
            var acted = Suffering.Acted; Suffering.Acted = BodyState.Choking | BodyState.Burning | BodyState.Pulled;   // also the moves that wait for the owner's yes: these pictures are for that
            var me = Suffering.Mine(out _); say("SUFFERING: this player is well: " + me + Passed(me.Packed == 0));
            // Alone nobody has asked for the paint of the others yet, nor for the smoke that the jet at the collar is made of. Both take some frames, and are only loaded while somebody goes on asking.
            yield return BodyTest.Dressed(coop, figures, say); if (figures.Any(a => a.Body == null)) { say("SUFFERING: no figures. RESULT FAIL"); yield break; }
            for (var end = Time.realtimeSinceStartup + 30; !coop.Gear.Ready && Time.realtimeSinceStartup < end; ) { coop.Gear.Update(coop.Suits.Prefab); yield return null; }
            // Without a tool in the hand: it hid the fourth figure in every picture of 27 and 28 December. The game's SetEquipment does nothing when it is asked for None, unless that is a scanner.
            var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>(); for (var end = Time.time + 3; !hands.IsNothingEquipped && !hands.TryUnequipFromGrab() && Time.time < end; ) yield return null;
            yield return Steps.Seconds(1.5f); say("SUFFERING: nothing is in this player's hand: " + hands.IsNothingEquipped + Passed(hands.IsNothingEquipped));
            var middle = Eyes.position + Eyes.forward * 2.8f; var facing = Quaternion.LookRotation(-Eyes.forward, Eyes.up);
            for (var i = 0; i < 4; i++) { figures[i].Root.SetActive(true); figures[i].Root.transform.SetPositionAndRotation(middle + Eyes.right * ((i - 1.5f) * 1.05f) + Eyes.up * 0.5f, facing); }
            var held = sCoop.StartCoroutine(Held(BeamTest.Body(), Eyes.position, middle));
            if (smoke) { yield return Stand(figures, 5, Fire, Current, Cold, Leaks); yield return Die(figures, say); sCoop.StopCoroutine(held); hands.TryEquipAfterGrab(); } else yield return All(figures, middle, held, hands, say);   // the 5 s: the effects are loaded when somebody first needs them
            for (var i = 0; i < 4; i++) Suffering.Hide(i);
            Suffering.Acted = acted;
            foreach (var a in figures) UnityEngine.Object.Destroy(a.Root);
            yield return null;
            yield return Steps.Seconds(0.5f);   // the mod lets go of what was on the last body in the frame after that has gone, and Unity takes it away at the end of it
            var left = Ours<Transform>("ShipCoop Fire", "ShipCoop Current", "ShipCoop Cold", "ShipCoop smoke", "ShipCoop leak", "ShipCoop suffering", "ShipCoop visor"); say("SUFFERING: left behind " + left.Length + string.Concat(left.Select(l => ", " + l.name).Distinct()) + Passed(left.Length == 0));
        }

        static IEnumerator All(List<Avatar> figures, Vector3 middle, Coroutine held, EquipmentController hands, Action<string> say)
        {
            // The effects are loaded when somebody first needs them, so the first look comes after a while.
            yield return Stand(figures, 5, Fire, Current, Cold, Leaks); yield return Shot("fire-current-cold-leak");
            var there = Enumerable.Range(0, 3).Select(Suffering.HasEffect).ToArray(); var jets = Ours<ParticleSystem>("ShipCoop leak").Count(j => j.particleCount > 0);
            say("SUFFERING: effects there: fire " + there[0] + ", current " + there[1] + ", cold " + there[2] + ", jets at a collar " + jets + Passed(there.All(t => t) && !Suffering.HasEffect(3) && jets == 1));
            say("SUFFERING: whoever burns beats at it: " + figures[0].Body.Clips.Playing + Passed((figures[0].Body.Clips.Playing ?? "").StartsWith("burn", StringComparison.Ordinal)));
            yield return Stand(figures, 1, Fire, Current, Cold, Leaks); yield return Shot("fire-current-cold-leak-2");

            int coughs = Suffering.Coughs, broke = Suffering.Broke;
            yield return Stand(figures, 3, Nothing, Fire, Chokes, Ill); yield return Shot("nothing-fire-choking-ill");
            say("SUFFERING: it ends and changes: " + string.Join(", ", Enumerable.Range(0, 4).Select(i => Suffering.Shown(i) + (Suffering.HasEffect(i) ? " with an effect" : ""))) + ", and the third one's hands are at the neck: " + figures[2].Body.Clips.Playing +
                Passed(!Suffering.HasEffect(0) && Suffering.HasEffect(1) && !Suffering.HasEffect(2) && (figures[2].Body.Clips.Playing ?? "").StartsWith("choke", StringComparison.Ordinal)));
            say("SUFFERING: glass broke " + (Suffering.Broke - broke) + " time, coughs " + (Suffering.Coughs - coughs) + Passed(Suffering.Broke == broke + 1 && Suffering.Coughs > coughs));

            // The visors, from close by: a small star, two large ones, no glass, and mist from inside.
            for (var i = 0; i < 4; i++) figures[i].Root.transform.position = Eyes.position + Eyes.forward * 1.1f + Eyes.right * ((i - 1.5f) * 0.45f);
            yield return Stand(figures, 8, Small, Large, Open, Misty); yield return Shot("visors"); var on = Enumerable.Range(0, 4).Select(Suffering.OnVisor).ToArray();
            say("SUFFERING: on the visors: " + string.Join(" | ", on) + Passed(on[0] == "Cracked" && on[1] == "Shattered" && on[2] == "Open, Edge" && on[3] == "mist 4"));
            yield return Stand(figures, 8, Nothing, Nothing, Nothing, Nothing); yield return Shot("visors-mended"); on = Enumerable.Range(0, 4).Select(Suffering.OnVisor).ToArray();
            say("SUFFERING: after a kit: " + string.Join(" | ", on) + Passed(on.All(o => o == "")));
            yield return SpeakingTest.Run(sCoop, figures, Shot, say);
            for (var i = 0; i < 4; i++) figures[i].Root.transform.position = middle + Eyes.right * ((i - 1.5f) * 1.05f) + Eyes.up * 0.5f;

            // Frame by frame with all four on fire, and the same without.
            yield return Stand(figures, 3, Fire, Fire, Fire, Fire); yield return Shot("four-on-fire"); var burning = sSlowest;
            yield return Stand(figures, 5, Dead, Dead, Dead, Dead); yield return Stand(figures, 2, Dead, Dead, Dead, Dead);
            say("SUFFERING: the longest frame with four on fire " + burning.ToString("F0") + " ms, without " + sSlowest.ToString("F0") + "; nothing goes on after death" + Passed(!Enumerable.Range(0, 4).Any(Suffering.HasEffect)));
            yield return Die(figures, say); figures[0].Root.SetActive(false); yield return Film(figures[1], say); foreach (var a in figures) a.Root.SetActive(false); sCoop.StopCoroutine(held); yield return BodyPictures.Run(sCoop, sFolder, figures, say); hands.TryEquipAfterGrab(); foreach (var a in figures) a.Root.SetActive(false); yield return Own(say);
        }

        // The view stays where it was. Once it had turned away for some seconds, and the smoke was then measured in a picture without a body.
        static IEnumerator Held(Rigidbody me, Vector3 eyes, Vector3 at) { while (me != null) { BeamTest.Aim(me, eyes, at); yield return null; } }

        // What the mod has made, by name. FindObjectsOfType leaves out whatever is marked as not to be saved, and that is nearly all of it: a test that asked it would never find anything left behind.
        internal static T[] Ours<T>(params string[] names) where T : Component => Resources.FindObjectsOfTypeAll<T>().Where(o => names.Contains(o.name)).ToArray();

        // Three of them die: one on fire, one with current on them, one without a visor. What was on them goes on for a while.
        static IEnumerator Die(List<Avatar> figures, Action<string> say)
        {
            yield return Stand(figures, 3, Nothing, Fire, Current, Open); int twitched = Suffering.Twitched, kept = Suffering.Kept; var dead = new DeadBody[4];
            for (var i = 1; i < 4; i++) { var figure = figures[i].Release(); if (figure != null) dead[i] = sCoop.Dead.Add(figure, i, Vector3.zero, Vector3.zero, false); } var died = Time.time;
            if (dead.Skip(1).Any(d => d == null)) { say("SUFFERING: nobody could die. RESULT FAIL"); yield break; }
            // As in a session: they are out of sight from this frame on, and only after that their bodies take over the flames, the sparks and what is on the visor.
            for (var frame = 0; frame < 3; frame++) { for (var i = 1; i < 4; i++) { sCoop.Hide(i, true); Suffering.Hide(i); } yield return null; }
            for (var i = 1; i < 4; i++) sCoop.Hide(i, false); kept = Suffering.Kept - kept; say("SUFFERING: what went over from the three to their bodies: " + kept + Passed(kept == 3 && !Enumerable.Range(1, 3).Any(Suffering.HasEffect)));
            var from = dead[2].Pieces[0].Middle(); Func<string> on = () => string.Join(" | ", dead.Skip(1).Select(d => Suffering.On(d).Trim()));
            yield return Steps.Seconds(1.5f); yield return Shot("dead"); var first = on();
            yield return Steps.Seconds(AfterDeath.Twitching - 0.5f); twitched = Suffering.Twitched - twitched; var went = Vector3.Distance(from, dead[2].Pieces[0].Middle());
            yield return Until(died + Dials.Deaths.Burns + 4.5f); yield return Shot("dead-smoke"); var later = on(); yield return Smoky(say, died);   // the flames go on for 4 s after they have ended
            yield return Until(died + Dials.Deaths.Smokes + 4); var last = on();
            say("SUFFERING: on the dead at first: " + first + "; when the flames are out: " + later + "; at the end: " + last + Passed(first == "Fire smoke | ending | Open, Edge" && later == "smoke |  | Open, Edge" && last == " |  | Open, Edge"));
            say("SUFFERING: the one with current was pulled " + twitched + " times and went " + (went * 100).ToString("F1") + " cm by it" + Passed(twitched >= 12 && went < 0.1f));
            foreach (var body in dead.Skip(1)) sCoop.Dead.Remove(body); yield return null; yield return null;
        }
        // One more dies from current, and this time every moment of it is kept, as the owner sees a video of the twitching before it goes into the game. The game's clock goes on by the same time with each picture, however long that takes to save.
        // Not the first figure: alone in a ship its number is this player's own, and how this player is gets noted for that number ten times a second (Suffering.OfTheDead). So it could die without any current on it.
        internal const int Rate = 25; internal static int sFilmed;
        static IEnumerator Film(Avatar figure, Action<string> say)
        {
            for (var end = Time.realtimeSinceStartup + 10; figure.Body == null && Time.realtimeSinceStartup < end; ) { figure.Dress(sCoop.Suits, sCoop.Kit, sCoop.Moves); yield return null; }   // it has died once already
            yield return Stand(new List<Avatar> { figure }, 3, Current); int number = figure.Player, twitched = Suffering.Twitched; var body = figure.Release(); if (body == null) { say("SUFFERING: nobody to film. RESULT FAIL"); yield break; }
            var dead = sCoop.Dead.Add(body, number, Vector3.zero, Vector3.zero, false); yield return null; Suffering.Hide(number);
            var many = Mathf.CeilToInt((AfterDeath.Twitching + 0.5f) * Rate); sFilmed = 0; sCoop.StartCoroutine(Pictures("twitch", dead.Pieces[0].Middle(), many, dead.Pieces[0]));
            for (var until = Time.realtimeSinceStartup + 40; sFilmed < many && Time.realtimeSinceStartup < until; ) yield return null;
            say("SUFFERING: a film of " + sFilmed + " pictures, " + Rate + " a second, in which the body is pulled " + (Suffering.Twitched - twitched) + " times" + Passed(sFilmed == many && Suffering.Twitched - twitched >= 12));
            // How often it was pulled says nothing about what is seen. On 27 December that was 8 times, and nobody would have called it twitching: the quickest limb turned by about 6 degrees from one picture to the next.
            say("SUFFERING: at most " + sQuickest.ToString("F0") + " degrees from one picture to the next, and more than " + Jerk + " in " + sJerks + " of them, " + sJerksSoon + " in the first second" + Passed(sQuickest >= 15 && sJerks >= 8 && sJerksSoon >= 3));
            // The owner, 2026-12-28: "all vertical jerks, nothing horizontal, no joints locking up as the body tenses".
            var share = sAside / Mathf.Max(1, sBends + sAside) * 100; say("SUFFERING: cramped, with five joints or more bent and none of them moving by more than " + Still + " degrees, for up to " + sHolds + " pictures in a row, and " + share.ToString("F0") + "% of all turning goes to the side or about the limb" + Passed(sHolds >= 8 && share >= 30));
            sCoop.Dead.Remove(dead); yield return null; yield return null;
        }

        // This player dies, as the game lets somebody die: by fire, by frost, by a knock at the left knee from the front, at the left shoulder from the left and at the head from behind, between two things twice, and by a blast behind them. What that makes of the body comes from what was noticed just before, so the knock is
        // put in there, as the game's own would be, and the two things are put before the game itself. How each of them looks from close by is in run 133.
        // From where somebody who was crushed is looked at, as the body has it: from each side that was met. Of all others one picture is enough, from where there is room.
        static (string From, Vector3 Wish)[] Sides(string named) => named == "Crushed" ? new[] { ("", new Vector3(0.2f, 0.1f, -1)), ("-front", new Vector3(-0.2f, 0.1f, 1)), ("-left", new Vector3(-1, 0.1f, 0.2f)) } : named == "Crushed-side" ? new[] { ("", new Vector3(-0.8f, 0.2f, 0.6f)), ("-right", new Vector3(0.8f, 0, 0.6f)) } : new[] { ("", Vector3.zero) };

        // Near enough that the body fills the picture, and as near to that side as nothing stands in between.
        static Vector3 Free(LimpBody piece, Vector3 wish, Rigidbody me)
        {
            const float Far = 1.7f; piece.Pose(out _, out var facing); var there = piece.Middle(); var ways = new[] { 0, 20, -20, 40, -40, 60, -60 }.Select(turn => facing * (Quaternion.AngleAxis(turn, Vector3.up) * wish.normalized)).ToArray();
            foreach (var way in ways) if (Physics.SphereCastAll(there + way * 0.7f, 0.35f, way, Far - 0.7f, BodyPictures.Sees, QueryTriggerInteraction.Ignore).All(h => h.rigidbody == me || piece.Has(h.collider))) return way * Far;
            return ways[0] * Far;
        }

        static IEnumerator Own(Action<string> say)
        {
            BeamTest.Ready(); var body = BeamTest.Body(); var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            void Knock(int bone, float speed, Vector3 way) => Noticing.Past.Hit(new Past.Knock { Speed = speed, By = Hurt.Nobody, On = Vectors.V(body.transform.InverseTransformPoint(sCoop.Own.Body.Bone(bone).position)), Way = Vectors.V(way) }, Session.Now);
            // By the game's own way: it is told of two things that come from opposite sides, as it would find them itself, and kills by that. What they weigh and how fast they come is known here, so how hard it is is known too. slants: so many degrees beside the player the second one flies, and only the rest of its speed counts.
            byte Hard(float heavy, float comes, float otherHeavy, float otherComes) => Might.Of(Might.Push(heavy, comes, otherHeavy, otherComes), Dials.Deaths.CrushHard);
            void Press(Vector3 way, float heavy, float comes, float otherHeavy, float otherComes, float slants = 0)
            {
                CrushingThreat Of(Vector3 to, float weighs, float speed, float aside)
                {
                    var thing = new GameObject("ShipCoop test thing"); thing.transform.position = body.position - to * 0.6f; var its = thing.AddComponent<Rigidbody>(); its.useGravity = false; its.mass = weighs; UnityEngine.Object.Destroy(thing, 3);
                    return new CrushingThreat { Transform = thing.transform, Parent = its, Mass = weighs, Speed = speed / Mathf.Cos(aside * Mathf.Deg2Rad), VelocityDir = Quaternion.AngleAxis(aside, Vector3.Cross(to, Vector3.up).normalized) * to, PointToPlayer = to, LocalOffset = Vector3.zero, DistSqr = 0.36f, RequiredSpeed = 0 };
                }
                HarmonyLib.AccessTools.Method(typeof(PlayerMotion), "SetCrushState").Invoke(body.GetComponent<PlayerMotion>(), new object[] { new CrushingThreatPair { State = CrushState.Death, ThreatA = Of(way, heavy, comes, 0), ThreatB = Of(-way, otherHeavy, otherComes, slants) } });
            }
            foreach (var (named, hopes, first) in new (string, Func<Fate, bool>, Action)[]
            {
                ("Heat", f => f.ToString() == "charred", () => { }), ("Cold", f => f.ToString() == "frosted, stiff", () => { }),
                ("Impact", f => f.Coat == Coat.None && Limbs.Has(f.Broken, Limbs.LeftShin), () => Knock(Bones.LeftKnee, 15, -body.transform.forward)),
                ("Impact-side", f => Limbs.Has(f.Broken, Limbs.LeftArm), () => Knock(Bones.LeftShoulder, 15, body.transform.right)),
                ("Impact-head", f => Limbs.Has(f.Broken, Limbs.Head), () => Knock(Bones.Head, 22, body.transform.forward)),
                ("Crushed", f => f.Crushed != null && f.Might == Hard(1200, 4, 9000, 0.75f) && f.Might > 110 && f.Might < 145, () => Press(-body.transform.forward, 1200, 4, 9000, 0.75f, 60)),
                ("Crushed-side", f => f.Crushed != null && f.Might == 255, () => Press(body.transform.right, 12000, 1, 30000, 0.75f)),
                ("Explosion", f => f.ToString() == "charred", () => { Noticing.Past.Blast(HurtCause.Explosion, Hurt.Nobody, true, Session.Now); sCoop.Dead.Hears(body.position - body.transform.forward * 1.5f, 500, 5, 60); })
            })
            {
                var kind = named.Split('-')[0]; yield return Wait(() => sCoop.Own.Body != null && Injury.Living() && !sCoop.Dead.Watching, 30); Player.SetGodMode(Injury.Me(), manager, false);   // in Free Play nobody can die
                var blown = Gusts.Blown; first(); Injury.Take(Injury.Me(), kind, 1000); yield return Wait(() => sCoop.Dead.Watching, 5); var dead = sCoop.Dead.Own; if (dead == null) { say("SUFFERING, dead by " + kind + ": no body. RESULT FAIL"); break; }
                var flies = Enumerable.Range(0, Limbs.Count).Where(i => dead.Pieces[0].Limb(i) != null).Select(i => dead.Pieces[0].Limb(i).velocity.magnitude).DefaultIfEmpty(0).Average();
                var since = Time.time; yield return Steps.Seconds(2); var piece = dead.Pieces[0];
                // The broken suit is worked out on a second thread, and one that is crushed as hard as it goes takes the longest. A slow PC needs more than 2 s for it, and until then nothing can be said about it.
                if (kind == "Crushed") for (; !BodyPictures.Torn(piece) && Time.time < since + 6; ) yield return null; var brokeIn = Time.time - since; var fate = piece.Fate; var goes = Suffering.On(dead); yield return Shot("own-" + named.ToLowerInvariant() + "-eyes"); var missed = WoundTest.Missed(piece, sCoop.Kit.Body); blown = Gusts.Blown - blown; var torn = BodyPictures.Torn(piece); var dark = BodyPictures.Dark(piece); var bends = WoundTest.Bent(piece, sCoop.Kit.Body); var aired = AirAt.Is(piece.Middle());
                yield return Again();
                foreach (var (from, wish) in Sides(named))
                {
                    var way = wish == Vector3.zero ? new Vector3(0.6f, 0.5f, 1).normalized * 2.3f : Free(piece, wish, body);
                    for (var end = Time.time + 0.7f; Time.time < end; ) { var there = piece.Middle(); BeamTest.Aim(body, there + way, there); yield return null; }
                    yield return Shot("own-" + named.ToLowerInvariant() + from);
                }
                var over = new[] { "Open", "Edge", "Cracked", "Shattered", "mist" }.Where(Suffering.On(dead).Contains).ToArray();   // not before others look at it: whoever looks out of a helmet sees none of that
                var after = fate.Broken == 0 ? "" : ", each broken joint within " + missed.ToString("F0") + " degrees of where the blow bends it: " + bends; if (kind == "Crushed") after += ", the suit is " + (torn ? "" : "NOT ") + "broken " + brokeIn.ToString("F1") + " s after it, and " + blown + " puffs of air came out of it" + (aired ? ", as there is air around it" : "") + ", over its visor lies " + (over.Length == 0 ? "nothing" : string.Join(" and ", over)) + ", and " + dark.ToString("F1") + " cm2 of the dark inside lie before its plates";
                var bent = 0f; if (fate.Stiff) { var froze = piece.Pose(out _, out _); yield return Steps.Seconds(3); bent = piece.Pose(out _, out _).Far(froze); after = ", and 3 s later its joints have moved by at most " + bent.ToString("F1") + " degrees"; }
                say("SUFFERING, dead by " + named + ": the body is " + fate + after + ", its limbs flew at " + flies.ToString("F1") + " m/s; on it: " + goes.Trim() + Passed(hopes(fate) && (kind != "Heat" && kind != "Explosion" || goes.Contains("smoke")) && (kind != "Explosion" || flies > 5 && flies < 15) && bent < 1 && missed < WoundTest.Near && torn == (kind == "Crushed") && (kind != "Crushed" || over.Length == 0 && dark < Darkness.Most && (aired || blown > 20)))); sCoop.Dead.Remove(dead); yield return null; yield return null;
            }

            // And once beside a reactor: a burnt body is left, and doesn't vanish (the owner, 2026-12-28).
            yield return Wait(() => sCoop.Own.Body != null && Injury.Living() && !sCoop.Dead.Watching, 30); Player.SetGodMode(Injury.Me(), manager, false);
            Noticing.Past.Blast(HurtCause.Reactor, Hurt.Nobody, true, Session.Now); sCoop.Dead.Hears(body.position + body.transform.forward * 3, 1, 20, 100); Injury.Take(Injury.Me(), "Explosion", 1000);
            yield return Wait(() => sCoop.Dead.Watching, 5); var burnt = sCoop.Dead.Own; yield return Steps.Seconds(1);
            var left = burnt == null ? 0 : burnt.Pieces.Count; var has = left == 0 ? "" : ", " + burnt.Pieces[0].Fate; yield return Shot("own-reactor-eyes");
            say("SUFFERING, dead beside a reactor: " + (burnt == null ? "no body" : left + " piece(s) are left" + has) + Passed(left == 1 && burnt.Pieces[0].Fate.ToString() == "charred")); yield return Again(); if (burnt != null) sCoop.Dead.Remove(burnt);
        }

        // Back to life, as if this player had pressed the button on the death screen.
        static IEnumerator Again()
        {
            var screen = Resources.FindObjectsOfTypeAll<GameOverMessageController>().OrderByDescending(s => s.isActiveAndEnabled).FirstOrDefault(s => s.gameObject.scene.IsValid()); if (screen != null) AccessTools.Method(typeof(GameOverMessageController), "RespawnPlayer").Invoke(screen, null);
            yield return Wait(() => !sCoop.Dead.Watching && Injury.Living() && !Game.Loading && GameSession.CurrentGameState == GameSession.GameState.Gameplay, 30); yield return Steps.Seconds(1);
        }
        static IEnumerator Until(float time) { while (Time.time < time) yield return null; }   // by the game's clock, as the mod's own times are
        static IEnumerator Wait(Func<bool> so, float most) { for (var end = Time.realtimeSinceStartup + most; !so() && Time.realtimeSinceStartup < end; ) yield return null; }

        const float Jerk = 10, Still = 14; static float sQuickest, sBends, sAside; static int sJerks, sJerksSoon, sHolds;   // degrees from one picture to the next, of the limb that turns most against the one it hangs on. Still: a locked joint trembles by up to 8

        // Only what is around this place, as it stands on the screen: whoever drifts off is seen to drift. body: whose limbs are measured meanwhile, or null.
        // What a joint has turned by, taken apart: about the line from left to right, which is up and down for a body that stands, and all the rest.
        static void Aside(Quaternion by, Vector3 across) { by.ToAngleAxis(out var angle, out var about); if (angle > 180) angle = 360 - angle; if (float.IsNaN(angle) || angle < 0.05f) return; var up = Mathf.Abs(Vector3.Dot(about.normalized, across.normalized)); sBends += angle * up; sAside += angle * Mathf.Sqrt(Mathf.Max(0, 1 - up * up)); }

        internal static IEnumerator Pictures(string name, Vector3 middle, int many, LimpBody body, int mostWide = 520, int mostHigh = 720)
        {
            var bent = new Quaternion[Limbs.Count]; var stood = new Quaternion[Limbs.Count]; var holds = 0; sQuickest = sBends = sAside = 0; sJerks = sJerksSoon = sHolds = 0; var at = LynxCameraController.MainCamera.WorldToScreenPoint(middle); int wide = Mathf.Min(mostWide, Screen.width), high = Mathf.Min(mostHigh, Screen.height); var picture = new Texture2D(wide, high, TextureFormat.RGB24, false);
            var from = new Rect(Mathf.Clamp(at.x - wide / 2, 0, Screen.width - wide), Mathf.Clamp(at.y - high / 2, 0, Screen.height - high), wide, high);
            try
            {
                Time.captureFramerate = Rate;
                while (sFilmed < many)
                {
                    yield return new WaitForEndOfFrame(); picture.ReadPixels(from, 0, 0, false); File.WriteAllBytes(Path.Combine(sFolder, "bodies-suffering-" + name + "-" + sFilmed.ToString("000") + ".png"), picture.EncodeToPNG()); var most = 0f; var away = 0;
                    for (var i = 1; body != null && i < Limbs.Count; i++)
                    {
                        Rigidbody limb = body.Limb(i), on = body.Limb(Limbs.Up[i]); if (limb == null || on == null) continue;
                        var now = Quaternion.Inverse(on.rotation) * limb.rotation; if (sFilmed == 0) stood[i] = now; else if (body.Joint(i) != null) { most = Mathf.Max(most, Quaternion.Angle(bent[i], now)); Aside(Quaternion.Inverse(bent[i]) * now, body.Joint(i).axis); if (Quaternion.Angle(stood[i], now) > 15) away++; } bent[i] = now;
                    }
                    sQuickest = Mathf.Max(sQuickest, most); if (most > Jerk) { sJerks++; if (sFilmed <= Rate) sJerksSoon++; } holds = away >= 5 && most <= Still ? holds + 1 : 0; sHolds = Mathf.Max(sHolds, holds); sFilmed++;
                }
            }
            finally { Time.captureFramerate = 0; UnityEngine.Object.Destroy(picture); }
        }

        // The smoke of a burnt body. "It smokes" was a PASS on 27 December, and nothing of it could be seen in the picture. So: how many puffs there are, how much of the picture they change, and what they are drawn with.
        // The puffs are thrown at random, and each lives for 2 to 3 s. So the looks go on for 5 s, by the clock, and their mean counts. Five looks within one second saw the same few puffs five times: in six runs of the same smoke they gave 0.9 to 1.6%.
        // The same view with the smoke switched off is judged by the same limit, and mustn't pass, or this would call anything smoke.
        // Shows: the picture changes by itself by 0.2 to 0.3% (six runs), and with the smoke by 1.0% on the mean of these looks, give or take 0.1 and never under 0.75 (the same puffs thrown 300 times without the game, by a model that gives what those runs gave). 0.5 is twice the one and half of the other, so chance alone doesn't get there from either side. Half as many puffs would give 0.46, and puffs that are 0.7 times as strong 0.40.
        const int Looks = 6; const float Apart = 1, Shows = 0.5f;   // seconds from one look to the next, percent of the picture
        static IEnumerator Smoky(Action<string> say, float died)
        {
            var smoke = Ours<ParticleSystem>("ShipCoop smoke"); var puffs = smoke.Sum(s => s.particleCount); var drawn = smoke.Select(s => (Renderer)s.GetComponent<ParticleSystemRenderer>()).ToArray();
            foreach (var s in smoke) { var main = s.main; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; }   // or it may stand still while it isn't drawn, and the next look sees the same puffs
            float[] with = new float[Looks], without = new float[Looks]; float begins = Time.time, looked = begins;
            for (var i = 0; i < Looks; i++) { yield return Until(begins + i * Apart); looked = Time.time; sShare = sMoves = -1; sCoop.StartCoroutine(Compare(drawn)); for (var end = Time.realtimeSinceStartup + 10; sShare < 0 && Time.realtimeSinceStartup < end; ) yield return null; with[i] = sShare; without[i] = sMoves; }
            var seen = smoke.Count(s => { var on = LynxCameraController.MainCamera.WorldToViewportPoint(s.transform.position); return on.z > 0 && on.x > 0 && on.x < 1 && on.y > 0 && on.y < 1; }); float share = with.Average(), moves = without.Average(); var all = with.All(w => w >= 0); Func<float[], string> each = l => string.Join(" ", l.Select(x => x.ToString("F1")));
            var made = drawn.Select(r => r.sharedMaterial).FirstOrDefault(m => m != null); Func<string, string> number = name => name + " " + (made.HasProperty(name) ? made.GetFloat(name).ToString("F0") : "isn't there");
            say("SUFFERING: the smoke: " + puffs + " puffs from " + smoke.Length + " places, " + seen + " of them in the view, which change " + share.ToString("F2") + "% of the picture on the mean of " + Looks + " looks (" + each(with) + "), " + (begins - died).ToString("F1") + " to " + (looked - died).ToString("F1") + " s after the death; more than " + Shows + " is smoke that one sees" +
                (made == null ? "" : "; made of " + made.shader.name + ", " + string.Join(", ", new[] { "_BlendMode", "_SrcBlend", "_DstBlend" }.Select(number)) + ", " + string.Join(" ", made.shaderKeywords)) + Passed(all && puffs >= 8 && share > Shows && share > moves * 2));
            say("SUFFERING: the same view with the smoke switched off changes " + moves.ToString("F2") + "% (" + each(without) + "), and that mustn't count as smoke" + Passed(all && moves <= Shows));
        }

        // Three pictures, a few frames apart: with these, without them, and once more without them for all that moves by itself. In percent of the picture. Some frames, because a picture still holds a little of those before it.
        internal static float sShare, sMoves;
        internal static IEnumerator Compare(Renderer[] these)
        {
            int wide = Screen.width, high = Screen.height; var seen = new Color32[3][]; var picture = new Texture2D(wide, high, TextureFormat.RGB24, false);
            try
            {
                for (var i = 0; i < 3; i++)
                {
                    yield return new WaitForEndOfFrame(); picture.ReadPixels(new Rect(0, 0, wide, high), 0, 0, false); seen[i] = picture.GetPixels32();
                    foreach (var r in these) if (r != null) r.forceRenderingOff = true;
                    if (i < 2) for (var frame = 0; frame < 10; frame++) yield return null;
                }
                sMoves = Other(seen[1], seen[2]); sShare = Other(seen[0], seen[1]);
            }
            finally { foreach (var r in these) if (r != null) r.forceRenderingOff = false; UnityEngine.Object.Destroy(picture); }
        }

        static float Other(Color32[] a, Color32[] b)
        {
            const int apart = 8; var many = 0;   // of 255: less than that nobody sees
            for (var i = 0; i < a.Length; i++) if (Mathf.Abs(a[i].r - b[i].r) > apart || Mathf.Abs(a[i].g - b[i].g) > apart || Mathf.Abs(a[i].b - b[i].b) > apart) many++;
            return many * 100f / a.Length;
        }

        static float sSlowest, sTime = 100;
        internal static IEnumerator Stand(List<Avatar> all, float seconds, params PlayerState[] how)
        {
            sSlowest = 0;
            for (var until = Time.time + seconds; Time.time < until; )
            {
                sTime += Time.deltaTime;
                for (var i = 0; i < all.Count; i++)
                {
                    var p = all[i].Root.transform.position; var q = all[i].Root.transform.rotation;
                    all[i].Move(new Pose { X = p.x, Y = p.y, Z = p.z, Qx = q.x, Qy = q.y, Qz = q.z, Qw = q.w, Time = sTime }, sTime, null, 0); all[i].Act(sCoop.Gear, Tool.None, Push.None); Suffering.Show(all[i], how[i]);
                }
                yield return null; sSlowest = Mathf.Max(sSlowest, Time.unscaledDeltaTime * 1000);
            }
        }
    }
}
