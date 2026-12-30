// A body that went limp, or a piece of one: a player's figure with a rigid body for each limb, stiff joints between them and round shapes to touch. What it is made of is worked
// out in Core\Body\Limbs.cs. Hands and the grapple take hold of it as of any loose part. None of the game's scripts is on it.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    public sealed class LimpBody
    {
        public const int Layer = 20;            // the game's "Barge_Salvaged". Hands, the grapple, parts and players meet it; cutters, the game's own blasts and its crushing leave it out
        const float Strongest = 400;            // Nm. How stiff the suit is: Dials.Bodies
        const float MostSpin = 30;              // rad/s. Unity's own limit of 7 would hold back what a blast throws
        const int Finely = 14;                  // how often the physics goes over a body's joints in each step
        const float Unstuck = 1.5f;             // m/s: how fast shapes that are in each other come apart

        public readonly PlayerBody Figure;
        public LimpPlan Plan { get; private set; }
        public readonly Calming Calming = new Calming();
        public Fate Fate { get; private set; } = Fate.Whole;   // what has become of it (Become). Its halves have the same one

        readonly BodyKit mKit;
        readonly Rigidbody[] mLimbs = new Rigidbody[Limbs.Count]; readonly ConfigurableJoint[] mJoints = new ConfigurableJoint[Limbs.Count], mTies = new ConfigurableJoint[Limbs.Count], mLocks = new ConfigurableJoint[Limbs.Count]; readonly GameObject[] mHulls = new GameObject[Limbs.Count];
        Collider[] mTouch = new Collider[0];   // one for each of the plan's shapes
        readonly List<Collider[]> mPast = new List<Collider[]>();   // what it doesn't push for now
        bool mAsleep; int mTuned = Dials.Number;
        static PhysicMaterial sSuit;

        // figure: stands in the scene as it did at that moment. From here on nothing else may pose it. speed: of its middle, in m/s; spin: rad/s about that.
        public LimpBody(BodyKit kit, PlayerBody figure, Vector3 speed, Vector3 spin) : this(kit, figure)
        {
            var middle = Middle();
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null) { mLimbs[i].velocity = speed + Vector3.Cross(spin, Weight(i) - middle); mLimbs[i].angularVelocity = spin; }
        }

        LimpBody(BodyKit kit, PlayerBody figure, Fate fate = null) { mKit = kit; Figure = figure; Fate = fate ?? Fate.Whole; Figure.Root.SetActive(true); Build(); }

        Transform Carries(int limb) { return Figure.Bone(Plan.Bone[limb]); }

        // Makes what isn't there yet, and takes away what the figure doesn't have any more: at the beginning, and after a cut. A limb that is still there keeps its rigid body, so that a hand or a rope keeps its hold.
        void Build()
        {
            var was = Plan; var touched = mTouch; Plan = new LimpPlan(mKit.Body, Figure.Look.Is, Figure.Look.Lump); mTouch = new Collider[Plan.Hulls.Count]; var stays = new bool[Limbs.Count];
            for (var i = 0; i < Limbs.Count; i++) stays[i] = was != null && Limbs.Has(Plan.Has, i) && Plan.Bone[i] == was.Bone[i];
            for (var i = 1; i < Limbs.Count; i++) if (mJoints[i] != null && !(stays[i] && stays[Limbs.Up[i]] && Limbs.Has(Plan.Joined, i))) { UnityEngine.Object.DestroyImmediate(mJoints[i]); mJoints[i] = null; }   // now and not at the end of the frame: the physics may run before that
            for (var i = 1; i < Limbs.Count; i++) if (mLocks[i] != null && !(stays[i] && stays[Limbs.Up[i]] && Limbs.Has(Plan.Joined, i))) Unlock(i);
            for (var i = 1; i < Limbs.Count; i++) if (mTies[i] != null && !(stays[i] && Plan.Tied[i] >= 0 && Plan.Tied[i] == was.Tied[i] && stays[Plan.Tied[i]])) { UnityEngine.Object.DestroyImmediate(mTies[i]); mTies[i] = null; }
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null && !stays[i]) Drop(i);
            Hang();

            var join = false;
            for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(Plan.Has, i)) { if (mLimbs[i] == null) Make(i); join |= Limbs.Has(Plan.Joined, i) && mJoints[i] == null; }
            for (var k = 0; k < mTouch.Length; k++) { var old = was == null ? -1 : was.Hulls.FindIndex(h => h.Same(Plan.Hulls[k])); if (old >= 0 && touched[old] != null) { mTouch[k] = touched[old]; touched[old] = null; } else mTouch[k] = Shape(Plan.Hulls[k]); }
            foreach (var gone in touched) if (gone != null) UnityEngine.Object.DestroyImmediate(gone.gameObject);
            Weigh(); if (join) Joints();
            for (var i = 1; i < Limbs.Count; i++) if (Plan.Tied[i] >= 0 && mTies[i] == null) mTies[i] = Locked(i, Plan.Tied[i]);
            Lock(); Pairs(false);
            foreach (var others in mPast) Ignore(others, true);
        }

        // Frozen: a second joint beside each one keeps it as it is bent now. The first one is made standing, so its spring would pull the body straight, and its limits would work against the second one without end where the pose lies outside them.
        void Lock() { if (Fate.Stiff) for (var i = 1; i < Limbs.Count; i++) if (Limbs.Has(Plan.Joined, i) && mLocks[i] == null) { mLocks[i] = Locked(i, Limbs.Up[i]); mLocks[i].projectionDistance = 0.005f; mLocks[i].projectionAngle = 1; if (mJoints[i] != null) Bends(i); } }   // closer than cloth: also a hard pull bends nothing that anybody could see
        void Unlock(int limb) { if (mLocks[limb] != null) UnityEngine.Object.DestroyImmediate(mLocks[limb]); mLocks[limb] = null; }

        // Such a joint keeps two limbs as they lay when it was made. So once they were put somewhere else, those of the cloth and those of the frost are made anew.
        void Relock()
        {
            for (var i = 1; i < Limbs.Count; i++) { Unlock(i); if (mTies[i] != null) { UnityEngine.Object.DestroyImmediate(mTies[i]); mTies[i] = Locked(i, Plan.Tied[i]); } }
            Lock();
        }

        // Which of its own shapes push each other. In a frozen body none do: a hand that lies in the belly's shape would work against the locked joints for good. all: also those that do again.
        void Pairs(bool all)
        {
            for (var a = 0; a < mTouch.Length; a++) for (var b = a + 1; b < mTouch.Length; b++) { var through = Fate.Stiff || Plan.Through(Plan.Hulls[a], Plan.Hulls[b]); if (through || all) Physics.IgnoreCollision(mTouch[a], mTouch[b], through); }
        }

        // Limits count from how the bodies stand when a joint is made, so it is made standing. Nobody sees that: the pose is back before this frame is drawn.
        void Joints()
        {
            var at = new Vector3[Limbs.Count]; var turned = new Quaternion[Limbs.Count];
            for (var i = 0; i < Limbs.Count; i++)
            {
                if (mLimbs[i] == null) continue;
                var bone = Carries(i); at[i] = bone.position; turned[i] = bone.rotation;
                bone.localPosition = BodyMeshes.V(mKit.Body.SkinAt[Plan.Bone[i]]); bone.localRotation = BodyMeshes.V(mKit.Body.SkinTurned[Plan.Bone[i]]);
            }
            for (var i = 1; i < Limbs.Count; i++) if (Limbs.Has(Plan.Joined, i) && mJoints[i] == null) Join(i);
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null) { Carries(i).SetPositionAndRotation(at[i], turned[i]); mLimbs[i].position = at[i]; mLimbs[i].rotation = turned[i]; }   // both, or it would be drawn half way from where it stood
        }

        void Drop(int limb)
        {
            foreach (var joint in mLimbs[limb].GetComponents<Joint>()) UnityEngine.Object.DestroyImmediate(joint);   // also one that the game has put there: the body can't go before it
            UnityEngine.Object.DestroyImmediate(mLimbs[limb]); UnityEngine.Object.DestroyImmediate(mHulls[limb]); mLimbs[limb] = null; mHulls[limb] = null; mJoints[limb] = mTies[limb] = mLocks[limb] = null;
        }

        // The bones that carry a limb come out of each other, so that no limb moves another one but through its joint. All other bones go with their limb, as they are bent now.
        void Hang()
        {
            for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(Plan.Has, i)) Carries(i).SetParent(Figure.Root.transform, true);
            for (var b = 1; b < Bones.All; b++)
            {
                var limb = Plan.Limb[b]; if (limb < 0 || b == Plan.Bone[limb]) continue;
                var up = b; while (up >= 0 && up != Plan.Bone[limb] && Plan.Limb[up] == limb) up = Bones.Up[up];
                if (up != Plan.Bone[limb]) Figure.Bone(b).SetParent(Carries(limb), true);   // it lies above the bone that carries its limb: a neck that stayed with the head
            }
        }

        void Make(int limb)
        {
            var bone = Carries(limb); mHulls[limb] = new GameObject("touch") { layer = Layer }; mHulls[limb].transform.SetParent(bone, false);
            var body = mLimbs[limb] = bone.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false; body.drag = body.angularDrag = Limbs.Drag; body.maxAngularVelocity = MostSpin; body.maxDepenetrationVelocity = Unstuck;
            body.solverIterations = Fate.Stiff ? Finely * 3 : Finely; body.solverVelocityIterations = 4; body.interpolation = RigidbodyInterpolation.Interpolate; body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        Collider Shape(LimpHull h)
        {
            if (sSuit == null) sSuit = new PhysicMaterial("ShipCoop suit") { dynamicFriction = 0.5f, staticFriction = 0.6f, bounciness = 0.05f, hideFlags = HideFlags.HideAndDontSave };
            var one = new GameObject("shape") { layer = Layer }; one.transform.SetParent(mHulls[h.Limb].transform, false); var along = BodyMeshes.V(h.To - h.From);
            one.transform.localPosition = BodyMeshes.V(P3.Mix(h.From, h.To, 0.5f));
            if (along.sqrMagnitude > 1e-6f) one.transform.localRotation = Quaternion.FromToRotation(Vector3.up, along);
            var c = one.AddComponent<CapsuleCollider>(); c.radius = h.Radius; c.height = along.magnitude + h.Radius * 2; c.sharedMaterial = sSuit; return c;
        }

        void Join(int limb)
        {
            int bone = Plan.Bone[limb], up = Plan.Bone[Limbs.Up[limb]]; var skin = mKit.Body; var back = skin.SkinTurned[bone].Back;
            var j = mJoints[limb] = mLimbs[limb].gameObject.AddComponent<ConfigurableJoint>();
            // Its own X is the line from left to right and its Y the one to the front. So Y is to the side, and Z about the limb.
            j.axis = BodyMeshes.V(back * P3.Right); j.secondaryAxis = BodyMeshes.V(back * P3.Ahead);
            j.autoConfigureConnectedAnchor = false; j.connectedBody = mLimbs[Limbs.Up[limb]]; j.anchor = Vector3.zero; j.connectedAnchor = BodyMeshes.V(skin.SkinTurned[up].Back * (skin.SkinAt[bone] - skin.SkinAt[up]));
            j.rotationDriveMode = RotationDriveMode.Slerp; Bends(limb); j.projectionDistance = 0.02f; j.projectionAngle = 5; j.enablePreprocessing = false;
        }

        // How far a joint bends and how hard the suit pulls it back, always by what has become of it. So a broken one stays broken when somebody turns a dial.
        void Bends(int limb)
        {
            var j = mJoints[limb]; var to = Fate.Gives(limb); var bend = !Limbs.Has(Fate.Broken, limb) ? Limbs.Bends[limb] : to.Length > 0 ? Limbs.Bends[limb].Around(to) : Limbs.Bends[limb].Broken;
            // Unity counts how far the other body has turned as seen from this one, so low and high change places.
            j.lowAngularXLimit = new SoftJointLimit { limit = -bend.High }; j.highAngularXLimit = new SoftJointLimit { limit = -bend.Low };
            j.angularYLimit = new SoftJointLimit { limit = bend.Side }; j.angularZLimit = new SoftJointLimit { limit = bend.Twist };
            // In a frozen one the lock holds everything (Lock), and this joint nothing at all. When it still held the place, both asked for their errors to be put right, and a forearm that was pulled with 600 N gave way by 11 degrees (run 133, 2026-12-29). A body from an earlier shift may not even have come to rest: its places are kept to 2 mm (Brief), the lock takes them as they are, and this joint would close the gaps (run 50).
            var ice = Fate.Stiff && mLocks[limb] != null; j.xMotion = j.yMotion = j.zMotion = ice ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Locked; j.projectionMode = ice ? JointProjectionMode.None : JointProjectionMode.PositionAndRotation;
            j.angularXMotion = j.angularYMotion = j.angularZMotion = Fate.Stiff ? ConfigurableJointMotion.Free : ConfigurableJointMotion.Limited; j.slerpDrive = Spring(limb); j.targetRotation = Aims(to);
        }

        // After somebody else has pulled at a joint: as the suit, or what broke it, holds it.
        public void Rests(int limb) { var j = mJoints[limb]; if (j == null) return; j.targetRotation = Aims(Fate.Gives(limb)); j.slerpDrive = Spring(limb); }

        // Where a joint is drawn to, as Limbs.Bent counts it. Unity counts the other way round.
        public static Quaternion Aims(P3 to) { var turn = BodyMeshes.V(to); return Quaternion.AngleAxis(-turn.magnitude, turn.normalized); }

        // How hard it is to turn about a joint, with all that hangs on it, in kg m². With this in its spring a head and a leg are equally quick.
        public float Heavy(int limb)
        {
            var j = mJoints[limb]; var at = mLimbs[limb].position + mLimbs[limb].rotation * j.anchor;
            return Mathf.Max(Heavy(limb, at, j.transform.TransformDirection(j.axis).normalized), Heavy(limb, at, j.transform.TransformDirection(j.secondaryAxis).normalized));
        }

        float Heavy(int limb, Vector3 at, Vector3 way)
        {
            var sum = 0f;
            for (var i = limb; i < Limbs.Count; i++)
            {
                var on = i; while (on > limb && mJoints[on] != null) on = Limbs.Up[on]; var body = mLimbs[i]; if (on != limb || body == null) continue;
                var axes = Quaternion.Inverse(body.rotation * body.inertiaTensorRotation) * way; var hard = body.inertiaTensor; sum += hard.x * axes.x * axes.x + hard.y * axes.y * axes.y + hard.z * axes.z * axes.z + body.mass * Vector3.Cross(way, body.worldCenterOfMass - at).sqrMagnitude;
            }
            return sum;
        }

        double mSnaps;                            // until when a blow drives what it broke (Snap), by Time.timeAsDouble, or 0

        // A broken joint is driven to where the blow bends it, and then hangs loosely around that. Without a blow that somebody knows it has no spring at all. What slows it down stays, or the limb would swing for long.
        JointDrive Spring(int limb)
        {
            float spring = 0, damper = 0, most = Strongest; var gives = Limbs.Has(Fate.Broken, limb) && Fate.Gives(limb).Length > 0; if (gives && mSnaps > 0) { Snap.Drive(Snap.Lasts - (float)(mSnaps - Time.timeAsDouble), Heavy(limb), out spring, out damper); most = float.MaxValue; }
            var stiff = Fate.Stiff ? 0 : Dials.Bodies.Stiff * Limbs.Bends[limb].Stiff; return new JointDrive { positionSpring = Mathf.Max(spring, gives ? stiff * Dials.Deaths.BreaksHold / 100 : Limbs.Has(Fate.Broken, limb) ? 0 : stiff), positionDamper = Mathf.Max(damper, stiff * Dials.Bodies.Damp / 100), maximumForce = most };
        }

        // Somebody turned a dial: what was made with the old number gets the new one. A tie is stiffer than any suit, and stays.
        void Tuned()
        {
            mTuned = Dials.Number; mAsleep = false; Weigh();
            for (var i = 0; i < Limbs.Count; i++) { if (mLimbs[i] != null) { mLimbs[i].drag = mLimbs[i].angularDrag = Calming.Calm ? Limbs.LateDrag : Limbs.Drag; mLimbs[i].WakeUp(); } if (mJoints[i] != null) mJoints[i].slerpDrive = Spring(i); }
        }

        void Weigh()
        {
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null) { mLimbs[i].mass = Plan.Mass[i] * Dials.Bodies.Weight / 100; mLimbs[i].centerOfMass = BodyMeshes.V(Plan.Middle[i]); mLimbs[i].ResetInertiaTensor(); }
        }

        // As the two lie now, and nothing bends there any more: held by the cloth alone, or frozen.
        ConfigurableJoint Locked(int limb, int to)
        {
            var j = mLimbs[limb].gameObject.AddComponent<ConfigurableJoint>(); j.connectedBody = mLimbs[to]; j.xMotion = j.yMotion = j.zMotion = j.angularXMotion = j.angularYMotion = j.angularZMotion = ConfigurableJointMotion.Locked;
            j.projectionMode = JointProjectionMode.PositionAndRotation; j.projectionDistance = 0.02f; j.projectionAngle = 5; j.enablePreprocessing = false; return j;
        }

        // ---- Limb by limb. Null for one that isn't here, and the joint also for one that hangs on nothing

        public Rigidbody Limb(int limb) { return mLimbs[limb]; }
        public ConfigurableJoint Joint(int limb) { return mJoints[limb]; }
        public GameObject Hull(int limb) { return mHulls[limb]; }

        Vector3 Weight(int limb) { return Carries(limb).TransformPoint(BodyMeshes.V(Plan.Middle[limb])); }

        // Of its weight.
        public Vector3 Middle()
        {
            var sum = Vector3.zero; var mass = 0f;
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null) { sum += Weight(i) * Plan.Mass[i]; mass += Plan.Mass[i]; }
            return sum / mass;
        }

        // Whether this player has it in a hand or on the grapple.
        public bool Held { get { foreach (var limb in mLimbs) if (limb != null && Sharing.InHand(limb)) return true; return false; } }

        // While its player still looks out of it, their own collider would push it away from there. And two pieces are in each other where they were cut.
        // Whoever has it in their hand may ask for the same (Grasping.cs), so what somebody else still wants stays.
        public void Through(Collider[] others, bool through) { if (through) mPast.Add(others); else mPast.Remove(others); Ignore(others, through); if (!through) foreach (var still in mPast) Ignore(still, true); }

        // Whether one of its shapes is in one of these, which it goes through. For those nearby that is said again where Unity has forgotten it, as it does for a shape that was switched off meanwhile. Only there: it could wake the body.
        public bool Within(Collider[] others)
        {
            var within = false;
            foreach (var b in others)
            {
                if (b == null || b.isTrigger || !b.enabled || !b.gameObject.activeInHierarchy || Physics.GetIgnoreLayerCollision(Layer, b.gameObject.layer)) continue; var box = b.bounds; box.Expand(0.1f);
                foreach (var a in mTouch)
                {
                    if (a == null || !box.Intersects(a.bounds)) continue; if (!Physics.GetIgnoreCollision(a, b)) Physics.IgnoreCollision(a, b, true);
                    within |= Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out _);
                }
            }
            return within;
        }
        public bool Has(Collider shape) => Array.IndexOf(mTouch, shape) >= 0;
        public Collider[] Touch => (Collider[])mTouch.Clone();   // for whoever keeps it: the next cut takes shapes out of ours
        void Ignore(Collider[] others, bool through) { foreach (var a in mTouch) foreach (var b in others) if (a != null && b != null && b.enabled && b.gameObject.activeInHierarchy) Physics.IgnoreCollision(a, b, through); }

        // One of its shapes in the world, for whoever aims at it.
        public void Stands(LimpHull hull, out P3 from, out P3 to) { var t = Carries(hull.Limb); from = BodyMeshes.P(t.TransformPoint(BodyMeshes.V(hull.From))); to = BodyMeshes.P(t.TransformPoint(BodyMeshes.V(hull.To))); }

        // ---- What happens to it

        // It came apart into these. It goes on as the one that this player holds, or else as the one with the hips; the others are new and go on from where they were. All come back in the same order.
        public LimpBody[] Part(BodyLook[] looks)
        {
            var held = Array.FindIndex(mLimbs, l => l != null && Sharing.InHand(l)); var keep = held < 0 ? -1 : Array.FindIndex(looks, l => l.Is.Has(Plan.Bone[held]));
            if (keep < 0) keep = Mathf.Max(0, Array.FindIndex(looks, l => l.Is.Has(Bones.Pelvis)));
            var middle = new Vector3[Limbs.Count]; var speed = new Vector3[Limbs.Count]; var spin = new Vector3[Limbs.Count];
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null) { middle[i] = Weight(i); speed[i] = mLimbs[i].velocity; spin[i] = mLimbs[i].angularVelocity; }
            var here = Plan.Has; var figures = new PlayerBody[looks.Length]; var pieces = new LimpBody[looks.Length]; pieces[keep] = this;
            try
            {
                for (var i = 0; i < looks.Length; i++) if (i != keep) figures[i] = Figure.Sibling(looks[i]);   // all of them before this one changes
                Figure.Wear(looks[keep]); Fit(); if (Figure.By == SeenBy.Limp && !looks[keep].Is.Has(Bones.Head)) Figure.See(SeenBy.Others);   // its player looks out of the one with the head
                for (var i = 0; i < looks.Length; i++) if (i != keep) pieces[i] = new LimpBody(mKit, figures[i], Fate);
            }
            catch { foreach (var f in figures) if (f != null) f.Destroy(); throw; }
            // Each limb as fast as that place on it was before.
            foreach (var piece in pieces) for (var i = 0; i < Limbs.Count; i++)
            {
                if (piece.mLimbs[i] == null) continue;
                var from = Limbs.Has(here, i) ? i : Array.FindIndex(middle, m => m != Vector3.zero);   // not to be expected: a limb that wasn't there
                piece.mLimbs[i].velocity = speed[from] + Vector3.Cross(spin[from], piece.Weight(i) - middle[from]); piece.mLimbs[i].angularVelocity = spin[from];
            }
            return pieces;
        }

        // What has become of it (Fate.cs), until this is said again. pose: it is put into that first, where it is, or null for as it lies now. Only what changes is touched, and nothing is
        // worked out for it afterwards.
        public void Become(Fate fate, BodyPose pose = null)
        {
            Fate = fate; if (!fate.Stiff) for (var i = 1; i < Limbs.Count; i++) Unlock(i);
            if (pose == null) Lock();
            else { Pose(out var place, out var facing); var stands = new Joints(mKit.Body); stands.Set(pose); stands.All(out var at, out var turned); Put(b => at[b], b => turned[b], place, facing); Relock(); }
            mSnaps = fate.Broken != 0 ? Time.timeAsDouble + Snap.Lasts : 0; for (var i = 1; i < Limbs.Count; i++) if (mJoints[i] != null) Bends(i);
            foreach (var body in mLimbs) if (body != null) body.solverIterations = fate.Stiff ? Finely * 3 : Finely;   // a hard pull at a hand goes through three locks
            Pairs(true); Figure.Wears(fate.Coat); Stir();   // one that sleeps doesn't notice that its joints have changed
        }

        // Its bones, as the body's own space has them. Those that carry a limb first, as the others go along with them.
        void Put(Func<int, P3> at, Func<int, Q4> turned, Vector3 place, Quaternion facing)
        {
            foreach (var carry in new[] { true, false }) for (var b = 0; b < Bones.All; b++) if (Plan.Limb[b] >= 0 && b == Plan.Bone[Plan.Limb[b]] == carry) Figure.Bone(b).SetPositionAndRotation(place + facing * BodyMeshes.V(at(b)), facing * BodyMeshes.V(turned(b)));
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null) { mLimbs[i].position = Carries(i).position; mLimbs[i].rotation = Carries(i).rotation; }   // both, as in Joints
        }

        // Its figure has less on it than before, or was cut without this being asked.
        public void Fit() { Build(); Stir(); }

        // Something has touched it, so it drifts freely again.
        public void Stir() { Calming.Again(); mAsleep = false; foreach (var limb in mLimbs) if (limb != null) { limb.drag = limb.angularDrag = Limbs.Drag; limb.WakeUp(); } }

        public void Push(Vector3 speed) { foreach (var limb in mLimbs) if (limb != null) limb.velocity += speed; }

        // A beam's push on one limb, where it goes in. push: Ns, but only so many that this place starts no faster than most, in m/s. A push beside the limb's middle also turns it, and then it takes fewer.
        public void Hit(int limb, Vector3 at, Vector3 way, float push, float most)
        {
            var body = mLimbs[limb]; if (body == null) return;
            at += body.position - body.transform.position;   // from where it is drawn, which is up to a physics step behind, to where it is
            var arm = at - body.worldCenterOfMass; var axes = body.rotation * body.inertiaTensorRotation; var turns = Quaternion.Inverse(axes) * Vector3.Cross(arm, way); var hard = body.inertiaTensor;
            var each = 1 / body.mass + Vector3.Dot(way, Vector3.Cross(axes * new Vector3(turns.x / hard.x, turns.y / hard.y, turns.z / hard.z), arm));   // m/s of that place for each Ns
            Stir(); body.AddForceAtPosition(way * Mathf.Min(push, most / each), at, ForceMode.Impulse);   // Calming by itself sees nothing in it: the whole body gets less than its Knock
        }

        public float Mass => Plan.Mass.Sum();

        // speed: right where it is, less further away, and nothing at reach. Speeds and not the game's forces: those are for things of any weight, and a forearm would fly off at 28 times the speed of a whole body.
        public void Blast(Vector3 at, float speed, float reach)
        {
            for (var i = 0; i < Limbs.Count; i++)
            {
                if (mLimbs[i] == null) continue;
                var away = Weight(i) - at; var far = away.magnitude; if (far >= reach) continue;
                mLimbs[i].velocity += (far < 0.01f ? Vector3.up : away / far) * (speed * (1 - far / reach));
            }
        }

        // The broken joints, as the blow drives them just now, or as they hang around that later.
        void Holds() { for (var i = 1; i < Limbs.Count; i++) if (mJoints[i] != null && Limbs.Has(Fate.Broken, i)) mJoints[i].slerpDrive = Spring(i); }

        // Every second physics step: whether it calms down. A body at rest costs next to nothing.
        public void Look(double now, bool held)
        {
            if (mSnaps > 0) { if (Time.timeAsDouble >= mSnaps) mSnaps = 0; Holds(); }
            if (mTuned != Dials.Number) Tuned();
            var sum = Vector3.zero; float mass = 0, fastest = 0, turns = 0;
            for (var i = 0; i < Limbs.Count; i++) if (mLimbs[i] != null) { var speed = mLimbs[i].velocity; sum += speed * Plan.Mass[i]; mass += Plan.Mass[i]; fastest = Mathf.Max(fastest, speed.magnitude); turns = Mathf.Max(turns, mLimbs[i].angularVelocity.magnitude); }
            var calm = Calming.Calm; Calming.Look(now, BodyMeshes.P(sum / mass), fastest, turns, held);
            if (Calming.Calm != calm) foreach (var limb in mLimbs) if (limb != null) limb.drag = limb.angularDrag = Calming.Calm ? Limbs.LateDrag : Limbs.Drag;
            if (!Calming.Rests) { mAsleep = false; return; }
            if (mAsleep) return;
            mAsleep = true; foreach (var limb in mLimbs) if (limb != null) { limb.velocity = limb.angularVelocity = Vector3.zero; limb.Sleep(); }
        }

        // ---- Looking out of it, and how it lies there

        public bool HasHead => Plan.Limb[Bones.Head] >= 0;
        public Vector3 Eyes => Figure.Bone(Bones.Head).TransformPoint(BodyMeshes.V(mKit.Body.Eyes - mKit.Body.Rest[Bones.Head]));
        public Quaternion View => Figure.Bone(Bones.Head).rotation;

        // The pose to send, to keep, or to cut it in. place, facing: where the body's own space is then.
        public BodyPose Pose(out Vector3 place, out Quaternion facing)
        {
            var at = new P3[Bones.All]; var turned = new Q4[Bones.All];
            for (var b = 0; b < Bones.All; b++) { at[b] = BodyMeshes.P(Figure.Bone(b).position); turned[b] = BodyMeshes.P(Figure.Bone(b).rotation); }
            var pose = LimpPlan.Stands(mKit.Body, Figure.Look.Is, at, turned, out var p, out var f); place = BodyMeshes.V(p); facing = BodyMeshes.V(f); return pose;
        }

        // Where its limbs are, the lowest first: to say it (BodyMoves), or to keep it.
        public Brief[] Says() => mLimbs.Where(l => l != null).Select(l => new Brief { At = Vectors.V(l.worldCenterOfMass), Turn = Vectors.R(l.rotation), Speed = Vectors.V(l.velocity), Spin = Vectors.V(l.angularVelocity) }).ToArray();

        // Lies there from now on, as Says had it: a body that is made again.
        public void Lies(Brief[] at, bool rests)
        {
            var k = 0;
            for (var i = 0; i < Limbs.Count; i++)
            {
                var limb = mLimbs[i]; if (limb == null) continue; var to = at[k++]; var turn = Vectors.Q(to.Turn); var place = Vectors.V(to.At) - turn * BodyMeshes.V(Plan.Middle[i]);
                Carries(i).SetPositionAndRotation(place, turn); limb.position = place; limb.rotation = turn; limb.velocity = Vectors.V(to.Speed); limb.angularVelocity = Vectors.V(to.Spin);   // both, as in Joints
            }
            Relock(); if (mSnaps > 0) { mSnaps = 0; Holds(); }   // it lies as it should already, and one that still drifts would get a kick
            if (rests) foreach (var limb in mLimbs) if (limb != null) { limb.velocity = limb.angularVelocity = Vector3.zero; limb.Sleep(); }
        }

        // For the log and the tests: how far the joint that is furthest open is open, in metres.
        public float Apart()
        {
            var most = 0f; for (var i = 1; i < Limbs.Count; i++) if (mJoints[i] != null) most = Mathf.Max(most, Vector3.Distance(mJoints[i].transform.position, mJoints[i].connectedBody.transform.TransformPoint(mJoints[i].connectedAnchor)));
            return most;
        }

        public void Destroy() { Figure.Destroy(); }
    }
}
