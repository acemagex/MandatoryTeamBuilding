// What lasts on a player: fire, current, frost, a suit that loses its air, no air at all. Each PC reads how its own player is, for every position that it
// sends (Core\PlayerState.cs), and shows how the others are on their figures. Looks and sounds only, all of them the game's: nobody is hurt from here.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.VFX;

namespace ShipCoop
{
    static partial class Suffering
    {
        static Coop Coop => Coop.Instance;
        static readonly Fuse sFuse = new Fuse(FeatureId.Suffering);

        // ---- This player

        // It is asked for each position that goes out, 20 times a second. pull: which way air pulls them, one long, if it does.
        public static PlayerState Mine(out Vec pull)
        {
            pull = new Vec(); if (sFuse.Blown) return new PlayerState();
            try { var now = Read(ref pull); Remember(Coop.MyNumber, now); return now; }
            catch (Exception e) { Coop.Blew(sFuse, e); return new PlayerState(); }
        }

        static PlayerState Read(ref Vec pull)
        {
            var me = Injury.Me();
            if (me == Entity.Null || !Injury.Living()) return new PlayerState { Dead = true };
            var m = World.DefaultGameObjectInjectionWorld.EntityManager; var health = m.GetComponentData<HealthComponent>(me).Current;
            var now = new Vitals
            {
                Lives = true, Health = health, Torn = OwnWounds.Mine.Open, Burns = m.HasComponent<BurningComponent>(me), Live = m.HasComponent<ElectrifiedComponent>(me), Frozen = m.HasComponent<FrozenComponent>(me), Irradiated = m.HasComponent<IrradiatedComponent>(me),
                Pressure = !m.HasComponent<OxygenComponent>(me) || (m.HasComponent<AirPressure>(me) && m.GetComponentData<AirPressure>(me).Value > 0)   // as the game asks before it lets somebody choke
            };
            if (m.HasComponent<OxygenComponent>(me)) now.Air = m.GetComponentData<OxygenComponent>(me).Current;
            if (Harm.FreePlay && now.Torn && OwnWounds.Suit.Empty) now.Air = 0;   // there the game takes none, and they gasp all the same (OwnDying.cs)
            if (m.HasComponent<SuitComponent>(me)) { var suit = m.GetComponentData<SuitComponent>(me); now.Pips = suit.Current; now.Most = suit.Max; now.Glass = OwnVisor.Shows(suit.Current); }
            if (m.HasComponent<BreachForce>(me))
            {
                var air = m.GetComponentData<BreachForce>(me); var way = new Vector3(air.Direction.x, air.Direction.y, air.Direction.z).normalized;
                if (air.Magnitude > 0 && way != Vector3.zero) { now.Pulled = true; pull = Vectors.V(way); }
            }
            return now.State;
        }

        // ---- The others

        const int Dots = 256, Wide = 16;       // what the game's effects start from: a picture of so many places
        static readonly Vector3 Visor = new Vector3(0, 0.05f, 0.15f);   // on the bone of the head
        const float Follow = 0.1f;             // seconds between two looks at where the limbs are now
        const float Fades = 4;                 // seconds that what already burns goes on after the end

        // Which of choking, burning, being pulled and holding on a body acts out: those whose move the owner has said yes to (docs\animation-pipeline.md). Since 29 December 2026 that is all four.
        // Everything else on them shows without it. Tests put all of them in, for the pictures.
        public static BodyState Acted = BodyState.Burning | BodyState.Choking | BodyState.Pulled | BodyState.Bracing;
        const BodyState Ours = BodyState.Choking | BodyState.Burning | BodyState.Pulled;

        static readonly Dictionary<Element, string> sEffects = new Dictionary<Element, string>
        {
            { Element.Fire, "Assets/Content/Prefabs/Core Systems/Elemental/FX_Fire_01.prefab" }, { Element.Current, "Assets/Content/Prefabs/Core Systems/Elemental/FX_Electricity_01.prefab" }, { Element.Cold, "Assets/Content/Prefabs/Core Systems/Elemental/FX_Cryo_01.prefab" }
        };
        static readonly Dictionary<Element, string> sHums = new Dictionary<Element, string> { { Element.Fire, "sfx_env_hazard_flame_idle" }, { Element.Current, "sfx_env_hazard_elec_idle" }, { Element.Cold, "sfx_env_hazard_cryo_idle" } };
        static readonly Dictionary<Element, AsyncOperationHandle<GameObject>> sLoads = new Dictionary<Element, AsyncOperationHandle<GameObject>>();
        static readonly HashSet<string> sMute = new HashSet<string>();
        static readonly int sPlaces = Shader.PropertyToID("PositionMap"), sSize = Shader.PropertyToID("Size");

