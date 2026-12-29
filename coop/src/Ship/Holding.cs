// Who holds what, and who moves it. The rules are in src\Core\Owners.cs, the reasons in docs/design/netcode/n4-owners.md.
//
// Reads what this player grips, tells the host, and keeps the game's hands, ropes, throws and explosions off bodies that another
// PC moves. What they would have done goes to that PC instead.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using static ShipCoop.Vectors;

namespace ShipCoop
{
    public sealed class Holding
    {
        // What it needs from the rest of the ship, which is Sharing (Held.cs).
        public interface IShip
        {
            int Me { get; }                                // 0 hosts
            int Visit { get; }
            ulong GroupOf(ulong part);                     // the name of the group that it is in here; 0: it is gone, or fixed to the ship
            ulong GroupOf(Rigidbody body);                 // the same
            Rigidbody BodyOf(ulong group);
            StructurePart Part(ulong name);                // Cutting.Find
            ulong NameOf(StructurePart part);              // Cutting.NameOf
            bool Here(int player);                         // hosting: their game has said something in the last two seconds
            double Now { get; }                            // session time of the last physics step
            void Send(Msg type, byte[] body, bool certain);          // to the host, or to everyone
            void SendTo(int player, Shove shove);          // hosting
        }

        // ---- What the game keeps private

        static class Its
        {
            public static readonly Private<HandGrab, HandGrab.HandSettings> Settings = new Private<HandGrab, HandGrab.HandSettings>("mHandSettings");
            public static readonly Private<HandGrab, Transform> Grab = new Private<HandGrab, Transform>("m_GrabPositionTransform"), Rest = new Private<HandGrab, Transform>("m_RestingTargetTransform");
            public static readonly Private<HandGrab, Rigidbody> Player = new Private<HandGrab, Rigidbody>("mPlayerRigidbody");
            public static readonly Private<LaserRope, float> Spring = new Private<LaserRope, float>("mMaxSpring"), Damper = new Private<LaserRope, float>("mMaxDamper");
            public static readonly Func<LaserRope, float> SpringShare = Getter<float>("SpringPercent"), DamperShare = Getter<float>("DamperPercent");
            public static readonly Func<LaserRope, ForceMode> Mode = Getter<ForceMode>("PositionForceMode");
            static Func<LaserRope, T> Getter<T>(string name) { return (Func<LaserRope, T>)Delegate.CreateDelegate(typeof(Func<LaserRope, T>), AccessTools.PropertyGetter(typeof(LaserRope), name)); }
            public static readonly Private<TetherController, List<Tether>> Tethers = new Private<TetherController, List<Tether>>("mActiveTethers");
        }

        static Holding sNow;
        readonly IShip mShip;
        readonly Gripping mGrips = new Gripping();         // this player's
        readonly Owned mOwned = new Owned();               // joining
        readonly Judge mJudge = new Judge();               // hosting
        readonly Shoves mShoves = new Shoves();
        readonly Pulling mPulling = new Pulling();
        readonly PullSum mSum = new PullSum();
        readonly List<Pull> mPulls = new List<Pull>();     // this player's, of this physics step, at what another PC moves, or at what two pull at
        readonly List<Owner> mNews = new List<Owner>();
        readonly List<Shove> mMissed = new List<Shove>();
        readonly List<KeyValuePair<ulong, Grasp>> mSaid = new List<KeyValuePair<ulong, Grasp>>(), mOver = new List<KeyValuePair<ulong, Grasp>>();
        readonly List<ulong> mAll = new List<ulong>(), mBodies = new List<ulong>();
        ushort mTook; int mSteps;

        public Holding(IShip ship) { mShip = ship; }
        public void Begin() { sNow = this; }
        public void End() { if (sNow == this) sNow = null; }

        // Nobody else is in this ship: the game's own hands, ropes and throws do everything, as without the mod.
        static Holding Now { get { return sNow == null || sNow.mAlone ? null : sNow; } }
        bool mAlone = true;
        public void Alone() { if (!mAlone) Clear(); mAlone = true; }

        // Another host, or nobody has anything any more. A host's numbers begin again too.
        public void Clear()
        {
            mGrips.Clear(); mOwned.Clear(); mJudge.Clear(); mPulling.Clear(); mStrongest.Clear(); mPulls.Clear(); mOver.Clear(); mAll.Clear();
            for (var player = 0; player < Session.MaxPlayers; player++) mShoves.Left(player);
            mTook = 0;
        }

