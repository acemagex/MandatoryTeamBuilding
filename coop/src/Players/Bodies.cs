// The dead of this ship, on this PC: their limp bodies, how many stay, when they come to rest, and what a dead player sees. How one body is made: LimpBody.cs.
// With others in the ship, Ship\SharedBodies.cs says how they died (Fall), who moves which piece (Led) and in which order it is cut (Ask, Do). Alone, everything is done here at once.
// How they are still there after a night in the Hab, and for whoever comes later: BodiesStay.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    // How somebody died, for their body: what killed them, and how they stood and flew. With a pose it comes out the same on every PC.
    public struct Death
    {
        public int Player; public HurtCause Cause;
        public int Bone; public P3 At, Way;   // the hit that killed them, as Wounds.Dies has it. Bone -1: only limp
        public Vector3 Speed, Spin;           // m/s, and radians a second
        public bool Elsewhere;                // another PC moves that body, so the hit pushes it there and not here
        public BodyPose Pose; public Vector3 Place; public Quaternion Facing;   // as LimpBody.Pose gives them. Null: as their figure stands on this PC, and with its speed
        public Fate Fate;                     // what it makes of the body. Null: nothing
    }

    // One death, however many pieces the body is in. Or an arm or a leg of somebody who lives on, until they die.
    public sealed class DeadBody
    {
        public readonly int Player;
        public readonly List<LimpBody> Pieces = new List<LimpBody>();
        public bool Watched { get; internal set; }   // its player looks out of it, until they are back
        public bool Goes { get; internal set; }      // as soon as nobody looks, or in a moment
        static int sNumber; public readonly int Number = ++sNumber;   // on this PC, and the same also when it comes apart
        public int Cuts, Holes;                      // since the death: after a few of them nothing more happens to it
        public readonly Remains Remains;             // what the furnace and the processor have had of this life, limbs that came off before the death included
        internal float Until; internal bool Held; internal int Told;
        internal readonly bool Limb; internal bool Old;   // Limb: of somebody who lives on. Old: of an earlier life, so it won't go with their next body
        // For making it again (BodiesStay.cs): how it stood when it went limp, what their life had done to it up to this wound, and what was done to it since.
        internal BodyPose Stood; internal Vector3 Place; internal Quaternion Facing; internal List<Scar> Before = new List<Scar>(); internal int Wound = int.MaxValue; internal readonly List<Scar> Scars = new List<Scar>();
        internal bool Again;   // it was made again here
        internal bool Charred;                  // by its death, so it smokes. How each piece looks is LimpBody.Fate
        internal double Froze, Asked;           // Time.timeAsDouble: since when a piece of it is frozen, and when this PC last asked to thaw it (Damage\BodyFates.cs). 0: not
        public DeadBody(int player, Remains remains, bool limb = false) { Player = player; Remains = remains; Limb = limb; }
    }

    public sealed partial class Bodies
    {
        const float LeastReach = 3;        // metres, for an explosion that the game lets push nobody
        const float MostSpin = 5;          // radians a second: the figures of others turn as fast as somebody moves the mouse
        const float Beside = 1;            // seconds until they push each other: they are in each other where they were cut
        const float Begins = 2;            // seconds in which this player may still be put where they begin, after a body was made there or they are back

        sealed class Steady : MonoBehaviour { public Action Then; void FixedUpdate() { if (Then != null) Then(); } }

        readonly Coop mCoop;
        readonly List<DeadBody> mAll = new List<DeadBody>();   // the oldest first
        GameObject mHelper; bool mBroken; int mStep;
        DeadBody mMine; Transform mCamera; Vector3 mWasAt; Quaternion mWasTurned, mView; Collider[] mMe;
        struct Near { public LimpBody Piece; public Collider[] Past; public float Until; public bool Out; }   // Out: and not before it is out of those
        readonly List<Near> mNear = new List<Near>();
        static Bodies sNow;

        public IList<DeadBody> All => mAll;
        public IEnumerable<LimpBody> Pieces => mAll.SelectMany(d => d.Pieces);
        public bool Watching => mMine != null;
        public event Action<DeadBody, Death> Fell;   // this player's own death, with the pose and before the hit has done anything to the body: what the others have to be told
        public event Action<LimpBody, LimpBody[]> CameApart;   // a piece has become these. One of them is still the same LimpBody
        public event Action<DeadBody, int> CameOff;  // a limb of somebody who lives on, by the number of the wound
        public event Action<DeadBody, LimpBody> Burnt;          // a reactor leaves nothing of it. It is still here, and gone right after
        public event Action<DeadBody, LimpBody, CutKind> Went;   // a machine takes this piece, on every PC. It is still here, and gone right after
        public Func<DeadBody, BodyCut, bool> Asks;   // whoever brings cuts in order for all PCs. False: nobody else has that body
        public Func<LimpBody, bool, bool> Led;       // whether another PC says where a piece is. Asked in every second physics step, with whether this player holds it
        public Func<LimpBody, bool> Moves;           // whether this PC says where a piece is. Only that one may push it: on another it would look as if this player had bumped into it
        public Func<Death, Fate> Makes;              // what this player's death makes of their body (Damage\BodyFates.cs). It gets the pose too, if there is one
        public Action<Death> Awaits;                 // another player's death that Wounds.Dies was told of, while the network carries bodies
        public bool Carried;                          // the network says how the others died (Fall), so Wounds.Dies waits for that

        public Bodies(Coop coop) { mCoop = coop; sNow = this; }

        static class Its   // what the game is about to show as explosions
        {
            public static readonly Private<System.Collections.IList> Effects = new Private<System.Collections.IList>(typeof(ExplosionSystem), "mPendingExplosionFXs");
            public static readonly Type Effect = HarmonyLib.AccessTools.Inner(typeof(ExplosionSystem), "PendingExplosionFX");
            public static readonly Private<Vector3> At = new Private<Vector3>(Effect, "Position");
        }

        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(GameSession), "OnPlayerDeath", before: "BeforeDeath");
            patches.Add(typeof(Player), "OnRespawned", after: "AfterBack");
            patches.Add(typeof(PlayableAreaUIController), "TeleportPlayer", before: "BeforePutBack", optional: true);
            patches.Add(typeof(HandGrab), "get_ShouldRelease", after: "AfterLetsGo", optional: true);
            BodyMissile.Patch(patches.Of(typeof(BodyMissile)));
            if (!patches.Has(typeof(Its))) return;
            patches.Add(typeof(ExplosionSystem), "MarkExplosiveForDestruction", before: "BeforeExploded", optional: true);
            patches.Add(typeof(ExplosionSystem), "SpawnPendingFX", before: "BeforeEffects", optional: true);
        }

        // ---- A hand that has a limb

        // The game's hand lets go of anything that is no ship part, unless it is held in place: it takes that for a part that is gone. The grapple doesn't ask.
        static void AfterLetsGo(HandGrab __instance, ref bool __result)
        {
            if (!__result || sNow.mAll.Count == 0) return;
            var has = __instance.GrabbedRigidbody; if (has != null && has.gameObject.activeInHierarchy && sNow.IsLimb(has)) __result = false;
        }

        bool IsLimb(Rigidbody body)
        {
            foreach (var dead in mAll) foreach (var piece in dead.Pieces) for (var i = 0; i < Limbs.Count; i++) if (ReferenceEquals(piece.Limb(i), body)) return true;
            return false;
        }

        // The piece of a body that this is a shape of, or null. The game has things of its own on that layer.
        public static LimpBody Of(Collider shape) => sNow == null || shape == null || shape.gameObject.layer != LimpBody.Layer ? null : sNow.Pieces.FirstOrDefault(p => p.Has(shape));

        // ---- Who dies, and who is back

        static void BeforeDeath() { sNow.Try("a body for this player", () => sNow.Mine(new Death { Player = sNow.mCoop.MyNumber, Bone = -1 })); }
        static void AfterBack() { sNow.Try("the view of a player who is back", () => sNow.Back()); sNow.mCoop.Wounds.NewLife(sNow.mCoop.MyNumber); }   // that one can't throw
        // Whoever stays outside too long is put back at the start while they live, and after a death in Free Play the mod asks for the same (ShortDeath). This is before they are moved.
        static void BeforePutBack() { sNow.Try("a player who is put back at the start", () => { foreach (var piece in sNow.Pieces) sNow.Under(piece); }); }

        // Null: there is none, as their suit can't bend here. Whoever has fallen already keeps the body that they have.
        public DeadBody Fall(Death death)
        {
            DeadBody dead = null;
            Try("the body of player " + death.Player, () => dead = death.Player == mCoop.MyNumber ? Mine(death) : Theirs(death));
            return mBroken ? null : dead;
        }
        public bool Fallen(int player) { return player == mCoop.MyNumber ? Watching : mCoop.Hidden(player) || mComing.Any(k => k.Down && k.Player == player); }

        DeadBody Theirs(Death death)
        {
            if (mCoop.Hidden(death.Player)) return Last(death.Player);
            var figure = mCoop.TakeFigure(death.Player); if (figure == null) return null;
            if (death.Pose == null) { death.Speed = BodyMeshes.V(figure.Motion.Speed); death.Spin = Vector3.ClampMagnitude(BodyMeshes.V(figure.Motion.Spin) * Mathf.Deg2Rad, MostSpin); }
            else try { var stands = new Joints(mCoop.Kit.Body); stands.Set(death.Pose); figure.Show(stands, BodyMeshes.P(death.Place), BodyMeshes.P(death.Facing)); } catch { figure.Destroy(); throw; }
            var dead = Add(figure, death.Player, death.Speed, death.Spin, false); mCoop.Hide(death.Player, true); Killed(dead, death); Ended(dead, death); return dead;
        }

        // What killed them, done to the body. It isn't one of the few cuts and holes that a dead body takes.
        void Killed(DeadBody dead, Death death)
        {
            if (death.Bone < 0) return; var piece = dead.Pieces[0]; var bone = piece.Figure.Bone(death.Bone);
            if (death.Cause == HurtCause.StingerHead) Hole(dead, piece, death.Bone, death.At, death.Way, !death.Elsewhere);
            else if (death.Cause == HurtCause.Splitsaw)
            {
                var pose = piece.Pose(out var place, out var facing); var back = Quaternion.Inverse(facing); var normal = BodyMeshes.P(back * (bone.rotation * BodyMeshes.V(death.Way.Unit)));
                var away = P3.Dot(normal, BodyMeshes.P(back * (bone.position + bone.rotation * BodyMeshes.V(death.At) - place))); InTwo(dead, piece, pose, normal, away);
                Note(dead.Scars, new Scar { Cut = new BodyCut { Is = CutKind.InTwo, Bone = (byte)death.Bone, At = death.At, Way = normal, Away = away, Pose = pose } });
            }
            dead.Cuts = dead.Holes = 0;
        }

        // What the death has made of them. After the cut that killed them, so both halves are burnt. Without a pose there is only what lies on the suit: each PC would freeze them in another one.
        void Ended(DeadBody dead, Death death)
        {
            var fate = death.Fate; if (fate == null || !fate.Any) return; if (death.Pose == null) fate = new Fate(fate.Coat, gone: fate.Gone);
            var body = dead.Pieces[0]; if (fate.Gone) { mCoop.Wounds.Cuts.Then(() => Vanishes(dead, body)); return; }   // not before the holes that somebody is still at
            dead.Charred = fate.Coat == Coat.Charred; Become(dead, body, fate, fate.Stiff || fate.Flat > 0 ? death.Pose : null);
        }

        // Every PC does it by itself, by what the death said. A limb that they had lost before lies elsewhere, and stays.
        void Vanishes(DeadBody dead, LimpBody piece)
        {
            if (!mAll.Contains(dead) || !dead.Pieces.Contains(piece)) return;
            if (Burnt != null) try { Burnt(dead, piece); } catch (Exception e) { mCoop.Log.LogWarning("A body was gone without a sign of it: " + e); }
            Rid(dead, piece); mCoop.Log.LogInfo("Bodies: the reactor left nothing of player " + dead.Player);
        }

        DeadBody Mine(Death death)
        {
            if (mBroken || Watching) return mMine;
            var body = Doing.MyBody(); var camera = LynxCameraController.MainCameraTransform; if (body == null || camera == null) return null;
            var figure = mCoop.Own.Give(); if (figure == null) { death.Speed = body.velocity; death.Spin = body.angularVelocity; death.Fate = Makes?.Invoke(death); Tell(null, death); return null; }   // the player has the game's own body, so they have its own death too
            try { figure.See(SeenBy.Limp); } catch { figure.Destroy(); throw; }
            mMine = Add(figure, mCoop.Own.Player, body.velocity, body.angularVelocity, true);
            mOut = 0; mCamera = camera; mLast = camera.position; mWasAt = camera.localPosition; mWasTurned = camera.localRotation; mView = camera.rotation;
            mMe = body.GetComponentsInChildren<Collider>(true); foreach (var piece in mMine.Pieces) piece.Through(mMe, true);
            death.Speed = body.velocity + Thrown(mMine.Pieces[0], body.velocity); death.Spin = body.angularVelocity; death.Pose = mMine.Pieces[0].Pose(out death.Place, out death.Facing); death.Fate = Makes?.Invoke(death);
            Tell(mMine, death); Killed(mMine, death); Ended(mMine, death); return mMine;
        }

        void Tell(DeadBody dead, Death death) { if (Fell != null) try { Fell(dead, death); } catch (Exception e) { mCoop.Log.LogWarning("The others weren't told how you died: " + e); } }

        // They have a new body and look through its eyes. The old one is seen from outside from now on. The game has one place for whoever is back, where they began: any body may lie there, also this one.
        void Back()
        {
            var was = mMine; mMine = null; if (was == null) return;
            if (mCamera != null) { mCamera.localPosition = mWasAt; mCamera.localRotation = mWasTurned; }
            was.Watched = false;
            foreach (var piece in was.Pieces) { piece.Figure.See(SeenBy.Others); if (mMe != null) piece.Through(mMe, false); }
            foreach (var piece in Pieces) Under(piece);
        }

        // figure: as it stands at that moment, taken off whoever had it (Avatar.Release, OwnBody.Give). It is gone with the body, also when this fails.
        public DeadBody Add(PlayerBody figure, int player, Vector3 speed, Vector3 spin, bool watched)
        {
            var dead = new DeadBody(player, Life(player)) { Watched = watched, Before = Scars(player) }; dead.Pieces.Add(Make(figure, speed, spin)); Stands(dead);
            // What they have lost in this life belongs to the body, and goes with it.
            foreach (var limb in mAll.Where(d => d.Limb && d.Player == player && !d.Old).ToArray()) { dead.Pieces.AddRange(limb.Pieces); dead.Scars.AddRange(limb.Scars.Where(s => s.Wound == 0)); mAll.Remove(limb); }
            mAll.Add(dead);
            mCoop.Log.LogInfo("Bodies: player " + player + " went limp at " + speed.magnitude.ToString("F1") + " m/s, and " + mAll.Count + " are here");
            return dead;
        }

        LimpBody Make(PlayerBody figure, Vector3 speed, Vector3 spin)
        {
            var start = Timing.Start(); LimpBody limp; UnityEngine.Object.DontDestroyOnLoad(figure.Root);   // it goes when we say so, and not with a scene
            try { limp = new LimpBody(mCoop.Kit, figure, speed, spin); } catch { figure.Destroy(); throw; }
            if (mHelper == null)
            {
                mHelper = new GameObject("ShipCoop bodies") { hideFlags = HideFlags.HideAndDontSave }; UnityEngine.Object.DontDestroyOnLoad(mHelper);
                mHelper.AddComponent<Steady>().Then = () => Try("the bodies", Steps); mHelper.AddComponent<LateInFrame>().Then = () => Try("the view of a dead player", See); Application.onBeforeRender += BeforePicture;
            }
            Timing.Stop("mod: making a limp body", start); return limp;
        }

        // An arm or a leg came off somebody, and they live on. body: theirs, which has its stump already. look: what came off. normal: of the cut in the world, pointing at that. speed: the player's.
        // me: their own colliders on this PC, or null.
        public void Loose(int player, PlayerBody body, BodyLook look, Vector3 normal, Vector3 speed, Collider[] me, int wound = 0)
        {
            Try("a loose limb", () =>
            {
                var turn = Vector3.Cross(normal, Vector3.up); var limb = Make(body.Sibling(look), speed + normal * Dials.Wounds.Apart, (turn.sqrMagnitude > 0.01f ? turn.normalized : Vector3.right) * 1.5f); if (me != null) Past(limb, me);
                var whole = mAll.FirstOrDefault(d => d.Pieces.Any(p => p.Figure == body)); if (whole != null) { var rest = whole.Pieces.First(p => p.Figure == body); rest.Fit(); whole.Pieces.Add(limb); if (CameApart != null) CameApart(rest, new[] { rest, limb }); return; }   // they have died meanwhile
                var one = new DeadBody(player, Life(player), true) { Before = Scars(player), Wound = wound }; one.Pieces.Add(limb); Stands(one); mAll.Add(one); if (CameOff != null) CameOff(one, wound);
            });
        }

        // They look through their own eyes again, or are to be seen again. Whatever limbs are still here are from an earlier life: the body they belonged to is gone, or never was one.
        public void NewLife(int player)
        {
            if (player == mCoop.MyNumber) Try("the view of a player who is back", Back); else mCoop.Hide(player, false);   // in Free Play the game never says that they are back
            foreach (var d in mAll) if (d.Limb && d.Player == player) d.Old = true;
            foreach (var k in mComing) if (k.Player == player) { k.Down = false; k.Old |= k.Limb; }
            mLives.Remove(player); mScars.Remove(player);
        }

        readonly Dictionary<int, Remains> mLives = new Dictionary<int, Remains>();   // of the lives that go on now
        Remains Life(int player) { if (!mLives.TryGetValue(player, out var it)) mLives.Add(player, it = new Remains()); return it; }

        // A death that was none: the body of this life goes, with every piece of it. Before NewLife, as they are out of sight exactly while there is one.
        public void TakeBack(int player)
        {
            if (!Fallen(player) || Unlay(k => k.Down && k.Player == player)) return; var last = Last(player); if (last != null) Try("a death that was none", () => Remove(last));
        }

        // Their newest whole body, and none from before this shift.
        DeadBody Last(int player) => mAll.LastOrDefault(d => d.Player == player && !d.Limb && !d.Old);

        public void Remove(DeadBody dead)
        {
            if (dead == mMine) Back();
            foreach (var piece in dead.Pieces) piece.Destroy();
            mNear.RemoveAll(n => dead.Pieces.Contains(n.Piece));
            mAll.Remove(dead);
        }

        void Clear() { StopMaking(); mComing.Clear(); while (mAll.Count > 0) Remove(mAll[mAll.Count - 1]); }

        // ---- What goes on with them

        // In every frame. inShip: not in the Hab, nor while a ship is loaded.
        public void Update(bool inShip)
        {
            Stay(inShip); if (!inShip) { mLives.Clear(); mScars.Clear(); mBroken = false; return; }
            if (mAll.Count == 0) return;
            if (mAll.Count > Staying.Fewest) Go(mAll.Where(d => !d.Limb && d.Pieces.Count > 0).ToArray(), Staying.Within(Dials.Bodies.Kept.Whole));
            if (mAll.Count(d => d.Limb) > Dials.Bodies.LimbsKept.Whole) Go(mAll.Where(d => d.Limb).ToArray(), Dials.Bodies.LimbsKept.Whole);
            if (mAll.Where(d => !d.Goes).Sum(d => d.Pieces.Count) > Dials.Bodies.Pieces.Whole) Go(mAll.ToArray(), mAll.Count(d => !d.Goes) - 1);
            for (var i = mNear.Count - 1; i >= 0; i--) if (!(mNear[i].Out && mNear[i].Piece.Within(mNear[i].Past)) && Time.time > mNear[i].Until) { mNear[i].Piece.Through(mNear[i].Past, false); mNear.RemoveAt(i); }
            // One that a machine has taken whole. It stays known until its player is back, or their death would look like that of the body before.
            for (var i = mAll.Count - 1; i >= 0; i--) if (mAll[i].Pieces.Count == 0 && (mAll[i].Limb || !Fallen(mAll[i].Player))) Remove(mAll[i]);
            for (var i = mAll.Count - 1; i >= 0; i--) if (mAll[i].Goes && !mAll[i].Held && (Time.time > mAll[i].Until || !mAll[i].Pieces.Any(p => p.Figure.Visible))) Remove(mAll[i]);
        }

        // The oldest of these go, until no more than most stay.
        static void Go(DeadBody[] all, int most)
        {
            for (int next; (next = Staying.Next(all.Select(d => new Staying.One { Held = d.Held, Watched = d.Watched, Goes = d.Goes }).ToArray(), most)) >= 0;) { all[next].Goes = true; all[next].Until = Time.time + Dials.Bodies.Leaves; }
        }

        void Past(LimpBody piece, Collider[] others) { piece.Through(others, true); mNear.Add(new Near { Piece = piece, Past = others, Until = Time.time + Beside }); }

        // One may lie where this player begins, or is back after a death. It stays there and they aren't pushed away: it doesn't touch them until they are out of it, as with two players in the same spot (Bumping.cs).
        // As they come back, the game doesn't count them as there yet: then it is the shapes that they died with, which are the same.
        void Under(LimpBody piece) { var me = Doing.MyBody(); var mine = me != null ? me.GetComponentsInChildren<Collider>(true) : mMe; if (mine == null) return; piece.Through(mine, true); mNear.Add(new Near { Piece = piece, Past = mine, Until = Time.time + Begins, Out = true }); }

        void Steps()
        {
            if (++mStep % 2 != 0 || mAll.Count == 0) return;
            var start = Timing.Start();
            foreach (var dead in mAll) { dead.Held = false; foreach (var piece in dead.Pieces) { piece.Figure.PackBack(Time.fixedDeltaTime * 2); var held = piece.Held; dead.Held |= held; if (Led == null || !Led(piece, held)) piece.Look(Time.fixedTimeAsDouble, held); } }
            Timing.Stop("mod: limp bodies", start);
        }

        // Late in the frame, once the game has put the camera where it wants it: on the head, wherever that drifts.
        void See()
        {
            if (mMine == null || mCamera == null) return;
            var head = mMine.Pieces.FirstOrDefault(p => p.HasHead); if (head == null) { Put(null); return; }
            mView = Quaternion.RotateTowards(mView, BodyMeshes.V(DeadView.Toward(BodyMeshes.P(head.View), BodyMeshes.P(head.Eyes), ToSee(head), Dials.Deaths.ViewAside)), Dials.Deaths.ViewTurn * Time.deltaTime);
            // Back at once, as something may be in the way. Out no faster than the view turns there, so that nothing jumps when what was in the way has gone.
            mOut = Mathf.Min(Room(head, DeadView.Out(BodyMeshes.P(head.View), BodyMeshes.P(mView), Dials.Deaths.ViewOut)), mOut + LeansOut * Time.deltaTime); Put(head);
        }

        // As far as there is room: a dead face may lie right on a wall, and the view isn't to look through that.
        float Room(LimpBody head, float most)
        {
            if (most <= 0) return 0;
            var hits = Physics.SphereCastNonAlloc(head.Eyes, Wall, head.View * Vector3.forward, sHits, most, ~0, QueryTriggerInteraction.Ignore);   // a ball, as a single line can pass close by a wall
            for (var i = 0; i < hits; i++)
            {
                var it = sHits[i].collider; if ((mMe != null && Array.IndexOf(mMe, it) >= 0) || head.Has(it)) continue;   // a limb that came off does count
                most = Mathf.Min(most, sHits[i].distance);   // 0 for what it touches from the start
            }
            return most;
        }
        const float LeansOut = 0.8f;   // metres a second
        const float Wall = 0.1f;   // metres: the camera cuts things open that come nearer than 6 cm
        static readonly RaycastHit[] sHits = new RaycastHit[16]; float mOut; Vector3 mLast;

        // Cut in two: the other half. Else hands and shins, also those that came off.
        readonly List<P3> mToSee = new List<P3>();
        List<P3> ToSee(LimpBody head)
        {
            mToSee.Clear();
            foreach (var piece in mMine.Pieces) if (piece != head && (piece.Limb(Limbs.Chest) != null || piece.Limb(Limbs.Pelvis) != null)) for (var i = 0; i < Limbs.Count; i++) Add(piece, i);
            if (mToSee.Count == 0) foreach (var piece in mMine.Pieces) { Add(piece, Limbs.LeftForearm); Add(piece, Limbs.RightForearm); Add(piece, Limbs.LeftShin); Add(piece, Limbs.RightShin); }
            return mToSee;
        }
        void Add(LimpBody piece, int limb) { var there = piece.Limb(limb); if (there != null) mToSee.Add(BodyMeshes.P(there.worldCenterOfMass)); }

        // Once more right before the camera draws, whatever has moved it after LateUpdate: 0.0 cm from the head in every picture (run 132).
        void BeforePicture() { if (mMine != null && mCamera != null) Try("the view of a dead player", () => Put(mMine.Pieces.FirstOrDefault(p => p.HasHead))); }
        // Without a head, as it went into the furnace, one goes on looking from where it was last.
        void Put(LimpBody head) { if (head != null) mLast = From(head); mCamera.SetPositionAndRotation(mLast, mView); }
        public Vector3 From(LimpBody head) => head.Eyes + head.View * Vector3.forward * mOut;

        // ---- Holes and cuts. The same for whoever decides about them: a message, or this player's own cutter (Wounds.cs)

        // What this player does to a body that lies there. With others in the ship it is only done when the host says so (Do), on every PC in the same order.
        public void Ask(DeadBody dead, BodyCut cut) { if (!cut.ByMachine && dead.Pieces.All(p => p.Flat)) return; if (Asks == null || !Asks(dead, cut)) Do(dead, cut); }

        public void Do(DeadBody dead, BodyCut cut)
        {
            var at = cut.At; if (cut.Is == CutKind.Limb && !Wound.Stump(mCoop.Kit.Body, cut.Bone, cut.Way, cut.Away, out at)) return;
            // In its turn: while a cut from before is still being made here, the body is whole, and all of it would go instead of the one half.
            if (cut.ByMachine) { mCoop.Wounds.Cuts.Then(() => { var its = With(dead, cut.Bone, at); if (its != null) Taken(dead, its, cut.Is); }); Note(dead.Scars, new Scar { Cut = cut }); return; }
            var piece = With(dead, cut.Bone, at); if (piece == null || piece.Flat) return;   // after the machines, as those do take one that is flat
            if (cut.Is == CutKind.Thawed) { if (piece.Fate.Stiff) Become(dead, piece, piece.Fate.Thawed()); return; }   // no scar: each piece is kept as it is
            if (cut.Is == CutKind.Hole) { if (dead.Holes < Dials.Bodies.Holes.Whole) Hole(dead, piece, cut.Bone, at - cut.Way * 0.5f, cut.Way, Moves == null || Moves(piece)); return; }
            if (!cut.Same && dead.Cuts >= Dials.Bodies.Cuts.Whole) return;
            var cuts = dead.Cuts;
            if (cut.Is == CutKind.Limb) Off(dead, piece, cut.Bone, cut.Way, cut.Away);
            else if (cut.Is == CutKind.InTwo) InTwo(dead, piece, cut.Pose, cut.Way, cut.Away, null, cut.Bone, at);
            else Torn(dead, piece, cut.Torn, cut.Bone, at);
            if (cut.Is == CutKind.Torn || dead.Cuts > cuts) Note(dead.Scars, new Scar { Cut = cut });
            if (cut.Same) dead.Cuts = cuts;   // both legs at once are one cut
        }

        // What its death or the cold has made of a piece: charred, frosted, frozen stiff, with broken joints, or flat (Fate.cs). Once more for one that thaws. In its turn too: a cut that was asked for before it finds the body as it
        // was. pose: how it is put for that, from whoever decides, as every PC needs the same for one that is frozen or flat; or null for as it lies then. It counts as flat from now on, and not only once its turn comes.
        public void Become(DeadBody dead, LimpBody piece, Fate fate, BodyPose pose = null)
        {
            BodyPose stood = null; if (pose != null) { stood = new BodyPose(); stood.Copy(pose); }
            var due = new Due { Fate = fate }; due.Pieces.Add(piece); mDue.Add(due); piece.Awaits(fate); mUnsettled++;
            mCoop.Wounds.Cuts.Then(() =>
            {
                mUnsettled--; mDue.Remove(due);
                foreach (var one in due.Pieces) if (Still(dead, one) != null) Try("what has become of a body", () => Becomes(dead, one, fate, stood));
            });
        }

        // What waits for its turn. Whatever comes off a piece until then gets the same: a splitsaw that kills somebody cuts them in two first, and both halves are charred.
        sealed class Due { public readonly List<LimpBody> Pieces = new List<LimpBody>(); public Fate Fate; }
        readonly List<Due> mDue = new List<Due>();

        void Becomes(DeadBody dead, LimpBody piece, Fate fate, BodyPose stood)
        {
            var was = piece.Pressed; piece.Become(fate, stood); var pressed = piece.Pressed != was;
            if (stood != null || pressed) { var lies = piece.Pose(out dead.Place, out dead.Facing); dead.Stood = stood ?? lies; }   // the way in which it was pressed is measured in this one
            if (pressed) { Flattens(dead, piece); if (CameApart != null) CameApart(piece, new[] { piece }); }   // what was said of its eleven limbs isn't of this one any more
        }

        // The suit of one that is flat, for a moment later. Also for one that is made again (BodiesStay.cs).
        void Flattens(DeadBody dead, LimpBody piece) { if (piece.Pressed != null) mCoop.Wounds.Cuts.Flat(() => Still(dead, piece), piece.Pressed); }

        // The furnace or the processor has it. However many cuts and holes it has: nothing is left of this piece.
        void Taken(DeadBody dead, LimpBody piece, CutKind by)
        {
            if (Went != null) try { Went(dead, piece, by); } catch (Exception e) { mCoop.Log.LogWarning("A body went into the " + by + " without a sign of it: " + e); }
            Rid(dead, piece);
        }
        void Rid(DeadBody dead, LimpBody piece) { dead.Pieces.Remove(piece); mNear.RemoveAll(n => n.Piece == piece); piece.Destroy(); }

        // The piece of a body that has this place of a bone by now, or null. A cut that was made meanwhile may have parted it from the others.
        public LimpBody With(DeadBody dead, int bone, P3 at)
        {
            LimpBody best = null; var most = 0; if (mAll.Contains(dead)) Best(dead, bone, at, ref best, ref most); return best;
        }

        static void Best(DeadBody dead, int bone, P3 at, ref LimpBody best, ref int most)
        {
            foreach (var piece in dead.Pieces) { var holds = piece.Figure.Look.Is.Holds(bone, at); if (holds > most) { most = holds; best = piece; } }
        }

        // For a wound (Wounds.Where): that bone, in whichever piece has it. All are asked: an arm that came off before its player died has the cut as well, but the stump is what the wound is on. body: the figure that it was made in, of a dead one or a living one.
        public Transform Where(PlayerBody body, int player, bool lives, int bone, P3 at)
        {
            LimpBody best = null; var most = 0;
            foreach (var dead in mAll)
            {
                var its = lives && dead.Limb && !dead.Old && dead.Player == player; if (!its) foreach (var piece in dead.Pieces) its |= piece.Figure == body; if (!its) continue;
                Best(dead, bone, at, ref best, ref most);
            }
            return best == null ? null : best.Figure.Bone(bone);
        }

        // bone, start, along: as Wound.Seen gives them. With gore off there is none. pushes: the beam pushes it too, on this PC.
        public void Hole(DeadBody dead, LimpBody piece, int bone, P3 start, P3 along, bool pushes = false)
        {
            dead.Holes++; P3 at = mCoop.Wounds.Enters(piece.Figure, bone, start, along), asked = piece.Figure.Look.Is.Within(bone, at); piece.Figure.Pierce(int.MaxValue, bone, at, along);
            if (pushes && piece.Plan.Limb[bone] >= 0) { var on = piece.Figure.Bone(bone); piece.Hit(piece.Plan.Limb[bone], on.TransformPoint(BodyMeshes.V(at)), on.rotation * BodyMeshes.V(along.Unit), Dials.Wounds.Push, Dials.Wounds.PushMost); }
            Tell(dead, piece, () => new FreshWound { Is = WoundKind.Hole, Bone = bone, At = BodyMeshes.V(at), Asked = BodyMeshes.V(asked), Out = -BodyMeshes.V(along.Unit) });
            if (Ends.Holes(Ends.Level)) mCoop.Wounds.Cuts.Hole(() => With(dead, bone, asked)?.Figure, bone, start, along, Wounds.HoleSize);
            Note(dead.Scars, new Scar { Cut = new BodyCut { Is = CutKind.Hole, Bone = (byte)bone, At = at, Way = along.Unit } });
        }

        // A limb, by a plane from Wound.Across. A hand, a foot and what is left of a limb are limbs too. One that is gone from there already doesn't count as a cut.
        public void Off(DeadBody dead, LimpBody piece, int bone, P3 normal, float away)
        {
            if (piece.Figure.Look.Is.Off(bone, normal, away) == null || !Wound.Stump(mCoop.Kit.Body, bone, normal, away, out var at)) return;
            dead.Cuts++; Tell(dead, piece, () => new FreshWound { Is = WoundKind.Limb, Bone = bone, At = BodyMeshes.V(at), Out = BodyMeshes.V(normal.Unit) });
            LimpBody on = null;   // when its turn comes: the cut before may have left this limb on another piece
            mCoop.Wounds.Cuts.Limp(() => (on = With(dead, bone, at))?.Figure, bone, normal, away, looks => Parted(dead, on, looks, () => -(on.Figure.Bone(bone).rotation * BodyMeshes.V(normal))), SawMarks.Hot());   // only a splitsaw does this to the dead, as in InTwo
        }

        // pose, normal, away, first: as BodyCuts.InTwo wants them. normal points at the first half. A plane that only grazes the body doesn't count as a cut.
        // bone, at: a place on the piece. When its turn comes, the cut before may have made two of it, and only one of those is meant.
        public void InTwo(DeadBody dead, LimpBody piece, BodyPose pose, P3 normal, float away, bool[] first = null, int bone = -1, P3 at = default(P3))
        {
            var two = piece.Flat ? null : piece.Figure.Look.Is.InTwo(pose, normal, away, first); if (two == null) return;
            dead.Cuts++; Tell(dead, piece, () => Halves(piece, two, normal, away));
            var on = piece;
            mCoop.Wounds.Cuts.InTwo(() => bone < 0 ? Still(dead, piece) : (on = With(dead, bone, at))?.Figure, pose, normal, away, first, looks => Parted(dead, on, looks, () => { on.Pose(out _, out var facing); return facing * BodyMeshes.V(normal.Unit); }), SawMarks.Hot());
        }

        public void Torn(DeadBody dead, LimpBody piece, int[] joints, int bone = -1, P3 at = default(P3))
        {
            if (piece.Flat) return;   // a blast asks here and not in Do
            foreach (var joint in joints)
            {
                if (piece.Plan.Limb[joint] < 0 || piece.Plan.Limb[Bones.Up[joint]] < 0) continue;
                Tell(dead, piece, () =>
                {
                    Transform on = piece.Figure.Bone(Bones.Up[joint]), off = piece.Figure.Bone(joint), next = piece.Figure.Bone(joint + 1);
                    return new FreshWound { Is = WoundKind.Torn, Bone = Bones.Up[joint], At = on.InverseTransformPoint(off.position), Out = on.InverseTransformDirection(next.position - off.position).normalized };
                });
            }
            var from = piece;
            mCoop.Wounds.Cuts.Torn(() => bone < 0 ? Still(dead, piece) : (from = With(dead, bone, at))?.Figure, joints, looks => Parted(dead, from, looks, null));
        }

        // ---- What blood and sounds hear of it (Wounds.Told)

        // wound: what kind, the bone and where on it. The rest is the same for all of the dead.
        void Tell(DeadBody dead, LimpBody piece, Func<FreshWound?> wound)
        {
            mCoop.Wounds.Tell(() =>
            {
                var one = wound(); if (one == null) return null;
                var w = one.Value; var limb = piece.Plan.Limb[w.Bone] < 0 ? null : piece.Limb(piece.Plan.Limb[w.Bone]); if (limb == null) return null;
                w.Player = dead.Player; w.Number = dead.Number * 64 + dead.Told++ % 64; w.Dead = true; w.Body = piece.Figure; w.On = piece.Figure.Bone(w.Bone); w.Speed = limb.velocity; return w;
            });
        }

        // Of a cut in two: beside it, on the half that has the hips, or on the first one.
        static FreshWound? Halves(LimpBody piece, BodyPiece[] two, P3 normal, float away)
        {
            piece.Pose(out var place, out var facing); var way = facing * BodyMeshes.V(normal.Unit); var on = place + way * (away / normal.Length); Func<int, float> off = b => Vector3.Dot(way, piece.Figure.Bone(b).position - on);
            var best = BodyPiece.Beside(two, off, out var kept); if (best < 0) return null; var bone = piece.Figure.Bone(best);
            return new FreshWound { Is = WoundKind.InTwo, Bone = best, At = bone.InverseTransformPoint(bone.position - way * off(best)), Out = bone.InverseTransformDirection(way * (kept == 0 ? -1 : 1)) };
        }

        PlayerBody Still(DeadBody dead, LimpBody piece) { return mAll.Contains(dead) && dead.Pieces.Contains(piece) ? piece.Figure : null; }

        // looks: the pieces, or null when nothing came apart. way: of the first one, in the world; null for away from the middle of all of them.
        void Parted(DeadBody dead, LimpBody piece, BodyLook[] looks, Func<Vector3> way)
        {
            if (looks == null || Still(dead, piece) == null) return;
            Try("a body that came apart", () =>
            {
                var middle = piece.Middle(); var one = way == null ? Vector3.zero : way(); var all = piece.Part(looks); var push = new Vector3[all.Length]; var sum = Vector3.zero;
                for (var i = 0; i < all.Length; i++) { push[i] = (way != null ? (i == 0 ? one : Vector3.zero) : (all[i].Middle() - middle).normalized) * Dials.Wounds.Apart; sum += push[i] * all[i].Mass; }
                sum /= all.Sum(p => p.Mass);   // all together they go on as before
                foreach (var due in mDue) if (due.Pieces.Contains(piece)) foreach (var p in all) if (p != piece) { due.Pieces.Add(p); p.Awaits(due.Fate); }
                for (var i = 0; i < all.Length; i++)
                {
                    all[i].Push(push[i] - sum); if (all[i] == piece) continue;
                    UnityEngine.Object.DontDestroyOnLoad(all[i].Figure.Root); dead.Pieces.Add(all[i]); if (dead.Watched && mMe != null) all[i].Through(mMe, true);
                    foreach (var near in mNear.Where(n => n.Out && n.Piece == piece).ToArray()) { all[i].Through(near.Past, true); mNear.Add(new Near { Piece = all[i], Past = near.Past, Until = near.Until, Out = true }); }   // this player is still inside it
                }
                for (var i = 0; i < all.Length; i++) for (var k = i + 1; k < all.Length; k++) Past(all[i], all[k].Touch);
                if (CameApart != null) CameApart(piece, all);
            });
        }

        // ---- Explosions: the game's own push looks for parts of the ship only

        static float sReach, sPush; static bool sReactor;
        readonly Blasts mBlasts = new Blasts();

        static void BeforeExploded(ExplosionSystem __instance, Entity __0)
        {
            var its = __instance.EntityManager; sReach = sPush = 0;
            sReactor = its.HasComponent<ReactorComponent>(__0) || (its.HasComponent<ExplosiveDamageSettings>(__0) && Mathf.Abs(its.GetComponentData<ExplosiveDamageSettings>(__0).PlayerExplosionDamage) >= Blasts.OfReactor);
            if (!its.HasComponent<ExplosiveForceSettings>(__0)) return; var force = its.GetComponentData<ExplosiveForceSettings>(__0); sReach = force.PlayerForceRadius; sPush = force.PlayerExplosionForce;
        }

        static void BeforeEffects(ExplosionSystem __instance)
        {
            var all = Its.Effects.Of(__instance); if (all != null && all.Count > 0) sNow.Explode(all);
        }
        void Explode(System.Collections.IList all) => Try("bodies near an explosion", () => { foreach (var effect in all) Blown(Its.At.Of(effect), sPush, sReach, sReactor); });

        // The game's explosions happen on the host's PC only, so a guest hears of each from the host. push and reach: the game's own, on a player. health: what it takes from one.
        public void Hears(Vector3 at, float push, float reach, float health) => Try("bodies near an explosion of the host's", () => Blown(at, push, reach, Mathf.Abs(health) >= Blasts.OfReactor));

        void Blown(Vector3 at, float push, float reach, bool reactor)
        {
            var blast = new Blasts.One { At = BodyMeshes.P(at), Speed = reactor ? Dials.Deaths.ReactorPush : push >= Blasts.OfCharge ? Dials.Deaths.ChargePush : Dials.Deaths.BlastPush, Reach = Mathf.Max(LeastReach, reach) * Dials.Deaths.PushReach, Frame = Time.frameCount, Reactor = reactor };
            mBlasts.Add(blast); Blast(at, blast.Speed, blast.Reach);
        }
        public bool ByReactor(Vector3 place, float within) => mBlasts.Reactor(BodyMeshes.P(place), within, Time.frameCount);   // just now

        // Each PC throws the pieces that it moves, and shows the others where they go.
        public void Blast(Vector3 at, float speed, float reach) { foreach (var dead in mAll) foreach (var piece in dead.Pieces) if (Moves == null || Moves(piece)) piece.Blast(at, speed, reach); }

        // This player dies of a blast that came when they had no body yet. Returns how much faster that makes them: the others go on from there, until this PC has told them where each limb is.
        Vector3 Thrown(LimpBody piece, Vector3 speed)
        {
            if (!mBlasts.Throws(BodyMeshes.P(piece.Middle()), BodyMeshes.P(speed), Time.frameCount, out var by, out var more)) return Vector3.zero;
            piece.Blast(BodyMeshes.V(by.At), by.Speed, by.Reach); mCoop.Log.LogInfo("Bodies: the blast throws this player's body, " + more.Length.ToString("F1") + " m/s faster than the " + speed.magnitude.ToString("F1") + " that they had");
            return BodyMeshes.V(more);
        }

        // ---- Whatever goes wrong: no bodies until the next ship, and the game's own death

        void Try(string what, Action act)
        {
            if (mBroken) return;
            try { act(); }
            catch (Exception e)
            {
                mBroken = true; mCoop.Log.LogWarning("Something is wrong with " + what + ", so there are no bodies until the next ship: " + e);
                try { Clear(); } catch (Exception more) { mMine = null; mAll.Clear(); mNear.Clear(); mCoop.Log.LogWarning("And they couldn't be cleared away: " + more); }
            }
        }
    }
}
