// Whether there is air at a place: the game only knows that for its own player. The same search as its own (RoomTrackerSystem): a
// room is made of boxes, some of which are cut out of it again. Meant for a moment, such as a wound, and not for every frame.
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace ShipCoop
{
    public static class AirAt
    {
        static EntityManager Manager => World.DefaultGameObjectInjectionWorld.EntityManager;

        public static bool Is(Vector3 place) { var room = Room(place); return room != Entity.Null && Air.Pressure(room) >= 0.5f; }

        static Entity Room(float3 place)
        {
            var manager = Manager;
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<RoomComponent>());
            var all = query.ToEntityArray(Allocator.TempJob);
            try { foreach (var room in all) if (Inside(manager, room, place)) return room; }
            finally { all.Dispose(); query.Dispose(); }
            return Entity.Null;
        }

        static bool Inside(EntityManager manager, Entity room, float3 place)
        {
            if (manager.HasComponent<RoomBoundingSphere>(room))
            {
                var ball = manager.GetComponentData<RoomBoundingSphere>(room);
                if (math.distancesq(ball.Center, place) > ball.RadiusSq) return false;
            }
            if (!manager.HasComponent<RoomVolumeIncludeData>(room)) return false;
            if (manager.HasComponent<RoomVolumeExcludeData>(room))
                foreach (var not in manager.GetBuffer<RoomVolumeExcludeData>(room)) if (not.BoundingBox.IsPointInside(place)) return false;
            foreach (var box in manager.GetBuffer<RoomVolumeIncludeData>(room)) if (box.BoundingBox.IsPointInside(place)) return true;
            return false;
        }

        // For tests: the middle of a room that has air, or null.
        public static Vector3? Somewhere()
        {
            var manager = Manager;
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<RoomComponent>(), ComponentType.ReadOnly<RoomVolumeIncludeData>());
            var all = query.ToEntityArray(Allocator.TempJob);
            try
            {
                foreach (var room in all)
                {
                    var boxes = manager.GetBuffer<RoomVolumeIncludeData>(room);
                    if (boxes.Length > 0 && Air.Pressure(room) > 0.99f && Is(boxes[0].BoundingBox.Position)) return boxes[0].BoundingBox.Position;
                }
            }
            finally { all.Dispose(); query.Dispose(); }
            return null;
        }
    }
}