        // For the log and the tests.
        public int Changes { get { return mJudge.Changes; } }
        public int Sent, MadeLate;
        public ushort Took { get { return mTook; } }
        public void HasTaken(int player, ushort number) { mShoves.Took(player, number); }
        public string Report() { return Changes + " changes, " + mJudge.Shares + " shared, " + Sent + " pushes sent on, " + MadeLate + " made late"; }

        // ---- Whose is it. For Movement.IShip

        public int By(ulong group) { return group == 0 ? Owning.Host : mShip.Me == 0 ? mJudge.By(group) : mOwned.By(group, Strongest(group)); }
        public bool Mine(ulong group) { return group != 0 && By(group) == mShip.Me; }
        public int Turn(ulong group) { return mShip.Me == 0 ? mJudge.Turn(group) : mOwned.For(group).Turn; }

        // Hosting: whether what this player says about a group counts. Not from a moment before it was theirs: that is what was
        // still on its way from the last time. They began a little earlier than we heard of it. time: session time, like Now.
        public bool Accept(int player, ulong group, double time) { return mJudge.By(group) == player && time > mJudge.Since(group) - 0.3; }
        public bool Had(int player, ulong group) { return mJudge.Had(player, group, mShip.Now); }

        // Joining: whether news from this player's PC counts, passed on by the host with this turn.
        public bool Accept(ulong group, int by, int turn) { return mOwned.Accept(group, by, turn); }

        // How a player has it, as far as this PC knows.
        public Grasp GripOf(ulong group, int player) { return player == mShip.Me ? Strongest(group) : Owning.Of(mShip.Me == 0 ? mJudge.Grips(group) : mOwned.For(group).Grips, player); }

        // This player and somebody else pull at the same part.
        public bool Both
        {
            get
            {
                foreach (var one in mStrongest)
                {
                    if (Owning.Rank(one.Value) < 3) continue;
                    for (var other = 0; other < Session.MaxPlayers; other++) if (other != mShip.Me && Owning.Rank(GripOf(one.Key, other)) == 3) return true;
                }
                return false;
            }
        }

        // The strongest grip that this player has on any part of it. Movement asks that for every group, so it is worked out once for
        // each frame, after a cut, and when this player takes hold of something.
        readonly Dictionary<ulong, Grasp> mStrongest = new Dictionary<ulong, Grasp>();

        Grasp Strongest(ulong group) { Grasp best; return mStrongest.TryGetValue(group, out best) ? best : Grasp.None; }

        public void Count()
        {
            mGrips.Parts(mAll); mStrongest.Clear();
            for (var i = 0; i < mAll.Count; i++) { var group = mShip.GroupOf(mAll[i]); var how = mGrips.On(mAll[i]); if (group != 0 && how > Strongest(group)) mStrongest[group] = how; }
        }

        // ---- What this player grips. In every frame, before Movement.Tell

        static GrapplingHook sHook; static GrabController sHands; static TetherController sTethers; static float sNextLook;   // this player's own, also without a session

        static void Find()
        {
            if ((sHook != null && sHands != null && sTethers != null) || Time.realtimeSinceStartup < sNextLook) return;
            sNextLook = Time.realtimeSinceStartup + 1;
            sHook = UnityEngine.Object.FindObjectOfType<GrapplingHook>(); sHands = UnityEngine.Object.FindObjectOfType<GrabController>(); sTethers = UnityEngine.Object.FindObjectOfType<TetherController>();
        }

