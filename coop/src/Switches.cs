// Doors, airlocks, air pressure and the ship's other switches. Whoever presses one sees it work at once, as in the game. The
// host then presses it too, and tells everyone else to. The host also says which doors should be open, which puts right whatever
// ended up different, and tells someone who joins later. Air.cs does the same for the air in the rooms. What nobody can be told as a
// state, such as a fuel line's valve, whoever joins later is told as the press itself (Core\EarlierPresses.cs).
// Things that only concern the player who uses them, such as pickups, shops and the way into the Hab, are left alone.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Events;

namespace ShipCoop
{
    public sealed class Switches
    {
        const float Every = 0.25f, Settle = 1.5f;
        const int Room = 7;   // the bit for a room's air. The ones below are doors
        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<Switch, EntityBlueprintComponent> Entity = new Private<Switch, EntityBlueprintComponent>("mEntityBlueprintComponent");
            public static readonly Private<TriggerableBase, UnityEvent> Event = new Private<TriggerableBase, UnityEvent>("m_TriggerUnityEvent");
        }
        static readonly MethodInfo sShould = AccessTools.Method(typeof(TriggerableOnInteractBase), "ShouldTriggerInteraction");
        static readonly MethodInfo sCan = AccessTools.Method(typeof(TriggerableBase), "CanTrigger");
        static readonly MethodInfo sQueue = AccessTools.Method(typeof(TriggerableBase), "QueueTrigger");
        static readonly MethodInfo sProfile = AccessTools.Method(typeof(TriggerableBase), "ProfileMeetsRequirements");
        static Switches sNow;
        static readonly Dictionary<GameObject, float> sQuiet = new Dictionary<GameObject, float>();   // pressed for another player: no statistics or money for us

        sealed class Item { public ulong Part; public uint Which; public InteractableObject Thing; public Switch[] Switches; public RoomProbe Probe; }
        sealed class Want { public SwitchState State; public float Since; public int Tries; }

        readonly int mVisit;
        readonly Action<Msg, byte[]> mSend;
        readonly Journal mLog;
        readonly Dictionary<string, Item> mItems = new Dictionary<string, Item>();
        readonly Dictionary<string, SwitchState> mSent = new Dictionary<string, SwitchState>();
        readonly Dictionary<string, Want> mWants = new Dictionary<string, Want>();
        readonly Dictionary<string, float> mPressedBy = new Dictionary<string, float>();   // by player, switch and step
        bool mLooked;
        float mNext, mPressed;
        public bool Follows;
        public Func<bool> Settling;   // joining: whether the air in some room is still on its way to what the host has
        public Func<int> Changes;     // how many changes to the ship there were until now
        readonly EarlierPresses mPresses = new EarlierPresses();
        public int Me, Pressed, Replayed, Fixed, Refused;

        public Switches(int visit, bool follows, Action<Msg, byte[]> send, Journal log) { mVisit = visit; Follows = follows; mSend = send; mLog = log; sNow = this; sQuiet.Clear(); }
        public void Stop() { if (sNow == this) sNow = null; }

        public string Summary() { return Pressed + " switches pressed, " + Replayed + " for others, " + Fixed + " put right" + (Refused == 0 ? "" : ", " + Refused + " refused"); }

        static string Key(ulong part, uint which) { return part.ToString("x") + "/" + which.ToString("x"); }

        // ---- Which things count

        // Where a thing sits inside its part, as its place in a list changes when something is removed.
        static uint Which(InteractableObject thing, Transform top)
        {
            var path = new StringBuilder(thing.Asset == null ? "" : thing.Asset.name);
            for (var t = thing.transform; t != null && t != top; t = t.parent) path.Append('/').Append(t.name);
            var hash = 2166136261u;
            foreach (var c in path.ToString()) hash = unchecked((hash ^ c) * 16777619u);
            return hash;
        }

        static IEnumerable<UnityEngine.Object> Targets(InteractableObject thing)
        {
            foreach (var trigger in thing.GetComponents<TriggerableOnInteractBase>())
            {
                var ev = Its.Event.Of(trigger);
                for (var i = 0; ev != null && i < ev.GetPersistentEventCount(); i++) yield return ev.GetPersistentTarget(i);
            }
        }

        Item Find(InteractableObject thing)
        {
            if (thing == null || thing.StructurePartParent == null) return null;
            var part = Cutting.NameOf(thing.StructurePartParent);
            if (part == 0) return null;
            var which = Which(thing, thing.StructurePartParent.transform);
            Item item;
            if (mItems.TryGetValue(Key(part, which), out item) && item.Thing != null) return item;
            var targets = Targets(thing).Where(t => t != null).ToArray();
            if (targets.Any(t => t is TriggerableSalvage) || !targets.Any(t => t is Switch || t is RoomProbe || t is ToggleMachineElementFlowState)) return null;
            return mItems[Key(part, which)] = new Item { Part = part, Which = which, Thing = thing, Switches = targets.OfType<Switch>().ToArray(), Probe = targets.OfType<RoomProbe>().FirstOrDefault() };
        }

