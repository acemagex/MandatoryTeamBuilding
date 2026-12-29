// No game code here, and no clock. docs/design/netcode/n4-owners.md has the reasons.
//
// Who moves which group of parts. Every player only says how they grip which part. The host works out from that who moves the
// group that the part is in, and tells everyone. A player doesn't wait for that: they know the rule, and begin at once.
using System;
using System.Collections.Generic;
using System.IO;

namespace ShipCoop
{
    // How a player has a part. More is stronger.
    public enum Grasp : byte { None, Bumped, Thrown, Tether, Rope, Hands }

    // What the host has said about one group.
    public struct Owner
    {
        public const int Size = 15;

        public ulong Group;
        public int Turn;                                   // counts up over all groups together, each time that one goes to somebody else
        public byte By;                                    // the player whose PC moves it. 0 hosts
        public ushort Grips;                               // how each player has it, as the host knows it: four bits each

        public Grasp Of(int player) { return Owning.Of(Grips, player); }
    }

    public static class Owning
    {
        public const int Host = 0;

        public static Grasp Of(ushort grips, int player) { return (Grasp)((grips >> (player * 4)) & 15); }
        public static ushort With(ushort grips, int player, Grasp how) { return (ushort)((grips & ~(15 << (player * 4))) | ((int)how << (player * 4))); }

        // Hands and the grapple count the same. What is only thrown or bumped into gives way to everything.
        public static int Rank(Grasp how) { return how >= Grasp.Rope ? 3 : how == Grasp.Tether ? 2 : how == Grasp.None ? 0 : 1; }

        // Whose PC should move it. by: whose does now. shared: two or more pull at it with the same right, so the host moves it and adds that up.
        public static int Decide(ushort grips, int by, out bool shared)
        {
            int top = 0, count = 0, first = Host; var has = false;
            for (var player = 0; player < Session.MaxPlayers; player++)
            {
                var rank = Rank(Of(grips, player));
                if (rank == 0 || rank < top) continue;
                if (rank > top) { top = rank; count = 0; has = false; first = player; }
                count++; has |= player == by;
            }
            shared = count > 1 && top > 1;
            return top == 0 || shared ? Host : has ? by : first;
        }

        // Whether this player has it as well as anyone, and not only for a moment.
        public static bool Pulls(ushort grips, int player)
        {
            var mine = Rank(Of(grips, player));
            for (var other = 0; other < Session.MaxPlayers; other++) if (Rank(Of(grips, other)) > mine) return false;
            return mine > 1;
        }

        // Where an impact between two groups counts: with the guest who moves one of them, or else at the host.
        public static int Counts(int a, int b) { return a == Host ? b : b == Host ? a : Math.Min(a, b); }
    }

    // Hosting: decides.
    public sealed class Judge
    {
        public const double Settle = 0.5;                  // seconds that the host goes on after two pulled and one let go: they may take it again
        public const double Throw = 1;                     // seconds that a throw has before a tether takes over again

        sealed class Group { public Owner Said; public bool Shared; public double Since = double.MinValue, Alone = double.MinValue, Let = double.MinValue; public ushort Now; public int Seen, Before; }

        readonly Dictionary<ulong, Grasp>[] mParts = new Dictionary<ulong, Grasp>[Session.MaxPlayers];
        readonly bool[] mAway = new bool[Session.MaxPlayers];
        readonly Dictionary<ulong, Group> mGroups = new Dictionary<ulong, Group>();   // kept for the visit: a forgotten turn would begin at 0 again
        int mTurn, mLook;
        public int Changes, Shares;                        // for the log

        public Judge() { for (var i = 0; i < mParts.Length; i++) mParts[i] = new Dictionary<ulong, Grasp>(); }

