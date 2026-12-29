// Finds out what makes a frame slow: how long the mod's own work took, how long some of the game's did, and which part of
// the frame the time went to.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using UnityEngine.LowLevel;

namespace ShipCoop
{
    public static class Timing
    {
        sealed class Sum { public string Name; public long Now, Last, Worst, All, Total; public int Calls, LastCalls; }
        static readonly List<Sum> sSums = new List<Sum>();
        static readonly Dictionary<string, Sum> sByName = new Dictionary<string, Sum>(StringComparer.Ordinal);
        static long sUpdate, sLate, sRender;
        static double sScripts, sDrawing, sOutside;   // ms, of the frame that just ended
        static int sFrames, sCleanups, sCleanupsThen;
        static bool sFront = true;
        static string sFocus = "";

        static double Ms(long ticks) { return ticks * 1000.0 / Stopwatch.Frequency; }

        public static long Start() { return Stopwatch.GetTimestamp(); }

        static Sum Of(string what)
        {
            Sum sum;
            if (!sByName.TryGetValue(what, out sum)) { sByName[what] = sum = new Sum { Name = what }; sSums.Add(sum); }
            return sum;
        }

        static void Add(Sum sum, long took) { sum.Now += took; sum.All += took; sum.Total += took; sum.Calls++; }

        public static void Stop(string what, long start) { Add(Of(what), Stopwatch.GetTimestamp() - start); }

        // First thing in every Update. What was counted since the last one belongs to the frame that just ended.
        public static void NextFrame()
        {
            var now = Stopwatch.GetTimestamp();
            if (sUpdate != 0 && sLate >= sUpdate && sRender >= sLate) { sScripts = Ms(sLate - sUpdate); sDrawing = Ms(sRender - sLate); sOutside = Ms(now - sRender); sAllScripts += sScripts; sAllDrawing += sDrawing; sAllOutside += sOutside; sAllFrames++; }
            sUpdate = now;
            sFrames++;
            sCleanupsThen = sCleanups; sCleanups = GC.CollectionCount(0);
            foreach (var sum in sSums) { sum.Last = sum.Now; sum.LastCalls = sum.Calls; sum.Worst = Math.Max(sum.Worst, sum.Now); sum.Now = 0; sum.Calls = 0; }
            sFocus = Application.isFocused == sFront ? "" : sFront ? ", another window came to the front" : ", the game came back to the front";
            sFront = Application.isFocused;
        }

        public static void Late() { sLate = Stopwatch.GetTimestamp(); }
        public static void Drawn() { sRender = Stopwatch.GetTimestamp(); }

        // About the frame that just ended.
        public static string LastFrame()
        {
            return "Scripts " + sScripts.ToString("F0") + " ms, drawing " + sDrawing.ToString("F0") + " ms, physics and waiting " + sOutside.ToString("F0") + " ms, " + (sCleanups - sCleanupsThen) + " memory cleanups" + sFocus +
                ". Of that: " + List(sSums.Where(s => Ms(s.Last) >= (s.Name.StartsWith("stage") ? 5 : 0.5)).OrderByDescending(s => s.Last).Select(s => s.Name + " " + Ms(s.Last).ToString("F1") + " ms" + (s.LastCalls > 1 ? " (" + s.LastCalls + "x)" : "")));
        }

        static double sAllScripts, sAllDrawing, sAllOutside; static int sAllFrames;
        public static string Average()
        {
            if (sAllFrames == 0) return "not known";
            var text = "scripts " + (sAllScripts / sAllFrames).ToString("F1") + ", drawing " + (sAllDrawing / sAllFrames).ToString("F1") + ", physics and waiting " + (sAllOutside / sAllFrames).ToString("F1") + " ms, mostly " +
                List(sSums.Where(s => s.Total > 0).OrderByDescending(s => s.Total).Take(6).Select(s => s.Name + " " + (Ms(s.Total) / sAllFrames).ToString("F1")));
            sAllScripts = sAllDrawing = sAllOutside = 0; sAllFrames = 0;
            foreach (var sum in sSums) sum.Total = 0;
            return text;
        }

