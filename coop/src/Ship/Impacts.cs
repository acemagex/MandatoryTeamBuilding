// Two groups of parts hit each other. Every PC sees that a little differently, so it counts on one of them: with the guest who
// moves one of the two, or else at the host. What breaks from it is still worked out by the host's game, from the guest's numbers.
// A player's own body isn't in here: PlayerMotion does that by itself, on that player's own PC. Nor is what has no name, as only
// this PC has it: a demolition charge sticks to what it hits by HandleECSCollisions, on the PC of whoever threw it.
// Fires.BeforeWorn stays under this. On a guest it refuses all wear, whatever it comes from. On the host it does nothing.
using System;
using System.Collections.Generic;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using static ShipCoop.Vectors;

namespace ShipCoop
{
    public sealed class Impacts
    {
        const float Heaviest = 10000;                      // kg: what is heavier isn't taken along by a bump
        const float Softest = 0.05f, Least = 0.5f;         // m/s: less is only touching; and less does no damage, so the host doesn't have to know
        const float Again = 0.1f;                          // seconds between two knocks of the same pair that the host is told
        const int MostEachSecond = 20;
        const float Fixed = 50000;                         // kg: what the game itself takes for a body that can't move

        static class Its
        {
            public static readonly Private<HierarchyCollisionListener, Rigidbody> Body = new Private<HierarchyCollisionListener, Rigidbody>("mRigidbody");
        }

        delegate bool Damages(HierarchyCollisionListener self, StructurePart part, float mass, float velocity, float damageScalar);
        delegate void Breaks(HierarchyCollisionListener self, StructurePart part, Vector3 position, Vector3 normal, float velocity, float thisMass, float otherMass, StructurePart otherPart);
        static Damages sDamage; static Breaks sBreak;

        static Impacts sNow;
        readonly Holding mHold; readonly Holding.IShip mShip;
        readonly Dictionary<ulong, float> mTold = new Dictionary<ulong, float>();   // by the two names together
        float mSecond; int mThisSecond;
        bool mCounts, mTell;                               // of the impact that the game is working on right now
        public int Told, Left, Made;                       // for the log

        bool mAlone = true;                                // nobody else is in this ship, so the game does it all

        public Impacts(Holding hold, Holding.IShip ship) { mHold = hold; mShip = ship; }
        public void Begin() { sNow = this; }
        public void Alone(bool alone) { mAlone = alone; }
        public string Report() { return Told + " knocks told (" + Left + " too many), " + Made + " made for guests"; }
        public void End() { if (sNow == this) sNow = null; }

        // Before HandleCollision. The game calls it for both bodies, and only one of the two goes on with it.
        static void BeforeCollision(HierarchyCollisionListener __instance, Collision collision)
        {
            if (sNow == null || sNow.mAlone) return;
            try { sNow.Before(Its.Body.Of(__instance), collision); }
            catch (Exception e) { sNow.mCounts = sNow.mShip.Me == 0; Coop.Instance.Trouble("an impact", e); }
        }

        void Before(Rigidbody one, Collision collision)
        {
            var other = collision.rigidbody;
            ulong a = one == null ? 0 : mShip.GroupOf(one), b = other == null ? 0 : mShip.GroupOf(other);   // 0: fixed to the ship, or no part of it
            if (collision.relativeVelocity.sqrMagnitude > Softest * Softest)
            {
                // What this player holds or threw bumps into something that nobody has: that is theirs too for a moment, so it
                // gives way at once, and not after a round trip. What was only bumped into doesn't pass that on.
                if (a != 0 && b != 0) { Take(a, b, other); Take(b, a, one); }
                if (a != 0) mHold.Touched(a);
                if (b != 0) mHold.Touched(b);
            }
            mCounts = mTell = Owning.Counts(mHold.By(a), mHold.By(b)) == mShip.Me;
        }

        void Take(ulong from, ulong what, Rigidbody body)
        {
            if (body.isKinematic || body.mass >= Heaviest || !mHold.Free(what) || !mHold.Mine(from) || mHold.Grips(from) < Grasp.Thrown) return;
            if (mHold.Grips(what) == Grasp.None) mHold.Bumped(what);
        }

        static bool Goes(StructurePart part) { return sNow == null || sNow.mAlone || (sNow.mShip.Me == 0 && sNow.mCounts) || sNow.mShip.NameOf(part) == 0; }