        public void Said(int player, ulong part, Grasp how) { if (how == Grasp.None) mParts[player].Remove(part); else mParts[player][part] = how; }
        public void Left(int player) { mParts[player].Clear(); mAway[player] = false; }
        public void Away(int player, bool away) { mAway[player] = away; }   // nothing was heard of them for two seconds. What they hold is theirs again when they are back
        public int By(ulong group) { Group g; return mGroups.TryGetValue(group, out g) ? g.Said.By : Owning.Host; }
        public int Turn(ulong group) { Group g; return mGroups.TryGetValue(group, out g) ? g.Said.Turn : 0; }
        public double Since(ulong group) { Group g; return mGroups.TryGetValue(group, out g) ? g.Since : double.MinValue; }
        public ushort Grips(ulong group) { Group g; return mGroups.TryGetValue(group, out g) ? g.Said.Grips : (ushort)0; }

        // Two or more pull at it with the same right, or did until a moment ago. Then the host adds up what is pulled, but only by
        // those who have that right: a tether doesn't pull at what somebody has in their hands.
        public bool Shared(ulong group, double now) { Group g; return mGroups.TryGetValue(group, out g) && g.Said.By == Owning.Host && (g.Shared || now - g.Alone < Settle); }
        public bool Pulls(int player, ulong group) { Group g; return mGroups.TryGetValue(group, out g) && Owning.Pulls(g.Said.Grips, player); }
        public bool Had(int player, ulong group, double now) { Group g; return mGroups.TryGetValue(group, out g) && g.Before == player && now - g.Since < 1; }   // until less than a second ago
        public void Clear() { foreach (var parts in mParts) parts.Clear(); Array.Clear(mAway, 0, mAway.Length); mGroups.Clear(); mTurn = 0; }

        // For somebody who joins: all that isn't as it was at the start.
        public IEnumerable<Owner> Story() { foreach (var g in mGroups.Values) if (g.Said.Turn > 0 || g.Said.Grips != 0) yield return g.Said; }

        // Often, and after every message about grips. groupOf: the group that this part is in here, by its name. 0: it is gone, or
        // fixed. As that is asked every time, a cut needs nothing: what is still joined to the part in someone's hands stays theirs.
        // news: what has to be told to everyone.
        public void Look(Func<ulong, ulong> groupOf, double now, List<Owner> news)
        {
            mLook++;
            for (var player = 0; player < mParts.Length; player++)
            {
                if (mAway[player]) continue;
                foreach (var grip in mParts[player])
                {
                    var name = groupOf(grip.Key);
                    if (name == 0) continue;
                    Group g;
                    if (!mGroups.TryGetValue(name, out g)) mGroups[name] = g = new Group { Said = new Owner { Group = name } };
                    if (g.Seen != mLook) { g.Seen = mLook; g.Now = 0; }
                    if (grip.Value > Owning.Of(g.Now, player)) g.Now = Owning.With(g.Now, player, grip.Value);
                }
            }
            foreach (var g in mGroups.Values)
            {
                if (g.Seen != mLook) { g.Now = 0; if (g.Said.Grips == 0 && g.Said.By == Owning.Host) continue; }
                Look(g, now, news);
            }
        }

        void Look(Group g, double now, List<Owner> news)
        {
            bool shared; var was = g.Said.By; var by = Owning.Decide(g.Now, was, out shared);
            var top = Math.Max(Owning.Rank(Owning.Of(g.Now, by)), shared ? 2 : 0);
            if (Owning.Rank(g.Said.Of(was)) > 1 && Owning.Of(g.Now, was) == Grasp.Thrown) g.Let = now;
            if (g.Shared && !shared) g.Alone = now;
            if (!shared && now - g.Alone < Settle) by = Owning.Host;
            else if (by != was && top == 2 && Owning.Of(g.Now, was) == Grasp.Thrown && now - g.Let < Throw) by = was;

            if (by == was && g.Now == g.Said.Grips) { g.Shared = shared; return; }
            if (by != was) { g.Said.Turn = ++mTurn; g.Since = now; g.Before = was; Changes++; }
            if (shared && !g.Shared) Shares++;
            g.Said.By = (byte)by; g.Said.Grips = g.Now; g.Shared = shared;
            news.Add(g.Said);
        }
    }

