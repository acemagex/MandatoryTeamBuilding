// Tests PatchSet and Private<> with Harmony itself, on classes made for it instead of the game's. build.ps1 makes a program of its
// own from this file, as the offline tests can do without BepInEx.
//
//   PatchTest.exe <BepInEx\core>
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ShipCoop
{
    // Stands for the mod's log.
    public sealed class Journal
    {
        public readonly List<string> Warnings = new List<string>();
        public void LogWarning(object text) { Warnings.Add("" + text); }
    }

    class Base { [MethodImpl(MethodImplOptions.NoInlining)] public virtual string Inherited() { return "base"; } }
    class Target : Base
    {
        int mCount = 7; Inner mInner = new Inner();
        class Inner { public string mText = "inner"; }
        [MethodImpl(MethodImplOptions.NoInlining)] public string One() { return "one" + (mCount - 7) + (mInner == null ? "!" : ""); }
        [MethodImpl(MethodImplOptions.NoInlining)] public string Two() { return "two"; }
        [MethodImpl(MethodImplOptions.NoInlining)] public string Three() { return "three"; }
        [MethodImpl(MethodImplOptions.NoInlining)] public string Twice() { return "twice"; }
        [MethodImpl(MethodImplOptions.NoInlining)] public string Twice(int n) { return "twice " + n; }
        [MethodImpl(MethodImplOptions.NoInlining)] public string Throws() { throw new InvalidOperationException("on purpose"); }
    }

    static class Ours
    {
        public static readonly List<string> Said = new List<string>();
        static void Before() { Said.Add("before"); }
        static void After(ref string __result) { Said.Add("after"); __result += "+"; }
        static void Outer() { Said.Add("outer before"); }
        static void OuterAfter() { Said.Add("outer after"); }
        static void Always() { Said.Add("always"); }
        static void WrongKind(int __0) { }
    }
    static class Others { static void After(ref string __result) { __result += " and others"; } }

    static class PatchTest
    {
        static int sWrong, sRight;
        static void Same(string what, object is_, object should) { if (Equals("" + is_, "" + should)) { sRight++; return; } sWrong++; Console.WriteLine("  FAIL " + what + ": \"" + is_ + "\" instead of \"" + should + "\""); }
        static string Fails(Action what) { try { what(); return "nothing went wrong"; } catch (Exception e) { return e.GetType().Name + ": " + e.Message; } }
        static string Said() { var said = string.Join(", ", Ours.Said.ToArray()); Ours.Said.Clear(); return said; }

        static int Main(string[] a)
        {
            // From its bytes: a file from a downloaded zip can keep the mark "from the internet", and by its path .NET refuses it then.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var file = Path.Combine(a[0], new AssemblyName(e.Name).Name + ".dll"); return File.Exists(file) ? Assembly.Load(File.ReadAllBytes(file)) : null; };
            try { Run(); } catch (Exception e) { sWrong++; Console.WriteLine("  FAIL " + e); }
            Console.WriteLine("Patches and private fields: " + (sWrong == 0 ? sRight + " checks passed" : sWrong + " of " + (sRight + sWrong) + " checks FAILED"));
            return sWrong == 0 && sRight > 0 ? 0 : 1;
        }

        static class Fields { public static readonly Private<Target, int> Count = new Private<Target, int>("mCount"); }
        static class Gone { public static readonly Private<Target, int> Count = new Private<Target, int>("mGone"); }

        static void Run()
        {
            var log = new Journal(); var harmony = new Harmony("test"); var target = new Target();
            Func<PatchSet> set = () => new PatchSet(harmony, log, typeof(Ours));

            var missing = set();
            missing.Add(typeof(Target), "One", after: "After");
            missing.Add(typeof(Target), "Gone1", before: "Before");
            missing.Add(typeof(Target), "Gone2", before: "Before");
            missing.Needs(typeof(Gone));
            var said = Fails(missing.Apply);
            Same("everything that is missing is named", said.Contains("Target.Gone1") && said.Contains("Target.Gone2") && said.Contains("mGone"), true);
            Same("with one missing, nothing is patched", target.One(), "one0");

            // The last one doesn't fit, which only shows while patching.
            var halfway = set();
            halfway.Add(typeof(Target), "One", before: "Before", after: "After");
            halfway.Add(typeof(Target), "Two", before: "WrongKind", after: "After");
            said = Fails(halfway.Apply);
            Same("a patch that fails is named", said.StartsWith("InvalidOperationException: couldn't patch Target.Two"), true);
            Same("the ones before it are off again", target.One() + target.Two() + Said(), "one0two");
            Same("so far nothing was only a warning", log.Warnings.Count, 0);

            var optional = set();
            optional.Add(typeof(Target), "Gone3", before: "Before", optional: true);
            optional.Add(typeof(Target), "One", after: "After");
            optional.Apply();
            Same("without an optional one the rest works", target.One(), "one0+");
            Same("and a warning says what is off", string.Join("|", log.Warnings.ToArray()), "Ours: the game has no Target.Gone3 any more, so Before is off");
            log.Warnings.Clear(); Said();

            // One that is found, but doesn't fit. Harmony keeps it in its list, and then nobody else could patch that method.
            var misfit = set();
            misfit.Add(typeof(Target), "Three", before: "WrongKind", after: "After", optional: true);
            misfit.Apply();
            Same("an optional one that doesn't fit is off", target.Three(), "three");
            Same("and one warning says so", log.Warnings.Count == 1 && log.Warnings[0].StartsWith("Ours: couldn't patch Three"), true);
            var next = set();
            next.Add(typeof(Target), "Three", after: "After");
            Same("another feature can still patch that method", Fails(next.Apply) + ", " + target.Three(), "nothing went wrong, three+");
            log.Warnings.Clear(); Said();

            Same("names it can do without", set().Has(typeof(Fields)) + " " + set().Has(typeof(Gone)), "True False");
            Same("a warning says which one is gone", log.Warnings.Count == 1 && log.Warnings[0].StartsWith("Ours: ") && log.Warnings[0].Contains("mGone"), true);
            log.Warnings.Clear();

            var twice = set();
            twice.Add(typeof(Target), "Two", after: "After");
            twice.Apply();
            twice.Add(typeof(Target), "Gone4", before: "Before");
            Same("a second round can fail", Fails(twice.Apply).StartsWith("MissingMemberException"), true);
            Same("and leaves the first one on", target.Two(), "two+");
            twice.Of(typeof(Others)).Add(typeof(Target), "Two", after: "After");
            twice.Apply();
            Same("patches of another class", target.Two(), "two+ and others");
            Said();

            var order = set();
            order.Add(typeof(Target), "Twice", before: "Outer", after: "OuterAfter", takes: Type.EmptyTypes, outermost: true);
            order.Add(typeof(Target), "Twice", before: "Before", after: "After", takes: Type.EmptyTypes);
            order.Apply();
            Same("the one with these arguments", target.Twice() + "|" + target.Twice(3), "twice+|twice 3");
            Same("outermost is around the others", Said(), "outer before, before, after, outer after");

            var always = set();
            always.Add(typeof(Target), "Throws", before: "Before", after: "After", always: "Always");
            always.Apply();
            Same("the game's error still comes out", Fails(() => target.Throws()), "InvalidOperationException: on purpose");
            Same("always runs then, and after doesn't", Said(), "before, always");

            var small = set();
            Action<PatchSet> inside = p => p.Add(null, "Gone5", before: "Before");
            inside(small);
            Same("a class that is gone", Fails(small.Apply), "MissingMemberException: the game has no class for Gone5 any more");

            var declared = set();
            declared.Add(typeof(Target), "Inherited", after: "After", declared: true);
            Same("declared: not one from the class below", Fails(declared.Apply).Contains("Target.Inherited"), true);
            Same("so that one is as it was", target.Inherited(), "base");

            Same("found of asked, over all sets", PatchSet.Patched + " of " + PatchSet.Asked, "7 of 17");

            var count = Fields.Count; count.Set(target, 9);
            Same("a private field, read and set", count.Of(target) + target.One(), "9one2+");
            Same("a field of another type", Fails(() => new Private<Target, string>("mCount")).StartsWith("MissingFieldException"), true);
            var inner = new Private<object>(typeof(Target), "mInner"); var text = new Private<string>(AccessTools.Inner(typeof(Target), "Inner"), "mText");
            Same("a field of a type that can't be named", text.Of(inner.Of(target)), "inner");
            Same("a field of a type that is gone", Fails(() => new Private<string>(AccessTools.Inner(typeof(Target), "Gone"), "mText")).StartsWith("MissingFieldException"), true);
            Same("one that can't be read as that", Fails(() => new Private<string>(typeof(Target), "mInner")).StartsWith("MissingFieldException"), true);
        }
    }
}