        // False: the game's own method is left out. __0 is the part: it has another name in each of the two methods.
        static bool BeforeDamage(StructurePart __0, ref bool __result)
        {
            if (Goes(__0)) return true;
            __result = false;
            return false;
        }

        // This one gets everything that the host needs, so it is where a guest tells about it. The game calls it twice, once for each part.
        static bool BeforeBreaks(StructurePart part, Vector3 position, Vector3 normal, float velocity, StructurePart otherPart)
        {
            if (Goes(part)) return true;
            if (sNow.mShip.Me != 0 && sNow.mTell) { sNow.mTell = false; sNow.Tell(part, otherPart, position, normal, velocity); }
            return false;
        }

        void Tell(StructurePart one, StructurePart other, Vector3 at, Vector3 normal, float speed)
        {
            if (one == null || other == null || speed < Least) return;
            ulong a = mShip.NameOf(one), b = mShip.NameOf(other); var now = Time.fixedTime; float last;
            if (a == 0 || b == 0) return;
            var pair = a < b ? a * 31 + b : b * 31 + a;
            if (mTold.TryGetValue(pair, out last) && now - last < Again) return;
            if (now - mSecond > 1) { mSecond = now; mThisSecond = 0; if (mTold.Count > 200) mTold.Clear(); }
            if (++mThisSecond > MostEachSecond) { Left++; return; }
            mTold[pair] = now; Told++;
            var back = Quaternion.Inverse(one.transform.rotation);
            mShip.Send(Msg.Knock, new Knock { Visit = mShip.Visit, A = a, B = b, At = V(back * (at - one.transform.position)), Normal = V(back * normal), Speed = speed }.ToBytes(), true);
        }

        // Hosting: as HandleCollision does it, with the guest's numbers and what this game knows about both parts.
        public void Receive(int from, Knock knock)
        {
            if (knock.Visit != mShip.Visit) return;
            StructurePart one = mShip.Part(knock.A), other = mShip.Part(knock.B);
            if (one == null || other == null) return;      // cut or gone meanwhile
            if (Owning.Counts(mHold.By(mShip.GroupOf(knock.A)), mHold.By(mShip.GroupOf(knock.B))) != from && !Recent(from, knock)) return;
            Rigidbody a = one.GetComponentInParent<Rigidbody>(), b = other.GetComponentInParent<Rigidbody>();
            var listener = a == null ? null : a.GetComponent<HierarchyCollisionListener>();
            if (listener == null || a == b) return;        // a == b: they are joined here
            float massA = a.isKinematic ? Fixed : a.mass, massB = b == null || b.isKinematic ? Fixed : b.mass;
            var at = one.transform.position + one.transform.rotation * V(knock.At); var normal = one.transform.rotation * V(knock.Normal);
            var scalar = Main.Instance.MainSettings.HierarchySettings.GetObjectCollisionDamageScalar(one.StructurePartAsset.Data.FXMaterialAsset, other.StructurePartAsset.Data.FXMaterialAsset);
            mCounts = true;
            sDamage(listener, one, massB, knock.Speed, scalar); sDamage(listener, other, massA, knock.Speed, scalar);
            sBreak(listener, one, at, normal, knock.Speed, massA, massB, other); sBreak(listener, other, at, normal, knock.Speed, massB, massA, one);
            Made++;
        }

        // It may be back with the host already: the last thing that a thrown part does is often to hit something.
        bool Recent(int player, Knock knock) { return mHold.Had(player, mShip.GroupOf(knock.A)) || mHold.Had(player, mShip.GroupOf(knock.B)); }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            sDamage = (Damages)Delegate.CreateDelegate(typeof(Damages), AccessTools.Method(typeof(HierarchyCollisionListener), "TryApplyImpactDamage"));
            sBreak = (Breaks)Delegate.CreateDelegate(typeof(Breaks), AccessTools.Method(typeof(HierarchyCollisionListener), "HandleECSCollisions"));
            patches.Add(typeof(HierarchyCollisionListener), "HandleCollision", before: "BeforeCollision");
            patches.Add(typeof(HierarchyCollisionListener), "TryApplyImpactDamage", before: "BeforeDamage");
            patches.Add(typeof(HierarchyCollisionListener), "HandleECSCollisions", before: "BeforeBreaks");
        }
    }
}
