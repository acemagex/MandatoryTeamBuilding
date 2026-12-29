// What this PC does with each message from the others. Which there are is in Core\Messages.cs, and which of them count for this
// player in Core\Inbox.cs. They come on the game's main thread, in the order in which they were sent.
using System;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Coop
    {
        readonly Inbox mReceivers = new Inbox();

        Other Who(Frame frame) => mOthers.TryGetValue(frame.From, out var other) ? other : null;

        void Handle(Frame frame, bool now = false)
        {
            if (!now && Waits(frame)) { mLater.Add(frame, frame.When, Frames.At(Time.timeAsDouble)); return; }
            // Orders from the other PC's test come before everything, also before the ship is looked at.
            if (frame.Type == Msg.Mark && TestMark != null && TestMark(frame.From, Mark.From(frame.Body))) return;
            switch (frame.Type)
            {
                case Msg.Connected: Joined(frame); break;
                case Msg.Disconnected: Left(frame, Who(frame)); break;
                case Msg.Notice: Log.LogWarning(frame.Text); Note = frame.Text + "."; Tell(Note, 12); break;
                default: Features.Deliver(frame, Visit); break;
            }
        }

        // Once, at the start. In the order of the table.
        public void Receivers()
        {
            var on = mReceivers;

            // The host's ship, and following it
            Flow.Receive(on);
            on.Receive(Messages.ShipResult, (frame, result) => Compared(Who(frame), result));
            on.Receive(Messages.Rules, (frame, set) => TakeValues(set));

            // What players do
            on.Receive(Messages.Pose, (frame, pose) => Moved(Who(frame), pose, frame.At));
            on.Receive(Messages.Flash, (frame, flash) =>
            {
                var seen = mAvatars[frame.From]; var on = Cutting.Find(flash.Part);
                if (on != null) flash = flash.On(Vectors.V(on.transform.position), Vectors.R(on.transform.rotation));
                if (Who(frame) != null && seen != null) { seen.Beams.Flash(flash); seen.Sounds.Shot(flash); SawMarks.Swung(frame.From, flash); }
            });
            on.Receive(Messages.Ropes, (frame, ropes) => { if (Who(frame) != null) (mRopes[frame.From] ??= new RopeView()).Set(ropes); });
            on.Receive(Messages.Stickers, (frame, stickers) => { var other = Who(frame); if (other != null) other.Worn = stickers.Worn; });
            on.Receive(Messages.TurnedOff, (frame, off) => { if (Who(frame) != null) OtherOff(frame.From, off); });
            on.Receive(Messages.Checks, (frame, checks) => { if (Who(frame) != null && List != null) List.Receive(frame.From, checks); });

            // Problem reports
            on.Receive(Messages.Problem, (frame, problem) => TakeProblem(frame, problem, Who(frame)));
            on.Receive(Messages.Report, frame => TakeReport(frame, Who(frame)));   // unpacks it only after its own checks

            if (on.NobodyReceives.Length > 0) Log.LogError("Nobody receives " + string.Join(", ", on.NobodyReceives));
        }

        readonly string[] mHadNumber = new string[Session.MaxPlayers];   // by number: who had it last. It goes to somebody else once its player has left

        void Joined(Frame frame)
        {
            var another = mHadNumber[frame.From] != null && mHadNumber[frame.From] != frame.Text;   // whoever comes back after a break keeps what they did
            mHadNumber[frame.From] = frame.Text;
            if (!Session.IsHost && frame.From == 0)   // before any news of the shift
            {
                var asked = MyName; MyName = LastName = Session.MyName;
                if (MyName != asked) Tell("Somebody else here has your name, so you are " + MyName + ".", 10);
            }
            mOthers[frame.From] = new Other(frame.From, frame.Text);
            LinkChanged(frame.From, frame.Text, null);
            Suits.Ready(frame.From);   // paint it now, not when they appear
            Log.LogInfo((frame.From == 0 || Session.IsHost ? "Connected to " : "Also in the session: ") + frame.Text + ", " + Avatar.SuitNames[frame.From] + " suit");
            Tell(Session.IsHost ? frame.Text + " joined" + (Level == null ? ". Continue your career or start a Free Play ship, and they'll follow." : "") : frame.From == 0 ? "Connected to " + frame.Text + (Game.AtMainMenu ? ". You'll follow them into their ship." : "") : frame.Text + " is in the session");
            TellWhatIsOff(frame.From);   // before the ship: they must not load it once more to follow a host who shares nothing
            if (Session.IsHost)
            {
                Session.SendTo(frame.From, Msg.Rules, Dials.List.Set().ToBytes(Dials.List));   // also when there is no ship yet, and before it
                Flow.Welcome(frame.From);
            }
            Features.Each(f => f.Joined(frame.From, another));
        }

        void Left(Frame frame, Other other)
        {
            LogStatus();
            Log.LogInfo((other == null ? "A player" : other.Name) + " disconnected: " + frame.Text);
            TellLeft(frame.From, other == null ? "a player" : other.Name, frame.Text);
            mOthers.Remove(frame.From);
            LinkChanged(frame.From, other == null ? "a player" : other.Name, frame.Text);
            mKeptFor.Remove(frame.From);
            Times.Left(frame.From);
            mLater.Left(frame.From);
            if (frame.From >= 0 && frame.From < mFlung.Length) mFlung[frame.From] = new Flung();
            mOthersOff.Gone(frame.From);
            if (frame.From == 0) Flow.HostGone();
            Features.Each(f => f.Left(frame.From, frame.Text == "left"));
        }

        void Compared(Other other, ShipResult result)
        {
            if (other == null) return;
            var again = other.Result != null && other.Result.ToString() == result.ToString();
            other.Result = result;
            if (again || Time.realtimeSinceStartup < other.NextResult) return;
            other.NextResult = Time.realtimeSinceStartup + 1;
            Log.LogInfo("Ship check from " + other.Name + ": " + result);
            Tell(result.Match ? other.Name + " has loaded the same ship" : other.Name + " has a different ship. Ask them to leave and join again.", result.Match ? 7 : 15);
        }
    }
}
