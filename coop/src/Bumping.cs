// Players bumping into each other.
//
// Every PC only moves its own player, away from where it shows the others. There is nothing solid on the figures, so parts of
// the ship, tools and the grapple don't notice them. A pair of players starts without it, as they may appear in the same spot,
// and gets it once they are clear of each other. Nothing here does damage.
using System.Collections.Generic;
using UnityEngine;

namespace ShipCoop
{
    public sealed class Bumping
    {
        // The rest is in Dials.Bump, lengths in centimetres.
        const float Jump = 3;                       // metres in one step: put somewhere else, such as after a respawn

        const float Placed = 15;                    // m/s: nobody flies this fast, so this is the same

        sealed class Pair
        {
            public bool On, Touching;
            public Vector3 At, Speed;
            public float Moved, Most, Used, Stuck;
        }

        readonly Coop mCoop;
        readonly Dictionary<int, Pair> mPairs = new Dictionary<int, Pair>();
        readonly List<int> mGone = new List<int>();
        Vector3 mMe; bool mKnown;

        public int Hits, Passed;   // for tests

        public Bumping(Coop coop) { mCoop = coop; }

        public bool IsOn(int player) { Pair pair; return mPairs.TryGetValue(player, out pair) && pair.On; }

        // With the game's physics.
        public void Step()
        {
            var body = Doing.MyBody();
            var eyes = LynxCameraController.MainCameraTransform;
            if (body == null || eyes == null) { mPairs.Clear(); mKnown = false; return; }
            if (mKnown && (eyes.position - mMe).sqrMagnitude > Jump * Jump) foreach (var pair in mPairs.Values) pair.On = pair.Touching = false;
            mMe = eyes.position; mKnown = true;

            var seen = mCoop.Visible();
            mGone.Clear();
            foreach (var id in mPairs.Keys) if (System.Array.IndexOf(seen, id) < 0) mGone.Add(id);
            foreach (var id in mGone) mPairs.Remove(id);   // they start over when they're back
            foreach (var id in seen) With(id, mCoop.BodyOf(id), body, eyes);
        }

        void With(int id, Transform them, Rigidbody body, Transform eyes)
        {
            Pair pair;
            if (!mPairs.TryGetValue(id, out pair)) mPairs[id] = pair = new Pair { At = them.position, Moved = Time.time };
            Follow(pair, them.position);

            var away = Between(eyes.position, eyes.position - eyes.up * Dials.Bump.Tall, them.position, them.position - them.up * Dials.Bump.Tall);
            var far = away.magnitude;
            if (!pair.On)
            {
                if (far < (Dials.Bump.Wide * 2 + Dials.Bump.Clear) / 100) return;
                pair.On = true; pair.Stuck = 0;
                mCoop.Log.LogInfo("Clear of " + mCoop.NameOf(id) + ", bumping is on");
                return;
            }
            var depth = Dials.Bump.Wide * 2 / 100 - far;
            if (depth <= 0) { pair.Touching = false; pair.Stuck = 0; return; }
            pair.Stuck = depth > Dials.Bump.Deep / 100 ? pair.Stuck + Time.fixedDeltaTime : 0;
            if (pair.Stuck > Dials.Bump.Patience) { pair.On = pair.Touching = false; Passed++; mCoop.Log.LogInfo("No room next to " + mCoop.NameOf(id) + ", bumping is off until they are apart"); return; }
            if (!pair.Touching) { pair.Touching = true; pair.Most = pair.Used = 0; Hits++; }
            if (body.isKinematic) return;

            var way = far > 0.01f ? away / far : -eyes.forward;
            var closing = Vector3.Dot(pair.Speed - body.velocity, way);   // m/s towards each other
            pair.Most = Mathf.Min(Dials.Bump.Hardest, Mathf.Max(pair.Most, closing * Dials.Bump.Share / 100));
            var give = Mathf.Clamp(Mathf.Min(closing, pair.Most - pair.Used), 0, Dials.Bump.Stop * Time.fixedDeltaTime);
            pair.Used += give;
            var want = Mathf.Min(Dials.Bump.Part, depth * 5);
            give += Mathf.Clamp(want + closing - give, 0, Dials.Bump.Push * Time.fixedDeltaTime);
            body.AddForce(way * give, ForceMode.VelocityChange);
            View.Did(Cause.Bump, give, null, id);
        }

        // How fast they move, from where they are shown. That changes with the frames, not with the physics.
        static void Follow(Pair pair, Vector3 at)
        {
            var moved = at - pair.At; var time = Time.time - pair.Moved;
            if (moved.sqrMagnitude > Jump * Jump || moved.magnitude > Placed * Mathf.Max(time, 0.05f)) { pair.On = pair.Touching = false; pair.Speed = Vector3.zero; pair.At = at; pair.Moved = Time.time; }
            else if (moved.sqrMagnitude < 1e-8f) { if (time > 0.15f) { pair.Speed = Vector3.zero; pair.Moved = Time.time; } }
            else if (time > 0.001f) { pair.Speed = Vector3.Lerp(pair.Speed, moved / time, 0.5f); pair.At = at; pair.Moved = Time.time; }
        }

        // Metres between the suits of two players, by their eyes. Below 0 they are in each other.
        public static float Gap(Transform a, Transform b) => Between(a.position, a.position - a.up * Dials.Bump.Tall, b.position, b.position - b.up * Dials.Bump.Tall).magnitude - Dials.Bump.Wide * 2 / 100;

        // From the nearest point of the line c-d to the nearest point of a-b.
        public static Vector3 Between(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 u = b - a, v = d - c, w = a - c;
            float uu = Vector3.Dot(u, u), vv = Vector3.Dot(v, v), uv = Vector3.Dot(u, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
            var det = uu * vv - uv * uv;
            var s = det > 1e-5f ? Mathf.Clamp01((uv * vw - uw * vv) / det) : 0.5f;
            var t = Mathf.Clamp01((uv * s + vw) / vv);
            s = Mathf.Clamp01((uv * t - uw) / uu);
            return a + u * s - (c + v * t);
        }
    }

    sealed class BumpingFeature : Feature
    {
        readonly Coop mCoop;
        public BumpingFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Bumping;
        public override When Runs => When.Together;
        public override bool Wanted => mCoop.Level != null && Dials.Bump.Allowed.On;   // the host's rule, which can change at any time
        public override void Update() { if (mCoop.Bump == null) mCoop.Bump = new Bumping(mCoop); }   // also when a test took it away, to begin again
        public override void FixedUpdate() { if (mCoop.Bump != null && mCoop.ShipReady && !Game.Loading) mCoop.Bump.Step(); }
        public override void End() { mCoop.Bump = null; }
    }
}
