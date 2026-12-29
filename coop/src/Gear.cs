// What the other players hold, the arm that holds it, and the gas from their thruster packs.
// Like the suits, this only uses shapes and materials from the game's files. If something can't be loaded,
// players are shown without it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Rendering;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ShipCoop
{
    public sealed class Gear
    {
        sealed class Item
        {
            public string Key, MeshName;
            public Vector3 Place;       // in the suit, for a hand in front of the right elbow
            public float Turn, Size;
            public string StickersKey, StickersFrom;   // the tool with the places for stickers and the part of it to measure from, if that is another model
            public Mesh Mesh;
            public Material[] Materials;
            public StickerSpot[] Spots = new StickerSpot[0];
        }

        const string Models = "Assets/Content/Art/Structures/Kitbash/Hab/Models/";
        public static string SmokeKey = "Assets/Content/Art/FX/Materials/M_FX_Smoke_17.mat";

        readonly Dictionary<Tool, Item> mItems = new Dictionary<Tool, Item>
        {
            { Tool.Cutter, new Item { Key = "Assets/Content/Art/Props/Constructed/CuttingTool/Prefabs/PRF_HAB_CuttingTool.prefab", MeshName = "SM_CuttingTool_02", Place = new Vector3(0.288f, 0.356f, 0.675f), Size = 0.71f } },
            { Tool.Grapple, new Item { Key = Models + "PRF_Hab_Prop_WorkbenchTool_GrappleGun.prefab", MeshName = "SM_Hab_Prop_WorkbenchTool_GrappleGun", Place = new Vector3(0.288f, 0.192f, 0.423f), Size = 0.75f,
                // This copy has no places for stickers, but the same shape at the same spot as the parts of the one in your own hands.
                StickersKey = "Assets/Content/Prefabs/Player/PRFB_GrappleGun.prefab", StickersFrom = "SK_GBGrappleTool_01_AnimationLoop" } },
            { Tool.Charge, new Item { Key = "Assets/Content/Art/Props/Kitbash/Tools/Prefabs/PRF_Tool_ExplosiveChargeDetonator.prefab", MeshName = "SM_Tool_ExplosiveChargeDetonator_Body", Place = new Vector3(0.288f, 0.047f, 0.355f), Turn = 180, Size = 1 } },
        };

        public readonly Dictionary<Mesh, Mesh> Bent = new Dictionary<Mesh, Mesh>();   // straight arm to bent arm
        public Material Smoke { get; private set; }
        public Material RailPaint { get; private set; }   // the rail as it lies in the Hab; the one in your own hands is drawn specially
        public bool Ready { get; private set; }

        readonly Journal mLog;
        Steps mSteps;
        bool mDone;

        public Gear(Journal log) { mLog = log; }

        public void Update(GameObject suit)
        {
            if (mDone) return;
            if (mSteps == null) mSteps = new Steps(Work(suit));
            try { if (mSteps.Run()) return; }
            catch (Exception e) { mLog.LogWarning("Couldn't prepare the tools and jets: " + e.Message); }
            mDone = true;
        }

        IEnumerator Work(GameObject suit)
        {
            var start = Time.realtimeSinceStartup;
            foreach (var pair in mItems)
            {
                var load = Addressables.LoadAssetAsync<GameObject>(pair.Value.Key);
                while (!load.IsDone) yield return null;
                var found = load.Status != AsyncOperationStatus.Succeeded || load.Result == null ? null :
                    load.Result.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null && f.sharedMesh.name == pair.Value.MeshName && f.GetComponent<MeshRenderer>() != null);
                if (found == null) { mLog.LogWarning("No model for the " + pair.Key); continue; }
                pair.Value.Mesh = found.sharedMesh;
                pair.Value.Materials = found.GetComponent<MeshRenderer>().sharedMaterials;
                var marked = load.Result;
                var shape = found.transform;
                if (pair.Value.StickersKey != null)
                {
                    var other = Addressables.LoadAssetAsync<GameObject>(pair.Value.StickersKey);
                    while (!other.IsDone) yield return null;
                    marked = other.Status == AsyncOperationStatus.Succeeded ? other.Result : null;
                    shape = marked == null ? null : marked.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == pair.Value.StickersFrom);
                }
                if (shape == null) { mLog.LogWarning("No places for stickers on the " + pair.Key); continue; }
                try { pair.Value.Spots = ToolStickers.Find(marked, shape); }
                catch (Exception e) { mLog.LogWarning("No stickers on the " + pair.Key + ": " + e.Message); }
            }
            var smoke = Addressables.LoadAssetAsync<Material>(SmokeKey);
            while (!smoke.IsDone) yield return null;
            if (smoke.Status == AsyncOperationStatus.Succeeded && smoke.Result != null) Smoke = smoke.Result;
            else mLog.LogWarning("No smoke for the jets");

            var paint = Addressables.LoadAssetAsync<Material>("Assets/Content/Art/Structures/Kitbash/Hab/Materials/M_Hab_CuttingRail.mat");
            while (!paint.IsDone) yield return null;
            if (paint.Status == AsyncOperationStatus.Succeeded && paint.Result != null) RailPaint = paint.Result;
            else mLog.LogWarning("No separate paint for the splitsaw's rail");

            foreach (var name in new[] { "SM_Bodysuit_Mesh_Bodysuit", "SM_Bodysuit_Mesh_Gloves" })
            {
                var part = suit.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == name);
                if (part == null || part.sharedMesh == null || !part.sharedMesh.isReadable) { mLog.LogWarning("The arm can't be bent: " + name); continue; }
                Bent[part.sharedMesh] = Bend(part.sharedMesh, suit.transform.InverseTransformPoint(part.transform.position));
                yield return null;
            }
            Ready = true;
            mLog.LogInfo("Tools and jets ready in " + ((Time.realtimeSinceStartup - start) * 1000).ToString("F0") + " ms: " +
                string.Join(", ", mItems.Where(i => i.Value.Mesh != null).Select(i => i.Key + (i.Value.Spots.Length == 0 ? "" : " (" + i.Value.Spots.Length + " places for stickers)")).ToArray()) + (Smoke == null ? "" : ", smoke " + Smoke.name + " (" + Smoke.shader.name + ")"));
        }

        // Bends the suit's right arm at the elbow, so the forearm points forward. The suit has no bones, so this
        // moves the points of the forearm and glove themselves, gradually around the elbow to keep the sleeve whole.
        static Mesh Bend(Mesh straight, Vector3 place)
        {
            var elbow = new Vector3(0.375f, 0.215f, 0.010f);
            var along = new Vector3(0.05f, -0.23f, 0.045f).normalized;
            var ahead = new Vector3(-0.12f, 0, 1).normalized;
            var axis = Vector3.Cross(along, ahead).normalized;
            var angle = Vector3.Angle(along, ahead);

            var points = straight.vertices;
            var normals = straight.normals;
            var tangents = straight.tangents;
            for (var i = 0; i < points.Length; i++)
            {
                var v = points[i] + place;
                var q = v - elbow;
                var a = Vector3.Dot(q, along);
                var r = (q - a * along).magnitude;
                if (v.x < 0.245f || v.y < -0.30f || a < -0.06f || a > 0.5f || r > 0.125f) continue;
                var t = Mathf.Clamp01((a + 0.06f) / 0.12f);
                var turn = Quaternion.AngleAxis(angle * t * t * (3 - 2 * t), axis);
                points[i] = elbow + turn * q - place;
                if (normals.Length > 0) normals[i] = turn * normals[i];
                if (tangents.Length > 0) { var n = turn * (Vector3)tangents[i]; tangents[i] = new Vector4(n.x, n.y, n.z, tangents[i].w); }
            }
            var bent = UnityEngine.Object.Instantiate(straight);
            bent.name = straight.name + " bent";
            bent.hideFlags = HideFlags.HideAndDontSave;
            bent.vertices = points;
            bent.normals = normals;
            bent.tangents = tangents;
            bent.RecalculateBounds();
            bent.UploadMeshData(true);
            return bent;
        }

        // Puts the splitsaw's rail on a cutter made below. Returns the hub that turns it, or null if it isn't known yet.
        public Transform MakeRail(GameObject cutter)
        {
            var rail = OwnCutter.Rail();
            if (rail == null) return null;
            var hub = new GameObject("rail hub").transform;
            hub.SetParent(cutter.transform, false);
            hub.localPosition = rail.HubPlace;
            hub.localRotation = rail.HubTurn;
            hub.localScale = rail.HubSize;
            var made = new GameObject("rail");
            made.transform.SetParent(hub, false);
            made.transform.localPosition = rail.Place;
            made.transform.localRotation = rail.Turn;
            made.transform.localScale = rail.Size;
            made.AddComponent<MeshFilter>().sharedMesh = rail.Mesh;
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = RailPaint == null ? rail.Materials : rail.Materials.Select(m => RailPaint).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return hub;
        }

        public StickerSpot[] Spots(Tool tool) { Item item; return mItems.TryGetValue(tool, out item) ? item.Spots : new StickerSpot[0]; }

        // Null when there is nothing to show in the hand. suit: the stiff suit, or a body's ToolPlace.
        public GameObject Make(Tool tool, Transform suit)
        {
            Item item;
            if (!mItems.TryGetValue(tool, out item) || item.Mesh == null) return null;
            var made = new GameObject(tool.ToString());
            made.transform.SetParent(suit, false);
            made.transform.localPosition = item.Place;
            made.transform.localRotation = Quaternion.Euler(0, item.Turn, 0);
            made.transform.localScale = Vector3.one * item.Size;
            made.AddComponent<MeshFilter>().sharedMesh = item.Mesh;
            var renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = item.Materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return made;
        }
    }

    // Gas from one player's thruster pack.
    public sealed class Jets
    {
        const Push Looks = Push.LookUp | Push.LookDown | Push.LookLeft | Push.LookRight;

        // The pack's four corners, seen from behind: upper left, upper right, lower left, lower right.
        static readonly Vector3[] Nozzles = { new Vector3(-0.19f, 0.385f, -0.145f), new Vector3(0.19f, 0.385f, -0.145f), new Vector3(-0.18f, -0.135f, -0.175f), new Vector3(0.18f, -0.135f, -0.175f) };
        static readonly Vector3[] Out = { new Vector3(-0.6f, 0.45f, -0.65f), new Vector3(0.6f, 0.45f, -0.65f), new Vector3(-0.45f, -0.5f, -0.7f), new Vector3(0.45f, -0.5f, -0.7f) };

        readonly ParticleSystem mGas;
        readonly Transform mSuit;
        readonly float[] mDue = new float[4];
        Vector3 mLast, mMoving;
        bool mKnown;

        public Jets(Transform root, Transform suit, Material smoke)
        {
            mSuit = suit;
            var holder = new GameObject("jets");
            holder.transform.SetParent(root, false);
            mGas = holder.AddComponent<ParticleSystem>();
            mGas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = mGas.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.playOnAwake = false;
            main.loop = true;
            var emission = mGas.emission;
            emission.enabled = false;   // Fire decides when and where
            var shape = mGas.shape;
            shape.enabled = false;
            var grow = mGas.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.25f, 1, 1));
            var fade = mGas.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.6f, 0.4f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var slow = mGas.limitVelocityOverLifetime;
            slow.enabled = false;
            var renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smoke;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            mGas.Play();
        }

        public void Forget() { mKnown = false; mGas.Clear(); }
        public void Remove() { if (mGas != null) UnityEngine.Object.Destroy(mGas.gameObject); }

        // Which way the gas goes at one nozzle, in the suit's own directions; zero for none.
        static Vector3 Plume(int n, Push push)
        {
            var upper = n < 2;
            var left = n % 2 == 0;
            var side = left ? -1f : 1f;
            var sum = Vector3.zero;
            if ((push & Push.Brake) != 0) return Out[n];
            if ((push & Push.Forward) != 0) sum += new Vector3(side * 0.25f, upper ? 0.15f : -0.15f, -1);
            if ((push & Push.Back) != 0) sum += upper ? new Vector3(side * 0.45f, 0.75f, 0.6f) : new Vector3(side * 0.7f, -0.6f, 0.6f);   // past the shoulders and hips
            if ((push & Push.Up) != 0 && !upper) sum += new Vector3(side * 0.2f, -1, -0.25f);
            if ((push & Push.Down) != 0 && upper) sum += new Vector3(side * 0.2f, 1, -0.25f);
            if ((push & Push.Left) != 0 && !left) sum += new Vector3(1, 0, -0.25f);
            if ((push & Push.Right) != 0 && left) sum += new Vector3(-1, 0, -0.25f);
            // Turning: gas goes straight back on one side only, which swings the player around the other.
            if ((push & Push.LookUp) != 0 && !upper || (push & Push.LookDown) != 0 && upper ||
                (push & Push.LookLeft) != 0 && !left || (push & Push.LookRight) != 0 && left) sum += new Vector3(side * 0.25f, upper ? 0.15f : -0.15f, -1);
            // Rolling left tips the head to the left, so the gas leaves at the upper right and the lower left.
            if ((push & Push.RollLeft) != 0 && upper != left) sum += new Vector3(side, 0, -0.25f);
            if ((push & Push.RollRight) != 0 && upper == left) sum += new Vector3(side, 0, -0.25f);
            return sum;
        }

        public void Fire(Push push)
        {
            var dt = Time.deltaTime;
            if (dt <= 0) return;
            var at = mSuit.position;
            var moved = (at - mLast) / dt;
            mMoving = mKnown && moved.sqrMagnitude < 2500 ? Vector3.Lerp(mMoving, moved, 0.3f) : Vector3.zero;
            mLast = at;
            mKnown = true;
            if ((push & Push.Brake) != 0 && Mathf.Repeat(Time.time * 7, 1) > 0.6f) push = Push.None;   // braking comes in short pulses

            for (var n = 0; n < Nozzles.Length; n++)
            {
                var plume = push == Push.None ? Vector3.zero : Plume(n, push);
                if (plume.sqrMagnitude < 0.01f) { mDue[n] = 2; continue; }   // the first puff comes at once
                // Looking around gives a jet half as long and wide, unless this nozzle is also busy with something else.
                var small = (push & Push.Leveling) == 0 && Plume(n, push & ~Looks).sqrMagnitude < 0.01f;
                plume = mSuit.rotation * plume.normalized;
                var from = mSuit.TransformPoint(Wardrobe.PackPlace + Nozzles[n]);
                mDue[n] += Dials.Gas.Much * (small ? 0.8f : 1) * dt;
                for (; mDue[n] >= 1; mDue[n]--)
                {
                    var speed = Dials.Gas.Speed * (small ? 0.6f : 1) * UnityEngine.Random.Range(0.75f, 1.1f);
                    mGas.Emit(new ParticleSystem.EmitParams
                    {
                        position = from + plume * (0.03f + speed * dt * UnityEngine.Random.value),
                        velocity = mMoving + (plume + UnityEngine.Random.insideUnitSphere * 0.14f) * speed,
                        startLifetime = (small ? 0.83f : 1) * UnityEngine.Random.Range(0.25f, 0.48f),
                        startSize = (small ? 0.5f : 1) * UnityEngine.Random.Range(0.25f, 0.45f),
                        rotation = UnityEngine.Random.Range(0f, 360f),
                        startColor = new Color(0.9f, 0.95f, 1f, 1f)
                    }, 1);
                }
            }
        }
    }

    // What this PC's own player is doing, for the others to see.
    public static class Doing
    {
        static class Its
        {
            public static readonly Private<ThrustController, Vector3> Force = new Private<ThrustController, Vector3>("mVelocity");   // in the world; zero when not thrusting
            public static readonly Private<ThrustController, Rigidbody> Body = new Private<ThrustController, Rigidbody>("m_Rigidbody");
            public static readonly Private<ThrustController, bool> Braking = new Private<ThrustController, bool>("mBraking");
            public static readonly Private<ThrustController, bool> Down = new Private<ThrustController, bool>("mRebootShutdown");
        }

        static ThrustController mThrust;
        static EquipmentController mHands;
        static float mNextLook;
        static readonly Fuse sFuse = new Fuse(FeatureId.Tool);
        static readonly TurnJets mTurn = new TurnJets();
        static Quaternion mLook;
        const float Coasting = 0.15f;   // the game keeps turning you a little after you stop; that needs no gas
        static float mSteered = -1;
        static float mLooked = -1;
        static Push mLastTurn;

        // Measured from the view itself, so it covers the mouse, a gamepad and level me alike.
        static Push Turning(Transform eyes)
        {
            var now = Time.time;
            var seconds = now - mLooked;
            if (seconds == 0) return mLastTurn;   // already asked this frame
            var known = mLooked >= 0 && seconds < 0.25f;
            float angle;
            Vector3 axis;
            (Quaternion.Inverse(mLook) * eyes.rotation).ToAngleAxis(out angle, out axis);
            mLook = eyes.rotation;
            mLooked = now;
            if (angle > 180) angle -= 360;
            if (!known || Mathf.Abs(angle) > 60) { mTurn.Forget(); return mLastTurn = ShipCoop.Push.None; }   // respawned
            var speed = Mathf.Abs(angle) < 0.0001f ? Vector3.zero : axis * (angle / seconds);
            var leveling = LevelMe.Now == LevelMe.Step.Turning;
            if (LynxControls.Instance.GetTwoAxisInputControlVector(GameplayActions.GameplayActionSet.RotateBodyComposite).sqrMagnitude > 0.0001f) mSteered = now;
            mLastTurn = mTurn.Step(speed.x, speed.y, speed.z, seconds, leveling);
            if (!leveling && (mSteered < 0 || now - mSteered > Coasting)) mLastTurn = ShipCoop.Push.None;
            if (leveling && mLastTurn != ShipCoop.Push.None) mLastTurn |= ShipCoop.Push.Leveling;
            return mLastTurn;
        }

        // Also in the pause menu, at the game's message windows and in the shop (NIS): with others in the ship the game runs on there (RunsOn.cs), so whatever happens to a player
        // happens to them there too. In NIS the game itself holds the body still (it is kinematic), so nothing can push or pull it.
        static bool Find()
        {
            var state = GameSession.CurrentGameState;
            if (sFuse.Blown || (state != GameSession.GameState.Gameplay && state != GameSession.GameState.Paused && state != GameSession.GameState.NIS)) return false;
            if (mThrust != null && mHands != null) return true;
            if (Time.realtimeSinceStartup < mNextLook) return false;
            mNextLook = Time.realtimeSinceStartup + 1;
            mThrust = UnityEngine.Object.FindObjectOfType<ThrustController>();
            mHands = UnityEngine.Object.FindObjectOfType<EquipmentController>();
            return mThrust != null && mHands != null;
        }

        // Their hands are on it: no menu, no shop. What they do with their tools and jets counts only then.
        static bool Works() { return GameSession.CurrentGameState == GameSession.GameState.Gameplay && Find(); }

        // This PC's own player, or null outside of a ship.
        public static Rigidbody MyBody() { return Find() ? Its.Body.Of(mThrust) : null; }

        // For the log.
        public static string Jets() { return !Works() ? "jets unknown" : Its.Braking.Of(mThrust) ? "braking" : Its.Force.Of(mThrust) != Vector3.zero ? "jets on" : "jets off"; }

        static void Break(Exception e) { Coop.Instance.Blew(sFuse, e); }

        public static Tool Tool()
        {
            try { return !Works() || mHands.IsNothingEquipped || (int)mHands.CurrentEquipment > 4 ? ShipCoop.Tool.None : (Tool)(int)mHands.CurrentEquipment; }
            catch (Exception e) { Break(e); return ShipCoop.Tool.None; }
        }

        public static Push Push()
        {
            try { return Works() ? Read() : ShipCoop.Push.None; }
            catch (Exception e) { Break(e); return ShipCoop.Push.None; }
        }

        static Push Read()
        {
            var push = ShipCoop.Push.None;
            var eyes = LynxCameraController.MainCameraTransform;
            if (eyes == null || LynxControls.Instance == null || Its.Down.Of(mThrust)) return push;
            var force = Its.Force.Of(mThrust);
            if (Its.Braking.Of(mThrust)) { if (Its.Body.Of(mThrust).velocity.sqrMagnitude > 0.01f) push |= ShipCoop.Push.Brake; }
            else if (force.sqrMagnitude > 0.0001f)
            {
                var d = eyes.InverseTransformDirection(force.normalized);
                if (d.z > 0.35f) push |= ShipCoop.Push.Forward; else if (d.z < -0.35f) push |= ShipCoop.Push.Back;
                if (d.y > 0.35f) push |= ShipCoop.Push.Up; else if (d.y < -0.35f) push |= ShipCoop.Push.Down;
                if (d.x > 0.35f) push |= ShipCoop.Push.Right; else if (d.x < -0.35f) push |= ShipCoop.Push.Left;
            }
            var left = LynxControls.Instance.GetInputIsPressed(GameplayActions.GameplayActionSet.RollBodyLeft);
            var right = LynxControls.Instance.GetInputIsPressed(GameplayActions.GameplayActionSet.RollBodyRight);
            if (left && !right) push |= ShipCoop.Push.RollLeft;
            if (right && !left) push |= ShipCoop.Push.RollRight;
            return push | Turning(eyes);
        }
    }
}