// The ships on the host's job board, whole, so that every guest's game can show them on its own cards (src\ShipBoard.cs).
// The names for votes are in Crew (ReadyUp.cs), which goes out all the time; this only when the list has changed, and to whoever joins.
// No game code here, so it can be tested on its own.
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public enum Listed : byte
    {
        Usual,
        New,     // of the rank the host has just reached
        Lower,   // with less danger than the others
        InBay    // the one the host is working on
    }

    public sealed class BoardShip
    {
        public int Key;                       // never 0; the same as its Offer's
        public Listed As;
        public byte[] Layout = new byte[0];   // as the game keeps a ship that isn't built yet (Game.WriteLayout): about 7 kB, then zipped. Only the one in the bay can be without
    }

    public sealed class HostBoard
    {
        public const int Most = Offer.Most + 1, MaxShip = 256 * 1024, MaxRank = 1000;   // all together stay under Wire.MaxFrame
        public bool Career;                   // the host is in one, so nobody else claims a ship (Claims), also while there is no board
        public bool There;                    // false: there are no ships of the host's to show, so everyone sees their own board
        public int Rank;                      // the host's, for the heading of a new ship
        public BoardShip[] Ships = new BoardShip[0];   // in the order of the host's board

        // A ship with the same key is the same ship.
        public bool Same(HostBoard other) => Career == other.Career && There == other.There && Rank == other.Rank && Ships.Select(s => s.Key).SequenceEqual(other.Ships.Select(s => s.Key)) && Ships.Select(s => s.As).SequenceEqual(other.Ships.Select(s => s.As));

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Career); w.Write(There); w.Write(Rank); w.Write((byte)Ships.Length);
                foreach (var ship in Ships) { w.Write(ship.Key); w.Write((byte)ship.As); w.Write(ship.Layout.Length); w.Write(ship.Layout); }
            });
        }

        public static HostBoard From(byte[] body)
        {
            var board = Wire.Parse(body, r =>
            {
                var b = new HostBoard { Career = r.ReadBoolean(), There = r.ReadBoolean(), Rank = r.ReadInt32() };
                var count = r.ReadByte();
                if (count > Most) throw new InvalidDataException("Too many ships");
                b.Ships = new BoardShip[count];
                for (var i = 0; i < count; i++)
                {
                    var ship = b.Ships[i] = new BoardShip { Key = r.ReadInt32(), As = (Listed)r.ReadByte() };
                    var length = r.ReadInt32();
                    if (length < 0 || length > MaxShip || length > body.Length) throw new InvalidDataException("Bad layout length");
                    ship.Layout = r.ReadBytes(length);
                    if (ship.Layout.Length != length) throw new InvalidDataException("Half a ship");
                }
                return b;
            });
            if (board.Rank < 0 || board.Rank > MaxRank) throw new InvalidDataException("Bad rank");
            if (board.There && !board.Career) throw new InvalidDataException("A board without a career");
            if (!board.There && board.Ships.Length > 0) throw new InvalidDataException("Ships without a board");
            if (board.Ships.Any(s => s.Key == 0 || s.As > Listed.InBay || (s.Layout.Length == 0 && s.As != Listed.InBay))) throw new InvalidDataException("Bad ship");
            if (board.Ships.Select(s => s.Key).Distinct().Count() != board.Ships.Length || board.Ships.Count(s => s.As == Listed.InBay) > 1) throw new InvalidDataException("The same ship twice");
            return board;
        }
    }

    public enum Claim : byte { Free, OnItsWay, HostChooses }

    // Whether a guest may claim a ship of their own career on their job board. Never while the host is in a career, whatever is on the
    // board, and not before it is known either. Only leaving the session gives it back.
    public static class Claims
    {
        // joined: they have been with the host. inHab: the host is in the Hab. ship: whether the ship that is shared is of a career, null
        // when there is none. It may be of an earlier session, so the host's word comes first. said: that word, their last board; null when
        // there is none to go by. coming: a board of theirs can be shown here.
        public static Claim For(bool joined, bool inHab, bool? ship, HostBoard said, bool coming)
        {
            if (!joined) return Claim.Free;
            if (!inHab && !(said != null ? said.Career : ship != false)) return Claim.Free;
            return coming && (said == null || said.There) ? Claim.OnItsWay : Claim.HostChooses;
        }
    }
}
