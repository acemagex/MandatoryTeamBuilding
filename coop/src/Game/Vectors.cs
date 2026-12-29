// Between the game's vectors and turns and ours, which src\Core\ knows too. With "using static ShipCoop.Vectors;".
using UnityEngine;

namespace ShipCoop
{
    static class Vectors
    {
        public static Vec V(Vector3 v) { return new Vec(v.x, v.y, v.z); }
        public static Vector3 V(Vec v) { return new Vector3(v.X, v.Y, v.Z); }
        public static Quaternion Q(Rot r) { return new Quaternion((float)r.X, (float)r.Y, (float)r.Z, (float)r.W); }
        public static Rot R(Quaternion q) { return new Rot(q.x, q.y, q.z, q.w); }
    }
}
