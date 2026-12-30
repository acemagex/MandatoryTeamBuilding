// Tries the real clips on the real suit, with the player as it is in the mod: whole scenes of pushes, tools, harm, blows, and a hand on a stump.
//   Bench.exe <folder with the extracted shapes> <folder for the pictures> <folder with the clips> [<folder with stand-ins for clips that aren't made yet> [<part of the name of a scene>]]
// With a scene's name it plays only those, and tells every moment in them that is over a limit or jolts.
// Every frame is judged by the limits that the animation page has for a clip by itself (balance.py there): once as the clips give it, and once as it
// comes out in the end, with legs, hands and head by code. So what is over a limit here has been made worse by the way that clips are put together.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        const float Frame = 1 / 60f;                  // seconds
        const float MostTurn = 25, MostChange = 14;   // degrees in 1/30 s: how far a joint may turn, and how much more or less than in the 1/30 s before
        static readonly int[] sJoints = Enumerable.Range(0, Bones.Count).Where(b => !Bones.IsFinger(b)).ToArray();
        static readonly ClipStore sClips = new ClipStore();
        static readonly HashSet<string> sStandIns = new HashSet<string>();
        static readonly List<Scene> sScenes = new List<Scene>();
        static string sOnly;

        static void Moves(BodyShape suit, string clips, string standIns, string only)
        {
            var clock = Stopwatch.StartNew(); sWhole = suit; sOnly = only;
            Load(clips, standIns); Say("clips read", clock); var poses = Path.Combine(sOut, "..", "poses", "hit_belly_poses.clip"); if (File.Exists(poses)) Poses(poses, suit);
            Console.WriteLine("scenes: the fastest joint in degrees per 1/30 s (at most " + MostTurn + "), and the hardest change of that (at most " + MostChange + "). First as the clips have it, then with code. jolt: the largest change of way in 1/60 s");
            if (only.StartsWith("holes")) { clock.Restart(); Holes(suit, only.Substring(5).Trim()); Say("holes", clock); return; }
            if (only.StartsWith("losses")) { clock.Restart(); Losses(suit, only.Substring(6).Trim()); Say("losses", clock); return; }
            if (only.StartsWith("rolls")) { clock.Restart(); RollFilms(suit, only.Substring(5).Trim()); Say("rolls", clock); return; }
            if (only.StartsWith("packs")) { clock.Restart(); Packs(suit, only.Substring(5).Trim()); Say("packs", clock); return; }
            if (only.StartsWith("thuds")) { clock.Restart(); Thuds(suit, only.Substring(5).Trim()); Say("thuds", clock); return; }
            if (only.StartsWith("clasps")) { clock.Restart(); Clasps(suit, only.Substring(6).Trim()); Say("clasps", clock); return; }
            clock.Restart(); Pushes(); Tools(); Harm(); Say("scenes", clock);
            clock.Restart(); Blows(suit); Say("blows", clock); if (only != null) return;
            clock.Restart(); Stumped(suit); Say("stumps", clock);
            clock.Restart(); Sheets(suit); Say("pictures", clock);
        }

        static void Load(string clips, string standIns)
        {
            foreach (var folder in new[] { standIns, clips })
            {
                if (folder == null) continue;
                foreach (var file in Directory.GetFiles(folder, "*.clip").OrderBy(f => f, StringComparer.Ordinal))
                {
                    var clip = Clip.Read(Path.GetFileNameWithoutExtension(file), File.ReadAllBytes(file)); BodyClips.Known(clip); sClips.Add(clip);
                    if (folder == clips) sStandIns.Remove(clip.Name); else sStandIns.Add(clip.Name);
                }
            }
            Console.WriteLine(sClips.Count - sStandIns.Count + " clips, and " + sStandIns.Count + " stand-ins: " + string.Join(" ", sStandIns.OrderBy(n => n, StringComparer.Ordinal)));
            foreach (var name in BodyClips.Unused(sClips)) Console.WriteLine("  NOTHING PLAYS " + name);
            var lasting = new[] { "stump_arm_right", "stump_arm_left", "stump_leg_right", "stump_leg_left", "choke", "burn", "brace", "air_pull", "thrust", "thrust_back", "thrust_up", "thrust_down", "thrust_left", "thrust_right" };
            foreach (var name in lasting.Select(m => m + "_hold").Concat(new[] { "drift", "tool_ready", "switch_tool", "fire_pat_out", "push_off", "hit_belly", "hit_arm_left", "hit_arm_right", "hit_leg_left", "hit_leg_right" }).Where(n => sClips[n] == null)) Console.WriteLine("  MISSING " + name);
        }

        // ---- One player, moved as PlayerBody and the mod do it

        sealed class Snap { public Q4[] Clip; public BodyPose Pose; public P3[] At; public string Plays; public Q4 Turned; public P3 Hips, Eyes, Slid; }   // Hips: where they are, seen from the eyes. Eyes: in the world. Slid: how far the pack is from its place, in the chest's axes

        sealed class Player
        {
            const float Pushed = 3, Top = 4;   // m/s2 and m/s
            readonly BodyFeel mFeel = new BodyFeel(); public BodyFeel Feel => mFeel; P3 mEyes = new P3(0, 1.7f, 0), mSpeed;
            public readonly BodyClips Clips = new BodyClips(sClips, sBody); public readonly BodyMotion Motion = new BodyMotion(sBody); public readonly Stumps Stumps = new Stumps();
            public readonly List<Snap> Film = new List<Snap>();
            public readonly Rolls Rolls = new Rolls(sBody); public float Rolled, Spins;   // Rolled: how far the view has rolled to the right, in degrees, and Spins: how fast. The game does that, as run 133 measured it: 17 degrees a second faster with each second that the key is held, and without it slower by itself
            public Flinch Flinches; public Press[] Hands = new Press[2]; public Thud Thuds; public float Fastest = Top;
            public Func<P3> Air;   // m/s2 with which the air that leaves through a hole pushes, in the world
            public P3 Hull, Out;   // where the hull is that he flies into, and which way is away from it. No Out: there is none
            Soon Comes { get { var fast = -P3.Dot(mSpeed, Out); return fast <= mFeel.BlowFrom ? new Soon() : new Soon { In = Math.Max(0.001f, (P3.Dot(mEyes - Hull, Out) - Ball) / fast), Far = Ball, Off = Math.Max(0, P3.Dot(mEyes - Hull, Out) - Ball), Out = Out }; } }   // as BodySenses gives it
            public P3 Eyes => mEyes; public P3 Speed { get => mSpeed; set => mSpeed = value; }

            // to: towards what struck him, in the world.
            public void Meets(P3 to, float speed, bool push, bool along = false) { Thuds.Hit(mFeel, new Thump { To = Motion.Turned.Back * to, Speed = speed, Push = push, At = push ? new P3() : mEyes + to * Ball, Out = push ? new P3() : -to, Far = push ? 0 : Ball, Along = along }); }

            // As the mod will do it: the body reacts at once, and the hands know a moment later where to go.
            public void Struck(Blow blow, bool tool) { Flinches.Hit(mFeel, blow, tool); Motion.Girth = sGirth; var stands = Flinches.Stands(Clips.Pose, Motion, tool); Hands = Presses.Find(sGirth, stands, blow, Flinches.Number, !tool, true); Flinches.Lead(Flinches.Number, Hands); }
            // A limb is off, and he holds what is left of it.
            public StumpHold Loses(int bone, P3 end, P3 normal, bool tool)
            {
                Stumps.Lose(bone, end, normal, ++mWounds); var on = Stumps.Last; tool &= !Stumps.Lost(Bones.RightHand); if (!Flinches.Lose(mFeel, on, tool)) return null; Motion.Girth = sGirth.Without(on); var stands = Flinches.Stands(Clips.Pose, Motion, tool, out var drawn);
                var held = Presses.Hold(sGirth, stands, drawn, on, Flinches.Number, !Stumps.Lost(on.Right ? Bones.RightHand : Bones.LeftHand) && !(on.Right && tool)); Flinches.Lead(Flinches.Number, held); return held;
            }
            public void Closes() { Stumps.Patch(mWounds); Flinches.Closed(); }
            int mWounds;
            public Q4 Looks = Q4.None; Q4 mView = Q4.None;   // where the player looks, and how far the view has come
            public Push Pushes; public Tool Holds; public BodyState Suffers; public P3 Pull; public bool Own, OnWall;

            public void Step()
            {
                Func<Push, Push, float> along = (one, other) => (Pushes & one) != 0 ? 1 : (Pushes & other) != 0 ? -1 : 0;
                mSpeed += new P3(along(Push.Right, Push.Left), along(Push.Up, Push.Down), along(Push.Forward, Push.Back)) * (Pushed * Frame);
                if ((Pushes & Push.Brake) != 0) mSpeed -= mSpeed.AtMost(Pushed * Frame);
                mSpeed = mSpeed.AtMost(Fastest); if (Air != null) mSpeed += Air() * Frame; mEyes += mSpeed * Frame;
                var holds = Flinches != null && Flinches.Holds; Clips.Is = Suffers | (holds ? Stumps.Is & BodyState.NoToolArm : Stumps.Is); Clips.Step(mFeel, Frame, Motion.Against(Pushes, Q4.None), Holds); mView = Q4.Mix(mView, Looks, 0.15f);
                var to = along(Push.RollRight, Push.RollLeft); if (to != 0 || Spins != 0) { Spins = to != 0 ? Spins + to * 17 * Frame : Math.Abs(Spins) < 0.01f ? 0 : Spins / (1 + 2 * Frame); Rolled += Spins * Frame; mView = Q4.About(P3.Ahead, -Rolled); }
                Rolls.Step(Frame, Clips.Head > 0.5f ? Push.None : Pushes, Clips.Pose, sGirth, Motion.Joints, Clips.Shown != Tool.None, Clips.Hands); Flinches?.Step(mFeel, Frame, BodyInput.Uses(Pushes), mView, Clips.Pose); Thuds?.Step(mFeel, Frame, BodyInput.Uses(Pushes), mView, Clips.Pose);
                Motion.Step(mFeel, new BodyInput
                {
                    Seconds = Frame, Eyes = mEyes, View = mView, Used = BodyInput.Uses(Pushes), Tool = Clips.Shown != Tool.None, ToolOut = Rolls.ToolOut, Exact = Own, Pull = Pull,
                    LeftHand = OnWall ? new Grip { On = true, Number = 1, At = mEyes + new P3(-0.15f, 0, 0.4f) } : new Grip(),
                    ClipHands = Clips.Hands, ClipHead = Clips.Head, ClipLegs = Math.Max(Clips.Legs, Math.Max(Thuds?.Legs ?? 0, Flinches?.LegsStay ?? 0)), Nods = Thuds?.Nods ?? new P3(), Slides = Math.Max(Thuds?.Slides ?? 0, Rolls.Slides), Stop = Thuds?.Stop ?? new Stop(), Soon = Comes, Stump = holds ? new Stump() : Stumps.For(Clips.Lasts), RightPress = Flinches?.Hand(true), LeftPress = Flinches?.Hand(false), Bows = Flinches?.Bows ?? 0
                }, Clips.Pose);
                var pose = new BodyPose(); pose.Copy(Motion.Pose);
                Film.Add(new Snap
                {
                    Turned = Motion.Turned, Slid = Motion.Slid, Hips = Motion.At(Bones.Pelvis) - mEyes, Eyes = mEyes, Clip = (Q4[])Clips.Pose.Turn.Clone(), Pose = pose, At = sJoints.Select(b => Motion.Turned * Motion.Joints.At(b) + Motion.Place - mEyes).ToArray(),
                    Plays = Clips.Playing + (Clips.Over == null ? "" : " under " + Clips.Over) + (Clips.Added == null ? "" : " with " + Clips.Added)
                });
            }
        }

        // For so long. act and struck: once, at its beginning. pull: which way the air goes, while it does. onWall: the left hand is on a hold in front of the face.
        static Action<Player> Do(float seconds, Push push = Push.None, Tool tool = Tool.None, BodyState suffers = BodyState.Nothing, string act = null, int struck = -1, P3 pull = default, bool onWall = false)
        {
            return p =>
            {
                p.Pushes = push; p.Holds = tool; p.Suffers = suffers; p.Pull = pull; p.OnWall = onWall;
                if (act != null && !p.Clips.Act(act)) Console.WriteLine("  THERE IS NO " + act);
                if (struck >= 0 && !p.Clips.Struck(struck)) Console.WriteLine("  NO BLOW FOR " + Bones.Names[struck]);
                for (var i = (int)Math.Round(seconds / Frame); i > 0; i--) p.Step();
            };
        }

        // ---- Judging

        sealed class Scene { public string Name; public List<Snap> Film; public Worst Clip, Body; public float Bad => Math.Max(Body.Turn / MostTurn, Body.Change / MostChange); }
        struct Worst { public float Turn, Change; public int TurnBone, TurnAt, ChangeBone, ChangeAt; }

        static Scene Play(string name, params Action<Player>[] acts)
        {
            if (sOnly != null && name.IndexOf(sOnly, StringComparison.OrdinalIgnoreCase) < 0) return null;
            var p = new Player(); foreach (var act in acts) act(p);
            var s = new Scene { Name = name, Film = p.Film, Clip = Judge(p.Film, f => f.Clip), Body = Judge(p.Film, f => f.Pose.Turn) }; sScenes.Add(s);
            var jolt = 0f; int joint = 0, at = 0;
            for (var i = 2; i < s.Film.Count; i++) for (var j = 0; j < sJoints.Length; j++) { var by = (s.Film[i].At[j] - s.Film[i - 1].At[j] * 2 + s.Film[i - 2].At[j]).Length; if (by > jolt) { jolt = by; joint = sJoints[j]; at = i; } }
            Console.WriteLine("  " + (s.Bad > 1.05f ? "LOOK " : "ok   ") + name + ": " + Said(s.Clip, s.Film) + "; with code " + Said(s.Body, s.Film) + "; jolt " + (jolt * 100).ToString("F1") + " cm (" + When(joint, at, s.Film) + ")");
            // A knee bends one way only, and not through the thigh. In the T-pose, from where a pose counts, it is bent already.
            foreach (var knee in new[] { Bones.LeftKnee, Bones.RightKnee })
            {
                P3 thigh = sBody.From[knee], shin = sBody.From[knee + 1]; var rest = (float)(Math.Atan2(-shin.Z, -shin.Y) - Math.Atan2(-thigh.Z, -thigh.Y)) * Q4.Degrees; var bent = s.Film.Select(f => rest + f.Pose.Turn[knee].AngleAbout(P3.Right)).ToArray();
                if (bent.Min() < 0 || bent.Max() > 160) Console.WriteLine("       LOOK " + Bones.Names[knee] + " bends from " + bent.Min().ToString("F0") + " to " + bent.Max().ToString("F0") + " degrees");
            }
            if (sOnly != null) { Tell(s); Out(name.Replace(' ', '-'), s.Film); }
            return s;
        }

        static void Tell(Scene s)
        {
            for (var i = 4; i < s.Film.Count; i++)
            {
                Snap now = s.Film[i], was = s.Film[i - 1], before = s.Film[i - 2]; float jolt = 0, turn = 0; int joint = 0, turns = 0;
                for (var j = 0; j < sJoints.Length; j++)
                {
                    var by = (now.At[j] - was.At[j] * 2 + before.At[j]).Length; if (by > jolt) { jolt = by; joint = sJoints[j]; }
                    var b = sJoints[j]; var t = Q4.Apart(before.Pose.Turn[b], now.Pose.Turn[b]); if (t > turn) { turn = t; turns = b; }
                }
                if (jolt < 0.02f && turn < MostTurn) continue;
                var chest = Standing(now).Turned(Bones.Spine3); Hips.Split(chest, out var down, out var side, out var roll); Func<int, string> at = b => Bones.Names[b].Substring(4) + " " + now.At[Array.IndexOf(sJoints, b)];
                Console.WriteLine("       " + (i * Frame).ToString("F3") + " s, " + now.Plays + ": jolt " + (jolt * 100).ToString("F1") + " cm (" + Bones.Names[joint].Substring(4) + "), turn " + turn.ToString("F0") + " (" + Bones.Names[turns].Substring(4) + "); chest down " + down.ToString("F1") + " side " + side.ToString("F1") + " roll " + roll.ToString("F1") + "; " + at(Bones.LeftHand) + ", " + at(Bones.RightHand));
            }
        }

        static string Said(Worst w, List<Snap> film) { return w.Turn.ToString("F0") + " (" + When(w.TurnBone, w.TurnAt, film) + ") and " + w.Change.ToString("F0") + " (" + When(w.ChangeBone, w.ChangeAt, film) + ")"; }
        static string When(int bone, int at, List<Snap> film) { return Bones.Names[bone].Substring(4) + " at " + (at * Frame).ToString("F2") + " s, " + film[at].Plays; }

        // In steps of 1/30 s, as the clips have them, but looked at 60 times a second.
        static Worst Judge(List<Snap> film, Func<Snap, Q4[]> which)
        {
            var w = new Worst();
            foreach (var b in sJoints) for (var i = 4; i < film.Count; i++)
            {
                Q4 between = which(film[i - 2])[b]; P3 before = Way(which(film[i - 4])[b], between), now = Way(between, which(film[i])[b]); var change = (now - before).Length;
                if (now.Length > w.Turn) { w.Turn = now.Length; w.TurnBone = b; w.TurnAt = i; }
                if (change > w.Change) { w.Change = change; w.ChangeBone = b; w.ChangeAt = i; }
            }
            return w;
        }

        // From one turn to another: about which way, and as long as it is far, in degrees.
        static P3 Way(Q4 from, Q4 to) { var d = (from.Back * to).Unit; return new P3(d.X, d.Y, d.Z).Unit * (d.W < 0 ? -d.Angle : d.Angle); }

        // ---- Scenes

        static readonly KeyValuePair<string, Push>[] sWays = new[] { Push.Forward, Push.Back, Push.Left, Push.Right, Push.Up, Push.Down, Push.RollLeft, Push.RollRight }.Select(p => new KeyValuePair<string, Push>(p.ToString(), p)).ToArray();

        static void Pushes()
        {
            Play("the idle, two rounds", Do(8.2f));
            foreach (var way in sWays) Play(way.Key, Do(1.3f), Do(3, way.Value), Do(4));
            Play("each way let go early", new[] { Do(1) }.Concat(sWays.SelectMany(w => new[] { Do(0.5f, w.Value), Do(2) })).ToArray());
            Play("each way let go as the hold begins", new[] { Do(1) }.Concat(sWays.SelectMany(w => new[] { Do(1.35f, w.Value), Do(3) })).ToArray());
            Play("each way pushed again during its end", new[] { Do(1) }.Concat(sWays.SelectMany(w => new[] { Do(2, w.Value), Do(0.6f), Do(1.5f, w.Value), Do(4) })).ToArray());
            Play("one way after another", new[] { Do(1) }.Concat(sWays.Select(w => Do(2, w.Value))).Concat(new[] { Do(4) }).ToArray());
            Play("there and back, quickly", new[] { Do(1) }.Concat(Enumerable.Range(0, 6).SelectMany(i => new[] { Do(0.4f, Push.Left), Do(0.4f, Push.Right), Do(0.3f, Push.Forward), Do(0.5f, Push.Back) })).Concat(new[] { Do(4) }).ToArray());
            Play("taps", new[] { Do(1) }.Concat(Enumerable.Range(0, 10).SelectMany(i => new[] { Do(0.1f, Push.Forward), Do(0.15f) })).Concat(new[] { Do(2) }).ToArray());
            Play("braking", Do(1), Do(2, Push.Forward), Do(1, Push.Brake), Do(3), Do(2, Push.Left | Push.Up), Do(1, Push.Brake), Do(3));
        }

        static void Tools()
        {
            Play("tools", Do(1), Do(3, Push.None, Tool.Cutter), Do(3, Push.None, Tool.Grapple), Do(0.3f, Push.None, Tool.Cutter), Do(0.3f, Push.None, Tool.Grapple), Do(1, Push.None, Tool.Scanner), Do(3, Push.None, Tool.Cutter), Do(3));
            Play("tools while thrusting", Do(1, Push.Forward), Do(3, Push.Forward, Tool.Cutter), Do(1, Push.Left, Tool.Cutter), Do(3, Push.Left, Tool.Grapple), Do(3, Push.None, Tool.Grapple), Do(3));
        }

        static void Harm()
        {
            Play("choking", Do(1), Do(6, Push.None, Tool.None, BodyState.Choking), Do(4));
            Play("choking for a moment", Do(1), Do(0.5f, Push.None, Tool.None, BodyState.Choking), Do(4));
            Play("choking with a tool in hand, while thrusting", Do(2, Push.Forward, Tool.Cutter), Do(5, Push.Forward, Tool.Cutter, BodyState.Choking), Do(4, Push.None, Tool.Cutter));
            Play("burning", Do(1), Do(5, Push.None, Tool.None, BodyState.Burning), Do(4));
            Play("burning, then patted out", Do(1), Do(4, Push.None, Tool.None, BodyState.Burning), Do(8, Push.None, Tool.None, BodyState.Nothing, BodyClips.PatOut));
            Play("patting out, from the idle", Do(1), Do(7, Push.None, Tool.None, BodyState.Nothing, BodyClips.PatOut));
            Play("burning, then choking too", Do(1), Do(3, Push.None, Tool.None, BodyState.Burning), Do(5, Push.None, Tool.None, BodyState.Burning | BodyState.Choking), Do(3, Push.None, Tool.None, BodyState.Burning), Do(3));
            Play("bracing, and off with a push", Do(1), Do(4, Push.None, Tool.None, BodyState.Bracing), Do(5, Push.None, Tool.None, BodyState.Nothing, BodyClips.PushOff));
            Play("bracing, and let go", Do(1), Do(4, Push.None, Tool.None, BodyState.Bracing), Do(3));
            Play("pulled by air", Do(1), Do(4, Push.None, Tool.None, BodyState.Pulled, pull: P3.Ahead), Do(4));
            // The hole is behind somebody who looks at the hand that holds on. Once with the clip for the pull, and once with a thrust upwards in its place, to compare: nobody has decided for that.
            Func<bool, Action<Player>[]> held = up => new[] { Do(1), Do(3, suffers: BodyState.Bracing, onWall: true), up ? Do(3, Push.Up, pull: -P3.Ahead, onWall: true) : Do(3, suffers: BodyState.Bracing | BodyState.Pulled, pull: -P3.Ahead, onWall: true), Do(3, suffers: BodyState.Bracing, onWall: true), Do(3) };
            Play("pulled by air while bracing", held(false)); Play("the same with thrust_up", held(true));
            Play("pulled by air while thrusting back", Do(2, Push.Back), Do(3, Push.Back, Tool.None, BodyState.Pulled, pull: P3.Right), Do(2, Push.Back), Do(3));

            Func<int, int, Action<Player>> lose = (bone, cm) => p => { if (Sawn(ref bone, cm, 30, out var normal, out _, out var end)) p.Stumps.Lose(bone, end, normal, 1); else Console.WriteLine("  DEADLY: " + Bones.Names[bone]); }; Action<Player> patch = p => p.Stumps.Patch(1);
            Play("right arm off while thrusting", Do(2, Push.Forward, Tool.Cutter), lose(Bones.RightElbow, 10), Do(2, Push.Forward), Do(5), patch, Do(3));
            Play("left arm off", Do(1), lose(Bones.LeftElbow, 10), Do(6), patch, Do(3));
            Play("left arm off, a tool in hand", Do(1, Push.None, Tool.Cutter), lose(Bones.LeftElbow, 10), Do(6, Push.None, Tool.Cutter), patch, Do(3, Push.None, Tool.Cutter));
            Play("right leg off, a tool in hand", Do(1, Push.None, Tool.Cutter), lose(Bones.RightKnee, 12), Do(6, Push.None, Tool.Cutter), patch, Do(3, Push.None, Tool.Cutter));
            Play("left leg off while thrusting", Do(2, Push.Forward), lose(Bones.LeftKnee, 12), Do(6, Push.Forward), patch, Do(3, Push.Forward), Do(3));
            Play("right arm off, struck, then patched without air", Do(1), lose(Bones.RightElbow, 10), Do(3), Do(1.5f, struck: Bones.Spine2), Do(1.5f, struck: Bones.LeftHip), Do(2, suffers: BodyState.Choking), patch, Do(3, suffers: BodyState.Choking), Do(3));
        }

        // ---- Blows on top of the others

        static readonly int[] sStruck = { Bones.Spine2, Bones.LeftElbow, Bones.RightElbow, Bones.LeftHip, Bones.RightKnee };

        static void Blows(BodyShape suit)
        {
            var whole = suit.Whole(); var sheet = new Picture(6 * 300, 6 * 380); var row = 0;
            var under = new[]
            {
                new KeyValuePair<string, Func<float, int, Action<Player>>>("the idle", (t, s) => Do(t, struck: s)), new KeyValuePair<string, Func<float, int, Action<Player>>>("a thrust", (t, s) => Do(t, Push.Forward, struck: s)),
                new KeyValuePair<string, Func<float, int, Action<Player>>>("a tool held ready", (t, s) => Do(t, Push.None, Tool.Cutter, struck: s)), new KeyValuePair<string, Func<float, int, Action<Player>>>("choking", (t, s) => Do(t, suffers: BodyState.Choking, struck: s)),
                new KeyValuePair<string, Func<float, int, Action<Player>>>("burning", (t, s) => Do(t, suffers: BodyState.Burning, struck: s)), new KeyValuePair<string, Func<float, int, Action<Player>>>("bracing", (t, s) => Do(t, suffers: BodyState.Bracing, struck: s))
            };
            foreach (var one in under)
            {
                const float Before = 2.5f, Each = 1.6f; var acts = one.Value;
                var struck = Play("blows over " + one.Key, new[] { acts(Before, -1) }.Concat(sStruck.Select(b => acts(Each, b))).Concat(new[] { acts(0.25f, Bones.Spine2), acts(0.25f, Bones.LeftHip), acts(0.25f, Bones.RightElbow), acts(2, Bones.Spine2) }).ToArray()); if (struck == null) continue;
                var calm = new Player(); acts(Before + Each * sStruck.Length, -1)(calm);
                var said = "";
                for (var i = 0; i < sStruck.Length; i++)
                {
                    var from = (int)Math.Round(Before / Frame) + i * (int)Math.Round(Each / Frame); float most = 0, without = 0, bent = 0; var where = "";
                    foreach (var at in new[] { from + 12, from + 22 })
                    {
                        Snap hit = struck.Film[at], plain = calm.Film[at]; foreach (var b in sJoints) bent = Math.Max(bent, Q4.Apart(hit.Pose.Turn[b], plain.Pose.Turn[b]));
                        foreach (var right in new[] { false, true }) { var a = Inside(Standing(hit), whole, right); var c = Inside(Standing(plain), whole, right); if (Math.Max(a[0], a[1]) - Math.Max(c[0], c[1]) > most - without) { most = Math.Max(a[0], a[1]); without = Math.Max(c[0], c[1]); where = (right ? ", the right " : ", the left ") + (a[0] >= a[1] ? "hand" : "forearm") + " in" + In(Standing(hit), whole, right, a[0] >= a[1]); } }
                    }
                    said += (i > 0 ? "; " : "") + Bones.Names[sStruck[i]].Substring(4) + " " + bent.ToString("F0") + " degrees, " + (most * 100).ToString("F0") + "% (" + (without * 100).ToString("F0") + ")" + where;
                    if (i == 0) Figure(sheet, 0, row, 300, 380, calm.Film[from + 16], whole);
                    Figure(sheet, i + 1, row, 300, 380, struck.Film[from + 16], whole);
                }
                Console.WriteLine("       how much it bends, and how much of a hand or forearm is in the suit where that is worst (without the blow): " + said); row++;
            }
            sheet.Save(Path.Combine(sOut, "blows.png"));
        }

        // ---- A hand on a stump, on the suit as it is really cut

        static BodyShape sWhole;

        // bone, cm: where the saw was. False: that kills.
        static bool Sawn(ref int bone, float cm, float slant, out P3 normal, out float away, out P3 end)
        {
            var along = sBody.SkinTurned[bone].Back * (sBody.SkinAt[bone + 1] - sBody.SkinAt[bone]).Unit; normal = Q4.About(P3.Cross(along, P3.Ahead).Unit, slant) * along; end = new P3();
            return Wound.Across(sBody, sWhole, ref bone, along * (cm / 100f), ref normal, out away) && Wound.Stump(sBody, bone, normal, away, out end);
        }

        static void Stumped(BodyShape suit)
        {
            var sheet = new Picture(8 * 300, 4 * 420); var row = 0; Console.WriteLine("a hand on a stump, after 3.5 s and half a round later: how far the palm is from the end and turned from it, how much is inside the suit; of oneself: how far it is");
            foreach (var first in new[] { Bones.RightShoulder, Bones.LeftShoulder, Bones.RightHip, Bones.LeftHip })
            {
                var arm = Bones.IsArm(first); var right = first == Bones.LeftShoulder; var column = 0;
                foreach (var place in arm ? new[] { 9, 17, 26, 104, 112, 121 } : new[] { 12, 22, 34, 108, 120, 132 }) foreach (var slant in new[] { 0, 45 })   // from 100 on: beyond the elbow or knee
                {
                    var bone = first + place / 100; var what = "  " + Bones.Names[bone].Substring(4) + " at " + place % 100 + " cm, " + slant + " degrees: ";
                    if (!Sawn(ref bone, place % 100, slant, out var normal, out var away, out var end)) { Console.WriteLine(what + "deadly"); continue; }
                    var two = Wound.Off(sBody, suit, bone, normal, away); if (two == null) { Console.WriteLine(what + "MISSED"); continue; }
                    var left = two[1].Shape.Whole(); float far = 0, tilted = 0, hand = 0, fore = 0, own = 0; Snap last = null;
                    foreach (var mine in new[] { false, true })
                    {
                        var p = new Player { Own = mine }; Do(1)(p); p.Stumps.Lose(bone, end, normal, 1); Do(3.5f)(p);
                        for (var round = 0; round < 2; round++)
                        {
                            if (round > 0) Do(1.5f)(p);
                            var j = p.Motion.Joints; int wrist = right ? Bones.RightHand : Bones.LeftHand; var stands = j.Turned(wrist); P3 fingers = stands * new P3(right ? 1 : -1, 0, 0), palm = stands * new P3(0, -1, 0);
                            var off = (j.At(wrist) + fingers * 0.085f + palm * 0.036f - j.At(bone) - j.Turned(bone) * end).Length; if (mine) { own = Math.Max(own, off); continue; }
                            far = Math.Max(far, off); tilted = Math.Max(tilted, Q4.Between(palm, -(j.Turned(bone) * normal)).Angle); last = p.Film[p.Film.Count - 1]; var deep = Inside(Standing(last), left, right); hand = Math.Max(hand, deep[0]); fore = Math.Max(fore, deep[1]);
                        }
                        if (!mine && p.Clips.Lasts == BodyState.Nothing) Console.WriteLine(what + "NO CLIP PLAYS");
                    }
                    Console.WriteLine(what + (far > 0.01f || tilted > 2 ? "LOOK, " : "") + (far * 100).ToString("F1") + " cm, " + tilted.ToString("F0") + " degrees; inside: hand " + (hand * 100).ToString("F0") + "%, forearm " + (fore * 100).ToString("F0") + "%; of oneself " + (own * 100).ToString("F1") + " cm");
                    if (slant == 0 || !new[] { 9, 26, 104, 121, 12, 34, 108, 132 }.Contains(place)) continue;
                    var pose = Standing(last); var middle = new P3(0, arm ? 1.25f : 1, 0.1f);
                    Draw(sheet, column++ * 300, row * 420, 300, 420, middle + new P3(0.2f, 0.25f, 2.2f), middle, 42, left, pose); Draw(sheet, column++ * 300, row * 420, 300, 420, middle + new P3(right ? 1.9f : -1.9f, 0.3f, 0.9f), middle, 42, left, pose);
                }
                row++;
            }
            sheet.Save(Path.Combine(sOut, "stumps.png"));
        }

        static Joints Standing(Snap s) { var j = new Joints(sBody); j.Set(s.Pose); return j; }

        // How much of a hand, and of its forearm, is inside the rest of the suit: by how often the surface goes around ten points of each, as stump.py of the animation session does it.
        static float[] Inside(Joints pose, List<PartMesh> parts, bool right)
        {
            Surface(pose, parts, right, out var hand, out var fore, out var corner, out _); return new[] { Within(hand, corner, null), Within(fore, corner, null) };
        }

        // What the points are in, by the bone that the nearest cloth goes with, and how many centimetres away that cloth is.
        static string In(Joints pose, List<PartMesh> parts, bool right, bool palm)
        {
            Surface(pose, parts, right, out var hand, out var fore, out var corner, out var bones); var deep = new List<P3>(); Within(palm ? hand : fore, corner, deep); var found = new Dictionary<int, float>();
            foreach (var p in deep)
            {
                var near = float.MaxValue; var bone = 0; for (var i = 0; i < corner.Count; i++) { var far = (corner[i] - p).Length; if (far < near) { near = far; bone = bones[i]; } }
                found.TryGetValue(bone, out var most); found[bone] = Math.Max(most, near);
            }
            return string.Concat(found.OrderBy(f => f.Key).Select(f => " " + Bones.Names[f.Key].Substring(4) + " " + (f.Value * 100).ToString("F0") + " cm"));
        }

        // The points of a hand and of its forearm, and the rest of the suit as corners of triangles, with the bone that each goes with.
        static void Surface(Joints pose, List<PartMesh> parts, bool right, out List<P3> hand, out List<P3> fore, out List<P3> corner, out List<int> bones)
        {
            int own = right ? 4 : 3, wrist = right ? Bones.RightHand : Bones.LeftHand; corner = new List<P3>(); hand = new List<P3>(); fore = new List<P3>(); bones = new List<int>();
            foreach (var m in parts)
            {
                if (m.Kind == SuitPart.Helmet) continue;   // no hand gets in there, and it has a third of all triangles
                Posed(pose, m, out var at, out _); var mine = new bool[at.Length]; var goes = new int[at.Length];
                for (var i = 0; i < at.Length; i++)
                {
                    var most = i * 4; for (var k = most + 1; k < i * 4 + 4; k++) if (m.Skin.Weight[k] > m.Skin.Weight[most]) most = k;
                    var bone = goes[i] = m.Skin.Bone[most]; mine[i] = Bones.Limb(bone) == own; if (!mine[i]) continue;
                    var joint = Bones.Worked(bone); if (joint == wrist) hand.Add(at[i]); else if (joint == wrist - 1) fore.Add(at[i]);
                }
                for (var t = 0; t < m.Tri.Length; t += 3)
                {
                    int a = m.Tri[t], b = m.Tri[t + 1], c = m.Tri[t + 2]; if (mine[a] || mine[b] || mine[c]) continue;
                    corner.Add(at[a]); corner.Add(at[b]); corner.Add(at[c]); bones.Add(goes[a]); bones.Add(goes[b]); bones.Add(goes[c]);
                }
            }
        }

        static float Within(List<P3> points, List<P3> corner, List<P3> deep, int Some = 10)
        {
            if (points.Count == 0) return 0; var inside = 0;
            for (var i = 0; i < Some; i++)
            {
                var from = points[(int)((i + 0.5f) * points.Count / Some)]; double around = 0;
                for (var t = 0; t < corner.Count; t += 3)
                {
                    P3 a = corner[t] - from, b = corner[t + 1] - from, c = corner[t + 2] - from; float x = a.Length, y = b.Length, z = c.Length;
                    around += Math.Atan2(P3.Dot(a, P3.Cross(b, c)), x * y * z + P3.Dot(a, b) * z + P3.Dot(b, c) * x + P3.Dot(c, a) * y);
                }
                if (Math.Abs(around) > Math.PI) { inside++; deep?.Add(from); }   // half a time around, as the suit has openings
            }
            return inside / (float)Some;
        }

        // ---- Pictures

        static void Figure(Picture sheet, int column, int row, int wide, int high, Snap s, List<PartMesh> whole) { Draw(sheet, column * wide, row * high, wide, high, new P3(0.9f, 1.2f, 2.6f), new P3(0, 1.05f, 0), 48, whole, Standing(s)); }

        static void Sheets(BodyShape suit)
        {
            const int Wide = 240, High = 300; var whole = suit.Whole(); var sheet = new Picture(12 * Wide, 7 * High); var number = 0;
            Action<string, float[]> row = (name, seconds) =>
            {
                var film = sScenes.First(s => s.Name == name).Film; int left = number / 7 * 6, down = number % 7; number++; Console.WriteLine("  moves.png, " + (left == 0 ? "left" : "right") + " half, row " + (down + 1) + ": " + name + " at " + string.Join(", ", seconds.Select(t => t.ToString("F1"))) + " s");
                for (var i = 0; i < seconds.Length; i++) Figure(sheet, left + i, down, Wide, High, film[Math.Min(film.Count - 1, (int)Math.Round(seconds[i] / Frame))], whole);
            };
            foreach (var way in sWays) row(way.Key, new[] { 1.9f, 3.3f, 4.2f, 4.7f, 5.3f, 6.3f });
            row("choking", new[] { 1.5f, 3, 5, 7.3f, 7.7f, 8.4f }); row("burning", new[] { 1.5f, 3, 4, 6.4f, 6.8f, 7.5f }); row("burning, then patted out", new[] { 4.9f, 5.1f, 5.3f, 6.2f, 7.5f, 9 });
            row("bracing, and off with a push", new[] { 1.5f, 3, 4.9f, 5.5f, 6.2f, 7 }); row("pulled by air", new[] { 1.4f, 2.5f, 4.5f, 5.4f, 6, 7 }); row("tools", new[] { 1.4f, 1.8f, 3, 4.5f, 6, 13.5f });
            sheet.Save(Path.Combine(sOut, "moves.png"));

            // The pull, from the side: the body as it stands in the world, with the eyes always in the same place. What lies ahead of the player is on the right.
            const int Broad = 400; var pulled = new Picture(6 * Broad, 4 * High); number = 0;
            Action<string, P3, P3, float[]> pull = (name, to, from, seconds) =>
            {
                var film = sScenes.First(s => s.Name == name).Film; var look = new P3(0, 1.25f, 0) + to * 0.5f; Console.WriteLine("  pull.png, row " + (number + 1) + ": " + name + " at " + string.Join(", ", seconds.Select(t => t.ToString("F1"))) + " s");
                for (var i = 0; i < seconds.Length; i++)
                {
                    var snap = film[Math.Min(film.Count - 1, (int)Math.Round(seconds[i] / Frame))]; var pose = new BodyPose(); pose.Copy(snap.Pose); pose.Turn[Bones.Pelvis] = snap.Turned * pose.Turn[Bones.Pelvis];
                    var stands = new Joints(sBody); stands.Set(pose); Draw(pulled, i * Broad, number * High, Broad, High, look + from * 3.1f, look, 48, whole, stands, snap.Hips + new P3(0, 1.72f, 0) - stands.At(Bones.Pelvis));
                }
                number++;
            };
            pull("pulled by air", P3.Ahead, P3.Right, new[] { 0.9f, 1.2f, 1.5f, 2.5f, 4.5f, 5.6f }); pull("pulled by air while bracing", -P3.Ahead, P3.Right, new[] { 3.5f, 4.2f, 4.5f, 5.5f, 6.5f, 7.6f });
            pull("the same with thrust_up", -P3.Ahead, P3.Right, new[] { 3.5f, 4.2f, 4.5f, 5.5f, 6.5f, 7.6f }); pull("pulled by air while thrusting back", P3.Right, P3.Ahead, new[] { 1.8f, 2.2f, 2.5f, 3.5f, 4.8f, 5.6f });
            pulled.Save(Path.Combine(sOut, "pull.png"));

            // The eight worst moments, each in eight pictures of 1/30 s.
            var close = new Picture(8 * Wide, 8 * High); number = 0;
            foreach (var s in sScenes.OrderByDescending(s => s.Bad).Take(8))
            {
                var at = s.Body.Turn / MostTurn > s.Body.Change / MostChange ? s.Body.TurnAt : s.Body.ChangeAt; Console.WriteLine("  worst.png, row " + (number + 1) + ": " + s.Name + " around " + (at * Frame).ToString("F2") + " s");
                for (var i = 0; i < 8; i++) Figure(close, i, number, Wide, High, s.Film[Math.Max(0, Math.Min(s.Film.Count - 1, at + (i - 4) * 2))], whole);
                number++;
            }
            close.Save(Path.Combine(sOut, "worst.png"));
        }
    }
}
