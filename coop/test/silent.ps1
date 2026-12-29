# Our test runs are silent (the owner, 2026-12-26): the game is muted in Windows' volume mixer. Only test\game-run.ps1 -Sound can be heard.
#
# Windows remembers a mute for the program and not for this one start of it, so the player's own game would start silent too. That's why
# this holds on to the game's sound until the game has closed, and makes it audible again then, also after a crash. Windows writes that
# down up to 5 seconds later, and a game that starts before that is still muted: Stays waits for it, and looks whether it's true. Only when
# test\game-run.ps1 itself is killed does the mute stay, until the end of our next run, or until somebody lifts it in the mixer.
# The volume that the player has set there stays as it is. (Tried, and no better: Windows also remembers the volume of each channel.)
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

public sealed class Silence
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devices); }
    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection { [PreserveSig] int GetCount(out uint count); [PreserveSig] int Item(uint i, out IMMDevice device); }
    [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int context, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2 { int A(); int B(); [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e); }
    [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator { [PreserveSig] int GetCount(out int count); [PreserveSig] int GetSession(int i, out IAudioSessionControl2 s); }
    [Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        int GetState(out int s); int GetDisplayName(out IntPtr n); int SetDisplayName(IntPtr n, ref Guid c); int GetIconPath(out IntPtr p);
        int SetIconPath(IntPtr p, ref Guid c); int GetGroupingParam(out Guid g); int SetGroupingParam(ref Guid g, ref Guid c);
        int RegisterAudioSessionNotification(IntPtr n); int UnregisterAudioSessionNotification(IntPtr n);
        int GetSessionIdentifier(out IntPtr i); [PreserveSig] int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string i);
        [PreserveSig] int GetProcessId(out uint pid);
    }
    [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        int SetMasterVolume(float v, ref Guid c); int GetMasterVolume(out float v);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid c);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    readonly string name; readonly DateTime since; readonly Thread thread;
    readonly ManualResetEvent over = new ManualResetEvent(false);
    readonly Dictionary<string, ISimpleAudioVolume> held = new Dictionary<string, ISimpleAudioVolume>();   // what we have muted
    static readonly HashSet<string> ours = new HashSet<string>();   // their programs, as Windows' list calls them
    static readonly Stopwatch lifted = new Stopwatch();
    string wrong = ""; double after;

    // Never a game that was open before: that one is the player's.
    public Silence(string name, DateTime since)
    {
        this.name = name; this.since = since;
        thread = new Thread(Watch) { IsBackground = true }; thread.Start();
    }

    // The game opens its sound some seconds after its start, and a new one when the player changes the output.
    void Watch()
    {
        do
        {
            try
            {
                foreach (var sound in Sounds(name, since))
                {
                    bool mute; Must(sound.Value.GetMute(out mute));
                    if (!mute) Must(Set(sound.Value, true));
                    if (held.Count == 0) after = (DateTime.Now - since).TotalSeconds;
                    ours.Add(Program(sound.Key.Substring(0, sound.Key.LastIndexOf('|'))));   // the end says which start of the game it is
                    if (!held.ContainsKey(sound.Key)) held.Add(sound.Key, sound.Value);   // also what is muted already: that is from a run that was killed
                }
                wrong = "";
            }
            catch (Exception e) { wrong = e.Message; }
        } while (!over.WaitOne(held.Count == 0 ? 250 : 1000));
    }

    // After the game has closed. Says what became of its sound.
    public string End()
    {
        over.Set(); thread.Join();
        if (held.Count == 0) return wrong == "" ? "the game opened none" : "NOT MUTED: " + wrong;
        foreach (var volume in held.Values) { var code = Set(volume, false); if (code != 0) wrong = "0x" + code.ToString("X8"); }
        held.Clear(); lifted.Restart();
        return wrong == "" ? "muted " + after.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after the start, and made audible again" : "MUTED, AND NOT MADE AUDIBLE AGAIN: " + wrong;
    }

    // Without the output that comes first, as that has another name in the list than in the mixer.
    static string Program(string sound) { return sound.Substring(sound.IndexOf('|') + 1); }

    // On how many outputs something that this has muted stays so, by what Windows has written down. Nothing there in the first seconds
    // can also mean that it hasn't even written down the mute.
    public static int Stays(double seconds)
    {
        for (var clock = Stopwatch.StartNew(); ; Thread.Sleep(100))
        {
            int left = 0;
            using (var list = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Internet Explorer\LowRegistry\Audio\PolicyConfig\PropertyStore"))
                foreach (var name in list == null || ours.Count == 0 ? new string[0] : list.GetSubKeyNames())
                    using (var entry = list.OpenSubKey(name))
                    {
                        if (entry == null || !ours.Contains(Program(entry.GetValue("") as string ?? ""))) continue;
                        using (var values = entry.OpenSubKey("{219ED5A0-9CBF-4F3A-B927-37C9E5C5F14F}"))
                        {
                            var mute = values == null ? null : values.GetValue("5") as byte[];   // a type, and from byte 8 on whether it is muted
                            if (mute != null && mute.Length > 8 && mute[8] != 0) left++;
                        }
                    }
            if (clock.Elapsed.TotalSeconds >= seconds || left == 0 && (ours.Count == 0 || lifted.Elapsed.TotalSeconds > 6)) return left;
        }
    }

    // Is the program muted now? Null: it has opened no sound.
    public static bool? IsMuted(string name)
    {
        bool? all = null;
        foreach (var volume in Sounds(name, DateTime.MinValue).Values) { bool mute; Must(volume.GetMute(out mute)); all = mute && all != false; }
        return all;
    }

    static int Set(ISimpleAudioVolume volume, bool mute) { var nobody = Guid.Empty; return volume.SetMute(mute, ref nobody); }
    static void Must(int code) { if (code != 0) Marshal.ThrowExceptionForHR(code); }

    static Dictionary<string, ISimpleAudioVolume> Sounds(string name, DateTime since)
    {
        var found = new Dictionary<string, ISimpleAudioVolume>(); var ids = new HashSet<uint>();
        foreach (var p in Process.GetProcessesByName(name))
            using (p) try { if (p.StartTime >= since) ids.Add((uint)p.Id); } catch (Exception) { }   // it has just closed
        if (ids.Count == 0) return found;
        IMMDeviceCollection outputs; Must(((IMMDeviceEnumerator)new Enumerator()).EnumAudioEndpoints(0, 1, out outputs));
        uint n; Must(outputs.GetCount(out n));
        for (uint d = 0; d < n; d++)
        {
            IMMDevice output; if (outputs.Item(d, out output) != 0) continue;
            var iid = typeof(IAudioSessionManager2).GUID; object manager;
            if (output.Activate(ref iid, 23, IntPtr.Zero, out manager) != 0) continue;
            IAudioSessionEnumerator sessions; if (((IAudioSessionManager2)manager).GetSessionEnumerator(out sessions) != 0) continue;
            int count; sessions.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IAudioSessionControl2 session; if (sessions.GetSession(i, out session) != 0) continue;
                uint id; session.GetProcessId(out id); string key;
                if (ids.Contains(id) && session.GetSessionInstanceIdentifier(out key) == 0) found[key] = (ISimpleAudioVolume)session;
            }
        }
        return found;
    }
}
'@
