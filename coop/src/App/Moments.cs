// The moment that is shown of the others, and when this PC tells them about itself and what it moves.
//
// In a frame: what came in about movement, before its first physics step; the steps, which steer what others move; then
// everything else, and if two steps have gone by since the last time, this player and what they move are read, both after the
// same step; and last the other players are drawn. docs/design/netcode/n2-timeline.md has the reasons.
//
// What happens at one moment, such as a beam, a cut or a blast, waits until the others get to that moment: changes to the ship in
// Sharing, in the host's order, and everything else here. docs/design/netcode/n3-events.md
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        // Session time of what is shown of the others now, and how late their news usually is.
        public static readonly Timeline Times = new Timeline(Session.MaxPlayers);
        readonly OwnPose mOwn = new OwnPose();
        double mToldAt = double.MinValue;                  // the physics step after which the others were told last, by the game's time
        float mToldLast;                                   // and by the real one: while the game's stands still they are told now and then, or they would take this player for gone

        // In this frame the others are told how everything moves: every second physics step, so 25 times a second.
        public static bool TellNow { get; private set; }

        // The moment of this frame, or of this physics step, for what this PC does now.
        public static Happened Moment { get { return new Happened { Time = Frames.At(Time.inFixedTimeStep ? Time.fixedTimeAsDouble : Time.timeAsDouble), By = (byte)(Instance.Session == null ? 0 : Instance.Session.Me) }; } }

        // The moment that is shown in this frame of what this player does.
        public static readonly System.Func<int, double> ShownOf = player => Times.At(Time.timeAsDouble, player);

        readonly Moments<Frame> mLater = new Moments<Frame>();

        // Whether a message waits for its moment here. Changes to the ship wait in Sharing. The host's game makes a cut as soon as it hears
        // of it, so the splitsaw's beam doesn't wait there either.
        bool Waits(Frame frame)
        {
            var line = Messages.Of(frame.Type);
            return line != null && line.InTime && line.About != About.Changes && frame.When.By != Happened.Past && !(frame.Type == Msg.Flash && Session.IsHost);
        }

        void RunMoments()
        {
            Frame frame; var now = Frames.At(Time.timeAsDouble);
            for (var i = 0; i < 200 && mLater.Next(ShownOf, now, 0, out frame); i++)
                try { Handle(frame, true); } catch (System.Exception e) { Trouble("something that happened a moment ago, " + frame.Type, e); }
        }

        // First thing in a frame. What moves is looked at before the physics steps that need it.
        void TakeMovement()
        {
            if (Session != null) Turn("movement", c => c.TakeMessages(true));
            if (Time.inFixedTimeStep) Times.Frame(Time.fixedTimeAsDouble, Frames.At(Time.fixedTimeAsDouble));   // Update does it for the frame
        }

        // In Update, once it is known which session time this frame has.
        void NextMoment()
        {
            Times.Frame(Time.timeAsDouble, Frames.At(Time.timeAsDouble));
            var step = Time.fixedTimeAsDouble;
            TellNow = step < mToldAt || step - mToldAt >= 1.5 * Time.fixedDeltaTime || Time.realtimeSinceStartup - mToldLast > 0.5f;
            if (TellNow) { mToldAt = step; mToldLast = Time.realtimeSinceStartup; }
        }

        void TakeMessages(bool moving = false)
        {
            Frame frame;
            while (Session != null && (moving ? Session.TryReceiveMoving(out frame) : Session.TryReceive(out frame)))
            {
                try { Handle(frame); }
                catch (InvalidDataException e)
                {
                    if (!Session.IsHost) throw;
                    Session.Kick(frame, "sent something unexpected: " + e.Message);   // the others can carry on
                }
                catch (System.Exception e) { Trouble("a message, " + frame.Type, e); }   // the next ones may be fine
            }
            if (!moving && Session != null) RunMoments();
            // Host pressed, or Steam ready, while the training was loading: the game only says so once it has.
            if (!moving && Session != null && Session.IsHost && Training.Here) EndHosting();
        }

        // Another player says where they are.
        void Moved(Other other, Posed said, double at)
        {
            if (other == null) return;
            var from = Times.Poses(other.Id); var arrived = SessionTime(at);
            var news = from.Heard(said.Number, said.Pose.Time, 0, true, arrived);
            if (other.LastPose > 0) other.LongestGap = System.Math.Max(other.LongestGap, at - other.LastPose);
            other.LastPose = at;
            other.Lateness.Add(arrived - said.Pose.Time);
            if (news == Source.News.Old) return;
            Hitting.Holds(other.Id, said.Pose);
            if (news == Source.News.Again) other.Shown.Again(said.Pose.Time);
            other.Shown.Add(said, from.KnownBefore);
        }

        // Where the other player was at the moment that is shown. False: they aren't here, or haven't been heard of for a while.
        bool Seen(Other other, out Pose pose)
        {
            var now = Time.timeAsDouble; var passed = Mathf.Max(0, (float)(now - other.SeenAt));
            other.SeenAt = now;
            if (!other.Shown.At(Times.At(now, other.Id), Times.Poses(other.Id).Known, passed, out pose)) return false;
            // Their beam ends on a part that is elsewhere by now, or that they saw elsewhere.
            var on = pose.Beam == Beam.None || pose.Beam == Beam.Body || pose.On == 0 ? null : Cutting.Find(pose.On);
            if (on != null) pose.Hit = pose.Hit.Add(Vectors.V(on.transform.position).Minus(pose.OnAt));
            var off = mFlung[other.Id].Off(other.Shown.Took, now);
            pose.X += off.X; pose.Y += off.Y; pose.Z += off.Z;   // what they hold stays on its own path: nobody threw that
            return true;
        }

        // ---- Players thrown and pulled by players

        readonly Flung[] mFlung = Enumerable.Range(0, Session.MaxPlayers).Select(i => new Flung()).ToArray();
        int mThrows;

        // This player throws or pushes another one, who flies off here at once. Returns what this throw is called: their next position
        // says it back, and from then on it is their own flight that is shown.
        internal byte Throws(int player, Vector3 way, float speed)
        {
            mThrows = Flung.Next(Session.Me, mThrows, mOthers.TryGetValue(player, out var other) ? other.Shown.Took : (byte)0);
            var name = Flung.Name(Session.Me, mThrows);
            mFlung[player].Throw(name, Vectors.V(way), speed, Time.timeAsDouble);
            return name;
        }

        internal void Thrown(byte name) { mOwn.Threw = name; }

        // Where another player is by now, for a line that pulls towards them: at is where they are shown, and that is a moment ago.
        internal Vector3 ByNow(int player, Vector3 at)
        {
            if (!mOthers.TryGetValue(player, out var other)) return at;
            var now = Time.timeAsDouble;
            return Vectors.V(Flung.Ahead(Vectors.V(at), other.Shown.Speed, Frames.At(now) - Times.At(now, player)));
        }
    }
}
