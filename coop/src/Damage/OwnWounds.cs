// What a hit costs this PC's own player (docs\design\damage-and-death.md, D1 to D3, D20 and section 7): a deadly one everything, a hole some health,
// and a hole and a lost limb the suit: it empties together with the air that shoots out, and when that is gone the game itself lets them choke.
// A stump bleeds as well, from the first moment. A patch kit fills the suit, and that closes all of them: this PC says so to the others. Which wounds
// are open is counted in Core\OpenWounds.cs, how the suit empties in Core\TornSuit.cs, and lost hands are in LostArms.cs.
using System;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class OwnWounds
    {
        const float Surely = 1000;        // health: more than anybody has, whatever their upgrades take off
        const float Drip = 0.5f;          // health: a stump bleeds in steps of this

        static Coop Coop => Coop.Instance;
        static EntityManager Manager => World.DefaultGameObjectInjectionWorld.EntityManager;

        public static readonly OpenWounds Mine = new OpenWounds();
        public static readonly TornSuit Suit = new TornSuit();   // while any of them is open
        public static bool Outside { get; private set; }         // there is no air around this player, so that of a torn suit goes out
        static float sBlood; static double sTornAt, sHoleAt; static int sTook = Hurt.Nobody;   // sTook: who took the first limb
        public static int Kits;           // for tests: how often everything was closed
        public static Action<bool, HurtCause> Wounded;   // a hole, or a lost limb (true), in this player: whoever takes it cries for them. The game's plain grunt otherwise

        // free: Free Play, where the game takes neither health nor air. True when it did something: a second word about the same wound doesn't.
        public static bool Hit(Entity me, WoundNews news, bool free)
        {
            var now = Session.Now; var by = news.By == Killed.Nobody ? Hurt.Nobody : news.By;
            if (news.Does == HitDoes.Deadly)
            {
                Say(news, by, "dead"); OwnVisor.Pierced(news);
                if (free) ShortDeath.Begin(news.Cause, by); else { Noticing.Own(news.Cause, by, Surely); Injury.Take(me, "Impact", Surely); }
                return true;
            }
            var limb = news.Does == HitDoes.Limb ? Bones.Limb(news.Bone) : 0;
            var whole = !Mine.Open; if (!Mine.Add(news.Number, limb, now, Bones.Limb(news.Bone))) return false;
            var pips = free || !Worn(me) ? 0 : Manager.GetComponentData<SuitComponent>(me).Current;   // in Free Play the game takes nothing from the suit, so nothing goes down there
            if (whole) { sTornAt = now; Suit.Tear(pips, pips > 0 ? Manager.GetComponentData<OxygenComponent>(me).Current : 0); }
            Say(news, by, Mine.Stumps + " stumps and " + Mine.Holes + " holes are open");
            if (limb == 0) sHoleAt = now; else { if (sTook < 0) sTook = by; LostArms.Off(limb); }
            if (Wounded == null) Cry(); else Wounded(limb > 0, news.Cause);
            if (news.Cause == HurtCause.Stinger) Nudge(news);
            if (free) { Coop.Tell(limb > 0 ? "LIMB LOST. NO KIT HELPS IN FREE PLAY" : "SUIT PERFORATED", 5); return true; }
            var kind = limb > 0 ? HurtCause.LimbOff : HurtCause.Stinger;
            Noticing.Wound(kind, by, news.Cause == HurtCause.Explosion ? HurtCause.Explosion : HurtCause.Unknown, news.Number, Bones.Limb(news.Bone));
            Noticing.Own(kind, by, limb > 0 ? 0 : (float)Dials.Wounds.HoleCost);
            if (limb == 0) Injury.Take(me, "Impact", Dials.Wounds.HoleCost);
            OwnVisor.Hold();
            Coop.Tell(NoHands ? "NO HANDS LEFT. THE KIOSK STILL WORKS" : (limb == OpenWounds.ToolArm ? "TOOL ARM LOST. " : "") + (pips > 0 ? "SUIT OPEN. PATCH KIT NEEDED" : KitFirst), 8);
            return true;
        }

        const string KitFirst = "PATCH KIT FIRST, THEN AIR";   // the game takes all air away again as long as the suit is at 0
        static bool Worn(Entity me) => Manager.HasComponent<SuitComponent>(me) && Manager.HasComponent<OxygenComponent>(me);
        static bool NoHands => Mine.Lost(OpenWounds.ToolArm) && Mine.Lost(OpenWounds.OtherArm);

        static void Say(WoundNews news, int by, string then)
        {
            Coop.Log.LogInfo("Harm: " + (by < 0 ? "a blast" : Coop.NameOf(by)) + " hit this player, wound " + news.Number + ": " + news.Does + " at " + Bones.Names[news.Bone] + ", " + then);
        }

        static void Cry()
        {
            try { Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id("vo_player_grunt_gen_major"))); }
            catch (Exception e) { Coop.Log.LogWarning("Harm: no cry: " + e.Message); }
        }

        // The beam pushes a little, as a gunshot does and no more (the owner, 2026-12-25). It went through the figure, so that knows which way. Without an own body nobody does.
        static void Nudge(WoundNews news)
        {
            var me = Doing.MyBody(); var body = Coop.FigureOf(Coop.MyNumber); if (me == null || me.isKinematic || body == null) return;
            me.AddForce((body.Bone(news.Bone).rotation * new Vector3(news.Way.X, news.Way.Y, news.Way.Z)).normalized * Dials.Wounds.Nudge, ForceMode.VelocityChange);
        }

        // Every frame.
        public static void Update()
        {
            ShortDeath.Update();
            var me = Mine.Open ? Injury.Me() : Entity.Null;
            if (me == Entity.Null || !Injury.Living()) return;
            var now = Session.Now; var m = Manager; Outside = !m.HasComponent<AirPressure>(me) || m.GetComponentData<AirPressure>(me).Value < 0.5f;
            if (Harm.FreePlay)
            {
                int none = 0; float nothing = 0; Suit.Step(ref none, ref nothing, Outside, Time.deltaTime, Dials.Wounds.AirLasts);
                if (Mine.BledOut(now)) ShortDeath.Begin(HurtCause.LimbOff, sTook);
                else if (Mine.Stumps == 0 && now - sHoleAt > Dials.Wounds.HoleCloses) { Mine.Close(); Hitting.Kit(Mine.Last); }
                return;
            }
            if (!Worn(me)) return;
            var cloth = m.GetComponentData<SuitComponent>(me); var lungs = m.GetComponentData<OxygenComponent>(me); int pips = cloth.Current, stumps = Mine.Stumps; var left = lungs.Current; var had = !Suit.Empty;
            if (Suit.Step(ref pips, ref left, Outside, Time.deltaTime, Dials.Wounds.AirLasts))
            {
                Mine.Close(); Kits++; sBlood = 0;
                Coop.Log.LogInfo("Harm: the suit holds again, so every wound up to number " + Mine.Last + " is closed");
                var chokes = left <= 0;
                if (chokes || stumps > 0) Coop.Tell((chokes ? "GET AIR" : "") + (chokes && stumps > 0 ? ". " : "") + (stumps > 0 ? "BLEEDING STOPPED. " + (LimbShop.Able ? "NEW LIMBS ARE AT THE KIOSK" : "THE LIMB COMES BACK WITH YOUR NEXT CLONE") : ""), stumps > 0 ? 8 : 6);
                Hitting.Kit(Mine.Last);
                return;
            }
            // Straight into what the game counts, and not as its damage: the display, the helmet's voice and the leak at the last pip follow by themselves, and nothing takes it for a knock on the helmet.
            if (pips != cloth.Current) { cloth.Current = pips; m.SetComponentData(me, cloth); }
            if (left != lungs.Current) { lungs.Current = left; m.SetComponentData(me, lungs); }
            if (had && Suit.Empty) { Coop.Log.LogInfo("Harm: the air of this player's suit is gone, " + (now - sTornAt).ToString("F1") + " s after it was torn"); Coop.Tell(KitFirst, 8); }
            sBlood += Mine.Bleeds * Time.deltaTime;
            if (sBlood >= Drip) { Injury.Take(me, "Asphyxiation", sBlood); sBlood = 0; }
        }

        // A med kit. True when something was bleeding.
        public static bool Stop() { if (!Mine.Stop()) return false; sBlood = 0; Hitting.Kit(Mine.Last, true); return true; }

        // The host has sold them a new limb, whose sleeve closes the suit there. When nothing else is open, the suit holds with the air that is left. An empty one takes a kit, and then air. Gives what is still to be done, for the text, and null when they have that limb already.
        public static string NewLimb(int limb, int last)
        {
            if (!Mine.NewLimb(limb, last)) return null;
            Noticing.Past.NewLimb(limb, last);
            if (Mine.Bleeds <= 0) sBlood = 0;
            var me = Injury.Me(); var empty = me != Entity.Null && Worn(me) && Manager.GetComponentData<SuitComponent>(me).Current <= 0;
            Coop.Log.LogInfo("Harm: a new limb, " + Mine.Stumps + " stumps and " + Mine.Holes + " holes are still open" + (empty ? ", and the suit is empty" : ""));
            return empty ? ". " + KitFirst : Mine.Open ? ". SUIT STILL OPEN. PATCH KIT NEEDED" : "";
        }

        // At a death, and in another ship.
        public static void NewLife() { Mine.NewLife(); sBlood = 0; sTook = Hurt.Nobody; }
        public static bool Any => Mine.Last > 0 || ShortDeath.Now;
        public static void LetGo()
        {
            var some = Any; NewLife(); ShortDeath.LetGo(); LostArms.LetGo(); OwnVisor.LetGo();
            if (some && Coop != null && Coop.Wounds != null) Coop.Wounds.NewLife(Coop.MyNumber);
        }
    }

    // In Free Play the game lets nobody die, so this does it: a few seconds in one's own limp body, and back at the start as after leaving the work area.
    // No bill, no report and no count (docs\design\damage-and-death.md, "In Free Play").
    static class ShortDeath
    {
        const double Gone = 0.1;          // seconds: the game moves the player within two frames

        static Coop Coop => Coop.Instance;
        static readonly System.Reflection.MethodInfo sTeleport = HarmonyLib.AccessTools.Method(typeof(PlayableAreaUIController), "TeleportPlayer");
        static double sUntil, sBack;
        public static int Deaths;         // for tests

        public static bool Now => sUntil > 0;

        public static void Begin(HurtCause cause, int by)
        {
            if (Now) return;
            Deaths++; sUntil = Session.Now + Dials.FreePlay.View; sBack = 0; sLeft = false; sLooks = 0;
            Coop.Log.LogInfo("Harm: dead in Free Play for " + (float)Dials.FreePlay.View + " s: " + cause);
            try { Main.EventSystem.Post(ForceReleaseEvent.GetEvent(ForceReleaseEvent.ReleaseState.All, null)); }
            catch (Exception e) { Coop.Log.LogWarning("Harm: the hands don't let go: " + e.Message); }
            Noticing.Dies(cause, by);
        }

        public static void Update()
        {
            if (!Now) return;
            if (!sLeft && GameSession.CurrentGameState == GameSession.GameState.NIS && Time.unscaledTime >= sLooks) { sLooks = Time.unscaledTime + 0.25f; Leave(); }   // without focus it goes on trying
            if (Session.Now < sUntil) return;
            if (sBack == 0) { sBack = Session.Now + Gone; Start(); return; }
            if (Session.Now >= sBack) End();
        }

        // When the game lets somebody die, its shop and its message windows close on that. Here it doesn't, so this does: the shop by its own way out, and the windows go when the state changes. A window doesn't
        // hear of that while the game is without focus, so it stays open until then: the player is dead and back all the same.
        static bool sLeft; static float sLooks;
        static void Leave()
        {
            try
            {
                LostArms.Shut();
                sLeft = GameSession.CurrentGameState != GameSession.GameState.NIS || Harm.Focused;
                if (sLeft && GameSession.CurrentGameState == GameSession.GameState.NIS) Main.EventSystem.Post(GameStateChangedEvent.GetEvent(GameSession.GameState.Gameplay));
            }
            catch (Exception e) { sLeft = true; Coop.Log.LogWarning("Harm: the shop stays open: " + e.GetBaseException()); }
        }

        static void Start()
        {
            try
            {
                var area = OwnCutter.Own<PlayableAreaUIController>();
                if (area == null || sTeleport == null) { Coop.Log.LogWarning("Harm: no way back to the start, so this player goes on where they are"); return; }
                area.StartCoroutine((System.Collections.IEnumerator)sTeleport.Invoke(area, new object[] { World.DefaultGameObjectInjectionWorld.EntityManager }));
            }
            catch (Exception e) { Coop.Log.LogWarning("Harm: couldn't go back to the start: " + e.GetBaseException()); }
        }

        static void End() { sUntil = sBack = 0; if (Coop.Wounds != null) Coop.Wounds.NewLife(Coop.MyNumber); }
        public static void LetGo() { if (Now) End(); }
    }
}