        Item Find(ulong part, uint which)
        {
            Item item;
            if (mItems.TryGetValue(Key(part, which), out item) && item.Thing != null) return item;
            var on = Cutting.Find(part);
            if (on == null) return null;
            foreach (var thing in on.GetComponentsInChildren<InteractableObject>(true)) if (thing.StructurePartParent == on && Which(thing, on.transform) == which) return Find(thing);
            return null;
        }

        void Look()
        {
            if (mLooked) return;
            mLooked = true;
            foreach (var thing in Resources.FindObjectsOfTypeAll<InteractableObject>()) if (thing.gameObject.scene.IsValid()) Find(thing);
            mLog.LogInfo("Sharing " + mItems.Count + " switches");
        }

        // ---- Pressing

        static IEnumerable<TriggerableOnInteractBase> Reacting(InteractableObject thing, InteractionEvent ev) { return thing.GetComponents<TriggerableOnInteractBase>().Where(t => (bool)sShould.Invoke(t, new object[] { ev })); }
        static bool Reacts(InteractableObject thing, InteractionEvent ev) { return Reacting(thing, ev).Any(); }

        const string Once = "it works only once", Profile = "this player's rank or progress", Session = "another kind of shift";

        // Why the game wouldn't let this player's press do anything, or null.
        static string Blocked(TriggerableOnInteractBase trigger)
        {
            if ((bool)sCan.Invoke(trigger, null)) return null;
            if (trigger.HasBeenTriggered && trigger.TriggersOnlyOnce) return Once;
            var service = PlayerProfileService.Instance;
            return sProfile != null && service != null && service.Profile != null && !(bool)sProfile.Invoke(trigger, new object[] { service.Profile }) ? Profile : Session;
        }

        // After this player did something with anything usable.
        static void AfterInteraction(InteractionEvent __0)
        {
            try { if (sNow != null && __0.InteractableObject != null) sNow.Press(__0); }
            catch (Exception e) { sNow.mLog.LogWarning("Switches: " + e); }
        }

        void Press(InteractionEvent ev)
        {
            var item = Find(ev.InteractableObject);
            if (item == null || !Reacts(item.Thing, ev)) return;
            if (Reacting(item.Thing, ev).All(t => { var why = Blocked(t); return why == Profile || why == Session; })) return;   // it did nothing here either
            Pressed++;
            mPressed = Time.time;
            var use = new Use { Visit = mVisit, Part = item.Part, Which = item.Which, Step = (byte)ev.Interaction, Player = (byte)Me };
            Keep(item, use);
            mSend(Msg.Use, use.ToBytes());
        }

        // For who joins later. Doors and rooms are told as they are, and an engine's handle can be both: its danger goes seconds after the press.
        void Keep(Item item, Use use)
        {
            if (item.Probe != null || (item.Thing.GetComponent<DelayAction>() == null && Doors(item, World.DefaultGameObjectInjectionWorld.EntityManager).Any())) return;
            mPresses.Add(Changes == null ? 0 : Changes(), use, item.Thing.GetComponents<TriggerableOnInteractBase>().Any(t => t.TriggersOnlyOnce));
        }

        // For someone who has just joined, among the changes to the ship: what was pressed after so many of them.
        public IEnumerable<KeyValuePair<Msg, byte[]>> Story(int changes) { return mPresses.After(changes).Select(use => new KeyValuePair<Msg, byte[]>(Msg.Use, use.ToBytes())); }

        // Joining: such a press from before. This player's own is among them when they were here earlier and have loaded the ship anew.
        public void CatchUp(Use use)
        {
            if (use.Visit != mVisit || mPresses.Has(use)) return;
            if (!Replay(use, out var not) && Refused++ < 10) mLog.LogInfo("Switches: an earlier press of " + Key(use.Part, use.Which) + " did nothing here: " + not);
        }

        // For tests: whether that step of using it does anything.
        public bool Uses(InteractableObject thing, InteractionEvent.InteractionType step) { return Reacts(thing, InteractionEvent.GetEvent(step, thing)); }

        // For tests: a press of this thing, as another player's game would tell of it.
        public Use PressOf(InteractableObject thing, InteractionEvent.InteractionType step, int player) { var item = Find(thing); return item == null ? null : new Use { Visit = mVisit, Part = item.Part, Which = item.Which, Step = (byte)step, Player = (byte)player }; }