        public void Update()
        {
            mAlone = false; mOwned.Me = mShip.Me;
            Find();
            mGrips.Begin();
            if (sHook != null && sHook.GrappledRigidbody != null && !sHook.GrappledRigidbody.isKinematic) Has(sHook.GrappledStructurePart, Grasp.Rope);
            if (sHands != null) { Has(sHands.LeftHand); Has(sHands.RightHand); }
            if (Sharing.TestHold != null) { var held = mShip.GroupOf(Sharing.TestHold); if (held != 0) mGrips.Has(held, Grasp.Hands); }
            var tethers = sTethers == null ? null : Its.Tethers.Of(sTethers);
            if (tethers != null) foreach (var tether in tethers) if (tether != null) { Has(tether.StartAnchor); Has(tether.EndAnchor); }

            var now = mShip.Now;                           // everything here goes by session time
            mSaid.Clear();
            mGrips.End(now, mMoves ?? (mMoves = part => Mine(mShip.GroupOf(part))), mFast ?? (mFast = Fast), mSaid);
            Count();
            if (mShip.Me == 0) { foreach (var p in mSaid) mJudge.Said(0, p.Key, p.Value); Decide(now); return; }

            // What is taken is said at once. What is over: only after Movement.Tell has sent how it was in the end, and that
            // doesn't run in every frame. So it is kept until Over(), unless this player has it again by then.
            mOver.RemoveAll(p => mGrips.On(p.Key) != Grasp.None);
            foreach (var p in mSaid) if (p.Value == Grasp.None) mOver.Add(p);
            mSaid.RemoveAll(p => p.Value == Grasp.None);
            Tell(mSaid);
        }

        public void Over() { if (mShip.Me != 0) Tell(mOver); mOver.Clear(); }   // right after Movement.Tell, and never in a frame in which that didn't run
        Func<ulong, bool> mMoves; Func<ulong, double> mFast;

        void Tell(List<KeyValuePair<ulong, Grasp>> what)
        {
            if (what.Count == 0) return;
            foreach (var said in Gripped.Of(mShip.Visit, mTook, what)) mShip.Send(Msg.Gripped, said.ToBytes(), true);
        }

        void Has(HandGrab hand) { if (hand != null && hand.GrabbedRigidbody != null && !hand.GrabbedRigidbody.isKinematic) Has(hand.GrabbedStructurePart, Grasp.Hands); }
        void Has(StructurePart part, Grasp how) { var name = part == null ? 0 : mShip.NameOf(part); if (name != 0) mGrips.Has(name, how); }

        // A tether knows a body and not a part. It goes along with its side of a cut, so the group's own name is what it is on.
        void Has(Rigidbody body) { if (body == null || body.isKinematic) return; var group = mShip.GroupOf(body); if (group != 0) mGrips.Has(group, Grasp.Tether); }

        double Fast(ulong part) { var body = mShip.BodyOf(mShip.GroupOf(part)); return body == null || body.isKinematic ? -1 : body.velocity.magnitude; }

        // ---- The host decides

        void Decide(double now)
        {
            for (var player = 1; player < Session.MaxPlayers; player++) mJudge.Away(player, !mShip.Here(player));
            mNews.Clear();
            mJudge.Look(mShip.GroupOf, now, mNews);
            for (var from = 0; from < mNews.Count; from += 80) mShip.Send(Msg.Owners, new Owners { Visit = mShip.Visit, Groups = mNews.Skip(from).Take(80).ToArray() }.ToBytes(), true);
            foreach (var owner in mNews)
            {
                // A push that was on its way to somebody who doesn't have the group any more, and who hasn't made it.
                mMissed.Clear();
                for (var player = 1; player < Session.MaxPlayers; player++) if (player != owner.By) mShoves.Missed(player, part => mShip.GroupOf(part) == owner.Group, mMissed);
                MadeLate += mMissed.Count;
                foreach (var shove in mMissed) if (owner.By == Owning.Host) Make(shove); else SendShove(owner.By, shove);
            }
        }

        public void Receive(int from, Gripped said)
        {
            if (said.Visit != mShip.Visit) return;
            mShoves.Took(from, said.Took);
            foreach (var p in said.Parts) mJudge.Said(from, p.Key, p.Value);
            Decide(mShip.Now);                             // at once, so that nothing of what comes behind it in the queue is refused
        }

        public void Receive(Owners said) { if (said.Visit == mShip.Visit) foreach (var owner in said.Groups) mOwned.Said(owner); }
        public IEnumerable<Owners> Story() { var all = mJudge.Story().ToArray(); for (var i = 0; i < all.Length; i += 80) yield return new Owners { Visit = mShip.Visit, Groups = all.Skip(i).Take(80).ToArray() }; }
        public void Left(int player) { mJudge.Left(player); mPulling.Left(player); mShoves.Left(player); Decide(mShip.Now); }   // at once: when nobody else is left, nothing decides any more

        // ---- Two at one part

