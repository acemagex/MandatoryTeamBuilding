// The way in for the tests that run in the real game. They are in test\game\, and in a DLL of their own that players don't have.
// Nothing here happens without a plan, BepInEx\ShipCoop\autotest.txt. And a plan does nothing without the DLL beside it.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;

[assembly: InternalsVisibleTo("ShipCoop.Tests")]

namespace ShipCoop
{
    public abstract class TestRun
    {
        public const string Dll = "ShipCoop.Tests.dll", PlanFile = "autotest.txt";

        protected string Folder { get; private set; }
        protected string[] Plan { get; private set; }

        // Before the mod patches anything, and before the game reads or writes a save. An error in here: no test, and the game closes.
        public abstract void Protect(Harmony harmony);
        public abstract string Saves { get; }                         // after Protect: where this test's saves and kept pay go. Null: to the player's own
        public abstract bool Prepares { get; }                        // the cutter's effects, which tests leave alone unless asked
        public abstract void Begin(Coop coop, ManualLogSource log);   // the last thing at the start. It deletes the plan

        // Whether this start is a test. A plan alone is none: one that was left behind must not change how the mod starts for a player.
        public static bool Asked(string folder) => File.Exists(Path.Combine(folder, PlanFile)) && File.Exists(Path.Combine(folder, Dll));

        // The test that the plan asks for, or null.
        public static TestRun Find(string folder, Journal log)
        {
            var plan = Path.Combine(folder, PlanFile);
            if (!File.Exists(plan)) return null;
            var file = Path.Combine(folder, Dll);
            if (!Asked(folder)) { log.LogWarning("There is a plan for a test, but no " + Dll + ", so it is left alone"); return null; }
            var tests = Assembly.LoadFile(file);   // as BepInEx loads a plugin
            var type = Types(tests).SingleOrDefault(t => t.IsSubclassOf(typeof(TestRun)));
            if (type == null) throw new TypeLoadException(Dll + " has no test for this ShipCoop.dll");   // or it found a second copy of the mod
            log.LogInfo("A test is asked for: " + Dll + " " + tests.ManifestModule.ModuleVersionId.ToString("N").Substring(0, 8));   // tools\game-results.ps1 reads it: the mod's build stays the same when only a test changes
            var run = (TestRun)Activator.CreateInstance(type);
            run.Folder = folder;
            run.Plan = File.ReadAllLines(plan);
            return run;
        }

        // All of them now, so that a DLL whose types don't fit this one says so here. A method or a field that is gone still shows only where it
        // is first used: in Protect the game closes, and in Begin it waits at its menu. The scripts always bring both DLLs of one build.
        static Type[] Types(Assembly tests)
        {
            try { return tests.GetTypes(); }
            catch (ReflectionTypeLoadException e) { throw new TypeLoadException(Dll + " doesn't fit this ShipCoop.dll: " + string.Join("; ", e.LoaderExceptions.Select(x => x.Message).Distinct().ToArray())); }
        }
    }
}
