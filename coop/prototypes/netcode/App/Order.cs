// DRAFT for N2, never compiled: pieces, not a file. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// What changes in the order of a frame (Plugin.cs, in the refactor's App\) and in the writer (Session.cs).
//
// 1. Movement is looked at before the frame's first physics step, everything else after it, as now.

        void BeginFrame()
        {
            if (Time.frameCount == mFrame) return;
            /* ... as it is: Frames.Skip and the rest ... */
            mFrame = Time.frameCount; mFrameAt = now;
            if (Session == null || Session.State != Link.Connected) return;
            Frame frame;
            while (Session.TryReceiveMoving(out frame))    // Pose and Moves have a queue of their own: they never wait behind changes to the ship, nor behind each other's handling
                try { Moving(frame); } catch (InvalidDataException e) { if (Session.IsHost) Session.Kick(frame.From, "sent something unexpected: " + e.Message); else mBroken = e; }   // Update throws mBroken on, and disconnects as now
            Timeline.Frame(Time.time, Frames.At(Time.time));   // Time.time is the frame's here, also in a physics step: see below
        }

        void Moving(Frame frame)
        {
            var arrived = SessionTime(frame.At);           // when it came in, as today
            if (frame.Type == Msg.Moves)
            {
                if (Follow != null) Follow.Heard(frame.From, Travel.From(frame.Body), frame.Loose, arrived);
                else if (!frame.Loose && !Session.IsHost) mEarly.Keep(frame);   // the ship is still loading here. What came to rest meanwhile is never told again
                return;
            }
            var said = Posed.From(frame.Body); var row = Timeline.Poses(frame.From);
            var news = row.Heard(said.Number, said.Pose.Time, 0, true, arrived);
            if (news == Source.News.Old) return;
            if (news == Source.News.Again) mOthers[frame.From].Shown.Again(said.Pose.Time);
            mOthers[frame.From].Shown.Add(said, row.KnownBefore);
        }

// In FixedUpdate Unity's Time.time gives the time of the physics step, not of the frame. So BeginFrame keeps the frame's own:
//     mGameTime += Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime) * Time.timeScale;    // to check in the game: equals Time.time in the next Update
// or, simpler, moves the playback on by the physics step first and to the frame's time in Update:
//     Timeline.Frame(Time.inFixedTimeStep ? Time.fixedTimeAsDouble : Time.timeAsDouble, ...)
// The second one is what the draft expects: Playback.Frame takes any time that doesn't go back, and At() works before and after it.
//
// 2. FixedUpdate: BeginFrame, OwnPose.FixedUpdate, then Follow.FixedUpdate(my eyes, in the ship) in the place of Share.FixedUpdate.
// 3. Update, in this order: Frames.Frame, Timeline.Frame, messages, then what is told, the rest as now, and last ShowOthers with
//    Shown.At(Timeline.At(Time.timeAsDouble, id), ...). Told, with one counter for the position and the parts:
//        if (mToldAt < 0 || Time.fixedTime - mToldAt >= 1.5f * Time.fixedDeltaTime)     // every second physics step, 25 times a second
//        {
//            mToldAt = Time.fixedTime; var stamp = Frames.At(Time.fixedTimeAsDouble);
//            if (Own.Read(stamp, ref mPosed)) Session.SendLoose(Msg.Pose, mPosed.ToBytes());
//            if (Follow != null) Follow.Update();
//        }
// 4. Left(player) and a new session: Timeline.Left(player), Timeline.Restart(). The host left, or this player hosts from now on
//    (Sharing.Decide): Follow.End(), or the impacts would do no damage any more for somebody who plays on alone.
// 5. Session.FromPlayer lets Msg.Moves through from a guest and looks at Posed, not Pose; TakeLoose knows both. The queue of
//    TryReceiveMoving keeps today's limit of 500 loose messages while a ship loads, and drops the oldest.

// The writer. A burst of cuts, or a ship for somebody who joins, takes seconds on a slow line. Movement goes in between.
        void WriteLoop(Peer peer, ManualResetEvent done)
        {
            const int AtOnce = 32 * 1024;                  // bytes that have to arrive, before the others get a turn: 30 ms at 1 MB/s
            byte[] rest = null; int at = 0;                // of a message that is being written: a stream is cut anywhere
            /* ... */
                while (!done.WaitOne(0))
                {
                    /* beat, as now */
                    Loose(peer);                           // Peer.Poses goes: a Pose is an ordinary loose message now, with a number. Over Steam these are packets of their own
                    var left = AtOnce;
                    while (left > 0 && (rest != null || peer.Queue.TryDequeue(out rest)))
                    {
                        var count = Math.Min(left, rest.Length - at);
                        peer.Stream.Write(rest, at, count);
                        at += count; left -= count;
                        if (at == rest.Length) { rest = null; at = 0; }
                        else if (!peer.Mixes) continue;    // on a home network loose messages share the stream, so they have to wait for the end of this one. N5 gives them UDP
                    }
                    if (rest != null || !peer.Queue.IsEmpty) continue;
                    /* ping and the wait, as now */
                }
        }
// To check when it is built: SteamStream.Write returns when Steam has taken the bytes, not when they have arrived. With a full
// buffer it waits, up to 10 s for one Write (Steam.cs). Pieces of 32 KB make that 10 s for each piece, which also takes away the
// loop that the bug hunt suspects (N3 there: a big message that can never get through).
