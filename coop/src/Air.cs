// The air in the ship's rooms. The host says for every room whether it has air, is losing it, or has a hole. A joining
// player's game asks its own rooms for the same, by the game's own request, so pumps and airlock doors work as usual.
// It doesn't press the switch: that is a toggle, which goes the wrong way once two PCs differ, and does nothing meanwhile.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    public sealed class Air
    {
        const float Every = 0.5f, Grace = 1, Near = 0.5f, Stuck = 5, Longest = 15;   // seconds, seconds, metres, seconds, seconds (an airlock takes 5)

        sealed class Place { public Vec At; public Entity Room; public RoomAir Sent = RoomAir.Unsure; public RoomAir? Host; public float Since = -1, Off = -1, Next, Last, Moved; public int Tries; public bool Told; }

        readonly int mVisit;
        readonly Action<Msg, byte[]> mSend;
        readonly Journal mLog;
        readonly List<Place> mPlaces = new List<Place>();
        float mNext, mNextLook;
        public int Fixed;

        public Air(int visit, Action<Msg, byte[]> send, Journal log) { mVisit = visit; mSend = send; mLog = log; }

        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        // Rooms have no name, so each goes by where it was when the ship loaded, which is alike on every PC to within a hair.
        // This has to happen before anything in the ship moves or is cut.
        public void Look()
        {
            if (mPlaces.Count > 0 || Time.time < mNextLook) return;
            mNextLook = Time.time + 1;
            var manager = Manager;
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<RoomComponent>());
            var all = query.ToEntityArray(Allocator.TempJob);
            try
            {
                foreach (var room in all.ToArray())
                {
                    var at = manager.GetComponentData<RoomComponent>(room).RigidTransform.pos;
                    mPlaces.Add(new Place { At = new Vec { X = at.x, Y = at.y, Z = at.z }, Room = room });
                }
            }
            finally { all.Dispose(); query.Dispose(); }
            if (mPlaces.Count > 0) mLog.LogInfo("Sharing the air of " + mPlaces.Count + " rooms, " + mPlaces.Count(p => Now(p.Room) == RoomAir.Air) + " with air");
        }

        static bool Grouped(EntityManager manager, RoomComponent room) { return room.RoomGroupEntity != Entity.Null && manager.Exists(room.RoomGroupEntity) && manager.HasComponent<RoomGroup>(room.RoomGroupEntity); }

        internal static float Pressure(Entity entity)
        {
            var room = Manager.GetComponentData<RoomComponent>(entity);
            return Grouped(Manager, room) ? Manager.GetComponentData<RoomGroup>(room.RoomGroupEntity).AirPressure : room.AirPressure;
        }

        // What a room really is now, whatever it has been asked to be. Unsure: somewhere in between.
        static RoomAir Real(Entity entity)
        {
            if (Now(entity) == RoomAir.Hole) return RoomAir.Hole;
            var pressure = Pressure(entity);
            return pressure > 0.99f ? RoomAir.Air : pressure < 0.01f ? RoomAir.None : RoomAir.Unsure;
        }

        // A hole and no air come to the same.
        static bool Same(RoomAir a, RoomAir b) { return a != RoomAir.Unsure && (a == RoomAir.Air) == (b == RoomAir.Air); }

        // What a room is, or is on its way to be.
        static RoomAir Now(Entity entity)
        {
            var manager = Manager;
            if (!manager.Exists(entity) || !manager.HasComponent<RoomComponent>(entity)) return RoomAir.Hole;   // the game removes a room that is open and empty
            var room = manager.GetComponentData<RoomComponent>(entity);
            var state = room.AirPressureState; var ask = room.AirPressureChangeRequest; bool hole = room.Breached;
            if (Grouped(manager, room))
            {
                var group = manager.GetComponentData<RoomGroup>(room.RoomGroupEntity);
                state = group.AirPressureState; ask = group.AirPressureChangeRequest; hole |= group.Breached;
            }
            if (hole) return RoomAir.Hole;
            if (ask != 0) return ask > 0 ? RoomAir.Air : RoomAir.None;
            if (state == RoomPressurization.Pressurized || state == RoomPressurization.ControlledPressurizing) return RoomAir.Air;
            if (state == RoomPressurization.Decompressed || state == RoomPressurization.ControlledDecompressing) return RoomAir.None;
            return RoomAir.Unsure;
        }

        // Whether a room that isn't yet what it was asked to be is still getting there.
        static bool Moving(Place place)
        {
            var pressure = Pressure(place.Room);
            if (place.Since < 0 || Mathf.Abs(pressure - place.Last) > 0.01f) { place.Moved = Time.time; place.Last = pressure; }
            if (place.Since < 0) place.Since = Time.time;
            return Time.time - place.Moved < Stuck;
        }

        // ---- The host

        // What to tell the others: what the room is on its way to be, but what it is once it gets no further.
        static RoomAir Told(Place place)
        {
            var now = Now(place.Room);
            if (now == RoomAir.Hole) return now;
            var real = Real(place.Room);
            if (now != RoomAir.Unsure && Same(real, now)) { place.Since = -1; return now; }
            if (Moving(place)) return now;
            return real != RoomAir.Unsure ? real : Pressure(place.Room) >= 0.5f ? RoomAir.Air : RoomAir.None;
        }

        RoomsNow News(bool all)
        {
            Look();
            var rooms = new List<RoomNow>();
            foreach (var place in mPlaces)
            {
                var now = Told(place);
                if (now == RoomAir.Unsure || !all && now == place.Sent) continue;
                if (!all) place.Sent = now;
                rooms.Add(new RoomNow { At = place.At, Air = now });
                if (rooms.Count == RoomsNow.Max) break;
            }
            return new RoomsNow { Visit = mVisit, Rooms = rooms.ToArray() };
        }

        public IEnumerable<KeyValuePair<Msg, byte[]>> Story()
        {
            var news = News(true);
            if (news.Rooms.Length > 0) yield return new KeyValuePair<Msg, byte[]>(Msg.Rooms, news.ToBytes());
        }

        public void Tell()
        {
            if (Time.time < mNext) return;
            mNext = Time.time + Every;
            var news = News(false);
            if (news.Rooms.Length > 0) mSend(Msg.Rooms, news.ToBytes());
        }

        // ---- A joining player

        public void Receive(RoomsNow news)
        {
            if (news.Visit != mVisit) return;
            Look();
            foreach (var room in news.Rooms)
            {
                Place best = null; var nearest = Near;
                foreach (var place in mPlaces) { var far = Distance(place.At, room.At); if (far < nearest) { nearest = far; best = place; } }
                if (best == null) { mLog.LogWarning("Air: no room here at " + Text(room.At) + ", which is " + room.Air + " on the host's PC"); continue; }
                if (best.Host == room.Air) continue;
                best.Host = room.Air; best.Since = best.Off = -1; best.Next = 0; best.Tries = 0; best.Told = false;
            }
        }

        // The host has gone: this PC's own rooms count from here on.
        public void Forget() { foreach (var place in mPlaces) { place.Host = null; place.Sent = RoomAir.Unsure; place.Since = -1; } }

        public void Follow()
        {
            if (Time.time < mNext) return;
            mNext = Time.time + Every / 2;
            foreach (var place in mPlaces)
            {
                if (place.Host == null) continue;
                var real = Real(place.Room);
                if (Same(real, place.Host.Value)) { place.Since = place.Off = -1; place.Tries = 0; continue; }
                if (place.Off < 0) place.Off = Time.time;
                if (real == RoomAir.Hole)
                {
                    if (!place.Told) mLog.LogInfo("Air: the room at " + Text(place.At) + " has a hole here and has air on the host's PC, so it stays empty");
                    place.Told = true;
                    continue;
                }
                var moving = Moving(place);
                var now = Now(place.Room);
                if (now == RoomAir.Unsure || Same(now, place.Host.Value))
                {
                    // On its way, or so it says: with a door open the game leaves a request for ever.
                    if (moving) continue;
                    var pressure = Pressure(place.Room);
                    Set(place.Room, place.Host == RoomAir.Air ? 1 : 0);
                    place.Moved = Time.time;
                    Fixed++;
                    if (++place.Tries <= 3) mLog.LogInfo("Air: the room at " + Text(place.At) + " was stuck at " + pressure.ToString("F2") + " and is " + place.Host + " on the host's PC, set to that");
                    continue;
                }
                if (Time.time - place.Since < Grace || Time.time < place.Next) continue;   // someone here may just have pressed a switch
                place.Tries++;
                place.Next = Time.time + (place.Tries < 3 ? 2 : 5);
                Ask(place.Room, place.Host.Value);
                Fixed++;
                if (place.Tries <= 3) mLog.LogInfo("Air: the room at " + Text(place.At) + " was " + now + " here and is " + place.Host + " on the host's PC, asked for the same (try " + place.Tries + ")");
            }
        }

        static void Ask(Entity entity, RoomAir want)
        {
            var manager = Manager;
            var room = manager.GetComponentData<RoomComponent>(entity);
            var ask = want == RoomAir.Air ? 1 : want == RoomAir.None ? -1 : 0;
            var grouped = Grouped(manager, room);
            if (want == RoomAir.Hole) Fill(manager, entity, room, grouped, 0);
            if (grouped)
            {
                var group = manager.GetComponentData<RoomGroup>(room.RoomGroupEntity);
                group.AirPressureChangeRequest = ask;
                if (want == RoomAir.Hole) group.AirPressure = 0;
                manager.SetComponentData(room.RoomGroupEntity, group);
                return;
            }
            room.AirPressureChangeRequest = ask;
            manager.SetComponentData(entity, room);
        }

        // Without waiting for pumps, for a room that can't get there by itself.
        static void Set(Entity entity, float pressure)
        {
            var manager = Manager;
            var room = manager.GetComponentData<RoomComponent>(entity);
            var grouped = Grouped(manager, room);
            Fill(manager, entity, room, grouped, pressure);
            if (grouped)
            {
                var group = manager.GetComponentData<RoomGroup>(room.RoomGroupEntity);
                group.AirPressureChangeRequest = 0;
                group.AirPressure = pressure;
                manager.SetComponentData(room.RoomGroupEntity, group);
                return;
            }
            room.AirPressureChangeRequest = 0;
            room.AirPressure = pressure;
            manager.SetComponentData(entity, room);
        }

        // The game works out a room's pressure from this component, and a group's from all its rooms.
        static void Fill(EntityManager manager, Entity entity, RoomComponent room, bool grouped, float pressure)
        {
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<RoomComponent>(), ComponentType.ReadWrite<AirPressure>());
            var all = query.ToEntityArray(Allocator.TempJob);
            try
            {
                foreach (var other in all.ToArray())
                    if (other == entity || grouped && manager.GetComponentData<RoomComponent>(other).RoomGroupEntity == room.RoomGroupEntity) manager.SetComponentData(other, new AirPressure { Value = pressure });
            }
            finally { all.Dispose(); query.Dispose(); }
        }

        static float Distance(Vec a, Vec b) { return new Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z).magnitude; }
        static string Text(Vec at) { return "(" + at.X.ToString("F1") + ", " + at.Y.ToString("F1") + ", " + at.Z.ToString("F1") + ")"; }

        // Whether a room's air is still on its way to what the host has. Opening a door then could empty the ship. A room that
        // never gets there holds the doors up for a while only.
        public bool Settling()
        {
            return mPlaces.Any(p =>
            {
                if (p.Host == null || p.Off >= 0 && Time.time - p.Off > Longest) return false;
                var real = Real(p.Room);
                return real != RoomAir.Hole && !Same(real, p.Host.Value);
            });
        }

        // For tests: every room, and what it is.
        public KeyValuePair<Entity, RoomAir>[] All() { Look(); return mPlaces.Select(p => new KeyValuePair<Entity, RoomAir>(p.Room, Now(p.Room))).ToArray(); }
        public int Wrong() { return mPlaces.Count(p => p.Host != null && !Same(Real(p.Room), p.Host.Value)); }   // by its pressure, so also while it is on its way
    }
}
