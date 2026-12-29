// Steam answers a question about a lobby seconds later. Meanwhile the player may have cancelled and asked something else, and the
// answer to the first one still comes: this PC is in a lobby then that nobody wants, and has to leave it. No game code.
namespace ShipCoop
{
    public sealed class LobbyAsk
    {
        int mLast;
        ulong mWanted;   // the lobby that was asked for last, 0 for a new one or none

        // The number of this question. Its answer brings it back.
        public int New(ulong lobby = 0) { mWanted = lobby; return ++mLast; }
        public void Cancel() { mWanted = 0; mLast++; }
        public bool Counts(int ask) => ask == mLast;

        // The answer to a question that doesn't count any more: whether to leave the lobby it brought. Not the one that was asked for
        // again since: Steam knows only one of it, and leaving would undo both.
        public bool Leaves(int ask, ulong lobby) => !Counts(ask) && lobby != 0 && lobby != mWanted;
    }
}
