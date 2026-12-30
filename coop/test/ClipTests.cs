// Tests reading, playing and choosing clips, without the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("clips")]
        static void ClipTests()
        {
            Test("a clip plays what was written into it", ClipReads);
            Test("the converter and this reader mean the same bytes", ClipBytes);
            Test("broken clips are refused, unknown bones left out", ClipRefused);
            Test("clips from before the thumb had a root still play", ClipOlder);
            Test("a loop goes round without a jump, and says each event once a round", ClipLoops);
            Test("one move fades into the next", ClipFades);
            Test("a joint that has far to go takes longer, and goes one way round", ClipFar);
            Test("a move for the upper body leaves the legs alone", ClipUpper);
            Test("thrusting starts, holds, stops and drifts", ClipThrusts);
            Test("a short push doesn't stretch the body out", ClipTap);
            Test("the tool changes in the middle of the move for it", ClipSwaps);
            Test("a hand that is still down only takes the newest tool", ClipSwapsAgain);
            Test("whoever uses the tool has it in front of them", ClipSwapEnds);
            Test("a hand that has put its tool away doesn't come up empty", ClipPutsAway);
            Test("a move once, over what the thrusters do", ClipActs);
            Test("what lasts is held until it ends, and goes before a push", ClipLasts);
            Test("a stump is held by the upper body, and a lost tool arm switches nothing", ClipStumps);
            Test("a tool is held ready, except when the hands are needed", ClipReady);
            Test("a blow goes on top of whatever plays", ClipAdded);
            Test("a blow doesn't push a hand into the chest", ClipSpares);
            Test("nor a leg into a hand that lies on it", ClipSparesLeg);
            Test("holding on to something heavy, and pushing off from it", ClipHoldsOn);
            Test("our clips are known by their names", ClipKnown);
            Test("every clip in the mod can be read, and something plays it", ClipsOfTheMod);
            Test("without any clip the body still hangs well", ClipNone);
        }

        // Tests.csproj puts the same files into this program as ShipCoop.csproj does into the mod.
        static void ClipsOfTheMod()
        {
            var wrong = new List<string>(); var own = ClipStore.Own(wrong.Add); Check(wrong.Count == 0, string.Join("; ", wrong));
            foreach (var name in BodyClips.Approved) Check(name.StartsWith("hit_", StringComparison.Ordinal) && own[name] != null, "the owner approved " + name + ", and it isn't there");
            foreach (var name in new[] { BodyClips.Drift, BodyClips.SwitchTool, "thrust_hold" }) Check(own[name] != null, "there is a clip " + name);
            foreach (var name in new[] { "burn_hold", "burn_b_hold" }) Check(own[name].Events.Any(e => e.Name == BodyClips.Hit), name + " says when a hand hits the suit");
            Check(own[BodyClips.PushOff].Events.Count(e => e.Name == BodyClips.LetGo) == 1, "pushing off says when the hands leave the wall");
            Check(string.Join(" ", own[BodyClips.SwitchTool].Events.Select(e => e.Name)) == "swap up", "changing the tool says when that is, and when the hand comes up");
            // The code takes the right arm over where the move for changing the tool ends. It once held the tool 6 cm lower and 7 cm further back, and there it slid to after every change.
            // With the suit's own arm, elbow and wrist from the joint before them in the resting pose: the arm of these tests' stand-in has the same length but another shape, and is 5 cm off.
            P3 upper = new P3(0.3153f, -0.0161f, -0.0753f), fore = new P3(0.2070f, 0.0225f, 0.0780f);
            foreach (var (name, when) in new[] { (BodyClips.SwitchTool, 0f), (BodyClips.SwitchTool, own[BodyClips.SwitchTool].Seconds), (BodyClips.ToolReady, 0f) })
            {
                var pose = new BodyPose(); own[name].At(when, pose); var j = new Joints(Person()); j.Set(pose); var elbow = j.Turned(Bones.RightShoulder) * upper;
                Close(elbow + j.Turned(Bones.RightElbow) * fore, BodyMotion.ToolHand, 0.02, name + " has the hand with a tool where the code holds it, after " + when + " s"); Close(elbow, BodyMotion.ToolElbow, 0.03, "and the elbow");
            }
            foreach (var name in own.Names)
            {
                var clip = own[name]; Check(clip.Seconds > 0.1f && clip.Seconds < 20, name + " takes " + clip.Seconds + " s"); var pose = new BodyPose(); clip.At(clip.Seconds / 2, pose);
                Check(pose.Turn.Take(Bones.Count).All(q => Math.Abs(q.X * q.X + q.Y * q.Y + q.Z * q.Z + q.W * q.W - 1) < 0.01f), name + " has whole turns");
            }
        }

        // ---- Writing one, as glb2clip.py does

        static ushort[] Packed(Q4 q)
        {
            var v = new[] { q.X, q.Y, q.Z, q.W }; var big = 0; for (var i = 1; i < 4; i++) if (Math.Abs(v[i]) > Math.Abs(v[big])) big = i; var sign = v[big] < 0 ? -1 : 1;
            var three = v.Where((x, i) => i != big).Select(x => (ushort)Math.Round((x * sign / 0.70710678 + 1) / 2 * 32767)).ToArray(); three[0] |= (ushort)(big >> 1 << 15); three[1] |= (ushort)((big & 1) << 15); return three;
        }

        static byte[] Written(string[] bones, BodyPose[] frames, bool loops, Action<BinaryWriter> more = null, int rate = 30)
        {
            var all = new MemoryStream(); var w = new BinaryWriter(all, Encoding.ASCII); w.Write("SCAN".ToCharArray()); w.Write((byte)1); w.Write((byte)rate); w.Write((byte)(loops ? 1 : 0)); w.Write((ushort)frames.Length); w.Write((byte)bones.Length); foreach (var b in bones) w.Write(b);
            foreach (var f in frames) { foreach (var m in new[] { f.Move.X, f.Move.Y, f.Move.Z }) w.Write((short)Math.Round(m / 0.0002)); foreach (var b in bones) foreach (var v in Packed(Bones.Of(b) < 0 || Bones.Of(b) >= Bones.Count ? Q4.About(P3.Up, 77) : f.Turn[Bones.Of(b)])) w.Write(v); }
            if (more != null) { w.Write("MORE".ToCharArray()); more(w); } w.Flush(); return all.ToArray();
        }

        static BodyPose Posed(int bone, float degrees, float high = 0) { var p = new BodyPose(); p.Turn[bone] = Q4.About(P3.Right, degrees); p.Move = new P3(0, high, 0); return p; }

        static void ClipReads()
        {
            var turn = Q4.About(new P3(0.3f, -0.8f, 0.5f).Unit, 170); var last = Posed(Bones.RightKnee, 60, -0.35f); last.Turn[Bones.Head] = turn; last.Move.X = 0.1234f;
            var c = Clip.Read("test", Written(new[] { "rig_pelvis", "rig_right_knee", "rig_head" }, new[] { new BodyPose(), Posed(Bones.RightKnee, 30), last }, false)); Check(c.Frames == 3 && c.Rate == 30 && !c.Loops && c.Name == "test" && c.Keeps == ClipKeeps.Nothing && c.Events.Count == 0, "what it says about itself"); Near(c.Seconds, 2 / 30.0, 1e-6, "how long");
            var p = new BodyPose(); p.Turn[Bones.LeftKnee] = Q4.About(P3.Right, 12); c.At(0, p); Near(p.Turn[Bones.RightKnee].Angle, 0, 0.02, "the first frame"); Near(p.Turn[Bones.LeftKnee].Angle, 12, 1e-3, "a bone that isn't in it stays");
            c.At(0.5f / 30, p); Near(p.Turn[Bones.RightKnee].AngleAbout(P3.Right), 15, 0.05, "between two frames"); c.At(9, p); Near(p.Turn[Bones.RightKnee].AngleAbout(P3.Right), 60, 0.02, "after its end it stays there"); Near(Q4.Apart(p.Turn[Bones.Head], turn), 0, 0.05, "a turn about any line"); Close(p.Move, last.Move, 0.0002, "where the pelvis goes"); c.At(-1, p); Near(p.Move.Y, 0, 1e-6, "before it begins");
        }

        // test_glb2clip.py has the same bytes. When one of the two changes, the other must.
        static void ClipBytes()
        {
            var hex = "5343414E" + "01" + "1E" + "00" + "0100" + "02" + "0A7269675F70656C766973" + "0E7269675F72696768745F6B6E6565" + "0000" + "F401" + "18FC" + "00C000C00040" + "40ED00C00040" + "4D4F5245" + "03" + "01" + "0000" + "03736179";
            var c = Clip.Read("bytes", Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray()); var p = new BodyPose(); c.At(0, p); Close(p.Move, new P3(0, 0.1f, -0.2f), 1e-5, "the pelvis"); Near(p.Turn[Bones.RightKnee].AngleAbout(P3.Right), 60, 0.02, "the knee"); Near(p.Turn[0].Angle, 0, 0.02, "and not the pelvis");
            Check(c.Keeps == (ClipKeeps.UpperBody | ClipKeeps.Hands) && c.Events.Count == 1 && c.Events[0].Name == "say" && c.Events[0].Seconds == 0, "what it keeps, and its event");
            // The largest of the four numbers can be any of them.
            foreach (var one in new[] { new KeyValuePair<P3, string>(P3.Right, "00400040406D"), new KeyValuePair<P3, string>(P3.Ahead, "00C00040406D") })
            {
                var turn = Q4.About(one.Key, 120); Check(string.Concat(Packed(turn).Select(v => (v & 255).ToString("X2") + (v >> 8).ToString("X2"))) == one.Value, "the bytes of 120 degrees"); var pose = new BodyPose(); pose.Turn[Bones.Head] = turn; Clip.Read("turn", Written(new[] { "rig_head" }, new[] { pose }, false)).At(0, p); Near(Q4.Apart(p.Turn[Bones.Head], turn), 0, 0.05, "and back");
            }
        }

        static void ClipRefused()
        {
            var good = Written(new[] { "rig_pelvis", "rig_tail", Bones.Names[Bones.RightTwist] }, new[] { new BodyPose(), new BodyPose() }, false, w => { w.Write((byte)0); w.Write((byte)1); w.Write((ushort)1); w.Write("end"); }); var p = new BodyPose(); Clip.Read("good", good).At(0, p); Check(p.Turn.All(q => q.Angle < 0.02f), "a bone we don't know moves nothing, nor one that only our code turns");
            var frames = good.Length - 12;   // what follows them is "MORE", one byte, one byte, two bytes, and a name of three letters
            for (var n = 0; n < good.Length; n++) { var some = good.Take(n).ToArray(); if (n >= frames && n < frames + 4) Clip.Read("cut", some); else Throws(() => Clip.Read("cut", some), "only " + n + " bytes of it"); }
            Throws(() => Clip.Read("other", new byte[] { 1, 2, 3, 4, 5, 6 }), "something else"); var later = (byte[])good.Clone(); later[4] = 2; Throws(() => Clip.Read("later", later), "a later version"); Throws(() => Clip.Read("empty", Written(new[] { "rig_pelvis" }, new BodyPose[0], false)), "no frames");
            Clip.Read("spare", good.Take(frames).Concat(new byte[] { 9, 9, 9, 9, 9 }).ToArray());   // something we don't know behind it
        }

        // They have the names of 51 bones, in the order of that time.
        static void ClipOlder()
        {
            var names = Enumerable.Range(0, Bones.Count).Where(b => Bones.InGame(b) == b).Select(b => Bones.Names[b]).ToArray(); Check(names.Length == 51 && !names.Any(n => n.EndsWith("thumb0")), "as many as they had"); var said = new List<string>();
            var turned = new BodyPose(); for (var b = 0; b < Bones.Count; b++) turned.Turn[b] = Q4.About(P3.Ahead, 3 + b); var old = Clip.Read("old", Written(names.Reverse().ToArray(), Enumerable.Repeat(turned, 60).ToArray(), false));
            var root = new[] { Bones.Of("rig_left_hand_thumb0"), Bones.Of("rig_right_hand_thumb0") }; var bent = new BodyPose(); foreach (var b in root) bent.Turn[b] = Q4.About(P3.Right, 25); var made = Clip.Read("made", Written(Bones.Names.Take(Bones.Count).ToArray(), Enumerable.Repeat(bent, 60).ToArray(), false));
            var layer = new ClipLayer(false); layer.Play(old, 0); layer.Step(0.01f, said); var p = new BodyPose(); layer.Put(p);
            for (var b = 0; b < Bones.Count; b++) Near(p.Turn[b].Angle, root.Contains(b) ? 0 : 3 + b, 0.05, "every bone turns as it did, and the new one rests: " + Bones.Names[b]);
            // One that has it, then an old one again: the thumb has to go back, evenly.
            layer.Play(made, 0); layer.Step(0.01f, said); p.Clear(); layer.Put(p); foreach (var b in root) Near(p.Turn[b].Angle, 25, 0.05, "a new clip turns it"); layer.Play(old, 0.2f); var last = 25f;
            for (var i = 0; i < 25; i++) { layer.Step(0.01f, said); p.Clear(); layer.Put(p); foreach (var b in root) { var now = p.Turn[b].Angle; Check(now <= last + 0.05f && last - now < 4, "evenly: " + last + " to " + now); } last = p.Turn[root[0]].Angle; } Near(last, 0, 0.05, "and it rests again");
        }

        // ---- Playing

        sealed class MadeMove : IBodyMove
        {
            public string Name { get; set; } public float Seconds { get; set; } public bool Loops { get; set; } public ClipKeeps Keeps { get; set; } public IList<ClipEvent> Events { get; set; } public BodyPose Pose = new BodyPose();
            public void At(float seconds, BodyPose into) { into.Copy(Pose); }
        }

        static MadeMove MakeMove(string name, float seconds, bool loops = false, ClipKeeps keeps = ClipKeeps.Nothing, params ClipEvent[] events) { return new MadeMove { Name = name, Seconds = seconds, Loops = loops, Keeps = keeps, Events = events }; }

        static void ClipLoops()
        {
            var frames = Enumerable.Range(0, 30).Select(i => Posed(Bones.Spine1, 20 * (float)Math.Sin(i * Math.PI / 15))).ToArray(); var c = Clip.Read("round", Written(new[] { "rig_pelvis", "rig_spine1" }, frames, true)); Near(c.Seconds, 1, 1e-6, "30 frames are a whole second"); var p = new BodyPose(); var last = 0f;
            for (var i = 0; i < 300; i++) { c.At(i / 100f, p); var a = p.Turn[Bones.Spine1].AngleAbout(P3.Right); if (i > 0) Check(Math.Abs(a - last) < 1.5f, "a jump at " + i / 100f + " s: " + last + " to " + a); last = a; }
            var layer = new ClipLayer(false); var said = new List<string>(); layer.Play(MakeMove("m", 1, true, ClipKeeps.Nothing, new ClipEvent { Seconds = 0, Name = "start" }, new ClipEvent { Seconds = 0.5f, Name = "middle" }), 0.2f); for (var i = 0; i < 273; i++) layer.Step(1 / 60f, said);   // 4.55 s
            Check(said.Count(s => s == "start") == 5 && said.Count(s => s == "middle") == 5, "rounds: " + string.Join(" ", said)); said.Clear(); layer.Step(3, said); Check(said.Count == 6, "none is lost in a long frame: " + said.Count);
            layer = new ClipLayer(false); said.Clear(); layer.Play(MakeMove("once", 1, false, ClipKeeps.Nothing, new ClipEvent { Seconds = 1, Name = "end" }), 0); for (var i = 0; i < 200; i++) layer.Step(1 / 60f, said); Check(said.Count == 1 && layer.Done, "an event at the very end comes once");
        }

        static void ClipFades()
        {
            MadeMove a = MakeMove("a", 5), b = MakeMove("b", 5); a.Pose = Posed(Bones.RightKnee, 0); b.Pose = Posed(Bones.RightKnee, 80); var layer = new ClipLayer(false); var said = new List<string>(); Func<float> knee = () => { var p = new BodyPose(); layer.Put(p); return p.Turn[Bones.RightKnee].AngleAbout(P3.Right); };
            layer.Play(b, 0); layer.Step(0.01f, said); Near(knee(), 80, 0.01, "without a fade it is there at once"); layer.Play(a, 0.3f); var last = 80f; for (var i = 0; i < 30; i++) { layer.Step(0.01f, said); var k = knee(); Check(k <= last + 0.01f && last - k < 5, "evenly"); last = k; } Near(last, 0, 0.2, "after 0.3 s only the new one"); Check(layer.Now == a, "and it is the one that plays");
            for (var i = 0; i < 20; i++) { layer.Play(i % 2 == 0 ? b : a, 0.3f); layer.Step(0.01f, said); } Check(!float.IsNaN(knee()), "many at once"); layer.Stop(0.1f); for (var i = 0; i < 12; i++) layer.Step(0.01f, said); Near(knee(), 0, 1e-3, "stopped: nothing is left"); Check(layer.Now == null && layer.Done, "and nothing plays");
            // Two clips that each know only one bone: the first one's goes back to how the body hangs.
            var bent = Clip.Read("bent", Written(new[] { "rig_right_knee" }, Enumerable.Repeat(Posed(Bones.RightKnee, 60), 90).ToArray(), false)); var nod = Clip.Read("nod", Written(new[] { "rig_head" }, Enumerable.Repeat(Posed(Bones.Head, 20), 90).ToArray(), false)); Func<float> hangs = () => { var p = Posed(Bones.RightKnee, 10); layer.Put(p); return p.Turn[Bones.RightKnee].AngleAbout(P3.Right); };
            layer = new ClipLayer(false); layer.Play(bent, 0); layer.Step(0.01f, said); Near(hangs(), 60, 0.05, "bent"); layer.Play(nod, 0.2f); last = 60; for (var i = 0; i < 25; i++) { layer.Step(0.01f, said); var k = hangs(); Check(last - k < 8 && k <= last + 0.05f, "evenly: " + last + " to " + k); last = k; } Near(last, 10, 0.05, "and hangs again");
        }

        static void ClipFar()
        {
            // About half a turn apart, and both still turning: the shorter way round changes sides in the middle of the fade.
            const float Most = 12.5f;   // degrees in 1/60 s, so 25 in 1/30, as the animation page has it for a clip
            MadeMove a = MakeMove("a", 5), b = MakeMove("b", 5); var layer = new ClipLayer(true); var said = new List<string>(); var last = Q4.None; var time = 0f;
            Func<Q4> hand = () => { time += 1 / 60f; a.Pose = Posed(Bones.LeftHand, -20 * time); b.Pose = Posed(Bones.LeftHand, 172 + 30 * time); layer.Step(1 / 60f, said, 300); var p = new BodyPose(); layer.Put(p); return p.Turn[Bones.LeftHand]; };
            Action<int, string> goes = (frames, what) => { for (var i = 0; i < frames; i++) { var now = hand(); Check(Q4.Apart(last, now) < Most, what + ", frame " + i + ": " + Q4.Apart(last, now) + " degrees at once"); last = now; } };
            layer.Play(a, 0); last = hand(); layer.Play(b, 0.2f); goes(45, "to the other"); Near(Q4.Apart(last, b.Pose.Turn[Bones.LeftHand]), 0, 0.1, "there"); layer.Stop(0.12f); goes(45, "and away"); Near(last.Angle, 0, 0.1, "nothing is left"); Check(layer.Now == null, "and nothing plays");
            // A short way takes as long as it was told.
            a = MakeMove("a", 5); b = MakeMove("b", 5); b.Pose = Posed(Bones.RightKnee, 40); layer = new ClipLayer(false); layer.Play(a, 0); layer.Step(1 / 60f, said, 300); layer.Put(new BodyPose()); layer.Play(b, 0.2f); for (var i = 0; i < 12; i++) { layer.Step(1 / 60f, said, 300); layer.Put(new BodyPose()); }
            var near = new BodyPose(); layer.Step(1 / 600f, said, 300); layer.Put(near); Near(near.Turn[Bones.RightKnee].Angle, 40, 0.1, "a short way");
        }

        static void ClipUpper()
        {
            var wave = MakeMove("wave", 1, false, ClipKeeps.UpperBody | ClipKeeps.Hands); wave.Pose = Posed(Bones.RightKnee, 90, 0.5f); wave.Pose.Turn[Bones.Spine2] = Q4.About(P3.Right, 40); var layer = new ClipLayer(true); var said = new List<string>(); layer.Play(wave, 0.1f); Check(layer.Keeps(ClipKeeps.Hands) == 0, "it fades in, also from nothing"); for (var i = 0; i < 20; i++) layer.Step(0.01f, said);
            var p = new BodyPose(); layer.Put(p); Check(p.Turn[Bones.RightKnee].Angle == 0 && p.Move.Y == 0, "legs and hips stay"); Near(p.Turn[Bones.Spine2].Angle, 40, 0.01, "the chest moves"); Near(layer.Keeps(ClipKeeps.Hands), 1, 1e-5, "the hands are its own"); Near(layer.Keeps(ClipKeeps.Head), 0, 1e-5, "the head isn't");
        }

        // ---- Choosing

        static ClipStore Stored(params MadeMove[] moves) { var store = new ClipStore(); foreach (var m in moves) store.Add(m); return store; }
        static BodyClips Chosen(params MadeMove[] moves) { return new BodyClips(Stored(moves), Person()); }
        static void Play(BodyClips clips, float seconds, Push push, Tool tool = Tool.None, List<string> names = null, bool busy = false)
        {
            for (var i = 0; i < Math.Round(seconds * 60); i++) { clips.Step(new BodyFeel(), 1 / 60f, push, tool, busy); if (names != null && names.LastOrDefault() != clips.Playing) names.Add(clips.Playing); }
        }

        static void ClipThrusts()
        {
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("thrust_start", 0.8f), MakeMove("thrust_hold", 2, true), MakeMove("thrust_stop", 1.6f), MakeMove("thrust_left_hold", 1, true)); var names = new List<string>();
            Play(clips, 1, Push.None, Tool.None, names); Play(clips, 3, Push.Forward, Tool.None, names); Play(clips, 3, Push.None, Tool.None, names); Check(names.SequenceEqual(new[] { "drift", "thrust_start", "thrust_hold", "thrust_stop", "drift" }), string.Join(" ", names));
            names.Clear(); Play(clips, 1.5f, Push.Forward | Push.Up, Tool.None, names); Play(clips, 1, Push.Left, Tool.None, names); Play(clips, 1, Push.Up, Tool.None, names); Check(names.SequenceEqual(new[] { "drift", "thrust_start", "thrust_hold", "thrust_left_hold", "drift" }), "one without a start, and one that isn't there: " + string.Join(" ", names));
            // The other way round in the middle of it, and only a push, with no drift to come from.
            clips = Chosen(MakeMove("drift", 4, true), MakeMove("thrust_start", 0.8f), MakeMove("thrust_hold", 2, true), MakeMove("thrust_stop", 1.6f), MakeMove("thrust_back_hold", 2, true)); names.Clear(); Play(clips, 1, Push.None, Tool.None, names); Play(clips, 0.5f, Push.Forward, Tool.None, names); Play(clips, 1, Push.Back, Tool.None, names); Play(clips, 1.5f, Push.Forward, Tool.None, names); Play(clips, 0.5f, Push.None, Tool.None, names); Play(clips, 0.5f, Push.Forward, Tool.None, names);
            Check(names.SequenceEqual(new[] { "drift", "thrust_start", "thrust_back_hold", "thrust_start", "thrust_hold", "thrust_stop", "thrust_start" }), "back and forth: " + string.Join(" ", names));
            var alone = MakeMove("thrust_hold", 2, true); alone.Pose = Posed(Bones.RightKnee, 0); clips = Chosen(alone); Play(clips, 0.5f, Push.None); var last = clips.Pose.Turn[Bones.RightKnee].Angle; for (var i = 0; i < 60; i++) { clips.Step(new BodyFeel(), 1 / 60f, Push.Forward, Tool.None); var k = clips.Pose.Turn[Bones.RightKnee].Angle; Check(Math.Abs(k - last) < 8, "it fades in from how the body hangs: " + last + " to " + k); last = k; } Near(last, 0, 0.1, "and is there");
            Check(BodyClips.Unused(Stored(MakeMove("drift", 4, true), MakeMove("thrust_hold", 2, true), MakeMove("thrust_stop", 2), MakeMove("choke_stop", 1), MakeMove("trust_hold", 2, true))).OrderBy(n => n).SequenceEqual(new[] { "choke_stop", "trust_hold" }), "names that nothing plays are told");
        }

        static void ClipTap()
        {
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("thrust_start", 0.8f), MakeMove("thrust_hold", 2, true), MakeMove("thrust_stop", 1.6f)); var names = new List<string>(); Play(clips, 1, Push.None, Tool.None, names); Play(clips, 0.1f, Push.Forward, Tool.None, names); Play(clips, 1, Push.None, Tool.None, names); Check(names.Count == 1, "a tap: " + string.Join(" ", names));
            Play(clips, 2, Push.Forward, Tool.None, names); Play(clips, 0.1f, Push.None, Tool.None, names); Play(clips, 1, Push.Forward, Tool.None, names); Check(names.Last() == "thrust_hold" && names.Count == 3, "a short gap doesn't end it: " + string.Join(" ", names));
        }

        static void ClipSwaps()
        {
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("switch_tool", 1.5f, false, ClipKeeps.UpperBody | ClipKeeps.Hands, new ClipEvent { Seconds = 0.73f, Name = "swap" })); Play(clips, 0.5f, Push.None, Tool.Grapple); Check(clips.Shown == Tool.Grapple && clips.Over == null, "the first tool is there at once");
            Play(clips, 0.5f, Push.None, Tool.Cutter); Check(clips.Shown == Tool.Grapple && clips.Over == "switch_tool" && clips.Playing == "drift", "still the old one"); Near(clips.Hands, 1, 0.01, "the hands belong to the move"); Play(clips, 0.1f, Push.None, Tool.Scanner); Check(clips.Shown == Tool.Grapple, "changed again on the way"); Play(clips, 0.2f, Push.None, Tool.Scanner); Check(clips.Shown == Tool.Scanner, "it comes back with the newest");
            Play(clips, 2, Push.None, Tool.Scanner); Check(clips.Over == null, "and it ends"); Near(clips.Hands, 0, 1e-4, "the hands are free"); var without = Chosen(MakeMove("drift", 4, true)); Play(without, 0.1f, Push.None, Tool.Grapple); Play(without, 1 / 60f, Push.None, Tool.Cutter); Check(without.Shown == Tool.Cutter, "without a move for it at once");
        }

        static void ClipSwapsAgain()
        {
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("switch_tool", 2.5f, false, ClipKeeps.UpperBody | ClipKeeps.Hands, new ClipEvent { Seconds = 0.43f, Name = "swap" }, new ClipEvent { Seconds = 0.8f, Name = "up" })); Play(clips, 0.5f, Push.None, Tool.Grapple); Play(clips, 0.3f, Push.None, Tool.Cutter); Play(clips, 0.05f, Push.None, Tool.Scanner); Check(clips.Shown == Tool.Grapple, "before the swap it waits for that");
            Play(clips, 0.15f, Push.None, Tool.Scanner); Check(clips.Shown == Tool.Scanner, "the newest"); Play(clips, 1 / 60f, Push.None, Tool.Cutter); Check(clips.Shown == Tool.Cutter && clips.Over == "switch_tool", "after it at once, as the hand is down"); Play(clips, 1.9f, Push.None, Tool.Cutter); Check(clips.Over == "switch_tool", "not over yet");
            Play(clips, 0.2f, Push.None, Tool.Cutter); Check(clips.Over == null, "and it hasn't begun again");
            Play(clips, 1, Push.None, Tool.Grapple); Check(clips.Shown == Tool.Grapple, "once more"); Play(clips, 0.3f, Push.None, Tool.Scanner); Check(clips.Shown == Tool.Grapple, "with the hand up it goes down again first"); Play(clips, 0.2f, Push.None, Tool.Scanner); Check(clips.Shown == Tool.Scanner, "and then it changes");
            Play(clips, 1.9f, Push.None, Tool.Scanner); Check(clips.Over == "switch_tool", "from the beginning"); Play(clips, 0.3f, Push.None, Tool.Scanner); Check(clips.Over == null, "to its end");
        }

        static void ClipSwapEnds()
        {
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("tool_ready", 4, true, ClipKeeps.UpperBody), MakeMove("switch_tool", 2.5f, false, ClipKeeps.UpperBody | ClipKeeps.Hands, new ClipEvent { Seconds = 0.43f, Name = "swap" }, new ClipEvent { Seconds = 0.8f, Name = "up" })); Play(clips, 0.5f, Push.None, Tool.Grapple); Play(clips, 0.2f, Push.None, Tool.Cutter); Check(clips.Shown == Tool.Grapple && clips.Over == "switch_tool", "on the way");
            Near(clips.Hands, 1, 1e-4, "the hands belong to the move"); Near(clips.LeftFree, 1, 1e-4, "but the left one may hold on"); Play(clips, 1 / 60f, Push.None, Tool.Cutter, null, true); Check(clips.Shown == Tool.Cutter && clips.Over == "tool_ready", "used: it is there at once, and " + clips.Over);
            Play(clips, 0.5f, Push.None, Tool.Cutter, null, true); Near(clips.Hands, 0, 1e-4, "and code has the hand on it"); Near(clips.LeftFree, 0, 1e-4, "nothing to leave out"); Play(clips, 1, Push.None, Tool.Cutter); Check(clips.Over == "tool_ready", "it doesn't come back afterwards");
            Play(clips, 1 / 60f, Push.None, Tool.None, null, true); Check(clips.Shown == Tool.None && clips.Over == null, "a hand that takes hold of something puts nothing away first: " + clips.Over); Play(clips, 1, Push.None, Tool.None); Check(clips.Over == null, "nor later");
            clips.Is = BodyState.Choking; clips = Chosen(MakeMove("drift", 4, true), MakeMove("choke_hold", 4, true, ClipKeeps.Hands | ClipKeeps.Head)); clips.Is = BodyState.Choking; Play(clips, 1, Push.None); Near(clips.Hands, 1, 1e-4, "both hands at the neck"); Near(clips.LeftFree, 0, 1e-4, "also the left one");
        }

        static void ClipPutsAway()
        {
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("tool_ready", 4, true, ClipKeeps.UpperBody), MakeMove("switch_tool", 2.5f, false, ClipKeeps.UpperBody | ClipKeeps.Hands, new ClipEvent { Seconds = 0.43f, Name = "swap" }, new ClipEvent { Seconds = 0.8f, Name = "up" })); Play(clips, 0.5f, Push.None, Tool.Grapple); Play(clips, 0.3f, Push.None, Tool.None); Check(clips.Shown == Tool.Grapple && clips.Over == "switch_tool", "the hand takes it away");
            Play(clips, 0.2f, Push.None, Tool.None); Check(clips.Shown == Tool.None && clips.Over == null, "and there it ends: " + clips.Over); Play(clips, 0.5f, Push.None, Tool.None); Near(clips.Hands, 0, 1e-4, "the hands are free");
            Play(clips, 1, Push.None, Tool.Cutter); Check(clips.Shown == Tool.Cutter && clips.Over == "switch_tool", "on the way up with another"); Play(clips, 0.3f, Push.None, Tool.None); Check(clips.Shown == Tool.Cutter, "that one goes down, too"); Play(clips, 0.2f, Push.None, Tool.None); Check(clips.Shown == Tool.None && clips.Over == null, "and is gone");
            Play(clips, 3, Push.None, Tool.Grapple); Play(clips, 0.2f, Push.None, Tool.None); Play(clips, 0.3f, Push.None, Tool.Cutter); Check(clips.Shown == Tool.Cutter && clips.Over == "switch_tool", "whoever wants another one before that gets it");
        }

        static void ClipActs()
        {
            var pat = MakeMove("fire_pat_out", 2, false, ClipKeeps.Hands | ClipKeeps.Head, new ClipEvent { Seconds = 1, Name = "hit" }); var clips = Chosen(MakeMove("drift", 4, true), MakeMove("thrust_hold", 2, true), pat); Play(clips, 1, Push.Forward); Check(!clips.Act("sing") && clips.Act("fire_pat_out") && clips.Acts, "only what is there"); var hits = 0;
            for (var i = 0; i < 110; i++) { clips.Step(new BodyFeel(), 1 / 60f, Push.Forward, Tool.None); hits += clips.Happened.Count(h => h == "hit"); Check(clips.Playing == "fire_pat_out", "thrusting doesn't end it"); } Near(clips.Head, 1, 1e-4, "it keeps the head"); Check(hits == 1, "one hit is said once"); Play(clips, 1, Push.Forward); Check(clips.Playing == "thrust_hold" && !clips.Acts, "then what the thrusters do: " + clips.Playing);
            var old = Clip.Read("switch_tool", Written(new[] { "rig_pelvis" }, Enumerable.Range(0, 46).Select(i => new BodyPose()).ToArray(), false)); BodyClips.Known(old); Check(old.Keeps == (ClipKeeps.UpperBody | ClipKeeps.Hands) && old.Events.Single().Name == "swap", "clips from before their file could say it");
            var half = Clip.Read("switch_tool", Written(new[] { "rig_pelvis" }, Enumerable.Range(0, 91).Select(i => new BodyPose()).ToArray(), false, w => { w.Write((byte)1); w.Write((byte)0); }, 60)); BodyClips.Known(half); Check(half.Keeps == ClipKeeps.UpperBody && half.Events.Single().Name == "swap", "one that says only half of it"); Near(half.Events[0].Seconds, 22 / 30.0, 1e-5, "at the same moment, however many frames a second");
            // One for the upper body, ended early.
            clips = Chosen(MakeMove("drift", 4, true), MakeMove("wave", 3, false, ClipKeeps.UpperBody)); Play(clips, 0.5f, Push.None); Check(clips.Act("wave") && clips.Over == "wave" && !clips.Acts, "over the drift"); Play(clips, 0.5f, Push.None); clips.EndAct(); Play(clips, 0.3f, Push.None); Check(clips.Over == null && clips.Playing == "drift", "ended");
        }

        static void ClipLasts()
        {
            Func<BodyClips> make = () => Chosen(MakeMove("drift", 4, true), MakeMove("thrust_hold", 2, true), MakeMove("choke_start", 1), MakeMove("choke_hold", 4, true), MakeMove("choke_stop", 1.6f), MakeMove("burn_hold", 2.4f, true), MakeMove("fire_pat_out", 3, false, ClipKeeps.Hands | ClipKeeps.Head));
            var clips = make(); var names = new List<string>(); Play(clips, 1, Push.None, Tool.None, names); clips.Is = BodyState.Choking; Play(clips, 1 / 60f, Push.None, Tool.None, names); Check(clips.Playing == "choke_start" && clips.Lasts == BodyState.Choking, "at once: it is no key that somebody taps");
            Play(clips, 6, Push.None, Tool.None, names); clips.Is = BodyState.Nothing; Play(clips, 3, Push.None, Tool.None, names); Check(names.SequenceEqual(new[] { "drift", "choke_start", "choke_hold", "choke_stop", "drift" }) && clips.Lasts == BodyState.Nothing, "start, hold, stop: " + string.Join(" ", names));
            // Before a push, and then on with that. Of two the first, and one without a clip is passed over.
            clips = make(); names.Clear(); Play(clips, 1, Push.Forward, Tool.None, names); clips.Is = BodyState.Burning | BodyState.Choking | BodyState.LeftLegOff; Play(clips, 2, Push.Forward, Tool.None, names); clips.Is = BodyState.Burning | BodyState.Bracing; Play(clips, 1, Push.Forward, Tool.None, names); Check(clips.Lasts == BodyState.Burning, "which one it is"); clips.Is = BodyState.Bracing; Play(clips, 1, Push.Forward, Tool.None, names);
            Check(names.SequenceEqual(new[] { "drift", "thrust_hold", "choke_start", "choke_hold", "burn_hold", "thrust_hold" }), "the order: " + string.Join(" ", names));
            // A fire has two moves. Without the second, or without the first, the other one plays.
            Func<string[], bool, string[]> burns = (moves, second) => { var c = Chosen(new[] { MakeMove("drift", 4, true) }.Concat(moves.SelectMany(m => new[] { MakeMove(m + "_start", 1), MakeMove(m + "_hold", 2, true), MakeMove(m + "_stop", 1) })).ToArray()); var played = new List<string>(); c.Second = second; Play(c, 0.5f, Push.None, Tool.None, played); c.Is = BodyState.Burning; Play(c, 4, Push.None, Tool.None, played); c.Is = BodyState.Nothing; Play(c, 2, Push.None, Tool.None, played); return played.ToArray(); };
            var both = new[] { "burn", "burn_b" }; Func<string, string[]> whole = m => new[] { "drift", m + "_start", m + "_hold", m + "_stop", "drift" };
            Check(burns(both, false).SequenceEqual(whole("burn")), "the first: " + string.Join(" ", burns(both, false))); Check(burns(both, true).SequenceEqual(whole("burn_b")), "the second: " + string.Join(" ", burns(both, true))); Check(burns(new[] { "burn" }, true).SequenceEqual(whole("burn")), "there is no second");
            // Air that pulls shows in somebody who holds on to a wall too, with the hands left to the wall. When it is over, the bracing is back.
            clips = Chosen(MakeMove("drift", 4, true), MakeMove("brace_start", 0.9f, false, ClipKeeps.Legs), MakeMove("brace_hold", 4, true, ClipKeeps.Legs), MakeMove("air_pull_start", 0.7f, false, ClipKeeps.Legs), MakeMove("air_pull_hold", 2, true, ClipKeeps.Legs), MakeMove("air_pull_stop", 2.2f, false, ClipKeeps.Legs)); names.Clear(); Play(clips, 0.5f, Push.None, Tool.None, names);
            clips.Is = BodyState.Bracing; Play(clips, 2, Push.None, Tool.None, names); Check(clips.Lasts == BodyState.Bracing, "holding on"); clips.Is |= BodyState.Pulled; Play(clips, 2, Push.None, Tool.None, names); Check(clips.Lasts == BodyState.Pulled, "the pull goes before holding on: " + clips.Playing); Near(clips.Hands, 0, 1e-4, "the hands stay the wall's");
            clips.Is = BodyState.Bracing; Play(clips, 2, Push.None, Tool.None, names); clips.Is = BodyState.Nothing; Play(clips, 1, Push.None, Tool.None, names); Check(names.SequenceEqual(new[] { "drift", "brace_start", "brace_hold", "air_pull_start", "air_pull_hold", "brace_start", "brace_hold", "drift" }), "pulled while holding on: " + string.Join(" ", names));
            // It ends an act when it begins. One that comes later plays, and then it goes on.
            clips = make(); Play(clips, 0.5f, Push.None); clips.Act("fire_pat_out"); Play(clips, 0.5f, Push.None); Check(clips.Playing == "fire_pat_out" && clips.Acts, "an act"); clips.Is = BodyState.Choking; Play(clips, 0.1f, Push.None); Check(clips.Playing == "choke_start" && !clips.Acts, "ended by what begins"); clips.Act("fire_pat_out"); Play(clips, 2.5f, Push.None); Check(clips.Playing == "fire_pat_out" && clips.Lasts == BodyState.Nothing, "an act that comes later"); Play(clips, 2, Push.None); Check(clips.Playing.StartsWith("choke"), "and then on: " + clips.Playing);
        }

        static void ClipStumps()
        {
            Func<BodyClips> make = () => Chosen(MakeMove("drift", 4, true), MakeMove("thrust_hold", 2, true), MakeMove("choke_hold", 4, true, ClipKeeps.Hands | ClipKeeps.Head), MakeMove("stump_arm_right_start", 1, false, ClipKeeps.UpperBody), MakeMove("stump_arm_right_hold", 3, true, ClipKeeps.UpperBody), MakeMove("stump_leg_left_hold", 3, true, ClipKeeps.Legs), MakeMove("switch_tool", 1.5f, false, ClipKeeps.UpperBody | ClipKeeps.Hands, new ClipEvent { Seconds = 0.73f, Name = "swap" }), MakeMove("fire_pat_out", 3, false, ClipKeeps.Hands | ClipKeeps.Head));
            var clips = make(); Play(clips, 1, Push.Forward, Tool.Cutter); clips.Is = BodyState.RightArmOff | BodyState.NoToolArm | BodyState.Choking; Play(clips, 1 / 60f, Push.Forward, Tool.None); Check(clips.Over == "stump_arm_right_start" && clips.Shown == Tool.None, "no move for putting a tool away with an arm that is gone: " + clips.Over); Play(clips, 2, Push.Forward, Tool.None);
            Check(clips.Over == "stump_arm_right_hold" && clips.Playing == "thrust_hold" && clips.Lasts == BodyState.RightArmOff, "over the thrust, and before choking: " + clips.Playing); Near(clips.Hands, 0, 1e-4, "the other hand can be led");
            clips.Act("fire_pat_out"); Play(clips, 1, Push.None); Check(clips.Playing == "fire_pat_out" && clips.Over == "stump_arm_right_hold", "both"); Near(clips.Hands, 0, 1e-4, "the arms aren't that one's now"); Play(clips, 3, Push.None);
            clips.Is = BodyState.NoToolArm | BodyState.Choking; Play(clips, 1, Push.None); Check(clips.Over == null && clips.Playing == "choke_hold", "after the kit still without air"); Near(clips.Hands, 1, 1e-4, "both hands at the neck");
            clips.Is = BodyState.NoToolArm; Play(clips, 1, Push.None, Tool.Grapple); Check(clips.Shown == Tool.None && clips.Over == null, "and never a tool again");
            clips = make(); Play(clips, 1, Push.None, Tool.Cutter); clips.Is = BodyState.LeftLegOff; Play(clips, 1, Push.Forward, Tool.Cutter); Check(clips.Playing == "stump_leg_left_hold" && clips.Lasts == BodyState.LeftLegOff, "a leg takes the whole body"); Near(clips.Legs, 1, 1e-4, "and the legs are the clip's"); Play(clips, 0.2f, Push.None, Tool.Cutter); Check(clips.Over == null && clips.Shown == Tool.Cutter, "nothing was put away"); Play(clips, 0.2f, Push.None, Tool.None); Check(clips.Over == "switch_tool", "with both arms it is put away as always");
        }

        static void ClipReady()
        {
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("tool_ready", 4, true, ClipKeeps.UpperBody), MakeMove("choke_hold", 4, true, ClipKeeps.Hands | ClipKeeps.Head), MakeMove("stump_leg_right_hold", 3, true, ClipKeeps.Legs), MakeMove("thrust_hold", 2, true, ClipKeeps.Legs), MakeMove("switch_tool", 1.5f, false, ClipKeeps.UpperBody | ClipKeeps.Hands, new ClipEvent { Seconds = 0.73f, Name = "swap" }));
            Play(clips, 1 / 60f, Push.None, Tool.Cutter); Check(clips.Over == "tool_ready" && clips.Playing == "drift", "from the first moment"); Near(clips.Hands, 0, 1e-5, "the hand is on the tool"); Play(clips, 1, Push.None, Tool.Grapple); Check(clips.Over == "switch_tool", "another tool"); Play(clips, 1.5f, Push.None, Tool.Grapple); Check(clips.Over == "tool_ready" && clips.Shown == Tool.Grapple, "and ready again");
            clips.Is = BodyState.Choking; Play(clips, 1, Push.None, Tool.Grapple); Check(clips.Over == null && clips.Playing == "choke_hold", "not with both hands at the neck: " + clips.Over); Near(clips.Hands, 1, 1e-4, "those are the clip's"); clips.Is = BodyState.Nothing; Play(clips, 1, Push.None, Tool.Grapple); Check(clips.Over == "tool_ready", "afterwards again"); Play(clips, 1, Push.Forward, Tool.Grapple); Check(clips.Over == "tool_ready" && clips.Playing == "thrust_hold", "over a thrust"); clips.Is = BodyState.RightLegOff; Play(clips, 1, Push.None, Tool.Grapple); Check(clips.Over == null && clips.Playing == "stump_leg_right_hold" && clips.Shown == Tool.Grapple, "not over a body that bends to its leg, but the tool stays: " + clips.Over); Near(clips.Hands, 0, 1e-4, "and the hand on it"); clips.Is = BodyState.Nothing; Play(clips, 3, Push.None, Tool.None); Check(clips.Over == null && clips.Shown == Tool.None, "with empty hands not");
        }

        static void ClipAdded()
        {
            // A blow of one second, strongest in the middle: 30 degrees more in back and knee than where it begins.
            Func<int, float> strong = i => 1 - Math.Abs(i - 15) / 15f; var bones = new[] { "rig_pelvis", "rig_spine1", "rig_right_knee" };
            var frames = Enumerable.Range(0, 31).Select(i => { var p = Posed(Bones.Spine1, 5 + 30 * strong(i), 0.1f + 0.05f * strong(i)); p.Turn[Bones.RightKnee] = Q4.About(P3.Right, 40 + 30 * strong(i)); return p; }).ToArray(); var blow = Clip.Read("hit_belly", Written(bones, frames, false)); BodyClips.Known(blow);
            foreach (var bent in new[] { 60f, 5f, 110f })
            {
                var drift = MakeMove("drift", 4, true); drift.Pose = Posed(Bones.Spine1, 12, -0.2f); drift.Pose.Turn[Bones.RightKnee] = Q4.About(P3.Right, bent); drift.Pose.Turn[Bones.Head] = Q4.About(P3.Up, 33); var store = Stored(drift); store.Add(blow); var clips = new BodyClips(store, Person()); Func<int, float> now = b => clips.Pose.Turn[b].AngleAbout(P3.Right);
                Play(clips, 0.5f, Push.None); Check(clips.Struck(Bones.Spine2) && clips.Added == "hit_belly" && !clips.Acts, "a blow"); Play(clips, 0.5f, Push.None); Near(now(Bones.Spine1), 42, 0.2, "30 more in the back"); Near(now(Bones.RightKnee), Math.Min(125, bent + 30), 0.2, "and in the knee, as far as it goes"); Near(clips.Pose.Move.Y, -0.15, 0.001, "the hips"); Near(Q4.Apart(clips.Pose.Turn[Bones.Head], drift.Pose.Turn[Bones.Head]), 0, 0.05, "what isn't in it stays"); Check(clips.Playing == "drift", "and the idle goes on");
                Play(clips, 0.6f, Push.None); Check(clips.Added == null, "it ends"); Near(now(Bones.Spine1), 12, 0.05, "as before"); Near(now(Bones.RightKnee), bent, 0.05, "the knee too");
                // One after the other: neither a jump nor twice as far.
                clips.Struck(Bones.Pelvis); var last = now(Bones.Spine1); for (var i = 0; i < 150; i++) { if (i > 0 && i < 70 && i % 14 == 0) clips.Struck(Bones.Pelvis); Play(clips, 1 / 60f, Push.None); var a = now(Bones.Spine1); Check(a < 42.5f && Math.Abs(a - last) < 6, "many: " + last + " to " + a); last = a; } Near(last, 12, 0.05, "and all is over");
            }
            var none = Chosen(MakeMove("drift", 4, true)); Check(!none.Struck(Bones.LeftHand) && !none.Struck(Bones.Head) && !none.Struck(-1) && !none.Struck(999), "without a clip, or nowhere");
            // Somebody is hit: only what the owner has approved plays.
            var kept = BodyClips.Approved.ToArray(); BodyClips.Approved.Clear(); var some = Stored(MakeMove("drift", 4, true), MakeMove("hit_arm_left", 1)); some.Add(blow); var hits = new BodyClips(some, Person());
            try
            {
                Check(!hits.Reacts(Bones.Spine2) && !hits.Reacts(Bones.LeftHand) && hits.Added == null && !hits.Reacts(Bones.Head) && !hits.Reacts(-1), "nothing is approved"); BodyClips.Approved.Add("hit_belly");
                Check(hits.Reacts(Bones.Spine2) && hits.Added == "hit_belly" && !hits.Reacts(Bones.LeftHand) && !hits.Reacts(Bones.Head), "one is, and only that one plays");
            }
            finally { BodyClips.Approved.Clear(); BodyClips.Approved.UnionWith(kept); }
            // About the bone's own axes: a bent elbow bends further, whichever way the arm is held.
            var pose = new BodyPose(); var turned = Q4.About(new P3(0.3f, 0.5f, -0.2f).Unit, 70); pose.Turn[Bones.LeftElbow] = turned * Q4.About(P3.Up, 50); var change = new BodyPose(); change.Turn[Bones.LeftElbow] = Q4.About(P3.Up, 25); pose.Add(change); Near(Q4.Apart(pose.Turn[Bones.LeftElbow], turned * Q4.About(P3.Up, 75)), 0, 0.02, "an elbow");
            foreach (var b in new[] { Bones.LeftKnee, Bones.RightKnee }) { pose.Clear(); pose.Turn[b] = Q4.About(P3.Right, 20); change.Clear(); change.Turn[b] = Q4.About(P3.Right, -50); pose.Add(change); Near(pose.Turn[b].AngleAbout(P3.Right), 2, 0.02, "a knee never bends the other way"); }
        }

        static void ClipSpares()
        {
            // The right hand in front of the chest. A blow made for an arm somewhere else would take it 26 cm further back.
            var j = new Joints(Person()); Action<P3> reach = to => { j.Set(Hanging()); j.Reach(Bones.RightShoulder, to, new P3(0.6f, -1, 0)); }; var arm = new[] { Bones.RightShoulder, Bones.RightElbow };
            foreach (var far in new[] { 0.42f, 0.24f })   // before it, and lying a little in it, as a clip may have it
            {
                reach(new P3(0.03f, 1.36f, far)); var drift = MakeMove("drift", 4, true); drift.Pose.Copy(j.Pose); var calm = new Joints(Person()); calm.Set(j.Pose); var before = Trunk.Depth(calm, calm.At(Bones.RightHand), out _); reach(new P3(0.03f, 1.36f, far - 0.26f)); var into = Trunk.Depth(j, j.At(Bones.RightHand), out _); Check(into > 0.1f && (far > 0.3f ? before < 0 : before > 0.01f), "the test itself: " + before + " and " + into);
                var changes = arm.Select(b => (drift.Pose.Turn[b].Back * j.Pose.Turn[b]).Unit).ToArray(); var frames = Enumerable.Range(0, 31).Select(i => { var p = new BodyPose(); for (var k = 0; k < 2; k++) p.Turn[arm[k]] = changes[k].Part(1 - Math.Abs(i - 15) / 15f); return p; }).ToArray(); var blow = Clip.Read("hit_arm_right", Written(new[] { "rig_pelvis", "rig_right_shoulder", "rig_right_elbow" }, frames, false)); BodyClips.Known(blow);
                var store = Stored(drift); store.Add(blow); var clips = new BodyClips(store, Person()); Play(clips, 0.5f, Push.None); Near(Q4.Apart(clips.Pose.Turn[Bones.RightElbow], drift.Pose.Turn[Bones.RightElbow]), 0, 0.05, "without a blow the clip stays as it is"); Check(clips.Struck(Bones.RightElbow), "a blow"); var last = calm.At(Bones.RightHand); var deepest = 0f; var moved = 0f;
                for (var i = 0; i < 66; i++)
                {
                    Play(clips, 1 / 60f, Push.None); j.Set(clips.Pose); var hand = j.At(Bones.RightHand); deepest = Math.Max(deepest, Trunk.Depth(j, hand, out _)); moved = Math.Max(moved, (hand - calm.At(Bones.RightHand)).Length); Check((hand - last).Length < 0.04f, "frame " + i + ": the hand jumps by " + (hand - last).Length); last = hand;
                }
                Check(deepest < Math.Max(0, before) + 0.01f, "from " + before + " it goes to " + deepest + " deep"); Check(far < 0.3f || moved > 0.03f, "but the blow is seen: " + moved); Close(last, calm.At(Bones.RightHand), 0.002, "then it is back");
                // Hands that a clip needs somewhere take less of it.
                drift.Keeps = ClipKeeps.Hands; clips = new BodyClips(store, Person()); Play(clips, 0.5f, Push.None); clips.Struck(Bones.RightElbow); moved = 0; for (var i = 0; i < 60; i++) { Play(clips, 1 / 60f, Push.None); moved = Math.Max(moved, Q4.Apart(clips.Pose.Turn[Bones.RightShoulder], drift.Pose.Turn[Bones.RightShoulder])); } var all = changes[0].Angle; Check(moved < all * 0.4f && moved > all * 0.1f, "busy hands: " + moved + " of " + all + " degrees");
            }
        }

        static void ClipSparesLeg()
        {
            // The right hand over the right thigh, which is up and a little to the side. A blow lifts it by 25 degrees more, 8 or 16 cm into the hand.
            foreach (var far in new[] { 0.24f, 0.145f, 0.29f })   // over it; lying on it, a little deeper than the rule wants it; and above it with the fingers down at it
                foreach (var needed in new[] { false, true })      // by a clip that needs the hands where they are: then the hand stays to the leg as it is
                {
                    var calm = new Joints(Person()); var pose = Hanging(); pose.Turn[Bones.RightHip] = Q4.About(P3.Up, 30) * Q4.About(P3.Right, -95); calm.Set(pose); P3 hip = calm.At(Bones.RightHip), thigh = calm.At(Bones.RightKnee) - hip, off = P3.Up.Across(thigh.Unit).Unit;
                    calm.Reach(Bones.RightShoulder, hip + thigh * 0.75f + off * far, new P3(0.6f, -1, 0)); if (far > 0.28f) calm.Put(Bones.RightHand, Q4.Between(P3.Right, thigh.Unit * 0.8f - off * 0.6f));
                    var drift = MakeMove("drift", 4, true); drift.Pose.Copy(calm.Pose); if (needed) drift.Keeps = ClipKeeps.Hands; Func<Joints, float, float> deep = (b, along) => Trunk.InThigh(b, Bones.RightHip, b.At(Bones.RightHand) + b.Turned(Bones.RightHand) * P3.Right * along, out _);
                    const float Tips = 0.19f; Func<Joints, Q4> toLeg = b => b.Turned(Bones.RightHip).Back * b.Turned(Bones.RightHand); var rests = calm.At(Bones.RightHand); float before = deep(calm, 0), tips = deep(calm, Tips);
                    var lifts = Q4.About(P3.Right, -25); var j = new Joints(Person()); var up = new BodyPose(); up.Copy(calm.Pose); up.Turn[Bones.RightHip] = up.Turn[Bones.RightHip] * lifts; j.Set(up); var into = Math.Max(deep(j, 0), deep(j, Tips)); Check(into > 0.07f && (far > 0.2f ? before < -0.05f && tips < 0 : before > 0.01f), "the test itself: " + before + ", " + tips + " and " + into);
                    var frames = Enumerable.Range(0, 31).Select(i => { var p = new BodyPose(); p.Turn[Bones.RightHip] = lifts.Part(1 - Math.Abs(i - 15) / 15f); return p; }).ToArray(); var blow = Clip.Read("hit_leg_right", Written(new[] { "rig_pelvis", "rig_right_hip" }, frames, false)); BodyClips.Known(blow);
                    var store = Stored(drift); store.Add(blow); var clips = new BodyClips(store, Person()); Play(clips, 0.5f, Push.None); Check(clips.Struck(Bones.RightKnee), "a blow"); var last = rests; var stood = calm.Turned(Bones.RightHand); float deepest = -1, deepTips = -1, lifted = 0, aside = 0;
                    for (var i = 0; i < 66; i++)
                    {
                        Play(clips, 1 / 60f, Push.None); j.Set(clips.Pose); var hand = j.At(Bones.RightHand); var turned = j.Turned(Bones.RightHand); deepest = Math.Max(deepest, deep(j, 0)); deepTips = Math.Max(deepTips, deep(j, Tips)); lifted = Math.Max(lifted, (j.At(Bones.RightKnee) - hip - thigh).Length);
                        aside = Math.Max(aside, Q4.Apart(toLeg(j), toLeg(calm))); Check((hand - last).Length < 0.02f, "frame " + i + ": the hand jumps by " + (hand - last).Length); Check(Q4.Apart(turned, stood) < 2, "frame " + i + ": the hand turns by " + Q4.Apart(turned, stood)); last = hand; stood = turned;
                    }
                    Check(deepest < Math.Max(0, before) + 0.006f, "from " + before + " it goes to " + deepest + " deep"); Check(deepTips < Math.Max(0, tips) + 0.006f, "the fingers from " + tips + " to " + deepTips); Check(lifted > 0.1f, "but the leg goes up: " + lifted); Close(last, rests, 0.002, "then it is back");
                    Check(needed ? aside < 6 : aside > 15, "against the leg the hand turns by " + aside);
                }
        }

        static void ClipHoldsOn()
        {
            // faster: how much faster they fly away. late: so long after the push has begun the hands are said to be empty. How often they pushed off, and when after letting go.
            Func<float, double, bool, int> goes = (faster, late, thrusts) =>
            {
                var h = new HoldsOn(); var pushes = 0; P3 drift = new P3(0.3f, 0, 0);
                for (var i = 0; i < 300; i++) { var t = i / 60.0; var gone = t < 2 ? 0 : Math.Min(1, (t - 2) / 0.25); if (h.Step(t < 2 + late, drift + new P3(0, 0, -faster * (float)gone), thrusts && t > 2, t)) pushes++; Check(h.Holds == t < 2 + late, "holding on"); }
                return pushes;
            };
            foreach (var late in new[] { 0, 0.1, 0.25 }) { Check(goes(3, late, false) == 1, "one push off, " + late + " s late"); Check(goes(0.4f, late, false) == 0, "only let go"); }
            Check(goes(3, 0, true) == 0, "the jets did it"); var other = new HoldsOn(); Check(!other.Step(false, new P3(0, 0, 9), false, 1), "somebody who flies past held nothing");
            var clips = Chosen(MakeMove("drift", 4, true), MakeMove("brace_hold", 4, true, ClipKeeps.Legs), MakeMove("push_off", 2, false, ClipKeeps.Legs, new ClipEvent { Seconds = 0.7f, Name = "let_go" })); clips.Is = BodyState.Bracing; Play(clips, 1, Push.None); clips.Is = BodyState.Nothing;
            Check(clips.PushesOff(), "there is such a clip"); Play(clips, 1.2f, Push.None); Check(clips.Playing == "push_off", "it plays: " + clips.Playing); Play(clips, 0.3f, Push.None); Check(clips.Playing == "drift", "from where the hands have let go: " + clips.Playing);
            foreach (var lasts in new[] { BodyState.Pulled, BodyState.Burning, BodyState.Choking }) { clips.Is = lasts; Check(!clips.PushesOff(), "nobody pushes off while they are " + lasts); }
            clips.Is = BodyState.Nothing; Check(!Chosen(MakeMove("drift", 4, true)).PushesOff(), "and without a clip nothing happens");
        }

        static void ClipKnown()
        {
            Func<string, Clip> read = name => { var k = Clip.Read(name, Written(new[] { "rig_pelvis" }, Enumerable.Range(0, 135).Select(i => new BodyPose()).ToArray(), name.EndsWith("_hold"))); BodyClips.Known(k); return k; }; Func<Clip, string> says = k => string.Join(" ", k.Events.Select(e => e.Name + Math.Round(e.Seconds * 30)));
            foreach (var one in new Dictionary<string, ClipKeeps> { { "drift", ClipKeeps.Nothing }, { "thrust_start", ClipKeeps.Legs }, { "thrust_left_stop", ClipKeeps.Legs }, { "roll_right_hold", ClipKeeps.Legs }, { "air_pull_hold", ClipKeeps.Legs }, { "brace_start", ClipKeeps.Legs }, { "push_off", ClipKeeps.Legs }, { "stump_leg_right_hold", ClipKeeps.Legs }, { "stump_arm_left_start", ClipKeeps.UpperBody }, { "tool_ready", ClipKeeps.UpperBody }, { "switch_tool", ClipKeeps.UpperBody | ClipKeeps.Hands },
                { "choke_hold", ClipKeeps.Hands | ClipKeeps.Head }, { "burn_stop", ClipKeeps.Hands | ClipKeeps.Head }, { "fire_pat_out", ClipKeeps.Hands | ClipKeeps.Head }, { "hit_leg_left", ClipKeeps.Added } }) Check(read(one.Key).Keeps == one.Value, one.Key + " keeps " + read(one.Key).Keeps);
            Check(says(read("fire_pat_out")) == "hit18 hit28 hit37 hit55 hit61 hit67 hit73 hit79 hit86", "the slaps: " + says(read("fire_pat_out"))); Check(says(read("burn_hold")) == "", "the clips for a fire say it themselves"); Check(says(read("push_off")) == "" && says(read("switch_tool")) == "swap22", "and so does the one for a push off a wall");
            var store = Stored(new[] { "stump_arm_right", "stump_arm_left", "stump_leg_right", "stump_leg_left", "choke", "burn", "burn_b", "brace", "air_pull", "thrust", "thrust_back", "thrust_up", "thrust_down", "thrust_left", "thrust_right", "roll_left", "roll_right" }.SelectMany(m => new[] { MakeMove(m + "_start", 1), MakeMove(m + "_hold", 2, true), MakeMove(m + "_stop", 1) })
                .Concat(new[] { "drift", "tool_ready", "switch_tool", "fire_pat_out", "push_off", "hit_belly", "hit_arm_left", "hit_arm_right", "hit_leg_left", "hit_leg_right" }.Select(m => MakeMove(m, 1))).ToArray()); Check(BodyClips.Unused(store).Count == 0, "every move of the animation page has its place: " + string.Join(" ", BodyClips.Unused(store)));
        }

        static void ClipNone()
        {
            var clips = Chosen(); Play(clips, 1, Push.Forward, Tool.Cutter); var j = new Joints(Person()); j.Set(clips.Pose); Check(clips.Playing == null && clips.Shown == Tool.Cutter, "nothing plays"); Check(j.At(Bones.RightKnee).Z > 0.2f && j.At(Bones.RightFoot).Y < j.At(Bones.RightKnee).Y - 0.2f, "knees ahead, feet below"); Check(j.At(Bones.RightHand).Y < j.At(Bones.RightShoulder).Y - 0.4f && j.At(Bones.RightHand).Z > j.At(Bones.RightShoulder).Z, "arms hang, a little bent");
        }
    }
}