    // Joining: what the host has said, and what that means for what this player grips right now.
    public sealed class Owned
    {
        readonly Dictionary<ulong, Owner> mSaid = new Dictionary<ulong, Owner>();
        public int Me;

        public void Said(Owner owner) { Owner had; if (!mSaid.TryGetValue(owner.Group, out had) || owner.Turn >= had.Turn) mSaid[owner.Group] = owner; }
        public Owner For(ulong group) { Owner owner; return mSaid.TryGetValue(group, out owner) ? owner : new Owner { Group = group }; }
        public void Clear() { mSaid.Clear(); }

        // Whose PC moves it. mine: the strongest grip that this player has on a part of it.
        // The host's word counts once it knows of this grip. Until then this player takes it that the host will decide by the rule.
        public int By(ulong group, Grasp mine)
        {
            var said = For(group);
            if (Owning.Rank(mine) > Owning.Rank(said.Of(Me))) { bool shared; return Owning.Decide(Owning.With(said.Grips, Me, mine), said.By, out shared); }
            return said.By == Me && mine == Grasp.None ? Owning.Host : said.By;
        }

        // Whether the host wants to know how this player pulls at it.
        public bool Pulls(ulong group, Grasp mine) { return By(group, mine) == Owning.Host && Owning.Pulls(Owning.With(For(group).Grips, Me, mine), Me); }

        // Whether news about how a group moves counts, that this player's PC moves by this turn. It isn't in the queue of what
        // has to arrive, so it may come before the host's word about it, or long after.
        public bool Accept(ulong group, int by, int turn)
        {
            var said = For(group);
            if (turn > said.Turn) { said.Turn = turn; said.By = (byte)by; mSaid[group] = said; }
            return turn == said.Turn && by == said.By;
        }
    }

    // What this player grips, and when it is over. The host has one as well.
    public sealed class Gripping
    {
        public const double Slow = 0.5, Quiet = 1, Longest = 10;   // m/s, seconds, seconds: something thrown goes back when it was slower than this, and touched nothing, for this long; or after ten seconds
        public const int MostBumped = 8;

        struct Mine { public Grasp How, Told; public double Since, Busy; public int Seen; }

        readonly Dictionary<ulong, Mine> mMine = new Dictionary<ulong, Mine>();
        readonly List<ulong> mKeys = new List<ulong>();
        int mLook;

        public int Count { get { return mMine.Count; } }
        public Grasp On(ulong part) { Mine mine; return mMine.TryGetValue(part, out mine) ? mine.How : Grasp.None; }
        public void Parts(List<ulong> all) { all.Clear(); all.AddRange(mMine.Keys); }
        public void Clear() { mMine.Clear(); }

        // In every frame: Begin, Has for everything in hand, on the grapple or on a tether, and then End.
        public void Begin() { mLook++; }

        public void Has(ulong part, Grasp how)
        {
            Mine mine;
            mMine.TryGetValue(part, out mine);
            if (mine.Seen == mLook && mine.How >= how) return;   // both in hand and on a tether
            mine.How = how; mine.Seen = mLook;
            mMine[part] = mine;
        }

        // Pushed off, or bumped into: from now on it is this player's for a moment, unless they have it already.
        public bool Loose(ulong part, Grasp how, double now)
        {
            Mine mine;
            if (mMine.TryGetValue(part, out mine) && mine.How > Grasp.Thrown) return true;
            if (how == Grasp.Bumped && mine.How == Grasp.None)
            {
                var bumped = 0;
                foreach (var other in mMine.Values) if (other.How == Grasp.Bumped) bumped++;
                if (bumped >= MostBumped) return false;
            }
            if (mine.How < how) { mine.How = how; mine.Since = now; }
            mine.Busy = now;
            mMine[part] = mine;
            return true;
        }

