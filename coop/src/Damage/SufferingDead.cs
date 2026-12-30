// The dead: flames that burn on for a while, smoke, limbs that twitch, and the broken helmet (Core\AfterDeath.cs says for how long). Each PC does this by itself, from what it saw on them last.
// Looks and sounds, but for the twitching: only the PC that says where a body is moves its limbs, and the others get that with the news of the body.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ShipCoop
{
    static partial class Suffering
    {
        const double Asks = 0.1;               // seconds between two looks at this player while nobody else is here, as no positions go out then
        const float Quick = 40;                // radians a second: how fast a joint swings to where a cramp pulls it. It is there after less than a tenth of a second, and trembling comes through by half

        struct Last { public PlayerState Is; public double At; }
        static readonly Last[] sLast = new Last[Session.MaxPlayers];
        static readonly List<OnDead> sDead = new List<OnDead>();
        static int sLooked; static double sAsk;

        public static int Twitched, Kept;      // for tests. Kept: how often something went over from a player to their body

        sealed class OnDead
        {
            public DeadBody Of; public AfterDeath Goes; public double Since;
            public Around Shown; public bool Stopped; public BodyDots Dots; public LimpPlan DotsOf;
            public Smoulder Smoke; public VisorLook Glass; public GameObject Source; public SuitAir Air; public Gust[] Jets; public readonly Cramp[] Cramps = new Cramp[Limbs.Count];

            public void Remove()
            {
                foreach (var cramp in Cramps) cramp?.Ends();
                Shown?.Remove(); Smoke?.Remove(); Glass?.Remove();
                if (Source != null) { AkSoundEngine.StopAll(Source); UnityEngine.Object.Destroy(Source); }
            }
        }

        // Smoke that comes off a burnt suit, wherever its pieces are. There is no up in space, so it spreads to all sides. Grey and not dark: nearly black, nobody saw anything of it in run 260, not even before the bright floor.
        sealed class Smoulder
        {
            const float PerSecond = 16, Speed = 0.25f;
            readonly ParticleSystem mSmoke; float mDue;

            public Smoulder(Material smoke)
            {
                var holder = new GameObject("ShipCoop smoke") { hideFlags = HideFlags.DontSave }; UnityEngine.Object.DontDestroyOnLoad(holder);
                mSmoke = holder.AddComponent<ParticleSystem>(); mSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = mSmoke.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 80; main.playOnAwake = false; main.loop = true;
                var emission = mSmoke.emission; emission.enabled = false; var shape = mSmoke.shape; shape.enabled = false;
                var grow = mSmoke.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.25f, 1, 1));
                var fade = mSmoke.colorOverLifetime; fade.enabled = true; var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0, 1) }); fade.color = gradient;
                var draw = holder.GetComponent<ParticleSystemRenderer>(); draw.sharedMaterial = smoke; draw.renderMode = ParticleSystemRenderMode.Billboard; draw.shadowCastingMode = ShadowCastingMode.Off; draw.receiveShadows = false;
                mSmoke.Play();
            }

            public void Step(DeadBody dead, float thick)
            {
                mDue += Time.deltaTime * PerSecond * thick;
                for (; mDue >= 1; mDue--)
                {
                    var all = 0; foreach (var piece in dead.Pieces) all += piece.Plan.Hulls.Count;
                    var pick = UnityEngine.Random.Range(0, all); if (all == 0) return;
                    foreach (var piece in dead.Pieces) { var hulls = piece.Plan.Hulls; if (pick >= hulls.Count) { pick -= hulls.Count; continue; } Puff(dead, piece, hulls[pick], thick); break; }
                }
            }

            void Puff(DeadBody dead, LimpBody piece, LimpHull hull, float thick)
            {
                var limb = piece.Limb(hull.Limb); if (limb == null || (dead.Watched && hull.Bone == Bones.Head)) return;   // whoever looks out of that head wouldn't see anything else
                piece.Stands(hull, out var from, out var to); var way = UnityEngine.Random.onUnitSphere;
                var at = Vector3.Lerp(BodyMeshes.V(from), BodyMeshes.V(to), UnityEngine.Random.value) + way * hull.Radius;
                mSmoke.Emit(new ParticleSystem.EmitParams
                {
                    position = at, velocity = limb.velocity + way * Speed, startLifetime = UnityEngine.Random.Range(1.8f, 3), startSize = UnityEngine.Random.Range(0.3f, 0.55f),
                    startColor = new Color(0.45f, 0.43f, 0.41f, 0.3f + 0.4f * thick), rotation = UnityEngine.Random.Range(0, 360f)
                }, 1);
            }

            public void Remove() { if (mSmoke != null) UnityEngine.Object.Destroy(mSmoke.gameObject); }
        }

        // Whoever is alive was last seen like this.
        static void Remember(int player, PlayerState state) { if (!state.Dead && player >= 0 && player < sLast.Length) sLast[player] = new Last { Is = state, At = Time.timeAsDouble }; }

        // What was on a player just now, while they still lived.
        public static Element WasOn(int player) => player < 0 || player >= sLast.Length || Time.timeAsDouble - sLast[player].At > AfterDeath.Fresh ? Element.None : sLast[player].Is.Element;

        // In every frame, after those who died in it have fallen.
        public static void OfTheDead()
        {
            if (sFuse.Blown) { if (sDead.Count > 0) Bury(); return; }
            try
            {
                var now = Time.timeAsDouble;
                if (Coop.Session == null && Coop.InShipNow && now >= sAsk) { sAsk = now + Asks; Mine(out _); }
                var all = Coop.Dead.All; if (all.Count == 0 && sDead.Count == 0) return; var newest = sLooked;
                // Again: it was here before this player came. What was last seen on that player is from their life after it.
                foreach (var dead in all)
                {
                    if (dead.Number <= sLooked) continue; newest = Math.Max(newest, dead.Number); if (dead.Limb || dead.Again || dead.Player < 0 || dead.Player >= sLast.Length) continue;
                    var last = sLast[dead.Player]; if (dead.Crushed != null && Array.Exists(dead.Crushed, m => Crush.Glass(Coop.Kit.Body, m))) { last.Is.Visor = HelmetState.Whole; last.Is.Fog = false; }   // the glass itself has broken and gone in with the helmet. What we lay on one that still stands would hang above it
                    sLast[dead.Player] = new Last { At = double.MinValue };
                    var one = new OnDead { Of = dead, Goes = new AfterDeath(last.Is, now - last.At, dead.Number, dead.Charred), Since = now }; if (dead.Crushed != null) Bursts(one); if (one.Goes.Was.Packed != 0 || one.Goes.Smokes || one.Air != null) sDead.Add(one);
                }
                sLooked = newest;
                for (var i = sDead.Count - 1; i >= 0; i--) if (all.Contains(sDead[i].Of)) Step(sDead[i], now - sDead[i].Since); else { var gone = sDead[i]; sDead.RemoveAt(i); gone.Remove(); }
            }
            catch (Exception e) { Coop.Blew(sFuse, e); Bury(); }
        }

        static void Step(OnDead one, double since)
        {
            LimpBody whole = null, head = null;
            foreach (var piece in one.Of.Pieces) { if (piece.HasHead) head = piece; if (Has(piece, Bones.Spine2) && Has(piece, Bones.Pelvis)) whole = piece; }

            // Around the body as long as chest and hips hold together. The halves of a cut only smoke.
            var burns = whole != null && one.Goes.Shows(since);
            var middle = whole?.Figure.Bone(Bones.Spine2);
            if (burns && one.Shown == null && !one.Stopped)
            {
                one.Shown = Taken(one.Of.Player, one.Goes.Was.Element); var graph = one.Shown == null ? Graph(one.Goes.Was.Element) : null; if (graph != null) one.Shown = new Around(one.Goes.Was.Element, graph, middle);
                if (one.Shown != null) Sound(ref one.Source, middle, sHums[one.Shown.Of]);
            }
            if (one.Shown != null)
            {
                if (!burns && !one.Stopped) { one.Stopped = true; one.Shown.Stop(); if (one.Source != null) Sound(ref one.Source, one.Source.transform, sHums[one.Shown.Of] + "_stop"); }
                if (whole != null)
                {
                    if (one.Dots == null || one.DotsOf != whole.Plan) { one.Dots = new BodyDots(whole.Plan, Dots, 1); one.DotsOf = whole.Plan; }   // it has lost a limb
                    one.Shown.Follows(middle, whole.Figure, middle, one.Dots, one.Of.Watched); if (one.Source != null) one.Source.transform.position = middle.position;
                }
                if (one.Stopped && one.Shown.Over) { one.Shown.Remove(); one.Shown = null; }
            }

            var thick = one.Goes.Smoke(since); if (thick > 0 && (one.Smoke != null || Smoky() != null)) (one.Smoke ??= new Smoulder(Smoky())).Step(one.Of, thick);

            if (one.Goes.Pulls.Count > 0) Twitch(one, since);
            if (one.Air != null && one.Air.Left > 0) Leaks(one);

            // What was wrong with the helmet stays so. Whoever looks out of it sees it once they are back.
            if (one.Glass != null && (head == null || one.Of.Watched || !one.Glass.IsOn(head.Figure.Bone(Bones.Head)))) { one.Glass.Remove(); one.Glass = null; }
            if (head == null || one.Of.Watched || (one.Goes.Was.Visor == HelmetState.Whole && !one.Goes.Was.Fog)) return;
            var on = head.Figure.Bone(Bones.Head); VisorLook.Prepare(Coop.Kit); one.Glass ??= Taken(one.Of.Player, on) ?? new VisorLook(on); one.Glass.Step(one.Goes.Was.Visor, one.Goes.Was.Fog);
        }

        // A place where one of two things met them, as it is now. False when nothing is left there.
        static bool Stands(DeadBody dead, Met met, out Vector3 place, out Vector3 way, out Vector3 moving)
        {
            place = way = moving = Vector3.zero; var piece = Coop.Dead.With(dead, met.Bone, met.At); var on = piece?.Figure.Bone(met.Bone); if (on == null) return false;
            place = on.position + on.rotation * BodyMeshes.V(met.At); way = on.rotation * -BodyMeshes.V(met.Way.Unit); var limb = piece.Limb(piece.Plan.Limb[met.Bone]); if (limb != null) moving = limb.GetPointVelocity(place); return true;
        }

        // The moment in which somebody was crushed: bits of the suit, and of the visor if that was met, more of them the harder it was. Blood, which goes to all sides between the two things, only as the gore level has it.
        static void Bursts(OnDead one)
        {
            var dead = one.Of; var seed = (uint)dead.Number * 7919 + 5; var glass = false; one.Air = new SuitAir(); one.Jets = new Gust[Math.Min(2, dead.Crushed.Length)]; var much = 0.4f + 0.6f * dead.Hard;   // the first two places are the two sides: air, cloth and blood come out there, once each
            for (var i = 0; i < dead.Crushed.Length; i++)
            {
                if (i < one.Jets.Length) one.Jets[i] = new Gust(); if (!Stands(dead, dead.Crushed[i], out var place, out var way, out var moving)) continue; var air = AirAt.Is(place);
                if (i < one.Jets.Length) OurBlood.Make(Spill.Shreds, place, way, much, air, seed + (uint)i, moving, dead.Player); if (i == 0) OurBlood.Make(Spill.Crushed, place, way, much, air, seed + 2, moving);
                if (glass || dead.Watched || !Crush.Glass(Coop.Kit.Body, dead.Crushed[i])) continue; glass = true;
                var on = Coop.Dead.With(dead, dead.Crushed[i].Bone, dead.Crushed[i].At).Figure.Bone(Bones.Head); OurBlood.Make(Spill.Glass, on.TransformPoint(Visor), on.forward, dead.Hard, air, seed + 3, moving, dead.Player);
            }
        }

        // What air the suit had shoots out where it is broken, for a few seconds.
        static void Leaks(OnDead one)
        {
            one.Air.Step(Time.deltaTime, Dials.Deaths.CrushAir);
            for (var i = 0; i < one.Jets.Length; i++)
            {
                if (!Stands(one.Of, one.Of.Crushed[i], out var place, out var way, out var moving)) continue;
                var jet = one.Jets[i]; jet.Step(one.Air, AirAt.Is(place), Gust.Behind); if (jet.Now <= 0) continue; Gusts.Escapes(jet, place, way, moving); OurSounds.KeepHiss(0xC0000000 + (uint)one.Of.Number * 2 + (uint)i, place, false, jet.Now);
            }
        }

        static bool Has(LimpBody piece, int bone) { var limb = piece.Plan.Limb[bone]; return limb >= 0 && piece.Limb(limb) != null; }

        // The tools of the others bring this material along, but alone nobody loads those.
        static AsyncOperationHandle<Material>? sSmoky;
        internal static Material Smoky()
        {
            if (Coop.Gear.Smoke != null) return Coop.Gear.Smoke;
            var load = sSmoky ??= Addressables.LoadAssetAsync<Material>(Gear.SmokeKey); return load.IsDone && load.Status == AsyncOperationStatus.Succeeded ? load.Result : null;
        }

        // The flames that were around them a moment ago go over to the body, so they don't begin anew.
        static Around Taken(int player, Element of)
        {
            var one = sAll[player]; if (one == null || one.Now == null || one.Now.Of != of) return null;
            var its = one.Now; one.Now = null; Kept++; return its;
        }

        // The same for what is on their visor, as the body has the figure that they had.
        static VisorLook Taken(int player, Transform head)
        {
            var one = sAll[player]; if (one == null || one.Glass == null || !one.Glass.IsOn(head)) return null;
            var its = one.Glass; one.Glass = null; Kept++; return its;
        }

        // The muscles at one joint, while they pull. The joint itself does it, with a strong spring towards another angle. What works inside a joint moves both of its limbs, and gives the whole body no speed and no spin.
        sealed class Cramp
        {
            public readonly int Pull; readonly LimpBody mPiece; readonly int mLimb; readonly ConfigurableJoint mJoint;

            public Cramp(LimpBody piece, int limb, int pull)
            {
                Pull = pull; mPiece = piece; mLimb = limb; mJoint = piece.Joint(limb);
                var heavy = piece.Heavy(limb);
                mJoint.slerpDrive = new JointDrive { positionSpring = heavy * Quick * Quick, positionDamper = heavy * Quick * 1.6f, maximumForce = float.MaxValue };
                piece.Stir(); Twitched++;
            }

            public void Goes(P3 to) { if (mJoint != null) mJoint.targetRotation = LimpBody.Aims(to); }

            // Limp again, with the suit's own spring, or as what it has become meanwhile holds it.
            public void Ends() { if (mJoint != null) mPiece.Rests(mLimb); }   // null: cut off
        }

        static void Twitch(OnDead one, double since)
        {
            for (var limb = 1; limb < Limbs.Count; limb++)
            {
                var pull = one.Goes.Pulled(limb, since); var now = one.Cramps[limb];
                if (now != null && now.Pull != pull) { now.Ends(); one.Cramps[limb] = now = null; }
                if (pull < 0) continue;
                if (now == null) foreach (var piece in one.Of.Pieces) if (Pulls(piece, limb)) { one.Cramps[limb] = now = new Cramp(piece, limb, pull); break; }
                now?.Goes(one.Goes.Pulls[pull].At(since));
            }
        }

        // Whether this limb is on this piece and still hangs on its chest or its hips, and this PC says where the piece is. A frozen one stays as it is, and no muscle holds a broken joint.
        static bool Pulls(LimpBody piece, int limb)
        {
            if (piece.Fate.Stiff || Limbs.Has(piece.Fate.Broken, limb) || piece.Limb(limb) == null || piece.Joint(limb) == null) return false;
            var on = Limbs.Up[limb]; while (on > Limbs.Chest) { if (piece.Joint(on) == null) return false; on = Limbs.Up[on]; }
            return piece.Limb(on) != null && (Coop.Dead.Moves == null || Coop.Dead.Moves(piece));
        }

        // For tests: what goes on with this body now.
        public static string On(DeadBody dead)
        {
            foreach (var one in sDead) if (one.Of == dead) return (one.Shown == null ? "" : one.Stopped ? "ending " : one.Shown.Of + " ") + (one.Goes.Smoke(Time.timeAsDouble - one.Since) > 0 ? "smoke " : "") + one.Glass;
            return "nothing";
        }

        // The ship is gone, or this part of the mod is off.
        public static void Bury()
        {
            var all = sDead.ToArray(); sDead.Clear();   // first, so that nobody asks for them again whatever happens now
            foreach (var one in all) try { one.Remove(); } catch (Exception e) { Coop.Log.LogWarning("Suffering: something stays where a body was: " + e.Message); }
        }
    }
}
