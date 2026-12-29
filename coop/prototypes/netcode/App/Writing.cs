// DRAFT for N5, never compiled: pieces, not a file. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// The connection's own threads (Session.cs, Steam.cs), and who gets what when somebody joins. It goes on from N2's "App\Order.cs".

// Built since 2026-12-25: the writer in pieces (src\Core\Pieces.cs), and a missing change (src\Core\Row.cs, Sharing.cs, ShipFlow.LoadAgain).

// ---- 1. The queues

    // Peer.Poses goes, and with it Msg.Pose and Msg.Relayed around it. Motion waits in a queue of its own for each sender, at most 4 long. When a fifth
    // comes, the oldest goes: that is a lost packet like any other, and what is in it was said three times.

    // Cold and Hazards tell everything there is, each time something changes. When the turn comes of one that isn't the newest any more, it is skipped: what
    // comes behind it says the same and more. The newest keeps its place behind the cuts whose pieces it names. But one goes out every 2 s, also when the
    // line is so slow that there is always a newer one.
        // Peer:   readonly byte[][] Newest = new byte[256][]; readonly double[] Told = new double[256];     by Msg. Send puts the bytes there and into the queue, both under mGate
        bool Old(Peer peer, byte[] packed, Msg type)
        {
            if (type != Msg.Cold && type != Msg.Hazards) return false;
            if (!ReferenceEquals(packed, Volatile.Read(ref peer.Newest[(int)type])) && Now - peer.Told[(int)type] < 2) return true;
            peer.Told[(int)type] = Now; return false;
        }
        // WriteLoop, after TryDequeue:   while (rest != null && Old(peer, rest, (Msg)rest[4])) if (!peer.Queue.TryDequeue(out rest)) rest = null;     rest[4]: Wire.Pack puts the type behind the length

// ---- 2. Reading from Steam: all that is there, and then a short sleep

    // SteamStream.Read asks for 32 messages at a time, takes them in that order, and sleeps 1 ms when there was none (2 today). When a message came in is
    // Steam's own time already, so this only makes news usable 1 ms earlier. A wait on a signal isn't possible: this version of Steam's library has none for messages.
        readonly IntPtr[] mMessages = new IntPtr[32]; int mFirst, mCount;

// ---- 3. Leaving doesn't stop the picture

    // Session.Dispose sleeps 100 ms on the game's own thread, and then waits up to a second for the network's.
        public void Dispose(bool quitting)
        {
            if (mClosed) return;                           // quitting: true from OnApplicationQuit
            Send(Msg.Bye, null); mLeaving = true;          // the writers see it when their queue is empty, wait until Ahead is 0 or 300 ms have gone, and close. Linger does the rest
            mClosed = true; State = Link.Off; Status = "Off";
            var last = new Thread(Finish) { IsBackground = true, Name = "ShipCoop goodbye" };
            last.Start();
            if (quitting) last.Join(600);                  // the game shuts Steam down next, and nothing may call it then
        }
        void Finish() { /* what Dispose did from mStop.Set() on, after the writers are through or 400 ms */ }
    // A new Session can begin while the old one still says goodbye: on Steam that is another connection. On a home network the port is still taken for
    // a moment, so NetworkDoor.Accept tries for a second before it gives up.

// ---- 6. What a bad packet does

    // A packet that may get lost and makes no sense is dropped and counted. More than 20 in ten seconds ends the connection, as any one does today.
    // A place or a speed can't be out of bounds any more (Brief). What the host still refuses about a guest's part: not theirs, or a turn that is over. Refusals are only logged.