        // Something hit it.
        public void Touched(ulong part, double now) { Mine mine; if (mMine.TryGetValue(part, out mine)) { mine.Busy = now; mMine[part] = mine; } }

        // moves: whether this PC moves the group that this part is in. speed: of its middle; less than 0 when it is gone or fixed.
        // news: what the host has to be told. For what is over, the last state of the group has to be sent before that.
        public void End(double now, Func<ulong, bool> moves, Func<ulong, double> speed, List<KeyValuePair<ulong, Grasp>> news)
        {
            mKeys.Clear(); mKeys.AddRange(mMine.Keys);
            foreach (var part in mKeys)
            {
                var mine = mMine[part];
                if (mine.How > Grasp.Thrown && mine.Seen != mLook)
                {
                    if (moves(part)) { mine.How = Grasp.Thrown; mine.Since = mine.Busy = now; }   // let go: it stays with this player for now
                    else mine.How = Grasp.None;             // somebody else moves it, so there is nothing to keep
                }
                if (mine.How == Grasp.Thrown || mine.How == Grasp.Bumped)
                {
                    var fast = speed(part);
                    if (fast >= Slow) mine.Busy = now;
                    if (fast < 0 || now - mine.Busy >= Quiet || now - mine.Since >= Longest || !moves(part)) mine.How = Grasp.None;
                }
                if (mine.How != mine.Told) { news.Add(new KeyValuePair<ulong, Grasp>(part, mine.How)); mine.Told = mine.How; }
                if (mine.How == Grasp.None) mMine.Remove(part); else mMine[part] = mine;
            }
        }
    }

    // ---- The messages. All of them have to arrive, in order