        // The game's hand and rope code works out a push at every physics step. It only gets through to a body that this PC moves by itself.
        static bool Skip(Rigidbody body)
        {
            if (Now == null || body == null) return false;
            var group = sNow.mShip.GroupOf(body);
            return group != 0 && (!sNow.Mine(group) || sNow.Shared(group));
        }

        // Hosting: somebody else pulls at it too, so all of it goes through one sum.
        public bool Shared(ulong group) { return mShip.Me == 0 && mJudge.Shared(group, mShip.Now); }

        static void HandForce(Rigidbody body, Vector3 force, ForceMode mode) { if (!Skip(body)) body.AddForce(force, mode); }
        static void HandTorque(Rigidbody body, Vector3 torque, ForceMode mode) { if (!Skip(body)) body.AddTorque(torque, mode); }
        static void RopeForce(Rigidbody body, Vector3 force, Vector3 at, ForceMode mode) { if (!Skip(body)) body.AddForceAtPosition(force, at, mode); }

        // After the hand has done its part: the same pull in numbers.
        static void AfterHand(HandGrab __instance)
        {
            var body = __instance.GrabbedRigidbody; var part = __instance.GrabbedStructurePart;
            if (body == null || part == null || !__instance.ConstraintsEnabled || !Skip(body)) return;
            var settings = Its.Settings.Of(__instance); var grab = Its.Grab.Of(__instance); var rest = Its.Rest.Of(__instance); var player = Its.Player.Of(__instance);
            var share = 1 - __instance.GrabMassRatio;      // the rest of it moves the player
            if (settings == null || grab == null || rest == null || player == null || share <= 0) return;
            var pull = new Pull
            {
                Part = sNow.mShip.NameOf(part), Point = V(part.transform.InverseTransformDirection(grab.position - part.transform.position)), Middle = true,
                Want = V(rest.position), Speed = V(player.GetPointVelocity(rest.position)),
                Spring = settings.InteractablePositionSpringData.Spring * share, Damper = settings.InteractablePositionSpringData.Damper * share, Turn = Sums.Straight
            };
            if (!__instance.GrabbingConstrainedObject)
            {
                pull.Turns = true; pull.Turn = R(rest.rotation * Quaternion.Inverse(grab.rotation) * part.transform.rotation); pull.Spin = V(player.angularVelocity);
                pull.TurnSpring = settings.InteractableRotationSpringData.Spring * share; pull.TurnDamper = settings.InteractableRotationSpringData.Damper * share;
            }
            sNow.Mine(pull);
        }

        // After the rope has pulled at one of its ends. ApplyPositionForce gets both ends, by value.
        static void AfterRope(LaserRope __instance, LaserRope.AnchorData forceAnchor, LaserRope.AnchorData connectedAnchor, float forceMod, Vector3 displacement, Vector3 force)
        {
            var body = forceAnchor.Anchor;
            if (body == null || force.sqrMagnitude < 1e-6f || !Skip(body)) return;
            var group = sNow.mShip.GroupOf(body); var part = sNow.mShip.Part(group);   // named after the group's own part: a rope knows its body only
            if (part == null) return;
            // Held at a length, or pulling at the player who holds it with full force: by a spring with damping. Otherwise it is pulled in, by a spring alone. The game's own rule.
            var swings = __instance.State == LaserRope.RopeState.None || (connectedAnchor.IsManipulator && forceMod == 1);
            var mass = Its.Mode(__instance) == ForceMode.Force ? body.mass : 1; var spring = swings ? Its.Spring.Of(__instance) * Its.SpringShare(__instance) : displacement.magnitude < 0.01f ? 0 : force.magnitude / displacement.magnitude;
            var at = forceAnchor.WorldAttachPoint;
            sNow.Mine(new Pull
            {
                Part = group, Point = V(part.transform.InverseTransformDirection(at - part.transform.position)), Want = V(at + displacement), Speed = V(connectedAnchor.Velocity),
                Spring = spring * forceMod / mass, Damper = swings ? Its.Damper.Of(__instance) * Its.DamperShare(__instance) * forceMod / mass : 0, Turn = Sums.Straight
            });
        }

        void Mine(Pull pull) { if (pull.Part != 0 && mPulls.Count < Pulled.Most) mPulls.Add(pull); }

