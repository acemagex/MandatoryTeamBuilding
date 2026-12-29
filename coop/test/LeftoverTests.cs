// A test's build that is still in the player's game says so, and nobody else hears of it.
using System;
using System.IO;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("leftover")]
        static void LeftoverTests()
        {
            Test("a test's build that was left in the game is noticed, with the way back", LeftoverFound);
            Test("a player, and a run that opens the game as a player does, are left alone", LeftoverNone);
            Test("a mark that can't be read closes the game rather than playing on", LeftoverHeld);
        }

        static void WithOpen(string[] lines, Action<string> test)
        {
            var folder = Path.Combine(Path.GetTempPath(), "shipcoop-leftover-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                if (lines != null) File.WriteAllLines(Path.Combine(folder, Leftover.OpenFile), lines);
                test(folder);
            }
            finally { Directory.Delete(folder, true); }
        }

        static void LeftoverFound()
        {
            const string back = "powershell -File \"D:\\Spiele & Söhne\\play\\test\\game-run.ps1\" -PutBack";
            WithOpen(new[] { "65168", "D:\\play\\local\\game-run\\1225-144358-play-alone", "720", "0", Leftover.Mark + back }, folder =>
            {
                Check(Leftover.Command(folder) == back, "another command: " + Leftover.Command(folder));
                Check(Leftover.Words(back).Contains("\n" + back + "\n"), "the command isn't on a line of its own");
            });
        }

        static void LeftoverNone()
        {
            WithOpen(null, folder => Check(Leftover.Command(folder) == null, "a player was told"));
            WithOpen(new[] { "65168", "D:\\play\\local\\game-run\\1225-144358-Y", "30", "0" }, folder => Check(Leftover.Command(folder) == null, "a run without a plan was told"));
            WithOpen(new string[0], folder => Check(Leftover.Command(folder) == null, "an empty file counts"));
        }

        static void LeftoverHeld()
        {
            WithOpen(new[] { "65168", "D:\\play", "720", "0" }, folder =>
            {
                using (new FileStream(Path.Combine(folder, Leftover.OpenFile), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Check(Leftover.Command(folder).Contains("-PutBack"), "it plays on");
            });
        }
    }
}