    // From a joining player: how they grip things from now on.
    public sealed class Gripped
    {
        public int Visit;
        public const int Most = 200;                       // in one message, as the number of them is one byte
        public ushort Took;                                // the last Shove that they have made
        public KeyValuePair<ulong, Grasp>[] Parts = new KeyValuePair<ulong, Grasp>[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Took); w.Write((byte)Parts.Length); foreach (var p in Parts) { w.Write(p.Key); w.Write((byte)p.Value); } }); }

        // Whoever is pushed into a cloud of debris can touch hundreds at once.
        public static IEnumerable<Gripped> Of(int visit, ushort took, List<KeyValuePair<ulong, Grasp>> parts)
        {
            for (var at = 0; at < parts.Count; at += Most) yield return new Gripped { Visit = visit, Took = took, Parts = parts.GetRange(at, Math.Min(Most, parts.Count - at)).ToArray() };
        }

        public static Gripped From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var said = new Gripped { Visit = r.ReadInt32(), Took = r.ReadUInt16(), Parts = new KeyValuePair<ulong, Grasp>[r.ReadByte()] };
                for (var i = 0; i < said.Parts.Length; i++) { said.Parts[i] = new KeyValuePair<ulong, Grasp>(r.ReadUInt64(), (Grasp)r.ReadByte()); if (said.Parts[i].Value > Grasp.Hands) throw new InvalidDataException("Bad grip"); }
                return said;
            });
        }
    }

    // From the host, to everyone.
    public sealed class Owners
    {
        public int Visit;
        public Owner[] Groups = new Owner[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write((byte)Groups.Length); foreach (var g in Groups) { w.Write(g.Group); w.Write(g.Turn); w.Write(g.By); w.Write(g.Grips); } }); }

        public static Owners From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var said = new Owners { Visit = r.ReadInt32(), Groups = new Owner[r.ReadByte()] };
                for (var i = 0; i < said.Groups.Length; i++)
                {
                    said.Groups[i] = new Owner { Group = r.ReadUInt64(), Turn = r.ReadInt32(), By = r.ReadByte(), Grips = r.ReadUInt16() };
                    if (said.Groups[i].By >= Session.MaxPlayers) throw new InvalidDataException("Bad owner");
                }
                return said;
            });
        }
    }

    // One push of a group that another PC moves: to that PC, over the host. A throw, or an explosion. The numbers are what the game's own call gets.
    public struct Shove
    {
        public int Visit;
        public ushort Number;                              // counts up for each player it goes to. From a joining player: 0
        public ulong Part;
        public bool Blast;
        public Vec At;                                     // a throw: seen from the part. An explosion: a place in the bay
        public Vec Way; public byte Mode;                  // a throw: the force, and Unity's ForceMode
        public float Force, Reach;                         // an explosion

        public byte[] ToBytes() { var s = this; return Wire.Write(w => { w.Write(s.Visit); w.Write(s.Number); w.Write(s.Part); w.Write(s.Blast); s.At.Write(w); s.Way.Write(w); w.Write(s.Mode); w.Write(s.Force); w.Write(s.Reach); }); }

        public static Shove From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var s = new Shove { Visit = r.ReadInt32(), Number = r.ReadUInt16(), Part = r.ReadUInt64(), Blast = r.ReadBoolean(), At = Vec.Read(r), Way = Vec.Read(r), Mode = r.ReadByte(), Force = r.ReadSingle(), Reach = r.ReadSingle() };
                if (!(Math.Abs(s.Force) < 1e9f) || !Vec.Sane(s.Reach) || s.Mode > 5) throw new InvalidDataException("Bad push");
                return s;
            });
        }
    }

    // Hosting: pushes on their way to somebody. When the group goes to someone else before they have made one, it isn't lost.
    public sealed class Shoves
    {
        public const double Keep = 2;                      // seconds

        struct Sent { public Shove What; public int To; public double At; }

        readonly List<Sent> mSent = new List<Sent>();
        readonly ushort[] mNumber = new ushort[Session.MaxPlayers], mTook = new ushort[Session.MaxPlayers];

        public Shove Send(int to, Shove what, double now)
        {
            mSent.RemoveAll(s => now - s.At > Keep);
            what.Number = ++mNumber[to];
            mSent.Add(new Sent { What = what, To = to, At = now });
            return what;
        }

        // A loose message may be overtaken, so only a later one counts. And none that wasn't sent: that is from before they left, or loaded the ship again.
        public void Took(int player, ushort number)
        {
            if ((short)(ushort)(number - mTook[player]) > 0 && (short)(ushort)(mNumber[player] - number) >= 0) mTook[player] = number;
        }

        // The group that these parts are in no longer belongs to this player.
        public void Missed(int player, Func<ulong, bool> inIt, List<Shove> missed)
        {
            for (var i = 0; i < mSent.Count;)
            {
                var s = mSent[i];
                if (s.To != player || !inIt(s.What.Part)) { i++; continue; }
                if ((short)(ushort)(s.What.Number - mTook[player]) > 0) missed.Add(s.What);
                mSent.RemoveAt(i);
            }
        }

        public void Left(int player) { mNumber[player] = mTook[player] = 0; mSent.RemoveAll(s => s.To == player); }
    }

    // From the PC where it counts, to the host: two parts hit each other. Whatever breaks from that, the host decides, as always.
    public struct Knock
    {
        public int Visit;
        public ulong A, B;
        public Vec At, Normal;                             // seen from A
        public float Speed;

        public byte[] ToBytes() { var k = this; return Wire.Write(w => { w.Write(k.Visit); w.Write(k.A); w.Write(k.B); k.At.Write(w); k.Normal.Write(w); w.Write(k.Speed); }); }

        public static Knock From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var k = new Knock { Visit = r.ReadInt32(), A = r.ReadUInt64(), B = r.ReadUInt64(), At = Vec.Read(r), Normal = Vec.Read(r), Speed = r.ReadSingle() };
                if (!(k.Speed >= 0 && k.Speed < 1000)) throw new InvalidDataException("Bad knock");
                return k;
            });
        }
    }
}
