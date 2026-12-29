// White air shoots out of a hole in a suit, for the one who has it as well as for everybody who sees them, at every gore level, and pushes them the other way. Core\Gust.cs says how strong.
// One line for each open wound in each frame, and it ends by itself:
//
//   Gusts.Keep(wound, suit, place, way, moving, air, alive, own, from, on);
//
// wound: its number on this PC. suit: the same for all wounds of one suit. way: out of the body. moving: how fast that place on the body goes. from, on: the wound as Wounds.Told gave it, and the bone that has it now.
//
// The push: this PC pushes its own player, who only drifts and is never turned, and the dead whom it moves for the others. A body is pushed at the wound, so that one tumbles.
using System;
using System.Collections.Generic;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShipCoop
{
    static class Gusts
    {
        static class Its
        {
            public static readonly Private<PlayerMotion, float> Drifts = new Private<PlayerMotion, float>("mTimeNotThrusting");   // seconds since the player last used their thrusters
        }

        const int Most = 400;            // puffs at once
        const float Spread = 0.16f;      // how far to the side, for each metre ahead
        const float Swings = 8;          // m/s², the most that a jet gives the limb it comes out of. The rest goes to the whole body, or a hand would be flung about by what 80 kg need
        const float Own = 0.6f;          // as thick as for the others: it is right before one's eyes

        sealed class One { public readonly Gust In = new Gust(), Out = new Gust(); public WornSuit Of; public float Kept; public Vector3? Behind; }   // Behind: where the beam came out again, as the bone sees it

        static Coop Coop => Coop.Instance;
        static readonly Dictionary<uint, One> sAll = new Dictionary<uint, One>();
        static readonly WornSuits sWorn = new WornSuits();
        static readonly List<uint> sGone = new List<uint>();
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);
        static readonly System.Random sAny = new System.Random(3);
        static ParticleSystem sPuffs;
        static bool sCanDrift;           // false: the game brakes whom the air pushes, as it does with everybody who drifts
        public static int Blown;         // for tests: how many puffs came out

        public static void Patch(PatchSet patches) { sCanDrift = patches.Has(typeof(Its)); }

        public static void Keep(uint wound, int suit, Vector3 place, Vector3 way, Vector3 moving, bool air, bool alive, bool own, FreshWound from, Transform on)
        {
            if (sFuse.Blown) return;
            try
            {
                var now = Time.realtimeSinceStartup; way = way.normalized;
                if (!sAll.TryGetValue(wound, out var one)) { Forget(now); sAll.Add(wound, one = new One { Of = sWorn.Of(suit, from.Player, alive, now), Behind = Through(from) }); }
                one.Kept = now; sWorn.Keep(suit, one.Of, now);
                // The air of this player's own suit is counted where the rules are, also without a figure that shows it: what is left to breathe ends with it (TornSuit.cs).
                if (own && alive && OwnWounds.Mine.Open) { one.Of.Air = OwnWounds.Suit.Air; air = !OwnWounds.Outside; }
                else if (!air && one.Of.Frame != Time.frameCount) { one.Of.Frame = Time.frameCount; one.Of.Air.Step(Time.deltaTime, Dials.Wounds.AirLasts); }
                one.In.Step(one.Of.Air, air); one.Out.Step(one.Of.Air, air || one.Behind == null, Gust.Behind); if (one.In.Now <= 0) return;
                if (Time.deltaTime > 0) OurSounds.KeepHiss(wound, place, own && alive, one.In.Now);
                Blow(one.In, place, way, moving, own && alive); if (one.Behind != null) Blow(one.Out, on.TransformPoint(one.Behind.Value), -way, moving, own && alive);
                Pushes(from, on, place, Gust.Push(BodyMeshes.P(way), from.Is != WoundKind.Hole, one.Of.Air.Now), alive, own);
            }
            catch (Exception e) { if (sFuse.Blow()) Coop.Log.LogWarning("Harm: no air comes out of the suits, until the next ship: " + e); }
        }

        // A hole goes right through, and there is a weaker jet at its other end.
        static Vector3? Through(FreshWound from)
        {
            if (from.Is != WoundKind.Hole || from.Body == null || from.Body.Gone) return null;
            var at = BodyMeshes.P(from.At); foreach (var hole in from.Body.Holes) if (hole.Bone == from.Bone && (hole.In - at).Length < 0.01f) return BodyMeshes.V(hole.Out);   // where that is, the body knows (PlayerBody.Pierce)
            return null;
        }

        static void Forget(float now)
        {
            sGone.Clear(); foreach (var one in sAll) if (now - one.Value.Kept >= WornSuits.Forgets) sGone.Add(one.Key);
            foreach (var wound in sGone) sAll.Remove(wound);
            sWorn.Forget(now);
        }

        // ---- The push. All wounds of a body are added up first

        struct Shove { public LimpBody Piece; public int Limb; public Vector3 At; public P3 Push; }
        static readonly List<Shove> sShoves = new List<Shove>();
        static P3 sOwn; static float sStrongest; static int sTold;
        public static float Pushed;      // for tests: m/s that this player got from it so far

        static void Pushes(FreshWound from, Transform on, Vector3 place, P3 push, bool alive, bool own)
        {
            if (sTold != Time.frameCount) { sTold = Time.frameCount; sOwn = new P3(); sStrongest = 0; sShoves.Clear(); }   // of an earlier frame, which nobody took
            if (alive) { if (own) { sOwn += push; sStrongest = Mathf.Max(sStrongest, push.Length); } return; }
            foreach (var dead in Coop.Dead.All) foreach (var piece in dead.Pieces)
            {
                if (piece.Figure.Bone(from.Bone) != on) continue;
                var limb = piece.Plan.Limb[from.Bone]; if (limb >= 0 && piece.Limb(limb) != null && (Coop.Dead.Moves == null || Coop.Dead.Moves(piece))) sShoves.Add(new Shove { Piece = piece, Limb = limb, At = place, Push = push });
                return;
            }
        }

        // In every frame, after all wounds have been told.
        public static void Update()
        {
            var own = sOwn; sOwn = new P3();
            if (own.Length > 0 && Time.deltaTime > 0)
            {
                var me = Doing.MyBody(); var much = Gust.Together(own, sStrongest) * Time.deltaTime;
                if (me != null && !me.isKinematic) { me.AddForce(BodyMeshes.V(much), ForceMode.VelocityChange); Pushed += much.Length; Drifts(me); }
            }
            if (sShoves.Count == 0) return;
            for (var i = 0; i < sShoves.Count && Time.deltaTime > 0; i++)
            {
                var one = sShoves[i]; var limb = one.Piece.Limb(one.Limb); if (limb == null) continue;   // null: it was cut or burnt since then
                if (Vector3.Dot(limb.velocity, BodyMeshes.V(one.Push.Unit)) > Gust.Fastest) continue;
                var all = new P3(); var strongest = 0f; foreach (var other in sShoves) if (other.Piece == one.Piece) { all += other.Push; strongest = Mathf.Max(strongest, other.Push.Length); }
                var share = all.Length > 0 ? Gust.Together(all, strongest).Length / all.Length : 1; float mass = 0; for (var k = 0; k < Limbs.Count; k++) if (one.Piece.Limb(k) != null) mass += one.Piece.Limb(k).mass;
                // As strong as it takes for the whole piece. What is drawn is up to a physics step behind.
                var push = BodyMeshes.V(one.Push) * (share * Time.deltaTime); var here = Mathf.Min(mass, limb.mass * Swings / Mathf.Max(0.01f, one.Push.Length * share));
                limb.AddForceAtPosition(push * here, one.At + limb.position - limb.transform.position, ForceMode.Impulse);
                for (var k = 0; k < Limbs.Count && here < mass; k++) if (one.Piece.Limb(k) != null) one.Piece.Limb(k).AddForce(push * (1 - here / mass), ForceMode.VelocityChange);
            }
            sShoves.Clear();
        }

        // The game brakes whoever hasn't used their thrusters for 3 s, by 1 m/s² until they do 1 m/s (PlayerMotion.HandleAutoBrake). That is more than a hole pushes. The air is a thruster too, so those 3 s begin
        // when the last of it is gone, or a kit has closed the suit.
        static void Drifts(Rigidbody me) { if (sCanDrift && me.TryGetComponent<PlayerMotion>(out var motion)) Its.Drifts.Set(motion, 0); }

        // For somebody who was crushed: nobody is told of a wound there, and no kit closes it. In every frame, at each place.
        public static void Escapes(Gust jet, Vector3 place, Vector3 way, Vector3 moving) { if (!sFuse.Blown) Blow(jet, place, way.normalized, moving, false); }

        static float Any => (float)sAny.NextDouble() * 2 - 1;

        static void Blow(Gust gust, Vector3 place, Vector3 way, Vector3 moving, bool own)
        {
            if (gust.Now <= 0 || Dials.Wounds.Gust <= 0) return;
            var many = gust.Out(Time.deltaTime); if (many == 0 || (sPuffs == null && !Make())) return;
            for (var i = 0; i < many; i++)
            {
                var aside = new Vector3(Any, Any, Any) * Spread; var ahead = (way + aside).normalized * (gust.Speed * (1 + 0.25f * Any));
                sPuffs.Emit(new ParticleSystem.EmitParams
                {
                    position = place + (moving + ahead) * (Time.deltaTime * i / many), velocity = moving + ahead, startLifetime = gust.Lasts * (1 + 0.2f * Any), startSize = gust.Wide * (1 + 0.3f * Any), rotation = 180 * Any,
                    startColor = new Color(0.85f, 0.9f, 0.95f, Mathf.Clamp01(gust.Thick * (own ? Own : 1) * Dials.Wounds.Gust / 100))
                }, 1);
                Blown++;
            }
        }

        // Many small puffs in one go. Each flies straight on, as there is nothing to stop it, and gets wider and thinner. False as long as the smoke of the jets isn't loaded.
        static bool Make()
        {
            var smoke = Coop.Gear == null ? null : Suffering.Smoky(); if (smoke == null) return false;
            var holder = new GameObject("ShipCoop air") { hideFlags = HideFlags.DontSave }; UnityEngine.Object.DontDestroyOnLoad(holder);
            var all = holder.AddComponent<ParticleSystem>(); all.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = all.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = Most; main.playOnAwake = false; main.loop = true; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = all.emission; emission.enabled = false; var shape = all.shape; shape.enabled = false;
            var size = all.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.12f, 1, 1));
            var fades = new Gradient(); fades.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.7f, 0.3f), new GradientAlphaKey(0, 1) });
            var color = all.colorOverLifetime; color.enabled = true; color.color = fades;
            var draw = holder.GetComponent<ParticleSystemRenderer>(); draw.sharedMaterial = smoke; draw.shadowCastingMode = ShadowCastingMode.Off; draw.receiveShadows = false; draw.renderMode = ParticleSystemRenderMode.Billboard;
            all.Play(); sPuffs = all; return true;
        }

        // For tests: of the puffs within 3 m, how many this camera sees.
        public static string Seen(Camera eyes)
        {
            if (sPuffs == null) return "none"; var all = new ParticleSystem.Particle[sPuffs.particleCount]; int many = sPuffs.GetParticles(all), near = 0, seen = 0;
            for (var i = 0; i < many; i++)
            {
                if (Vector3.Distance(all[i].position, eyes.transform.position) > 3) continue; near++;
                var at = eyes.WorldToViewportPoint(all[i].position); if (at.z > 0 && at.x > 0 && at.x < 1 && at.y > 0 && at.y < 1) seen++;
            }
            return seen + " of " + near;
        }

        public static void LetGo() { sAll.Clear(); sWorn.Clear(); sShoves.Clear(); sOwn = new P3(); if (sPuffs != null) sPuffs.Clear(); }
    }
}
