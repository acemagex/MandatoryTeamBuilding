// Other players' cutters hurt this PC's own player: the splitsaw takes off limbs and cuts them in two, the stinger burns holes. Only where the
// host allows it, in the career as in Free Play.
//
// The shooter's PC decides what was hit, and the host whether it counts (Hitting.cs). What a hit then costs is in OwnWounds.cs, Injury.cs takes it
// from the player, and CloneBill.cs has who pays for a clone.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class Harm
    {
        static Coop Coop { get { return Coop.Instance; } }
        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        public static int Stings, Cuts;   // for tests: hits taken
        public static Func<bool> TestOff;  // for tests: stop hurting for a while

        public static bool Able;   // the feature is on
        public static bool On { get { return Able && Coop != null && Coop.Level != null && Dials.Cutters.Allowed.On && Coop.ShipReady && !Game.Loading && !Campaign.InHab && GameSession.CurrentGameState == GameSession.GameState.Gameplay; } }

        public static bool Here { get { return Able && Coop != null && Coop.Level != null && Coop.Visit != 0 && Coop.ShipReady && !Game.Loading && !Campaign.InHab; } }   // in a ship, whatever the rules are

        // The game goes on for this player, so a hit counts at once, and no window of theirs changes that (the owner, 2026-12-25). Also in the shop, at a message window (NIS) and in the pause menu, where our
        // RunsOn lets the time run: the game takes the health there as well, and only keeps its death screen until they are back.
        public static bool Runs => GameSession.CurrentGameState == GameSession.GameState.Gameplay || GameSession.CurrentGameState == GameSession.GameState.NIS || GameSession.CurrentGameState == GameSession.GameState.Paused;
        static bool Goes => Here && Dials.Cutters.Allowed.On && Runs;
        public static bool Focused => TestFocus ?? (LynxControls.Instance == null || LynxControls.Instance.IsGameFocused);
        public static bool? TestFocus;     // for tests

        public static bool FreePlay => GameSession.CurrentSessionType == GameSession.SessionType.FreeMode;

        // Whether this player can be hurt now at all: alive, and not made safe by the game. In Free Play it makes everybody safe, and a crew rule says otherwise.
        static bool Hurtable(bool now, out Entity me)
        {
            me = now ? Injury.Me() : Entity.Null;
            if (me == Entity.Null || !Injury.Living() || (TestOff != null && TestOff())) return false;
            var m = Manager;
            return FreePlay ? Dials.Cutters.FreePlay.On : !m.HasComponent<Invulnerable>(me) && !m.HasComponent<InvulnerableHealth>(me);
        }

        // The host says that this player was hit. In the life of which it is about, and not in the next one. True when it did something to them.
        public static bool Hit(WoundNews news)
        {
            if (news.Life != Noticing.Past.Life || !Hurtable(Goes, out var me)) return false;
            if (!OwnWounds.Hit(me, news, FreePlay)) return false;
            if (news.Cause == HurtCause.Stinger || news.Cause == HurtCause.StingerHead) Stings++; else Cuts++;
            return true;
        }

        public static void Update()
        {
            if (Coop == null) return;
            Hitting.Update();
            if (Hurtable(Goes, out var me)) PassOn.Update(me); else PassOn.Forget();
            if (Here) { OwnWounds.Update(); Kits.Update(); LostArms.Update(); } else if (OwnWounds.Any) OwnWounds.LetGo();   // another ship, or alone again: whole again
            Gusts.Update(); CloneBill.Update(); Noticing.Late(); Debris.Update(); Suffering.OfTheDead(); BodyFates.Thaw();
        }

        // What CloneBill counts stays: it is about who pays, and a new shift clears it.
        public static void LetGo()
        {
            Able = false;
            OwnWounds.LetGo(); Kits.LetGo(); OwnDying.LetGo(); Gusts.LetGo(); Machines.LetGo(); BodyFates.LetGo();
            Hitting.Clear(); Debris.Clear(); PassOn.Forget(); Suffering.Bury();
        }
    }

    sealed class HarmFeature : Feature
    {
        readonly Coop mCoop;
        public HarmFeature(Coop coop) { mCoop = coop; Hurts.Blew = coop.Blew; Hurts.Listen(FeatureId.Harm, Noticing.Log); Hurts.Listen(FeatureId.Harm, CloneBill.Take); Hurts.Listen(FeatureId.Harm, Hitting.Died); Hurts.Listen(FeatureId.Harm, Debris.Take); }
        public override FeatureId Is => FeatureId.Harm;
        public override When Runs => When.Always;       // the rule is asked in Harm.On: who pays for a clone also counts for a throw
        public override string WithoutPatches => "Cutters hurting players is off";
        public override void Patch(PatchSet patches) { CloneBill.Patch(patches.Of(typeof(CloneBill))); Noticing.Patch(patches.Of(typeof(Noticing))); DeathReport.Patch(patches.Of(typeof(DeathReport))); LostArms.Patch(patches.Of(typeof(LostArms))); OwnVisor.Patch(patches.Of(typeof(OwnVisor))); Gusts.Patch(patches.Of(typeof(Gusts))); Machines.Patch(patches.Of(typeof(Machines))); }
        public override void Receive(Inbox on)
        {
            on.Receive(Messages.Killed, (frame, killed) => { if (!mCoop.Knows(frame.From)) return; CloneBill.Receive(frame.From, killed); Hitting.Died(frame.From, killed); });
            on.Receive(Messages.Hurt, (frame, news) => { if (mCoop.Knows(frame.From)) Debris.Receive(frame.From, news); });
            Hitting.Receive(on, mCoop.Knows);
        }
        public override void Begin(int visit) { Hitting.Clear(); Harm.Able = true; Machines.Begin(); BodyFates.Begin(); }
        public override void Joined(int player, bool another) { if (another) CloneBill.Forget(player); Hitting.Joined(player, another); }   // it was the one who had this number before
        public override void Update() { OwnDying.Update(); }
        public override void FixedUpdate() { Machines.Step(); }
        public override void Late() { Harm.Update(); }
        public override void End() { Harm.LetGo(); }
    }
}
