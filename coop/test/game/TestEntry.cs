// What ShipCoop.dll starts when there is a plan for a test (src\TestRun.cs).
using System;
using BepInEx.Logging;
using HarmonyLib;

namespace ShipCoop
{
    public sealed class TestEntry : TestRun
    {
        bool Asks(string line) => Array.IndexOf(Plan, line) >= 0;

        bool Played => Asks("role=play");                     // somebody plays, and nothing is tested
        bool ByHand => Played || Asks("byhand=1");            // or a test starts it in the same way

        public override void Protect(Harmony harmony)
        {
            if (Asks("hidden=1")) HiddenRun.Begin(harmony);
            if (ByHand || Asks("career=1")) CareerTest.Protect(harmony, Folder);
        }

        public override string Saves => CareerTest.Folder;
        public override bool Prepares => ByHand || Asks("prepare=1");
        public override void Begin(Coop coop, ManualLogSource log)
        {
            if (Played) coop.gameObject.AddComponent<HandPlay>().Begin(coop, Folder, Plan);
            else coop.gameObject.AddComponent<AutoTest>().Begin(coop, log, Folder);
        }
    }
}
