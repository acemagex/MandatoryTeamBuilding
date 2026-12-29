// Ready-up before a shift (decision 0007): who is ready, votes for the next ship, and the countdown. The host decides; votes are advice.
// No game code here, so it can be tested on its own. The Hab's side of it is in HabCrew.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // A ship on the host's job board, by its name: for the crew display. The ships themselves are in HostBoard.cs.
    public sealed class Offer
    {
        public const int Most = 24, MaxText = 60;
        public int Key;   // never 0; the same for as long as the ship is on the board
        public string Name = "", Kind = "";
        public float Value;
        public bool Same(Offer o) { return Key == o.Key && Name == o.Name && Kind == o.Kind && Value == o.Value; }
    }

    // To the host: whether this player is ready, and which ship they'd like. Round: the host's stay in the Hab that it is about.
    // Away: they aren't in the Hab yet, but still on the end screen of the last shift. Call: a scene of the story holds them in their Hab, and
    // until it is over the game shows them neither START SHIFT nor the job board.
    public sealed class Sign
    {
        public int Round, Vote;   // Vote: an offer's key, or 0
        public bool Ready, Away, Call;
        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Round); w.Write(Ready); w.Write(Away); w.Write(Call); w.Write(Vote); }); }
        public static Sign From(byte[] body) { return Wire.Parse(body, r => new Sign { Round = r.ReadInt32(), Ready = r.ReadBoolean(), Away = r.ReadBoolean(), Call = r.ReadBoolean(), Vote = r.ReadInt32() }); }
    }

    // To everyone: how the host has it. Sent when something changes, and now and then for whoever has just joined.
    public sealed class Crew
    {
        public const float Longest = 60;
        public int Round;         // 0: the host isn't in the Hab, so there is nothing to be ready for
        public float Left = -1;   // seconds until the shift starts, or -1
        public bool Auto;         // the countdown began by itself, as everyone was ready
        public string Ship = "";  // what the next shift is on; empty while the host has nothing chosen
        public int[] Ready = new int[0];
        public int[] Away = new int[0];   // still on the end screen of the last shift
        public int[] Calls = new int[0];  // held by a scene of the story. The host can be one of them
        public Dictionary<int, int> Votes = new Dictionary<int, int>();   // player, offer
        public Offer[] Offers = new Offer[0];

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Round); w.Write(Left); w.Write(Auto); w.Write(Wire.Text(Ship, Offer.MaxText));
                foreach (var list in new[] { Ready, Away, Calls }) { w.Write((byte)list.Length); foreach (var id in list) w.Write((byte)id); }
                w.Write((byte)Votes.Count); foreach (var v in Votes.OrderBy(v => v.Key)) { w.Write((byte)v.Key); w.Write(v.Value); }
                w.Write((byte)Offers.Length);
                foreach (var o in Offers) { w.Write(o.Key); w.Write(Wire.Text(o.Name, Offer.MaxText)); w.Write(Wire.Text(o.Kind, Offer.MaxText)); w.Write(o.Value); }
            });
        }

        public static Crew From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var c = new Crew { Round = r.ReadInt32(), Left = r.ReadSingle(), Auto = r.ReadBoolean(), Ship = Wire.Text(r.ReadString(), Offer.MaxText) };
                if (!(c.Left == -1 || (c.Left >= 0 && c.Left <= Longest))) throw new InvalidDataException("Bad countdown");
                c.Ready = Players(r); c.Away = Players(r); c.Calls = Players(r);
                var offers = new Dictionary<int, int>();
                for (var n = Count(r, Session.MaxPlayers); n > 0; n--)
                {
                    var player = Player(r);
                    if (offers.ContainsKey(player)) throw new InvalidDataException("Voted twice");
                    offers[player] = r.ReadInt32();
                }
                c.Votes = offers;
                c.Offers = new Offer[Count(r, Offer.Most)];
                for (var i = 0; i < c.Offers.Length; i++)
                {
                    var o = c.Offers[i] = new Offer { Key = r.ReadInt32(), Name = Wire.Text(r.ReadString(), Offer.MaxText), Kind = Wire.Text(r.ReadString(), Offer.MaxText), Value = r.ReadSingle() };
                    if (o.Key == 0 || !(o.Value >= 0 && o.Value < 1e12f)) throw new InvalidDataException("Bad offer");
                }
                return c;
            });
        }

        static int[] Players(BinaryReader r)
        {
            var all = new int[Count(r, Session.MaxPlayers)];
            for (var i = 0; i < all.Length; i++) all[i] = Player(r);
            if (all.Distinct().Count() != all.Length) throw new InvalidDataException("The same player twice");
            return all;
        }
        static int Count(BinaryReader r, int most) { var n = r.ReadByte(); if (n > most) throw new InvalidDataException("Too many"); return n; }
        static int Player(BinaryReader r) { var id = r.ReadByte(); if (id >= Session.MaxPlayers) throw new InvalidDataException("Bad player number"); return id; }
    }

    // The host's side: when a countdown begins, stops and is over.
    public sealed class ReadyUp
    {
        public const double Seconds = 10, Soon = 3;   // Soon: once everyone is ready
        readonly HashSet<int> mReady = new HashSet<int>(), mAway = new HashSet<int>(), mCalls = new HashSet<int>();
        readonly Dictionary<int, int> mVotes = new Dictionary<int, int>();
        int[] mPlayers = { 0 };
        double mEnds = -1;
        bool mDone;   // the shift was started from this stay in the Hab

        public int Round { get; private set; }
        public bool Counting { get { return mEnds >= 0; } }
        public bool Auto { get; private set; }
        public int[] Ready { get { return mReady.OrderBy(i => i).ToArray(); } }
        public bool Asking { get; private set; }   // the host pressed Start while someone can't get ready yet: start anyway?
        public bool Holds { get; private set; }    // the host has confirmed something on the job board, such as another ship, and it waits for the end of the countdown
        public int[] Away { get { return mPlayers.Where(i => mAway.Contains(i)).ToArray(); } }   // who isn't in the Hab yet
        public int[] Calls { get { return mPlayers.Where(i => mCalls.Contains(i)).ToArray(); } }   // who is held by a scene of the story, the host too
        public int[] Held { get { return mPlayers.Where(i => i != 0 && (mAway.Contains(i) || mCalls.Contains(i))).ToArray(); } }   // whom the host is asked about before a start: they can't get ready now
        public int[] Waiting { get { return mPlayers.Where(i => !mReady.Contains(i)).ToArray(); } }   // who isn't ready
        bool All { get { return mPlayers.Length > 1 && Waiting.Length == 0; } }
        public Dictionary<int, int> Votes { get { return new Dictionary<int, int>(mVotes); } }
        public double Left(double now) { return Counting ? Math.Max(0, mEnds - now) : -1; }

        // The host has come into the Hab, or has left it (0).
        public void Begin(int round) { Round = round; mReady.Clear(); mAway.Clear(); mCalls.Clear(); mVotes.Clear(); mDone = Holds = false; Stop(); }

        // Nobody else is connected. It is still the same stay in the Hab, so whoever comes back can say it again. True: that stopped a countdown or the question,
        // or let go of what the host had chosen.
        public bool Alone()
        {
            var was = Counting || Asking || Holds;
            if (was) Cancel();
            foreach (var gone in mPlayers) if (gone != 0) Forget(gone);
            mPlayers = new[] { 0 };
            return was;
        }

        // Someone's connection is gone. Whoever comes back says it again.
        public void Forget(int player) { mReady.Remove(player); mAway.Remove(player); mCalls.Remove(player); mVotes.Remove(player); }

        public void Set(int player, bool ready) { if (ready) mReady.Add(player); else { mReady.Remove(player); if (player == 0) Holds = false; } }

        // What the host confirmed on the job board, for as long as they are ready, whatever the others do meanwhile. The two always go together: otherwise the others
        // would get ready for another ship than the one that starts.
        public void Hold() { mReady.Add(0); Holds = true; }

        // What a guest says. What they said about an earlier stay in the Hab doesn't count.
        public void Take(int player, Sign sign)
        {
            if (Round == 0 || sign.Round != Round || !mPlayers.Contains(player)) return;
            Set(player, sign.Ready && !sign.Away && !sign.Call);
            if (sign.Away) mAway.Add(player); else mAway.Remove(player);
            InCall(player, sign.Call);
            Vote(player, sign.Vote);
        }

        public void InCall(int player, bool on) { if (on) mCalls.Add(player); else mCalls.Remove(player); }

        public void Vote(int player, int offer) { if (offer != 0) mVotes[player] = offer; else mVotes.Remove(player); }

        // The host pressed Start: it counts down whether the others are ready or not. While someone can't get ready yet the host is asked
        // first; pressing again is a yes.
        public void Press(double now)
        {
            mReady.Add(0); mDone = false;
            if (!Counting && !Asking && Held.Length > 0) { Asking = true; return; }
            Asking = false;
            if (!Counting) mEnds = now + (All ? Soon : Seconds);
            Auto = false;
        }

        // The host stops it. They aren't ready then, or it would begin again by itself.
        public void Cancel() { Set(0, false); mDone = false; Stop(); }

        void Stop() { mEnds = -1; Auto = Asking = false; }

        // True once, when the shift is to start. ship: there is one to start with. busy: the host's Hab can't start it this moment.
        public bool Update(double now, IEnumerable<int> others, bool ship, bool busy = false)
        {
            mPlayers = new[] { 0 }.Concat(others).ToArray();
            foreach (var gone in mReady.Concat(mAway).Concat(mCalls).Concat(mVotes.Keys).Except(mPlayers).ToArray()) Forget(gone);   // their number may be given to someone else
            if (Round == 0) return false;
            var all = ship && All;
            if (Counting && Auto && !all && mPlayers.Length > 1) Stop();
            if ((Counting || Asking) && !ship) Stop();
            if (Asking && Held.Length == 0) Press(now);   // nobody is held any more, so there is nothing left to ask
            if (!Counting && all && !busy && !mDone) { mEnds = now + Soon; Auto = true; }
            if (Counting && all) mEnds = Math.Min(mEnds, now + Soon);   // nobody is left to wait for
            if (!Counting || now < mEnds || busy) return false;
            Stop(); mDone = true;
            return true;
        }
    }
}
