// Offline tests of small parts that stand by themselves.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("small")]
        static void SmallGroup()
        {
            Test("what might bring the game down is given up when the game went down twice in a row meanwhile, and not at the first time", AttemptCounts);
            Test("a host's ship is known for as long as the game has it, and isn't kept in memory for that", WeakSetLetsGo);
            Test("a Steam lobby whose player cancelled before it was there is left, also when they have asked for another one since", LobbyAsked);
            Test("whoever joins later hears of a fuel line's press between the right changes to the ship, once, and not when it was turned back", PressesTold);
            Test("a dead body that hits a player counts once, and not once for each limb", BodyHitsOnce);
        }

        // As in a guest's log: three limbs of one body at 14 to 16 m/s, which took 88 health instead of 34.
        static void BodyHitsOnce()
        {
            object body = new object(), half = new object(); var hits = new BodyHits();
            Check(!hits.Again(body, 9.9) && !hits.Again(body, 10), "the hard touch after a light one"); hits.Hurt(body, 10);
            Check(hits.Again(body, 10) && hits.Again(body, 10.05), "its other limbs count again");
            Check(!hits.Again(half, 10.05), "another piece doesn't count"); hits.Hurt(half, 10.05);
            Check(hits.Again(body, 10.4) && hits.Again(half, 10.4), "one of two is forgotten too early");
            Check(!hits.Again(body, 10.52) && hits.Again(half, 10.52), "each has its own time"); hits.Hurt(body, 10.52);
            Check(hits.Again(body, 10.9), "a second hit isn't one of its own"); Check(!hits.Again(body, 3), "the clock went back");
        }

        static void AttemptCounts()
        {
            var file = Path.Combine(Path.GetTempPath(), "shipcoop-attempt-" + Guid.NewGuid().ToString("N") + ".txt");
            Attempt game = null;
            // One start of the game: what it hears of the ones before, as "how often" and whether the last one was one of them.
            string Start() { game = new Attempt(file); var times = game.Down(out var now); return times + (now ? " now" : ""); }
            try
            {
                Check(Start() == "0", "it began with something");
                game.End();                                      // closed before anything began
                Check(Start() == "0", "closing the game counted");
                game.Begin(); game.End();                        // it went well
                Check(Start() == "0" && !File.Exists(file), "going well counted");
                game.Begin();                                    // and down it goes
                Check(Start() == "1 now", "the first time");
                game.End();                                      // a start in which it never came so far
                Check(Start() == "1", "a start without it made it forget, or counted as another time");
                game.Begin();
                Check(Start() == "2 now", "the second time in a row");
                game.Forget();
                Check(Start() == "0", "it was given up, so turned on again by hand it begins anew");
                game.Begin(); Start(); game.Begin(); game.End();   // down once, and then it went well
                Check(Start() == "0", "it went well after that, so it isn't in a row any more");
                File.WriteAllText(file, "Preparing the cutter's effects");   // as mod 0.53.0 and before wrote it
                Check(Start() == "1 now", "an older mod's file");
            }
            finally { File.Delete(file); }
        }

        static void PressesTold()
        {
            Use Press(ulong part, byte step) => new Use { Visit = AShip, Part = part, Which = 9, Step = step };
            string Told(EarlierPresses all, int changes) => string.Join(" ", all.After(changes).Select(u => u.Part + "." + u.Step).ToArray());
            var host = new EarlierPresses();
            host.Add(0, Press(5, 1), true); host.Add(0, Press(5, 2), true);   // a plain press makes both steps in one frame
            host.Add(3, Press(6, 1), true); host.Add(3, Press(7, 1), false); host.Add(8, Press(7, 1), false); host.Add(9, Press(6, 1), true);
            Check(Told(host, 0) == "5.1 5.2" && Told(host, 3) == "6.1", "told after no change: " + Told(host, 0) + ", after three: " + Told(host, 3));
            Check(Told(host, 1) == "" && Told(host, 8) == "" && Told(host, 9) == "" && host.Count == 3, "one that was pressed twice is as it was before, and one that works only once is told once");
            var back = new EarlierPresses();   // someone who comes back to the ship that they still have
            back.Add(1, Press(5, 1), true);
            Check(back.Has(Press(5, 1)) && !back.Has(Press(5, 2)) && !back.Has(Press(6, 1)), "what they have already is done once more, or the rest isn't");
        }

        static void LobbyAsked()
        {
            var steam = new LobbyAsk();
            var first = steam.New();
            Check(steam.Counts(first) && !steam.Leaves(first, 71), "the answer that is waited for");
            steam.Cancel();
            Check(!steam.Counts(first) && steam.Leaves(first, 71), "cancelled, and nothing asked since");
            var second = steam.New();
            Check(steam.Leaves(first, 71) && steam.Counts(second) && !steam.Leaves(second, 72), "cancelled, and hosted again at once: the first lobby stays behind empty");
            steam.Cancel();
            var join = steam.New(80); steam.Cancel(); var again = steam.New(80);
            Check(!steam.Counts(join) && !steam.Leaves(join, 80), "asked for the same lobby again: the late answer takes them out of it");
            Check(steam.Counts(again), "the second question for the same lobby");
            steam.Cancel(); steam.New(81);
            Check(steam.Leaves(again, 80), "asked for another one since");
            Check(!steam.Leaves(again, 0), "there is no lobby to leave");
        }

        static void WeakSetLetsGo()
        {
            var known = new WeakSet<byte[]>(); var mine = new byte[8];
            known.Add(mine); known.Add(mine); known.Add(null);
            Check(known.Contains(mine) && known.Count == 1, "one that is held: " + known.Count);
            Check(!known.Contains(new byte[8]) && !known.Contains(null), "another one that looks the same, or none");
            Forgotten(known);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Check(known.Count == 1 && known.Contains(mine), "nobody holds the other ones any more, and still there are " + known.Count);
            GC.KeepAlive(mine);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]   // so that nothing of it is left on the stack
        static void Forgotten(WeakSet<byte[]> known) { for (var i = 0; i < 20; i++) known.Add(new byte[8]); }
    }
}
