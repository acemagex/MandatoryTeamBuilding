# For test\game-run.ps1 -Hidden: the game on a Windows desktop of its own that nobody sees. Its windows can't come to the front there, and nobody's
# typing goes to them. Tried on 29 December 2026: the pictures and the results are those of a run that is seen.
#
# The mouse is the exception, as Windows has only one: a game that holds it holds it for everybody. So in a hidden run the game never does, and it plays
# in a window instead of a full screen (test\game\HiddenRun.cs). HiddenWatch looks at the desktop of whoever uses the PC as long as the run lasts, and
# closes the game at once if a window of it shows up there, or if the mouse is held.
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;

public static class HiddenDesk
{
    public const string Name = "ShipCoopGame";
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Startup { public int cb; public string reserved, desktop, title; public int x, y, w, h, cw, ch, fill, flags; public short show, more; public IntPtr more2, input, output, error; }
    [StructLayout(LayoutKind.Sequential)] struct Started { public IntPtr process, thread; public int pid, tid; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string program, StringBuilder line, IntPtr a, IntPtr b, bool inherit, int flags, IntPtr environment, string folder, ref Startup startup, out Started started);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("userenv.dll", SetLastError = true)] static extern bool CreateEnvironmentBlock(out IntPtr block, IntPtr token, bool inherit);
    [DllImport("userenv.dll")] static extern bool DestroyEnvironmentBlock(IntPtr block);

    // Without Steam's own start, which would open it on the user's desktop. SteamAppId is Valve's way to do that, and only this one program gets it.
    // Steam has to be open and signed in. The desktop goes away by itself with the last program on it.
    public static int Start(string program, string appId)
    {
        if (CreateDesktop(Name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero) == IntPtr.Zero) throw new Win32Exception();   // all rights
        var block = Marshal.StringToHGlobalUni(Environment(appId));
        try
        {
            var startup = new Startup { desktop = @"WinSta0\" + Name }; startup.cb = Marshal.SizeOf(startup); Started started;
            if (!CreateProcess(program, new StringBuilder("\"" + program + "\""), IntPtr.Zero, IntPtr.Zero, false, 0x400, block, Path.GetDirectoryName(program), ref startup, out started)) throw new Win32Exception();
            CloseHandle(started.process); CloseHandle(started.thread); return started.pid;
        }
        finally { Marshal.FreeHGlobal(block); }
    }

    // What this user's programs get when they are started by hand, and not what this script has been given.
    static string Environment(string appId)
    {
        IntPtr block; using (var me = WindowsIdentity.GetCurrent(TokenAccessLevels.Query | TokenAccessLevels.Duplicate)) if (!CreateEnvironmentBlock(out block, me.Token, false)) throw new Win32Exception();
        var all = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try { for (var at = block; ; ) { var one = Marshal.PtrToStringUni(at); if (one.Length == 0) break; at += (one.Length + 1) * 2; var cut = one.IndexOf('=', 1); all[one.Substring(0, cut)] = one.Substring(cut + 1); } }
        finally { DestroyEnvironmentBlock(block); }
        all["SteamAppId"] = appId; return string.Concat(all.Select(p => p.Key + "=" + p.Value + "\0")) + "\0";
    }
}

