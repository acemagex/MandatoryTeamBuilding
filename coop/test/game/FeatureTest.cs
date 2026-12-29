// Test only. Pausing while others are in the ship, and tethers.
using System;
using System.Collections;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    // Counts the errors in the game's log that contain these words, until it is disposed of.
    sealed class Errors : IDisposable
    {
        readonly string mWords;
        public int Count;

        public Errors(string words) { mWords = words; Application.logMessageReceived += Heard; }
        public void Dispose() { Application.logMessageReceived -= Heard; }
        void Heard(string text, string trace, LogType type) { if (text.Contains(mWords)) Count++; }
    }

    static class FeatureTest
    {
        // m: alerts and dialog. An audio log, something Control says twice, and a suit warning that must stay here.
        public static IEnumerator Hear(Coop coop, Action<string> say)
        {
            var until = Time.realtimeSinceStartup + 20;
            while (coop.Sounds == null && Time.realtimeSinceStartup < until) yield return null;
            if (coop.Sounds == null) { say("Sounds: RESULT FAIL, not sharing"); yield break; }
            var all = Resources.FindObjectsOfTypeAll<TriggerableSpeechAsset>();
            foreach (var name in new[] { "suitVoice_player_vitality_fuel_low", "FN_0001_BuyYouABeer", "control_furnace_deposit_positive", "control_furnace_deposit_positive" })
            {
                if (name.StartsWith("control")) { Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Listening.Id("voiceLog"), true)); yield return Steps.Seconds(3); }
                var asset = all.FirstOrDefault(a => a.name == name);
                if (asset == null) { say("No line " + name); continue; }
                var sent = coop.Sounds.Sent; var played = coop.Sounds.Played;
                Main.EventSystem.Post(TriggerableSpeechEvent.GetEvent(null, asset.Data.TriggeredSpeech, null, null));
                yield return Steps.Seconds(4);
                say("Line " + name + ": told others " + (coop.Sounds.Sent - sent) + ", heard from others " + (coop.Sounds.Played - played) + ", " + coop.Sounds.Last);
            }
            Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Listening.Id("voiceLog"), true));
            yield return Steps.Seconds(1);
        }

        // U: lines another player set off, by the numbers of their recordings (from the 0.17.2 play test). The first as it was before B-016.
        public static IEnumerator Subtitles(Coop coop, string folder, Action<string> say)
        {
            var until = Time.realtimeSinceStartup + 20;
            while (coop.Sounds == null && Time.realtimeSinceStartup < until) yield return null;
            if (coop.Sounds == null || coop.Session == null || !coop.Session.Others().Any()) { say("Subtitles: not sharing. RESULT FAIL"); yield break; }
            var from = coop.Session.Others().First().Id;
            var lines = new[]
            {
                new Sound { Id = 2675993506, Keys = new[] { "character", "event", "tutorial_section" }, Values = new[] { "lou", "tutorial", "10_02_Scanner_End_pt03" } },
                new Sound { Id = 1405688183, Keys = new[] { "character", "event", "tutorial_section" }, Values = new[] { "lou", "tutorial", "10_04_PressurizeAirlock" } },
                new Sound { Id = 3041586670, Keys = new[] { "character", "event", "tutorial_section" }, Values = new[] { "weaver", "tutorial_nonseq", "01_XX_1stDeath" } },
                new Sound { Id = 4145859422, Keys = new[] { "character", "event", "outcome" }, Values = new[] { "control", "barge_deposit", "positive" } }
            };
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i]; var old = i == 0; var who = line.Values[0];
                for (until = Time.realtimeSinceStartup + 30; Shown() != null && Time.realtimeSinceStartup < until; ) yield return null;   // the crew's own lines first
                line.Visit = coop.Visit; line.Kind = Sounds.Say;
                using (var errors = new Errors("INVALID CHARACTER"))
                {
                    var played = coop.Sounds.Played;
                    Listening.TestNameless = old;
                    try { coop.Sounds.Receive(from, line); } finally { Listening.TestNameless = false; }
                    SubtitleEntry shown = null;
                    for (until = Time.realtimeSinceStartup + 10; shown == null && Time.realtimeSinceStartup < until; ) { yield return null; shown = Shown(); }
                    yield return Steps.Seconds(1.2f);
                    var name = shown == null ? "nobody" : shown.Character;
                    var words = shown == null ? "" : ((LocalizedTextMeshProUGUI)AccessTools.Field(typeof(SubtitleEntry), "m_LocSubLine").GetValue(shown)).TMProText.text;
                    var nameless = words.Contains("No Text Available") || name == "INVALID CHARACTER";
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, "shot-" + (6 + i) + ".png"));
                    yield return null; yield return null;
                    say("Subtitle of " + who + "'s recording " + line.Id + (old ? " as before B-016" : "") + ": played " + (coop.Sounds.Played - played) + ", " + coop.Sounds.Last + ", from " + name + ", " + words.Length + " letters" + (nameless ? ", the game's placeholder" : "") + ", " + errors.Count + " errors" +
                        ". RESULT " + ((old ? nameless && errors.Count > 0 : name == who && words.Length > 0 && !nameless && errors.Count == 0) ? "PASS" : "FAIL"));
                }
                Main.EventSystem.Post(TriggerableCancelSpeakerEvent.GetEvent(Listening.Id(who), false));
                yield return Steps.Seconds(2);
            }
            // How the game ranks a player's chat line against the crew's.
            using (var errors = new Errors("subtitle priority"))
            {
                var ranks = Main.Instance.MainSettings.SpeechSettings;
                int chat = ranks.GetCharacterSubtitlePriority("ShipCoop0"), weaver = ranks.GetCharacterSubtitlePriority("weaver"), logged = errors.Count;
                ranks.GetCharacterSubtitlePriority("nobody the game knows");
                say("Rank of a chat line " + chat + ", of Weaver " + weaver + ", " + logged + " errors, for an unknown name " + (errors.Count - logged) + ". RESULT " + (chat == -1 && weaver > chat && logged == 0 && errors.Count > logged ? "PASS" : "FAIL"));
            }
        }

        static SubtitleEntry Shown() { return UnityEngine.Object.FindObjectsOfType<SubtitleEntry>().FirstOrDefault(e => e.IsVisible && !e.IsHiding); }

        // v: on a joining PC, carries a part at 2 m/s, lets go, and watches whether it keeps going here.
        public static IEnumerator Throw(Coop coop, Action<string> say)
        {
            yield return Steps.Seconds(20);   // until the host's explosions and cuts have come through
            var all = Cutting.All().Where(p => p.Value != null).ToArray();
            var middle = all.Aggregate(Vector3.zero, (s, p) => s + p.Value.transform.position / all.Length);
            RaycastHit hit;
            var pick = all.Select(p => coop.Share.BodyOf(p.Key)).Where(b => b != null && !b.isKinematic && b.velocity.magnitude < 1).Distinct()
                .OrderByDescending(b => Vector3.Distance(b.worldCenterOfMass, middle))
                .FirstOrDefault(b => !b.SweepTest((b.worldCenterOfMass - middle).normalized, out hit, 14));
            if (pick == null) { say("Throw: nothing loose. RESULT FAIL"); yield break; }
            var way = (pick.worldCenterOfMass - middle).normalized * 2;
            var part = coop.Share.NameOf(pick);
            Sharing.TestHold = pick;
            for (var until = Time.time + 2; Time.time < until && pick != null; ) { pick.velocity = way; pick.angularVelocity = Vector3.zero; yield return new WaitForFixedUpdate(); }
            Sharing.TestHold = null;
            var from = pick.worldCenterOfMass; var began = Time.time; var least = 99f; var line = "";
            for (var next = 0f; Time.time - began < 4 && pick != null; )
            {
                var speed = Vector3.Dot(pick.velocity, way) / 2; least = Mathf.Min(least, speed);
                if (Time.time - began >= next) { line += " " + speed.ToString("F1"); next += 0.25f; }
                yield return new WaitForFixedUpdate();
            }
            var went = pick == null ? 0 : Vector3.Dot(pick.worldCenterOfMass - from, way) / 2;
            say("Throw: let go of " + part.ToString("x") + " (" + (pick == null ? 0 : pick.mass).ToString("F0") + " kg) at 2 m/s, speeds every 0.25 s:" + line + ". Slowest " + least.ToString("F2") + ", went " + went.ToString("F1") + " of 8 m. RESULT " + (least > 1.3f && went > 6 ? "PASS" : "FAIL"));
        }

        // Opens the pause menu's state for a while, as the game does, and checks that the ship carries on.
        public static IEnumerator Pause(Coop coop, Action<string> say)
        {
            var moves = coop.Share.Moving.MovesIn;
            Main.EventSystem.Post(TriggerGameStateChangeEvent.GetEvent(GameSession.GameState.Paused, false, GameSession.GameState.None));
            yield return Steps.Seconds(0.5f);
            var state = GameSession.CurrentGameState;
            float game = Time.time, real = Time.realtimeSinceStartup;
            yield return Steps.Seconds(4);
            var ran = (Time.time - game) / (Time.realtimeSinceStartup - real);
            Main.EventSystem.Post(TriggerGameStateChangeEvent.GetEvent(GameSession.GameState.Gameplay, false, GameSession.GameState.None));
            yield return Steps.Seconds(0.5f);
            var good = state == GameSession.GameState.Paused && ran > 0.9f && GameSession.CurrentGameState == GameSession.GameState.Gameplay && Time.timeScale == 1;
            say("Pausing: state " + state + ", time ran at " + (ran * 100).ToString("F0") + "%, others visible " + coop.VisibleCount + ", positions of parts received meanwhile " + (coop.Share.Moving.MovesIn - moves) + ", afterwards " + GameSession.CurrentGameState + " at speed " + Time.timeScale + ". RESULT " + (good ? "PASS" : "FAIL"));
        }

        // Presses every shared switch the way a player does, and looks at what changed. The stand-in player then presses them too.
        public static IEnumerator Use(Coop coop, Action<string> say)
        {
            BeamTest.Ready();
            var all = coop.Share.Switches;
            say("Switches: " + all.Things().Length + " shared, doors and rooms " + Text(all));
            foreach (var thing in all.Things().Where(t => !t.Asset.name.Contains("Thruster") && !t.Asset.name.Contains("Nacelle")))
            {
                if (thing == null) continue;
                var before = Text(all);
                var pressed = all.Pressed;
                foreach (var step in new[] { InteractionEvent.InteractionType.Init, InteractionEvent.InteractionType.ProgressStart, InteractionEvent.InteractionType.ProgressComplete, InteractionEvent.InteractionType.End })
                {
                    if (thing != null) Main.EventSystem.Post(InteractionEvent.GetEvent(step, thing));
                    yield return null;
                }
                yield return Steps.Seconds(5);
                var name = thing == null ? "(gone)" : (thing.Asset == null ? "?" : thing.Asset.name) + " on " + thing.StructurePartParent.name;
                var after = Text(all);
                var replayed = all.Replayed;
                say("  " + name + ": told " + (all.Pressed - pressed) + " steps, " + (before == after ? "doors and rooms the same" : before + " became " + after));
                yield return Steps.Seconds(7);
                say("    12 s later, " + (all.Replayed - replayed) + " presses by others: " + Text(all));
            }
            say("After the switches: " + all.Summary());
        }

        public static string Text(Switches all) { return string.Join(" ", all.All().OrderBy(s => s.Part).Select(s => (s.Part % 4096).ToString("x3") + ":" + s.Known.ToString("x2") + "/" + s.On.ToString("x2")).ToArray()); }

        // Ties something loose to something else with the game's own tether, and checks that it's pulled over.
        public static IEnumerator Tie(Coop coop, int seed, Action<string> say)
        {
            var tool = UnityEngine.Object.FindObjectOfType<TetherController>();
            if (tool == null) { say("Tethers: no tether tool. RESULT FAIL"); yield break; }
            var random = new System.Random(seed);
            var done = 0;
            foreach (var name in Cutting.All().Select(p => p.Key).OrderBy(n => random.Next()).ToArray())
            {
                if (done >= 2) break;
                var body = coop.Share.BodyOf(name);
                var part = Cutting.Find(name);
                if (part == null || body == null || body.isKinematic || body.mass > 400 || coop.Share.GroupSize(name) > 10) continue;
                RaycastHit from, to;
                if (!Line(body, out from, out to)) continue;
                done++;
                var other = to.collider.GetComponentInParent<StructurePart>();
                var point = typeof(TetherController).GetNestedType("CandidateHookPoint", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                var ours = from.collider.GetComponentInParent<StructurePart>();
                Set(tool, "mCandidateStartAnchor", Hook(point, body, ours ?? part, from));
                Set(tool, "mCandidateEndAnchor", Hook(point, to.rigidbody, other, to));
                var state = AccessTools.Field(typeof(TetherController), "mCandidateTetherState");
                state.SetValue(tool, Enum.ToObject(state.FieldType, 1));
                var tethers = OwnRopes.Count;
                var carried = coop.Share.Carried;
                AccessTools.Method(typeof(TetherController), "TryCreateTether").Invoke(tool, null);
                var start = body.worldCenterOfMass;
                var local = to.rigidbody.transform.InverseTransformPoint(to.point);
                var apart = Vector3.Distance(start, to.point);
                yield return Steps.Seconds(1.5f);
                var made = OwnRopes.Count > tethers;
                yield return Steps.Seconds(5);
                if (body == null || to.rigidbody == null) { say("Tether " + done + ": what it was on is gone"); continue; }
                var now = Vector3.Distance(body.worldCenterOfMass, to.rigidbody.transform.TransformPoint(local));
                var told = coop.Share.Carried - carried;
                var good = made && now < apart - 0.5f && (!coop.Share.Follows || told > 5);   // only what the others couldn't guess: 25 times a second while it is pulled, once a second after that
                say("Tether " + done + ": " + name.ToString("x") + " " + part.name + ", " + body.mass.ToString("F0") + " kg, " + (made ? "tied" : "NOT tied") + " to " + (other == null ? "?" : other.name) + ", from " + apart.ToString("F2") + " m to " + now.ToString("F2") + " m away, moved " + Vector3.Distance(start, body.worldCenterOfMass).ToString("F2") + " m" +
                    (coop.Share.Follows ? ", told the host " + told + " times" : "") + ". RESULT " + (good ? "PASS" : "FAIL"));
            }
            if (done == 0) say("Tethers: nothing to tie. RESULT FAIL");
        }

        // Fires the real grapple at a few parts, holds on for a moment and lets go. The stand-in player writes down what it was told.
        public static IEnumerator Grapple(Coop coop, int seed, Action<string> say)
        {
            BeamTest.Ready();
            var hands = UnityEngine.Object.FindObjectOfType<EquipmentController>();
            AccessTools.Method(typeof(EquipmentController), "SetEquipment").Invoke(hands, new object[] { EquipmentController.Equipment.GrappleHook });
            yield return Steps.Seconds(1);
            var hook = UnityEngine.Object.FindObjectOfType<GrapplingHook>();
            var body = BeamTest.Body();
            if (hook == null || body == null) { say("Grapple: no tool. RESULT FAIL"); yield break; }
            var random = new System.Random(seed);
            int tried = 0, held = 0;
            foreach (var pair in Cutting.All().OrderBy(p => random.Next()).ToArray())
            {
                if (held >= 3 || tried >= 12) break;
                Vector3 at;
                var from = pair.Value == null ? null : BeamTest.Spot(pair.Value, ~0, out at, 6, 4);
                if (from == null) continue;
                BeamTest.Spot(pair.Value, ~0, out at, 6, 4);
                tried++;
                for (var until = Time.time + 0.5f; Time.time < until; ) { BeamTest.Aim(body, from.Value, at); yield return null; }
                BeamTest.Press(10);   // the game's own number for firing the grapple
                yield return Steps.Seconds(1.5f);
                RopeEnd end;
                var rope = OwnRopes.Grapple(out end);
                if (rope == Rope.Hooked) { held++; say("Grapple: hooked on " + end.Part.ToString("x") + " at " + Vector3.Distance(hook.GrappledRigidbodyHitPoint, at).ToString("F2") + " m from where it was aimed"); }
                BeamTest.LetGo();
                yield return Steps.Seconds(0.7f);
                if (OwnRopes.Grapple(out end) != Rope.None) say("Grapple: still out after letting go. RESULT FAIL");
            }
            say("Grapple: held on " + held + " of " + tried + " times. RESULT " + (held > 0 ? "PASS" : "FAIL"));
        }

        static void Set(object on, string field, object value) { AccessTools.Field(typeof(TetherController), field).SetValue(on, value); }

        static object Hook(Type point, Rigidbody body, StructurePart part, RaycastHit hit)
        {
            return Activator.CreateInstance(point, body, part, body.transform.InverseTransformPoint(hit.point), body.transform.InverseTransformDirection(hit.normal));
        }

        // A free line of 3 to 12 m from this body to another.
        static bool Line(Rigidbody body, out RaycastHit from, out RaycastHit to)
        {
            from = to = new RaycastHit();
            var middle = body.worldCenterOfMass;
            for (var i = 0; i < 60; i++)
            {
                var y = 1 - 2 * (i + 0.5f) / 60; var r = Mathf.Sqrt(1 - y * y); var turn = i * 2.399963f;
                var way = new Vector3(r * Mathf.Cos(turn), y, r * Mathf.Sin(turn));
                var hits = Physics.RaycastAll(middle, way, 12, ~0, QueryTriggerInteraction.Ignore).Where(h => h.rigidbody != body).OrderBy(h => h.distance).ToArray();
                if (hits.Length == 0 || hits[0].distance < 3 || hits[0].rigidbody == null || hits[0].collider.GetComponentInParent<StructurePart>() == null) continue;
                var back = Physics.RaycastAll(hits[0].point - way * 0.05f, -way, 12, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
                if (back.Length == 0 || back[0].rigidbody != body || back[0].distance < 2) continue;
                from = back[0]; to = hits[0];
                return true;
            }
            return false;
        }
    }
}