// Who earned what in a shift. The host keeps the ledger and tells everyone. No game code here, so it can be tested on its own.
//
// Everything that is salvaged keeps the value the game gives it. That value is split evenly between the players who are
// working at that moment, whoever did it. Who did it is only noted for the summary.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public enum Outcome : byte { Salvaged = 1, Destroyed = 2 }

    // From the host: parts that its game counted as salvaged or destroyed, before they disappear.
    public sealed class Salvaged
    {
        // Group: the part was in a piece of joined parts, which the game counts as one thing. All its parts are sent, in one message (up to Max).
        // By is the game's own number: barge, furnace, processor.
        public struct Item { public ulong Part; public bool Group; public Outcome How; public byte By; }

        public const int Max = 2000;
        public int Visit;
        public Item[] Items = new Item[0];

        // As few messages as it takes, without parting what belongs together (unless one piece alone is more than fits).
        public static IEnumerable<Salvaged> Split(int visit, IEnumerable<List<Item>> pieces)
        {
            var next = new List<Item>();
            foreach (var piece in pieces)
            {
                if (next.Count > 0 && next.Count + piece.Count > Max) { yield return new Salvaged { Visit = visit, Items = next.ToArray() }; next.Clear(); }
                next.AddRange(piece);
                while (next.Count > Max) { yield return new Salvaged { Visit = visit, Items = next.Take(Max).ToArray() }; next.RemoveRange(0, Max); }
            }
            if (next.Count > 0) yield return new Salvaged { Visit = visit, Items = next.ToArray() };
        }

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Items.Length); foreach (var i in Items) { w.Write(i.Part); w.Write(i.Group); w.Write((byte)i.How); w.Write(i.By); } }); }

        public static Salvaged From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var s = new Salvaged { Visit = r.ReadInt32() };
                var count = r.ReadInt32();
                if (count < 1 || count > Max || count != (body.Length - 8) / 11) throw new InvalidDataException("Bad salvage");
                s.Items = new Item[count];
                for (var i = 0; i < count; i++)
                {
                    s.Items[i] = new Item { Part = r.ReadUInt64(), Group = r.ReadBoolean(), How = (Outcome)r.ReadByte(), By = r.ReadByte() };
                    if (s.Items[i].Part == 0 || s.Items[i].How < Outcome.Salvaged || s.Items[i].How > Outcome.Destroyed || s.Items[i].By > 5) throw new InvalidDataException("Bad salvage");
                }
                return s;
            });
        }
    }

    // One player's part in a shift.
    public sealed class Share
    {
        public byte Player;
        public string Name = "";
        public bool Here;             // counted when something is split now
        public double Pay;            // their even share
        public double Team;           // the full value of everything salvaged while they were working, which decides their XP
        public double Salvaged, Destroyed;   // what they did themselves
        public int Deaths, Kills, Accidents;   // Accidents: deaths that no player caused
        public double OwnCost, KillCost;       // what they are charged for their own clones, and for those of players they killed
        public bool Left;                      // gone before the end, so nothing of this shift is charged
        public int Was = -1, Seen;    // only on the host: the last number they had, and when they last worked, in looks

        public Share Copy() { return (Share)MemberwiseClone(); }
    }

    // EndedBefore: only to whoever joins, of a shift from whose end the host has gone on already (LastEnd).
    public enum ShiftState : byte { Hab, Working, Ended, EndedBefore }

    // From the host, about once a second: the shift, its clock and everyone's part in it.
    public sealed class ShiftNews
    {
        public int Visit, Number;     // Number: which shift, to tell a new one from the same one said twice
        public ShiftState State;
        public bool Clock;            // the rest of the clock is only sent with this
        public int Flags;             // the game's own
        public float Start, Now, Longest;
        public float Salvaged, Destroyed;   // of the whole ship, in all its shifts
        public double OthersSalvaged, OthersDestroyed;   // nobody's doing, as far as the host knows
        public int Remains; public double RemainsPaid;   // how many bodies went into the furnace, and what they were worth together. That is in OthersSalvaged too
        public Share[] Players = new Share[0];

        public Share Of(int player) { return Players.FirstOrDefault(p => p.Player == player); }
        // A guest's own share. The host gives everybody a name of their own (PlayerNames). Should two be equal all the same, a share under
        // another number is never theirs, whatever its name. One without a number belongs to someone who dropped out: this player, or another
        // of that name, so of several the one with the least pay.
        // The number alone will do only for someone who is here, as numbers are given out again.
        public Share Mine(int number, string name)
        {
            return Players.FirstOrDefault(p => p.Player == number && p.Name == name)
                ?? Players.Where(p => p.Player == Workers.NoNumber && p.Name == name).OrderBy(p => p.Pay).FirstOrDefault()
                ?? Players.FirstOrDefault(p => p.Here && p.Player == number);
        }
        // Whoever was there at the end of the shift together with the player of this share, by number, and nobody when they weren't there
        // themselves. Every PC gets the same answer, as the host's end fixes who has left.
        public int[] With(Share mine)
        {
            if (mine == null || mine.Left) return new int[0];
            return Players.Where(p => p != mine && !p.Left && p.Player != Workers.NoNumber).Select(p => (int)p.Player).ToArray();
        }
        // The same player has joined again and got another number. Whoever had that one in here isn't it any more.
        public void Renumber(Share mine, int number)
        {
            foreach (var p in Players) if (p != mine && p.Player == number) p.Player = Workers.NoNumber;
            mine.Player = (byte)number;
        }
        public int Sharing { get { return Math.Max(1, Players.Count(p => p.Here)); } }
        public int Deaths { get { return Players.Sum(p => p.Deaths); } }
        public double Total { get { return Players.Sum(p => p.Salvaged) + OthersSalvaged; } }

        public ShiftNews As(ShiftState state) { var copy = (ShiftNews)MemberwiseClone(); copy.State = state; return copy; }

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write(Number); w.Write((byte)State); w.Write(Clock); w.Write(Flags); w.Write(Start); w.Write(Now); w.Write(Longest);
                w.Write(Salvaged); w.Write(Destroyed); w.Write(OthersSalvaged); w.Write(OthersDestroyed); w.Write((byte)Math.Min(255, Remains)); w.Write(RemainsPaid);
                w.Write((byte)Players.Length);
                foreach (var p in Players) { w.Write(p.Player); w.Write(p.Name); w.Write(p.Here); w.Write(p.Pay); w.Write(p.Team); w.Write(p.Salvaged); w.Write(p.Destroyed); w.Write(p.Deaths); w.Write(p.Kills); w.Write(p.Accidents); w.Write(p.OwnCost); w.Write(p.KillCost); w.Write(p.Left); }
            });
        }

        static bool Money(double v) { return v >= 0 && v < 1e12; }   // also false for NaN

        public static ShiftNews From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var s = new ShiftNews { Visit = r.ReadInt32(), Number = r.ReadInt32(), State = (ShiftState)r.ReadByte(), Clock = r.ReadBoolean(), Flags = r.ReadInt32(), Start = r.ReadSingle(), Now = r.ReadSingle(), Longest = r.ReadSingle(),
                    Salvaged = r.ReadSingle(), Destroyed = r.ReadSingle(), OthersSalvaged = r.ReadDouble(), OthersDestroyed = r.ReadDouble(), Remains = r.ReadByte(), RemainsPaid = r.ReadDouble() };
                var count = r.ReadByte();
                if (count > Ledger.Most || s.State > ShiftState.EndedBefore) throw new InvalidDataException("Bad shift");
                s.Players = new Share[count];
                for (var i = 0; i < count; i++)
                    s.Players[i] = new Share { Player = r.ReadByte(), Name = Wire.Text(r.ReadString(), Wire.MaxName), Here = r.ReadBoolean(), Pay = r.ReadDouble(), Team = r.ReadDouble(), Salvaged = r.ReadDouble(), Destroyed = r.ReadDouble(), Deaths = r.ReadInt32(), Kills = r.ReadInt32(), Accidents = r.ReadInt32(), OwnCost = r.ReadDouble(), KillCost = r.ReadDouble(), Left = r.ReadBoolean() };
                if (!Money(s.OthersSalvaged) || !Money(s.OthersDestroyed) || !Money(s.RemainsPaid) || !Money(s.Salvaged) || !Money(s.Destroyed) || !Money(s.Start) || !Money(s.Now) || !Money(s.Longest)) throw new InvalidDataException("Bad shift");
                if (s.Players.Any(p => !Money(p.Pay) || !Money(p.Team) || !Money(p.Salvaged) || !Money(p.Destroyed) || !Money(p.OwnCost) || !Money(p.KillCost) || !Died.Count(p.Deaths) || !Died.Count(p.Kills) || !Died.Count(p.Accidents))) throw new InvalidDataException("Bad share");
                return s;
            });
        }
    }

    // Hosting: the end of the last shift, for a guest whose connection only comes back once the host has gone on from it. Only the host's end
    // ends a guest's shift, so without this they would work on in one that nobody ends any more, and get no rank points for it.
    public sealed class LastEnd
    {
        ShiftNews mNews;

        // The first news of each end, as the others were paid by that one too. Later on those who have gone home don't count as working any more.
        public void Told(ShiftNews news)
        {
            if (news.State == ShiftState.Ended && (mNews == null || mNews.Visit != news.Visit || mNews.Number != news.Number)) mNews = news.As(ShiftState.EndedBefore);
        }

        // For someone who has just joined. Null when there is none in this ship, or while the host is still at that end: then all news says so.
        public ShiftNews For(int visit, ShiftState now) => mNews != null && mNews.Visit == visit && now != ShiftState.Ended ? mNews : null;

        // Joining: whether this ends the shift that this player is at work in. shift: the host's number of theirs, or -1 for one that no host's news
        // was about, for one of their own, and when they aren't at work. In all of those it is nothing to them: they were paid for the shift that
        // it is about, or never were in it.
        public static bool Ends(ShiftNews news, int shift) => news.State == ShiftState.EndedBefore && shift >= 0 && news.Number == shift;
    }

    // To the host: how often this player died and killed in this shift, and what a clone costs them. For the team end screen;
    // each player's own PC charges them. Odd numbers are made to fit instead of refused, as they aren't worth losing a player over.
    public sealed class Died
    {
        public const int Most = 10000;
        public const double Dearest = 1e7;   // Most of these still fit in the news to everyone
        public int Visit, Number;     // Number: the host's number of the shift
        public int Run;               // a new one each time this player's game starts counting from nothing
        public int Times, Excused, Kills;   // Excused: of Times, those that other players caused
        public int Late;              // players killed in an earlier shift whose clones go on this bill
        public double Price;          // of one clone

        public static bool Count(int v) { return v >= 0 && v <= Most; }

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Number); w.Write(Run); w.Write(Times); w.Write(Excused); w.Write(Kills); w.Write(Late); w.Write(Price); }); }
        public static Died From(byte[] body)
        {
            return Wire.Parse(body, r => new Died { Visit = r.ReadInt32(), Number = r.ReadInt32(), Run = r.ReadInt32(), Times = r.ReadInt32(), Excused = r.ReadInt32(), Kills = r.ReadInt32(), Late = r.ReadInt32(), Price = r.ReadDouble() }).Fit();
        }

        public Died Fit()
        {
            Times = Math.Max(0, Math.Min(Most, Times)); Excused = Math.Max(0, Math.Min(Times, Excused)); Kills = Math.Max(0, Math.Min(Most, Kills)); Late = Math.Max(0, Math.Min(Most, Late));
            Price = Price > 0 ? Math.Min(Dearest, Price) : 0;   // also for NaN
            return this;
        }
    }

    // Hosting: the other players who are working, by number while they are connected. By their name (PlayerNames) someone is known again who
    // lost the connection.
    public sealed class Workers
    {
        public const double Keep = 120;   // seconds that someone who isn't seen still counts as working
        public const int NoNumber = 255;  // of someone who isn't connected

        sealed class Worker { public int Player, Was; public string Name; public double Last; }
        readonly List<Worker> mWorkers = new List<Worker>();

        public void Clear() { mWorkers.Clear(); }

        // They are in the ship now.
        public void Saw(int player, string name, double now)
        {
            var who = mWorkers.FirstOrDefault(w => w.Player == player);
            if (who != null && who.Name != name) { who.Player = NoNumber; who = null; }   // somebody else has the number now
            if (who == null) who = mWorkers.Where(w => w.Player == NoNumber && w.Name == name).OrderBy(w => w.Was == player ? 0 : 1).FirstOrDefault();
            if (who == null) mWorkers.Add(who = new Worker { Name = name });
            who.Player = who.Was = player;
            who.Last = now;
        }

        public void Left(int player) { mWorkers.RemoveAll(w => w.Player == player && player != NoNumber); }
        public void Lost(int player) { foreach (var w in mWorkers) if (w.Player == player) w.Player = NoNumber; }
        public void Only(ICollection<int> connected) { foreach (var w in mWorkers) if (!connected.Contains(w.Player)) w.Player = NoNumber; }

        public KeyValuePair<int, string>[] Working(double now)
        {
            return mWorkers.Where(w => now - w.Last < Keep).Select(w => new KeyValuePair<int, string>(w.Player, w.Name)).ToArray();
        }
    }

    public sealed class Ledger
    {
        public const int Most = 16;   // everyone who worked in one shift, with those who left
        public readonly int Number;
        readonly List<Share> mPlayers = new List<Share>();
        readonly Dictionary<Share, List<Died>> mDied = new Dictionary<Share, List<Died>>();   // the latest of each run, the last run last
        double mOthersSalvaged, mOthersDestroyed, mRemainsPaid; int mRemains;
        int mLooks;

        public Ledger(int number) { Number = number; }

        // Their connection ended. Numbers are given out again, even before the next look at who is working, so the share lets go
        // of its number at once. From then on it is known by its name.
        public void Gone(int player) { foreach (var p in mPlayers) if (p.Player == player && player != 0) p.Player = Workers.NoNumber; }

        // Of several with the same name, the one who worked last: that is who lost the connection just now, rather than who left before.
        Share Find(Func<Share, bool> who) { return mPlayers.Where(p => !p.Here && who(p)).OrderByDescending(p => p.Seen).FirstOrDefault(); }

        // Who is working now. Someone who comes back under the same name carries on with what they had, unless that belongs to
        // another player of that name: one who is working too, or who is connected but not working now.
        public void Working(IEnumerable<KeyValuePair<int, string>> players, ICollection<int> connected = null)
        {
            mLooks++;
            foreach (var p in mPlayers) p.Here = false;
            if (connected != null) foreach (var p in mPlayers) if (p.Player != 0 && !connected.Contains(p.Player)) p.Player = Workers.NoNumber;
            var rest = new List<KeyValuePair<int, string>>();
            foreach (var player in players)
            {
                var share = Find(p => p.Player == player.Key && (p.Name == player.Value || player.Key == 0));   // 0: always the host, also when they only now have a name
                if (share == null) { rest.Add(player); continue; }
                share.Name = player.Value;
                Works(share, player.Key);
            }
            foreach (var player in rest)
            {
                var share = Find(p => p.Name == player.Value && (connected == null || p.Player == Workers.NoNumber));
                if (share == null) { if (mPlayers.Count >= Most) continue; mPlayers.Add(share = new Share { Name = player.Value }); }
                Works(share, player.Key);
            }
            // Someone who left may have had the number that another player has now.
            foreach (var p in mPlayers) if (!p.Here && mPlayers.Any(o => o.Here && o.Player == p.Player)) p.Player = Workers.NoNumber;
        }

        void Works(Share share, int player)
        {
            share.Player = (byte)player; share.Here = true; share.Seen = mLooks;
            if (player != Workers.NoNumber) share.Was = player;
        }

        // player: who did it, or -1 if nobody knows.
        public void Count(Outcome how, double value, int player)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || (value < 0 && how != Outcome.Destroyed)) return;
            // Or whoever had that number last, as what they cut loose may only come in after they have left.
            var who = player < 0 ? null : mPlayers.FirstOrDefault(p => p.Player == player) ?? mPlayers.Where(p => p.Was == player).OrderByDescending(p => p.Seen).FirstOrDefault();
            if (how == Outcome.Destroyed) { if (who != null) who.Destroyed = Math.Max(0, who.Destroyed + value); else mOthersDestroyed = Math.Max(0, mOthersDestroyed + value); return; }   // the game doesn't charge for it, so there is nothing to split
            if (who != null) who.Salvaged += value; else mOthersSalvaged += value;
            var here = mPlayers.Where(p => p.Here).ToArray();
            foreach (var p in here) { p.Pay += value / here.Length; p.Team += value; }
        }

        // A body has gone into the furnace. It is worth something, like anything else that nobody in particular salvaged.
        public void Burnt(double value) { if (!(value >= 0) || double.IsInfinity(value)) return; mRemains++; mRemainsPaid += value; Count(Outcome.Salvaged, value, -1); }
        public double RemainsPaid => mRemainsPaid;

        // Whether the shift in a host's last news is the one that this player is still in, when they go on without that host. over: the shift
        // whose end screen they were on last. atEnd: they are on one. leaving: they are leaving it this moment.
        public static bool GoesOn(ShiftNews news, int over, bool inHab, bool atEnd, bool leaving) => news != null && !inHab && !leaving && (atEnd || news.Number != over);

        // The first number in the ledger of someone who goes on with a host's ship: what they had by then, and what their own game counted
        // after that. The pay is their share and the XP the whole team's, so the two can't come from one value.
        public void TakeOver(Share mine, double since)
        {
            var me = mPlayers.FirstOrDefault(p => p.Player == 0);
            if (me == null) return;
            since = Math.Max(0, since);
            me.Pay += mine.Pay + since; me.Team += mine.Team + since; me.Salvaged += mine.Salvaged + since;
            mOthersSalvaged += Math.Max(0, mine.Team - mine.Salvaged);
        }

        // What a player's own PC says. Their game counts from nothing again after a restart, so the runs are added up. They are
        // charged for the last one only, as their game has forgotten the others.
        public void Report(int player, string name, Died said)
        {
            var who = mPlayers.FirstOrDefault(p => p.Here && p.Player == player && p.Name == name);
            if (who == null) return;
            said.Fit();
            List<Died> runs;
            if (!mDied.TryGetValue(who, out runs)) mDied[who] = runs = new List<Died>();
            var at = runs.FindIndex(d => d.Run == said.Run);
            if (at < 0) { if (runs.Count >= 16) return; at = runs.Count; runs.Add(said); }
            runs[at] = said;
            var last = runs[runs.Count - 1];
            who.Deaths = Math.Min(Died.Most, runs.Sum(d => d.Times)); who.Kills = Math.Min(Died.Most, runs.Sum(d => d.Kills)); who.Accidents = Math.Min(Died.Most, runs.Sum(d => d.Times - d.Excused));
            who.OwnCost = (last.Times - last.Excused) * last.Price; who.KillCost = (last.Kills + last.Late) * last.Price;
        }

        // Who is still there. connected: the numbers of the other players. The last call before the shift ends says who finished it.
        public void Finishing(ICollection<int> connected) { foreach (var p in mPlayers) p.Left = !p.Here || (p.Player != 0 && !connected.Contains(p.Player)); }

        static Share Told(Share share)
        {
            var told = share.Copy();
            if (told.Left) told.OwnCost = told.KillCost = 0;
            return told;
        }

        public ShiftNews News(int visit)
        {
            return new ShiftNews { Visit = visit, Number = Number, OthersSalvaged = mOthersSalvaged, OthersDestroyed = mOthersDestroyed, Remains = mRemains, RemainsPaid = mRemainsPaid,
                Players = mPlayers.Select(p => Told(p)).ToArray() };
        }
    }
}
