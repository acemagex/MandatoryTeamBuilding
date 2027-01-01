// Test only. Pings, being pushed by explosions, and players grappling each other, with the stand-in player taking orders.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using BBI.Unity.Game;
using HarmonyLib;
using Unity.Entities;
using UnityEngine;
using Act = BBI.Unity.Game.GameplayActions.GameplayActionSet;

namespace ShipCoop
{
    static class PlayTest
    {
        static void Order(Coop coop, int what, Vector3 where)
        {
            coop.Session.Send(Msg.Mark, new Mark { Visit = coop.Visit, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = new Vec(where.x, where.y, where.z), Normal = new Vec(what, 0, 0) } }.ToBytes());
        }

        // ---- Two real games: one runs the tests above, the other does what the stand-in player would.

        const int Ready = 100, Over = 9;

        // The one who gives the orders waits until the other is there to take them.
        public static IEnumerator Await(Coop coop, Action<string> say)
        {
            var ready = false;
            coop.TestMark = (from, mark) => { if (mark.At.Part != ulong.MaxValue) return false; ready |= mark.At.Normal.X == Ready; return true; };
            var start = Time.realtimeSinceStartup;
            while (!ready && Time.realtimeSinceStartup - start < 150) yield return null;
            coop.TestMark = null;
            say(ready ? "The other PC is ready for orders" : "The other PC never got ready. RESULT FAIL");
            Order(coop, 0, Vector3.zero);   // heard you
            yield return Steps.Seconds(1);
        }

        public static void Dismiss(Coop coop) { Order(coop, Over, Vector3.zero); }

        // Orders 1 to 3 and 34, as for the stand-in, on a real player with the real grapple.
        public static IEnumerator Obey(Coop coop, Action<string> say)
        {
            BeamTest.Ready();
            var body = BeamTest.Body();
            var order = -1; var stand = Vector3.zero; var boss = -1; var news = false;
            coop.TestMark = (from, mark) =>
            {
                if (mark.At.Part != ulong.MaxValue)
                {
                    coop.Marks.Receive(from, mark);
                    say("Their ping: " + (mark.On ? "on " + coop.Marks.What(from) + ", known here " + (mark.At.Part == 0 || coop.Marks.Has(from)) + Verdict(coop.Marks.Has(from)) : "taken away" + Verdict(!coop.Marks.Has(from))));
                    if (from == boss) coop.Session.Send(Msg.Mark, mark.ToBytes());   // point at the same thing. Two of these would answer each other without end
                    return true;
                }
                if (mark.At.Normal.X == Ready) return true;
                order = (int)mark.At.Normal.X; boss = from; news = true;
                stand = new Vector3(mark.At.Point.X, mark.At.Point.Y, mark.At.Point.Z);
                return true;
            };
            var start = Time.realtimeSinceStartup; var nextCall = 0f; var since = 0f; var nextGrab = 0f; var pressed = false; var health = Health();
            int breaks = 0, shocks = 0;
            Catching.TestTap = () => false;
            while (order != Over && Time.realtimeSinceStartup - start < 300 && coop.Catch != null && coop.Session != null && coop.Session.State == Link.Connected)
            {
                yield return null;
                var now = Time.realtimeSinceStartup;
                var it = coop.Catch;
                if (it == null) break;
                if (order < 0) { if (now > nextCall) { nextCall = now + 1; Order(coop, Ready, Vector3.zero); } continue; }
                if (news)
                {
                    news = false; since = now; nextGrab = now + 1;
                    if (pressed) { pressed = false; BeamTest.LetGo(); }
                    say("Order " + order + (order == 0 ? "" : ", stand at " + stand));
                    if (order == 3 || order == 34) AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(UnityEngine.Object.FindObjectOfType<EquipmentController>(), new object[] { EquipmentController.Equipment.GrappleHook });
                    if (order == 2) { var next = 0f; var caught = 0f; Catching.TestTap = () => { if (caught == 0) caught = Time.realtimeSinceStartup; if (Time.realtimeSinceStartup < caught + 1 || Time.realtimeSinceStartup < next) return false; next = Time.realtimeSinceStartup + 0.125f; return true; }; }
                    else Catching.TestTap = () => false;
                }
                if (it.Breaks > breaks) { breaks = it.Breaks; say("I broke free, they spark " + it.Sparking + ", health " + health + " then " + Health() + Verdict(it.Sparking > 0 && Health() == health)); }
                if (it.Shocks > shocks) { shocks = it.Shocks; say("They broke free and shocked me, health " + health + " then " + Health() + Verdict(Health() == health)); if (pressed) { pressed = false; BeamTest.LetGo(); } if (order == 3 || order == 34) order = 1; }
                if (order == 0 || it.Held || Array.IndexOf(coop.Visible(), boss) < 0) continue;
                BeamTest.Aim(body, stand, it.Chest(boss));
                if ((order != 3 && order != 34) || it.Stunned || now < nextGrab) continue;
                if (!pressed) { pressed = true; nextGrab = now + 1; BeamTest.Press(10, order == 3 ? 11 : -1); }   // 11: reels them in
                else if (it.Victim < 0) { pressed = false; nextGrab = now + 0.5f; BeamTest.LetGo(); say("The grapple missed them, trying again"); }
            }
            BeamTest.LetGo();
            Catching.TestTap = null;
            coop.TestMark = null;
            say("Orders done after " + (Time.realtimeSinceStartup - start).ToString("F0") + " s: broke free " + breaks + ", shocked " + shocks + ", last order " + order + Verdict(order == Over));
        }

        // Nothing gets through for a while. Both PCs have to notice, find each other again and agree on the ship.
        public static IEnumerator Dropout(Coop coop, float seconds, Action<string> say)
        {
            if (coop.Session.Rough == null) { say("Dropout: needs rough= in the plan. RESULT FAIL"); yield break; }
            var start = Time.realtimeSinceStartup;
            coop.Session.Rough.GapNow(seconds);
            say("Dropout of " + seconds + " s begins");
            while (coop.Session.State == Link.Connected && Time.realtimeSinceStartup - start < seconds + 10) yield return null;
            var lost = coop.Session.State != Link.Connected; var noticed = Time.realtimeSinceStartup - start;
            // Something the other PC has to catch up on.
            var parts = ShareTest.Spread(Cutting.All().Where(p => coop.Share.GroupSize(p.Key) > 0 && coop.Share.GroupSize(p.Key) <= 2).ToArray(), 3, 5);
            if (coop.Session.IsHost) foreach (var part in parts) if (part.Value != null) yield return coop.Share.Melt(part.Value, 0.5f);
            while (coop.VisibleCount == 0 && Time.realtimeSinceStartup - start < seconds + 120) yield return null;
            say("Dropout: " + (lost ? "noticed after " + noticed.ToString("F1") + " s, " : "not noticed, ") + (coop.VisibleCount > 0 ? "the other player is back in the ship " + (Time.realtimeSinceStartup - start - seconds).ToString("F1") + " s after it ended" : "the other player did NOT come back") + Verdict(lost == seconds > 10 && coop.VisibleCount > 0));
        }

        // Nobody on the grapple: then the right mouse button is for tethers. Pressed on them and let go over a part, it ties them to it. Pressed on them again, it lets them go. It throws nobody.
        // The other tests want room, so they stand far from the ship. If no part is near enough there, both go beside the ship for this, and back.
        static IEnumerator Ties(Coop coop, Rigidbody body, Vector3 here, Vector3 there, Func<Vector3> chest, Action<string> say)
        {
            var home = here; var found = Beside(here, chest(), out var part);
            var middles = found ? new Vector3[0] : Cutting.All().Select(p => p.Value.GetComponentInParent<Rigidbody>()).Where(b => b != null).Distinct().OrderByDescending(b => b.mass).Take(5).Select(b => b.worldCenterOfMass).ToArray();   // the heaviest: a small one drifts away from the aim
            foreach (var middle in middles)
            {
                var to = (middle - home).normalized;
                if (!Physics.Raycast(home, to, out part, 300, ~0, QueryTriggerInteraction.Ignore) || !Open(part.point - to * 8, out here, out var free)) continue;
                Order(coop, 1, here + free * 7);
                for (var until = Time.time + 2; Time.time < until; ) { BeamTest.Aim(body, here, here + free * 7); yield return null; }
                if (found = Beside(here, chest(), out part)) break;
            }
            if (found) yield return Tie(coop, body, here, part, chest, say); else say("The right mouse button with nobody on the grapple: NOT TESTED, no part within 20 m, also not beside the " + middles.Length + " heaviest. RESULT SKIP");
            if (middles.Length == 0) yield break;
            Order(coop, 1, there); for (var until = Time.time + 2; Time.time < until; ) { BeamTest.Aim(body, home, there); yield return null; }
        }