        // ms per frame of everything whose name ends like this, since the last Average.
        public static double PerFrame(string what) { return sAllFrames == 0 ? 0 : sSums.Where(s => s.Name.EndsWith(what)).Sum(s => Ms(s.Total)) / sAllFrames; }

        // Since the last time this was asked.
        public static string Overview()
        {
            if (sFrames == 0) return "nothing";
            var text = List(sSums.Where(s => Ms(s.Worst) >= (s.Name.StartsWith("stage") ? 20 : 0.5)).OrderByDescending(s => s.Worst).Select(s => s.Name + " " + Ms(s.Worst).ToString("F1") + " (" + (Ms(s.All) / sFrames).ToString("F2") + ")"));
            foreach (var sum in sSums) sum.Worst = sum.All = 0;
            sFrames = 0;
            return text;
        }

        static string List(IEnumerable<string> all) { var text = string.Join(", ", all.ToArray()); return text == "" ? "nothing" : text; }

        // ---- The stages every frame goes through (Unity's own list), each timed from the one before

        struct Mark { }   // marks our own entries in that list
        static long sMark;

        // Over a hundred of these run in every frame, so each has its own sum at hand instead of looking it up by name.
        static PlayerLoopSystem Marker(string stage)
        {
            var sum = stage == null ? null : Of(stage);
            return new PlayerLoopSystem { type = typeof(Mark), updateDelegate = () => { var from = sMark; sMark = Stopwatch.GetTimestamp(); if (from != 0 && sum != null) Add(sum, sMark - from); } };
        }

        // The game may set its own list again, so this is done anew for every ship.
        public static int WatchStages()
        {
            var count = 0;
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            for (var i = 0; loop.subSystemList != null && i < loop.subSystemList.Length; i++)
            {
                var phase = loop.subSystemList[i];
                if (phase.subSystemList == null || phase.type == null) continue;
                var list = new List<PlayerLoopSystem> { Marker(null) };
                foreach (var stage in phase.subSystemList)
                {
                    if (stage.type == typeof(Mark)) continue;
                    list.Add(stage);
                    list.Add(Marker("stage: " + phase.type.Name + "." + (stage.type == null ? "?" : stage.type.Name)));
                    count++;
                }
                phase.subSystemList = list.ToArray();
                loop.subSystemList[i] = phase;
            }
            PlayerLoop.SetPlayerLoop(loop);
            return count;
        }

        // Parts of the game that could be slow.
        static void Before(out long __state) { __state = Stopwatch.GetTimestamp(); }
        static void AfterMelting(long __state) { Stop("game: melting", __state); }
        static void AfterJoints(long __state) { Stop("game: breaking joints", __state); }
        static void AfterCuts(long __state) { Stop("game: cutting", __state); }
        static void AfterStinger(long __state) { Stop("game: stinger", __state); }
        static void AfterBarge(long __state) { Stop("game: barge", __state); }

        // Outermost, so that what others patch there counts as well.
        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(VaporizationSystem), "OnUpdate", before: "Before", after: "AfterMelting", outermost: true);
            patches.Add(typeof(HierarchyProcessor), "OnRemoveHierarchyJoints", before: "Before", after: "AfterJoints", outermost: true);
            patches.Add(typeof(HierarchyProcessor), "HandleQueuedSplits", before: "Before", after: "AfterCuts", outermost: true);
            patches.Add(typeof(ScalpelController), "UpdateScalpel", before: "Before", after: "AfterStinger", outermost: true);
            patches.Add(typeof(BargeSystem), "OnUpdate", before: "Before", after: "AfterBarge", outermost: true);
        }
    }

    // The end of the frame's scripts, and of its drawing.
    public sealed class FrameEnd : MonoBehaviour
    {
        System.Collections.IEnumerator Start()
        {
            var end = new WaitForEndOfFrame();
            while (true) { yield return end; Timing.Drawn(); }
        }
        void LateUpdate() { Timing.Late(); }
    }
}
