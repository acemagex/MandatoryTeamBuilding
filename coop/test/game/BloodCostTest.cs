// Test only. What blood costs, alone in a ship (run Senses 154): a frame with as much of it as there can ever be, next to one without any, and whether a frame takes longer when a limb comes off.
// The look of 0.53.0 is measured by the same run on 89df053, where it waits 25 s and asks for no shapes.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Set = ShipCoop.Dials.Blood;

namespace ShipCoop
{
    static class BloodCostTest
    {
        enum What { Nothing, Old, Frozen, Fresh }
        static readonly string[] sNames = { "nothing", "600 drops that have flown for a while, and 100 stains", "600 frozen ones, and 100 stains", "the same with a body cut in two and an arm coming off again and again" };
        const int Rounds = 4;
        static uint sSeed;

        public static IEnumerator Run(Coop coop, string folder, Action<string> say)
        {
            for (var end = Time.realtimeSinceStartup + 60; !OurBlood.Ready && Time.realtimeSinceStartup < end;) yield return null;
            var level = Ends.Level; if (OurBlood.Ready) yield return OurBloodTest.Shapes();   // without them this would measure single drops
            say("BLOOD COST ready: " + (BloodLook.All ? "PASS" : "FAIL") + ", " + BloodLook.Told); if (!BloodLook.All) { Ends.Level = level; yield break; }
            yield return Steps.Seconds(25);   // as the run on 89df053 does: the first seconds after loading aren't like the others, and the first limb comes only once

            int sync = QualitySettings.vSyncCount, limit = Application.targetFrameRate; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            foreach (var dial in new[] { Set.Most, Set.Stains, Set.StainsEach }) Dials.List.Turn(dial, dial.Most);
            var layer = 0; while (layer < 31 && (OurBlood.Solid & 1 << layer) == 0) layer++;
            var eyes = LynxCameraController.MainCameraTransform; var paint = OurBlood.Plain(new Color(0.5f, 0.5f, 0.5f), 0.3f); var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.layer = layer; wall.GetComponent<MeshRenderer>().sharedMaterial = paint;
            wall.transform.SetPositionAndRotation(Ahead(3.2f), eyes.rotation); wall.transform.localScale = new Vector3(5, 3, 0.1f); var lamp = OurBloodTest.Lamp();

            // The first blood of this game: what the graphics card has never drawn before may cost a frame of its own. Later there is no way back to that.
            var calm = new List<float>(); yield return Longest(1, calm); Off(true); Off(false); var first = new List<float>(); yield return Longest(2.5f, first);
            say("BLOOD COST the first time that a limb comes off in this game: the longest frame before " + calm[0].ToString("F1") + " ms, and of the 2.5 s after it, in which the first drops land, " + first[0].ToString("F1") + ". RESULT only written down");

            // By turns with nothing, so that whatever else happens on the PC meets both.
            var frames = sNames.Select(n => new List<float>()).ToArray(); var ours = new double[sNames.Length]; var there = new string[sNames.Length]; var spurts = 0;
            for (var round = 0; round < Rounds; round++)
                for (var what = What.Nothing; what <= What.Fresh; what++)
                {
                    OurBlood.Now.Clear(); if (what != What.Nothing) yield return Fill(what);
                    yield return Steps.Seconds(0.6f); Timing.Average(); var next = 0f;
                    for (float gone = 0; gone < 1.5f; gone += Time.unscaledDeltaTime)
                    {
                        if (what == What.Fresh && gone >= next) { next += 0.7f; Fresh(); } else if (what != What.Nothing) Full(what);
                        yield return null; frames[(int)what].Add(Time.unscaledDeltaTime * 1000); spurts = Math.Max(spurts, OurBlood.SpurtsShown);
                    }
                    ours[(int)what] += Timing.PerFrame("showing players") / Rounds; there[(int)what] = OurBlood.Now.Flying + " drops, " + OurBlood.Now.Stained + " stains, " + OurBlood.RedShown + " red things drawn";
                }
            say("BLOOD COST with spurts: " + (spurts >= 7 ? "PASS" : "FAIL") + ", up to " + spurts + " drawn at once");
            var none = Middle(frames[0]);
            for (var n = 0; n < sNames.Length; n++) say("BLOOD COST " + sNames[n] + ": " + Middle(frames[n]).ToString("F2") + " ms a frame, " + (Middle(frames[n]) - none).ToString("F2") + " more; what we do in a frame " + ours[n].ToString("F2") + " ms, " + (ours[n] - ours[0]).ToString("F2") + " more. Middle of " + frames[n].Count + " frames, at the end " + there[n] + ". RESULT only written down");

            // The longest frame of the second after a limb came off, next to the second before it.
            var before = new List<float>(); var after = new List<float>(); OurBlood.Now.Clear(); yield return Steps.Seconds(1);
            for (var time = 0; time < 8; time++)
            {
                OurBlood.Now.Clear(); yield return Steps.Seconds(0.4f); yield return Longest(1, before); Off(time % 2 == 0); yield return Longest(1, after);
            }
            say("BLOOD COST when a limb comes off, the longest frame of the second before and of the second after, ms: " + string.Join(", ", before.Select((b, i) => b.ToString("F1") + "/" + after[i].ToString("F1"))) + ". In the middle " + Middle(before).ToString("F1") + " and " + Middle(after).ToString("F1") + ". RESULT only written down");

            OurBlood.Now.Clear(); QualitySettings.vSyncCount = sync; Application.targetFrameRate = limit; Dials.List.Reset(); Ends.Level = level; UnityEngine.Object.Destroy(wall); UnityEngine.Object.Destroy(paint); if (lamp != null) UnityEngine.Object.Destroy(lamp);
        }