        public void Receive(Use use, int from)
        {
            if (use.Visit != mVisit) return;
            if (Follows) { string not; if (use.Player != Me && !Replay(use, out not) && Refused++ < 10) mLog.LogInfo("Switches: player " + use.Player + "'s press of " + Key(use.Part, use.Which) + " did nothing here: " + not); return; }
            float last;
            // Nobody makes the same step that quickly twice. Different steps do come together: a plain press starts and completes in one frame.
            var step = from + " " + Key(use.Part, use.Which) + " " + use.Step;
            var fast = mPressedBy.TryGetValue(step, out last) && Time.time - last < 0.02f;
            if (mPressedBy.Count > 500) mPressedBy.Clear();   // so made-up switches can't fill the memory
            mPressedBy[step] = Time.time;
            use.Player = (byte)from;
            string why = "pressed twice at once";
            if (fast || !Replay(use, out why))
            {
                if (Refused++ < 10) mLog.LogInfo("Switches: refused player " + from + "'s press of " + Key(use.Part, use.Which) + ", step " + use.Step + ": " + why);
                return;
            }
            mSend(Msg.Use, use.ToBytes());
        }

        // The same as if it had been pressed here, but nothing else in the game hears of it: no hand reaches out, and no statistics change.
        // Whether they have the rank or the progress for it is between them and their own game, which has already let them.
        bool Replay(Use use, out string why)
        {
            var item = Find(use.Part, use.Which);
            why = item == null ? "no such switch" : !item.Thing.gameObject.activeInHierarchy ? "it is switched off" : null;
            if (why != null) return false;
            var ev = InteractionEvent.GetEvent((InteractionEvent.InteractionType)use.Step, item.Thing);
            var did = false;
            var reacting = Reacting(item.Thing, ev).ToArray();
            var free = reacting.Where(t => Blocked(t) == null).ToArray();
            if (free.Length == 0) free = reacting.Where(t => Blocked(t) == Profile).ToArray();
            why = reacting.Length == 0 ? "nothing reacts to that" : free.Length == 0 ? Blocked(reacting[0]) : null;
            foreach (var trigger in free)
            {
                foreach (var target in Targets(item.Thing)) { var c = target as Component; if (c != null) sQuiet[c.gameObject] = Time.time + trigger.Delay + 1; }
                sQueue.Invoke(trigger, null);
                did = true;
            }
            if (did) { Replayed++; mPressed = Time.time; Keep(item, use); }
            return did;
        }

        static bool OwnOnly(MonoBehaviour __instance) { float until; return !(sQuiet.TryGetValue(__instance.gameObject, out until) && Time.time < until); }

        // ---- Doors and rooms

        static IEnumerable<KeyValuePair<int, Entity>> Doors(Item item, EntityManager manager)
        {
            var bit = 0;
            foreach (var lever in item.Switches)
            {
                var ebc = lever == null ? null : Its.Entity.Of(lever);
                if (ebc == null || !EntityBlueprintComponent.IsValid(ebc) || !manager.HasComponent<InteractableSlave>(ebc.Entity)) continue;
                foreach (var slave in manager.GetBuffer<InteractableSlave>(ebc.Entity).ToNativeArray(Unity.Collections.Allocator.Temp).ToArray())
                {
                    if (bit >= Room) yield break;
                    if (manager.Exists(slave.Value) && manager.HasComponent<BBI.Unity.Game.Door>(slave.Value)) yield return new KeyValuePair<int, Entity>(bit, slave.Value);
                    bit++;
                }
            }
        }

        static Entity RoomOf(Item item, EntityManager manager)
        {
            var room = item.Probe == null ? Entity.Null : item.Probe.RoomEntity;
            return room != Entity.Null && manager.Exists(room) && manager.HasComponent<RoomComponent>(room) ? room : Entity.Null;
        }

        static SwitchState Read(Item item, EntityManager manager)
        {
            var state = new SwitchState { Part = item.Part, Which = item.Which };
            foreach (var door in Doors(item, manager))
            {
                state.Known |= (byte)(1 << door.Key);
                if (manager.GetComponentData<BBI.Unity.Game.Door>(door.Value).DesiredState == BBI.Unity.Game.Door.State.Open) state.On |= (byte)(1 << door.Key);
            }
            var room = RoomOf(item, manager);
            if (room == Entity.Null) return state;
            var air = manager.GetComponentData<RoomComponent>(room).AirPressureState;
            if (air == RoomPressurization.Breaching || air == RoomPressurization.Breached) return state;   // a hole decides that, not a switch
            state.Known |= 1 << Room;
            if (air == RoomPressurization.Pressurized || air == RoomPressurization.Pressurizing || air == RoomPressurization.ControlledPressurizing) state.On |= 1 << Room;
            return state;
        }

        public SwitchState[] All()
        {
            Look();
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            return mItems.Values.Where(i => i.Thing != null && Cutting.Find(i.Part) != null).Select(i => Read(i, manager)).Where(s => s.Known != 0).ToArray();
        }

