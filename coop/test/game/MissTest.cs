// Test only. Joining, with -Misses: the stand-in host leaves out a change to the ship. With 1 it answers when this player asks for it, with 2
// only when they load the ship again.
using System;
using System.Collections;
using UnityEngine;

namespace ShipCoop
{
    static class MissTest
    {
        public static IEnumerator Run(Coop coop, bool answers, Action<string> say)
        {
            var share = coop.Share;
            var end = Time.realtimeSinceStartup + 60;
            while (share.TimesAsked == 0 && Time.realtimeSinceStartup < end) yield return null;
            if (share.TimesAsked == 0) { say("NOTHING was missing. RESULT FAIL"); yield break; }
            var start = Time.realtimeSinceStartup; var from = share.Log.Steps;
            say("A change is missing after " + from);
            end = start + (answers ? 15 : 120);
            Func<bool> mended = () => coop.Share != null && coop.Share.Follows && (answers || coop.Share != share) && !coop.Share.Misses && coop.Share.Log.Steps > from;
            while (!mended() && Time.realtimeSinceStartup < end) yield return null;
            say((answers ? "It came when it was asked for" : "The ship was loaded again") + ": " + mended() + ", after " + (Time.realtimeSinceStartup - start).ToString("F1") + " s, ships loaded for it: " + coop.Flow.Reloads
                + ". RESULT " + (mended() && coop.Flow.Reloads == (answers ? 0 : 1) ? "PASS" : "FAIL"));
        }
    }
}