        static IEnumerator Longest(float seconds, List<float> to)
        {
            var most = 0f; for (float gone = 0; gone < seconds; gone += Time.unscaledDeltaTime) { yield return null; most = Mathf.Max(most, Time.unscaledDeltaTime * 1000); }
            to.Add(most);
        }

        static float Middle(List<float> all) => all.Count == 0 ? 0 : all.OrderBy(t => t).ElementAt(all.Count / 2);
        static Vector3 Ahead(float metres, float right = 0, float up = 0) { var eyes = LynxCameraController.MainCameraTransform; return eyes.position + eyes.rotation * new Vector3(right, up, metres); }

        // The stains first, from close to the wall, and then what flies.
        static IEnumerator Fill(What what)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            for (var n = 0; n < 30 && OurBlood.Now.Stained < 100; n++) { OurBlood.Make(Spill.Limb, Ahead(2.6f, n % 6 * 0.5f - 1.25f, n / 6 % 4 * 0.4f - 0.6f), eyes.forward, 1, true, ++sSeed); yield return Steps.Seconds(0.05f); }
            yield return Steps.Seconds(0.8f); if (what != What.Fresh) Full(what); else Fresh();
        }

        // Up to 600 again: some land, and some go too far.
        static void Full(What what)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            while (OurBlood.Now.Flying < 560) OurBlood.Make(Spill.Impact, Ahead(1.6f, sSeed % 5 * 0.4f - 0.8f, sSeed / 5 % 3 * 0.4f - 0.4f), eyes.up - eyes.forward * 0.3f, 1, what != What.Frozen, ++sSeed);
        }

        static void Fresh() { Off(true); Off(false); Full(What.Fresh); }

        static void Off(bool half)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            OurBlood.Make(half ? Spill.Saw : Spill.Limb, Ahead(1.8f, half ? -0.4f : 0.4f), eyes.up, 1, true, ++sSeed); OurBlood.Make(Spill.Shreds, Ahead(1.8f, half ? -0.4f : 0.4f), eyes.up, 1, true, ++sSeed);
        }
    }
}