        // A part that can be seen from there within 20 m, and not behind the other player.
        static bool Beside(Vector3 eyes, Vector3 them, out RaycastHit part)
        {
            for (var i = 0; i < 3000; i++)
            {
                var way = UnityEngine.Random.onUnitSphere;
                if (Vector3.Angle(way, them - eyes) > 25 && Physics.Raycast(eyes, way, out part, 20, ~0, QueryTriggerInteraction.Ignore) && part.rigidbody != null && part.collider.GetComponentInParent<StructurePart>() != null) return true;
            }
            part = new RaycastHit(); return false;
        }

        static IEnumerator Tie(Coop coop, Rigidbody body, Vector3 here, RaycastHit part, Func<Vector3> chest, Action<string> say)
        {
            var it = coop.Catch; var tool = UnityEngine.Object.FindObjectOfType<TetherController>();
            int placed = it.Tethers.Placed, let = it.Tethers.LetGoes, throws = it.Throws, pushes = it.Pushes, left = tool.NumAvailableTethers; var goal = part.point; var name = part.collider.name;
            // In Free Play the game writes 1000 into the count again in every frame, and its own tethers cost nothing there either. So this hears each change of the count, as the HUD does.
            var low = left; Action<int> hears = n => low = Math.Min(low, n); tool.OnNumTethersChanged += hears;
            BeamTest.Aim(body, here, chest()); yield return null;
            BeamTest.Press(14, 11); for (var until = Time.time + 0.4f; Time.time < until; ) { BeamTest.Aim(body, here, chest()); yield return null; }
            var began = it.Tethers.Places;
            for (var until = Time.time + 0.4f; Time.time < until; ) { BeamTest.Aim(body, here, goal); yield return null; }
            BeamTest.Release(); for (var until = Time.time + 0.5f; Time.time < until; ) { BeamTest.Aim(body, here, goal); yield return null; }
            var tied = it.Tethers.Placed - placed; tool.OnNumTethersChanged -= hears; int took = left - low, used = left - tool.NumAvailableTethers;
            for (var until = Time.time + 0.4f; Time.time < until; ) { BeamTest.Aim(body, here, chest()); yield return null; }
            BeamTest.Press(14, 11); yield return Steps.Seconds(0.4f); BeamTest.Release(); yield return Steps.Seconds(0.3f);
            let = it.Tethers.LetGoes - let;
            say("The right mouse button with nobody on the grapple: a tether begun on them " + began + ", tied to " + name + " " + tied + " times, tethers taken " + took + (tool.UnlimitedTethers ? " of any number" : " of " + left) + ", still gone after it " + used + (Harm.FreePlay ? " (Free Play gives them back)" : "") + ", let go by the same button " + let + " times, throws " + (it.Throws - throws) + ", pushes " + (it.Pushes - pushes) +
                Verdict(began && tied == 1 && took == (tool.UnlimitedTethers ? 0 : 1) && used == (Harm.FreePlay ? 0 : took) && let == 1 && it.Tethers.Placed == placed + 1 && it.Throws == throws && it.Pushes == pushes && it.Victim < 0 && !it.Reels));
        }

