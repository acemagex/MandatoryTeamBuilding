// Why a joining player's game gets slower (B-013): the same ship alone, hosting and joining, with the same things done to it.
// Joining, it also puts groups on the barge that this game never counts, and compares frames with and without Barge.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    static class BargeTest
    {
        const int Cuts = 60;
        static readonly int[] Amounts = { 47, 150 };   // parts on the barge: the average of the 0.17.2 play test's biggest ship, and a lot more

        static EntityManager Manager { get { return World.DefaultGameObjectInjectionWorld.EntityManager; } }

        sealed class Result { public double Frame, Stage, Barge, Refused; }

        static IEnumerator Measure(string what, float seconds, Action<string> say, Result result)
        {
            var ms = new List<float>();
            var refused = Campaign.Blocked;
            Timing.Average();   // starts counting again
            yield return ShipSize.Frames(seconds, ms);
            result.Frame = ms.Count == 0 ? 0 : ms.Average();
            result.Stage = Timing.PerFrame("SimulationSystemGroup"); result.Barge = Timing.PerFrame("game: barge");
            result.Refused = ms.Count == 0 ? 0 : (Campaign.Blocked - refused) / (double)ms.Count;
            say("BARGE " + what + ": simulation " + result.Stage.ToString("F2") + " ms, barge " + result.Barge.ToString("F2") + " ms, refused " + result.Refused.ToString("F1") + " a frame. " + ShipSize.Sum("Frames", ms));
        }

        // Whole groups that the barge would take, always in the same order, until there are this many parts.
        static List<StructurePart> Pick(int parts, bool counted)
        {
            var manager = Manager;
            var groups = new List<Entity>(); var of = new Dictionary<Entity, List<StructurePart>>();
            foreach (var one in Cutting.All())
            {
                var part = one.Value;
                if (!part.IsPartOfGroup || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent) || !EntityBlueprintComponent.IsValid(part.Group.EntityBlueprintComponent)) continue;
                var group = part.Group.EntityBlueprintComponent.Entity;
                if (!manager.Exists(group) || !manager.Exists(part.Entity) || !manager.HasComponent<HierarchyMember>(part.Entity)) continue;
                if (counted ? !manager.HasComponent<BBI.Unity.Game.Salvaged>(group) : manager.HasComponent<BBI.Unity.Game.Salvaged>(group) || !manager.HasComponent<SalvageableComponent>(group)) continue;
                if (!counted && (!manager.GetComponentData<SalvageableComponent>(group).CanBeBargeSalvaged || SalvageBlockerService.Instance.IsBargeBlocked(part.Entity, false))) continue;
                List<StructurePart> list;
                if (!of.TryGetValue(group, out list)) { of[group] = list = new List<StructurePart>(); groups.Add(group); }
                list.Add(part);
            }
            var picked = new List<StructurePart>();
            foreach (var group in groups) { if (picked.Count >= parts) break; picked.AddRange(of[group]); }
            return picked;
        }

        // What the game does when a part enters the barge (BargeForceVolume), without moving it there.
        static int Put(int parts)
        {
            var manager = Manager; var put = 0;
            foreach (var part in Pick(parts, false)) if (!manager.HasComponent<InBarge>(part.Entity)) { manager.AddComponentData(part.Entity, new InBarge()); put++; }
            return put;
        }

        public static IEnumerator Run(Coop coop, string role, Action<string> say)
        {
            var joining = role == "joining"; var result = new Result();
            say("BARGE " + role + ": " + Cutting.All().Count() + " parts, screen " + Screen.width + "x" + Screen.height + ", vsync " + QualitySettings.vSyncCount + ", limit " + Application.targetFrameRate);
            yield return Steps.Seconds(5);
            yield return Measure(role + ", untouched", 6, say, result);
            if (!joining)
            {
                yield return Steps.Seconds(5);   // the joining player's own measuring ends before the first cut reaches them
                var random = new System.Random(7); var parts = ShipSize.Cuttable().OrderBy(p => Cutting.NameOf(p)).ToArray();
                for (var i = 0; i < Cuts && i < parts.Length; i++)
                {
                    var part = parts[(int)((long)i * parts.Length / Math.Min(Cuts, parts.Length))];
                    try { if (part != null && part.Shatterable != null && part.Shatterable.GetMesh() != null) ShipSize.Split(part, random); } catch (Exception e) { say("BARGE a cut failed: " + e.Message); }
                    yield return Steps.Seconds(0.1f);
                }
                yield return Steps.Seconds(6);
                yield return Measure(role + ", after " + Cuts + " cuts", 6, say, result);
                say("BARGE " + role + ": put " + Put(Amounts[0]) + " parts on the barge");
                yield return Steps.Seconds(2);
                yield return Measure(role + ", with those on the barge", 6, say, result);
                say("BARGE " + role + ": counted " + Pick(int.MaxValue, true).Count + " parts in groups");
                yield break;
            }

            // The stand-in sends what the host's game did, at the same pace.
            var steps = -1; var quiet = Time.realtimeSinceStartup; var limit = Time.realtimeSinceStartup + 150;
            while (Time.realtimeSinceStartup < limit && (coop.Share.Log.Steps == 0 || Time.realtimeSinceStartup - quiet < 20))
            {
                if (coop.Share.Log.Steps != steps) { steps = coop.Share.Log.Steps; quiet = Time.realtimeSinceStartup; }
                yield return null;
            }
            say("BARGE joining: " + steps + " changes from the host, counted " + Pick(int.MaxValue, true).Count + " parts in groups. " + Campaign.Summary());
            yield return Measure("joining, after the host's cuts", 6, say, result);
            var good = true;
            foreach (var amount in Amounts)
            {
                Barge.On = false;
                say("BARGE joining: put " + Put(amount) + " more parts on the barge, " + amount + " wanted");
                yield return Steps.Seconds(2);
                Result without = new Result(), with = new Result();
                const int Rounds = 4;
                for (var i = 0; i < Rounds; i++)
                    foreach (var on in new[] { i % 2 == 1, i % 2 == 0 })   // each goes first as often
                    {
                        Barge.On = on;
                        yield return Steps.Seconds(0.5f);
                        yield return Measure("joining, " + amount + " on the barge, " + (on ? "with" : "without") + " the fix", 3, say, result);
                        var sum = on ? with : without;
                        sum.Frame += result.Frame / Rounds; sum.Stage += result.Stage / Rounds; sum.Barge += result.Barge / Rounds; sum.Refused += result.Refused / Rounds;
                    }
                var fewer = without.Refused > 1 && with.Refused < without.Refused / 10 && with.Barge < without.Barge / 2;
                good &= fewer;
                say("BARGE RESULT " + amount + " parts, without and with the fix: frame " + without.Frame.ToString("F2") + " and " + with.Frame.ToString("F2") + " ms, simulation " + without.Stage.ToString("F2") + " and " + with.Stage.ToString("F2") +
                    " ms, barge " + without.Barge.ToString("F2") + " and " + with.Barge.ToString("F2") + " ms, refused " + without.Refused.ToString("F1") + " and " + with.Refused.ToString("F2") + " a frame. " + (fewer ? "PASS" : "FAIL"));
            }
            Barge.On = true;
            say("BARGE RESULT the asking stops and the barge takes under half the time: " + (good ? "PASS" : "FAIL") + ". Asks let through " + Barge.Asked + ", held back " + Barge.Held);
        }
    }
}
