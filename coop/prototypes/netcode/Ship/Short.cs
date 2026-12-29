// DRAFT for N5, never compiled: pieces, not a file. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// How Ship\Follow.cs (N2, with N4's changes) uses the short records. Heard, Update and Story change; the rest stays.

        readonly Known mKnown = new Known();               // what the others' numbers stand for
        readonly Speaker[] mSpeakers = new Speaker[Session.MaxPlayers];   // hosting: one for each joining player. Joining: only [0], for the host
        readonly byte[] mPacket = new byte[Motion.Room];
        readonly List<KeyValuePair<double, Brief>> mBefore = new List<KeyValuePair<double, Brief>>();

    // ---- What comes in

        // A packet that may get lost. App has it first (App\Order.cs, 2), as the player in it is shown without a ship too. Player and parts
        // are one packet now, so there is one row for both, and it is asked once. Timeline.Poses goes.
        //     var head = Motion.Read(packet, out at); var by = Me == 0 ? from : head.By; if (by == Me) return;
        //     var source = Timeline.Moves(by); var news = source.Heard(head.Number, head.Time, head.Nth, head.IsWhole, arrived);
        //     if (news == Source.News.Old) return;
        //     if (news == Source.News.Again) mOthers[by].Shown.Again(head.Time);
        //     if (head.HasPlayer) mOthers[by].Shown.Add(Players.Read(packet, Motion.Header, Motion.Header + packet[8], ...), source.KnownBefore);   // byte 8: how long the player is. at is behind the bends of bodies (N6)
        //     Follow.Heard(by, news, source.KnownBefore, head, packet, at);
        public void Heard(int by, Source.News news, double before, Motion.Head head, byte[] packet, int at)
        {
            if (news == Source.News.Again) Again(by, head.Time);   // as in N2
            if (head.Visit != Motion.Short(mShip.Visit)) return;
            for (; at < packet.Length; at += Brief.Numbered)
            {
                Tag tag; var number = Motion.Number(packet, at); var now = Brief.Read(packet, at + 2);
                if (!mKnown.Find(by, number, out tag)) mKnown.Later(by, number, head.Time, now); else Moved(by, tag, now, head.Time, before, true);
            }
        }
        // The host's Session passes the packet on by itself, as it does with positions today: Motion.From(packet, from) and into the queues of the others.
        // The same array goes to all of them and to the game's thread. Nobody changes it after that.

        // What has to arrive.
        public void Heard(int from, Tags said, double arrived)
        {
            if (said.Visit != mShip.Visit) return;
            var by = mShip.Me == 0 ? from : said.By;
            if (by == mShip.Me) return;
            for (var i = 0; i < said.Groups.Length; i++)
            {
                var tag = said.Groups[i];
                if (mShip.Me == 0) { tag.Turn = mShip.Turn(tag.Group); said.Groups[i] = tag; }   // the host's word about whose it is
                mBefore.Clear(); mKnown.Is(by, tag, mBefore);
                if (tag.Parts == 0) { /* gone, as in N2 */ continue; }
                Moved(by, tag, tag.Now, said.Time, mTime.Moves(by).Known, false);
                foreach (var early in mBefore) Moved(by, tag, early.Value, early.Key, mTime.Moves(by).Known, true);   // Course puts them in their order, and leaves out what is older than what it has
            }
            // Hosting: on to the others, with those groups that the host accepted.
        }

        // loose: from a packet that may get lost.
        void Moved(int by, Tag tag, Brief now, double time, double known, bool loose)
        {
            if (mShip.Me == 0 ? !mShip.Accept(by, tag.Group, time) : !mShip.Accept(tag.Group, by, tag.Turn)) { if (mShip.Me == 0) mSpeakers[by].Forget(tag.Group); return; }
            /* ... as in N2's Heard, from "Group group;" on, with now.Stance(tag, time, by) in the place of Travel.Stance(move, ...) */
        }

    // ---- What goes out. Every second physics step

        // One look: reads every body once, asks every speaker about it, and sends one packet to each player. eyes: where each player is shown here.
        public void Update(Posed me, Vec[] eyes)
        {
            var stamp = mFrames.At(Time.fixedTimeAsDouble);
            foreach (var group in mGroups.Values)
            {
                /* ... who moves it, as in N2 with N4's owners; whoever isn't told about it: Speaker.Forget ... */
                if (!mine && group.Body.IsSleeping() && AllQuiet(group)) continue;   // every speaker says Quiet(...)
                var state = Now(group, stamp);             // the only part that asks Unity, and the dear one: about 1.3 of 2 microseconds
                for (var to = 0; to < mSpeakers.Length; to++)
                    if (mSpeakers[to] != null) mSpeakers[to].Look(group.Name, state, group.Parts, mShip.Turn(group.Name), group.Reach, mine, mShip.Me == 0 ? Math.Max(0, state.At.Minus(eyes[to]).Size() - group.Reach) : 0);
            }
            var player = Players.Write(mPacket, Motion.Header, me);
            for (var to = 0; to < mSpeakers.Length; to++)
            {
                if (mSpeakers[to] == null) continue;
                Tags sure;
                while ((sure = mSpeakers[to].Certain(mShip.Visit, stamp, mShip.Me)) != null) mShip.SendTo(to, Msg.Tags, sure.ToBytes(), true);
                var length = mSpeakers[to].Fill(mPacket, player, mShip.Visit, stamp, mShip.Me);
                mShip.SendTo(to, Msg.Motion, mPacket, length);   // copies it into a packet from a small pool, which the writer gives back
            }
        }
        // A guest who is loading, or in another ship, gets the player only. Their own packets say which ship they are in (Motion.Short, 0: none). When that
        // becomes the host's, their speaker is cleared, and the next look tells them of every group, for certain: that is N2's Story, and there is no other one any
        // more. It is right also when they load the same ship once more, with nothing in their Known. For what guests move, the host fills in Known.All(guest), with the states that it has.
        // Msg.Where: a group that is here: Speaker.Forget, so that the next look says it again. One that isn't: Speaker.None.

    // Found (N2): on a joining player's PC, Shape is the last change that was made here when this group got other parts or another body, and stays until
    // that happens again. Now() sends group.Shape on every PC. With mShip.Made there, each cut that anybody makes would give new numbers to all that a guest holds.
        // Hosting with nobody else: no speaker, no look.
