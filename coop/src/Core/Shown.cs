// Another player's position, and how they are shown a little while later. No game code here.
using System;
using System.Collections.Generic;
using System.IO;

namespace ShipCoop
{
    // A player's position as N2 sends it: that of the physics step, like everything they carry, with how fast it goes.
    public struct Posed
    {
        public const int More = 27;

        public Pose Pose;                                  // Pose.Time: the end of that step
        public ushort Number;                              // counts up
        public Vec Speed, Spin;                            // of the eyes
        public byte Took;                                  // the last throw that is in it (Flung.Name). 0: none yet

        public byte[] ToBytes()
        {
            var p = this;
            return Wire.Write(w => { w.Write(p.Pose.ToBytes()); w.Write(p.Number); p.Speed.Write(w); p.Spin.Write(w); w.Write(p.Took); });   // the ship first, as in every message about one (Inbox.Counts)
        }

        public static Posed From(byte[] body)
        {
            if (body.Length < More) throw new InvalidDataException("Bad position");
            var rest = new byte[body.Length - More];
            Buffer.BlockCopy(body, 0, rest, 0, rest.Length);
            using (var r = new BinaryReader(new MemoryStream(body, rest.Length, More))) return new Posed { Pose = Pose.From(rest), Number = r.ReadUInt16(), Speed = Vec.Read(r), Spin = Vec.Read(r), Took = r.ReadByte() };
        }

        public Stance Stance(int by)
        {
            return new Stance { Time = Pose.Time, At = new Vec(Pose.X, Pose.Y, Pose.Z), Turn = new Rot(Pose.Qx, Pose.Qy, Pose.Qz, Pose.Qw).Unit(), Speed = Speed, Spin = Spin, By = (byte)by };
        }
    }

    // One other player as they were at the moment that is shown.
    public sealed class ShownPlayer
    {
        public const double Quiet = 1.5, Hide = 4;         // seconds without news: nothing runs any more, and they are gone
        public const double Sweep = 3;                     // metres: a beam that jumps further went to something else, and doesn't sweep across

        readonly List<Posed> mPoses = new List<Posed>();
        readonly Course mPath = new Course();
        readonly int mPlayer;

        public Vec Speed { get; private set; }             // as they are shown now
        public byte Took { get; private set; }             // Posed.Took, the same

        public ShownPlayer(int player) { mPlayer = player; }
        public void Clear() { mPoses.Clear(); mPath.Clear(); }
        public void Again(double time) { mPoses.Clear(); mPath.Again(time); }   // Source.News.Again

        // heard: Source.KnownBefore.
        public void Add(Posed pose, double heard)
        {
            if (mPoses.Count > 0 && pose.Pose.Visit != mPoses[mPoses.Count - 1].Pose.Visit) Clear();
            if (mPath.Add(pose.Stance(mPlayer), heard)) mPoses.Add(pose);
        }

        // time: the moment that is shown (Timeline.At). seconds: since it was last asked.
        public bool At(double time, double heard, double seconds, out Pose pose)
        {
            pose = new Pose();
            while (mPoses.Count > 1 && mPoses[1].Pose.Time <= time - Stance.Step) mPoses.RemoveAt(0);
            if (mPoses.Count == 0) return false;
            var silent = time - mPoses[mPoses.Count - 1].Pose.Time;
            Stance state;
            mPath.Follows(time - seconds);   // as for a part: when they get a delay of their own, or lose it, this moment doesn't follow the last one
            if (silent > Hide || !mPath.At(time, heard, int.MaxValue, out state)) return false;
            mPath.Fade(seconds);

            var i = mPoses.Count - 1;
            while (i > 0 && mPoses[i].Pose.Time > time) i--;
            pose = mPoses[i].Pose; Speed = state.Speed; Took = mPoses[i].Took;
            if (mPath.Off.Size() > Follower.Put) mPath.NoFade();
            var at = state.At.Add(mPath.Off); var turn = (mPath.OffTurn * state.Turn).Unit();
            pose.Time = time;
            pose.X = at.X; pose.Y = at.Y; pose.Z = at.Z;
            pose.Qx = (float)turn.X; pose.Qy = (float)turn.Y; pose.Qz = (float)turn.Z; pose.Qw = (float)turn.W;
            if (silent > Quiet) { pose.Push = Push.None; pose.Beam = Beam.None; pose.Reels = false; pose.State.Pulled = false; pose.Pull = new Vec(); }   // their line stays on whom it holds, and keeps its length
            if (i == mPoses.Count - 1 || time <= mPoses[i].Pose.Time) return true;

            // What the beam and the hook point at slides along.
            Pose a = mPoses[i].Pose, b = mPoses[i + 1].Pose; var f = (time - a.Time) / (b.Time - a.Time);
            if (a.Beam != Beam.None && b.Beam != Beam.None && b.Hit.Minus(a.Hit).Size() < Sweep)
            {
                pose.Hit = a.Hit.Add(b.Hit.Minus(a.Hit).Times(f));
                var body = a.Beam == Beam.Body && b.Beam == Beam.Body && BodySpot.Same(a.On, b.On); if (body) pose.On = BodySpot.Mix(a.On, b.On, f);
                if (a.On == b.On || body) pose.OnAt = a.OnAt.Add(b.OnAt.Minus(a.OnAt).Times(f));
            }
            if (a.Rope == Rope.Flying && b.Rope == Rope.Flying && a.Hook.Part == 0 && b.Hook.Part == 0) pose.Hook.Point = a.Hook.Point.Add(b.Hook.Point.Minus(a.Hook.Point).Times(f));
            return true;
        }
    }
}