        // Every physics step, at its beginning: with what the hands and ropes said in the last one.
        public void FixedUpdate()
        {
            mSteps++;
            if (mShip.Me != 0)
            {
                // Only while the host moves it because several pull. When somebody has it in their hands, a tether of ours pulls at nothing, as today.
                mPulls.RemoveAll(p => { var group = mShip.GroupOf(p.Part); return !mOwned.Pulls(group, Strongest(group)); });
                if (mPulls.Count > 0 && mSteps % 2 == 0) mShip.Send(Msg.Pulled, new Pulled { Visit = mShip.Visit, Time = mShip.Now, Pulls = mPulls.ToArray() }.ToBytes(), false);
                mPulls.Clear();
                return;
            }
            mBodies.Clear();
            foreach (var pull in mPulls) Add(mShip.GroupOf(pull.Part));   // the host's own were kept off the body (Skip), so they have to be made here
            for (var player = 1; player < Session.MaxPlayers; player++)
            {
                if (mPulling.Age(player, mShip.Now) >= PullSum.Gone) continue;
                foreach (var pull in mPulling.Of(player)) Add(mShip.GroupOf(pull.Part));
            }
            foreach (var group in mBodies) Work(group);
            mPulls.Clear();
        }

        void Add(ulong group) { if (group != 0 && Shared(group) && !mBodies.Contains(group)) mBodies.Add(group); }

        void Work(ulong group)
        {
            var body = mShip.BodyOf(group);
            if (body == null || body.isKinematic) return;
            var host = false;
            if (mJudge.Pulls(0, group)) foreach (var pull in mPulls) if (mShip.GroupOf(pull.Part) == group) host = true;
            mSum.Begin(new Weight { Middle = V(body.worldCenterOfMass), Speed = V(body.velocity), Spin = V(body.angularVelocity), Mass = body.mass, Inertia = V(body.inertiaTensor), Axes = R(body.rotation * body.inertiaTensorRotation) }, host);
            if (host) foreach (var pull in mPulls) if (mShip.GroupOf(pull.Part) == group) Add(body, pull, 0);
            for (var player = 1; player < Session.MaxPlayers; player++)
            {
                var age = mPulling.Age(player, mShip.Now);
                if (age < PullSum.Gone && mJudge.Pulls(player, group)) foreach (var pull in mPulling.Of(player)) if (mShip.GroupOf(pull.Part) == group) Add(body, pull, age);
            }
            for (var i = 0; i < mSum.Count; i++) body.AddForceAtPosition(V(mSum.Force(i)), V(mSum.At(i)), ForceMode.Force);
            var turn = V(mSum.Turn);
            if (turn.sqrMagnitude > 0) body.AddTorque(turn, ForceMode.Acceleration);
        }

        void Add(Rigidbody body, Pull pull, double age)
        {
            var part = mShip.Part(pull.Part);
            if (part == null) return;
            var root = body.transform; var back = Quaternion.Inverse(root.rotation);   // where physics has it, and not where it is drawn
            mSum.Add(pull, age, V(body.position + body.rotation * (back * (part.transform.position - root.position))), R(body.rotation * (back * part.transform.rotation)));
        }

        // From a joining player. What they aren't known to hold is left out in Work: they said so in a message that has to arrive, just before.
        public void Receive(int from, Pulled said) { if (said.Visit == mShip.Visit) mPulling.Heard(from, said, mShip.Now); }

        // ---- Throws and explosions

        // Thrown out of the hands (ThrowController), and pushed away while pushing off from it (PushOff, in every physics step for as long as that takes).
        static void HandThrow(Rigidbody body, Vector3 force, ForceMode mode) { Throw(body, force, body.worldCenterOfMass, mode); }

        static void PushAway(Rigidbody body, Vector3 force, Vector3 at, ForceMode mode)
        {
            // A push-off takes about a quarter of a second. What gets hardly any speed out of it, such as half a ship, doesn't change hands for that.
            var group = Now == null ? 0 : sNow.mShip.GroupOf(body);
            if (group != 0 && !sNow.Mine(group) && force.magnitude * (mode == ForceMode.Acceleration ? 0.25f : 0.25f / body.mass) < Sharing.Nudge) return;
            Throw(body, force, at, mode);
        }

