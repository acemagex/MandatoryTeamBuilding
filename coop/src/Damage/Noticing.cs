// Hears everything that hurts this PC's own player, and makes one event of it (Core\Hurt.cs, Core\Past.cs).
//
// The game has many ways to hurt somebody, and all of them end in two lists on the player: what to take from the health and what
// from the suit. The vitality system works both off, so this reads them right before it does. It skips most frames, and then the
// lists stay as they are: only what it really works off counts. A few other places add where, how hard and what did it.
// Nothing here changes what the game does.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace ShipCoop
{
    static class Noticing
    {
        const float Knocks = 8;        // m/s. The game takes nothing for a knock below 8.51
        const float Often = 0.25f;     // seconds between looks at what changes slowly

        static Coop Coop => Coop.Instance;
        static EntityManager Manager => World.DefaultGameObjectInjectionWorld.EntityManager;

        public static readonly Past Past = new Past { Life = BitConverter.ToInt32(Login.Random(4), 0) & 0x3FFFFFFF };
        static readonly PartsPast sParts = new PartsPast();
        static readonly List<Past.Loss> sSeen = new List<Past.Loss>();
        static readonly List<Hurt> sNews = new List<Hurt>();
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);   // in this ship: the cutters go on hurting without it
        static float sHealth, sGives, sNextLook;           // sGives, sFills: what kits are about to add to health and suit
        static int sPips, sFills, sDeaths, sShips, sBlastFrame = -1;

        // Also in the shop, at a message window and in the pause menu, as the game goes on there: the air runs out, kits are bought, and others can hit. Without this a death there had no cause, and nobody else paid for it.
        static bool On => Harm.Able && !sFuse.Blown && Coop != null && !Game.Loading && !Campaign.InHab && Harm.Runs;

        static void Failed(string what, Exception e) { if (sFuse.Blow()) Coop.Log.LogError("Hurt: " + what + ", so nothing is noticed any more until the next ship: " + e); }

        // Each can do without the others. Without the first one no event comes at all, and everything else goes on.
        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(VitalitySystem), "OnUpdate", before: "BeforeTaken", after: "AfterTaken", declared: true, optional: true);
            patches.Add(typeof(PlayerMotion), "OnCollisionEnter", before: "BeforeKnock", declared: true, optional: true);
            patches.Add(typeof(PlayerMotion), "SetCrushState", before: "BeforeCrushed", declared: true, optional: true);
            patches.Add(typeof(ExplosionSystem), "DamagePlayer", before: "BeforeBlastHurts", declared: true, optional: true);
            patches.Add(typeof(ExplosionSystem), "ApplyForceToPlayer", before: "BeforeBlastPushes", declared: true, optional: true);
        }

        // ---- What the game takes

        static void BeforeTaken()
        {
            sSeen.Clear(); sGives = 0; sFills = 0;
            if (!On) return;
            try { Read(); }
            catch (Exception e) { sSeen.Clear(); sGives = 0; sFills = 0; Failed("couldn't read what hurts this player", e); }
        }

        // It gives back what it was given when it skips this frame.
        static void AfterTaken(JobHandle __0, JobHandle __result)
        {
            if (sSeen.Count == 0 && sGives <= 0 && sFills <= 0) return;
            try { if (!__result.Equals(__0)) { Kits.Given(sGives, sFills, sHealth, sPips); if (sSeen.Count > 0) sNews.AddRange(Past.Took(Session.Now, sHealth, sPips, sSeen)); } }
            catch (Exception e) { Failed("couldn't tell what hurt this player", e); }
            sSeen.Clear();
        }

        static void Read()
        {
            var me = Injury.Me();
            if (me == Entity.Null) return;
            var m = Manager;
            if (m.HasComponent<Invulnerable>(me) || m.HasComponent<InvulnerableHealth>(me) || m.HasComponent<DeathComponentData>(me)) return;
            var health = m.HasComponent<ModifyHealth>(me) ? m.GetBuffer<ModifyHealth>(me) : default;
            var suit = m.HasComponent<ModifySuit>(me) ? m.GetBuffer<ModifySuit>(me) : default;
            var both = (health.IsCreated ? health.Length : 0) + (suit.IsCreated ? suit.Length : 0);
            if (both == 0) return;
            var body = m.GetComponentData<HealthComponent>(me); sHealth = body.Current; sPips = 0;
            if (health.IsCreated)
                foreach (var one in health) { sGives += Past.Given((int)one.ModType, one.Amount, body.Current, body.Max); Add(m, one.DamageType, one.Instigator, Past.Taken((int)one.ModType, one.Amount, body.Current, body.Max), 0); }
            if (!suit.IsCreated || !m.HasComponent<SuitComponent>(me)) return;
            var cloth = m.GetComponentData<SuitComponent>(me); sPips = cloth.Current;
            foreach (var one in suit)
            {
                var pips = Mathf.RoundToInt(Past.Taken((int)one.ModType, one.Amount, cloth.Current, cloth.Max));
                OwnVisor.Takes(pips, one.ModType == VitalityData.ModType.Absolute && one.Amount <= 0);
                sFills += Mathf.RoundToInt(Past.Given((int)one.ModType, one.Amount, cloth.Current, cloth.Max)); Add(m, one.DamageType, one.Instigator, 0, pips);
            }
        }

        static void Add(EntityManager m, AssetTypeID<DamageTypeAsset> kind, Entity by, float health, int pips)
        {
            if (health <= 0 && pips <= 0) return;   // a kit, air
            var cause = CauseOf(kind);
            var with = by == Entity.Null ? 0 : Fires.NameOf(m, by);
            if (cause == HurtCause.Fire && by != Entity.Null && m.Exists(by) && m.HasComponent<CuttingToolController>(by)) cause = HurtCause.OwnCutter;
            sSeen.Add(new Past.Loss { Cause = cause, Health = health, Pips = pips, With = with, By = cause == HurtCause.Fire || cause == HurtCause.Cold || cause == HurtCause.Current ? sParts.CutBy(with, Session.Now) : Hurt.Nobody });
        }

        static readonly List<KeyValuePair<AssetTypeID<DamageTypeAsset>, HurtCause>> sKinds = new List<KeyValuePair<AssetTypeID<DamageTypeAsset>, HurtCause>>();
        static HurtCause CauseOf(AssetTypeID<DamageTypeAsset> kind)
        {
            foreach (var known in sKinds) if (known.Key == kind) return known.Value;
            sKinds.Clear();
            foreach (var asset in Resources.FindObjectsOfTypeAll<DamageTypeAsset>()) sKinds.Add(new KeyValuePair<AssetTypeID<DamageTypeAsset>, HurtCause>(asset.ID, Causes.Of(asset.name)));   // slow, so all at once
            foreach (var known in sKinds) if (known.Key == kind) return known.Value;
            sKinds.Add(new KeyValuePair<AssetTypeID<DamageTypeAsset>, HurtCause>(kind, HurtCause.Unknown));
            return HurtCause.Unknown;
        }

        // ---- What the lists don't say

        static Vec V(Vector3 v) => new Vec(v.x, v.y, v.z);

        // Who has a part, or had it lately, also with others joined to it.
        static int Whose(Component thing, ulong part)
        {
            if (part == 0 || Coop.Share == null) return Hurt.Nobody;
            var now = Session.Now; var all = Coop.Share.NameOf(thing.GetComponentInParent<Rigidbody>());
            sParts.Has(all, Coop.Share.Holder(part), now);
            return sParts.HadBy(all, now);
        }

        // What the others have in their hands, on their ropes or in their beams, so that it is still known after they threw it.
        static readonly HashSet<ulong> sInHands = new HashSet<ulong>();
        static void SeeHands(double now)
        {
            if (Coop.Share == null) return;
            foreach (var id in Coop.OtherIds())
            {
                sInHands.Clear();
                for (var i = 0; i < 3; i++)
                {
                    var part = Coop.Share.HeldBy(id, sInHands);
                    var all = part == null ? 0 : Coop.Share.NameOf(part.GetComponentInParent<Rigidbody>());
                    if (all == 0 || !sInHands.Add(all)) break;
                    sParts.Has(all, id, now);
                }
            }
        }

        static ulong NameOf(Component thing) { var part = thing == null ? null : thing.GetComponentInParent<StructurePart>(); return part == null ? 0 : Cutting.NameOf(part); }

        static void BeforeKnock(Collision __0)
        {
            if (!On) return;
            Debris.Knocked(__0, Past.Pushed(Session.Now));   // asked before the hit below counts
            try
            {
                var way = __0.relativeVelocity; var speed = way.magnitude;
                if (speed < Knocks || __0.contactCount == 0) return;
                var with = NameOf(__0.collider); var at = __0.GetContact(0).point; var body = Doing.MyBody();
                Past.Hit(new Past.Knock { Speed = speed, With = with, By = Whose(__0.collider, with), At = V(at), On = body == null ? new Vec() : V(body.transform.InverseTransformPoint(at)), Way = V(way / speed), Came = __0.rigidbody != null && __0.rigidbody.velocity.magnitude > speed / 2 }, Session.Now);
            }
            catch (Exception e) { Failed("couldn't tell what hit this player", e); }
        }

        static void BeforeCrushed(CrushingThreatPair __0)
        {
            if (__0.State != CrushState.Death || !On) return;
            try
            {
                ulong one = NameOf(__0.ThreatA.Transform), other = NameOf(__0.ThreatB.Transform);
                int by = Whose(__0.ThreatA.Transform, one), byOther = Whose(__0.ThreatB.Transform, other);
                var body = Doing.MyBody(); var line = __0.ThreatA.PointToPlayer.normalized - __0.ThreatB.PointToPlayer.normalized;   // from the one to the other. The game asks that they come from opposite sides, so it is never 0
                float Comes(CrushingThreat threat) => threat.Speed * Vector3.Dot(threat.VelocityDir, threat.PointToPlayer.normalized);   // only what of its speed goes towards the player
                float Heavy(CrushingThreat threat) => Mathf.Max(threat.Mass, threat.Parent == null ? 0 : threat.Parent.mass);   // the game counts what can't be moved as 750 kg
                Vec Met(CrushingThreat threat) => body == null ? new Vec() : V(body.transform.InverseTransformPoint(body.position - threat.PointToPlayer));   // the nearest place of that thing
                float push = Might.Push(Heavy(__0.ThreatA), Comes(__0.ThreatA), Heavy(__0.ThreatB), Comes(__0.ThreatB)); string Told(CrushingThreat threat) => Heavy(threat).ToString("F0") + " kg at " + Comes(threat).ToString("F2") + " m/s";
                Coop.Log.LogInfo("Between two things: " + Told(__0.ThreatA) + " and " + Told(__0.ThreatB) + ", a push of " + push.ToString("F0") + " kg m/s, " + Mathf.RoundToInt(100 * Might.Share(Might.Of(push, Dials.Deaths.CrushHard))) + "% hard");   // by this one sees in play whether the scale fits
                Past.Squeezed(new Past.Knock { Speed = Mathf.Max(__0.ThreatA.Speed, __0.ThreatB.Speed), Push = push, With = by < 0 && byOther >= 0 ? other : one, By = by < 0 ? byOther : by, At = body == null ? new Vec() : V(body.position), On = Met(__0.ThreatA), Against = Met(__0.ThreatB), Way = V(line.normalized) }, Session.Now);
            }
            catch (Exception e) { Failed("couldn't tell what crushed this player", e); }
        }

        // Only a blast that reaches this player comes here. On a joining PC the first one comes from Sharing, by the host's word.
        static void BeforeBlastHurts(ExplosiveDamageSettings __0, Entity __1)
        {
            if (!On) return;
            try
            {
                var reactor = (__1 != Entity.Null && Manager.Exists(__1) && Manager.HasComponent<ReactorComponent>(__1)) || Mathf.Abs(__0.PlayerExplosionDamage) >= Blasts.OfReactor;
                sBlastFrame = Time.frameCount;
                Past.Blast(reactor ? HurtCause.Reactor : HurtCause.Explosion, Hurt.Nobody, true, Session.Now);
            }
            catch (Exception e) { Failed("couldn't tell what blew up", e); }
        }
        static void BeforeBlastPushes() { if (On && sBlastFrame != Time.frameCount) Past.Blast(HurtCause.Explosion, Hurt.Nobody, true, Session.Now); }   // further off it only pushes

        // Fire or current from another player. The game does the damage, and it is theirs until it ends.
        public static void Caught(Element what, int by)
        {
            Past.Me = Coop.Me;
            if (what == Element.Fire) Past.Lit(by); else Past.Did(by, Session.Now);
        }

        // This mod hurts the player for another one's hit. The event comes first, and then the damage: health is what the game will take for it, or 0.
        public static void Own(HurtCause cause, int by, float health)
        {
            var now = Session.Now;
            Past.Me = Coop.Me;
            Past.Take(cause, by, health, now);
            sNews.Add(new Hurt { Who = Coop.Me, Life = Past.Life, By = by, Cause = cause, Last = cause, Strength = health, Lost = health, When = now });
        }
        public static void Wound(HurtCause kind, int by, HurtCause from, int number, int limb) { Past.Me = Coop.Me; Past.Wound(kind, by, from, number, limb); }   // from: what made it, when that is the name of the death too
        public static void Dies(HurtCause cause, int by) { Past.Me = Coop.Me; sNews.Add(Past.Dies(cause, by, Session.Now)); }   // in Free Play, where the game lets nobody die

        public static void Threw(int from) { Past.Did(from, Session.Now); }
        public static void Forget(int player) { Past.Forget(player); sParts.Forget(player); }

        // ---- Every frame, after the other players were moved

        public static void Late()
        {
            Past.Me = Coop.Me;
            if (sShips != Fuse.Ships) { sShips = Fuse.Ships; sParts.Forget(); Past.Forget(); sNews.Clear(); }
            if (On)
                try { Look(); }
                catch (Exception e) { Failed("couldn't look after this player", e); }
            var deaths = GameSession.NumDeaths;
            if (deaths > sDeaths) sNews.Add(Past.Died(Session.Now));
            sDeaths = deaths;
            if (sNews.Count == 0) return;
            var news = sNews.ToArray(); sNews.Clear();   // whoever hears of one may cause the next
            foreach (var hurt in news) Hurts.Tell(hurt);
        }

        static void Look()
        {
            var me = Injury.Me();
            if (me == Entity.Null) return;
            var m = Manager; var now = Session.Now;
            if (m.HasComponent<BreachForce>(me) && m.GetComponentData<BreachForce>(me).Magnitude > 0) Past.Pulls(Hurt.Nobody, now);
            if (Past.IsLit && !m.HasComponent<BurningComponent>(me)) Past.Out();
            if (Past.Wounds > 0 && m.HasComponent<SuitComponent>(me) && m.HasComponent<OxygenComponent>(me)) Past.Suit(m.GetComponentData<SuitComponent>(me).Current > 0 && !OwnWounds.Mine.Open, m.GetComponentData<OxygenComponent>(me).Current > 0);
            if (Time.time < sNextLook) return;
            sNextLook = Time.time + Often;
            var body = Doing.MyBody(); var area = GameSession.PlayableArea;
            if (body != null && area != null) { var where = area.GetPlayableAreaState(body.position); Past.Outside(where == PlayableArea.PlayableAreaState.Warning || where == PlayableArea.PlayableAreaState.Danger, now); }
            SeeHands(now);
            if (Coop.Catch == null || !Coop.Catch.Held) return;
            foreach (var id in Coop.HeldBy) Past.Did(id, now);
            foreach (var id in Coop.Catch.Tethers.OnMe) Past.Did(id, now);
            foreach (var id in Coop.Catch.Grasped) Past.Did(id, now);
        }

        // For the others: where it was on this player, seen from their eyes.
        public static void OnPlayer(Hurt hurt, Killed said)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            if (eyes == null) return;
            said.Way = V(eyes.InverseTransformDirection(new Vector3(hurt.Way.X, hurt.Way.Y, hurt.Way.Z)));
            var at = eyes.InverseTransformPoint(new Vector3(hurt.At.X, hurt.At.Y, hurt.At.Z));
            if (hurt.Placed && at.magnitude < 2.5f) { said.Placed = true; said.At = V(at); }
        }

        // ---- The log

        static HurtCause sLogged; static double sLoggedAt = double.MinValue;

        public static void Log(Hurt hurt) { try { Say(hurt); } catch (Exception e) { Failed("couldn't write down what hurt this player", e); } }

        static void Say(Hurt hurt)
        {
            if (hurt.Cause == sLogged && !hurt.Deadly && hurt.Cause != HurtCause.Impact && hurt.When - sLoggedAt < 5) return;   // it goes on burning
            sLogged = hurt.Cause; sLoggedAt = hurt.When;
            var name = ""; var where = "";
            if (hurt.With != 0) { var part = Cutting.Find(hurt.With); name = ", " + (part == null ? "a part that is gone" : part.name.Replace("(Clone)", "")) + " " + hurt.With.ToString("x"); }
            var eyes = LynxCameraController.MainCameraTransform;
            if (hurt.Placed && eyes != null) { var at = eyes.InverseTransformPoint(new Vector3(hurt.At.X, hurt.At.Y, hurt.At.Z)); where = ", " + Side(at.z, "ahead", "behind") + ", " + Side(at.x, "right", "left") + ", " + Side(at.y, "above", "below") + " of the eyes"; }
            Coop.Log.LogInfo("Hurt: " + hurt + name + where + (hurt.By == Hurt.Nobody ? ", nobody's doing" : ", the doing of " + Coop.NameOf(hurt.By)));
        }
        static string Side(float far, string one, string other) => Mathf.Abs(far).ToString("F2") + " m " + (far >= 0 ? one : other);
    }
}
