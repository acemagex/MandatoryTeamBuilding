// What the ship knows about who holds what. The rules are in src\Core\Owners.cs, the game's hands and ropes in Holding.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Sharing : Holding.IShip
    {
        public readonly Holding Hold;
        public readonly Impacts Impacts;
        public static Rigidbody TestHold;                  // for tests: counts as in hand
        public Action Shared = () => { };                  // this player and another one have begun to pull at the same part
        bool mBoth;

        // Hosting: the groups that guests move, and the part that each of them names it after. That can be another one than here for a moment.
        readonly Dictionary<ulong, ulong> mNamed = new Dictionary<ulong, ulong>();
        readonly List<ulong> mEnded = new List<ulong>();

        // Every frame, once the groups are known.
        void LookAtHands()
        {
            Hold.Update(); Impacts.Alone(false);
            var both = Hold.Both;
            if (both && !mBoth) Shared();
            mBoth = both;
            if (Follows || mNamed.Count == 0) return;
            mEnded.Clear();
            foreach (var named in mNamed) { var group = GroupOf(named.Key); if (group == null || group.Name != named.Key || Hold.By(named.Key) == Owning.Host) mEnded.Add(named.Key); }
            foreach (var group in mEnded) EndName(group);
        }

        void EndName(ulong group) { var name = mNamed[group]; mNamed.Remove(group); if (name != group) Moving.Gone(name); }

        // Hosting: a guest has gone, and what they moved is this PC's.
        public void Left(int player) { Hold.Left(player); Moving.TakeBack(); }

        // Hosting: whether this guest may move it. False: it goes on from where it is here, and everyone hears that from this PC.
        bool Movement.IShip.Accept(int player, Move move, double time)
        {
            if (move.Parts == 0) { foreach (var name in mNamed.Where(n => n.Value == move.Part && Hold.By(n.Key) == player).Select(n => n.Key).ToArray()) EndName(name); return false; }
            var group = GroupOf(move.Part);
            if (group == null || group.Body.isKinematic) return false;
            // They hold what it was before the last cut, and that may be the other piece. They will say so once they have made it.
            if (move.Shape < group.Shape && Time.realtimeSinceStartup - group.Since < 1) { Moving.Behind++; return false; }
            if (!Hold.Accept(player, group.Name, time)) return false;
            TouchGroup(move.Part, player);
            ulong was;
            if (mNamed.TryGetValue(group.Name, out was) && was != move.Part) Moving.Gone(was);
            mNamed[group.Name] = move.Part;
            return true;
        }

        bool Movement.IShip.Counts(int player, Move move) { return Hold.Accept(move.Part, player, move.Turn); }
        ulong Movement.IShip.Others(Group group) { ulong name; return Follows || Hold.By(group.Name) == Owning.Host ? 0 : mNamed.TryGetValue(group.Name, out name) ? name : group.Name; }
        bool Movement.IShip.Mine(Group group) { return Mine(group); }
        int Movement.IShip.Turn(ulong group) { return Hold.Turn(group); }
        ushort Movement.IShip.Took { get { return Hold.Took; } }
        void Movement.IShip.HasTaken(int player, ushort number) { Hold.HasTaken(player, number); }
        bool Movement.IShip.HangsOn(Rigidbody body) { return Hold.HangsOn(body); }

        // What this player has goes by the group's name here, and what others have by the host's.
        string Movement.IShip.Grips(Group group, ulong named)
        {
            var all = Enumerable.Range(0, Session.MaxPlayers).Select(p => new { Player = p, How = Hold.GripOf(Follows && p != Me ? named : group.Name, p) }).Where(g => g.How != Grasp.None).ToArray();
            return all.Length == 0 ? "nobody" : string.Join(", ", all.Select(g => "player " + g.Player + " (" + g.How.ToString().ToLowerInvariant() + ")"));
        }

        // This PC moves it because of what this player does. Hosting, also when several others pull at it: that is no free flight either.
        bool Mine(Group group) { return Hold.Mine(group.Name) && (Follows || Hold.Shared(group.Name) || Owning.Rank(Hold.GripOf(group.Name, 0)) > 1); }

        // ---- What Holding needs

        int Holding.IShip.Me { get { return Follows ? Me : Owning.Host; } }
        int Holding.IShip.Visit { get { return Log.Visit; } }
        ulong Holding.IShip.GroupOf(ulong part) { var group = GroupOf(part); return group == null || group.Body.isKinematic ? 0 : group.Name; }
        ulong Holding.IShip.GroupOf(Rigidbody body) { Group group; return body != null && !body.isKinematic && mGroups.TryGetValue(body, out group) ? group.Name : 0; }
        Rigidbody Holding.IShip.BodyOf(ulong group) { return BodyOf(group); }
        StructurePart Holding.IShip.Part(ulong name) { return Cutting.Find(name); }
        ulong Holding.IShip.NameOf(StructurePart part) { return Cutting.NameOf(part); }
        bool Holding.IShip.Here(int player) { return Movement.Moment - Coop.Times.Poses(player).Known < 2; }
        double Holding.IShip.Now { get { return Movement.Stamp; } }
        void Holding.IShip.Send(Msg type, byte[] body, bool certain) { (certain ? mSend : Loosely ?? mSend)(type, body); }
        void Holding.IShip.SendTo(int player, Shove shove) { Answer?.Invoke(player, Msg.Shove, shove.ToBytes(), When ?? Coop.Moment); }

        // ---- For the log and the tests

        // The player who has it, or -1. When several pull at it, the first of them.
        int HolderOf(Group group)
        {
            var by = Hold.By(group.Name); var best = -1; var rank = 0;
            if (by != Owning.Host) return by;
            for (var player = 0; player < Session.MaxPlayers; player++) { var how = Owning.Rank(Hold.GripOf(group.Name, player)); if (how > rank) { rank = how; best = player; } }
            return best;
        }

        public int Holder(ulong part) { var group = GroupOf(part); return group == null ? -1 : HolderOf(group); }

        // What someone holds, as far as this PC knows. What was only thrown doesn't count.
        public StructurePart HeldBy(int holder, HashSet<ulong> not = null)
        {
            var group = mGroups.Values.FirstOrDefault(g => (not == null || !not.Contains(g.Name)) && g.Body != null && g.Anchor != null && Owning.Rank(Hold.GripOf(g.Name, holder)) == 3);
            return group == null ? null : group.Anchor;
        }

        public ulong NameOf(Rigidbody body) { Group group; return body != null && mGroups.TryGetValue(body, out group) ? group.Name : 0; }
        public Rigidbody BodyOf(ulong part) { var group = GroupOf(part); return group == null ? null : group.Body; }
        // Also asked by the bodies while the player is alone, so without a session.
        public static bool InHand(Rigidbody body)
        {
            if (body == null) return false;
            foreach (var held in Holding.InHands()) if (ReferenceEquals(held, body)) return true;
            return false;
        }
        public ulong InHand() { Group group; foreach (var body in Holding.InHands()) if (!body.isKinematic && mGroups.TryGetValue(body, out group)) return group.Name; return 0; }
        public string Leftovers() { return mNamed.Count + " moved by guests, " + Hold.Pulling().Count() + " held by this player, " + Holding.InHands().Count() + " in hand"; }

        // What this player hangs on to, how it moves, and who says where it goes.
        public string Hands()
        {
            return string.Join("; ", Holding.InHands().Distinct().Select(b =>
            {
                Group group;
                var shared = mGroups.TryGetValue(b, out group); var by = shared ? Hold.By(group.Name) : 0;
                return b.name.Replace("(Clone)", "") + ", " + b.mass.ToString("F0") + " kg, " + b.velocity.magnitude.ToString("F1") + " m/s, spinning " + (b.angularVelocity.magnitude * Mathf.Rad2Deg).ToString("F0") + " degrees/s, " +
                    (b.isKinematic ? "fixed" : !shared ? "not shared" : Hold.Mine(group.Name) ? "moved by this player" : by == Owning.Host ? "moved by the host" : "moved by player " + by);
            }).ToArray());
        }
    }
}