        // In OnThrowPressed (what hangs on the grapple) and OnRangedThrowPressed (everything in front of it).
        internal static void Throw(Rigidbody body, Vector3 force, Vector3 at, ForceMode mode)
        {
            var group = Now == null ? 0 : sNow.mShip.GroupOf(body);
            if (group == 0) { body.AddForceAtPosition(force, at, mode); return; }
            var by = sNow.By(group);
            // Nobody has it: it is this player's from here on, as something thrown.
            if (by == Owning.Host && sNow.mShip.Me != 0 && sNow.mOwned.For(group).Grips == 0) { sNow.mGrips.Loose(group, Grasp.Thrown, sNow.mShip.Now); sNow.Count(); by = sNow.By(group); }
            if (by == sNow.mShip.Me) { sNow.mGrips.Loose(group, Grasp.Thrown, sNow.mShip.Now); body.AddForceAtPosition(force, at, mode); return; }
            var part = sNow.mShip.Part(group);
            if (part == null) return;
            sNow.Push(by, new Shove { Visit = sNow.mShip.Visit, Part = group, At = V(part.transform.InverseTransformDirection(at - part.transform.position)), Way = V(force).AtMost(9e5), Mode = (byte)mode });
        }

        // In CombineExplosionForcesSystem.MaybeApplyCombinedForces: once for each group.
        static void Blast(Rigidbody body, float force, Vector3 at, float reach, float up, ForceMode mode)
        {
            var group = Now == null || sNow.mShip.Me != 0 ? 0 : sNow.mShip.GroupOf(body);
            var by = group == 0 ? Owning.Host : sNow.mJudge.By(group);
            if (by == Owning.Host) { body.AddExplosionForce(force, at, reach, up, mode); return; }
            sNow.Push(by, new Shove { Visit = sNow.mShip.Visit, Part = group, Blast = true, At = V(at), Force = force, Reach = reach, Mode = (byte)mode });
        }

        void Push(int to, Shove shove) { if (mShip.Me == 0) SendShove(to, shove); else mShip.Send(Msg.Shove, shove.ToBytes(), true); }
        void SendShove(int to, Shove shove) { Sent++; mShip.SendTo(to, mShoves.Send(to, shove, mShip.Now)); }

        // With a moment (N3): it is made when this player sees the throw or the explosion that it comes from.
        public void Receive(int from, Shove shove)
        {
            if (shove.Visit != mShip.Visit) return;
            if (mShip.Me != 0) { mTook = shove.Number; if (Mine(mShip.GroupOf(shove.Part))) Make(shove); return; }   // otherwise the host has it by now, and makes it (Shoves.Missed)
            if (shove.Blast) return;                       // explosions come from the host
            var by = mJudge.By(mShip.GroupOf(shove.Part));
            if (by == Owning.Host) Make(shove); else SendShove(by, shove);   // also back to the one it comes from: it was shared when they threw it, and is theirs by now
        }

        void Make(Shove shove)
        {
            var body = mShip.BodyOf(mShip.GroupOf(shove.Part)); var part = mShip.Part(shove.Part);
            if (body == null || part == null || body.isKinematic) return;
            if (shove.Blast) body.AddExplosionForce(shove.Force, V(shove.At), shove.Reach, 0, (ForceMode)shove.Mode);
            else body.AddForceAtPosition(V(shove.Way), part.transform.position + part.transform.rotation * V(shove.At), (ForceMode)shove.Mode);
        }

        // Another PC's part, or this one's own part, hit something: Impacts.cs.
        public bool Bumped(ulong group) { var ok = mGrips.Loose(group, Grasp.Bumped, mShip.Now); Count(); return ok; }
        public void Touched(ulong group) { for (var i = 0; i < mAll.Count; i++) if (mShip.GroupOf(mAll[i]) == group) mGrips.Touched(mAll[i], mShip.Now); }
        public Grasp Grips(ulong group) { return Strongest(group); }
        public bool Free(ulong group) { return mShip.Me == 0 ? mJudge.By(group) == 0 : mOwned.For(group).By == Owning.Host && mOwned.For(group).Grips == 0; }

        // ---- For the log and the tests

        // What this player has in their hands and on the grapple.
        public static IEnumerable<Rigidbody> InHands()
        {
            Find();
            if (Sharing.TestHold != null) yield return Sharing.TestHold;
            if (sHook != null && sHook.GrappledRigidbody != null) yield return sHook.GrappledRigidbody;
            if (sHands == null) yield break;
            if (sHands.LeftHand != null && sHands.LeftHand.GrabbedRigidbody != null) yield return sHands.LeftHand.GrabbedRigidbody;
            if (sHands.RightHand != null && sHands.RightHand.GrabbedRigidbody != null) yield return sHands.RightHand.GrabbedRigidbody;
        }

