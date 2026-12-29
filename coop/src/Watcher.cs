// Says what the game was doing during a long freeze. A thread of its own notices that the game has stopped, and asks Windows
// how busy each of the game's threads is, which library those threads belong to, and how much was read from disk.
// It never stops or touches another thread: an earlier version did, and the game hung.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ShipCoop
{
    public sealed class Watcher
    {
        const int After = 250, Between = 100, Most = 12;   // ms, ms, looks

        static class Windows
        {
            [DllImport("kernel32")] public static extern uint GetCurrentThreadId();
            [DllImport("kernel32")] public static extern uint GetCurrentProcessId();
            [DllImport("kernel32")] public static extern IntPtr GetCurrentProcess();
            [DllImport("kernel32")] public static extern IntPtr OpenThread(uint access, bool inherit, uint id);
            [DllImport("kernel32")] public static extern bool CloseHandle(IntPtr handle);
            [DllImport("kernel32")] public static extern bool GetThreadTimes(IntPtr thread, out long made, out long ended, out long kernel, out long user);
            [DllImport("ntdll")] public static extern int NtQueryInformationThread(IntPtr thread, int what, out IntPtr start, int size, IntPtr unused);
            [DllImport("kernel32")] public static extern bool GetProcessIoCounters(IntPtr process, out Disk disk);
            [DllImport("kernel32")] public static extern IntPtr CreateToolhelp32Snapshot(uint what, uint process);
            [DllImport("kernel32")] public static extern bool Thread32First(IntPtr list, ref Entry entry);
            [DllImport("kernel32")] public static extern bool Thread32Next(IntPtr list, ref Entry entry);
            [DllImport("kernel32", EntryPoint = "K32EnumProcessModules")] public static extern bool EnumModules(IntPtr process, [Out] IntPtr[] modules, int bytes, out int needed);
            [DllImport("kernel32", EntryPoint = "K32GetModuleInformation")] public static extern bool GetModule(IntPtr process, IntPtr module, out Module info, int bytes);
            [DllImport("kernel32", EntryPoint = "K32GetModuleBaseNameW", CharSet = CharSet.Unicode)] public static extern int GetModuleName(IntPtr process, IntPtr module, StringBuilder name, int size);
        }

        [StructLayout(LayoutKind.Sequential)] struct Entry { public uint Size, Usage, Thread, Process; public int Base, Delta; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)] struct Module { public IntPtr Base; public uint Size; public IntPtr Start; }
        [StructLayout(LayoutKind.Sequential)] struct Disk { public ulong Reads, Writes, Others, ReadBytes, WriteBytes, OtherBytes; }

        readonly uint mMain;
        readonly ManualResetEvent mStop = new ManualResetEvent(false);
        Thread mThread;
        volatile int mBeat;
        volatile bool mOn;
        volatile string mFound;

        // Call this on the main thread.
        public Watcher()
        {
            if (IntPtr.Size != 8) return;
            mMain = Windows.GetCurrentThreadId();
            mBeat = Environment.TickCount;
            mThread = new Thread(Watch) { IsBackground = true, Name = "Ship Co-op watcher" };
            mThread.Start();
        }

        public void Stop() { mStop.Set(); if (mThread != null) mThread.Join(1000); }

        // Every frame.
        public void Beat(bool on) { mBeat = Environment.TickCount; mOn = on; }

        // What was seen in the freeze that just ended, or null.
        public string Take() { var found = mFound; mFound = null; return found; }

        void Watch()
        {
            try
            {
                while (!mStop.WaitOne(50))
                {
                    var beat = mBeat;
                    if (!mOn || Environment.TickCount - beat < After) continue;
                    Look(beat);
                    while (mBeat == beat && !mStop.WaitOne(50)) { }
                }
            }
            catch (Exception e) { mFound = "the watcher stopped: " + e.Message; }
        }

        void Look(int beat)
        {
            var first = Times();
            var mine = Windows.GetCurrentThreadId();
            var began = Environment.TickCount;
            Disk before, after;
            Windows.GetProcessIoCounters(Windows.GetCurrentProcess(), out before);
            mFound = "too short to see";
            for (var i = 0; i < Most && mBeat == beat; i++)
            {
                if (mStop.WaitOne(Between)) return;
                var now = Times();
                var ms = Math.Max(1, Environment.TickCount - began);
                Windows.GetProcessIoCounters(Windows.GetCurrentProcess(), out after);
                Func<uint, int> busy = id => { long a, b; return now.TryGetValue(id, out b) && first.TryGetValue(id, out a) ? (int)Math.Min(100, (b - a) / 100 / ms) : 0; };
                var others = now.Keys.Where(t => t != mMain && t != mine).Select(t => new KeyValuePair<uint, int>(t, busy(t))).Where(t => t.Value >= 25).OrderByDescending(t => t.Value).Take(4).ToArray();
                var names = others.Length == 0 ? null : Names(others.Select(t => t.Key).ToArray());
                mFound = "in " + ms + " ms the main thread was " + busy(mMain) + "% busy, " + (others.Length == 0 ? "no other thread much" : "others " + string.Join(", ", others.Select((t, n) => names[n] + " " + t.Value + "%").ToArray())) +
                    ", read " + ((after.ReadBytes - before.ReadBytes) / 1024) + " KB in " + (after.Reads - before.Reads) + " reads";
            }
        }

        // How long each of our threads has worked so far, in units of 100 ns.
        static Dictionary<uint, long> Times()
        {
            var times = new Dictionary<uint, long>();
            var us = Windows.GetCurrentProcessId();
            var list = Windows.CreateToolhelp32Snapshot(4, 0);   // all threads
            if (list == new IntPtr(-1)) return times;
            var entry = new Entry { Size = (uint)Marshal.SizeOf(typeof(Entry)) };
            for (var more = Windows.Thread32First(list, ref entry); more; more = Windows.Thread32Next(list, ref entry))
            {
                if (entry.Process != us) continue;
                var thread = Windows.OpenThread(0x40, false, entry.Thread);   // only to ask about it
                if (thread == IntPtr.Zero) continue;
                long made, ended, kernel, user;
                if (Windows.GetThreadTimes(thread, out made, out ended, out kernel, out user)) times[entry.Thread] = kernel + user;
                Windows.CloseHandle(thread);
            }
            Windows.CloseHandle(list);
            return times;
        }

        // The library that each of these threads was started by.
        static string[] Names(uint[] threads)
        {
            var starts = new long[threads.Length];
            for (var i = 0; i < threads.Length; i++)
            {
                var thread = Windows.OpenThread(0x40, false, threads[i]);
                if (thread == IntPtr.Zero) continue;
                IntPtr start;
                if (Windows.NtQueryInformationThread(thread, 9, out start, IntPtr.Size, IntPtr.Zero) == 0) starts[i] = start.ToInt64();
                Windows.CloseHandle(thread);
            }
            var names = threads.Select(t => "?").ToArray();
            var us = Windows.GetCurrentProcess();
            var all = new IntPtr[1024];
            int needed;
            if (!Windows.EnumModules(us, all, all.Length * 8, out needed)) return names;
            foreach (var module in all.Take(needed / 8))
            {
                Module info;
                if (!Windows.GetModule(us, module, out info, Marshal.SizeOf(typeof(Module)))) continue;
                for (var i = 0; i < starts.Length; i++)
                {
                    if (starts[i] < info.Base.ToInt64() || starts[i] >= info.Base.ToInt64() + info.Size) continue;
                    var name = new StringBuilder(260);
                    if (Windows.GetModuleName(us, module, name, name.Capacity) > 0) names[i] = name.ToString().ToLowerInvariant().Replace(".dll", "") + "+" + (starts[i] - info.Base.ToInt64()).ToString("x");
                }
            }
            return names;
        }
    }
}