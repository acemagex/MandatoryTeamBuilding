// Where this player's eyes are after a physics step, read from their body like everything they carry. Not from the camera: that
// is drawn up to a step behind the body, so at 5 m/s a load would be 10 cm away from the hand that holds it.
using UnityEngine;

namespace ShipCoop
{
    public sealed class OwnPose
    {
        Quaternion mBefore; bool mKnown;                   // after the step before the last one
        ushort mNumber;
        byte mTook;

        // Another player has thrown this one: the number of that throw. The force counts in the next physics step, so it isn't in what is read before that.
        public byte Threw;

        // First thing in FixedUpdate: the body is then as the last step left it. The game turns the player with MoveRotation, once
        // in every frame, so the body's own angularVelocity says nothing about how fast they turn.
        public void FixedUpdate()
        {
            var body = Doing.MyBody();
            mKnown = body != null; mTook = Threw;
            if (mKnown) mBefore = body.rotation;
        }

        // In Update, after the physics steps. False: there is no player to tell about. Without a body, as while they are dead, it is the camera.
        public bool Read(double stamp, ref Posed said)
        {
            var body = Doing.MyBody(); var eyes = LynxCameraController.MainCameraTransform;
            if (eyes == null) return false;
            if (body == null || !mKnown) { Put(ref said, stamp, eyes.position, eyes.rotation, Vector3.zero, Vector3.zero); return true; }
            var drawn = body.transform; var back = Quaternion.Inverse(drawn.rotation);
            var arm = body.rotation * (back * (eyes.position - drawn.position));
            var at = body.position + arm; var turn = body.rotation * (back * eyes.rotation);
            float angle; Vector3 axis;
            (body.rotation * Quaternion.Inverse(mBefore)).ToAngleAxis(out angle, out axis);
            if (angle > 180) angle -= 360;
            var spin = Mathf.Abs(angle) < 0.001f || float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle * Mathf.Deg2Rad / Time.fixedDeltaTime);
            var speed = body.isKinematic ? Vector3.zero : body.velocity + Vector3.Cross(spin, arm);
            Put(ref said, stamp, at, turn, speed, spin);
            return true;
        }

        void Put(ref Posed said, double stamp, Vector3 at, Quaternion turn, Vector3 speed, Vector3 spin)
        {
            said.Number = ++mNumber; said.Took = mTook;
            said.Speed = new Vec(speed.x, speed.y, speed.z); said.Spin = new Vec(spin.x, spin.y, spin.z);
            said.Pose.Time = stamp;
            said.Pose.X = at.x; said.Pose.Y = at.y; said.Pose.Z = at.z;
            said.Pose.Qx = turn.x; said.Pose.Qy = turn.y; said.Pose.Qz = turn.z; said.Pose.Qw = turn.w;
        }
    }
}