        // One of the game's effects around one body. Only its graph is used: the scripts beside it belong to the game's own systems.
        sealed class Around
        {
            public readonly Element Of;
            readonly GameObject mHolder; readonly VisualEffect mEffect; readonly Texture2D mMap; readonly Color[] mPlaces = new Color[Dots];
            float mNext, mEnds;

            public Around(Element of, VisualEffectAsset graph, Transform on)
            {
                Of = of; mHolder = new GameObject("ShipCoop " + of) { hideFlags = HideFlags.DontSave }; UnityEngine.Object.DontDestroyOnLoad(mHolder);
                mHolder.transform.SetPositionAndRotation(on.position, on.rotation);
                mEffect = mHolder.AddComponent<VisualEffect>(); mEffect.visualEffectAsset = graph;
                mMap = new Texture2D(Wide, Dots / Wide, TextureFormat.RGBAHalf, false) { hideFlags = HideFlags.DontSave };
            }

            // body: whose bones they are on. Null: root is all there is. blind: somebody looks out of that head, so nothing starts there.
            public void Follows(Transform on, PlayerBody body, Transform root, BodyDots dots, bool blind = false)
            {
                var here = mHolder.transform; here.SetPositionAndRotation(on.position, on.rotation);
                if (Time.time < mNext) return;
                var first = mNext == 0; mNext = Time.time + Follow; var least = Vector3.zero; var most = Vector3.zero;
                for (var i = 0; i < Dots; i++)
                {
                    if (blind && i > 0 && dots.Bone[i] == Bones.Head) { mPlaces[i] = mPlaces[i - 1]; continue; }
                    var bone = dots.Bone[i] < 0 || body == null ? root : body.Bone(dots.Bone[i]);
                    var at = here.InverseTransformPoint(bone.TransformPoint(BodyMeshes.V(dots.At[i])));
                    least = Vector3.Min(least, at); most = Vector3.Max(most, at); mPlaces[i] = new Color(at.x, at.y, at.z, 1);
                }
                mMap.SetPixels(mPlaces); mMap.Apply(false);
                if (mEffect.HasTexture(sPlaces)) mEffect.SetTexture(sPlaces, mMap);
                if (mEffect.HasVector3(sSize)) mEffect.SetVector3(sSize, most - least);
                if (first) mEffect.Play();
            }

            public void Stop() { mEffect.Stop(); mEnds = Time.time + Fades; }
            public bool Over => Time.time > mEnds;
            public void Remove() { UnityEngine.Object.Destroy(mHolder); UnityEngine.Object.Destroy(mMap); }
        }

        // What gets out of a suit whose helmet is cracked: a thin jet beside the collar. What shoots out of a wound is in Gusts.cs.
        sealed class Vapour
        {
            const float PerSecond = 40, Speed = 1.6f;
            static readonly Vector3 From = new Vector3(0.11f, 0.03f, 0.09f), Way = new Vector3(0.75f, 0.35f, 0.55f);   // as the head sees it
            readonly ParticleSystem mGas; float mDue; Vector3 mLast; bool mKnown;

