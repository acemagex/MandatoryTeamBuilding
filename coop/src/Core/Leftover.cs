// A test's build that is still in the player's game, because the script that takes it out again never came to that: the PC went off, or its
// window was closed. A start from Steam would then play with it, on the player's real careers. So it says what to do, and closes the game
// before anything of them is loaded. The mark is from test\game-run.ps1, in a file that players never have.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace ShipCoop
{
    static class Leftover
    {
        public const string OpenFile = "ShipCoop-open.txt", Mark = "put back: ", Title = "Mandatory Team Building: a test build is still in your game";
        const uint Warning = 0x30, InFront = 0x10000 | 0x40000;   // of the game's window too

        // The command that puts the player's own build back, or null: no test's build was left here. bepInEx is the folder of that name in the game.
        public static string Command(string bepInEx)
        {
            var file = Path.Combine(bepInEx, OpenFile);
            for (var tries = 0; ; tries++)
            {
                try { return File.Exists(file) ? File.ReadAllLines(file).Where(x => x.StartsWith(Mark, StringComparison.Ordinal)).Select(x => x.Substring(Mark.Length)).FirstOrDefault() : null; }
                catch (Exception) { if (tries == 20) return "test\\game-run.ps1 -PutBack"; }   // rather no game than the wrong one
                Thread.Sleep(100);   // the script is just writing it
            }
        }

        public static string Words(string command) =>
            "The game wasn't started, and your careers were not touched.\n\nA test build of Mandatory Team Building is still in the game. The PC went off while it was being tested, or the window that puts your own build back was closed." +
            "\n\nTo put your own build back, run this in PowerShell, and then start the game as usual:\n\n" + command + "\n\nCtrl+C copies this text. If the window of the test is still open, just wait until it says that everything is back.";

        // Doesn't come back. Not Application.Quit: the game would still load its first scene, and the careers with it.
        public static void Close(string command, Action<string> log)
        {
            log(Words(command));
            try { MessageBoxW(IntPtr.Zero, Words(command), Title, Warning | InFront); }
            catch (Exception e) { log("That could not be shown: " + e.Message); }
            Process.GetCurrentProcess().Kill();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(IntPtr owner, string text, string title, uint kind);
    }
}
