// The ship that this PC is in, from the moment the game begins to load it. Another load makes another one, so nothing of the
// last ship can be left over.
namespace ShipCoop
{
    public sealed class Ship
    {
        public readonly int Visit;       // its number. 0: a guest's own, which isn't shared
        public readonly bool Own;        // this player chose it, rather than following a host
        public bool Ready;               // everything in it is there
        public ShipParts Parts;          // how it was then. Null until then, and when they couldn't be read
        public ShipResult Result;        // joining: how that compares with the host's
        public bool SawLoading, SawSpawning;

        public Ship(int visit, bool own) { Visit = visit; Own = own; }
    }
}
