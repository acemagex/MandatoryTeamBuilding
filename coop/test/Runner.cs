// Runs the offline tests. Each group is a method marked [Group("name")], in any file of this folder, and runs in a
// process of its own, all at the same time.
//   Tests.exe                     every group
//   Tests.exe gaps hits           only these
//   Tests.exe -list               their names
//   Tests.exe -compare a b        puts the recordings of two PCs side by side (Score.cs)
//   Tests.exe -stand-in ...       is the stand-in player, for StandInTests.cs
// The exit code is 0 only when every group ran, ran at least one test, and all of them passed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Text;
using System.Threading;

namespace ShipCoop
{
    [AttributeUsage(AttributeTargets.Method)]
    sealed class GroupAttribute : Attribute
    {
        public readonly string Name;
        public GroupAttribute(string name) { Name = name; }
    }

    static partial class Tests
    {
        const int GroupSeconds = 120;   // a group that takes longer hangs
        const int FirstPort = 28200, PortsEach = 100, PortBlocks = 200;

        static int sFailed, sRan, sPort;
        static Mutex sPorts;   // held until this process ends

        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "-stand-in")
            {
                new Thread(() => { Console.In.ReadToEnd(); Environment.Exit(3); }) { IsBackground = true }.Start();   // the test that started it has ended, however that came
                FakePeer.Main(args.Skip(1).ToArray());
                return 0;
            }
            var groups = Groups();
            if (args.Length == 1 && args[0] == "-list") { foreach (var g in groups.Keys) Console.WriteLine(g); return 0; }
            if (args.Length == 3 && args[0] == "-compare") return Score.Compare(args[1], args[2]);
            var inside = args.Length == 2 && args[0] == "-in";   // how it starts itself for one group
            var wanted = (inside ? args.Skip(1) : args).Distinct().ToArray();
            var unknown = wanted.Where(g => !groups.ContainsKey(g)).ToArray();
            if (unknown.Length > 0) { Console.WriteLine("No such test group: " + string.Join(", ", unknown) + ". There are: " + string.Join(", ", groups.Keys)); return 2; }
            return inside ? RunHere(groups[wanted[0]]) : RunAll(wanted.Length > 0 ? wanted : groups.Keys.ToArray());
        }

        static SortedDictionary<string, MethodInfo> Groups()
        {
            var found = new SortedDictionary<string, MethodInfo>(StringComparer.Ordinal);
            foreach (var m in typeof(Tests).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                foreach (GroupAttribute g in m.GetCustomAttributes(typeof(GroupAttribute), false)) found.Add(g.Name, m);   // throws when two have the same name
            return found;
        }

        // ---- One group, in this process

        static int RunHere(MethodInfo group)
        {
            TakePorts();
            group.Invoke(null, null);
            Console.WriteLine("ran " + sRan + ", failed " + sFailed);
            return sFailed == 0 && sRan > 0 ? 0 : 1;
        }

        static void Test(string name, Action action)
        {
            sPort = NextPort();
            sRan++;
            var watch = Stopwatch.StartNew();
            try { action(); Console.WriteLine("ok   " + name + (watch.ElapsedMilliseconds >= 1000 ? "  (" + (watch.ElapsedMilliseconds / 1000.0).ToString("F1") + " s)" : "")); }
            catch (Exception e) { sFailed++; Console.WriteLine("FAIL " + name + ": " + e); }
        }

        // Ports of our own, so that groups, and other worktrees' tests, never meet each other's hosts. Windows lets go
        // of the mutex when the process ends, however it ends.
        static void TakePorts()
        {
            for (var block = 0; block < PortBlocks; block++)
            {
                var mutex = new Mutex(false, "ShipCoop-test-ports-" + block);
                bool mine;
                try { mine = mutex.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
                if (mine) { sPorts = mutex; sPort = FirstPort + block * PortsEach; return; }
                mutex.Dispose();
            }
            throw new Exception("No free ports for the tests");
        }

        static int NextPort()
        {
            var used = new HashSet<int>(IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(p => p.Port));
            var port = sPort + 1;
            while (used.Contains(port)) port++;
            if ((port - FirstPort) / PortsEach != (sPort - FirstPort) / PortsEach) throw new Exception("This group has used up its ports: split it, or raise PortsEach");
            return port;
        }

        // ---- All of them, each in a process of its own

        static int RunAll(string[] names)
        {
            var all = Stopwatch.StartNew();
            var gate = new object();
            var bad = new List<string>();
            var threads = names.Select(name => new Thread(() =>
            {
                var watch = Stopwatch.StartNew();
                string output;
                bool ok;
                try { ok = RunApart(name, out output); }
                catch (Exception e) { ok = false; output = "Couldn't run: " + e + "\r\n"; }
                lock (gate)
                {
                    Console.WriteLine("== " + name + (ok ? "" : " FAILED") + ", " + (watch.ElapsedMilliseconds / 1000.0).ToString("F1") + " s");
                    Console.Write(output);
                    if (!ok) bad.Add(name);
                }
            })).ToArray();
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join();
            Console.WriteLine(bad.Count == 0 ? "All " + names.Length + " test groups passed in " + (all.ElapsedMilliseconds / 1000.0).ToString("F1") + " s" : "TEST GROUPS FAILED: " + string.Join(", ", bad.OrderBy(b => b)));
            return bad.Count == 0 ? 0 : 1;
        }

        static bool RunApart(string name, out string output)
        {
            var said = new StringBuilder();
            var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "-in " + name) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            using (var process = new Process { StartInfo = start })
            {
                process.OutputDataReceived += (s, e) => { if (e.Data != null) lock (said) said.AppendLine(e.Data); };
                process.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (said) said.AppendLine(e.Data); };
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                var ended = process.WaitForExit(GroupSeconds * 1000);
                if (!ended) { process.Kill(); lock (said) said.AppendLine("FAIL still running after " + GroupSeconds + " s, stopped"); }
                process.WaitForExit();   // and for the last of its output
                lock (said) output = said.ToString();
                return ended && process.ExitCode == 0 && output.Contains("failed 0");
            }
        }
    }
}