        static readonly Private<TetherController, bool> sStarted = new Private<TetherController, bool>("mStartAnchorPlaced");
        static string Verdict(bool good) { return ". RESULT " + (good ? "PASS" : "FAIL"); }
        static IEnumerator Photo(string folder, string name) { ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png")); yield return null; yield return null; }

        static float Health()
        {
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var query = manager.CreateEntityQuery(ComponentType.ReadOnly<PlayerTag>(), ComponentType.ReadOnly<HealthComponent>());
            using (var all = query.ToEntityArray(Unity.Collections.Allocator.TempJob)) return all.Length == 0 ? -1 : manager.GetComponentData<HealthComponent>(all[0]).Current;
        }

        // What the game itself does with the middle mouse button and the space bar.
        static void Keys(Action<string> say)
        {
            var set = LynxControls.Instance.TryGetLoadedActionSet(LynxControls.PlayerActionSetTypes.GameplayActions);
            var used = ((InControl.PlayerActionSet)(object)set).Actions.SelectMany(a => a.Bindings.Select(b => new { a, b })).ToArray();
            say("Keys: " + used.Length + " bindings. Middle mouse: " + string.Join(", ", used.Where(x => x.b.Name.IndexOf("middle", StringComparison.OrdinalIgnoreCase) >= 0).Select(x => x.a.Name).DefaultIfEmpty("not used").ToArray()) +
                ". Keys: " + string.Join(" ", used.Where(x => x.b.BindingSourceType == InControl.BindingSourceType.KeyBindingSource).Select(x => x.b.Name).Distinct().OrderBy(n => n).ToArray()) + ". Space: " + string.Join(", ", used.Where(x => x.b.Name == "Space").Select(x => x.a.Name).DefaultIfEmpty("not used").ToArray()) +
                ". Mouse: " + string.Join(", ", used.Where(x => x.b.BindingSourceType == InControl.BindingSourceType.MouseBindingSource).Select(x => x.b.Name + " = " + x.a.Name).ToArray()) +
                ". Breaking free: " + string.Join(" or ", used.Where(x => x.a == LynxControls.Instance.TryGetLoadedPlayerAction(Act.ThrustMoveUp)).Select(x => x.b.Name).DefaultIfEmpty("nothing bound").ToArray()) + ", the warning says " + UpKey.Name);
        }

        // A part to look at, from where, and at which point of it. All of it goes along when the part drifts.
        sealed class Sight
        {
            public StructurePart Part;
            Vector3 mOn, mFrom;

            public Sight(StructurePart part, Vector3 from, Vector3 at) { Part = part; mOn = part.transform.InverseTransformPoint(at); mFrom = from - at; }

            public Vector3 At { get { return Part.transform.TransformPoint(mOn); } }
            public void Look(Rigidbody body) { if (Part != null) BeamTest.Aim(body, At + mFrom, At); }
            public void LookAway(Rigidbody body) { if (Part != null) BeamTest.Aim(body, At + mFrom, At + mFrom + Vector3.Cross(-mFrom, Vector3.up) + Vector3.up * 0.5f); }
        }

        // The first part in the middle of the screen as a ping takes it (Pings.Aim), or null: then it's a wall, or nothing.
        static StructurePart First() { var eyes = LynxCameraController.MainCameraTransform; return First(eyes.position, eyes.forward); }
        static StructurePart First(Vector3 from, Vector3 way)
        {
            foreach (var hit in Physics.RaycastAll(from, way, Dials.Pings.Reach, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                var part = hit.collider.GetComponentInParent<StructurePart>();
                if (Ours(hit.collider) || part == null && LayerMask.LayerToName(hit.collider.gameObject.layer).Contains("Blocker")) continue;
                return part;
            }
            return null;
        }

        // Finds a part that nothing is in front of, the stillest first, and looks at it.
        static Sight sSight;
        static IEnumerator Find(Coop coop, Rigidbody body, Action<string> say)
        {
            sSight = null;
            var parts = Cutting.All().Where(p => !p.Value.name.Contains("Particles") && coop.Share.GroupSize(p.Key) > 0 && coop.Share.BodyOf(p.Key) != null).Select(p => new { Part = p.Value, Was = p.Value.transform.position }).ToArray();
            yield return Steps.Seconds(0.5f);
            var tries = 0;
            foreach (var p in parts.Where(p => p.Part != null).Select(p => new { p.Part, Went = Vector3.Distance(p.Part.transform.position, p.Was) }).OrderBy(p => Mathf.Round(p.Went * 20)))
            {
                if (p.Part == null) continue;
                Vector3 point; var from = BeamTest.Spot(p.Part, ~0, out point, 6, 4);
                if (from == null) continue;
                var sight = new Sight(p.Part, from.Value, point);
                for (var until = Time.time + 0.5f; Time.time < until; ) { sight.Look(body); yield return null; }
                sight.Look(body);
                var first = First();
                if (p.Part != null && first == p.Part) { say("Looking at " + p.Part.name + ", which goes " + (p.Went * 2).ToString("F2") + " m/s"); sSight = sight; yield break; }
                say("Not at " + (p.Part == null ? "a part that is gone" : p.Part.name) + ": " + (first == null ? "no part" : first.name) + " is in the middle");
                if (++tries == 10) yield break;
            }
        }

        // Looks where there is no part as far as a ping reaches. A wall of the bay is fine: a ping on that is a place too.
        static bool sSpace;
        static IEnumerator FindSpace(Rigidbody body)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            sSpace = false;
            for (var i = 0; i < 100; i++)
            {
                Vector3 way;
                if (!Clear(eyes.position, out way)) yield break;
                if (First(eyes.position, way) != null) continue;
                BeamTest.Aim(body, eyes.position, eyes.position + way);
                yield return null;
                if (First() == null) { sSpace = true; yield break; }
            }
        }

        // Pings with nobody connected: on a part, taken back, and into space.
        public static IEnumerator Alone(Coop coop, string folder, Action<string> say)
        {
            var body = BeamTest.Body(); var marks = coop.Marks;
            say("Alone: session " + (coop.Session == null ? "none" : "there") + ", pings " + (marks != null) + ", grappling players " + (coop.Catch != null) + Verdict(coop.Session == null && marks != null && coop.Catch == null));
            if (marks == null) yield break;
            yield return Find(coop, body, say);
            var sight = sSight;
            if (sight == null) { say("Alone: nothing to point at. RESULT FAIL"); yield break; }
            var name = sight.Part.name;
            sight.Look(body);
            coop.TestPing = true;
            for (var until = Time.time + 1; Time.time < until; ) { yield return null; sight.Look(body); }
            yield return Photo(folder, "shot-5");
            say("Ping alone: aimed at " + name + ", ping on " + marks.What(0) + Verdict(marks.What(0).StartsWith(name)));
            for (var until = Time.time + 0.4f; Time.time < until; ) { sight.Look(body); yield return null; }
            sight.Look(body);
            var first = First();
            if (first == null || first != sight.Part) say("Again on the same part: NOT TESTED, " + (first == null ? "no part" : first.name) + " is in the middle. RESULT SKIP");
            else
            {
                coop.TestPing = true;
                yield return Steps.Seconds(1);
                say("Again on the same part: " + marks.Count + " left" + Verdict(marks.Count == 0));
            }
            yield return FindSpace(body);
            if (!sSpace) { say("Into space: NOT TESTED, something in every direction. RESULT SKIP"); yield break; }
            coop.TestPing = true;
            yield return Steps.Seconds(2);
            var before = marks.Count; var what = marks.What(0);
            yield return Steps.Seconds(Dials.Pings.Lasts);
            say("Into space: on " + what + ", " + before + ", after " + (Dials.Pings.Lasts + 2) + " seconds " + marks.Count + Verdict(what == "a place" && before == 1 && marks.Count == 0));
        }

        public static IEnumerator Ping(Coop coop, string folder, Action<string> say)
        {
            try { Keys(say); } catch (Exception e) { say("Keys: could not look, " + e.Message); }
            var body = BeamTest.Body();
            var marks = coop.Marks;
            if (marks == null) { say("Ping: off. RESULT FAIL"); yield break; }
            yield return Steps.Seconds(6);   // the stand-in player cuts a few parts first
            coop.Share.Freeze();
            yield return Steps.Seconds(0.2f);
            yield return Find(coop, body, say);
            var sight = sSight;
            if (sight == null) { say("Ping: nothing to point at. RESULT FAIL"); yield break; }
            var name = sight.Part.name; var at = sight.At;
            var heard = marks.Received;
            sight.Look(body);
            say("Ahead: " + Ahead());
            coop.TestPing = true;
            for (var until = Time.time + 1; Time.time < until; ) { yield return null; sight.Look(body); }   // along with the part, as a player would
            yield return Photo(folder, "shot-5");
            var other = Enumerable.Range(0, Session.MaxPlayers).First(i => i != coop.Session.Me && marks.Has(i) || i == Session.MaxPlayers - 1);
            say("Ping: aimed at " + name + ", mine on " + marks.What(coop.Session.Me) + ", the other's on " + marks.What(other) + ", heard " + (marks.Received - heard) + Verdict(marks.What(coop.Session.Me).StartsWith(name) && marks.What(other) == marks.What(coop.Session.Me)));
            // Looking away: an arrow.
            sight.LookAway(body);
            yield return Photo(folder, "shot-6");
            // Only the part that has the ping takes it back. Something may drift past: wait for that, but not until the ping has faded.
            StructurePart first = null;
            for (var began = Time.time; Time.time < began + 0.4f || (first == null || first != sight.Part) && Time.time < began + 3; ) { yield return null; sight.Look(body); first = First(); }
            say("The part " + (sight.Part == null ? "is gone" : "drifted " + Vector3.Distance(at, sight.At).ToString("F2") + " m") + ". Ahead: " + Ahead());
            if (first == null || first != sight.Part) say("Ping again on the same part: NOT TESTED, " + (first == null ? "no part" : first.name) + " is in the middle. RESULT SKIP");
            else
            {
                coop.TestPing = true;
                yield return Steps.Seconds(1);
                say("Ping again on the same part: mine " + marks.What(coop.Session.Me) + ", in all " + marks.Count + Verdict(marks.Count == 0));
            }
            // A place, left to fade.
            string what;
            yield return FindSpace(body);
            if (!sSpace) say("Ping into space: NOT TESTED, something in every direction. RESULT SKIP");
            else
            {
                coop.TestPing = true;
                yield return Steps.Seconds(Dials.Pings.Lasts - 1.5f);
                var before = marks.Count; what = marks.What(coop.Session.Me);
                yield return Steps.Seconds(3);
                say("Ping into space: " + what + ", " + before + " before and " + marks.Count + " after 10 seconds" + Verdict(what == "a place" && before == 1 + coop.Session.Others().Length && marks.Count == 0));
            }
            // Gone with its part, and only then.
            if (coop.Share.Follows) yield break;
            var stinger = OwnCutter.Own<ScalpelController>(); var valid = AccessTools.Method(typeof(ScalpelController), "IsValidTargetable");
            var other2 = coop.Visible().First();
            var melts = Cutting.All().Where(p => !p.Value.name.Contains("Particles") && coop.Share.GroupSize(p.Key) > 1 && coop.Share.GroupSize(p.Key) <= 40 && (bool)valid.Invoke(stinger, new object[] { p.Value })).Take(3).ToArray();
            foreach (var small in melts)
            {
                marks.Receive(other2, new Mark { Visit = coop.Visit, On = true, At = new RopeEnd { Part = small.Key } });
                yield return null;
                what = marks.What(other2);
                yield return coop.Share.Melt(small.Value, 0.5f);
                yield return Steps.Seconds(2.5f);
                var gone = small.Value == null || !small.Value.gameObject.activeInHierarchy;
                say("Ping on a part that melts: " + what + ", the part is " + (gone ? "gone" : "still there") + (Cutting.Find(small.Key) == null ? " and forgotten" : " and known") + ", the ping is " + (marks.Has(other2) ? "still there" : "gone") + Verdict(marks.Has(other2) != gone));
            }
            if (melts.Length == 0) say("Ping on a part that melts: no part to melt. RESULT FAIL");
        }
        // Everything in the line of sight, with and without triggers.
        static string Ahead()
        {
            var eyes = LynxCameraController.MainCameraTransform;
            return string.Join("; ", Physics.RaycastAll(eyes.position, eyes.forward, 30, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance).Take(8).Select(h => h.distance.ToString("F2") + " m " + h.collider.name + (h.collider.isTrigger ? " (trigger)" : "") + " layer " + LayerMask.LayerToName(h.collider.gameObject.layer) + ", body " + (h.rigidbody == null ? "none" : h.rigidbody.name) + ", part " + (h.collider.GetComponentInParent<StructurePart>() == null ? "none" : h.collider.GetComponentInParent<StructurePart>().name)).ToArray());
        }

        // Part of this PC's own player, which is never in its own way.
        static bool Ours(Collider c) { return c.attachedRigidbody != null && c.attachedRigidbody == Doing.MyBody() || c.GetComponentInParent<Player>() != null; }

        // Large ones that this place is inside of. Nothing in them is in the way.
        static Collider[] Around(Vector3 at) { return Physics.OverlapSphere(at, 0.01f, ~0, QueryTriggerInteraction.Ignore); }

        // A direction with nothing in it for 17 m. False when there is none: then a test that needs one says SKIP.
        internal static bool Clear(Vector3 from, out Vector3 way)
        {
            var around = Around(from);
            for (var i = 0; i < 200; i++)
            {
                way = UnityEngine.Random.onUnitSphere;
                // SphereCastAll, as SphereCast leaves out what the ball touches where it starts: everything within 2 m.
                if (!Physics.SphereCastAll(from + way, 1, way, 15, ~0, QueryTriggerInteraction.Ignore).Any(h => !Ours(h.collider) && Array.IndexOf(around, h.collider) < 0)) return true;
            }
            way = Vector3.up;
            return false;
        }

        public static IEnumerator Pushed(Coop coop, Action<string> say)
        {
            yield return Steps.Seconds(20);   // until the host's own explosion has come through
            var body = BeamTest.Body();
            var health = Health();
            foreach (var far in new[] { 3f, 60f })
            {
                body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                var pushed = coop.Share.Pushed; var blasts = coop.Share.Blasts; Vector3 way;
                if (!Clear(body.position, out way)) { say("Explosion " + far + " m away: NOT TESTED, something in every direction. RESULT SKIP"); continue; }
                Order(coop, 4, body.position + way * far);
                var fastest = 0f;
                for (var until = Time.time + 2; Time.time < until; ) { yield return new WaitForFixedUpdate(); fastest = Mathf.Max(fastest, body.velocity.magnitude); }
                say("Explosion " + far + " m away: shown " + (coop.Share.Blasts - blasts) + ", pushed " + (coop.Share.Pushed - pushed) + ", up to " + fastest.ToString("F2") + " m/s for " + body.mass.ToString("F0") + " kg, health " + health + " then " + Health() +
                    Verdict(coop.Share.Blasts > blasts && (far > 50 ? coop.Share.Pushed == pushed : coop.Share.Pushed > pushed && fastest > 0.03f) && Health() == health));
            }
        }

        // The checklist as far as the tests before this one filled it, on the screen while playing and in the menu.
        public static IEnumerator List(Coop coop, string folder, Action<string> say)
        {
            var list = coop.List;
            if (list == null) { say("Checklist: off. RESULT FAIL"); yield break; }
            // A part of its own into the furnace, the processor and the barge each.
            if (!coop.Share.Follows)
            {
                var salvaged = list.Done;
                var parts = ShareTest.Spread(Cutting.All().Where(p => coop.Share.GroupSize(p.Key) == 1).ToArray(), 6, 3).ToArray();
                for (var i = 0; i < parts.Length; i++) yield return ClashTest.Salvage(parts[i].Key, say, i % 2 == 0 ? "Furnace" : "Processor");
                yield return Steps.Seconds(2);
                say("Salvage ticked: " + string.Join(", ", new[] { Test.Furnace, Test.Processor, Test.Barge }.Where(t => (list.Done & (1u << (int)t)) != 0).Select(t => t.ToString()).DefaultIfEmpty("nothing").ToArray()));
            }
            yield return Steps.Seconds(1);
            say(list.Summary());
            var them = list.Of(coop.Visible().First());
            say("The other's list: " + (them == null ? "none" : them.Done.ToString("x") + " done, " + them.Bad.ToString("x") + " problems") + Verdict(them != null && them.Done == 0x1B && them.Bad == 0x24));
            yield return Photo(folder, "shot-4");
            list.Open = true;
            yield return Steps.Seconds(4);
            yield return Photo(folder, "shot-5");
            var menu = PauseMenuController.Instance;
            var state = GameSession.CurrentGameState;
            list.Escape();   // what the Esc key does to the list, as the game opens its menu
            // The game shows the mouse in its menu only after a key or the mouse was used, not a controller, and a test presses nothing.
            var last = AccessTools.Field(typeof(LynxControls), "mLastInputType");
            last.SetValue(LynxControls.Instance, Enum.Parse(last.FieldType, "KeyBindingSource"));
            var stays = list.Open;
            AccessTools.Method(typeof(PauseMenuController), "ShowPauseMenu").Invoke(menu, new object[] { false, true });
            yield return Steps.Seconds(1.5f);
            var paused = GameSession.CurrentGameState;
            list.Escape();
            say("Esc with the list open: stays while playing (" + state + ") " + stays + ", and in the menu (" + paused + ") " + list.Open + ", mouse shown " + Cursor.visible + Verdict(stays && list.Open && menu.IsShowing && Cursor.visible));
            say("The menu is " + (menu.IsShowing ? "open" : "closed") + ", the list at " + list.Where + " of " + Screen.width + "x" + Screen.height);
            say("In the menu the mouse is " + (Cursor.visible ? "shown" : "hidden") + ", " + Cursor.lockState);
            yield return Photo(folder, "shot-6");
            coop.PanelOpen = true;
            yield return Steps.Seconds(0.5f);
            yield return Photo(folder, "shot-7");
            coop.PanelOpen = false;
            menu.HidePauseMenu();
            yield return Steps.Seconds(1);
            say("Back to " + GameSession.CurrentGameState + ", cursor " + Cursor.lockState + (Cursor.visible ? " shown" : " hidden"));
            var had = list.Bad;
            list.Choose(Test.Sounds, 2);
            say("Marked by hand: problems " + had.ToString("x") + " then " + list.Bad.ToString("x") + Verdict((list.Bad & (1u << (int)Test.Sounds)) != 0));
            yield return Steps.Seconds(1);
            list.Choose(Test.Sounds, 1);
            say("Then solved: " + Verdict((list.Bad & (1u << (int)Test.Sounds)) == 0 && (list.Done & (1u << (int)Test.Sounds)) != 0));
            list.Open = false;
        }

        // Floating into parts of different weights at 2 m/s, and leaning on them. The numbers have to be alike on the host and on a joining PC.
        public static IEnumerator Shove(Coop coop, Action<string> say)
        {
            if (coop.Share.Follows) yield return Steps.Seconds(20);   // until the host's explosions and cuts have come through
            BeamTest.Ready();
            var me = BeamTest.Body(); var used = new HashSet<Rigidbody>(); var health = Health();
            if (!coop.Share.Follows)
            {
                // Loose parts of different weights, each with room around it. The stand-in host puts them in the same places.
                coop.Share.Freeze();
                var free = Cutting.All().Where(p => p.Value != null).Select(p => coop.Share.BodyOf(p.Key)).Where(b => b != null && !b.isKinematic).Distinct().ToArray();
                var taken = new HashSet<Rigidbody>(); var far = LynxCameraController.MainCameraTransform.position;
                foreach (var weight in new[] { 10f, 10f, 40f, 40f, 100f, 100f })
                {
                    var body = free.Where(b => !taken.Contains(b)).OrderBy(b => Mathf.Abs(Mathf.Log(b.mass / weight))).First(); taken.Add(body);
                    for (var i = 0; i < 5000; i++)
                    {
                        var spot = far + UnityEngine.Random.insideUnitSphere * 45;
                        if (Physics.CheckSphere(spot, 5, ~0, QueryTriggerInteraction.Collide)) continue;
                        body.transform.position += spot - body.worldCenterOfMass; body.velocity = body.angularVelocity = Vector3.zero;
                        Physics.SyncTransforms();
                        say("Laid out " + coop.Share.NameOf(body).ToString("x") + ", " + body.mass.ToString("F1") + " kg");
                        break;
                    }
                }
                yield return Steps.Seconds(2);
            }
            yield return Steps.Seconds(1);
            say("My weight " + me.mass.ToString("F0") + " kg");
            foreach (var old in coop.Share.Follows ? new[] { true, false } : new[] { false })
            {
                used.Clear();
                foreach (var weight in new[] { 10f, 40f, 100f })
                    foreach (var lean in new[] { false, true })
                    {
                        Sharing.TestNoNudge = old;
                        Rigidbody pick = null; var way = Vector3.zero; var from = Vector3.zero; RaycastHit hit;
                        var loose = Cutting.All().Where(p => p.Value != null).Select(p => coop.Share.BodyOf(p.Key)).Where(b => b != null && !b.isKinematic && b.velocity.magnitude < 0.2f && !used.Contains(b)).Distinct().ToArray();
                        foreach (var body in loose.Where(b => b.mass > weight / 4 && b.mass < weight * 4).OrderBy(b => Mathf.Abs(Mathf.Log(b.mass / weight))).Take(60))
                        {
                            for (var i = 0; i < 78 && pick == null; i++)
                            {
                                var turn = i / 3 * 2.4f; var up = 1 - (i / 3 + 0.5f) / 13; var run = 4 - i % 3;
                                way = new Vector3(Mathf.Cos(turn) * Mathf.Sqrt(1 - up * up), up, Mathf.Sin(turn) * Mathf.Sqrt(1 - up * up));
                                from = body.worldCenterOfMass - way * run;
                                if (Physics.CheckSphere(from, 0.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                                if (!Physics.SphereCast(from, 0.6f, way, out hit, run, ~0, QueryTriggerInteraction.Ignore) || hit.rigidbody != body) continue;
                                if (body.SweepTest(way, out hit, 2, QueryTriggerInteraction.Ignore)) continue;
                                pick = body;
                            }
                            if (pick != null) break;
                        }
                        if (pick == null) { say("Shove: nothing near " + weight + " kg of " + loose.Length + " loose"); continue; }
                        used.Add(pick);
                        var name = coop.Share.NameOf(pick); var kilos = pick.mass; var nudges = coop.Share.Nudges;
                        BeamTest.Aim(me, LynxCameraController.MainCameraTransform.position, LynxCameraController.MainCameraTransform.position + way);
                        me.transform.position += from - me.worldCenterOfMass;
                        yield return null;
                        var contact = 0; var gain = 0f; var start = pick.worldCenterOfMass; var touched = 0f; var fastest = 0f; var line = ""; var next = 0f; var began = Time.time;
                        me.velocity = way * 2; coop.Share.LastFelt = null;
                        while (pick != null && Time.time < (touched > 0 ? touched + 5 : began + 5))
                        {
                            yield return new WaitForFixedUpdate();
                            if (pick == null) break;
                            var speed = Vector3.Dot(pick.velocity, way);
                            if (touched == 0 && coop.Share.LastFelt == pick) { touched = Time.time; start = pick.worldCenterOfMass; }
                            if (touched == 0) { me.velocity = way * 2; me.angularVelocity = Vector3.zero; continue; }
                            if (lean && Time.time < touched + 2) me.AddForce(way * 4, ForceMode.Acceleration);
                            if (coop.Share.LastFelt == pick) { contact++; gain = speed; coop.Share.LastFelt = null; }
                            fastest = Mathf.Max(fastest, speed);
                            if (Time.time >= touched + next) { line += " " + speed.ToString("F2"); next += 0.5f; }
                        }
                        say("Shove " + (old ? "as before" : "now") + (lean ? ", leaning" : ", hit") + ": " + name.ToString("x") + " " + kilos.ToString("F0") + " kg, touched " + (touched > 0) + ", speeds every 0.5 s:" + line + ". Fastest " + fastest.ToString("F2") + ", went " + (pick == null ? "away" : Vector3.Dot(pick.worldCenterOfMass - start, way).ToString("F2") + " m") + ", I go " + Vector3.Dot(me.velocity, way).ToString("F2") + " m/s, in contact for " + contact + " steps and " + gain.ToString("F2") + " m/s at the last one, claimed " + (coop.Share.Nudges - nudges) + ", health " + (Health() == health));
                    }
            }
            Sharing.TestNoNudge = false;
        }

        // A place with nothing within 3 m and a free direction: here if it is like that, else the nearest that we can see from here.
        internal static bool Open(Vector3 from, out Vector3 here, out Vector3 way)
        {
            here = from;
            var around = Around(from);
            for (var i = 0; i < 300; i++)
            {
                if (i > 0)
                {
                    var step = UnityEngine.Random.onUnitSphere; var far = 1 + i * 0.08f;   // up to 25 m, and never through a wall
                    if (Physics.RaycastAll(from, step, far, ~0, QueryTriggerInteraction.Ignore).Any(h => !Ours(h.collider))) continue;
                    here = from + step * far;
                }
                if (!Physics.OverlapSphere(here, 3, ~0, QueryTriggerInteraction.Ignore).Any(c => !Ours(c) && Array.IndexOf(around, c) < 0) && Clear(here, out way)) return true;
            }
            way = Vector3.up;
            return false;
        }

        // What is between our eyes and that point on the other player, as the grapple looks for it (Catching.Aim), or null.
        static string Between(Vector3 to)
        {
            var eyes = LynxCameraController.MainCameraTransform.position; var far = Vector3.Distance(eyes, to);
            return Physics.RaycastAll(eyes, (to - eyes) / far, far - 0.4f, ~0, QueryTriggerInteraction.Ignore).Where(h => !Ours(h.collider)).OrderBy(h => h.distance).Select(h => h.collider.name + " in the way after " + h.distance.ToString("F1") + " m").FirstOrDefault();
        }

        // Moves the stand-in from one place to another, at this speed.
        static IEnumerator Glide(Coop coop, Vector3 from, Vector3 to, float speed, Action each)
        {
            var start = Time.time; var sent = 0f; var long_ = Vector3.Distance(from, to) / speed;
            while (Time.time - start < long_)
            {
                if (Time.time - sent > 0.05f) { sent = Time.time; Order(coop, 1, Vector3.Lerp(from, to, (Time.time - start) / long_)); }
                if (each != null) each();
                yield return null;
            }
            Order(coop, 1, to);
        }

        // How deep four rays go, straight at the wall, 1 m around that point and from 1.2 m in front of it. -1: something else is there.
        static float[] Depths(RaycastHit wall)
        {
            var side = Vector3.Cross(wall.normal, Mathf.Abs(wall.normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var up = Vector3.Cross(wall.normal, side);
            return new[] { side, -side, up, -up }.Select(off => { RaycastHit hit; return Physics.Raycast(wall.point + wall.normal * 1.2f + off, -wall.normal, out hit, 5, ~0, QueryTriggerInteraction.Ignore) && hit.collider == wall.collider ? hit.distance : -1; }).ToArray();
        }

        // A flat wall that never moves, with room in front of it. The first by name of all that can be seen, so that each run has the same one.
        // To the cast of a ball, an edge looks like a wall straight ahead, and beside an edge there is nothing to be pushed against.
        // Each wall of the bay has a body of its own that is held in place, so only a body that can move counts against one.
        static bool Wall(Vector3 from, Rigidbody body, out RaycastHit wall, out string why)
        {
            wall = new RaycastHit(); string name = null; int hits = 0, loose = 0, slanted = 0, edges = 0, full = 0;
            var layer = body.GetComponentInChildren<Collider>().gameObject.layer; var around = Around(from);
            for (var i = 0; i < 2000; i++)
            {
                // Evenly over all directions, from the top down in a spiral.
                var y = 1 - (i + 0.5f) / 1000; var wide = Mathf.Sqrt(1 - y * y); var turn = i * 2.3999632f;
                var ray = new Vector3(Mathf.Cos(turn) * wide, y, Mathf.Sin(turn) * wide);
                RaycastHit hit, flat;
                if (!Physics.SphereCast(from, 0.6f, ray, out hit, 60, ~0, QueryTriggerInteraction.Ignore) || hit.distance < 4 || Physics.GetIgnoreLayerCollision(layer, hit.collider.gameObject.layer)) continue;
                hits++;
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic) { loose++; continue; }
                if (name != null && string.CompareOrdinal(hit.collider.name, name) >= 0) continue;
                if (!Physics.Raycast(hit.point + hit.normal * 1.2f, -hit.normal, out flat, 2, ~0, QueryTriggerInteraction.Ignore) || flat.collider != hit.collider || Vector3.Dot(flat.normal, -ray) < 0.9f) { slanted++; continue; }
                if (Depths(flat).Any(d => Mathf.Abs(d - 1.2f) > 0.05f)) { edges++; continue; }
                var solid = flat.collider;
                if (Physics.OverlapCapsule(flat.point + flat.normal * 1.2f, flat.point + flat.normal * 4, 0.8f, ~0, QueryTriggerInteraction.Ignore).Any(c => c != solid && !Ours(c) && Array.IndexOf(around, c) < 0 && !Physics.GetIgnoreLayerCollision(layer, c.gameObject.layer))) { full++; continue; }
                wall = flat; name = solid.name;
            }
            why = "from " + from.ToString("F1") + " " + hits + " of 2000 directions hit something: " + loose + " loose, " + slanted + " slanted, " + edges + " at an edge, " + full + " with something in front";
            return name != null;
        }

        public static IEnumerator Bump(Coop coop, string folder, Action<string> say)
        {
            BeamTest.Ready();
            if (coop.Bump == null) { say("Bumping: off. RESULT FAIL"); yield break; }
            var body = BeamTest.Body(); var eyes = LynxCameraController.MainCameraTransform; var health = Health();
            var them = coop.Visible().First();
            Vector3 here, way;
            if (!Open(eyes.position, out here, out way)) { say("Bumping: NOT TESTED, no free place. RESULT SKIP"); yield break; }
            BeamTest.Aim(body, here, here + way);

            // Both in the same spot from the start, as at the spawn point.
            Order(coop, 1, here);
            yield return Steps.Seconds(1);
            BeamTest.Aim(body, here, here + way);
            coop.Bump = null;
            yield return Steps.Seconds(2.5f);
            var moved = Vector3.Distance(eyes.position, here); var apart = Vector3.Distance(eyes.position, coop.BodyOf(them).position);
            say("Bumping, same spot: " + apart.ToString("F2") + " m apart, on " + coop.Bump.IsOn(them) + ", moved " + moved.ToString("F3") + " m" + Verdict(apart < 0.3f && !coop.Bump.IsOn(them) && coop.Bump.Hits == 0 && moved < 0.1f));
            yield return Glide(coop, here, here + way * 2.5f, 1, null);
            yield return Steps.Seconds(0.5f);
            say("Bumping, after moving apart: on " + coop.Bump.IsOn(them) + ", hits " + coop.Bump.Hits + Verdict(coop.Bump.IsOn(them) && coop.Bump.Hits == 0));

            // We fly into them.
            foreach (var speed in new[] { 1f, 3f, 6f })
            {
                BeamTest.Aim(body, here, here + way);
                yield return Steps.Seconds(0.3f);
                BeamTest.Aim(body, here, here + way);
                var hits = coop.Bump.Hits; var nearest = 99f; var last = speed; var photo = false;
                body.velocity = way * speed;
                for (var until = Time.time + 5; Time.time < until; )
                {
                    yield return new WaitForFixedUpdate();
                    var gap = Vector3.Dot(coop.BodyOf(them).position - eyes.position, way);
                    nearest = Mathf.Min(nearest, gap); last = Vector3.Dot(body.velocity, way);
                    if (!photo && coop.Bump.Hits > hits) { photo = true; yield return Photo(folder, "shot-12"); }
                }
                say("Bumping into them at " + speed + " m/s: hits " + (coop.Bump.Hits - hits) + ", nearest " + nearest.ToString("F2") + " m, then " + last.ToString("F2") + " m/s, health " + health + " then " + Health() + Verdict(coop.Bump.Hits > hits && nearest > 0.1f && last < 0.1f && Health() == health));
            }

            // They fly into us. We take over their speed, and "Speed apart" on top of it so that we come apart. A tenth more, as their speed is read from where they are shown.
            const float theirs = 2; var limit = (theirs + Dials.Bump.Part) * 1.1f;
            BeamTest.Aim(body, here, here + way);
            yield return Steps.Seconds(0.5f);
            BeamTest.Aim(body, here, here + way);
            var before = coop.Bump.Hits; var pushed = 0f;
            yield return Glide(coop, here + way * 2.5f, here + way * 0.2f, theirs, () => pushed = Mathf.Max(pushed, -Vector3.Dot(body.velocity, way)));
            for (var until = Time.time + 1; Time.time < until; ) { yield return null; pushed = Mathf.Max(pushed, -Vector3.Dot(body.velocity, way)); }
            say("They bump into us at " + theirs + " m/s: hits " + (coop.Bump.Hits - before) + ", pushed away at up to " + pushed.ToString("F2") + " m/s, where " + limit.ToString("F2") + " is allowed, now " + Vector3.Distance(eyes.position, coop.BodyOf(them).position).ToString("F2") + " m apart" + Verdict(coop.Bump.Hits > before && pushed > 0.5f && pushed < limit && Health() == health));

            // Held in place with them inside us: no room.
            Order(coop, 1, here + way * 2.5f);
            yield return Steps.Seconds(0.5f);
            BeamTest.Aim(body, here, here + way);
            yield return Steps.Seconds(0.3f);
            var passed = coop.Bump.Passed;
            Action hold = () => BeamTest.Aim(body, here, here + way);
            yield return Glide(coop, here + way * 2.5f, here, 1.5f, hold);
            for (var until = Time.time + 2.5f; Time.time < until; ) { hold(); yield return null; }
            var off = !coop.Bump.IsOn(them);
            yield return Steps.Seconds(1);
            moved = Vector3.Distance(eyes.position, here);
            say("No room: let through " + (coop.Bump.Passed - passed) + ", off " + off + ", then moved " + moved.ToString("F3") + " m" + Verdict(coop.Bump.Passed == passed + 1 && off && moved < 0.1f));

            // Pushed against a wall.
            RaycastHit wall; string why;
            if (!Wall(here, body, out wall, out why)) { say("No flat wall found " + why + ". RESULT FAIL"); yield break; }
            var out_ = wall.normal; var spot = wall.point + out_ * 1.2f; var solid = wall.collider;
            say("The wall: " + solid.name + ", " + Vector3.Distance(here, wall.point).ToString("F0") + " m away, at " + wall.point.ToString("F2") + ", facing " + out_.ToString("F3") + ", rays around it from 1.2 m: " + string.Join(" ", Depths(wall).Select(d => d.ToString("F2")).ToArray()));
            Order(coop, 1, spot + out_ * 2.5f);
            yield return Steps.Seconds(0.5f);
            BeamTest.Aim(body, spot, spot + out_);
            yield return Steps.Seconds(0.5f);
            before = coop.Bump.Hits; var least = 99f; var most = 0f; var through = false; var worst = spot;
            Action look = () =>
            {
                var there = eyes.position - wall.point; var deep = Vector3.Dot(there, out_); var side = (there - out_ * deep).magnitude;
                most = Mathf.Max(most, side);
                if (side < 1 && deep < least) { least = deep; worst = eyes.position; }   // farther to the side the wall may have ended
                var gone = eyes.position - spot;
                through |= gone.magnitude > 0.01f && Physics.RaycastAll(spot, gone.normalized, gone.magnitude, ~0, QueryTriggerInteraction.Ignore).Any(h => h.collider == solid);
            };
            yield return Glide(coop, spot + out_ * 2.5f, wall.point + out_ * 0.4f, 3, look);
            for (var until = Time.time + 3; Time.time < until; ) { look(); yield return null; }
            say("Against a wall (" + solid.name + "): hits " + (coop.Bump.Hits - before) + ", nearest to it " + least.ToString("F2") + " m at " + worst.ToString("F2") + ", up to " + most.ToString("F2") + " m to the side, " + (through ? "THROUGH IT" : "never through it") + ", let through " + (coop.Bump.Passed - passed - 1) + ", health " + health + " then " + Health() + Verdict(coop.Bump.Hits > before && least > 0 && !through && Health() == health));
            Order(coop, 1, spot + out_ * 6);
            yield return Steps.Seconds(1);
            BeamTest.Aim(body, here, here + way);
            yield return Steps.Seconds(1);
        }

        public static IEnumerator Catch(Coop coop, string folder, Action<string> say)
        {
            BeamTest.Ready();
            var body = BeamTest.Body();
            if (coop.Catch == null) { say("Grappling players: off. RESULT FAIL"); yield break; }
            var it = coop.Catch;
            var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>();
            AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(hands, new object[] { EquipmentController.Equipment.GrappleHook });
            var health = Health();
            var here = body.position; var way = Vector3.up; var there = here; var them = -1; var last = here;
            Func<Vector3> chest = () => { if (Array.IndexOf(coop.Visible(), them) >= 0) last = it.Chest(them); return last; };   // they may be out of sight for a moment
            // Parts drift, so the line to them has to be free right before the key too. If not: another place.
            var between = "no free place";
            for (var i = 0; i < 5 && between != null && Open(body.position, out here, out way); i++)
            {
                there = here + way * 7;
                Order(coop, 1, there);
                for (var until = Time.time + 2; Time.time < until; ) { BeamTest.Aim(body, here, there - Vector3.up * 0.3f); yield return null; }
                them = coop.Visible().First();
                for (var until = Time.time + 0.5f; Time.time < until; ) { BeamTest.Aim(body, here, chest()); yield return null; }
                between = Between(chest());
                say("Grappling from " + here + ": " + (between ?? "nothing in the way"));
            }
            if (between != null) { say("Grappled a player: NOT TESTED, " + between + ", and nothing after it. RESULT SKIP"); yield break; }

            // Catch and let go: nobody is shocked.
            BeamTest.Press(10);
            yield return Steps.Seconds(1);
            var held = it.Victim;
            BeamTest.LetGo();
            yield return Steps.Seconds(1);
            say("Grappled a player: holding " + held + ", after letting go " + it.Victim + ", shocks " + it.Shocks + Verdict(held >= 0 && it.Victim < 0 && it.Shocks == 0));

            yield return Ties(coop, body, here, there, chest, say);

            // The right mouse button with them on the grapple. The game has two actions on it: it reels in (11), and it is for tethers (14), but it throws nobody and places nothing. Then F (70), charged as long as it is held where that is unlocked.
            {
                var tool = OwnRopes.Tool; float allowed = Dials.Throw.Speed, charged = 0; int throws = it.Throws, pushes = it.Pushes, placed = it.Tethers.Placed; var tether = UnityEngine.Object.FindObjectOfType<TetherController>(); var left = tether.NumAvailableTethers; var started = false; int reeled = 0, frames = 0;
                BeamTest.Aim(body, here, chest()); BeamTest.Press(10); yield return Steps.Seconds(0.5f); BeamTest.Beside = 10; held = it.Victim;
                var idle = it.Reels; BeamTest.Press(14, 11); for (var i = 0; i < 3; i++) yield return null;
                for (var until = Time.time + 0.7f; Time.time < until; ) { frames++; if (it.Reels) reeled++; charged = Mathf.Max(charged, tool.PushChargeTime); started |= sStarted.Of(tether); yield return null; }
                BeamTest.Release(); yield return Steps.Seconds(0.7f);
                var still = held >= 0 && it.Victim == held; var stopped = !it.Reels;
                say("The right mouse button with a player on the grapple: holding " + held + ", still after it " + still + ", reels in before it " + idle + ", in " + reeled + " of " + frames + " frames with it, after it " + !stopped + ", charged a push for " + charged.ToString("F1") + " s, throws " + (it.Throws - throws) + ", pushes " + (it.Pushes - pushes) + ", tethers " + (it.Tethers.Placed - placed) + (started ? " and one started" : "") + ", " + left + " left before it and " + tether.NumAvailableTethers + " after" +
                    Verdict(still && !idle && reeled == frames && stopped && charged == 0 && it.Throws == throws && it.Pushes == pushes && it.Tethers.Placed == placed && !started && tether.NumAvailableTethers == left));
                throws = it.Throws; pushes = it.Pushes; charged = 0; BeamTest.Press(70);
                for (var until = Time.time + 0.7f; Time.time < until; ) { charged = Mathf.Max(charged, tool.PushChargeTime); yield return null; }
                var early = it.Throws - throws; BeamTest.Release(); yield return Steps.Seconds(0.5f); BeamTest.Beside = -1;
                say("F with a player on the grapple: charged for " + charged.ToString("F1") + " s, thrown " + early + " before it was let go and " + (it.Throws - throws - early) + " then, at " + it.LastSpeed.ToString("F1") + " m/s, pushed besides " + (it.Pushes - pushes) +
                    Verdict(still && early == 0 && it.Throws == throws + 1 && it.Pushes == pushes && it.LastSpeed <= allowed + 0.1f && (charged > 0 ? it.LastSpeed > allowed / 2 + 0.2f : Mathf.Abs(it.LastSpeed - allowed / 2) < 0.2f)));
                yield return Steps.Seconds(7);   // the stand-in flies off, and is back after six seconds
            }

            // Catch, and they break free: we get the shock, and can't have them again at once.
            Order(coop, 2, there);
            for (var start = Time.time; Time.time < start + 0.5f || between != null && Time.time < start + 5; ) { BeamTest.Aim(body, here, chest()); yield return null; between = Between(chest()); }
            if (between != null) { say("They broke free: NOT TESTED, " + between + ", and nothing after it. RESULT SKIP"); yield break; }
            BeamTest.Press(10);
            yield return Steps.Seconds(1);
            BeamTest.Aim(body, here, chest());
            yield return Photo(folder, "shot-7");
            it.WasRed = false; var snaps = it.Snaps; var red = false; var unknown = new Errors("Tried getting PlayerAction for invalid key");
            for (var until = Time.time + 8; Time.time < until && it.Shocks == 0; ) { if (!red && it.WasRed) { red = true; yield return Photo(folder, "shot-10"); } yield return null; }
            yield return Photo(folder, "shot-11");
            say("The line: red before it broke " + it.WasRed + ", snapped " + (it.Snaps - snaps) + Verdict(it.WasRed && it.Snaps == snaps + 1));
            BeamTest.LetGo();
            var began = Time.realtimeSinceStartup;
            yield return Steps.Seconds(0.1f);
            yield return Photo(folder, "shot-3");
            yield return Steps.Seconds(0.5f);
            var stunned = it.Stunned; var blocked = it.Blocked;
            var service = ActionBlockerService.Instance;
            var cut = service.IsActionBlocked(Act.CutterFire) && service.IsActionBlocked(Act.ThrustMoveForward) && service.IsActionBlocked(Act.GrappleFire);
            yield return Photo(folder, "shot-8");
            BeamTest.Press(10);
            yield return Steps.Seconds(0.5f);
            BeamTest.LetGo();
            var caughtStunned = it.Victim;
            while (it.Stunned) yield return null;
            var lasted = Time.realtimeSinceStartup - began;
            yield return Steps.Seconds(0.3f);
            var free = !service.IsActionBlocked(Act.CutterFire) && !service.IsActionBlocked(Act.ThrustMoveForward) && !service.IsActionBlocked(Act.GrappleFire) && it.Blocked == 0;
            say("They broke free: shocks " + it.Shocks + ", stunned " + stunned + " for " + lasted.ToString("F1") + " s, " + blocked + " actions off" + (cut ? "" : " BUT NOT ALL") + ", could grapple meanwhile " + (caughtStunned >= 0) + ", all back on " + free + ", health " + health + " then " + Health() +
                Verdict(it.Shocks == 1 && stunned && lasted > 2.5f && lasted < 4 && cut && free && caughtStunned < 0 && Health() == health));

            unknown.Dispose();
            say("Controls switched off that the game doesn't have: " + unknown.Count + " errors" + Verdict(blocked > 0 && unknown.Count == 0));

            // Being caught from further away, without and with mashing.
            foreach (var speed in new[] { 0f, 3f, 8f })
            {
                // By the rule in Struggle (Changes.cs), which has its own test without the game, it's 5.0 s at 3 taps a second and 2.5 s at 8.
                var soonest = speed == 3 ? 4.4f : 1.9f; var latest = speed == 3 ? 6f : 3.5f;
                body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                if (!Open(body.position, out here, out way)) { say("Grappled by a player, " + speed + " taps a second: NOT TESTED, no free place. RESULT SKIP"); continue; }
                there = here + way * 11;
                BeamTest.Aim(body, here, there);
                Order(coop, 1, there);
                yield return Steps.Seconds(4);   // also until the protection is over
                var breaks = it.Breaks; var snapped = it.Snaps; var lineRed = false; var next = 0f; var start = Vector3.Distance(body.position, there); var photo = false; var said = false;
                Catching.TestTap = () => { if (speed == 0 || Time.realtimeSinceStartup < next) return false; next = Time.realtimeSinceStartup + 1 / speed; return true; };
                Order(coop, 3, there);
                while (!it.Held && Time.realtimeSinceStartup < began + 60) yield return null;
                var caught = Time.realtimeSinceStartup; var up = service.IsActionBlocked(Act.ThrustMoveUp); var fastest = 0f; var sparks = 0; var spaced = false;
                while (it.Breaks == breaks && Time.realtimeSinceStartup < caught + (speed == 0 ? 6 : 14))
                {
                    yield return null; fastest = Mathf.Max(fastest, body.velocity.magnitude); spaced |= service.IsActionBlocked(Act.ThrustMoveUp);
                    var line = coop.LineOf(them); lineRed |= line != null && line.Red;
                    if (!said && Time.realtimeSinceStartup > caught + 1.5f) { said = true; HudSpace.TestSay(); }   // the box has to make room
                if (!photo && Time.realtimeSinceStartup > caught + 3) { photo = true; say("Subtitles up to " + HudSpace.Subtitles().ToString("F0") + ", warning from " + (it.Top - 128).ToString("F0") + ", on the display " + Hud.Says("! Warning: grappled !") + ", in its own font " + Hud.OwnFont + Verdict(Hud.Says("! Warning: grappled !") && Hud.OwnFont)); yield return Photo(folder, "shot-9"); }
                }
                var took = Time.realtimeSinceStartup - caught; var near = Vector3.Distance(body.position, there);
                if (speed > 0) { yield return Steps.Seconds(0.8f); sparks = it.Sparking; BeamTest.Aim(body, chest() - way * 4, chest()); yield return null; yield return Photo(folder, "shot-4"); }
                else Order(coop, 1, there);
                yield return Steps.Seconds(1.5f);
                for (var until = Time.realtimeSinceStartup + 5; it.Held && Time.realtimeSinceStartup < until; ) yield return null;   // the news of it may be late
                Catching.TestTap = null;
                var good = spaced && start - near > 2 && !it.Held && it.Blocked == 0 && Health() == health && (speed == 0 ? it.Breaks == breaks : it.Breaks == breaks + 1 && took >= soonest && took < latest && sparks > 0 && lineRed && it.Snaps == snapped + 1);
                say("Grappled by a player, " + speed + " taps a second: " + (it.Breaks > breaks ? "free after " + took.ToString("F1") + " s" : "held until let go") + ", pulled from " + start.ToString("F1") + " to " + near.ToString("F1") + " m at up to " + fastest.ToString("F1") + " m/s, top speed in the end " + body.velocity.magnitude.ToString("F1") + ", space bar kept from thrusting " + spaced + ", sparks on them " + sparks + ", their line red " + lineRed + " and snapped " + (it.Snaps - snapped) + ", health " + Health() + Verdict(good));
            }
            // On their grapple while they don't reel: the line keeps its length. Then they reel this player in, and stop.
            body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero;
            if (!Open(body.position, out here, out way)) say("On a line that isn't reeled in: NOT TESTED, no free place. RESULT SKIP");
            else
            {
                there = here + way * 11; BeamTest.Aim(body, here, there); Order(coop, 1, there); yield return Steps.Seconds(4);   // also until the protection is over
                Func<float> far = () => Vector3.Distance(body.position, there); Catching.TestTap = () => false;
                Order(coop, 34, there); for (var until = Time.time + 8; Time.time < until && !it.Held; ) yield return null;
                var kept = it.Held && !coop.ReelsMe(them);   // without this, run 236 measured how far somebody drifts whom nobody holds
                body.velocity = Vector3.zero; var from = far(); yield return Steps.Seconds(2); var came = from - far();
                body.velocity = -way * 3; var off = 0f; for (var until = Time.time + 2.5f; Time.time < until; ) { yield return null; off = Mathf.Max(off, far() - from); }
                Order(coop, 3, there); from = far(); for (var until = Time.time + 10; Time.time < until && far() > from - 2; ) yield return null;
                var pulled = from - far(); var quick = body.velocity.magnitude; Order(coop, 34, there); yield return Steps.Seconds(2.5f); var rest = far(); yield return Steps.Seconds(1.5f); var slid = Mathf.Abs(rest - far()); var on = it.Held && !coop.ReelsMe(them);
                Order(coop, 1, there); yield return Steps.Seconds(1); Catching.TestTap = null;
                say("On a line that isn't reeled in: held without reeling " + kept + ", and again after it " + on + ", came " + came.ToString("F2") + " m closer in 2 s, and got " + off.ToString("F2") + " m further at 3 m/s. Reeled in by " + pulled.ToString("F1") + " m, at " + quick.ToString("F1") + " m/s then, and stopped " + rest.ToString("F1") + " m from them, " + slid.ToString("F2") + " m of sliding after that" +
                    Verdict(kept && on && Mathf.Abs(came) < 0.3f && off > 0.2f && off < 1.8f && pulled >= 2 && rest > 2 && slid < 0.4f));
            }

            // The connection goes while we are held: everything has to work again.
            Order(coop, 3, there);
            for (var until = Time.time + 8; Time.time < until && !it.Held; ) yield return null;
            yield return null;
            var was = it.Held && service.IsActionBlocked(Act.ThrustMoveUp);
            it.Stop();
            say("Stopped while held: was held " + was + ", space bar works again " + !service.IsActionBlocked(Act.ThrustMoveUp) + Verdict(was && !service.IsActionBlocked(Act.ThrustMoveUp) && it.Blocked == 0));
            Order(coop, 1, there);
            yield return Steps.Seconds(1);
        }
    }
}