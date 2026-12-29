// Something that the mod does at the start of the game and that might bring the game down. A small file says that it is under way.
// Is it still there at the next start, the game went down meanwhile. Once can have any cause, such as a power cut, so it counts how
// often that was in a row. No game code.
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public sealed class Attempt
    {
        const string Over = "over";
        readonly string mFile;
        int mDown;
        bool mUnderWay;

        public Attempt(string file) { mFile = file; }

        // Once, at the start of the game: how often in a row it went down meanwhile. now: also the last time.
        public int Down(out bool now)
        {
            now = false; mDown = 0;
            if (!File.Exists(mFile)) return 0;
            var words = File.ReadAllText(mFile).Split(' ');
            now = words[0] != Over;
            int before;
            mDown = (int.TryParse(words.Last(), out before) && before > 0 ? before : 0) + (now ? 1 : 0);
            if (now) File.WriteAllText(mFile, Over + " " + mDown);   // it isn't under way in this start of the game, and may never be
            return mDown;
        }

        public void Begin()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(mFile));
            File.WriteAllText(mFile, "Under way. Went down before that: " + mDown);
            mUnderWay = true;
        }

        // It went well, or the player closes the game.
        public void End() { if (mUnderWay) Forget(); }

        public void Forget() { mUnderWay = false; mDown = 0; File.Delete(mFile); }
    }
}
