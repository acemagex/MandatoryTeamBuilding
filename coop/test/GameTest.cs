// Runs code of the game itself without the game, with the mod's patches on it as the game would get them. That works for a method that
// only reads lists and memory, and not for one that needs Unity's engine. A program of its own, as it loads the game's files and the
// finished ShipCoop.dll.
//
//   GameTest.exe <Shipbreaker_Data\Managed> <BepInEx\core> <ShipCoop.dll>
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BBI.Unity.Game;
using BepInEx.Logging;
using HarmonyLib;
using Unity.Entities;

static class GameTest
{
    const BindingFlags Inside = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
    static int sWrong, sRight;
    static Assembly sMod;

    static void Same(string what, object is_, object should) { if (Equals("" + is_, "" + should)) { sRight++; return; } sWrong++; Console.WriteLine("  FAIL " + what + ": \"" + is_ + "\" instead of \"" + should + "\""); }

    static int Main(string[] a)
    {
        // From their bytes: a file from a downloaded zip can keep the mark "from the internet", and by its path .NET refuses it then.
        var loaded = new Dictionary<string, Assembly>();
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            var name = new AssemblyName(e.Name).Name; Assembly found;
            if (loaded.TryGetValue(name, out found)) return found;
            foreach (var folder in new[] { a[0], a[1] })
            {
                var file = Path.Combine(folder, name + ".dll");
                if (File.Exists(file)) return loaded[name] = Assembly.Load(File.ReadAllBytes(file));
            }
            return null;
        };
        // The mod as the file that it is, and not from its bytes: it lies beside this program, where Windows looks first when the tests ask for it. They would get a second copy.
        try { sMod = loaded["ShipCoop"] = Assembly.LoadFrom(a[2]); Door(Path.GetDirectoryName(Path.GetFullPath(a[2]))); Canister(); } catch (Exception e) { sWrong++; Console.WriteLine("  FAIL " + e); }
        Console.WriteLine("The game's own code: " + (sWrong == 0 ? sRight + " checks passed" : sWrong + " of " + (sRight + sWrong) + " checks FAILED"));
        return sWrong == 0 && sRight > 0 ? 0 : 1;
    }

    // The one way in for the tests that run in the real game (src\TestRun.cs). A plan that was left behind must never take over a player's start.
    static void Door(string built)
    {
        var said = new List<string>(); var source = new ManualLogSource("GameTest"); source.LogEvent += (s, e) => said.Add("" + e.Data);
        var log = Activator.CreateInstance(sMod.GetType("ShipCoop.Journal", true), source); var find = sMod.GetType("ShipCoop.TestRun", true).GetMethod("Find");
        Func<string, object> asked = folder => sMod.GetType("ShipCoop.TestRun", true).GetMethod("Asked").Invoke(null, new object[] { folder });   // then the player's settings don't count
        Func<string, string> look = folder => { said.Clear(); try { return "" + (find.Invoke(null, new[] { folder, log }) ?? "no test"); } catch (TargetInvocationException e) { return e.InnerException.Message; } };
        var alone = Path.Combine(Path.GetTempPath(), "shipcoop-door-" + Guid.NewGuid().ToString("N")); string plan = Path.Combine(alone, "autotest.txt"), beside = Path.Combine(built, "autotest.txt");
        Directory.CreateDirectory(alone);
        try
        {
            Same("without a plan", look(alone) + ", " + said.Count + " lines", "no test, 0 lines");
            File.WriteAllText(plan, "role=host");
            Same("a plan without the tests' DLL", look(alone) + ", " + said.Count + " lines", "no test, 1 lines");
            Same("that plan leaves the player's settings alone", asked(alone), false);
            Same("that plan stays where it is", File.Exists(plan), true);
            File.WriteAllText(beside, "role=host");   // where the build puts both DLLs
            Same("a plan with the tests' DLL", look(built), "ShipCoop.TestEntry");
            Same("that one starts with everything as usual", asked(built), true);
            Same("which tests they are is in the log", said.Count == 1 && System.Text.RegularExpressions.Regex.IsMatch(said[0], @"\bShipCoop\.Tests\.dll [0-9a-f]{8}$"), true);
        }
        finally { Directory.Delete(alone, true); File.Delete(beside); }
    }

    // A thing that is worth nothing whole, and something as scrap, is destroyed a second time (Campaign.BeforeLostValue).
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Canister()
    {
        var type = typeof(SalvageableSystem);
        var system = (SalvageableSystem)FormatterServices.GetUninitializedObject(type);
        var records = new Dictionary<Entity, SalvageableSystem.ProcessedSalvageableInfo>();
        type.GetField("mDestroyedSalvageables", Inside).SetValue(system, records);
        var canister = new Entity { Index = 5, Version = 1 }; var chair = new Entity { Index = 6, Version = 1 }; var unknown = new Entity { Index = 7, Version = 1 };
        records[canister] = new SalvageableSystem.ProcessedSalvageableInfo();
        records[chair] = new SalvageableSystem.ProcessedSalvageableInfo { Rewards = new List<SalvageableSystem.ProcessedSalvageableCurrencyInfo>() };

        // When this fails, the game has mended it, and our patch can go.
        Same("the game alone stumbles over the canister", Destroy(system, canister, 10), "NullReferenceException");
        Same("and not over the chair", Destroy(system, chair, 10), "went through");

        Patch("Campaign", "DestroySalvageableRewards");

        Same("with the mod it goes on", Destroy(system, canister, 10), "went through");
        Same("the canister's record stays as it was", records[canister].Rewards == null, true);
        Same("the chair still goes through", Destroy(system, chair, 20), "went through");
        Same("and is counted", records[chair].Rewards.Count + " " + records[chair].Rewards[1].ValueAtTimeOfProcessing, "2 20");
        Same("another error of the game isn't hidden", Destroy(system, unknown, 10), "KeyNotFoundException");
    }

    // Asks one of the mod's classes for its patches, as Plugin.Hook does, and makes the ones on this method of the game. The others can't
    // be made here: Harmony compiles the game's method for that, and one that calls Unity's engine doesn't compile without it.
    static void Patch(string name, string method)
    {
        var said = new List<string>(); var source = new ManualLogSource("GameTest"); source.LogEvent += (s, e) => said.Add("" + e.Data);
        Type ours = sMod.GetType("ShipCoop." + name, true), set = sMod.GetType("ShipCoop.PatchSet", true);
        var patches = Activator.CreateInstance(set, new Harmony("test"), Activator.CreateInstance(sMod.GetType("ShipCoop.Journal", true), source), ours);
        ours.GetMethod("Patch", Inside).Invoke(null, new[] { patches });
        var places = (IList)set.GetField("mPlaces", Inside).GetValue(patches);
        for (var i = places.Count - 1; i >= 0; i--) if (!Equals(places[i].GetType().GetField("Method", Inside).GetValue(places[i]), method)) places.RemoveAt(i);
        Same(name + " patches " + method, places.Count, 1);
        set.GetMethod("Apply").Invoke(patches, null);
        Same("and that fits the game", string.Join("; ", said), "");
    }

    // The game's own method, for one thing with one reward.
    static unsafe string Destroy(SalvageableSystem system, Entity entity, float worth)
    {
        var reward = new SalvageableRewardBuffer { InitialValue = worth };
        var header = stackalloc long[4];   // the game's BufferHeader: where it is, how many there are, and for how many there is room
        *(void**)header = &reward; ((int*)header)[2] = ((int*)header)[3] = 1;
        object rewards = new DynamicBuffer<SalvageableRewardBuffer>();
        rewards.GetType().GetField("m_Buffer", Inside).SetValue(rewards, Pointer.Box(header, rewards.GetType().GetField("m_Buffer", Inside).FieldType));
        try { AccessTools.Method(typeof(SalvageableSystem), "DestroySalvageableRewards").Invoke(system, new[] { entity, new MassComponent(), rewards, new DynamicBuffer<SalvageableMassToValueCurveBuffer>() }); return "went through"; }
        catch (TargetInvocationException e) { return e.InnerException.GetType().Name; }
    }
}
