// Grappling other players.
//
// The one with the grapple only says who they hold, along with their position. The held player's own game does the pulling,
// so nobody's movement is decided elsewhere. The line keeps its length, and comes in while the holder presses the game's key for that (the right mouse button,
// unless they changed it), as with a part. Mashing their own "thrust up" breaks the line, which gives the one holding it a shock.
// The one holding can also throw them, with the grapple's push, as fast as the host allows and as it is charged.
// Nothing here does damage itself (flying into the ship may, as in the game).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;
using Act = BBI.Unity.Game.GameplayActions.GameplayActionSet;

namespace ShipCoop
{
    public sealed class Catching
    {


        static Catching sNow;
        internal static readonly Act[] sAll =   // only what the game has a control for: GrappleAltFire has none, and asking for it logs an error
        {
            Act.GrappleFire, Act.PlaceTether, Act.CutterFire, Act.CutterAltFire, Act.DemoChargeFire, Act.LeftHandGrab, Act.RightHandGrab, Act.Push, Act.Pull, Act.Throw,
            Act.ThrustMoveForward, Act.ThrustMoveBackward, Act.ThrustMoveUp, Act.ThrustMoveDown, Act.ThrustMoveLeft, Act.ThrustMoveRight, Act.ThrustBrakeLeft, Act.ThrustBrakeRight, Act.RollBodyLeft, Act.RollBodyRight
        };

        readonly Coop mCoop;
        readonly Action<Msg, byte[]> mSend;
        readonly Dictionary<int, float> mSafe = new Dictionary<int, float>();        // players who just broke free, and until when
        readonly HashSet<Act> mBlocked = new HashSet<Act>();                         // what we turned off, to turn on again
        readonly Struggle mStruggle = new Struggle();
        int[] mHolders = new int[0];                                                 // who holds this player
        RopeLine mLine;
        float mStunned;                                                              // until when
        bool mShocked, mTold;

        public int Victim = -1;                                                      // the player we hold
        public bool Reels { get; private set; }                                      // and whether our line pulls them in now, or only keeps its length
        public int Breaks, Shocks, Caught;                                           // for tests
        public static Func<bool> TestTap;                                            // for tests: whether the key went down
        public bool Held { get { return mHolders.Length > 0 || mTethered.Length > 0 || mGrasped.Length > 0; } }
        public bool Stunned { get { return Time.realtimeSinceStartup < mStunned; } }
        public double Progress { get { return mStruggle.Progress; } }
        public int Blocked { get { return mBlocked.Count; } }

        public readonly Tethering Tethers;
        int[] mTethered = new int[0];                                                // who has this player tethered, while it counts
        int[] mGrasped = new int[0];                                                 // who has this player in their hands, while it counts. Without a rope: no pull and no sound from here, but the same shock
        public int[] Grasped { get { return mGrasped; } }

        public Catching(Coop coop, Action<Msg, byte[]> send) { mCoop = coop; mSend = send; sNow = this; Tethers = new Tethering(coop, this, send); }

