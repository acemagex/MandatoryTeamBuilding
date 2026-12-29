// A run on a desktop of its own that nobody sees (test\hidden.ps1). Windows has only one mouse, so whatever the game does with it, whoever uses the PC
// feels: on 29 December 2026 it pulled theirs to the other screen and kept it there. Here the two calls of Windows that do that do nothing, in this one
// program. So the game, the mod and the tests still have the lock that they set, and nobody's mouse is held. The game also plays in a window of the same
// size, where its options ask for a full screen.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using BBI.Unity.Game;
using HarmonyLib;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace ShipCoop
{
    static class HiddenRun
    {
        [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32", CharSet = CharSet.Ansi, BestFitMapping = false)] static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("user32")] static extern bool ClipCursor(ref Box box);
        [DllImport("user32", EntryPoint = "ClipCursor")] static extern bool Free(IntPtr none);
        [DllImport("user32")] static extern bool GetClipCursor(out Box box);
        [DllImport("user32")] static extern int GetSystemMetrics(int what);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int Hold(IntPtr box);
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int Put(int x, int y);
        // Kept here, or they are gone while Windows' calls still lead to them.
        static readonly Hold sHold = box => { if (box != IntPtr.Zero) sHolds++; return 1; };
        static readonly Put sPut = (x, y) => { sPuts++; return 1; };
        static readonly List<NativeDetour> sInstead = new List<NativeDetour>();
        static int sHolds, sPuts, sScreens;

        public static bool On { get; private set; }

        // Before the game reads its options, and so before it asks for either. An error in here: no test, and the game closes.
        public static void Begin(Harmony harmony)
        {
            On = true;
            Lead("ClipCursor", sHold); Lead("SetCursorPos", sPut);
            // Tried with all of the screens but their last column, which nobody would feel if it did hold the mouse.
            Box all, now; all.L = GetSystemMetrics(76); all.T = GetSystemMetrics(77); all.R = all.L + GetSystemMetrics(78) - 1; all.B = all.T + GetSystemMetrics(79);
            ClipCursor(ref all); GetClipCursor(out now);
            if (sHolds != 1 || now.R == all.R) { foreach (var d in sInstead) d.Undo(); Free(IntPtr.Zero); throw new InvalidOperationException("The game would hold the mouse of whoever uses the PC"); }
            sHolds = 0; Application.quitting += GiveBack;
            harmony.Patch(AccessTools.Method(typeof(LynxUserOptions), "ApplyAllOptions"), postfix: new HarmonyMethod(typeof(HiddenRun), nameof(InWindow)));
        }

        // Unity uses the two once more after Mono has ended, and with C# behind them every hidden game ended with the fault 0xE0000001. So Windows gets them
        // back when the game begins to close. The lock goes first, while they still do nothing: then all that Unity can ask for is to let go of the mouse.
        static void GiveBack() { Cursor.lockState = CursorLockMode.None; foreach (var d in sInstead) d.Undo(); }

        static void Lead(string name, Delegate to) { sInstead.Add(new NativeDetour(GetProcAddress(GetModuleHandle("user32.dll"), name), Marshal.GetFunctionPointerForDelegate(to))); }

        // Unity changes the screen at the end of the frame, to what it was asked for last. The game's options themselves stay as they are, as it also writes them down.
        static void InWindow() { sScreens++; Screen.SetResolution(LynxVideoUserOptions.ScreenWidth, LynxVideoUserOptions.ScreenHeight, FullScreenMode.Windowed, LynxVideoUserOptions.RefreshRate); }

        public static string Line()
        {
            var window = Screen.fullScreenMode == FullScreenMode.Windowed; var size = Screen.width == LynxVideoUserOptions.ScreenWidth && Screen.height == LynxVideoUserOptions.ScreenHeight;
            return "NOBODY SEES IT: the game asked to hold the mouse " + sHolds + " times and to move it " + sPuts + " times, and nothing came of it. It chose its screen " + sScreens + " times, and plays in a window: " + window + ", " +
                Screen.width + " x " + Screen.height + ", the size that is set: " + size + ". RESULT " + (window && size && sScreens > 0 ? "PASS" : "FAIL");
        }
    }
}
