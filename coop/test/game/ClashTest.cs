// Test only. Two players go for the same parts: both hold one, one melts what the other holds, both cut and both melt the same.
// The host picks what to fight over. The joining player goes for whatever the host holds. Grabbing is the game's own, with the
// grab button pressed inside the game.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class ClashTest
    {
        const int LeftHand = 20;
        static bool sGot;
        public static bool Swap;   // the joining player is first, and the host goes for what they hold

        static string At(Vector3 v) { return v.x.ToString("F2") + " " + v.y.ToString("F2") + " " + v.z.ToString("F2"); }

        static int Mask() { return UnityEngine.Object.FindObjectOfType<CuttingController>().RaycastLayerMask.value; }

        // Hands stay closed after the button comes up, so open them too.
        static void LetGo() { BeamTest.LetGo(); UnityEngine.Object.FindObjectOfType<GrabController>().ReleaseHands(true); }

        // Goes to the part and takes hold of it.
        static IEnumerator Grab(Coop coop, StructurePart part, ulong name)
        {
            sGot = false;
            Vector3 at;
            var from = Spot(part, out at);
            if (from == null) yield break;
            var offset = part.transform.InverseTransformPoint(at);
            var relative = from.Value - at;
            var start = Time.time;
            var pressed = false;
            while (Time.time - start < 3 && part != null)
            {
                at = part.transform.TransformPoint(offset);
                BeamTest.Aim(BeamTest.Body(), at + relative, at);
                if (!pressed && Time.time - start > 0.5f) { pressed = true; BeamTest.Press(LeftHand); }
                yield return null;
                var got = coop.Share.InHand();
                if (got == 0) continue;
                sGot = name == 0 || got == name || Sharing.InHand(coop.Share.BodyOf(name));
                if (sGot) yield break;
                LetGo();   // something else was in the way
                yield return Steps.Seconds(0.5f);
                yield break;
            }
            LetGo();
        }

        static Vector3? Spot(StructurePart part, out Vector3 at) { return BeamTest.Spot(part, Mask(), out at, 1.2f, 1.6f, 0.9f); }

        static float sBoth;   // seconds of the last Pull in which another player pulled at the same part

        // Pulls at what is in hand, and notes who has it and where it is.
        static IEnumerator Pull(Coop coop, ulong name, Vector3 way, float seconds, string what, Action<string> say, Func<bool> until)
        {
            var start = Time.time;
            var next = 0f;
            var last = -2;
            sBoth = 0;
            while (Time.time - start < seconds && (until == null || !until()))
            {
                var body = coop.Share.BodyOf(name);
                var part = Cutting.Find(name);
                if (body == null || part == null) { say(what + ": it is gone after " + (Time.time - start).ToString("F1") + " s. " + coop.Share.Leftovers()); yield break; }
                if (Sharing.InHand(body)) BeamTest.Body().velocity = way;
                if (coop.Share.Hold.Both) sBoth += Time.deltaTime;
                var holder = coop.Share.Holder(name);
                if (Time.time - start >= next || holder != last)
                {
                    if (Time.time - start >= next) next += 2;
                    last = holder;
                    say(what + " " + (Time.time - start).ToString("F1") + "s: holder " + holder + ", in my hand " + Sharing.InHand(body) + ", at " + At(part.transform.position) + ", me at " + At(BeamTest.Body().position));
                }
                yield return null;
            }
        }

        public static IEnumerator Run(Coop coop, int seed, Action<string> say)
        {
            BeamTest.Ready();
            foreach (var salvage in new[] { false, true })
            {
                if (coop.Share.Follows != Swap) yield return Second(coop, say); else yield return First(coop, seed, salvage && !Swap, say);
                LetGo();
                yield return Steps.Seconds(4);
            }
            LetGo();
            yield return Steps.Seconds(4);
            say("After fighting over one part: " + coop.Share.Leftovers() + ". " + coop.Share.Summary());

            // The same parts in the same order on both PCs, each with their own cut.
            var random = new System.Random(seed + (coop.Share.Follows ? 1000 : 0));
            var all = Cutting.All().Where(p => p.Value.CuttingTargetable != null && p.Value.CuttingTargetable.IsCuttable && p.Value.Shatterable != null && p.Value.Shatterable.IsInitialized && p.Value.Shatterable.GetMesh() != null).ToArray();
            var cuts = 0;
            foreach (var part in ShareTest.Spread(all, 12, seed * 7))
            {
                yield return Steps.Seconds(0.5f);
                if (part.Value == null || Cutting.Find(part.Key) == null) continue;
                ShareTest.Cut(part.Value, random);
                cuts++;
                if (!coop.Share.Follows && cuts % 3 == 0) Cutting.Ask(new Split { Part = part.Key, Gap = 0.02f, Slices = new[] { new Slice { Normal = new Vec(0, 1, 0) } }, Vaporize = new float[4] });   // and one in the very same frame
            }
            yield return Steps.Seconds(3);
            say("Cut the same parts: " + cuts + " cuts. " + coop.Share.Summary());

            var melted = new List<ulong>();
            foreach (var part in ShareTest.Spread(Cutting.All().Where(p => coop.Share.GroupSize(p.Key) > 0 && coop.Share.GroupSize(p.Key) <= 2).ToArray(), 4, seed * 11))
            {
                if (part.Value == null) continue;
                var melt = coop.Share.Melt(part.Value, 2);
                while (melt.MoveNext()) yield return melt.Current;
                melted.Add(part.Key);
                yield return Steps.Seconds(1);
            }
            yield return Steps.Seconds(5);
            say("Melted the same parts: " + melted.Count(n => Cutting.Find(n) == null) + " of " + melted.Count + " gone. " + coop.Share.Leftovers() + ". " + coop.Share.Summary());
        }

        static bool Explodes(StructurePart part) { return EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent) && part.EntityManager.HasComponent<ExplosiveComponent>(part.Entity); }

        // As if the part touched the furnace, processor or barge.
        public static IEnumerator Salvage(ulong name, Action<string> say, string only = "")
        {
            var enter = AccessTools.Method(typeof(SalvageAcceptorVolumeBase), "OnTriggerEnter");
            foreach (var volume in UnityEngine.Object.FindObjectsOfType<SalvageAcceptorVolumeBase>().Where(v => v.GetType().Name.StartsWith(only)))
            {
                var part = Cutting.Find(name);
                if (part == null) yield break;
                var touch = part.GetComponentInChildren<Collider>();
                if (touch == null) continue;
                say("Into " + volume.name + " (" + volume.GetType().Name + ")");
                enter.Invoke(volume, new object[] { touch });
                yield return Steps.Seconds(3);
            }
        }

        static IEnumerator First(Coop coop, int seed, bool salvage, Action<string> say)
        {
            // Something loose to hold.
            foreach (var part in ShareTest.Spread(Cutting.All().Select(p => p.Value).Where(p => p.BreakableJoint != null).ToArray(), 40, seed * 3))
            {
                if (part == null || part.BreakableJoint == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) continue;
                var commands = new EntityCommandBuffer(Allocator.TempJob);
                try { part.BreakableJoint.BreakAllJoints(BreakableJointComponent.ForceAppliedBy.Grapple, commands); commands.Playback(part.EntityManager); }
                finally { commands.Dispose(); }
                yield return null;
            }
            yield return Steps.Seconds(3);
            coop.Share.Freeze();
            ulong name = 0;
            var tried = 0;
            foreach (var pair in Cutting.All().ToArray())
            {
                var body = coop.Share.BodyOf(pair.Key);
                if (pair.Value == null || body == null || body.isKinematic || body.mass < 5 || body.mass > 1000 || coop.Share.GroupSize(pair.Key) > 2 || Explodes(pair.Value)) continue;
                Vector3 at;
                if (Spot(pair.Value, out at) == null) continue;
                if (tried++ >= 8) break;
                yield return Grab(coop, pair.Value, 0);   // whatever the hand finds there
                if (!sGot) continue;
                name = coop.Share.InHand();
                body = coop.Share.BodyOf(name);
                say("Holding " + Cutting.Find(name).name + " " + name.ToString("x") + ", " + body.mass.ToString("F0") + " kg, " + coop.Share.GroupSize(name) + " parts");
                if (body.mass <= 2000 && !Explodes(Cutting.Find(name))) break;
                name = 0;
                LetGo();
                yield return Steps.Seconds(0.5f);
            }
            if (name == 0) { say("NOTHING to hold, tried " + tried); yield break; }
            yield return Pull(coop, name, new Vector3(0.4f, 0, 0), 12, "1 I was first", say, null);
            say("Two pull at one part: " + sBoth.ToString("F1") + " of 12 s. RESULT " + (sBoth > 8 ? "PASS" : "FAIL"));
            LetGo();
            say("Let go");
            yield return Pull(coop, name, Vector3.zero, 4, "2 let go", say, null);
            var has = coop.Share.Holder(name);
            if (Cutting.Find(name) != null) say("The other one has it once this player has let go: holder " + has + ". RESULT " + (has >= 0 && has != coop.Session.Me ? "PASS" : "FAIL"));
            var part2 = Cutting.Find(name);
            if (part2 != null) yield return Grab(coop, part2, name);
            say("Grabbed it again: " + sGot);
            yield return Pull(coop, name, new Vector3(0.4f, 0, 0), 8, "3 I was second", say, null);
            say("Two pull at one part again: " + sBoth.ToString("F1") + " of 8 s. RESULT " + (!sGot ? "unclear, it didn't get hold of it" : sBoth > 5 ? "PASS" : "FAIL"));
            LetGo();
            yield return Steps.Seconds(1);
            part2 = Cutting.Find(name);
            if (part2 == null) yield break;
            if (salvage)
            {
                say("Salvaging it out of the other's hand, holder " + coop.Share.Holder(name));
                yield return Salvage(name, say);
                yield return Pull(coop, name, Vector3.zero, 4, "4 salvaged", say, null);
                yield break;
            }
            say("Melting it in the other's hand");
            var melt = coop.Share.Melt(part2, 2);
            while (melt.MoveNext()) yield return melt.Current;
            yield return Pull(coop, name, Vector3.zero, 4, "4 melted", say, null);
        }

        static IEnumerator Second(Coop coop, Action<string> say)
        {
            var start = Time.time;
            sGot = false;
            StructurePart part = null;
            while (part == null && Time.time - start < 90) { part = coop.Share.HeldBy(Swap ? coop.Session.Others()[0].Id : 0); yield return null; }
            if (part == null) { say("The first one held NOTHING. RESULT FAIL"); yield break; }
            var name = Cutting.NameOf(part);
            say("The first one holds " + part.name + " " + name.ToString("x"));
            for (var i = 0; i < 3 && !sGot && part != null; i++) yield return Grab(coop, part, name);
            say("Grabbed it too: " + sGot);
            yield return Pull(coop, name, new Vector3(-0.4f, 0, 0), 60, "holding too", say, null);
            say("Two pull at one part: for " + sBoth.ToString("F1") + " s. RESULT " + (!sGot ? "unclear, it didn't get hold of it" : sBoth > 3 ? "PASS" : "FAIL"));
        }
    }
}