// Looks every 0.1 s at the desktop of whoever uses the PC.
public sealed class HiddenWatch
{
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Input { public uint Size, Time; }
    delegate bool Each(IntPtr window, IntPtr extra);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, IntPtr extra);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr OpenDesktop(string name, int flags, bool inherit, uint access);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr desktop, Each each, IntPtr extra);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int pid);
    [DllImport("user32.dll")] static extern bool GetClipCursor(out Rect held);
    [DllImport("user32.dll")] static extern bool ClipCursor(IntPtr none);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point at);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Input last);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int what);

    readonly string name, told; readonly DateTime since; readonly Thread thread; readonly ManualResetEvent over = new ManualResetEvent(false);
    volatile int ours, shown, held; int looks, moved; long worst; bool there; string firstHeld = "", wrong = "";

    public int Ours { get { return ours; } }          // the process of our game, 0 as long as it hasn't started, and -1 when somebody's own was open first, so that ours never starts
    public bool Held { get { return held > 0; } }     // the mouse was held, so it has been closed
    public bool Shown { get { return shown > 0; } }   // a window of it was on the user's desktop, so it has been closed
    public bool TheyPlay { get; private set; }        // the same game is open a second time. That one is theirs, and never closed from here

    // told: the file in which run-local.ps1 writes which process it has started. Never the first one that is seen here, as that can be somebody's own.
    public HiddenWatch(string name, DateTime since, string told)
    {
        this.name = name; this.since = since; this.told = told;
        thread = new Thread(Watch) { IsBackground = true }; thread.Start();
    }

    // Does somebody hold the mouse, in less than all screens together? Windows doesn't say who.
    public static bool IsHeld() { Rect now; return GetClipCursor(out now) && Holds(now); }
    static bool Holds(Rect r) { return r.L > GetSystemMetrics(76) || r.T > GetSystemMetrics(77) || r.R < GetSystemMetrics(76) + GetSystemMetrics(78) || r.B < GetSystemMetrics(77) + GetSystemMetrics(79); }

    static uint LastInput() { var last = new Input { Size = 8 }; GetLastInputInfo(ref last); return last.Time; }

    static HashSet<int> Shows(IntPtr desktop)
    {
        var found = new HashSet<int>();
        Each each = (window, _) => { int pid; if (IsWindowVisible(window)) { GetWindowThreadProcessId(window, out pid); found.Add(pid); } return true; };
        if (desktop == IntPtr.Zero) EnumWindows(each, IntPtr.Zero); else EnumDesktopWindows(desktop, each, IntPtr.Zero);
        return found;
    }

    static void Kill(int id) { try { using (var p = Process.GetProcessById(id)) p.Kill(); } catch (Exception) { } }   // it has just closed

    // Never a game that was open before: that one is the player's.
    List<int> Open(string of)
    {
        var open = new List<int>();
        foreach (var p in Process.GetProcessesByName(of)) using (p) try { if (p.StartTime >= since) open.Add(p.Id); } catch (Exception) { }
        return open;
    }

    void Watch()
    {
        var clock = Stopwatch.StartNew(); long last = 0; Point was; var used = LastInput(); var still = false; GetCursorPos(out was);
        for (var end = false; ; end = over.WaitOne(100))
        {
            try
            {
                looks++; worst = Math.Max(worst, clock.ElapsedMilliseconds - last); last = clock.ElapsedMilliseconds;
                Rect clip; var isHeld = GetClipCursor(out clip) && Holds(clip); if (isHeld) { held++; if (firstHeld == "") firstHeld = ", first at " + DateTime.Now.ToString("HH:mm:ss.f") + " in " + clip.L + "," + clip.T + " to " + clip.R + "," + clip.B; }
                // Moved while nobody has touched anything, from well before the last look until after this one. Windows counts in steps of up to 16 ms,
                // so a hand that has moved it only just before a look can move it on right after that without the time of the last touch changing.
                Point at; var before = LastInput(); GetCursorPos(out at); if (still && (at.X != was.X || at.Y != was.Y) && LastInput() == used) moved++; was = at; used = before; still = (uint)Environment.TickCount - before > 50;

                if (ours == 0 && File.Exists(told)) { var id = File.ReadAllText(told); if (id.EndsWith(";")) ours = int.Parse(id.TrimEnd(';')); }
                if (ours != 0 && Open(name).Any(id => id != ours)) TheyPlay = true;
                if (isHeld && ours > 0) { Kill(ours); ClipCursor(IntPtr.Zero); }   // let go of from here, as Windows keeps a hold when the program that made it is killed

                var mine = new HashSet<int>(Open("UnityCrashHandler64")); if (ours > 0) mine.Add(ours);
                if (Shows(IntPtr.Zero).Overlaps(mine)) { shown++; if (ours > 0) Kill(ours); }
                if (!there && looks % 10 == 0) { var own = OpenDesktop(HiddenDesk.Name, 0, false, 0x0041); if (own != IntPtr.Zero) { there = Shows(own).Contains(ours); CloseDesktop(own); } }   // read and list
            }
            catch (Exception e) { wrong = e.Message; }
            if (end) return;   // only after one more look: what happened since the one before counts too, such as a game that the player has just opened
        }
    }

    // After the game has closed: what there was to see.
    public string End()
    {
        over.Set(); thread.Join();
        return "HIDDEN: " + looks + " looks at the desktop of whoever uses the PC, at most " + worst + " ms apart. A window of the game there: " + (shown > 0 ? "YES, so it was closed" : "never") + ". On its own desktop: " + (there ? "yes" : "not seen") +
            ". The mouse held " + held + " times" + firstHeld + ", and moved by a program " + moved + " times" + (wrong == "" ? "" : ". What went wrong while looking: " + wrong) + ". RESULT " + (shown == 0 && held == 0 && there && wrong == "" ? "PASS" : "FAIL");
    }
}
'@

# Does what this session writes into the registry stay in a copy of its own? In the Claude app's sessions it does, in a plain terminal it doesn't. The game
# writes there how large its window was, on which screen, and how often it was started. In a run that is seen that is what the player has set anyway, but a
# hidden one plays in a window. Windows' own service (WMI) isn't a child of this session, so it sees what everybody else does.
function Test-InRealRegistry([string]$key) {
    $of = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $said = (Invoke-CimMethod -Namespace root\default -ClassName StdRegProv -MethodName EnumKey -Arguments @{ hDefKey = [uint32]2147483651; sSubKeyName = "$of\$key" }).ReturnValue   # in HKEY_USERS
    if ($said -eq 0) { $true } elseif ($said -eq 2) { $false } else { throw "Windows' own service can't read the registry: $said" }
}
function Test-OwnRegistry {
    $key = "Software\ShipCoopLook$PID"
    try { New-Item "HKCU:\$key" | Out-Null; (Test-InRealRegistry 'Software') -and -not (Test-InRealRegistry $key) } catch { $false } finally { Remove-Item "HKCU:\$key" -ErrorAction SilentlyContinue }
}
$notOwnRegistry = 'the game would write into the player''s own registry here, as what this session writes there isn''t kept apart. Start it from a session in the Claude app, or without -Hidden'

function Test-SignedIn { [bool](Get-ItemProperty 'HKCU:\Software\Valve\Steam\ActiveProcess' -ErrorAction SilentlyContinue).ActiveUser }