        // The same without making anything, as it is asked at every physics step.
        public bool HangsOn(Rigidbody body)
        {
            return (sHook != null && ReferenceEquals(sHook.GrappledRigidbody, body)) ||
                (sHands != null && ((sHands.LeftHand != null && ReferenceEquals(sHands.LeftHand.GrabbedRigidbody, body)) || (sHands.RightHand != null && ReferenceEquals(sHands.RightHand.GrabbedRigidbody, body))));
        }

        // The groups that this player pulls at: in hand, on the grapple, on a tether.
        public IEnumerable<ulong> Pulling() { foreach (var one in mStrongest) if (Owning.Rank(one.Value) > 1) yield return one.Key; }

        // ---- Where it hooks in

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(HandGrab), "UpdateConstraints", after: "AfterHand", rewrite: "Hands");
            patches.Add(typeof(LaserRope), "ApplyPositionForce", after: "AfterRope", rewrite: "Rope");
            patches.Add(typeof(LaserRope), "ApplyRotationForce", rewrite: "RopeTurn");
            patches.Add(typeof(GrapplingHook), "OnThrowPressed", rewrite: "Throws");
            patches.Add(typeof(GrapplingHook), "OnRangedThrowPressed", rewrite: "Throws");
            patches.Add(typeof(ThrowController), "GrabbedThrow", rewrite: "HandThrows");
            patches.Add(AccessTools.Inner(typeof(PushOff), "PushInfo"), "ApplyPositionalForce", rewrite: "PushesAway");
            patches.Add(typeof(CombineExplosionForcesSystem), "MaybeApplyCombinedForces", rewrite: "Blasts");
        }

        static readonly MethodInfo sForce = AccessTools.Method(typeof(Rigidbody), "AddForce", new[] { typeof(Vector3), typeof(ForceMode) }), sTorque = AccessTools.Method(typeof(Rigidbody), "AddTorque", new[] { typeof(Vector3), typeof(ForceMode) }),
            sForceAt = AccessTools.Method(typeof(Rigidbody), "AddForceAtPosition", new[] { typeof(Vector3), typeof(Vector3), typeof(ForceMode) }), sExplosion = AccessTools.Method(typeof(Rigidbody), "AddExplosionForce", new[] { typeof(float), typeof(Vector3), typeof(float), typeof(float), typeof(ForceMode) });

        // The player's own body has no group, so Skip says no to it: those calls go through as they were.
        static IEnumerable<CodeInstruction> Hands(IEnumerable<CodeInstruction> code) { return Other(Other(code, sForce, "HandForce", 4), sTorque, "HandTorque", 2); }
        static IEnumerable<CodeInstruction> Rope(IEnumerable<CodeInstruction> code) { return Other(code, sForceAt, "RopeForce", 1); }
        static IEnumerable<CodeInstruction> RopeTurn(IEnumerable<CodeInstruction> code) { return Other(code, sTorque, "HandTorque", 1); }
        static IEnumerable<CodeInstruction> Throws(IEnumerable<CodeInstruction> code) { return Other(code, sForceAt, "Throw", 1); }
        static IEnumerable<CodeInstruction> HandThrows(IEnumerable<CodeInstruction> code) { return Other(code, sForce, "HandThrow", 2); }
        static IEnumerable<CodeInstruction> PushesAway(IEnumerable<CodeInstruction> code) { return Other(code, sForceAt, "PushAway", 1); }
        static IEnumerable<CodeInstruction> Blasts(IEnumerable<CodeInstruction> code) { return Other(code, sExplosion, "Blast", 1); }

        // Another number of calls means another version of the game. Then nothing of this is patched.
        static List<CodeInstruction> Other(IEnumerable<CodeInstruction> code, MethodInfo theirs, string ours, int times)
        {
            var all = code.ToList(); var found = 0; var to = AccessTools.Method(typeof(Holding), ours);
            foreach (var c in all) if (c.Calls(theirs)) { c.opcode = OpCodes.Call; c.operand = to; found++; }
            if (found != times) throw new InvalidOperationException(ours + ": found " + found + " calls instead of " + times);
            return all;
        }
    }
}
