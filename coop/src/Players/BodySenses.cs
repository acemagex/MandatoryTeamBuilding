// What a body has to know about the world around it: how near a wall is to its feet, which one it is about to fly into, and where its hands are on the part or the player it holds.
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace ShipCoop
{
    public sealed class BodySenses
    {
        const float Every = 0.1f;        // seconds between two looks for a wall: the feet take longer than that to come up
        const float Legs = 1.1f, Fast = 4;   // metres from the hips to the boots, and m/s: a wall is seen in time by whoever comes no faster
        const float Free = 99;
        const float Ball = 0.3f;         // metres around the eyes: the game's own shape for a player, and all of them that strikes the hull
        const float Palm = 0.09f;        // from the wrist to the middle of the palm
        const float Tips = 0.25f;        // and to the end of the longest finger. Close up the hand stays between the shoulder and the place
        const float Near = 1.6f;         // from the shoulder: further than this it isn't in the hands but on a grapple, or thrown
        const float Beside = 0.08f;      // metres: two hands on one spot lie this far to its left and right, or they would be in each other
        const float Again = 0.2f;        // seconds until the hands are looked for again: a part may come within reach only after it was taken

        float mNext, mRoom; Vector3 mWall;
        GameObject mPart; Transform mOn; // what this player holds, and what it moves with
        bool mHands; float mNextLook; int mNumber;
        Vector3 mRight, mLeft;           // where the wrists are, in the space of what it moves with
        readonly Clasp mClaspRight = new Clasp(Beyond), mClaspLeft = new Clasp(Beyond); bool mNoClasp;   // and on another player. No more of that when it went wrong once
        static void Beyond(Action work) => Task.Run(work);   // off the game's own thread
        public static double Longest;    // ms that the hands on another player have taken of one frame, for tests
        static readonly Collider[] sNear = new Collider[128]; static readonly RaycastHit[] sAhead = new RaycastHit[128];

        int mWalls; readonly LineMeets mMeets;
        public BodySenses() { mMeets = Between; }
        // Past what is no wall it looks on: a part that floats about, by its weight as in Debris, and what this player carries.
        bool Between(P3 from, P3 to, out P3 at, out P3 out_)
        {
            at = out_ = new P3(); Vector3 start = BodyMeshes.V(from), end = BodyMeshes.V(to), way = (end - start).normalized;
            for (var i = 0; i < 4 && Vector3.Dot(end - start, way) > 0 && Physics.Linecast(start, end, out var hit, mWalls, QueryTriggerInteraction.Ignore); i++)
            {
                if (Debris.Hard(hit.collider) >= 1 && !Carried(hit)) { at = BodyMeshes.P(hit.point); out_ = BodyMeshes.P(hit.normal); return true; }
                start = hit.point + way * 0.01f;
            }
            return false;
        }
        bool Carried(RaycastHit hit) => mPart != null && mOn != null && hit.transform.IsChildOf(mOn);   // what they carry flies along

        // A body that starts anew looks at once.
        public void Reset() { mNext = 0; mPart = null; mHands = false; mHoldsOn.Reset(); mClaspRight.Off(); mClaspLeft.Off(); }

        // How near a wall is below the hips, and which way. walls: the layers that count, the same as for the cutter's beam. 0: don't look.
        public void Walls(ref BodyInput now, PlayerBody body, int walls)
        {
            if (walls == 0 || !body.Motion.Known) return;
            if (Time.time >= mNext || Time.time <= mNext - Every * 2) { mNext = Time.time + Every; Look(body, walls); }
            now.Room = mRoom; now.Wall = BodyMeshes.P(mWall); Ahead(ref now, body, walls); if (!now.Exact) { mWalls = walls; now.Behind = body.Motion.Rear(now.Eyes, mMeets); }   // the own body stays at its eyes
        }

        // Nothing that comes at somebody who hangs still: this looks only where they fly. Slower than a blow can be felt, arms and legs do nothing either.
        void Ahead(ref BodyInput now, PlayerBody body, int walls)
        {
            Vector3 goes = BodyMeshes.V(body.Motion.Speed), way = goes.normalized; var least = BodyFeel.Now.BlowFrom;
            if (goes.magnitude <= least) return; var count = Physics.SphereCastNonAlloc(BodyMeshes.V(now.Eyes), Ball, way, sAhead, goes.magnitude * BodyMotion.MakesRoom * 2, walls, QueryTriggerInteraction.Ignore);
            // The first that would strike hard enough to be felt, by the same rule as in Debris: not a screw that floats before the hull. What the ball touches already has struck, and the body is told that there is such a thing. Unity gives a distance of 0 for that, and no side.
            var touches = false;
            for (var i = 0; i < count; i++)
            {
                var hit = sAhead[i]; if (Carried(hit)) continue; var at = hit.distance <= 0;
                var meets = hit.rigidbody == null ? goes : goes - hit.rigidbody.velocity; var fast = Vector3.Dot(meets, way); if (Vector3.Dot(meets, at ? way : -hit.normal) * Debris.Hard(hit.collider) <= least || fast <= least) continue; if (at) { touches = true; continue; }
                var soon = Mathf.Max(0.001f, hit.distance / fast); if (now.Soon.In > 0 && now.Soon.In <= soon) continue;
                now.Soon = new Soon { In = soon, Far = Ball, Off = hit.distance * Vector3.Dot(way, -hit.normal), Out = BodyMeshes.P(hit.normal), Goes = BodyMeshes.P(way * hit.distance) };
            }
            now.Soon.Touches = touches;
        }

        void Look(PlayerBody body, int walls)
        {
            Vector3 eyes = body.Eyes, hips = body.Bone(Bones.Pelvis).position; var far = Legs + Fast * BodyFeel.Now.TuckSoon;
            mRoom = Free; mWall = Vector3.zero;
            // The hips themselves can be in a wall that the eyes are close to, and a line that starts in a wall doesn't see it.
            if (Physics.Linecast(eyes, hips, walls, QueryTriggerInteraction.Ignore)) { mRoom = 0.01f; return; }
            var down = -body.Bone(Bones.Pelvis).up; if (!Physics.Raycast(hips, down, out var hit, far, walls, QueryTriggerInteraction.Ignore)) return;
            // Straight to the wall. One that runs along the legs, more than in front of them, counts as if it stood across: no lifting would bring them away from it.
            var steep = Vector3.Dot(down, -hit.normal); if (steep > 0.5f) mWall = -hit.normal; else steep = 1;
            mRoom = Mathf.Max(0.01f, hit.distance * steep);
        }

        // Holding on to something that doesn't move, and pushing off from it. After Holds with the part, which finds out what it hangs on.
        public void Braces(PlayerBody body, Push push, double time)
        {
            if (!body.Motion.Known) { mHoldsOn.Reset(); return; }
            var on = mPart == null || mOn == null ? null : mOn.GetComponentInParent<Rigidbody>(); var still = mHands && (on == null || on.isKinematic || on.mass >= HoldsOn.Heavy);
            if (mHoldsOn.Step(still, body.Motion.Speed, BodyInput.Uses(push), time)) body.Clips.PushesOff();
            if (mHoldsOn.Holds) body.Is |= BodyState.Bracing; else if (mBraces) body.Is &= ~BodyState.Bracing;   // a test can say it too
            mBraces = mHoldsOn.Holds;
        }
        readonly HoldsOn mHoldsOn = new HoldsOn(); bool mBraces;

        // part: what this player has in their hands, or null. The places are found once, when they take hold of it, and then go with the part.
        public void Holds(ref BodyInput now, GameObject part, PlayerBody body)
        {
            if (part == null) { mPart = null; mHands = false; return; }
            now.Busy = true;
            if (!body.Motion.Known) return;   // the shoulders aren't anywhere yet
            Vector3 right = body.Bone(Bones.RightShoulder).position, left = body.Bone(Bones.LeftShoulder).position;
            if (part != mPart) { mPart = part; mHands = false; mNextLook = 0; }
            if (mHands && (mOn == null || Far(mRight, right) || Far(mLeft, left))) mHands = false;
            if (!mHands && Time.time >= mNextLook)
            {
                mNextLook = Time.time + Again; mNumber++;
                // The part itself is often only one of many that move together, and may have no shape of its own.
                var all = part.GetComponentInParent<Rigidbody>(); mOn = all != null ? all.transform : part.transform;
                var eyes = BodyMeshes.V(now.Eyes); var view = BodyMeshes.V(now.View);
                mHands = Find(all, eyes + view * new Vector3(0.18f, -0.25f, 0.45f), right, out mRight) && Find(all, eyes + view * new Vector3(-0.18f, -0.25f, 0.45f), left, out mLeft);
            }
            if (!mHands) return;
            now.LeftHand = On(mLeft);
            if (!now.Tool) now.RightHand = On(mRight);
        }

        // The hands on a player that they hold (Grasping.cs), after those on a part. A hand that has a tool or a part keeps it. girth: of the suit, or null.
        public void Holds(ref BodyInput now, Grasping grasp, int holder, PlayerBody body, Girth girth)
        {
            if (grasp == null || !body.Motion.Known) return; var start = Timing.Start();
            Grip right = now.RightHand.On || now.Tool ? default : Hand(grasp, holder, false, body, girth, now.Seconds), left = now.LeftHand.On ? default : Hand(grasp, holder, true, body, girth, now.Seconds);
            if (!right.On) mClaspRight.Off();
            if (!left.On) mClaspLeft.Off();
            if (!left.On && !right.On) return;
            Longest = Math.Max(Longest, (Timing.Start() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency); Timing.Stop("mod: hands on a player", start);
            now.Busy = true;
            // Those that lie flat go beside each other by themselves. Another number, so that the first hand moves over when the second one comes.
            if (left.On && right.On) { var aside = now.View * new P3(Beside, 0, 0); if (!left.Turned) { left.At -= aside; left.Number++; } if (!right.Turned) { right.At += aside; right.Number++; } }
            if (left.On) now.LeftHand = left;
            if (right.On) now.RightHand = right;
        }

        // It lies flat on their suit. On one that can't bend here, or is still too far away for that, the arm stretches out towards the place and the fingertips end there. The numbers begin far below those for parts, which count up from 1, and those for stumps just below 0.
        Grip Hand(Grasping grasp, int holder, bool left, PlayerBody body, Girth girth, float seconds)
        {
            if (!grasp.HandOn(holder, left, out var place, out var number, out var on, out var bone, out var at)) return default;
            var back = body.Bone(left ? Bones.LeftShoulder : Bones.RightShoulder).position - place; if (back.sqrMagnitude > Near * Near) return default;
            if (on != null && girth != null && !mNoClasp)
                try { if ((left ? mClaspLeft : mClaspRight).On(girth, on.Motion, body.Motion, bone, at, number, !left, left ? mClaspRight : mClaspLeft, seconds, out var grip, on.Look.Is)) return grip; }
                catch (Exception e) { mNoClasp = true; mClaspRight.Off(); mClaspLeft.Off(); Coop.Instance.Log.LogWarning("The hands of player " + holder + " don't lie flat on whom they hold any more, they only reach for them: " + e); }
            return new Grip { On = true, Number = int.MinValue + number * 2, At = BodyMeshes.P(place + back.normalized * Mathf.Min(Tips, back.magnitude / 2)) };
        }

        bool Far(Vector3 at, Vector3 shoulder) { return (mOn.TransformPoint(at) - shoulder).sqrMagnitude > Near * Near; }

        Grip On(Vector3 at) { return new Grip { On = true, Number = mNumber, At = BodyMeshes.P(mOn.TransformPoint(at)) }; }

        bool Find(Rigidbody all, Vector3 from, Vector3 shoulder, out Vector3 at)
        {
            var best = float.MaxValue; var point = Vector3.zero;
            var count = Physics.OverlapSphereNonAlloc(from, Near, sNear, ~0, QueryTriggerInteraction.Ignore);
            // In the thick of a ship there can be more than that, and Unity leaves out any of them.
            var near = sNear; if (count == sNear.Length) { near = mOn.GetComponentsInChildren<Collider>(); count = near.Length; }
            for (var i = 0; i < count; i++)
            {
                var c = near[i]; if (!c.enabled || c.isTrigger) continue;
                if (all != null ? c.attachedRigidbody != all : !c.transform.IsChildOf(mOn)) continue;
                // Unity finds the nearest point only on shapes without a hollow.
                var p = c is MeshCollider mesh && !mesh.convex ? c.bounds.ClosestPoint(from) : c.ClosestPoint(from);
                var d = (p - from).sqrMagnitude; if (d < best) { best = d; point = p; }
            }
            System.Array.Clear(sNear, 0, sNear.Length);
            var back = shoulder - point;
            at = mOn.InverseTransformPoint(point + back.normalized * Palm);
            return best < float.MaxValue && back.magnitude < Near;
        }
    }
}
