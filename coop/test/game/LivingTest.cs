// Test only (share=3, with a stand-in that can be hurt): wounds of the living in Free Play, by real claims, hosting and joining. This player takes the legs off
// the stand-in with the game's own splitsaw, burns a hole with the stinger and cuts it in two; then it takes this player's tool arm, and cuts them in two.
// In between: how much a stinger pushes the dead and this player, right after the hit and a second later.
// What a wound costs in a career is in HazardTest.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    static class LivingTest
    {
        static Coop sCoop; static string sFolder; static Action<string> sSay; static Rigidbody sMe; static int sOther;
        static readonly List<FreshWound> sTold = new List<FreshWound>();
        static int sClaimed, sCounted, sLost;

        static Transform Eyes => LynxCameraController.MainCameraTransform;
        static PlayerBody Them => sCoop.FigureOf(sOther);
        static string Passed(bool yes) { return ". RESULT " + (yes ? "PASS" : "FAIL"); }
        static IEnumerator Shot(string name) { yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-living-" + name + ".png")); yield return null; yield return null; }
        static IEnumerator Until(float seconds, Func<bool> done) { for (var end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end && !done(); ) yield return null; }

        // Half-way along a bone, as that bone sees it.
        static P3 Along(Coop coop, int bone) { var body = coop.Kit.Body; return body.SkinTurned[bone].Back * (body.SkinAt[bone + 1] - body.SkinAt[bone]) * 0.5f; }

        // What a shooter's PC says of a cut across the middle of that bone.
        internal static HitClaim Claim(Coop coop, int victim, HitDoes does, int bone, int number)
        {
            P3 at = Along(coop, bone), way = at.Unit;
            return new HitClaim { Visit = coop.Visit, Number = (ushort)number, Victim = (byte)victim, Tool = HitTool.Splitsaw, Does = does, Bone = (byte)bone, At = new Vec(at.X, at.Y, at.Z), Way = new Vec(way.X, way.Y, way.Z), When = coop.SessionTime(Session.Now) };
        }

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            sCoop = coop; sFolder = folder; sSay = say; sMe = BeamTest.Body(); sOther = coop.Visible().FirstOrDefault(); var level = coop.GoreLevel.Value;
            yield return Until(60, () => coop.Own.Body != null && Them != null);
            say("LIVING: own body " + (coop.Own.Body != null) + ", the stand-in's " + (Them != null) + ", Free Play " + Harm.FreePlay + Passed(coop.Own.Body != null && Them != null && Harm.FreePlay)); if (coop.Own.Body == null || Them == null) yield break;
            coop.GoreLevel.Value = Gore.Full; Wounds.Told += sTold.Add; BeamTest.Ready();
            foreach (var bone in new[] { Bones.RightElbow, Bones.Spine2 }) Order(19, bone);   // it doesn't know the game's skeleton
            yield return Steps.Seconds(3);   // longer than whoever has just come can't be hit
            yield return Legs(); yield return Hole(); yield return Two(); yield return BodyShot(); yield return OwnShot();
            yield return Arm(); yield return Dead(); yield return Away(GameSession.GameState.Paused, "menu", 10); yield return Away(GameSession.GameState.NIS, "message", 5); yield return Shop(); yield return Head();
            Wounds.Told -= sTold.Add; coop.GoreLevel.Value = level;
            say("OUT OF RANGE under the sight, while this player's cutter works on somebody: with the stinger in " + sOutside[0] + " of " + sFired[0] + " frames, with the splitsaw in " + sOutside[1] + " of " + sFired[1] + "; and with the stinger right through its hole, where it may show, in " + sOutside[2] + " of " + sFired[2] + Passed(sWarning != null && sOutside[0] == 0 && sOutside[1] == 0 && sFired[0] > 0 && sFired[1] > 0));
        }

        static CutWarningUIController sWarning; static readonly int[] sOutside = new int[3], sFired = new int[3]; static int sSame, sWas;   // the game's own text there, for the stinger, the splitsaw, and the stinger through its own hole. PastTest shows that it does come when nobody is hit
        static bool Warns => sWarning != null && sWarning.gameObject.activeInHierarchy;
        // Once they have a hole, a beam that stays goes right through it, and there the text is true. Before that every frame counts as one on them. At the rim of a hole it is told from the third frame on, as both sides look once in each frame.
        static void Counts(bool stings)
        {
            var holed = stings && Them != null && Them.Holes.Count > 0; var i = !stings ? 1 : holed && !UnderAim.Stinger(out _) ? 2 : 0;
            sSame = i == sWas ? sSame + 1 : 0; sWas = i; if (holed && sSame < 3) return;
            sFired[i]++; if (Warns) sOutside[i]++;
        }

        static void Order(int order, int bone) { var at = Along(sCoop, bone); HazardTest.Order(sCoop, order, BodyMeshes.V(at), bone); }

        static void Count() { sTold.Clear(); sClaimed = Hitting.Claimed; sCounted = Hitting.Counted; sLost = Hitting.Unanswered; }
        static string Hits => "claimed " + (Hitting.Claimed - sClaimed) + ", counted " + (Hitting.Counted - sCounted) + ", without an answer " + (Hitting.Unanswered - sLost);
        static bool AllCounted => Hitting.Claimed > sClaimed && Hitting.Counted - sCounted == Hitting.Claimed - sClaimed;

        // This player's own cutter, by its trigger, until something is claimed. Then until every claim has its answer.
        static IEnumerator Fire(CuttingToolController.CutterMode mode, Func<Vector3> at, float seconds, string picture)
        {
            if (Held != EquipmentController.Equipment.CuttingTool) Draw(EquipmentController.Equipment.CuttingTool);   // whoever starts a ship holds the grapple
            yield return Until(3, () => Held == EquipmentController.Equipment.CuttingTool); var tool = UnityEngine.Object.FindObjectOfType<CuttingToolController>();
            if (tool == null || Held != EquipmentController.Equipment.CuttingTool) { Count(); sSay("No cutter in the hand, but " + Held + ". RESULT FAIL"); yield break; }
            sWarning = OwnCutter.Own<CutWarningUIController>(); var from = Eyes.position; tool.SetCutterMode(mode); for (var end = Time.time + 1.2f; Time.time < end; ) { BeamTest.Aim(sMe, from, at()); yield return null; }
            Count(); BeamTest.Press(380); var start = Time.time; var frames = 0; var stings = mode == CuttingToolController.CutterMode.Scalpel; sHalf = -1;   // the splitsaw fires at the press, the stinger for as long as it is held
            for (var end = start + seconds; Time.time < end && Hitting.Claimed == sClaimed; )
            {
                if (Them != null) BeamTest.Aim(sMe, from, at()); yield return null; Counts(stings);
                if (stings) { if (sHalf >= 0 || !sCoop.Burns.Spots.Any(s => s.By == sCoop.MyNumber && s.Share >= 0.5f)) continue; sHalf = Time.time - start; sGlow = HotSpots.Shown; sDrawn = HotSpots.Says; frames = 12; }   // of the glow, when it is half through
                if (frames++ == 12) ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-living-" + picture + ".png"));
                if (mode == CuttingToolController.CutterMode.Cutter && Time.time > start + 0.3f) BeamTest.LetGo();
            }
            sTook = Time.time - start; BeamTest.LetGo(); var stood = stings && Warns; for (var end = Time.time + 0.6f; Time.time < end; ) { yield return null; if (!stood) Counts(stings); }   // the rest of the swing, and the splitsaw cools down. What stood there already goes by itself
            yield return Until(2.5f, () => AllCounted);
        }

        static float sHalf, sTook;   // seconds from the press until a spot was half through, and until the claim
        static int sGlow; static string sDrawn;   // how many spots were drawn when it was half through, and on what

        static Vector3 Shins() => new[] { Bones.LeftKnee, Bones.LeftFoot, Bones.RightKnee, Bones.RightFoot }.Aggregate(Vector3.zero, (sum, bone) => sum + Them.Bone(bone).position / 4);
        static int Whole(int player) => sCoop.Dead.All.Count(d => !d.Limb && d.Player == player);
        static int Limbs(int player) => sCoop.Dead.All.Count(d => d.Limb && d.Player == player);
        static string Told => sTold.Count == 0 ? "nothing" : string.Join(", ", sTold.Select(w => w.Is + " " + Bones.Names[w.Bone]));

        static IEnumerator Legs()
        {
            yield return Shot("before"); yield return Fire(CuttingToolController.CutterMode.Cutter, Shins, 4, "legs-sawing");
            Func<int, int> off = foot => Them != null && Them.Lost(foot) ? 1 : 0; yield return Until(5, () => Limbs(sOther) > 0 && Limbs(sOther) >= off(Bones.LeftFoot) + off(Bones.RightFoot));   // lost at the hit, and floating once it is cut
            bool left = Them != null && Them.Lost(Bones.LeftFoot), right = Them != null && Them.Lost(Bones.RightFoot); var loose = Limbs(sOther); yield return Shot("legs");
            sSay("LEGS of another player, by the splitsaw's trigger, with nothing behind them: " + Hits + "; off left " + left + ", right " + right + ", limbs that float " + loose + "; told " + Told + "; they live " + (Them != null) + Passed(AllCounted && (left || right) && loose == (left ? 1 : 0) + (right ? 1 : 0) && Them != null));
            Order(16, 0); Func<bool> capped = () => Them != null && Them.Root.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterial != null && r.sharedMaterial.name == "ShipCoop cap");
            yield return Until(4, capped); var caps = capped(); Func<bool> stuck = () => Them != null && Them.Look.Shape.Parts.Any(p => p.Kind == SuitPart.Patch); yield return Until(4, stuck); var over = stuck(); yield return Shot("patched"); sSay("PATCHED by themselves: a cap on the stump " + caps + ", and it goes around its end " + over + Passed(caps && over));
        }

        static IEnumerator Hole()
        {
            yield return Fire(CuttingToolController.CutterMode.Scalpel, () => Them.Bone(Bones.Spine2).position, 5, "hole-burning"); yield return Until(1.5f, () => sTold.Any(w => w.Is == WoundKind.Hole)); yield return Shot("hole");
            sSay("HOLE in another player, by the stinger's trigger: half through after " + sHalf.ToString("F2") + " s, claimed after " + sTook.ToString("F2") + "; " + Hits + "; told " + Told + "; spots that are still hot " + sCoop.Burns.Spots.Count + "; glows drawn half-way " + sGlow + ": " + sDrawn
                + Passed(AllCounted && Hitting.Claimed == sClaimed + 1 && sTold.Any(w => w.Is == WoundKind.Hole) && Them != null && sHalf > 0 && sGlow > 0 && sDrawn.Contains("Chestplate") && sTook >= Dials.Cutters.Burn && sTook < Dials.Cutters.Burn + 1));
            // The plate is the outermost layer there: a glow on the cloth under it was drawn, and nobody saw it. There is nothing left to burn, so a beam that stays does no more to the trunk.
            // But whoever is hit presses a hand on the wound (docs\design\player-body.md), and a beam that stays goes through that hand. Only that one may get a hole, while it lies there: a hand reaches 0.2 m from its wrist, and the glove a little further.
            const float There = 0.25f; var hole = sTold.FirstOrDefault(w => w.Is == WoundKind.Hole); float left = 99, right = 99; Func<int, float> off = hand => hole.Is == WoundKind.Hole ? Vector3.Distance(Them.Bone(hand).position, Them.Bone(hole.Bone).TransformPoint(hole.At)) : 99;
            yield return Fire(CuttingToolController.CutterMode.Scalpel, () => { left = off(Bones.LeftHand); right = off(Bones.RightHand); return Them.Bone(Bones.Spine2).position; }, Dials.Cutters.Burn * 2.5f, "hole-stays");
            var again = Hitting.Claimed - sClaimed; yield return Until(1.5f, () => sTold.Count >= again); var onHand = sTold.Count == again && sTold.All(w => w.Is == WoundKind.Hole && (w.Bone == Bones.LeftHand && left < There || w.Bone == Bones.RightHand && right < There));
            sSay("THE SAME SPOT for " + sTook.ToString("F1") + " s more: " + Hits + "; told " + Told + "; the left wrist was " + left.ToString("F2") + " m from the hole and the right one " + right.ToString("F2") + Passed(Them != null && (again == 0 ? sHalf < 0 : AllCounted && onHand)));
        }

        static DeadBody Body(int player) => sCoop.Dead.All.LastOrDefault(d => !d.Limb && d.Player == player);

        // One swing makes two pieces and no thin slice between them (Wounds.Saw). What floated off them before the death belongs to their body from then on.
        static IEnumerator Two()
        {
            var loose = sCoop.Dead.All.Where(d => d.Limb && !d.Old && d.Player == sOther).Sum(d => d.Pieces.Count);
            yield return Fire(CuttingToolController.CutterMode.Cutter, () => Them == null ? Eyes.position + Eyes.forward : Them.Bone(Bones.Spine1).position, 4, "in-two-sawing");
            yield return Until(2, () => Body(sOther) != null); var gone = !sCoop.Visible().Contains(sOther); yield return Until(5, () => Body(sOther) != null && Body(sOther).Pieces.Count > 1 + loose); var dead = Body(sOther); yield return Shot("in-two");
            sSay("IN TWO: " + Hits + "; their body " + (dead == null ? "isn't there" : "in " + dead.Pieces.Count + " pieces, " + loose + " of them limbs that floated before, and cut again " + dead.Cuts + " times") + ", and they themselves are gone " + gone + Passed(AllCounted && dead != null && dead.Pieces.Count == 2 + loose && dead.Cuts == 0 && gone));
            yield return Until(14, () => sCoop.Visible().Contains(sOther) && Them != null && !Them.Lost(Bones.LeftFoot) && !Them.Lost(Bones.RightFoot)); var back = sCoop.Visible().Contains(sOther) && Them != null; var whole = back && !Them.Lost(Bones.LeftFoot) && !Them.Lost(Bones.RightFoot);
            yield return Shot("back"); sSay("THEY ARE BACK: seen " + back + ", with both feet " + whole + ", and their old body is still there " + (dead != null && sCoop.Dead.All.Contains(dead)) + Passed(whole && dead != null && sCoop.Dead.All.Contains(dead)));
        }

        static void Draw(EquipmentController.Equipment tool) { var tools = UnityEngine.Object.FindObjectOfType<EquipmentController>(); AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(tools, new object[] { tool }); }
        static EquipmentController.Equipment Held => UnityEngine.Object.FindObjectOfType<EquipmentController>().CurrentEquipment;

        // ---- What a stinger's beam pushes: docs\design\damage-and-death.md, D2 and D3

        // Of a whole piece, in m/s.
        static Vector3 Speed(LimpBody piece) { var sum = Vector3.zero; var mass = 0f; for (var i = 0; i < ShipCoop.Limbs.Count; i++) { var limb = piece.Limb(i); if (limb != null) { sum += limb.velocity * limb.mass; mass += limb.mass; } } return sum / mass; }
        static LimpBody With(DeadBody dead, int bone) => dead.Pieces.FirstOrDefault(p => p.Plan.Limb[bone] >= 0);
        // Until the game's physics has made a step: only then is a push in the speed. WaitForFixedUpdate doesn't wait for that here (docs\lessons.md).
        static IEnumerator Pushed() { for (var was = Time.fixedTime; Time.fixedTime == was; ) yield return null; }
        static string Cm(float speed) => (speed * 100).ToString("F1") + " cm/s";

        // A hole in the dead, by the one entry that this player's own stinger uses, from where they stand.
        static void Shoot(DeadBody dead, int bone) { var t = With(dead, bone).Figure.Bone(bone); sCoop.Dead.Ask(dead, new BodyCut { Is = CutKind.Hole, Bone = (byte)bone, At = Along(sCoop, bone), Way = BodyMeshes.P(Quaternion.Inverse(t.rotation) * Eyes.forward).Unit }); }

        static IEnumerator BodyShot()
        {
            var dead = Body(sOther); var shared = sCoop.SharedDead; if (dead == null) { sSay("BODY SHOT: there is none. RESULT FAIL"); yield break; }
            foreach (var bone in new[] { Bones.Spine2, Bones.LeftElbow })
            {
                var piece = With(dead, bone); if (piece == null) { sSay("BODY SHOT: no " + Bones.Names[bone] + ". RESULT FAIL"); continue; }
                var limb = piece.Limb(piece.Plan.Limb[bone]); var holes = dead.Holes; Vector3 before = Speed(piece), own = limb.velocity, way = Eyes.forward; Shoot(dead, bone);
                for (var end = Time.time + 3; dead.Holes == holes && Time.time < end; ) { before = Speed(piece); own = limb.velocity; yield return null; }
                yield return Pushed(); Vector3 all = Speed(piece) - before, one = limb.velocity - own; yield return Steps.Seconds(1); var later = Speed(piece) - before; var mover = shared.MoverOf(piece);
                sSay("BODY SHOT through its " + Bones.Names[bone] + ", moved by player " + mover + ": that limb gets " + Cm(one.magnitude) + ", the whole piece " + Cm(all.magnitude) + " along the beam " + Cm(Vector3.Dot(all, way)) + ", and a second later it has " + Cm(later.magnitude)
                    + Passed(dead.Holes == holes + 1 && mover == sCoop.Me && Vector3.Dot(one, way) > 0.05f && one.magnitude < Dials.Wounds.PushMost * 1.1f + 0.3f && Vector3.Dot(all, way) > 0.02f && all.magnitude < 0.3f));
            }

            // The other player carries it up and leaves it there. This player's stinger goes through it from close by: it is still the other one's.
            var held = With(dead, Bones.Spine2); if (held == null) yield break; var from = sMe.transform.position; HazardTest.Order(sCoop, 21, held.Middle(), 0); yield return Until(5, () => shared.MoverOf(held) == sOther); var theirs = shared.MoverOf(held) == sOther; yield return Steps.Seconds(6);
            sMe.transform.position += held.Middle() + (sMe.worldCenterOfMass - held.Middle()).normalized * 1.4f - sMe.worldCenterOfMass; sMe.velocity = Vector3.zero; yield return Steps.Seconds(0.5f);
            int had = shared.Taken, open = dead.Holes; var lay = held.Middle(); var near = Vector3.Distance(sMe.worldCenterOfMass, lay); Shoot(dead, Bones.Spine2); yield return Until(3, () => dead.Holes > open); yield return Steps.Seconds(1);
            sSay("BODY SHOT that another player moves, from " + near.ToString("F1") + " m: theirs before " + theirs + ", after it moved by player " + shared.MoverOf(held) + ", taken over " + (shared.Taken - had) + " times, went " + Vector3.Distance(lay, held.Middle()).ToString("F3") + " m"
                + Passed(theirs && near < 1.5f && dead.Holes == open + 1 && shared.MoverOf(held) == sOther && shared.Taken == had)); sMe.transform.position = from; sMe.velocity = Vector3.zero;
        }

        // "shoot" and "head" in the chat: the stand-in comes, shows its cutter, and claims it. Until then this player stands still.
        static IEnumerator Shoots(string word, int bone, Func<bool> hit)
        {
            sWarned = sLeft = -1; sHottest = 0; yield return Until(10, () => Hitting.SafeLeft <= 0); HandPlay.Lies(sCoop, bone); sCoop.Session.Send(Msg.Chat, new Chat { Text = word }.ToBytes());
            for (var end = Time.realtimeSinceStartup + 14; !hit() && Time.realtimeSinceStartup < end; )
            {
                sMe.velocity = sMe.angularVelocity = Vector3.zero; if (HeatWarning.Now.Shows && sWarned < 0) sWarned = Time.time;
                var was = sHottest; sHottest = Mathf.Max(sHottest, HeatWarning.Now.Heat); if (was < 0.5f && sHottest >= 0.5f) ScreenCapture.CaptureScreenshot(Path.Combine(sFolder, "bodies-living-own-heated-" + word + ".png")); yield return null;
            }
            if (sWarned >= 0) sLeft = Time.time - sWarned;
        }

        // From the first warning until the hole, in seconds: the time to get away.
        static float sWarned, sLeft, sHottest;
        static string Warned => "warned " + sLeft.ToString("F2") + " s before, up to " + (sHottest * 100).ToString("F0") + "%";
        static bool InTime => sLeft > Dials.Cutters.Burn * 0.5f && sLeft < Dials.Cutters.Burn + 0.6f && sHottest > 0.7f;

        static IEnumerator OwnShot()
        {
            int stings = Harm.Stings, puffs = Gusts.Blown; var pushed = Gusts.Pushed; const int Arm = OwnArm; yield return Shoots("shoot", Arm, () => Harm.Stings > stings); var way = sCoop.Own.Body.Bone(Arm).rotation * -BodyMeshes.V(HandPlay.Ahead(sCoop, Arm)); var from = sMe.position; float at = Time.time, lasts = Dials.Wounds.AirLasts;
            yield return Pushed(); var first = sMe.velocity; var said = "";
            // The air takes them along the beam for many metres, and the game holds back whoever has something heavy close ahead. So they fly beside that, where nothing is.
            var home = from; var free = Free(from, way.normalized); if (free.HasValue) { from = free.Value; sMe.transform.position = from; } sHeld = 0; sAhead = null;
            sBeam = way.normalized; sBlown = Vector3.zero; sGave = Gusts.Pushed; sSwung = 0;
            for (var i = 1; i <= 4; i++) { yield return Flies(from, Time.time + 0.25f); said += (i > 1 ? ", " : "") + Cm(sMe.velocity.magnitude); }
            sSay("OWN HOLE: " + Warned + Passed(InTime)); sSay("OWN HOLE: hits " + (Harm.Stings - stings) + ", this player gets " + Cm(first.magnitude) + " of " + Cm(Dials.Wounds.Nudge) + ", " + Vector3.Angle(first, way).ToString("F0") + "\u00b0 off the beam; after each quarter of a second " + said + "; moved " + (Vector3.Distance(from, sMe.position) * 100).ToString("F1") + " cm in that second; the clip that plays: " + (sCoop.Own.Body.Clips.Added ?? "none")
                + Passed(Harm.Stings == stings + 1 && first.magnitude > Dials.Wounds.Nudge * 0.7f && first.magnitude < Dials.Wounds.Nudge * 1.2f + 0.06f && Vector3.Angle(first, way) < 20));
            var spin = sMe.angularVelocity; var strong = Gusts.Blown - puffs; var seen = Gusts.Seen(LynxCameraController.MainCamera); yield return Shot("own-air-first"); yield return Flies(from, at + lasts * 0.6f); var thin = Gusts.Blown; var since = Time.time; yield return Flies(from, at + lasts * 0.9f); var each = (Gusts.Blown - thin) / (Time.time - since); yield return Shot("own-air");
            sSay("OWN AIR: " + strong + " puffs in the first second, and of those near by then this player sees " + seen + "; " + each.ToString("F1") + " in each from " + (since - at).ToString("F1") + " s on; breath " + Dying.Now.Breathless.ToString("F2") + ", near death " + Dying.Now.Near.ToString("F2") + ", visor " + (OwnVisor.Broken ? "broken" : "whole") + Passed(strong > 30 && each > 3 && each < 27 && Dying.Now.Breathless < 0.05f && Dying.Now.Near == 0 && !OwnVisor.Broken));
            yield return Flies(from, at + lasts + 0.5f); var late = Gusts.Blown; var blown = first + sBlown; float push = Gusts.Pushed - pushed, ended = Vector3.Dot(sMe.velocity, blown.normalized), aside = Vector3.ProjectOnPlane(sMe.velocity, blown.normalized).magnitude, along = Vector3.Dot(sMe.velocity, sBeam), turned = (sMe.angularVelocity - spin).magnitude; yield return Flies(from, Time.time + 1); late = Gusts.Blown - late;
            // The game slows down whoever hasn't used their thrusters for some seconds, until they are slow enough for it. This player hasn't since long before the hole, and the air counts as thrusters: so it begins some seconds after the last of it.
            var game = UnityEngine.Object.FindObjectOfType<PlayerMotion>(); float slow = new Private<PlayerMotion, float>("m_MinVelocity").Of(game), brakes = new Private<PlayerMotion, float>("m_AutoBrakingForce").Of(game), waits = new Private<PlayerMotion, float>("m_AutoBreakDelay").Of(game);
            float hole = Dials.Wounds.AirHole * lasts * 3 / 7, ends = blown.magnitude;
            yield return Flies(from, at + lasts + waits - 0.3f); var kept = sMe.velocity.magnitude; yield return Flies(from, at + lasts + waits + 1.5f); float braked = sMe.velocity.magnitude, should = brakes > 0 ? Mathf.Max(slow, kept - 1.5f * brakes) : kept;
            sSay("OWN PUSH by the air: " + push.ToString("F2") + " m/s given of " + hole.ToString("F2") + "; at the end " + ended.ToString("F2") + " m/s the way the hole pushed, of " + ends.ToString("F2") + ", and " + aside.ToString("F2") + " aside of that; the hole turned by up to " + sSwung.ToString("F0") + "\u00b0 with its arm, so along the beam it is " + along.ToString("F2") + "; turning " + turned.ToString("F2") + " rad/s more; puffs after the end " + late + "; " + (free.HasValue ? "flown " + Vector3.Distance(home, from).ToString("F0") + " m from there, where nothing was ahead" : "no free place was found near there") + ", and the game held them back in " + sHeld + " frames" + (sHeld == 0 ? "" : ", first because of " + sAhead)
                + Passed(Mathf.Abs(push - hole) < 0.1f * hole && Mathf.Abs(ended - ends) < 0.1f * ends && aside < 0.3f && turned < 0.05f && late == 0));
            sSay("OWN PUSH and the game's brake: " + kept.ToString("F2") + " m/s until the brake may begin, " + waits.ToString("F1") + " s after the air is gone, and 1.5 s later " + braked.ToString("F2") + " of " + should.ToString("F2") + ", as it takes " + brakes.ToString("F2") + " m/s\u00b2 down to " + slow.ToString("F2")
                + Passed(kept > slow * 1.2f && Mathf.Abs(kept - ended) < 0.1f * kept && Mathf.Abs(braked - should) < 0.3f));
            sMe.transform.position = home;
            sSay("OWN BREATH: gone " + Dying.Now.Breathless.ToString("F2") + ", " + (Time.time - at - lasts).ToString("F1") + " s after the last of the air, and not while it leaked" + Passed(Dying.Now.Breathless > 0.5f));
        }

        // Until that time of the game's, and never far from there: the air alone takes this player about 50 m. Being put back changes nothing of how fast they are.
        static IEnumerator Flies(Vector3 from, float until)
        {
            var game = UnityEngine.Object.FindObjectOfType<PlayerMotion>(); var ahead = new Private<PlayerMotion, bool>("mSquishyCollideActivated"); var layers = new Private<PlayerMotion, LayerMask>("m_SquishyCollideLayerMask");   // the game looks along their way, 0.75 m ahead
            while (Time.time < until)
            {
                yield return null; var goes = sCoop.Own.Body.Bone(OwnArm).rotation * -BodyMeshes.V(HandPlay.Ahead(sCoop, OwnArm)).normalized; sBlown += goes * (Gusts.Pushed - sGave); sGave = Gusts.Pushed; sSwung = Mathf.Max(sSwung, Vector3.Angle(goes, sBeam));
                if (ahead.Of(game))
                {
                    sHeld++; if (sAhead == null) sAhead = !Physics.Raycast(sMe.position, sMe.velocity, out var hit, 1, layers.Of(game), QueryTriggerInteraction.Ignore) ? "something that is gone by now" : hit.rigidbody == null ? hit.collider.name + ", which is fixed" : hit.rigidbody.name + ", " + hit.rigidbody.mass.ToString("F0") + " kg";
                }
                if (Vector3.Distance(sMe.position, from) > 3) sMe.transform.position = from;
            }
        }
        static int sHeld; static string sAhead;   // frames in which the game held this player back, and what was ahead in the first of them
        // The air pushes away from where the hole points at that moment, and that isn't the beam's way for long: an arm that was hit goes in front of the chest for some 6 s (Presses.InFront), and the hole with it. So each frame's push is added up the way the hole pointed then.
        const int OwnArm = Bones.LeftShoulder; static Vector3 sBeam, sBlown; static float sGave, sSwung;   // the beam's way; what the air should have given since the hit, in m/s; Gusts.Pushed when that was last looked at; and how far the hole has turned at most, in degrees

        // The nearest place beside that one from where nothing stands or floats within a metre of the next 5 m that way.
        static Vector3? Free(Vector3 from, Vector3 way)
        {
            var turned = Quaternion.LookRotation(way);
            for (var far = 4; far <= 20; far += 4) foreach (var aside in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right })
            {
                var place = from + turned * aside * far; if (!Physics.CheckCapsule(place, place + way * 5, 1, Physics.AllLayers, QueryTriggerInteraction.Ignore)) return place;
            }
            return null;
        }

        static IEnumerator Head()
        {
            var deaths = ShortDeath.Deaths; yield return Shoots("head", Bones.Head, () => ShortDeath.Deaths > deaths); var at = Time.time; yield return Until(1, () => sCoop.Dead.Watching); yield return Pushed(); var body = Body(sCoop.Own.Player); var died = ShortDeath.Deaths > deaths; var glass = OwnVisor.Broken;
            var speed = body == null ? 0 : Speed(body.Pieces[0]).magnitude; var alone = 99f; float head = 0, along = 0;
            // The beam pushes the head, and that one takes the rest along. The whole body gets so little (at most 7 cm/s) that whatever it touches changes it: 3 to 8 so far.
            if (body != null)
            {
                var piece = body.Pieces[0]; var way = piece.Figure.Bone(Bones.Head).rotation * -BodyMeshes.V(HandPlay.Ahead(sCoop, Bones.Head)).normalized; head = Vector3.Dot(piece.Limb(ShipCoop.Limbs.Head).velocity, way); along = Vector3.Dot(Speed(piece), way);
                foreach (var other in sCoop.Dead.All) if (other != body) foreach (var one in other.Pieces) alone = Mathf.Min(alone, Vector3.Distance(one.Middle(), piece.Middle()));
            }
            sSay("OWN HEAD: " + Warned + "; " + (Time.time - at).ToString("F3") + " s later the head has " + Cm(head) + " along the beam, the whole body " + Cm(speed) + ", " + Cm(along) + " of it along the beam; the nearest other body is " + alone.ToString("F1") + " m away"
                + Passed(died && InTime && head > 0.15f && along > 0.01f && speed < 0.15f + Dials.Wounds.AirHole * (Time.time - at + 0.1f)));
            if (body != null)
            {
                var piece = body.Pieces[0]; Vector3 before = Speed(piece); var since = Time.time; yield return Steps.Seconds(1); var gained = (Speed(piece) - before).magnitude; var spin = piece.Limb(ShipCoop.Limbs.Chest).angularVelocity.magnitude;
                sSay("OWN BODY, pushed by its air: " + Cm(gained) + " more in " + (Time.time - since).ToString("F1") + " s, turning " + spin.ToString("F2") + " rad/s" + Passed(gained > Dials.Wounds.AirHole * 0.4f && gained < Dials.Wounds.AirHole * 1.5f && spin > 0.05f));
            }
            yield return Back("SHOT IN THE HEAD", died, "own-head");
            sSay("OWN VISOR: broke with a shot in the face " + glass + ", whole in the next life " + !OwnVisor.Broken + Passed(glass && !OwnVisor.Broken));
        }

        // It takes this player's tool arm. In Free Play no kit helps, so that is a death after some seconds.
        static IEnumerator Arm()
        {
            yield return Until(10, () => Hitting.SafeLeft <= 0); Draw(EquipmentController.Equipment.CuttingTool); yield return Steps.Seconds(1); var had = Held; int deaths = ShortDeath.Deaths, cuts = Harm.Cuts;
            var me = sCoop.Own.Player; Order(15, Bones.RightElbow); yield return Until(8, () => Harm.Cuts > cuts); var at = Time.time; yield return Steps.Seconds(1.5f); yield return Until(4, () => Limbs(me) > 0);   // it is cut on a second thread too
            var off = sCoop.Own.Body != null && sCoop.Own.Body.Lost(Bones.RightHand); var holds = Held; Draw(EquipmentController.Equipment.GrappleHook); yield return Steps.Seconds(0.3f); var drawn = Held; var loose = Limbs(me); var seen = Gusts.Seen(LynxCameraController.MainCamera); yield return Shot("own-stump");
            sSay("OWN TOOL ARM: lost " + OwnWounds.Mine.Lost(OpenWounds.ToolArm) + ", seen " + off + ", limbs that float " + loose + ", tool " + had + " then " + holds + ", and after drawing another " + drawn + "; of the air at the stump this player sees " + seen + " puffs" +
                Passed(OwnWounds.Mine.Lost(OpenWounds.ToolArm) && off && loose == 1 && had == EquipmentController.Equipment.CuttingTool && holds == EquipmentController.Equipment.None && drawn == EquipmentController.Equipment.None));
            yield return Until(Dials.FreePlay.Limb + 3, () => ShortDeath.Deaths > deaths); var took = Time.time - at; yield return Back("BLED OUT after " + took.ToString("F1") + " s", ShortDeath.Deaths > deaths && Mathf.Abs(took - Dials.FreePlay.Limb) < 1.5f, "bled-out");
        }

        static IEnumerator Dead()
        {
            yield return Until(10, () => Hitting.SafeLeft <= 0); var deaths = ShortDeath.Deaths; Order(18, Bones.Spine2); yield return Until(8, () => ShortDeath.Deaths > deaths);
            yield return Back("CUT IN TWO by another player", ShortDeath.Deaths > deaths, "own-in-two", 2);
        }

        static void Go(GameSession.GameState state) { Main.EventSystem.Post(TriggerGameStateChangeEvent.GetEvent(state, false, GameSession.GameState.None)); }

        // Hit in the pause menu, and at a message window without the game's focus: it counts at once, as anywhere else (the owner, 2026-12-25: no PC's window decides what happens in the game). They lie there, are back at the start after the
        // usual time, and find it so when they leave the menu, however long that takes. One body, told of once and never taken back.
        static IEnumerator Away(GameSession.GameState state, string name, float stays)
        {
            yield return Until(10, () => Hitting.SafeLeft <= 0); var deaths = ShortDeath.Deaths; Harm.TestFocus = false; Go(state); yield return Until(2, () => GameSession.CurrentGameState == state); var there = GameSession.CurrentGameState;
            int me = sCoop.Own.Player, had = Whole(me), backs = sCoop.SharedDead.Backs, told = 0; Action<DeadBody, Death> hears = (dead, death) => told++; sCoop.Dead.Fell += hears; var from = sMe.position;
            Order(18, Bones.Spine2); yield return Until(8, () => ShortDeath.Deaths > deaths); var died = ShortDeath.Deaths > deaths; var meanwhile = GameSession.CurrentGameState; yield return Until(1, () => sCoop.Dead.Watching); var body = Body(me); bool lies = sCoop.Dead.Watching && body != null, kept = body != null;
            yield return Shot("own-" + name + "-lies"); for (var end = Time.realtimeSinceStartup + stays; Time.realtimeSinceStartup < end; ) { yield return null; kept &= Body(me) == body && Whole(me) <= had + 1; }
            bool back = !ShortDeath.Now && !sCoop.Dead.Watching && Injury.Living(); var away = Vector3.Distance(from, sMe.position); var still = GameSession.CurrentGameState;
            Go(GameSession.GameState.Gameplay); yield return Steps.Seconds(2); sCoop.Dead.Fell -= hears; Harm.TestFocus = null; var once = ShortDeath.Deaths == deaths + 1; var same = Body(me) == body && Whole(me) <= had + 1; Draw(EquipmentController.Equipment.CuttingTool); yield return Steps.Seconds(0.8f);
            sSay("ONE BODY, hit in the " + name + ": there at once " + lies + " and all the time " + kept + ", the others told of it " + told + " time(s) and that it was none " + (sCoop.SharedDead.Backs - backs) + " time(s), the same one back in the game " + same + Passed(lies && kept && told == 1 && same));
            sSay("HIT IN THE " + name.ToUpperInvariant() + ": state " + there + ", dead at once " + died + " in state " + meanwhile + "; after " + stays + " s there back " + back + ", " + away.ToString("F1") + " m from there, in state " + still + "; no second death on leaving it " + once + Passed(there == state && died && meanwhile == state && back && still == state && once));
        }

        // Hit in the shop: it counts at once, the shop closes on it, and one body is left. A ship without a kiosk only gets the state that goes with it.
        static IEnumerator Shop()
        {
            yield return Until(10, () => Hitting.SafeLeft <= 0); int me = sCoop.Own.Player, had = Whole(me), backs = sCoop.SharedDead.Backs, deaths = ShortDeath.Deaths, told = 0; Action<DeadBody, Death> hears = (dead, death) => told++; sCoop.Dead.Fell += hears;
            Harm.TestFocus = true; var shop = Resources.FindObjectsOfTypeAll<VendingMachineUIController>().FirstOrDefault(s => s.gameObject.scene.IsValid() && s.isActiveAndEnabled); if (shop != null) shop.Activate();
            yield return Until(1, () => GameSession.CurrentGameState == GameSession.GameState.NIS); if (GameSession.CurrentGameState != GameSession.GameState.NIS) Go(GameSession.GameState.NIS); yield return Until(1, () => GameSession.CurrentGameState == GameSession.GameState.NIS);
            var there = GameSession.CurrentGameState; yield return Shot("own-shop"); Order(18, Bones.Spine2); yield return Until(8, () => ShortDeath.Deaths > deaths); var died = ShortDeath.Deaths > deaths;
            yield return Until(1, () => GameSession.CurrentGameState == GameSession.GameState.Gameplay); var closed = shop == null || !shop.IsVendingMachineUIControllerActive; var after = GameSession.CurrentGameState;
            yield return Back("CUT IN TWO in the shop", died, "own-shop-dead", 2); yield return Steps.Seconds(1); sCoop.Dead.Fell -= hears; Harm.TestFocus = null;
            sSay("HIT IN THE SHOP: a kiosk here " + (shop != null) + ", state " + there + ", dead at once " + died + ", the shop closed " + closed + ", state then " + after + "; bodies " + had + " then " + Whole(me) + ", told of it " + told + " time(s), taken back " + (sCoop.SharedDead.Backs - backs) +
                Passed(there == GameSession.GameState.NIS && died && closed && after == GameSession.GameState.Gameplay && told == 1 && Whole(me) <= had + 1));
        }

        // The short death: seen from one's own limp body, and after it whole and with both hands.
        static IEnumerator Back(string what, bool died, string picture, int pieces = 1)
        {
            // A cut shows when the second thread has made it: after 0.2 to 0.4 s, and once after more than 1 s, with a full check beside the game (26 December). Whoever died has to see it, so it may come for as long as they look out of that body.
            var start = Time.realtimeSinceStartup; yield return Until(1, () => sCoop.Dead.Watching); var body = Body(sCoop.Own.Player); yield return Until(Dials.FreePlay.View, () => !sCoop.Dead.Watching || body == null || body.Pieces.Count >= pieces);
            var took = Time.realtimeSinceStartup - start; var there = body == null ? 0 : body.Pieces.Count; yield return Steps.Seconds(Mathf.Max(0, 1 - took)); var watching = sCoop.Dead.Watching; var from = sMe.position; yield return Shot(picture);
            yield return Until(Dials.FreePlay.View + 4, () => !ShortDeath.Now && !sCoop.Dead.Watching); yield return Steps.Seconds(1.5f);
            Draw(EquipmentController.Equipment.CuttingTool); yield return Steps.Seconds(0.8f); var own = sCoop.Own.Body; var whole = own != null && !own.Lost(Bones.RightHand) && !OwnWounds.Mine.Lost(OpenWounds.ToolArm); var holds = Held; yield return Shot(picture + "-back");
            sSay(what + ": died " + died + ", watched it from their body " + watching + ", which is in " + there + " pieces after " + took.ToString("F2") + " s; back " + (!ShortDeath.Now && !sCoop.Dead.Watching) + ", " + Vector3.Distance(from, sMe.position).ToString("F1") + " m from there, whole " + whole + ", tool " + holds + ", alive " + Injury.Living() +
                Passed(died && watching && there >= pieces && !ShortDeath.Now && !sCoop.Dead.Watching && whole && holds == EquipmentController.Equipment.CuttingTool && Injury.Living()));
        }
    }
}