        public void MarkSafe(int player) { mSafe[player] = Time.realtimeSinceStartup + Mathf.Max(0.5f, Safe); }
        public void AddSnap(RopeSnap snap) { mSnaps.Add(snap); Snaps++; }
        public bool Tethered { get { return mTethered.Length > 0; } }

        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(GrapplingHook), "OnGrapplePressed", before: "BeforePressed");
            patches.Add(typeof(GrapplingHook), "DoPush", before: "BeforePush");
            Tethering.Patch(patches.Of(typeof(Tethering)));
        }

        static bool BeforePush(GrapplingHook __instance)
        {
            try { return sNow == null || sNow.Throw(__instance); }
            catch (Exception e) { Coop.Instance.Log.LogError("Throwing players: " + e); return true; }
        }

        static bool BeforePressed(GrapplingHook __instance)
        {
            try { return sNow == null || sNow.Pressed(__instance); }
            catch (Exception e) { Coop.Instance.Log.LogError("Grappling players: " + e); return true; }
        }

        float Stun { get { return mCoop.Level == null || !Dials.Grapple.Allowed.On ? -1 : Dials.Grapple.Stun; } }
        internal bool Allowed { get { return Stun >= 0; } }   // the crew's rule, for the hands too (Grasping.cs)
        float Safe { get { return mCoop.Level == null ? 0 : Dials.Grapple.Safe; } }
        public bool SafeNow(int player) { float until; return mSafe.TryGetValue(player, out until) && Time.realtimeSinceStartup < until; }

        // ---- Holding someone

        // False when the grapple goes for a player, or for nothing, instead of for a part of the ship.
        bool Pressed(GrapplingHook hook)
        {
            if (Stunned) return false;
            if (Victim >= 0) { LetGo(); return false; }   // pressed again, with the setting that keeps the grapple on
            if (Stun < 0) return true;
            int spot; var who = Aim(hook, out spot);
            if (who < 0) return true;
            if (SafeNow(who)) { mCoop.Tell(mCoop.NameOf(who) + " just broke free. Give them a moment.", 3); return false; }
            Victim = who;
            Caught++;
            var data = OwnRopes.Data(hook);
            Main.EventSystem.Post(MasterSFXEvent.GetEvent(data.GrapplingHookFireAudioEvent));
            Main.EventSystem.Post(MasterSFXEvent.GetEvent(data.GrapplingHookHitAudioEvent));
            hook.TriggerGrappleAnimation(hook.LaunchAnimationName);
            hook.CanBeUnequipped = false;
            mCoop.Log.LogInfo("Grappled " + mCoop.NameOf(who));
            return false;
        }

        // Whether someone who can't be seen right now only has a short gap in their connection.
        readonly Dictionary<int, float> mSeen = new Dictionary<int, float>();
        bool Waits(int player)
        {
            float last;
            if (Sees(player)) { mSeen[player] = Time.realtimeSinceStartup; return true; }
            return mSeen.TryGetValue(player, out last) && Time.realtimeSinceStartup - last < Dials.Grapple.Gap && mCoop.Session.Others().Any(o => o.Id == player);
        }

        bool Sees(int player) { return Array.IndexOf(mCoop.Visible(), player) >= 0; }

        int Aim(GrapplingHook hook, out int spot) { return Aiming.At(mCoop, hook.MaxDistance, Dials.Grapple.Aim / 100, out spot); }

        // Whom a press of the grapple would catch now, or -1. spot: the place in SpotsOf(them) that is closest to the aim. May be asked in every frame.
        internal int Aims(out int spot)
        {
            spot = -1;
            if (Stunned || Victim >= 0 || Stun < 0 || Doing.Tool() != Tool.Grapple) return -1;   // with somebody on the grapple, a press lets them go
            var hook = OwnRopes.Tool;
            if (hook == null) return -1;
            var who = Aim(hook, out spot);
            if (who < 0 || !SafeNow(who)) return who;
            spot = -1; return -1;
        }

        // ---- Throwing the one we hold

        static readonly MethodInfo sUncharge = AccessTools.Method(typeof(GrapplingHook), "CancelPushCharge"), sPuff = AccessTools.Method(typeof(GrapplingHook), "SpawnPushFX");
        static void Uncharge(GrapplingHook hook) { if (sUncharge != null) sUncharge.Invoke(hook, null); else hook.PushChargeTime = 0; }

        public int Throws, Thrown;   // for tests
        public float LastSpeed;      // for tests
        static readonly MethodInfo sCharge = AccessTools.Method(typeof(GrapplingHook), "CalculateModifiedChargeAmount");
        static class Its   // Patch doesn't need them: without them a throw has no puff, and the controller shakes on after it
        {
            public static readonly Private<GrapplingHook, float> Shake = new Private<GrapplingHook, float>("mChargeShakeStartTime");
            public static readonly Private<GrapplingHook, string> Puff = new Private<GrapplingHook, string>("m_PushAnimationName");
        }

        public bool TestThrow(GrapplingHook hook, int who) { Victim = who; return Throw(hook); }   // for tests: as pressing push while holding them, or with who -1 not holding anyone

        // False when the push threw the player we hold, instead of the game's push.
        bool Throw(GrapplingHook hook)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            if (eyes == null || Stunned || mCoop.Session == null || mCoop.Level == null || !Dials.Throw.Allowed.On || Dials.Throw.Speed <= 0) return true;
            if (Victim < 0) { AreaPush(hook, eyes); return true; }   // the game's push still goes on, for the parts
            var who = Victim;
            var speed = ThrowSpeed(hook);
            var way = eyes.forward;
            mSend(Msg.Launch, new Launch { Visit = mCoop.Visit, Victim = (byte)who, Way = new Vec(way.x, way.y, way.z), Speed = speed, Name = mCoop.Throws(who, way, speed) }.ToBytes());
            Throws++; LastSpeed = speed;
            LetGo();
            EndPush(hook);
            mSafe[who] = Time.realtimeSinceStartup + 1;   // no catching them again on the way
            mCoop.Log.LogInfo("Threw " + mCoop.NameOf(who) + " at " + speed.ToString("F1") + " m/s");
            mCoop.Tell("You threw " + mCoop.NameOf(who) + "!", 3);
            return false;
        }

        // The end of a push, as the game has it after throwing a part: the puff with its sound and the arm, and nothing stays charged. What stayed charged
        // went off by itself two frames later, as a push at whoever was in front: the one just thrown got it as well.
        static void EndPush(GrapplingHook hook)
        {
            try { if (sPuff != null) sPuff.Invoke(hook, new object[] { Its.Puff.Of(hook) }); } catch (Exception e) { Coop.Instance.Log.LogWarning("Throwing players: no puff: " + e.GetBaseException().Message); }
            Uncharge(hook);
            try { InControl.InputManager.ActiveDevice.StopVibration(); Its.Shake.Set(hook, 0f); } catch (Exception) { }
        }

        // The grapple's push with nothing held shoves what is in front, a little way off: other players too.
        public int Pushes, Pushed;      // for tests
        void AreaPush(GrapplingHook hook, Transform eyes)
        {
            var data = OwnRopes.Data(hook);
            var reach = data.RangedThrowDistance;
            var speed = 0f; var any = false; var ahead = Mathf.Cos(Dials.Throw.Cone * Mathf.Deg2Rad);
            foreach (var id in mCoop.Visible())
            {
                var to = Chest(id) - eyes.position;
                var far = to.magnitude;
                if (far < 0.5f || far > reach || Vector3.Dot(to / far, eyes.forward) < ahead) continue;
                var me = Doing.MyBody();
                if (Physics.RaycastAll(eyes.position, to / far, far - 0.4f, ~0, QueryTriggerInteraction.Ignore).Any(h => h.rigidbody != me && h.collider.GetComponentInParent<Player>() == null)) continue;   // behind something
                if (!any) { any = true; speed = ThrowSpeed(hook); }
                var way = to / far;
                mSend(Msg.Launch, new Launch { Visit = mCoop.Visit, Victim = (byte)id, Way = new Vec(way.x, way.y, way.z), Speed = speed, Push = true, Name = mCoop.Throws(id, way, speed) }.ToBytes());
                Pushes++; LastSpeed = speed;
                mCoop.Log.LogInfo("Pushed " + mCoop.NameOf(id) + " at " + speed.ToString("F1") + " m/s, " + far.ToString("F1") + " m away");
            }
        }

        // The host's speed, by how far the push is charged now. The game's own force isn't used: its limit for a player's weight
        // made every push 25 m/s, charged or not. Charging takes an upgrade in the game; without it a push is always a tap.
        float ThrowSpeed(GrapplingHook hook) { return Launch.SpeedAt(Dials.Throw.Speed, sCharge == null ? 1f : (float)sCharge.Invoke(hook, null)); }

        // Thrown by someone holding this player: this player's own game sends them off.
        readonly Dictionary<int, float> mHeldBy = new Dictionary<int, float>();   // who held this player, and when last
        float mFlewAt = float.MinValue;                                             // thrown then. For a while the lines don't pull
        bool Flying => Time.realtimeSinceStartup - mFlewAt < Dials.Throw.Loose;
        public void Receive(int from, Launch launch)
        {
            if (mCoop.Session == null || launch.Victim != mCoop.Session.Me || mCoop.Level == null || !Dials.Throw.Allowed.On || Dials.Throw.Speed <= 0 || (!launch.Push && Stun < 0)) return;   // the host's rules
            float last;
            if (launch.Push) { if (!Sees(from) || Vector3.Distance(mCoop.BodyOf(from).position, LynxCameraController.MainCameraTransform.position) > 40) return; }   // only someone in sight and near
            else if (!mHeldBy.TryGetValue(from, out last) || Time.realtimeSinceStartup - last > 1.5f) return;   // only someone holding us, or just now
            var body = Doing.MyBody();
            if (body == null || body.isKinematic) return;
            var speed = Launch.Limited(launch.Speed, Dials.Throw.Speed);
            body.AddForce(new Vector3(launch.Way.X, launch.Way.Y, launch.Way.Z) * speed, ForceMode.VelocityChange);
            if (launch.Name >> 6 == from) mCoop.Thrown(launch.Name);
            View.Did(Cause.Throw, speed, null, from);
            if (launch.Push) Pushed++; else Thrown++;
            Noticing.Threw(from);   // a death from it is on them
            Debris.Shoved(new Vector3(launch.Way.X, launch.Way.Y, launch.Way.Z), speed);   // the body gives way at once, before it hits anything
            mFlewAt = Time.realtimeSinceStartup;
            mHeldBy.Remove(from);
            mHolders = mHolders.Where(id => id != from).ToArray(); mGrasped = mGrasped.Where(id => id != from).ToArray();
            mCoop.Log.LogInfo((launch.Push ? "Pushed" : "Thrown") + " by " + mCoop.NameOf(from) + " at " + speed.ToString("F1") + " m/s" + (speed < launch.Speed ? " (they said " + launch.Speed.ToString("F1") + ")" : ""));
            mCoop.Tell(mCoop.NameOf(from) + (launch.Push ? " pushed you!" : " threw you!"), 3);
        }

        public void LetGo() { LetGo(false); }
        void LetGo(bool broke)
        {
            if (Victim < 0) return;
            Victim = -1; Reels = false;
            if (mLine != null) { mLine.Remove(); mLine = null; }
            var hook = OwnRopes.Tool;
            if (hook == null) return;
            hook.CanBeUnequipped = true;
            hook.TriggerGrappleAnimation(hook.ReleaseAnimationName);
            Main.EventSystem.Post(MasterSFXEvent.GetEvent(broke ? OwnRopes.Data(hook).GrapplingHookRopeBreakAudioEvent : OwnRopes.Data(hook).GrapplingHookReleaseAudioEvent));
        }

        void Hold(bool playing)
        {
            var hook = OwnRopes.Tool;
            var eyes = LynxCameraController.MainCameraTransform;
            if (hook == null || eyes == null || !playing || !Waits(Victim) || Doing.Tool() != Tool.Grapple) { mCoop.Log.LogInfo("The grapple lets go: " + (!playing ? "not playing" : hook == null || eyes == null ? "no tool" : "they are out of sight or the tool is " + Doing.Tool())); LetGo(); return; }
            var data = OwnRopes.Data(hook);
            var keys = LynxControls.Instance;
            var on = data.GrappleButtonToggle ? !LynxControlExtensions.GetInputWasPressed(keys, Act.GrappleCancel) : LynxControlExtensions.GetInputIsPressed(keys, Act.GrappleFire);
            Reels = on && HeldLine.Reels(data.AutoRetract, LynxControlExtensions.GetInputIsPressed(keys, Act.RetractionModifier));
            if (on && !Sees(Victim)) { if (mLine != null) { mLine.Remove(); mLine = null; } return; }   // hold on until they are back
            var to = Chest(Victim);
            var far = Vector3.Distance(eyes.position, to);
            var most = data.AutoReleaseDistance > 0 ? data.AutoReleaseDistance : hook.MaxDistance * Dials.Grapple.Reach / 100;   // the game has no limit of its own
            if (!on || far > most) { mCoop.Log.LogInfo("The grapple lets go: " + (!on ? "button" : far.ToString("F1") + " m is further than " + most.ToString("F1"))); LetGo(); return; }
            if (mLine == null) { var looks = OwnRopes.GrappleLooks(); if (looks == null) return; mLine = new RopeLine(null, looks); }
            var from = OwnRopes.Barrel(hook);
            mLine.Strain = mCoop.StrainOf(Victim);
            WasRed |= mLine.Strain >= RopeLine.AllRed && mLine.Red;
            mLine.Show(from, eyes.forward, to, (from - to).normalized, true);
        }

        // ---- The line gives way

        readonly List<RopeSnap> mSnaps = new List<RopeSnap>();
        public int Snaps; public bool WasRed;   // for tests
        bool mPulling; int mStrainHeard;

        void Snap(RopeLine line) { if (line == null || line.Path == null) return; mSnaps.Add(new RopeSnap(line)); Snaps++; }

        // The game's own pulling sound while a line comes in, for both ends of it, and how strained a line sounds: worse the closer it is to breaking.
        void Sounds()
        {
            var on = Reels || mHolders.Any(mCoop.ReelsMe);
            if (on != mPulling) { mPulling = on; OwnRopes.PullSound(on); }
            var strain = Victim < 0 && mHolders.Length == 0 ? 0 : Mathf.RoundToInt(mCoop.StrainOf(Victim >= 0 ? Victim : mCoop.Session.Me) * 20) * 5;
            if (strain != mStrainHeard) { mStrainHeard = strain; OwnRopes.StrainSound(strain); }
        }

        public Vector3 Chest(int player) { return mCoop.ChestOf(player); }

        // ---- Being held

        // Every frame. Holders: the players whose position came with our number.
        public void Update(int[] holders, bool here, bool playing)
        {
            var now = Time.realtimeSinceStartup;
            if (Victim >= 0) Hold(here && playing && !Stunned);
            var was = Held;
            Tethers.Update(playing);
            mTethered = here && !SafeNow(mCoop.Session.Me) && !Flying ? Tethers.OnMe : new int[0];
            var before = mHolders;
            // Someone holding us whose connection has a gap still holds us, so taps aren't lost.
            foreach (var id in holders) Waits(id);
            var gone = before.Where(id => Array.IndexOf(holders, id) < 0 && !Sees(id) && Waits(id)).ToArray();
            if (gone.Length > 0) holders = holders.Concat(gone).ToArray();
            mHolders = here && Stun >= 0 && !SafeNow(mCoop.Session.Me) && !Flying ? holders : new int[0];
            mGrasped = here && Stun >= 0 && !SafeNow(mCoop.Session.Me) && !Flying && mCoop.Grasp != null ? mCoop.Grasp.OnMe : new int[0];
            if (mOnMe.Count > 0) foreach (var id in mOnMe.Keys.Where(id => Array.IndexOf(holders, id) < 0).ToArray()) mOnMe.Remove(id);   // not by mHolders: somebody else's push doesn't make their line longer
            foreach (var id in mHolders.Concat(mGrasped)) mHeldBy[id] = now;   // whoever holds this player by hand can throw them too
            if (Held && !was)
            {
                mStruggle.Reset(); mTold = true;
                if (mHolders.Length + mTethered.Length > 0) Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id("sfx_mech_grapple_hit")));
                mCoop.Log.LogInfo(mHolders.Length > 0 ? "Grappled by " + mCoop.NameOf(mHolders[0]) : mTethered.Length > 0 ? "Tethered by " + mCoop.NameOf(mTethered[0]) : "In the hands of " + mCoop.NameOf(mGrasped[0]));
            }
            if (Held)
            {
                if (playing && TestTap != null) { if (TestTap()) mStruggle.Tap(); }
                else if (playing && !Talk.Typing) mStruggle.Key(UpKey.Down);   // a space in a chat message is no tap
                if (mStruggle.Step(Time.unscaledDeltaTime)) BreakFree();
            }
            else if (mTold) { mTold = false; mStruggle.Reset(); }

            if (mShocked && (!Stunned || !here)) Recover();
            if (mShocked && now > mNextZap) Zap();
            Sounds();
            Block(!here ? new Act[0] : Stunned ? sAll : Held ? new[] { Act.ThrustMoveUp, Act.Pull } : new Act[0]);
        }

        readonly Dictionary<int, HeldLine> mOnMe = new Dictionary<int, HeldLine>();   // the line of each player who holds this one

        // With the game's physics.
        public void Drag()
        {
            Tethers.Drag(mTethered.Length > 0 && !Flying);
            if (mHolders.Length == 0 || Flying) return;
            var body = Doing.MyBody();
            if (body == null || body.isKinematic) return;
            foreach (var id in mHolders)
            {
                if (!Sees(id)) continue;
                var to = mCoop.ByNow(id, Chest(id)) - body.position;
                var far = to.magnitude;
                if (far < 0.01f) continue;
                var way = to / far;
                if (!mOnMe.TryGetValue(id, out var line)) mOnMe[id] = line = new HeldLine();
                var pull = line.Pull(far, Vector3.Dot(body.velocity, way), Vector3.Dot(mCoop.SpeedOf(id), way), mCoop.ReelsMe(id), Time.fixedDeltaTime);
                if (pull == 0) continue;
                body.AddForce(way * pull, ForceMode.Acceleration);
                View.Did(Cause.Line, 0, null, id);
            }
        }

        void BreakFree()
        {
            var bits = 0; var rope = mTethered.Length > 0;
            foreach (var id in mHolders.Concat(mGrasped)) bits |= 1 << id;
            Breaks++;
            mCoop.Log.LogInfo("Broke free after " + mStruggle.Taps + " taps");
            mSafe[mCoop.Session.Me] = Time.realtimeSinceStartup + Mathf.Max(0.5f, Safe);   // at least until their game has heard of it
            if (mTethered.Length > 0) { Tethers.BreakFree(); mTethered = new int[0]; }   // a tether gives no shock
            if (bits != 0) mSend(Msg.Freed, new Freed { Visit = mCoop.Visit, Holders = (byte)bits }.ToBytes());
            foreach (var id in mHolders) Snap(mCoop.LineOf(id));   // whoever holds by hand only may have their line on something else, and that one holds
            foreach (var id in mHolders.Union(mGrasped)) Sparks(id);
            if (mHolders.Length > 0 || rope) Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id("sfx_mech_grapple_ropeBreak")));
            mHolders = new int[0]; mGrasped = new int[0];
            mCoop.Tell("You broke free!", 3);
        }

        public void Receive(int from, Freed freed)
        {
            mSafe[from] = Time.realtimeSinceStartup + Safe;
            for (var id = 0; id < Session.MaxPlayers; id++) if ((freed.Holders & (1 << id)) != 0 && id != mCoop.Session.Me) { if (mCoop.Grasp == null || !mCoop.Grasp.ByHand(id, from)) Snap(mCoop.LineOf(id)); Sparks(id); }
            if ((freed.Holders & (1 << mCoop.Session.Me)) == 0) return;
            var byHand = mCoop.Grasp != null && mCoop.Grasp.Freed(from);
            if (Victim != from && !byHand) return;   // already let go: no shock
            if (Victim == from) { Snap(mLine); LetGo(true); }
            Shock();
            mCoop.Tell(mCoop.NameOf(from) + " broke free and shocked you!", 4);
        }

        // ---- The shock

        void Shock()
        {
            Shocks++;
            if (Stun <= 0) return;
            mStunned = Time.realtimeSinceStartup + Stun;
            mShocked = true;
            Sparks(mCoop.Session.Me);
            var gun = OwnCutter.Own<GunController>();
            if (gun != null) gun.ReleaseGun();
            var hands = OwnCutter.Own<GrabController>();
            if (hands != null && hands.IsGrabbing) hands.ReleaseHands(true);
            Zap();
            Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id("sfx_player_damage_electricity_loop")));
        }

        float mNextZap;

        // The game's own look of it, without the damage. It only lasts a moment, so again and again.
        void Zap()
        {
            mNextZap = Time.realtimeSinceStartup + 0.75f;
            Main.EventSystem.Post(PlayerElementalStateChangedEvent.GetEvent(ElementalType.Electricity));
        }

        void Recover()
        {
            mShocked = false; mStunned = 0;
            Main.EventSystem.Post(PlayerElementalStateChangedEvent.GetEvent(ElementalType.None));
            Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id("sfx_player_damage_electricity_loop_stop")));
        }

        void Block(Act[] want)
        {
            var service = ActionBlockerService.Instance;
            if (service == null) { mBlocked.Clear(); return; }
            foreach (var act in mBlocked.Where(a => Array.IndexOf(want, a) < 0).ToArray()) { mBlocked.Remove(act); if (service.IsActionBlocked(act)) service.UnBlockAction(act, false); }
            foreach (var act in want) if (!service.IsActionBlocked(act)) { service.BlockAction(act); mBlocked.Add(act); }
        }

        // Electricity around a player, for everyone to see. The game's own effects for it barely show when put on another player.
        sealed class Spark
        {
            const int Bends = 9;
            public float Until;
            public GameObject Thing;
            readonly LineRenderer[] mArcs;
            readonly bool mMine;
            readonly Vector3[] mPoints = new Vector3[Bends];
            float mNext;

            public Spark(Transform on, bool mine, Material material, float until)
            {
                Until = until; mMine = mine;
                Thing = new GameObject("electricity");
                Thing.transform.SetParent(on, false);
                mArcs = new LineRenderer[mine ? 4 : 9];
                for (var i = 0; i < mArcs.Length; i++)
                {
                    var one = new GameObject("arc");
                    one.transform.SetParent(Thing.transform, false);
                    var arc = mArcs[i] = one.AddComponent<LineRenderer>();
                    arc.useWorldSpace = false;
                    arc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    arc.sharedMaterial = material;
                    arc.widthMultiplier = mine ? 0.012f : 0.035f;
                    arc.positionCount = Bends;
                }
            }

            public void Update()
            {
                if (Thing == null || Time.realtimeSinceStartup < mNext) return;
                mNext = Time.realtimeSinceStartup + 0.05f;
                foreach (var arc in mArcs)
                {
                    arc.enabled = UnityEngine.Random.value < 0.75f;   // they flicker
                    Vector3 from, to;
                    if (mMine)   // low across the view, where the hands are
                    {
                        from = new Vector3(UnityEngine.Random.Range(-0.6f, -0.1f), UnityEngine.Random.Range(-0.4f, -0.15f), 0.8f);
                        to = new Vector3(UnityEngine.Random.Range(0.1f, 0.6f), UnityEngine.Random.Range(-0.4f, -0.15f), 0.8f);
                    }
                    else { from = Around(UnityEngine.Random.Range(-1.5f, 0.15f)); to = Around(Mathf.Clamp(from.y + UnityEngine.Random.Range(-0.6f, 0.6f), -1.5f, 0.2f)); }
                    for (var i = 0; i < Bends; i++)
                    {
                        var p = Vector3.Lerp(from, to, i / (Bends - 1f));
                        if (!mMine) { var flat = new Vector2(p.x, p.z); if (flat.sqrMagnitude > 0.0001f) { flat = flat.normalized * 0.36f; p.x = flat.x; p.z = flat.y - 0.1f; } }   // around the body, not through it
                        mPoints[i] = p + (i == 0 || i == Bends - 1 ? Vector3.zero : UnityEngine.Random.insideUnitSphere * (mMine ? 0.05f : 0.09f));
                    }
                    arc.SetPositions(mPoints);
                }
            }

            static Vector3 Around(float height) { var turn = UnityEngine.Random.value * Mathf.PI * 2; return new Vector3(Mathf.Cos(turn) * 0.36f, height, Mathf.Sin(turn) * 0.36f); }
        }

        readonly List<Spark> mSparks = new List<Spark>();
        public int Sparking { get { return mSparks.Count(s => s.Thing != null); } }

        void Sparks(int player)
        {
            var mine = player == mCoop.Session.Me;
            if (Stun <= 0 || (!mine && !Sees(player))) return;
            var looks = OwnRopes.GrappleLooks();
            var on = mine ? LynxCameraController.MainCameraTransform : mCoop.BodyOf(player);
            if (looks == null || on == null) return;
            mSparks.Add(new Spark(on, mine, looks.Lines[0].ActiveMaterial, Time.realtimeSinceStartup + Stun));
        }

        public void Tidy()
        {
            mSnaps.RemoveAll(s => !s.Update());
            foreach (var spark in mSparks.ToArray())
            {
                if (Time.realtimeSinceStartup <= spark.Until) { spark.Update(); continue; }
                if (spark.Thing != null) UnityEngine.Object.Destroy(spark.Thing);
                mSparks.Remove(spark);
            }
        }
        // Leaves everything as the game expects it.
        public void Stop()
        {
            // What keeps the player from moving goes first, so that an error further on can't leave it there.
            if (sNow == this) sNow = null;
            mHolders = mTethered = mGrasped = new int[0];
            Block(new Act[0]);
            if (mShocked) Recover();
            try { Tethers.Stop(); } catch (Exception e) { mCoop.Log.LogWarning("Tethering players: couldn't end cleanly: " + e.GetBaseException()); }
            LetGo();
            Victim = -1; Sounds();
            foreach (var snap in mSnaps) snap.Remove();
            mSnaps.Clear();
            foreach (var spark in mSparks) spark.Until = 0;
            Tidy();
        }

        // ---- On the screen

        string By(string how, int[] who) { return who.Length == 0 ? "" : how + string.Join(" and ", who.Select(i => mCoop.NameOf(i)).ToArray()); }

        public float Top;            // of the box, from the bottom of the screen
        const float High = 128, Tape = 12;

        public void Show()
        {
            if (!Showing) return;
            string title, before, after = ""; float full; var warns = true; sKey[0] = new KeyPicture();
            if (Stunned) { title = "Warning: suit shocked"; before = "Tools and thrusters are restarting"; full = (mStunned - Time.realtimeSinceStartup) / Mathf.Max(0.1f, Stun); }
            else if (!Held)
            {
                full = mCoop.StrainOf(Victim); warns = full >= RopeLine.AllRed;
                title = warns ? "Grapple about to break" : "Player grappled"; before = "Holding " + mCoop.NameOf(Victim) + (Stun > 0 ? ". You'll be shocked if they break free" : "");
            }
            else
            {
                var grappled = mHolders.Length > 0; var tethered = mTethered.Length > 0;
                title = grappled && tethered ? "Warning: grappled and tethered" : tethered ? "Warning: tethered" : grappled ? "Warning: grappled" : "Warning: somebody holds you";
                before = string.Join(", ", new[] { By("held by ", mHolders), By("tethered by ", mTethered), By("in the hands of ", mGrasped) }.Where(t => t != "").ToArray()) + ". Tap"; after = "to break free";
                sKey[0] = KeyPictures.Of(Act.ThrustMoveUp, "Space"); full = (float)mStruggle.Progress;
            }
            var keys = after == "" ? null : sKey;
            var wide = Mathf.Min(Mathf.Max(540, Hud.LineWide(before, keys, after, 14, 25) + 48), Hud.Width - 40);
            Top = HudSpace.Bottom(136, High) + High;
            float x = (Hud.Width - wide) / 2, y = Hud.Height - Top, middle = Hud.Width / 2;
            Hud.Fill(x, y, wide, High, new Color(warns ? 0.16f : 0.05f, 0.03f, 0.03f, 0.82f));
            Hud.Shape(HudShapes.Stripes, x, y, wide, Tape, Hud.Amber, 0, wide / 28, Tape / 28); Hud.Shape(HudShapes.Stripes, x, y + High - Tape, wide, Tape, Hud.Amber, 0, wide / 28, Tape / 28);
            var pulse = warns ? 0.75f + 0.25f * Mathf.Sin(Time.realtimeSinceStartup * 7) : 1;   // about once a second
            Hud.Words(warns ? "! " + title + " !" : title, x, y + 19, wide, 30, 22, warns ? Hud.With(Color.Lerp(Hud.Red, Color.white, 0.45f), pulse) : Color.white, Lies.Middle, shadow: true);
            Hud.Line(before, keys, after, middle, y + 52, 26, 14, 25, Hud.Amber);
            Hud.Bar(x + 24, y + 88, wide - 48, 14, full, warns && !Held ? Hud.Red : Hud.Amber);
        }
        static readonly KeyPicture[] sKey = new KeyPicture[1];

        public bool Showing { get { return Held || Stunned || Victim >= 0; } }
    }

    // With the tethers, which are the grapple's too.
    sealed class GrapplingFeature : Feature
    {
        readonly Coop mCoop;
        public GrapplingFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Grappling;
        public override When Runs => When.Together;
        public override string WithoutPatches => "Players can't grapple each other";
        public override void Patch(PatchSet patches) { Catching.Patch(patches.Of(typeof(Catching))); }

        public override void Receive(Inbox on)
        {
            on.Receive(Messages.Launch, (frame, launch) => { if (mCoop.Knows(frame.From)) mCoop.Catch.Receive(frame.From, launch); });
            on.Receive(Messages.Leash, (frame, leash) => { if (mCoop.Knows(frame.From)) mCoop.Catch.Tethers.Receive(frame.From, leash); });
            on.Receive(Messages.Freed, (frame, freed) => { if (mCoop.Knows(frame.From)) mCoop.Catch.Receive(frame.From, freed); });
        }

        public override void Begin(int visit) { mCoop.Catch = new Catching(mCoop, mCoop.Send); }
        public override void Left(int player, bool onPurpose) { mCoop.Catch.Tethers.Gone(player); }
        public override void Update() { mCoop.Catch.Update(mCoop.HeldBy, true, mCoop.Playing); mCoop.Catch.Tidy(); }

        // A physics step can come between a click on Disconnect and the next Update.
        public override void FixedUpdate() { if (mCoop.Connected && mCoop.ShipReady && !Game.Loading) mCoop.Catch.Drag(); }
        public override void Boxes() { if (mCoop.Session != null) mCoop.Catch.Show(); }
        public override void End() { try { if (mCoop.Catch != null) mCoop.Catch.Stop(); } finally { mCoop.Catch = null; } }
    }
}
