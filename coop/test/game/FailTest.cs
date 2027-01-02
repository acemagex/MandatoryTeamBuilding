// Something of the mod breaks while playing together (src\Core\Features.cs): it is off for that ship and nothing else is, the others hear of
// it, and at the next ship it is back. With fails=1 in the plan. When the host's pay breaks: KeepTest, kept=hostpay.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    static class FailTest
    {
        static readonly FeatureId[] sSettings = { FeatureId.LookSound, FeatureId.LevelMe, FeatureId.Bumping };   // the player may have turned these off

        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        static string Names(IEnumerable<FeatureId> ids) { var all = ids.ToArray(); return all.Length == 0 ? "none" : string.Join(" ", all); }

        // Hosting: every feature fails once. The game and the rest of the mod go on, and in a second ship everything is there again.
        public static IEnumerator Host(Coop coop, LevelAsset.LevelData next, Action<string> say)
        {
            // The hint that shows the key for skipping goes off with the skipping, as it should. So it breaks first: afterwards it couldn't any more.
            var on = coop.Features.All.Where(coop.Features.IsOn).OrderBy(id => id == FeatureId.SkipHint ? 0 : 1).ToArray(); var not = coop.Features.All.Except(on).ToArray();
            say("On in this ship: " + Names(on) + ". Not on: " + Names(not) + Verdict(on.Length > 0 && !not.Except(sSettings).Any()));
            var failed = new List<FeatureId>();
            foreach (var id in on)
            {
                coop.Features.TestFail = id;
                yield return Steps.Seconds(1);
                failed.Add(id);
                var told = coop.TellingOf(FeatureNames.Of(id)); var others = on.Except(failed).Where(o => !coop.Features.IsOn(o)).ToArray();
                say("Failed on purpose, " + id + ": still on " + coop.Features.IsOn(id) + ", the player was told " + told + ", others that went off with it: " + Names(others) + Verdict(!coop.Features.IsOn(id) && told && others.Length == 0));
            }
            yield return Steps.Seconds(5);
            var state = GameSession.CurrentGameState;
            say("Without all of them: sharing " + (coop.Share == null ? "gone" : "still there") + ", grappling " + (coop.Catch == null ? "gone" : "still there") + ", connected " + coop.Connected + ", players shown " + coop.VisibleCount + ", state " + state
                + Verdict(coop.Share == null && coop.Catch == null && coop.Connected && coop.VisibleCount > 0 && state == GameSession.GameState.Gameplay));

            var before = coop.Visit;
            SceneLoader.Instance.TearDownAndLoadLevelAsync(next, new ShipPreview.OptionalCreateParams(), false);
            for (var limit = Time.realtimeSinceStartup + 180; coop.Visit == before || !coop.ShipReady || Game.Loading || coop.VisibleCount == 0; )
            {
                if (Time.realtimeSinceStartup > limit) throw new TimeoutException("The second ship didn't load");
                yield return null;
            }
            yield return Steps.Seconds(3);
            var gone = on.Where(id => !coop.Features.IsOn(id)).ToArray();
            say("In the next ship, still off: " + Names(gone) + Verdict(gone.Length == 0));
            // The stand-in says what it heard, in numbers, and that something broke on its own PC.
            var heard = (Talk.Lines.LastOrDefault(l => l.Contains(": Heard")) ?? "").Split(' ');
            var missing = on.Where(id => !heard.Contains(((byte)id).ToString())).ToArray();
            say("The other player never heard of: " + Names(missing) + Verdict(missing.Length == 0));
            var theirs = coop.TellingOf("'s PC, grappling and tethering players doesn't work with"); var same = coop.TellingOf("has loaded the same ship");
            say("Told that grappling broke on the other player's PC " + theirs + ", that they have the same ship " + same + Verdict(theirs && same && coop.Features.IsOn(FeatureId.Grappling)));
            yield return Steps.Seconds(8);   // it asks for ten cuts by then
            say("Changes to this ship: " + (coop.Share == null ? "not shared" : coop.Share.Log.Steps + " steps") + Verdict(coop.Share != null && coop.Share.Log.Steps > 0));

            coop.Features.TestFail = FeatureId.Pings;
            yield return Steps.Seconds(1);
            var again = coop.Features.MayNext(FeatureId.Pings); var said = coop.TellingOf("Off until you restart the game");
            say("Pings failed a second time: may start in the next ship " + again + ", the player was told " + said + Verdict(!again && said));

            // Without the pay the others' shifts don't end with this one, and the stand-in works on. So they get their own copy.
            coop.Features.TestFail = FeatureId.Pay;
            yield return Steps.Seconds(2);
            var shared = coop.Share != null;
            Main.EventSystem.Post(LevelCompleteEvent.GetEvent());
            for (var until = Time.realtimeSinceStartup + 10; GameSession.CurrentGameState != GameSession.GameState.GameComplete && Time.realtimeSinceStartup < until; ) yield return null;
            yield return Steps.Seconds(2);
            var next2 = coop.Features.MayNext(FeatureId.Sharing); var toldThem = coop.TellingOf("Off until the next ship, because of an error: " + FeatureNames.Of(FeatureId.Sharing));
            say("The shift over without the pay, " + GameSession.CurrentGameState + ": the ship was shared " + shared + ", is now " + (coop.Share != null) + ", in the next one " + next2 + ", the player was told " + toldThem
                + Verdict(shared && GameSession.CurrentGameState == GameSession.GameState.GameComplete && coop.Share == null && next2 && toldThem && coop.Connected));
        }

        // Joining: the stand-in's sharing breaks after 20 seconds, and it answers to nothing that is about the ship any more.
        public static IEnumerator Guest(Coop coop, Action<string> say)
        {
            var rules = coop.RuleChanges; var followed = coop.Share.Follows;
            for (var until = Time.realtimeSinceStartup + 90; !coop.HostIsWithout(FeatureId.Sharing); )
            {
                if (Time.realtimeSinceStartup > until) throw new TimeoutException("Nobody said that the host's sharing is off");
                yield return null;
            }
            yield return Steps.Seconds(1);
            var told = coop.TellingOf("cuts and moved parts aren't shared until the next ship: everyone works on their own copy of the ship.");
            say("The host's sharing broke: this player followed " + followed + ", follows now " + coop.Share.Follows + ", was told " + told + Verdict(followed && !coop.Share.Follows && told));
            say("From the host: rules changed " + (coop.RuleChanges - rules) + " times, a problem report asked for " + coop.TellingOf("The host reported a problem") + Verdict(coop.RuleChanges > rules && coop.TellingOf("The host reported a problem")));
            int steps = coop.Share.Log.Steps, parts = Cutting.All().Count();
            yield return ShareTest.Act(coop, 1, say);   // cuts, pulls, melts and throws, as a host does
            yield return Steps.Seconds(5);
            var now = Cutting.All().Count();
            say("On their own copy: " + (coop.Share.Log.Steps - steps) + " changes, " + parts + " parts before and " + now + " now, still connected " + coop.Connected + ", players shown " + coop.VisibleCount
                + Verdict(coop.Share.Log.Steps > steps && now != parts && coop.Connected && coop.VisibleCount > 0));
        }
    }
}
