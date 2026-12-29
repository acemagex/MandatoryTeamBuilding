// Z and X take hold of other players, as they do of the ship. The game's own hand does it, with its reach, its sound and its sign, and the push and the throw work from there.
//
// Shapes on other players carry no colliders, so the game's hand can't find them. Whoever is in front of it gets an invisible body at the spot under the crosshair, and the hand takes that for a loose part
// of 50 kg. It touches nothing. It follows the spot, and what the game's push or throw does to it is read off and sent to whom it stands for.
//
// The holder's PC says whom they hold, and where. From then on each PC pulls its own player by half (Core\HandHold.cs). Nobody's view is turned. Being held shows, and ends, as on a grapple: Catching.cs.
//
// Limbs of the dead need no such body, but a hand that has one pulls it into its own player: they don't touch each other meanwhile.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using static ShipCoop.Vectors;
using Object = UnityEngine.Object;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        public Grasping Grasp;           // null outside of a ship

        // How long ago it was what is shown of another player now, in seconds.
        internal double Behind(int player) { var now = Time.timeAsDouble; return Frames.At(now) - Times.At(now, player); }
    }

    public sealed class Grasping
    {
        const float Again = 2, Forget = 7;     // seconds: said again this often while it holds, and dropped when not heard for this long
        const float Weighs = 50;               // kg, of a player. The game makes something else of what is lighter than its least weight for a part
        internal const float Deep = 0.25f;     // metres from the suit in to the bones, at most. So a hand looks for joints that much further away than it reaches
        const float Often = 0.2f;              // seconds: a hand that holds them but isn't on their suit looks for a place there this often
        const float Clears = 1;                // seconds until a dead body that was let go touches its holder again
        const float Lost = 10;                 // metres: nobody holds anybody over this distance. One of the two was put somewhere else

        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<GrabController, Camera> Camera = new Private<GrabController, Camera>("m_PlayerCamera");
            public static readonly Private<GrabController, IGrabData> Data = new Private<GrabController, IGrabData>("mData");
            public static readonly Private<GrabController, GrabController.HitInfo> Found = new Private<GrabController, GrabController.HitInfo>("mClosestHitInfo");
            public static readonly Private<HandGrab, float> Ratio = new Private<HandGrab, float>("<GrabMassRatio>k__BackingField");
            public static readonly Private<HandGrab, Transform> Rest = new Private<HandGrab, Transform>("m_RestingTargetTransform");
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(GrabController), "UpdateClosestHitInfo", after: "AfterLook");
            patches.Add(typeof(HandGrab), "StartGrab", after: "AfterGrab");
            patches.Add(typeof(HandGrab), "get_ShouldRelease", after: "AfterLetsGo");
            patches.Add(typeof(HandGrab), "UpdateConstraints", before: "BeforeHolds");
        }

        // What the game's hand holds in place of a player.
        sealed class Handle
        {
            public Transform Thing; public Rigidbody Body;
            public int Player; public byte Bone; public P3 At; public Vec Spot, Wanted;   // as in HandHold
            public Quaternion Aside = Quaternion.identity;        // how it stands on that bone. The game's hand hangs on it, so it mustn't turn when the bone is found only later
            public float Next;                                    // when it looks for a bone again, while it has none
            public int Joint;                                     // which one it went for, in SpotsOf(them)
            public byte Hands;                                    // which hands have it
            public Vec Off;                                       // from the spot to where the hand wants it, this moment
            public Vector3 Given;                                 // the speed that it was given for this step
            public HandShove Shove;                               // it was just let go, and may be pushed off
            public float Said, Seen;
            public bool Free => Hands == 0 && Shove == null;
        }

        // Somebody else's hold, on this player or on another one.
        sealed class Line { public int Holder, Number; public HandHold Said; public float Heard; public Vec Off; }

        static Grasping sNow;
        readonly Coop mCoop;
        readonly List<Handle> mHandles = new List<Handle>();                    // of this player's hands. They stay until the end of the ship, as a hand may still hang on one
        readonly Dictionary<int, Line> mLines = new Dictionary<int, Line>();    // by holder * 16 + victim
        GrabController mHands;                                                  // this player's, once they have looked for something to hold
        int[] mSeen = new int[0], mOnMe = new int[0];
        int mNumber;

        public int Offered, Taken, LetGoes, Shoves, Landed; public float LastShove; public string Why;   // for tests
        public float Reach => mHands == null ? 0 : Its.Data.Of(mHands)?.MaxDistance ?? 0;        // for tests: metres from the eyes, as the game has it. 1 without upgrades. 0: the hand hasn't looked yet
        public int Looks; public string Refused; public Transform Before;                       // for tests: how often the game's hand has looked, why it was offered nobody the last time, and what it goes for instead

        public Grasping(Coop coop) { mCoop = coop; sNow = this; }

        bool Allowed => mCoop.WithOthers && mCoop.Catch != null && mCoop.Catch.Allowed;   // without Catching nobody could get free
        bool Sees(int player) => Array.IndexOf(mSeen, player) >= 0;
        Handle Of(Rigidbody body) { if (body != null) foreach (var h in mHandles) if (ReferenceEquals(h.Body, body)) return h; return null; }
        Handle On(int player) { foreach (var h in mHandles) if (h.Hands != 0 && h.Player == player) return h; return null; }

        // ---- What the others ask

        public int[] OnMe => mOnMe;                                             // who holds this player, as they say
        public int Holds => mHandles.Count(h => h.Hands != 0);                  // for tests
        public bool Has(int player) => On(player) != null;
        public int Lies { get { foreach (var h in mHandles) if (h.Hands != 0) return h.Bone; return HandHold.NoBone; } }   // for tests: the bone that the hand is on
        public float Strays { get { foreach (var h in mHandles) if (h.Hands != 0) return (float)h.Off.Size(); return 0; } }   // for tests: metres from the spot to where the hand wants it

        // Where a player's hand is on another one, for whoever draws it there. number: another one for another hold.
        public bool HandOn(int holder, bool left, out Vector3 place, out int number) => HandOn(holder, left, out place, out number, out _, out _, out _);

        // body, bone, at: which figure it is on, and the spot there as in Under. Without a body only the place is known.
        public bool HandOn(int holder, bool left, out Vector3 place, out int number, out PlayerBody body, out int bone, out P3 at)
        {
            place = Vector3.zero; number = 0; body = null; bone = 0; at = new P3(); var hand = left ? HandHold.Left : HandHold.Right;
            try
            {
                foreach (var line in mLines.Values)
                {
                    if (line.Holder != holder || (line.Said.Hands & hand) == 0) continue;
                    var on = line.Said.Victim; if (on != mCoop.Me && !Sees(on)) continue;
                    bone = line.Said.Bone; at = new P3(line.Said.At.X, line.Said.At.Y, line.Said.At.Z);
                    if (!Place(on, line.Said.Bone, at, line.Said.Spot, out place, out body)) continue;
                    number = line.Number; return true;
                }
            }
            catch (Exception e) { mCoop.Trouble("showing a hand on a player", e); }   // the arm isn't worth the whole suit
            return false;
        }

        Transform Eyes(int player) => player == mCoop.Me ? LynxCameraController.MainCameraTransform : mCoop.BodyOf(player);

        // On the suit as it stands here, or by their eyes when it can't bend, or has lost that limb.
        bool Place(int player, byte bone, P3 at, Vec spot, out Vector3 place, out PlayerBody figure)
        {
            figure = bone == HandHold.NoBone ? null : mCoop.FigureOf(player);
            if (figure != null && !figure.Gone && figure.Motion.Known && figure.Look.Is.Has(Bones.Worked(bone))) { place = UnderAim.Place(mCoop, figure, bone, at); return true; }
            figure = null; var eyes = Eyes(player); place = eyes == null ? Vector3.zero : eyes.position + eyes.rotation * V(spot); return eyes != null;
        }

        Afloat Now(int player)
        {
            var eyes = Eyes(player); var now = new Afloat { Eyes = V(eyes.position), Look = R(eyes.rotation), Speed = V(mCoop.SpeedOf(player)) };
            return player == mCoop.Me ? now : now.By(mCoop.Behind(player));
        }

        // ---- The game's hand

        // The game has looked for what a hand would take. A player in front of it counts as well.
        static void AfterLook(GrabController __instance)
        {
            if (sNow == null) return;
            try { sNow.Looks++; sNow.Before = null; sNow.Refused = sNow.Offer(__instance); }
            catch (Exception e) { sNow.Refused = "an error, see the log"; sNow.mCoop.Trouble("finding a player to hold on to", e); }
        }

        // Null when somebody is offered, and otherwise why not.
        string Offer(GrabController hands)
        {
            mHands = hands; if (!Allowed) return "it isn't allowed, or nobody else plays"; if (mSeen.Length == 0) return "nobody is to be seen"; if (mCoop.Catch.Stunned) return "this player is stunned";
            var camera = Its.Camera.Of(hands); var data = Its.Data.Of(hands); var found = Its.Found.Of(hands); var eyes = LynxCameraController.MainCameraTransform;
            if (camera == null || data == null || found == null || eyes == null) return "the game's hand isn't ready";
            var reach = data.MaxDistance; var who = Aiming.At(mCoop, reach + Deep, Dials.Hands.Aim / 100, out var spot);
            if (who < 0) return "nobody is near the aim and in sight"; if (mCoop.Catch.SafeNow(who)) return "they are safe"; if (Has(who)) return "a hand has them";   // the game's other hand doesn't take what one has either

            // What is under the crosshair, or else on the way to the nearest place on them.
            Vector3 from = eyes.position, to = mCoop.SpotsOf(who)[spot]; var way = (to - from).normalized;
            var on = UnderAim.First(mCoop, from, from + eyes.forward * reach, out var under) && under.Player == who || UnderAim.First(mCoop, from, from + way * reach, out under) && under.Player == who;
            var place = on ? under.Place : to - way * Mathf.Min(Deep, (to - from).magnitude / 2); var far = (place - from).magnitude; if (far > reach) return "they are too far away";
            var view = camera.WorldToViewportPoint(place);
            if (!HandPull.Nearer(found.hitTransform != null, (found.point - from).magnitude, Aside(found.viewportPoint), far, Aside(view))) { Before = found.hitTransform; return "something else is nearer"; }

            var h = mHandles.Find(one => one.Free && one.Thing != null) ?? Make();
            h.Player = who; h.Bone = on ? (byte)under.Bone : HandHold.NoBone; h.At = under.At; h.Aside = Quaternion.identity; h.Next = 0; h.Joint = spot;
            var turns = on ? under.Body.Bone(under.Bone) : mCoop.BodyOf(who);
            h.Spot = AsTheySee(who, place);
            h.Thing.SetPositionAndRotation(place, turns.rotation); Offered++;
            found.viewportPoint = view; found.point = place; found.normal = (from - place).normalized; found.vertical = eyes.up; found.hitOverride = null; found.hitTransform = h.Thing; found.hitRigidbody = h.Body;
            return null;
        }

        Vec AsTheySee(int player, Vector3 place) => R(mCoop.BodyOf(player).rotation).Back.Of(V(place - mCoop.BodyOf(player).position));

        // From the middle of the view, squared, as the game has it.
        static float Aside(Vector3 view) { float x = view.x - 0.5f, y = view.y - 0.5f; return x * x + y * y; }

        Handle Make()
        {
            mHandles.RemoveAll(h => h.Thing == null);   // gone with the scene
            var o = new GameObject("ShipCoop player in the hand") { layer = LimpBody.Layer }; var body = o.AddComponent<Rigidbody>();
            body.useGravity = false; body.drag = body.angularDrag = 0; body.detectCollisions = false; body.constraints = RigidbodyConstraints.FreezeRotation;
            body.mass = Mathf.Max(Weighs, mHands.RawGrabbedMassRange.Min + 1);
            var h = new Handle { Thing = o.transform, Body = body }; mHandles.Add(h); return h;
        }

        // Two players weigh the same, whatever the game makes of the numbers.
        static void AfterGrab(HandGrab __instance)
        {
            if (sNow == null) return;
            try { if (sNow.Of(__instance.GrabbedRigidbody) == null) return; Its.Ratio.Set(__instance, 0.5f); sNow.Look(); }
            catch (Exception e) { sNow.mCoop.Trouble("holding on to a player", e); }
        }

        // The game's hand lets go of anything that is no ship part: it takes that for a part that is gone.
        static void AfterLetsGo(HandGrab __instance, ref bool __result) { if (__result && sNow != null && sNow.Of(__instance.GrabbedRigidbody) != null) __result = false; }

        // False: the game doesn't pull. Its springs are much too stiff for somebody who is seen a moment late.
        static bool BeforeHolds(HandGrab __instance) => sNow == null || sNow.Of(__instance.GrabbedRigidbody) == null;

        // Which hands have which handle. Asked in every frame and every step, so that it doesn't matter how the game ended a hold.
        void Look()
        {
            foreach (var h in mHandles)
            {
                var hands = mHands == null || h.Thing == null ? 0 : (Has(mHands.LeftHand, h) ? HandHold.Left : 0) | (Has(mHands.RightHand, h) ? HandHold.Right : 0);
                if (hands == h.Hands) continue;
                var was = h.Hands; h.Hands = (byte)hands;
                if (was == 0) Took(h); else if (hands == 0) Gave(h);
                Say(h);
            }
        }

        static bool Has(HandGrab hand, Handle h) => hand != null && hand.CurrentHandState == HandGrab.HandState.Success && ReferenceEquals(hand.GrabbedRigidbody, h.Body);

        void Took(Handle h)
        {
            var eyes = LynxCameraController.MainCameraTransform; var rest = Its.Rest.Of((h.Hands & HandHold.Left) != 0 ? mHands.LeftHand : mHands.RightHand);
            h.Wanted = HandPull.Wanted(rest == null || eyes == null ? new Vec() : R(eyes.rotation).Back.Of(V(rest.position - eyes.position)));
            h.Shove = null; h.Seen = Time.realtimeSinceStartup; Aims(h); Taken++;
            mCoop.Log.LogInfo("Holding on to " + mCoop.NameOf(h.Player) + " by hand, at bone " + h.Bone + ", " + (Eyes(h.Player).position - eyes.position).magnitude.ToString("F1") + " m away. The hand wants the spot " + h.Wanted.Size().ToString("F2") + " m from the eyes");
        }

        void Gave(Handle h)
        {
            h.Shove = new HandShove(); LetGoes++; mCoop.Log.LogInfo("The hand lets go of " + mCoop.NameOf(h.Player) + (Why == null ? "" : ": " + Why)); Why = null;
        }

        void Say(Handle h)
        {
            h.Said = Time.realtimeSinceStartup;
            mCoop.SendToOthers(Msg.HandHold, new HandHold { Visit = mCoop.Visit, Victim = (byte)h.Player, Hands = h.Hands, Bone = h.Bone, At = new Vec(h.At.X, h.At.Y, h.At.Z), Spot = h.Spot, Wanted = h.Wanted }.ToBytes());
        }

        void Release(Handle h, string why)
        {
            Why = why;
            foreach (var hand in new[] { mHands.LeftHand, mHands.RightHand }) if (Has(hand, h)) hand.EndGrabAndResetBuffer();
            Look(); Why = null;
        }

        // ---- Every frame

        public void Update()
        {
            Look();
            foreach (var h in mHandles.Where(one => one.Hands != 0).ToArray()) Keep(h);
            var now = Time.realtimeSinceStartup;
            foreach (var old in mLines.Where(l => now - l.Value.Heard > Forget).Select(l => l.Key).ToArray()) { mLines.Remove(old); Count(); }
            Corpses();
        }

        void Keep(Handle h)
        {
            var now = Time.realtimeSinceStartup; if (Sees(h.Player)) h.Seen = now;
            if (!Allowed) Release(h, "the crew's rule");
            else if (now - h.Seen > Dials.Grapple.Gap || !mCoop.Knows(h.Player)) Release(h, "they are gone");
            else if (mCoop.Catch.SafeNow(h.Player)) Release(h, "they broke free");
            else if (!Sees(h.Player)) return;   // a short gap in their connection
            else if (Off(h)) Release(h, "what the hand held came off");
            else if (Away(h) > Its.Data.Of(mHands).MaxDistance + Dials.Hands.Slips) Release(h, "they are " + Away(h).ToString("F1") + " m away");
            else if (now - h.Said > Again) Say(h);
        }

        bool Off(Handle h) { var figure = h.Bone == HandHold.NoBone ? null : mCoop.FigureOf(h.Player); return figure != null && !figure.Gone && !figure.Look.Is.Has(Bones.Worked(h.Bone)); }
        float Away(Handle h) { var eyes = LynxCameraController.MainCameraTransform; return eyes == null ? 0 : (h.Thing.position - eyes.position).magnitude; }

        // After the other players were moved.
        public void Late()
        {
            mSeen = mCoop.Visible(); if (LynxCameraController.MainCameraTransform == null) return;
            foreach (var h in mHandles) if (!h.Free && h.Thing != null && Sees(h.Player)) { if (h.Hands != 0 && h.Bone == HandHold.NoBone) Lands(h); Follow(h); if (h.Hands != 0) Aims(h); }
            if (mOnMe.Length == 0) return;
            var me = Now(mCoop.Me);
            foreach (var line in mLines.Values) if (line.Said.Victim == mCoop.Me && Sees(line.Holder)) line.Off = HandPull.Off(Now(line.Holder), line.Said.Wanted, me, line.Said.Spot);
        }

        void Aims(Handle h) { h.Off = HandPull.Off(Now(mCoop.Me), h.Wanted, Now(h.Player), h.Spot); }

        // The game's hand lies on it, so it goes and turns with the spot.
        void Follow(Handle h)
        {
            var figure = h.Bone == HandHold.NoBone ? null : mCoop.FigureOf(h.Player); var turns = figure != null && !figure.Gone ? figure.Bone(h.Bone) : mCoop.BodyOf(h.Player);
            if (Place(h.Player, h.Bone, h.At, h.Spot, out var place, out _)) h.Thing.SetPositionAndRotation(place, turns.rotation * h.Aside);
        }

        // It took hold where no line from the eyes met their suit within reach, so it is in the air in front of them, on every PC. That is so for a knee or a foot from a little over 1 m on: the joint is near enough, and the suit lies close around it, at a knee within 3 cm.
        // It goes to the suit before the joint that it went for, and not before the one nearest to its place in the air: that can be the other knee. It does so however far the suit is, and the two are drawn together by that place from then on. By the one in the air a knee would stay 1.1 m away, further than the hand reaches.
        void Lands(Handle h)
        {
            var now = Time.realtimeSinceStartup; if (now < h.Next) return; h.Next = now + Often;
            Vector3 from = LynxCameraController.MainCameraTransform.position, to = mCoop.SpotsOf(h.Player)[h.Joint];
            if (!UnderAim.First(mCoop, from, to, out var under) || under.Player != h.Player) return;
            h.Bone = (byte)under.Bone; h.At = under.At; h.Spot = AsTheySee(h.Player, under.Place); Landed++; h.Aside = Quaternion.Inverse(under.Body.Bone(under.Bone).rotation) * h.Thing.rotation; Say(h);
            mCoop.Log.LogInfo("The hand has come to the suit of " + mCoop.NameOf(h.Player) + ", at bone " + h.Bone + ", " + (under.Place - h.Thing.position).magnitude.ToString("F2") + " m from where it was");
        }

        // ---- With the game's physics

        public void Step()
        {
            Look();
            foreach (var h in mHandles)
            {
                if (h.Thing == null) continue;
                if (h.Shove != null && h.Shove.Step(V(h.Body.velocity - h.Given), Time.fixedDeltaTime)) { var shove = h.Shove; h.Shove = null; if (shove.Any) Shove(h.Player, V(shove.Speed)); }
                h.Given = h.Free || !Sees(h.Player) ? Vector3.zero : mCoop.SpeedOf(h.Player); h.Body.velocity = h.Given;
            }
            var body = Doing.MyBody(); if (body == null || body.isKinematic || !Allowed) return;
            var mine = V(body.velocity); var step = Time.fixedDeltaTime;
            foreach (var h in mHandles) if (h.Hands != 0 && Sees(h.Player)) Pull(body, h.Player, ref h.Off, mine.Minus(V(mCoop.SpeedOf(h.Player))), -1, step);
            foreach (var line in mLines.Values) if (line.Said.Victim == mCoop.Me && Sees(line.Holder) && Held(line.Holder)) Pull(body, line.Holder, ref line.Off, V(mCoop.SpeedOf(line.Holder)).Minus(mine), 1, step);
        }

        // Whether it counts: not while this player is safe, or flies because somebody threw them.
        bool Held(int holder) => Array.IndexOf(mCoop.Catch.Grasped, holder) >= 0;

        void Pull(Rigidbody body, int other, ref Vec off, Vec apart, int way, float step)
        {
            if (off.Size() > Lost) return;
            body.AddForce(V(HandPull.On(off, apart, (Has(other) ? 1 : 0) + (Held(other) ? 1 : 0)).Times(way)), ForceMode.Acceleration);
            off = off.Add(apart.Times(step));   // until the next frame says it anew
            View.Did(Cause.Line, 0, null, other);
        }

        // Pushed off or thrown with the game's own hand: their PC sends them off, as when they are thrown with the grapple.
        void Shove(int player, Vector3 speed)
        {
            if (!Allowed || !Dials.Throw.Allowed.On || !Sees(player)) return;
            var fast = Launch.Limited(speed.magnitude, Dials.Throw.Speed); if (fast < 0.1f) return;
            var way = speed.normalized; Shoves++; LastShove = fast;
            mCoop.Send(Msg.Launch, new Launch { Visit = mCoop.Visit, Victim = (byte)player, Way = V(way), Speed = fast, Name = mCoop.Throws(player, way, fast) }.ToBytes());
            mCoop.Log.LogInfo("Pushed " + mCoop.NameOf(player) + " off by hand, at " + fast.ToString("F1") + " m/s");
        }

        // ---- From the others

        public void Receive(int from, HandHold said)
        {
            if (said.Victim == from) return;
            var key = from * 16 + said.Victim;
            if (said.Hands == 0) { mLines.Remove(key); Count(); return; }
            if (!mLines.TryGetValue(key, out var line)) mLines[key] = line = new Line { Holder = from, Number = ++mNumber };
            else if (line.Said.Bone != said.Bone || line.Said.At.Apart(said.At) > 0.01f) line.Number = ++mNumber;
            line.Said = said; line.Heard = Time.realtimeSinceStartup; Count();
        }

        // Whether that player holds the other one by hand, as far as this PC has heard. Then no line of theirs tears when the other one breaks free.
        public bool ByHand(int holder, int victim) => mLines.ContainsKey(holder * 16 + victim);

        void Count() { mOnMe = mLines.Values.Where(l => l.Said.Victim == mCoop.Me).Select(l => l.Holder).ToArray(); }

        // Somebody broke free. True if this player held them by hand: then they get the shock (Catching.cs).
        public bool Freed(int player)
        {
            var h = On(player); if (h == null) return false;
            Release(h, "they broke free"); return true;
        }

        public void Gone(int player)
        {
            var h = On(player); if (h != null) Release(h, "they have left");
            foreach (var key in mLines.Where(l => l.Value.Holder == player || l.Value.Said.Victim == player).Select(l => l.Key).ToArray()) mLines.Remove(key);
            Count();
        }

        // ---- The dead

        sealed class Carried { public LimpBody Piece; public Collider[] Past; public float Until; }
        readonly List<Carried> mCarried = new List<Carried>();
        public int Carries => mCarried.Count;                                   // for tests

        // The game puts a part that is in a hand on a layer that doesn't touch the player. A limb stays on its own, so the hand pulled the body into its holder, who was pushed away by it.
        void Corpses()
        {
            if (mHands != null && mCoop.Dead.All.Count > 0) { Carry(mHands.LeftHand); Carry(mHands.RightHand); }
            for (var i = mCarried.Count - 1; i >= 0; i--) if (Time.time > mCarried[i].Until) { mCarried[i].Piece.Through(mCarried[i].Past, false); mCarried.RemoveAt(i); }
        }

        void Carry(HandGrab hand)
        {
            var held = hand == null ? null : hand.GrabbedRigidbody; var piece = held == null ? null : PieceOf(held); if (piece == null) return;
            var one = mCarried.Find(c => c.Piece == piece);
            if (one == null)
            {
                var me = Doing.MyBody(); if (me == null) return;
                mCarried.Add(one = new Carried { Piece = piece, Past = me.GetComponentsInChildren<Collider>(true) }); piece.Through(one.Past, true);
                mCoop.Log.LogInfo("A dead body in the hand: it doesn't touch this player until " + Clears + " s after they let go");
            }
            one.Until = Time.time + Clears;
        }

        LimpBody PieceOf(Rigidbody body)
        {
            foreach (var dead in mCoop.Dead.All) foreach (var piece in dead.Pieces) for (var i = 0; i < Limbs.Count; i++) if (ReferenceEquals(piece.Limb(i), body)) return piece;
            return null;
        }

        // ---- The end of the ship, or of this feature

        public void Stop()
        {
            if (mHands != null) foreach (var h in mHandles.Where(one => one.Hands != 0).ToArray()) Release(h, "the end");
            if (sNow == this) sNow = null;
            foreach (var h in mHandles)
            {
                if (h.Thing == null) continue;
                if (mHands != null) { var found = Its.Found.Of(mHands); if (found != null && found.hitTransform == h.Thing) found.Clear(); }
                while (h.Thing.childCount > 0) h.Thing.GetChild(0).SetParent(mHands == null ? null : mHands.transform, true);   // the game hangs the place of its hand on what that reaches for
                Object.Destroy(h.Thing.gameObject);
            }
            mHandles.Clear(); mLines.Clear(); Count();
            foreach (var c in mCarried) c.Piece.Through(c.Past, false);
            mCarried.Clear();
        }
    }

    sealed class GraspingFeature : Feature
    {
        readonly Coop mCoop;
        public GraspingFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Grasping;
        public override When Runs => When.InShip;                               // also alone: the dead
        public override string WithoutPatches => "Hands can't take hold of players";
        public override void Patch(PatchSet patches) { Grasping.Patch(patches.Of(typeof(Grasping))); }
        public override void Receive(Inbox on) { on.Receive(Messages.HandHold, (frame, hold) => { if (mCoop.Knows(frame.From) && mCoop.Grasp != null) mCoop.Grasp.Receive(frame.From, hold); }); }
        public override void Begin(int visit) { mCoop.Grasp = new Grasping(mCoop); }
        public override void Left(int player, bool onPurpose) { mCoop.Grasp.Gone(player); }
        public override void Update() { mCoop.Grasp.Update(); }
        public override void Late() { mCoop.Grasp.Late(); }
        public override void FixedUpdate() { if (mCoop.ShipReady && !Game.Loading) mCoop.Grasp.Step(); }
        public override void End() { try { if (mCoop.Grasp != null) mCoop.Grasp.Stop(); } finally { mCoop.Grasp = null; } }
    }
}