        public IEnumerable<KeyValuePair<Msg, byte[]>> Story()
        {
            var all = All();
            if (all.Length > 0) yield return new KeyValuePair<Msg, byte[]>(Msg.Switched, new Switched { Visit = mVisit, States = all.Take(Switched.Max).ToArray() }.ToBytes());
        }

        public void Receive(Switched news)
        {
            if (news.Visit != mVisit) return;
            foreach (var state in news.States) mWants[Key(state.Part, state.Which)] = new Want { State = state, Since = Time.time };
        }

        public void Update()
        {
            if (Time.time < mNext) return;
            mNext = Time.time + Every;
            if (!Follows)
            {
                var news = All().Where(s => { SwitchState old; return !mSent.TryGetValue(Key(s.Part, s.Which), out old) || old.Known != s.Known || old.On != s.On; }).Take(Switched.Max).ToArray();
                if (news.Length == 0) return;
                foreach (var s in news) mSent[Key(s.Part, s.Which)] = s;
                mSend(Msg.Switched, new Switched { Visit = mVisit, States = news }.ToBytes());
                return;
            }
            Look();
            if (Time.time - mPressed < Settle) return;   // the host may not have heard yet
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            foreach (var want in mWants.Values)
            {
                if (Time.time - want.Since < Settle) continue;
                var item = Find(want.State.Part, want.State.Which);
                if (item == null) continue;
                var here = Read(item, manager);
                var wrong = (here.On ^ want.State.On) & here.Known & want.State.Known & ~(1 << Room);   // the air is up to Air.cs
                if (wrong == 0) { want.Tries = 0; continue; }
                if (want.Tries >= 5) continue;
                want.Since = Time.time;
                if ((wrong & want.State.On) != 0 && Settling != null && Settling()) continue;   // no opening doors until the air is right
                want.Tries++;
                foreach (var door in Doors(item, manager).ToArray())
                {
                    if ((wrong & 1 << door.Key) == 0) continue;
                    var now = manager.GetComponentData<BBI.Unity.Game.Door>(door.Value);
                    if (now.ChangingState) continue;
                    now.DesiredState = (want.State.On & 1 << door.Key) != 0 ? BBI.Unity.Game.Door.State.Open : BBI.Unity.Game.Door.State.Close;
                    manager.SetComponentData(door.Value, now);
                    Fixed++;
                }
                mLog.LogInfo("Switches: " + item.Thing.StructurePartParent.name + " was " + here.On.ToString("x2") + " here and is " + want.State.On.ToString("x2") + " on the host's PC, put right (try " + want.Tries + ")");
            }
        }

        // For tests: doors that aren't as on the host's PC, of all it told of.
        public string Doorway()
        {
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager; int doors = 0, open = 0, wrong = 0;
            foreach (var want in mWants.Values)
            {
                var item = Find(want.State.Part, want.State.Which);
                if (item == null) continue;
                foreach (var door in Doors(item, manager))
                {
                    if ((want.State.Known & 1 << door.Key) == 0) continue;
                    var should = (want.State.On & 1 << door.Key) != 0;
                    doors++; open += should ? 1 : 0;
                    var at = manager.GetComponentData<BBI.Unity.Game.Door>(door.Value);
                    if (at.ChangingState || (at.DesiredState == BBI.Unity.Game.Door.State.Open) != should) wrong++;
                }
            }
            return doors + " doors, " + open + " open on the host's PC, " + wrong + " unlike that";
        }

        // For tests: what opens closed doors, one switch for each.
        public InteractableObject[] DoorThings() { Look(); var manager = World.DefaultGameObjectInjectionWorld.EntityManager; return mItems.Values.Where(i => i.Thing != null && i.Thing.gameObject.activeInHierarchy && Doors(i, manager).Any()).OrderBy(i => Key(i.Part, i.Which), StringComparer.Ordinal).GroupBy(i => Doors(i, manager).First().Value).Where(g => manager.GetComponentData<BBI.Unity.Game.Door>(g.Key).DesiredState != BBI.Unity.Game.Door.State.Open).Select(g => g.First().Thing).ToArray(); }

        public InteractableObject[] Things() { Look(); return mItems.Values.Where(i => i.Thing != null).OrderBy(i => i.Switches.Length == 0 ? 0 : i.Thing.GetComponent<DelayAction>() == null ? 1 : 2).ThenBy(i => Key(i.Part, i.Which), StringComparer.Ordinal).Select(i => i.Thing).ToArray(); }   // for tests. Rooms first, then doors, then engines, which can blow up

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(InteractionController), "OnInteractionEvent", after: "AfterInteraction");
            patches.Add(typeof(TriggerablePATSender), "OnTrigger", before: "OwnOnly", declared: true);
            patches.Add(typeof(TriggerableCurrencyChange), "OnTrigger", before: "OwnOnly", declared: true);
        }
    }
}