            public Vapour(Material smoke)
            {
                var holder = new GameObject("ShipCoop leak") { hideFlags = HideFlags.DontSave }; UnityEngine.Object.DontDestroyOnLoad(holder);
                mGas = holder.AddComponent<ParticleSystem>(); mGas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = mGas.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 60; main.playOnAwake = false; main.loop = true;
                var emission = mGas.emission; emission.enabled = false; var shape = mGas.shape; shape.enabled = false;
                var grow = mGas.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.15f, 1, 1));
                var fade = mGas.colorOverLifetime; fade.enabled = true; var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.7f, 0), new GradientAlphaKey(0, 1) }); fade.color = gradient;
                var draw = holder.GetComponent<ParticleSystemRenderer>(); draw.sharedMaterial = smoke; draw.renderMode = ParticleSystemRenderMode.Billboard; draw.shadowCastingMode = ShadowCastingMode.Off; draw.receiveShadows = false;
                mGas.Play();
            }

            public void Step(Transform head)
            {
                var from = head.TransformPoint(From); var moving = mKnown && Time.deltaTime > 0 ? Vector3.ClampMagnitude((from - mLast) / Time.deltaTime, 30) : Vector3.zero;
                mLast = from; mKnown = true; mDue += Time.deltaTime * PerSecond;
                for (; mDue >= 1; mDue--)
                    mGas.Emit(new ParticleSystem.EmitParams { position = from, velocity = moving + head.TransformDirection(Way.normalized + UnityEngine.Random.insideUnitSphere * 0.12f) * Speed, startLifetime = UnityEngine.Random.Range(0.35f, 0.6f), startSize = UnityEngine.Random.Range(0.14f, 0.24f), startColor = new Color(0.9f, 0.95f, 1, 0.5f), rotation = UnityEngine.Random.Range(0, 360f) }, 1);
            }

            public void Rest() { mKnown = false; mDue = 0; }
            public void Remove() { if (mGas != null) UnityEngine.Object.Destroy(mGas.gameObject); }
        }

        sealed class One
        {
            public readonly StateSeen Seen; public Around Now; public readonly List<Around> Ending = new List<Around>();
            public Vapour Leak; public GameObject Source; public Element Hums;
            public BodyDots Dots; public BodyLook DotsOf; public VisorLook Glass; public int Fell = -1;   // Fell: the frame in which they were hidden because they died
            public One(int player) { Seen = new StateSeen(player + 1); }
        }
        static readonly One[] sAll = new One[Session.MaxPlayers];
        static readonly FireMoves[] sFires = Enumerable.Range(0, Session.MaxPlayers).Select(i => new FireMoves()).ToArray();   // not in One: that is gone whenever they are out of sight

        // For tests: what is shown on a player right now.
        public static PlayerState Shown(int player) => sAll[player] == null ? new PlayerState() : sAll[player].Seen.Now;
        public static bool HasEffect(int player) => sAll[player]?.Now != null;
        public static string OnVisor(int player) => sAll[player]?.Glass?.ToString() ?? "";
        public static int Coughs, Broke;

        // In every frame in which a player is seen, after their figure is in its place.
        public static void Show(Avatar avatar, PlayerState state)
        {
            if (sFuse.Blown) { Hide(avatar.Player); return; }
            try { Step(sAll[avatar.Player] ??= new One(avatar.Player), avatar, state); }
            catch (Exception e) { Coop.Blew(sFuse, e); Hide(avatar.Player); }
        }

        static void Step(One one, Avatar avatar, PlayerState state)
        {
            one.Fell = -1; Remember(avatar.Player, state); one.Seen.Step(state, Time.timeAsDouble); state = one.Seen.Now;
            var body = avatar.Body; var middle = body == null ? avatar.Root.transform : body.Bone(Bones.Spine2); var head = body == null ? avatar.Root.transform : body.Bone(Bones.Head);
            var fire = sFires[avatar.Player]; fire.Step(state.Element == Element.Fire, Coop.Visit, avatar.Player, Dials.Moves.Fire.Whole, Time.timeAsDouble);
            if (body != null) { body.Is = (body.Is & ~Ours) | (state.Lasts & Acted); body.Clips.Second = fire.Second; }

            if (body != null)
            {
                VisorLook.Prepare(Coop.Kit);
                if (one.Glass != null && !one.Glass.IsOn(head)) { one.Glass.Remove(); one.Glass = null; }
                var light = state.Dead ? 0 : RimLight.Of(avatar.Player, Time.timeAsDouble);
                if (one.Glass != null || state.Visor != HelmetState.Whole || state.Fog || light > 0) { one.Glass ??= new VisorLook(head); one.Glass.Step(state.Visor, state.Fog); one.Glass.Light(light, Avatar.Suits[avatar.Player], state.Visor); }
            }

            if (one.Now != null && one.Now.Of != state.Element) { one.Now.Stop(); one.Ending.Add(one.Now); one.Now = null; }
            if (one.Now == null && state.Element != Element.None) { var graph = Graph(state.Element); if (graph != null) one.Now = new Around(state.Element, graph, middle); }
            if (one.Now != null || one.Ending.Count > 0)
            {
                var look = body?.Look;
                if (one.Dots == null || one.DotsOf != look) { one.Dots = body == null ? BodyDots.Stiff(Dots, 1) : new BodyDots(Hitting.PlanOf(avatar.Player, body), Dots, 1); one.DotsOf = look; }
                one.Now?.Follows(middle, body, avatar.Root.transform, one.Dots);
                foreach (var old in one.Ending) old.Follows(middle, body, avatar.Root.transform, one.Dots);
                one.Ending.RemoveAll(a => { if (a.Over) a.Remove(); return a.Over; });
            }

            if (state.Leaking && Coop.Gear.Smoke != null) (one.Leak ??= new Vapour(Coop.Gear.Smoke)).Step(head); else one.Leak?.Rest();

            if (one.Source != null) one.Source.transform.position = middle.position;
            if (one.Hums != state.Element)
            {
                if (one.Hums != Element.None) Sound(ref one.Source, middle, sHums[one.Hums] + "_stop");
                one.Hums = state.Element; if (one.Hums != Element.None) Sound(ref one.Source, middle, sHums[one.Hums]);
            }
            if (one.Seen.Sprays) Sound(ref one.Source, middle, "sfx_player_suit_sprayed");
            if (one.Seen.Breaks)
            {
                Broke++; Sound(ref one.Source, middle, "sfx_hazard_vaporize_glass_medium");
                var glass = head.TransformPoint(Visor); OurBlood.Make(Spill.Glass, glass, head.forward, 1, AirAt.Is(glass), (uint)Broke, default, avatar.Player);
            }
            if (one.Seen.Coughs) { Coughs++; body?.Clips.Act("cough"); }   // there is no such clip yet, so nothing moves
        }

        // It is there a moment after somebody needed it for the first time. One that can't be loaded is missing, and nothing else.
        static VisualEffectAsset Graph(Element of)
        {
            if (!sLoads.TryGetValue(of, out var load)) sLoads[of] = load = Addressables.LoadAssetAsync<GameObject>(sEffects[of]);
            if (!load.IsDone || load.Status != AsyncOperationStatus.Succeeded || load.Result == null) return null;
            return load.Result.GetComponentInChildren<VisualEffect>(true)?.visualEffectAsset;
        }

        // The game made these for things in its world, so it knows by itself how far each carries and what is left of it without air.
        static void Sound(ref GameObject source, Transform at, string name)
        {
            if (source == null) { source = new GameObject("ShipCoop suffering") { hideFlags = HideFlags.DontSave }; UnityEngine.Object.DontDestroyOnLoad(source); source.AddComponent<AkGameObj>(); }
            source.transform.position = at.position; AkSoundEngine.SetObjectPosition(source, source.transform);
            if (AkSoundEngine.PostEvent(Listening.Id(name).ObjectID, source) == 0 && sMute.Add(name)) Coop.Log.LogWarning("Suffering: the game doesn't play " + name);
        }

        // They are out of sight: nothing goes on without a body. Whoever has just died is hidden before their body takes over what is on them, later in the same frame (OfTheDead). So what is left of it goes a frame later.
        public static void Hide(int player)
        {
            var one = sAll[player]; if (one == null) return;
            if (one.Fell < 0 && Coop.Dead.Fallen(player)) one.Fell = Time.frameCount;
            if (one.Fell == Time.frameCount) { one.Glass?.Light(0, default, HelmetState.Whole); return; }   // the dead don't speak
            sAll[player] = null;
            one.Now?.Remove(); foreach (var old in one.Ending) old.Remove(); one.Leak?.Remove(); one.Glass?.Remove();
            if (one.Source != null) { AkSoundEngine.StopAll(one.Source); UnityEngine.Object.Destroy(one.Source); }
        }
    }
}
