// Hands each message to the one who receives it. Whether it counts for this player, by the ship it is about, is decided here
// and nowhere else. No game code here, so the tests can check it.
using System;
using System.Linq;

namespace ShipCoop
{
    public sealed class Inbox
    {
        readonly Action<Frame, int>[] mTakers = new Action<Frame, int>[256];
        readonly object[] mOwners = new object[256];

        public object Owner;   // whoever asks for messages now. Features gives them their turn, and deals with their errors
        public object OwnerOf(Msg type) => mOwners[(byte)type];

        // It is read before anything else, so that a player who sends something broken is found out whichever ship it is about.
        public void Receive<T>(Message<T> message, Action<Frame, T> taker)
        {
            Add(message, (frame, visit) => { var said = message.Read(frame.Body); if (Counts(message, frame.Body, visit)) taker(frame, said); });
        }

        // For what has no body, and for those who read it themselves: later, or only sometimes.
        public void Receive(Message message, Action<Frame> taker) { Add(message, (frame, visit) => { if (Counts(message, frame.Body, visit)) taker(frame); }); }

        void Add(Message message, Action<Frame, int> taker)
        {
            if (mTakers[(byte)message.Type] != null) throw new InvalidOperationException(message.Type + " is received twice");
            mTakers[(byte)message.Type] = taker;
            mOwners[(byte)message.Type] = Owner;
        }

        // visit: the ship that this player is in, 0 when they are in none
        public void Deliver(Frame frame, int visit) => mTakers[(byte)frame.Type]?.Invoke(frame, visit);

        // Changes to the ship are looked at when it is their turn, and by then the player may be in it.
        static bool Counts(Message message, byte[] body, int visit) => message.About != About.Ship || (visit != 0 && body.Length >= 4 && BitConverter.ToInt32(body, 0) == visit);

        public Msg[] NobodyReceives => Messages.All.Where(m => mTakers[(byte)m.Type] == null).Select(m => m.Type).ToArray();
    }
}
