// Offline tests of how a living body gives way to a blow: the hull, a loose part, somebody's push.
using System;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("thuds")]
        static void ThudsGroup()
        {
            Test("the body closes round the place that was struck, from every side", ThudWays);
            Test("the harder the blow, the further it bends and the longer it takes, and a slow touch does nothing", ThudHarder);
            Test("the whole body leans away from the blow, the harder the further, and the eyes and the head stay", ThudAway);
            Test("the pack slides down at a hard blow in front, so far as the fold needs it, and goes back with the body", ThudPack);
            Test("the pack makes room wherever the head leans back, slowly, and not for the floating idle", PackRoom);
            Test("who is pushed into the hull behind him has pack, arms and legs out of it, also while he leans that way", ThudThrown);
            Test("a push bends it at once, and less than the hull does", ThudPush);
            Test("after it, everything is as the clip has it", ThudEnds);
            Test("nothing jumps, not even when one blow comes on top of another", ThudSmooth);
            Test("it goes the same at 30 and at 144 frames a second", ThudFrames);
            Test("a touch while he still gives way to a hard blow changes nothing, and a harder one takes over", ThudAgain);
            Test("who thrusts gets his legs back, who looks around his head, and the own eyes stay", ThudGives);
            Test("arms and legs stay on this side of what struck him", ThudWall);
            Test("a loose part goes on with him, and he drifts on behind one that lay still", ThudAlong);
            Test("who flies into the hull has arms and legs out of it when he gets there, and not much sooner", ThudSoon);
            Test("a blow that is told late does the same, and one that is over is forgotten elsewhere", ThudLate);
            Test("who leans against a wall has the pack out of it, and doesn't jitter there", ThudLeans);
            Test("the same as he really floats, also where the wall slants, and over a slanted floor nobody is lifted", ThudSlants);
            Test("the last step to the hull, in which the look ahead leaves it out, changes nothing", ThudTouches);
        }

        // In the hips' axes: P3.Ahead is a blow in the face.
        sealed class Thumped
        {
            public readonly BodyFeel Feel = new BodyFeel(); public readonly Thud Thud = new Thud(Person()); public readonly BodyMotion Motion = new BodyMotion(Person()); public readonly BodyPose Pose = new BodyPose(); public Q4 View = Q4.None; public bool Used, Tool, Exact; public float Frame = 1 / 60f;
            public bool Floats; float mFloats;   // in the move that plays when nothing else does, and not in the old stiff pose
            public float? Next; public P3 NextOut = P3.Ahead;   // metres behind the hull that the next thing is, 0 for nothing, and which way is away from it: BodySenses.Ahead leaves out what the ball round the eyes touches, so in the last step it sees only that
            public bool Smooth;   // the look ahead goes by the speed that the body has, which lags behind a little, as in BodySenses
            public static readonly P3 Eyes = new P3(0, 1.7f, 0); public P3 Goes, Gone, Hull, Out;   // Goes: m/s. Hull, Out: where the hull is that he flies into, and which way is away from it
            public Thumped() { Step(); }
            public bool Feels; LineMeets mMeets;   // somebody looks behind the pack, at the same wall, as BodySenses does
            bool Meet(P3 from, P3 to, out P3 at, out P3 out_) { float a = P3.Dot(from - Hull, Out), b = P3.Dot(to - Hull, Out); out_ = Out; at = from + (to - from) * (a / (a - b)); return a > 0 && b < 0; }
            Soon Comes
            {
                get
                {
                    var fast = -P3.Dot(Smooth ? Motion.Speed : Goes, Out); if (fast <= Feel.BlowFrom) return new Soon(); var off = P3.Dot(Eyes + Gone - Hull, Out) - 0.3f;
                    if (Next != null && off < 0.001f) { off += Next.Value; if (Next <= 0 || off < 0.001f) return new Soon { Touches = true }; return new Soon { In = Math.Max(0.001f, off / fast), Far = 0.3f, Off = off * P3.Dot(Out, NextOut), Out = NextOut, Goes = Out * -off, Touches = true }; }
                    return new Soon { In = Math.Max(0.001f, off / fast), Far = 0.3f, Off = Math.Max(0, off), Out = Out, Goes = Out * -off };
                }
            }
            public P3 Eyes_ => Eyes + Gone;
            public P3 Kept => Motion.Place + Motion.Turned * Motion.Joints.Eyes - Eyes - Gone;   // how far the body stays away from where the eyes are
            public Joints Step()
            {
                Gone += Goes * Frame; mFloats += Frame; Pose.Copy(Floats ? Floating(mFloats) : Hanging()); Thud.Step(Feel, Frame, Used, View, Pose);
                Motion.Step(Feel, new BodyInput { Seconds = Frame, Eyes = Eyes + Gone, View = View, Used = Used, Tool = Tool, Exact = Exact, ClipLegs = Thud.Legs, Nods = Thud.Nods, Slides = Thud.Slides, Stop = Thud.Stop, Soon = Comes, Behind = Feels && Out.Length > 0.5f ? Motion.Rear(Eyes + Gone, mMeets ??= Meet) : new Behind() }, Pose); return Motion.Joints;
            }
            public Thumped Hit(P3 to, float speed, bool push = false, bool along = false) { to = to.Unit; Thud.Hit(Feel, new Thump { To = to, Speed = speed, Push = push, At = push ? new P3() : Eyes + Gone + to * 0.3f, Out = push ? new P3() : -to, Far = push ? 0 : 0.3f, Along = along }); return this; }
            public Thumped For(float seconds) { for (var i = (int)Math.Round(seconds / Frame); i > 0; i--) Step(); return this; }
            public P3 Chest => Motion.Joints.Turned(Bones.Pelvis).Back * (Motion.Joints.Turned(Bones.Spine3) * P3.Up);   // which way the chest is up, seen from the hips
            public float Bend => (float)(Math.Acos(Math.Max(-1, Math.Min(1, P3.Dot(Chest, CalmChest)))) * Q4.Degrees);
        }
        static IBodyMove sDrift; static BodyPose Floating(float seconds) { sDrift ??= ClipStore.Own(w => { })[BodyClips.Drift]; var pose = new BodyPose(); pose.Copy(Person().Standing); sDrift.At(seconds, pose); return pose; }
        static P3? sCalmChest; static P3 CalmChest => sCalmChest ??= new Thumped().Chest;
        static readonly P3[] sSides = { P3.Ahead, -P3.Ahead, P3.Right, -P3.Right, P3.Up, -P3.Up, new P3(1, 0, 1), new P3(-1, 0.5f, -1), new P3(0.3f, 0.8f, 0.5f) };

        static void ThudWays()
        {
            var calm = new Thumped(); P3 Way(P3 to) => new Thumped().Hit(to, 20).For(0.4f).Chest - calm.Chest;
            P3 front = Way(P3.Ahead), right = Way(P3.Right), left = Way(-P3.Right), back = Way(-P3.Ahead), slant = Way(new P3(1, 0, 1)), above = Way(P3.Up);
            Check(front.Z > 0.5f && Math.Abs(front.X) < 0.02f, "in front: " + front); Check(right.X > 0.35f && left.X < -0.35f && Math.Abs(right.X + left.X) < 0.02f, "at the sides: " + right + " and " + left); Check(back.Z < -0.25f && Math.Abs(back.X) < 0.02f, "at the back: " + back);
            Check(slant.X > 0.2f && slant.Z > 0.2f, "between: " + slant); Check(above.Z > 0.35f, "from above he curls up: " + above);
            // In front the knees and hands go on ahead, and for a blow in the back the hands swing back.
            float Far(Thumped t, int bone) => t.Motion.Joints.At(bone).Z - t.Motion.Joints.At(Bones.Pelvis).Z;
            Thumped face = new Thumped(), spine = new Thumped(); face.Feel.BlowPush = spine.Feel.BlowPush = 1;   // as hard as the hull, with nothing in the way
            foreach (var t in new[] { calm, face, spine }) t.Feel.BlowLean = 0;   // that takes the legs along: ThudAway
            face.Hit(P3.Ahead, 20, true).For(0.4f); spine.Hit(-P3.Ahead, 20, true).For(0.4f);
            foreach (var hip in new[] { Bones.LeftHip, Bones.RightHip })
            {
                // Calm, a thigh is 37 to 45 degrees up in front already.
                float Up(Thumped t) { var thigh = t.Motion.Joints.At(hip + 1) - t.Motion.Joints.At(hip); return (float)Math.Atan2(thigh.Z, -thigh.Y) * Q4.Degrees; }
                Check(Up(face) > Up(calm) + 20 && Far(face, hip + 1) > Far(calm, hip + 1) + 0.05f && Far(face, hip + 2) > Far(calm, hip + 2), Bones.Names[hip] + " goes from " + Up(calm).ToString("F0") + " to " + Up(face).ToString("F0") + " degrees"); Check(Up(spine) < Up(calm) - 10, Bones.Names[hip] + " doesn't stay behind after a blow in the back: " + Up(spine).ToString("F0"));
            }
            foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand }) { Check(Far(face, hand) > Far(calm, hand) + 0.25f, "a hand stays behind"); Check(Far(spine, hand) < Far(face, hand) - 0.4f, "a blow in the back throws no hand ahead"); }
        }

        static void ThudHarder()
        {
            Thumped After(float speed) => new Thumped().Hit(P3.Ahead, speed).For(0.45f);
            Check(!new Thumped().Hit(P3.Ahead, 2).Thud.On && !new Thumped().Hit(P3.Ahead, float.NaN).Thud.On && !new Thumped().Hit(new P3(), 20).Thud.On, "nothing has happened, and it bends"); Check(After(3).Bend < 4, "at 3 m/s it bends by " + After(3).Bend);
            var speeds = new[] { 5f, 10, 15, 20 }; var bent = speeds.Select(s => After(s).Bend).ToArray(); var told = "it bends by " + string.Join(", ", bent.Select(b => b.ToString("F1"))) + " degrees at 5, 10, 15 and 20 m/s";
            for (var i = 1; i < 4; i++) Check(bent[i] > bent[i - 1] + 7, told); Check(bent[1] > bent[0] * 2 && bent[3] > bent[1] * 1.8f && bent[3] > 35 && bent[3] < 60, told); Near(After(40).Bend, bent[3], 0.1f, "beyond 20 m/s it gets no worse");
            float Lasts(float speed) { var t = new Thumped().Hit(P3.Ahead, speed); var frames = 0; while (t.Thud.On && frames < 1000) { t.Step(); frames++; } return frames / 60f; }
            float soft = Lasts(5), hard = Lasts(20); Check(soft < 2.5f && hard > soft + 1 && hard < 4.5f, "it lasts " + soft + " s at 5 m/s and " + hard + " at 20");
        }

        static void ThudAway()
        {
            // Against the same blow without leaning. By a push, as strong as the hull: with nothing solid there, nothing else moves the body.
            Thumped After(float lean, P3 to, float speed, bool own = false, bool looks = false) { var t = new Thumped { Exact = own }; t.Feel.BlowPush = 1; t.Feel.BlowLean = lean; if (looks) t.View = Q4.About(P3.Up, 25) * Q4.About(P3.Right, -20); return t.Hit(to, speed, true).For(0.45f); }
            P3 Goes(Thumped with, Thumped without, int bone) => with.Motion.At(bone) - without.Motion.At(bone); Q4 Head(Thumped t) => t.Motion.Turned * t.Motion.Joints.Turned(Bones.Head); var usual = new BodyFeel().BlowLean;
            foreach (var side in new[] { P3.Ahead, -P3.Ahead, P3.Right, -P3.Right, new P3(1, 0, 1), new P3(-1, 0, -1) }) foreach (var own in new[] { false, true })
            {
                var to = side.Unit; var said = " after a blow from " + side + (own ? ", for himself" : ""); var far = new[] { 5f, 10, 20 }.Select(speed =>
                {
                    Thumped with = After(usual, to, speed, own), without = After(0, to, speed, own); Check(with.Kept.Length < 0.001f, "the eyes go " + with.Kept + said); Check(Q4.Apart(Head(with), Head(without)) < 0.5f, "the head turns by " + Q4.Apart(Head(with), Head(without)) + said);
                    P3 seat = Goes(with, without, Bones.Pelvis), boot = Goes(with, without, Bones.LeftFoot); var away = -P3.Dot(seat, to); Check((seat + to * away).Length < away * 0.35f, "the seat goes " + seat + said); Check(-P3.Dot(boot, to) > away, "the boots go less far than the seat: " + boot + " and " + seat + said); return away;
                }).ToArray();
                Check(far[0] > 0 && far[0] < 0.08f && far[1] > far[0] * 2 && far[2] > far[1] * 1.8f && far[2] > 0.22f, "the seat goes away by " + string.Join(", ", far.Select(f => (f * 100).ToString("F0"))) + " cm at 5, 10 and 20 m/s" + said);
            }
            foreach (var to in new[] { P3.Up, -P3.Up }) Check(Goes(After(usual, to, 20), After(0, to, 20), Bones.Pelvis).Length < 0.001f, "it leans after a blow from " + to);
            var looking = After(usual, P3.Ahead, 20, true, true); Check(Q4.Apart(Head(looking), looking.View) < 0.5f, "the head looks " + Q4.Apart(Head(looking), looking.View) + " degrees past where the player does");
            // Thrusters bring him back sooner, as they do with the legs.
            float Leans(bool used) { Thumped with = After(usual, P3.Ahead, 20), without = After(0, P3.Ahead, 20); with.For(0.1f); without.For(0.1f); with.Used = without.Used = used; with.For(0.6f); without.For(0.6f); return -Goes(with, without, Bones.Pelvis).Z; }
            Check(Leans(true) < Leans(false) * 0.6f, "with thrusters he still leans by " + Leans(true) + " m, and by " + Leans(false) + " without");
        }

        static void ThudPack()
        {
            // How far it goes at most, and in one frame.
            float Most(P3 to, float speed, out float leaps, P3 then = default, float after = 9, bool looks = false)
            {
                var t = new Thumped().Hit(to, speed); float most = 0, was = 0; leaps = 0;
                for (var i = 0; i < 360; i++) { if (i == (int)(after * 60)) t.Hit(then, 20); if (looks && i == 9) t.View = Q4.About(P3.Up, 30); t.Step(); var now = t.Motion.Slid.Length; most = Math.Max(most, now); leaps = Math.Max(leaps, Math.Abs(now - was)); was = now; }
                Check(was == 0, "after a blow from " + to + " at " + speed + " m/s the pack stays " + (was * 100).ToString("F1") + " cm down"); return most;
            }
            float soft = Most(P3.Ahead, 5, out _), middle = Most(P3.Ahead, 10, out _), hard = Most(P3.Ahead, 15, out _), full = Most(P3.Ahead, 20, out var most1);
            Check(soft == 0 && middle < 0.003f && hard > 0.005f && hard < 0.025f && full > 0.035f && full <= 0.0401f, "it slides by " + string.Join(", ", new[] { soft, middle, hard, full }.Select(f => (f * 100).ToString("F1"))) + " cm at 5, 10, 15 and 20 m/s");
            foreach (var to in new[] { -P3.Ahead, P3.Right, -P3.Right }) Check(Most(to, 20, out _) < 0.001f, "it slides after a blow from " + to);
            // Whoever looks elsewhere right after it takes the head back, and the chest is still folded.
            float softly = Most(P3.Ahead, 5, out _, looks: true), away = Most(P3.Ahead, 10, out var most2, looks: true); most1 = Math.Max(most1, most2); Check(softly == 0 && away > 0.035f && away <= 0.0401f, "for somebody who looks elsewhere it slides by " + (softly * 100).ToString("F1") + " and " + (away * 100).ToString("F1") + " cm at 5 and 10 m/s");
            foreach (var second in sSides) foreach (var after in new[] { 0.1f, 0.3f, 0.8f, 1.5f }) { Most(P3.Ahead, 20, out var leaps, second, after); most1 = Math.Max(most1, leaps); }
            Check(most1 < 0.01f, "it moves by " + (most1 * 100).ToString("F1") + " cm in one frame");
            // Down along the back, and with the chest: straight away from the neck.
            var down = new Thumped().Hit(P3.Ahead, 20).For(0.4f); var way = down.Motion.Joints.Turned(Bones.Spine3) * down.Motion.Slid.Unit; var neck = (down.Motion.Joints.At(Bones.Neck1) - down.Motion.Joints.At(Bones.Spine3)).Unit; Check(P3.Dot(way, neck) < -0.8f, "it goes " + way + ", and the neck is towards " + neck);
        }

        static void PackRoom()
        {
            // Somebody whose chest leans ahead so far, and who looks straight on. How far the pack is down after that time, and the most in one frame.
            BodyPose Leaning(float by) { var pose = Hanging(); foreach (var b in new[] { Bones.Spine1, Bones.Spine2, Bones.Spine3 }) pose.Turn[b] = (Q4.About(P3.Right, by / 3) * pose.Turn[b]).Unit; return pose; }
            float Down(BodyMotion body, float by, float seconds, ref float fastest, float frame = 1 / 60f, float stuck = 0, bool exact = false, float slides = 0)
            {
                for (var i = (int)Math.Round(seconds / frame); i > 0; i--) { var was = body.Slid.Length; body.Step(new BodyFeel(), new BodyInput { Seconds = frame, Eyes = Thumped.Eyes, View = Q4.None, Stuck = stuck, Exact = exact, Slides = slides }, Leaning(by)); fastest = Math.Max(fastest, Math.Abs(body.Slid.Length - was) * frame * 60); }
                return body.Slid.Length;
            }
            float leaps = 0, any = 0; var idle = new BodyMotion(Person()); Check(Down(idle, 0, 1, ref leaps) == 0 && Down(idle, 21.3f, 2, ref leaps) == 0, "it goes down for the floating idle");
            var ahead = Down(idle, 35, 2, ref leaps); Check(ahead > 0.054f && ahead < 0.06f, "in a thrust ahead it is " + ahead + " m down"); var back = Down(idle, 20, 2, ref leaps); Check(back == 0, "it stays " + back + " m down"); Check(leaps > 0.001f && leaps < 0.0035f, "it moves by " + leaps + " m in a frame");
            var taps = 0f; for (var i = 0; i < 6; i++) { Down(idle, 22, 0.1f, ref any); taps = Math.Max(taps, Down(idle, 20, 0.3f, ref any)); } Check(taps < 0.001f, "it twitches by " + taps + " m at each tap");
            // So far it has to go down on the real suit until the helmet is free, but for the last one (the bench's scene packs).
            foreach (var (by, least) in new[] { (29f, 0.028f), (31, 0.037f), (35, 0.05f), (36, 0.058f), (60, 0.0599f) }) { var down = Down(new BodyMotion(Person()), by, 2, ref any); Check(down > least && down < 0.0601f, "leaning back by " + by + " degrees it is " + down + " m down"); }
            Near(Down(new BodyMotion(Person()), 36, 0.02f, ref any), 0.06, 1e-3, "who comes into view like that has it down at once");
            float slow = Down(Rested(), 36, 0.2f, ref any, 1 / 30f), quick = Down(Rested(), 36, 0.2f, ref any, 1 / 150f); BodyMotion Rested() { var body = new BodyMotion(Person()); Down(body, 0, 0.1f, ref any); return body; } Near(slow, quick, 0.008, "at 30 and at 150 frames a second");
            Check(Down(new BodyMotion(Person()), 36, 1, ref any, stuck: 1) == 0, "one with a hole in it goes down"); Check(Down(new BodyMotion(Person()), 36, 1, ref any, exact: true) == 0, "nobody sees the own helmet"); Near(Down(new BodyMotion(Person()), 36, 1, ref any, slides: 0.035f), 0.06, 1e-3, "with a roll on top, the farther one counts"); Near(Down(new BodyMotion(Person()), 0, 1, ref any, slides: 0.035f), 0.035, 1e-4, "and a roll alone");
        }

        static void ThudThrown()
        {
            foreach (var by in new[] { P3.Ahead, -P3.Ahead, P3.Right, new P3(1, 0, 1), new P3(1, 0.3f, 0.6f) }) foreach (var speed in new[] { 5f, 10, 20 }) foreach (var metres in new[] { 1f, 1.5f, 3, 8 })
            {
                var way = -by.Unit; var t = new Thumped(); t.For(1); var there = Math.Max(1, (int)Math.Round(metres / speed * 60)); t.Hit(-way, speed, true); t.Goes = way * speed; t.Out = -way; t.Hull = t.Eyes_ + way * (0.3f + speed * there / 60);
                var was = (Q4[])t.Motion.Pose.Turn.Clone(); var said = ", pushed from " + by + " at " + speed + " m/s, " + metres + " m from it";
                for (var i = 1; i < there + 90; i++)
                {
                    t.Step(); var at = i - there; var time = ", " + (at / 60f).ToString("F2") + " s after he is there" + said; for (var b = 0; b < Bones.Count; b++) { var turned = Q4.Apart(was[b], t.Motion.Pose.Turn[b]); Check(turned < 12.5f, Bones.Names[b] + " turns by " + turned.ToString("F1") + " degrees in one frame" + time); was[b] = t.Motion.Pose.Turn[b]; }
                    if (at < 0) continue; if (at == 0) { t.Goes = -way * (speed * 0.05f); t.Hit(way, speed); }
                    PackFree(t, t.Hull, t.Out, "the hull" + time); foreach (var bone in sLimbEnds) { var free = P3.Dot(t.Motion.At(bone) - t.Hull, t.Out); Check(free > -0.01f, Bones.Names[bone] + " is " + (-free * 100).ToString("F1") + " cm in the hull" + time); }
                    var seat = P3.Dot(t.Motion.On(Bones.Pelvis, new P3(0, 0.95f, -0.2f)) - t.Hull, t.Out); Check(seat > -0.01f, "his seat is " + (-seat * 100).ToString("F1") + " cm in the hull" + time);
                }
            }
        }

        static void ThudPush()
        {
            Thumped push = new Thumped().Hit(P3.Ahead, 10, true), wall = new Thumped().Hit(P3.Ahead, 10); push.For(0.15f); wall.For(0.15f); Check(push.Bend > 3, "after 0.15 s it has bent by " + push.Bend); push.For(0.25f); wall.For(0.25f); Check(push.Bend > 6 && push.Bend < wall.Bend * 0.6f, "a push " + push.Bend + " and the hull " + wall.Bend);
            Check(push.Thud.Stop.Much == 0 && wall.Thud.Stop.Much == 1, "a push has nothing solid, and the hull has"); push.Hit(P3.Ahead, 15); push.For(0.4f); Check(push.Bend > 25, "and then he flies into the hull: " + push.Bend);
        }

        static void ThudEnds()
        {
            foreach (var to in sSides)
            {
                Thumped t = new Thumped().Hit(to, 20), calm = new Thumped(); t.For(6); calm.For(6); Check(!t.Thud.On && t.Thud.Nods.Length == 0 && t.Thud.Legs == 0 && t.Thud.Stop.Much == 0, "it is over"); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(t.Motion.Pose.Turn[b], calm.Motion.Pose.Turn[b]) < 0.5f, Bones.Names[b] + " stays bent after a blow from " + to);
            }
            var healed = new Thumped().Hit(P3.Ahead, 20).For(0.5f); healed.Thud.End(); Check(!healed.Thud.On, "End doesn't end it");
        }

        static void ThudSmooth()
        {
            // The animation page's limit: 25 degrees in 1/30 s for any joint, whatever comes when.
            foreach (var tool in new[] { false, true }) foreach (var first in sSides) foreach (var second in new[] { new P3() }.Concat(sSides))
            {
                var two = second.Length > 0; if (two && tool) continue;
                foreach (var after in two ? new[] { 0.1f, 0.3f, 0.6f, 1.2f, 2 } : new[] { 20f })
                {
                    var t = new Thumped { Tool = tool }; t.For(1); t.Hit(first, 20); var was = (Q4[])t.Motion.Pose.Turn.Clone(); var most = 0f; var say = "";
                    for (var i = 0; i < (two ? after * 60 + 60 : 300); i++)
                    {
                        if (i == (int)(after * 60)) t.Hit(second, 20); t.Step();
                        for (var b = 0; b < Bones.Count; b++) { var by = Q4.Apart(was[b], t.Motion.Pose.Turn[b]); if (by > most) { most = by; say = Bones.Names[b] + " turns by " + by.ToString("F1") + " degrees in one frame, " + (i / 60f).ToString("F2") + " s after a blow from " + first + (two ? ", with one from " + second + " at " + after : "") + (tool ? ", with a tool" : ""); } was[b] = t.Motion.Pose.Turn[b]; }
                    }
                    Check(most < 12.5f, say);
                }
            }
        }

        static void ThudFrames()
        {
            foreach (var to in new[] { P3.Ahead, new P3(1, 0.3f, -0.4f) })
            {
                Thumped slow = new Thumped { Frame = 1 / 30f }.Hit(to, 20), fast = new Thumped { Frame = 1 / 144f }.Hit(to, 20);
                foreach (var part in new[] { 0.5f, 0.5f, 1, 1, 2 }) { slow.For(part); fast.For(part); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(slow.Motion.Pose.Turn[b], fast.Motion.Pose.Turn[b]) < 5, Bones.Names[b] + " " + Q4.Apart(slow.Motion.Pose.Turn[b], fast.Motion.Pose.Turn[b]) + " degrees apart after a blow from " + to); }
            }
        }

        static void ThudAgain()
        {
            // Sliding along a wall, he touches it again and again.
            Thumped slides = new Thumped().Hit(P3.Ahead, 18), alone = new Thumped().Hit(P3.Ahead, 18); for (var i = 0; i < 4; i++) { slides.For(0.1f); alone.For(0.1f); slides.Hit(P3.Right, 5); } Check(slides.Thud.Number == 1 && Math.Abs(slides.Bend - alone.Bend) < 0.1f, "a touch takes over");
            var harder = new Thumped().Hit(P3.Ahead, 6).For(0.3f).Hit(-P3.Ahead, 18).For(0.4f); Check(harder.Thud.Number == 2 && harder.Chest.Z < CalmChest.Z - 0.2f, "a harder one doesn't");
            var late = new Thumped().Hit(P3.Ahead, 18).For(2.5f).Hit(-P3.Ahead, 9); Check(late.Thud.Number == 2, "a softer one, when the first is nearly over");
        }

        static void ThudGives()
        {
            float Knee(Thumped t) => t.Motion.Joints.At(Bones.LeftKnee).Z - t.Motion.Joints.At(Bones.Pelvis).Z;
            Thumped rests = new Thumped { Exact = true }.Hit(P3.Ahead, 20, true), pushes = new Thumped { Exact = true }.Hit(P3.Ahead, 20, true); var calm = Knee(new Thumped()); rests.For(0.5f); pushes.For(0.5f); pushes.Used = true; rests.For(0.6f); pushes.For(0.6f); Check(Knee(pushes) - calm < (Knee(rests) - calm) * 0.75f, "the legs give way: " + Knee(pushes) + " and " + Knee(rests) + ", calm " + calm);
            var looks = new Thumped().Hit(P3.Ahead, 20).For(0.4f); Check(looks.Thud.Nods.Length > 15, "the head goes on by " + looks.Thud.Nods.Length); looks.View = Q4.About(P3.Up, 40); looks.For(0.7f); Check(looks.Thud.Nods.Length < 1, "the head is still " + looks.Thud.Nods.Length + " degrees off after looking away");
            foreach (var to in sSides)
            {
                var own = new Thumped { Exact = true }.Hit(to, 20); for (var i = 0; i < 60; i++) { own.Step(); Close(own.Motion.Place + own.Motion.Turned * own.Motion.Joints.Eyes, Thumped.Eyes, 0.001, "the own eyes"); Check(Q4.Apart(own.Motion.Turned * own.Motion.Joints.Turned(Bones.Head), Q4.None) < 0.5f, "the own head goes on"); }
            }
            var holds = new Thumped { Tool = true }; holds.For(1); holds.Hit(P3.Right, 20).For(0.4f); Close(holds.Motion.Joints.At(Bones.RightHand) - holds.Motion.Joints.At(Bones.RightShoulder), BodyMotion.ToolHand, 0.01, "the tool goes on pointing where he looks");
        }

        static void PackFree(Thumped t, P3 at, P3 out_, string said)
        {
            var most = BodyMotion.Pack.Max(p => P3.Dot(at - t.Motion.Place - t.Motion.Turned * t.Motion.Corner(p), out_)); Check(most < 0.01f, "the pack is " + (most * 100).ToString("F1") + " cm in " + said);
        }

        static void ThudWall()
        {
            foreach (var to in sSides) foreach (var speed in new[] { 5f, 10, 20 })
            {
                if (to.Unit.Y < -0.3f) continue;   // below the feet it is Tuck that draws the legs up
                var t = new Thumped().Hit(to, speed); t.For(0.4f); P3 at = Thumped.Eyes + to.Unit * 0.3f, away = -to.Unit; var end = t.Thud.Stop.Much;
                for (var i = 0; i < 60 && t.Thud.Stop.Much == 1; i++)
                {
                    var j = t.Step(); PackFree(t, at, away, "what struck him from " + to + " at " + speed + " m/s, after " + t.Thud.At.ToString("F2") + " s"); foreach (var bone in new[] { Bones.LeftKnee, Bones.RightKnee, Bones.LeftFoot, Bones.RightFoot, Bones.LeftElbow, Bones.RightElbow, Bones.LeftHand, Bones.RightHand })
                    {
                        var free = P3.Dot(t.Motion.Place + t.Motion.Turned * j.At(bone) - at, away); Check(free > -0.01f, Bones.Names[bone] + " is " + (-free * 100).ToString("F1") + " cm in what struck him from " + to + " at " + speed + " m/s, after " + t.Thud.At.ToString("F2") + " s");
                    }
                    foreach (var foot in new[] { Bones.LeftFoot, Bones.RightFoot }) foreach (var ahead in new[] { -0.08f, 0.17f })   // from below the ankle, back to the heel and ahead to the tip
                    {
                        var free = P3.Dot(t.Motion.Place + t.Motion.Turned * j.On(foot, new P3(j.Body.Rest[foot].X, 0, j.Body.Rest[foot].Z + ahead)) - at, away); Check(free > -0.01f, "the sole of " + Bones.Names[foot] + " is " + (-free * 100).ToString("F1") + " cm in what struck him from " + to + " at " + speed + " m/s, after " + t.Thud.At.ToString("F2") + " s");
                    }
                }
                Check(end == 1, "it has forgotten what struck him");
            }
        }

        static void ThudSoon()
        {
            foreach (var to in sSides) foreach (var speed in new[] { 5f, 10, 20 }) foreach (var frame in new[] { 1 / 60f, 1 / 30f })
            {
                if (to.Unit.Y < -0.3f) continue;
                var way = to.Unit; var before = (int)Math.Round(0.5f / frame); Thumped t = new Thumped { Frame = frame }, calm = new Thumped { Frame = frame }, blind = new Thumped { Frame = frame }; t.For(1); calm.For(1); blind.For(1);
                t.Goes = calm.Goes = blind.Goes = way * speed; t.Out = -way; t.Hull = Thumped.Eyes + t.Gone + way * (0.3f + speed * before * frame); var was = (Q4[])t.Motion.Pose.Turn.Clone(); var kept = t.Kept; var said = " from " + to + " at " + speed + " m/s, " + (int)Math.Round(1 / frame) + " frames a second";
                for (var i = 1; i < before + (int)(1.5f / frame); i++)
                {
                    var j = t.Step(); calm.Step(); blind.Step(); var at = i - before;
                    for (var b = 0; b < Bones.Count; b++)
                    {
                        var by = Q4.Apart(was[b], t.Motion.Pose.Turn[b]); Check(by < 750 * frame, Bones.Names[b] + " turns by " + by.ToString("F1") + " degrees in one frame, " + (at * frame).ToString("F2") + " s after he is there," + said); was[b] = t.Motion.Pose.Turn[b];
                        if (at * frame < -BodyMotion.MakesRoom - 0.001f) Check(Q4.Apart(t.Motion.Pose.Turn[b], calm.Motion.Pose.Turn[b]) < 0.1f, Bones.Names[b] + " moves " + (-at * frame).ToString("F2") + " s too early," + said);
                    }
                    // The body stops where its pack does. It is never thrown back, and never goes further from the eyes than the pack makes it.
                    var goes = (t.Kept - kept).Length / frame; kept = t.Kept; Check(goes < (at <= 0 ? speed : 0) + 3, "the body goes " + goes.ToString("F1") + " m/s against its eyes, " + (at * frame).ToString("F2") + " s after he is there," + said); Check(kept.Length < 0.25f, "the body is " + kept.Length + " m away from its eyes" + said);
                    if (at < 0) continue; PackFree(t, t.Hull, t.Out, "the hull, " + (at * frame).ToString("F2") + " s after he is there," + said);
                    if (at == 0 && to.Z == -1 && to.X == 0) Check(BodyMotion.Pack.Max(p => P3.Dot(t.Hull - blind.Motion.On(Bones.Spine3, p), t.Out)) > 0.08f, "without looking ahead the pack isn't in the hull either, so this proves nothing");
                    if (at == 0 && to.X == 1 && to.Z == 0) { var hand = blind.Motion.Place + blind.Motion.Turned * blind.Motion.Joints.At(Bones.RightHand); Check(P3.Dot(hand - t.Hull, t.Out) < -0.05f, "without looking ahead the hand isn't in the hull either, so this proves nothing"); }
                    foreach (var bone in sLimbEnds) { var free = P3.Dot(t.Motion.Place + t.Motion.Turned * j.At(bone) - t.Hull, t.Out); Check(free > -0.01f, Bones.Names[bone] + " is " + (-free * 100).ToString("F1") + " cm in the hull, " + (at * frame).ToString("F2") + " s after he is there," + said); }
                    if (at == 0) { t.Goes = calm.Goes = blind.Goes = -way * (speed * 0.05f); t.Hit(to, speed); blind.Hit(to, speed); }
                    Check(Math.Abs(t.Bend - blind.Bend) < 0.1f, "the chest folds by " + t.Bend.ToString("F1") + " degrees instead of " + blind.Bend.ToString("F1") + "," + said);
                }
            }
            // He gets there, and no blow comes: everything goes back.
            Thumped grazes = new Thumped { Goes = P3.Ahead * 10, Out = -P3.Ahead, Hull = Thumped.Eyes + P3.Ahead * 5.3f }, free_ = new Thumped { Goes = P3.Ahead * 10 }; grazes.For(0.48f); free_.For(0.48f); grazes.Goes = free_.Goes = P3.Right * 10;
            var last = (Q4[])grazes.Motion.Pose.Turn.Clone(); for (var i = 0; i < 90; i++) { grazes.Step(); free_.Step(); for (var b = 0; b < Bones.Count; b++) { Check(Q4.Apart(last[b], grazes.Motion.Pose.Turn[b]) < 12.5f, Bones.Names[b] + " jumps when no blow comes"); last[b] = grazes.Motion.Pose.Turn[b]; } }
            for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(grazes.Motion.Pose.Turn[b], free_.Motion.Pose.Turn[b]) < 0.5f, Bones.Names[b] + " stays drawn in");
            Thumped passes = new Thumped { Goes = P3.Ahead * -10, Out = P3.Ahead, Hull = Thumped.Eyes - P3.Ahead * 5.3f }; passes.For(0.5f); Check(passes.Kept.Length > 0.08f, "the body doesn't stop where its pack does"); passes.Goes = P3.Right * 10; passes.Out = new P3(); passes.For(1.5f); Check(passes.Kept.Length < 0.001f, "the body stays " + passes.Kept.Length + " m away from its eyes when no blow comes");
        }

        static void ThudLate()
        {
            // The others hear of a blow up to 0.4 s after the body got there. Until then the pack is held by what the PC sees itself.
            foreach (var to in new[] { P3.Ahead, -P3.Ahead, P3.Right, new P3(-1, 0.5f, -1).Unit }) foreach (var late in new[] { 0, 0.1f, 0.2f, 0.3f, 0.4f })
            {
                Thumped t = new Thumped { Feels = true }; t.For(1); t.Goes = to * 10; t.Out = -to; t.Hull = Thumped.Eyes + t.Gone + to * (0.3f + 5); t.For(0.5f); t.Goes = -to * 0.5f; var was = (Q4[])t.Motion.Pose.Turn.Clone(); var kept = t.Kept; var at = t.Eyes_; var bends = 0f; var said = ", told " + late + " s late, from " + to;
                for (var i = 0; i < 90; i++)
                {
                    if (i == (int)Math.Round(late * 60)) t.Thud.Hit(t.Feel, new Thump { To = to, Speed = 10, At = t.Eyes_ + to * 0.3f, Out = -to, Far = 0.3f }); t.Step(); bends = Math.Max(bends, t.Bend);
                    PackFree(t, t.Hull, t.Out, "the hull " + (i / 60f).ToString("F2") + " s after he got there" + said); Check((t.Kept - kept).Length < 3.2f / 60, "the body jumps by " + ((t.Kept - kept).Length * 100).ToString("F1") + " cm" + said); kept = t.Kept;
                    for (var b = 0; b < Bones.Count; b++) { Check(Q4.Apart(was[b], t.Motion.Pose.Turn[b]) < 12.5f, Bones.Names[b] + " jumps" + said); was[b] = t.Motion.Pose.Turn[b]; }
                }
                Check(bends > 5, "the body hardly bends: " + bends + said);
            }
            // The shared clock is put back now and then, and a frame has no time: the bend stays as it is.
            var stops = new Thumped().Hit(P3.Ahead, 20).For(0.3f); var before = (Q4[])stops.Pose.Turn.Clone(); stops.Frame = 0; stops.Step(); for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(before[b], stops.Pose.Turn[b]) < 0.1f, Bones.Names[b] + " is unbent for a frame without time");
            stops.Frame = 1 / 60f; Check(!stops.Motion.Jumps(new BodyInput { Seconds = 1 / 60f, Eyes = stops.Eyes_ + P3.Ahead }) && stops.Motion.Jumps(new BodyInput { Seconds = 1 / 60f, Eyes = stops.Eyes_ + P3.Ahead * 5 }), "what counts as somewhere else"); stops.Motion.Reset(); Check(!stops.Motion.Jumps(new BodyInput { Eyes = P3.Ahead * 99 }), "a body that nobody knew yet jumps"); stops.Thud.End(); Check(!stops.Thud.On, "it goes on");
        }

        static void ThudLeans()
        {
            // He drifts against it more slowly than any blow, stays, and goes again.
            foreach (var out_ in new[] { P3.Ahead, new P3(0.5f, 0, 1).Unit, new P3(0, 0.15f, 1).Unit }) foreach (var speed in new[] { 0.3f, 1, 1.9f }) foreach (var frame in new[] { 1 / 60f, 1 / 30f })
            {
                Thumped t = new Thumped { Frame = frame, Feels = true }, blind = new Thumped { Frame = frame }; t.For(1); blind.For(1); t.Out = blind.Out = out_; var there = (float)Math.Ceiling(0.8f / speed / frame) * frame; t.Hull = blind.Hull = Thumped.Eyes - out_ * (0.3f + speed * there); var body = t.Kept; var said = " at " + speed + " m/s from " + out_ + ", " + (int)Math.Round(1 / frame) + " frames a second";
                for (var i = 0; i < (there * 2 + 2) / frame; i++)
                {
                    var at = i * frame - there; t.Goes = blind.Goes = out_ * (at < -frame / 2 ? -speed : at < 1 ? 0 : speed); t.Step(); blind.Step(); PackFree(t, t.Hull, out_, "a wall that he leans against, after " + at.ToString("F2") + " s" + said);
                    var now = t.Kept + t.Gone; Check((now - body).Length <= (speed + 0.1f) * frame, "the body goes " + ((now - body).Length / frame).ToString("F2") + " m/s after " + at.ToString("F2") + " s" + said); body = now;
                    if (at > 0.5f && at < 0.5f + frame) Check(BodyMotion.Pack.Max(p => P3.Dot(blind.Hull - blind.Motion.On(Bones.Spine3, p), out_)) > 0.08f, "without looking the pack isn't in the wall either, so this proves nothing");
                }
                Check(t.Kept.Length < 0.001f, "the body stays " + t.Kept.Length + " m away from its eyes" + said);
            }
            // He turns round at the wall, from his back to it to his side and on, about each way: the body goes with it little by little, and the pack stays out where that is asked of it.
            foreach (var axis in new[] { P3.Up, -P3.Up, P3.Right, -P3.Right }) foreach (var speed in new[] { 20f, 60 })
            {
                var t = new Thumped { Feels = true, Out = P3.Ahead, Hull = Thumped.Eyes - P3.Ahead * 0.3f }; t.For(1); var was = t.Kept; var upright = axis.X == 0; float far = 0, deepest = 0;
                for (var i = 1; i <= 120 / speed * 60; i++)
                {
                    var turned = speed * i / 60; t.View = Q4.About(axis, turned); t.Step(); var by = (t.Kept - was).Length; was = t.Kept; far = Math.Max(far, was.Length); Check(by <= 0.011f * speed / 60 + 0.0005f || (!upright && by <= 1.55f / 60), "turned by " + turned.ToString("F0") + " degrees about " + axis + ", the body goes " + (by * 100).ToString("F2") + " cm in a frame at " + speed + " degrees a second");
                    Check(Math.Abs(P3.Dot(was, t.Motion.Turned * P3.Up)) < 0.03f + 0.35f * speed / 600, "he is lifted by " + was + " at " + turned.ToString("F0") + " degrees about " + axis);
                    if (upright || turned < 15) deepest = Math.Max(deepest, BodyMotion.Pack.Max(p => P3.Dot(t.Hull - t.Motion.On(Bones.Spine3, p), t.Out)));
                }
                Check(deepest < 0.02f, "the pack is " + (deepest * 100).ToString("F1") + " cm in the wall while he turns about " + axis + " at " + speed + " degrees a second"); Check(far <= 0.501f, "the body goes " + far + " m away"); if (upright) Check(was.Length < 0.01f, "with his face to it he is still " + was.Length + " m away from his eyes");
            }
            // At rest there, with something that shakes. shakes: what happens in each frame.
            void Rest(string what, float most, Action<Thumped, int> shakes)
            {
                var t = new Thumped { Feels = true, Out = P3.Ahead, Hull = Thumped.Eyes - P3.Ahead * 0.3f }; t.For(1); var was = t.Kept + t.Gone; Check(t.Kept.Length > 0.08f, "he doesn't lean");
                for (var i = 0; i < 300; i++) { shakes(t, i); t.Step(); var now = t.Kept + t.Gone; Check(Math.Abs(now.Z - was.Z) <= most, what + ": the body jumps by " + ((now.Z - was.Z) * 1000).ToString("F1") + " mm in frame " + i); was = now; }
            }
            // The eyes of others go to and fro by a centimetre, up to 2 mm in a frame.
            Rest("his eyes shake", 0.0005f, (t, i) => { t.Gone = new P3(0.008f * (float)Math.Sin(i * 0.23f), 0.01f * (float)Math.Sin(i * 0.17f), 0.01f + 0.01f * (float)Math.Sin(i * 0.2f)); });
            Rest("he looks around a little", 0.002f, (t, i) => t.View = Q4.About(P3.Up, 3 * (float)Math.Sin(i * 0.1f)));
            foreach (var each in new[] { 1, 2, 5, 10 }) { Rest("the wall is seen in every " + each + " frames", 0.0005f, (t, i) => t.Feels = i / each % 2 == 0); Rest("something 4 cm nearer is seen in every " + each + " frames", 0.026f, (t, i) => t.Hull = Thumped.Eyes - P3.Ahead * (i / each % 2 == 0 ? 0.3f : 0.26f)); }
            var goes = 0; Rest("and then he stays there", 1, (t, i) => { t.Hull = Thumped.Eyes - P3.Ahead * (i % 2 == 0 ? 0.3f : 0.26f); if (i > 20) { var now = t.Kept.Length; if (Math.Abs(now - sRests) > 0.0005f) goes++; } sRests = t.Kept.Length; }); Check(goes == 0, "between two walls that take turns he moves in " + goes + " frames");
        }
        static float sRests;

        static P3 Slanted(float by) => new P3(0, (float)Math.Sin(by / Q4.Degrees), (float)Math.Cos(by / Q4.Degrees));   // away from a wall behind him that is nearer to his feet by so many degrees

        static void ThudSlants()
        {
            // Floating, the chest leans ahead by 19 to 21 degrees and the seat hangs back. So the pack's lower end comes first, 17 cm earlier than in the stiff pose at a straight wall, and for the whole round of the move he stays there.
            foreach (var slant in new[] { -15f, 0, 8, 15 }) foreach (var speed in new[] { 0.5f, 1.9f })
            {
                Thumped t = new Thumped { Feels = true, Floats = true }, blind = new Thumped { Floats = true }; t.For(1); blind.For(1); var out_ = Slanted(slant); t.Out = blind.Out = out_; var there = (int)Math.Ceiling(0.8f / speed * 60); t.Hull = blind.Hull = Thumped.Eyes - out_ * (0.3f + speed * there / 60); var body = t.Kept; var deepest = 0f;
                for (var i = -there; i < 660 + there * 2; i++)
                {
                    var goes = i < 0 ? -speed : i < 660 ? 0 : speed; t.Goes = blind.Goes = out_ * goes; t.Step(); blind.Step(); var said = " after " + (i / 60f).ToString("F2") + " s at " + speed + " m/s, at a wall that is " + slant + " degrees nearer to his feet"; PackFree(t, t.Hull, out_, "it" + said);
                    var now = t.Kept + t.Gone; var by = (now - body).Length; body = now; Check(by <= (speed + 0.1f) / 60, "the body goes " + (by * 60).ToString("F2") + " m/s" + said); if (i > 60 && i < 660) Check(by < 0.001f, "the body moves by " + (by * 1000).ToString("F1") + " mm in a frame" + said);
                    deepest = Math.Max(deepest, BodyMotion.Pack.Max(p => P3.Dot(blind.Hull - blind.Motion.On(Bones.Spine3, p), out_)));
                }
                Check(deepest > (slant < 0 ? 0.15f : 0.3f), "without looking the pack is only " + (deepest * 100).ToString("F0") + " cm in a wall of " + slant + " degrees, so this proves nothing"); Check(t.Kept.Length < 0.001f, "the body stays " + t.Kept.Length + " m away from its eyes, at a wall of " + slant + " degrees");
            }
            // Further on it can't come all the way out. It goes aside as far as it may, and then less and less, and never up along his own body: from 58 degrees on that would be the only way.
            foreach (var slant in new[] { 25f, 35, 45, 52, 60, 75, 90 })
            {
                var t = new Thumped { Feels = true, Floats = true, Out = Slanted(slant), Hull = Thumped.Eyes - Slanted(slant) * 0.3f }; t.For(3); var up = P3.Dot(t.Kept, P3.Up); Check(Math.Abs(up) < 0.001f, "over a floor that is " + slant + " degrees nearer to his feet he is lifted by " + up + " m");
                Check(t.Kept.Length <= 0.501f && (slant < 58 ? t.Kept.Length > 0.03f : t.Kept.Length < 0.001f), "over a floor that is " + slant + " degrees nearer to his feet he goes " + t.Kept.Length + " m aside");
            }
            // All of him turns from a straight wall to lying on it, and back: never at once. He makes room with 1.5 m/s at most, and half a metre from his eyes the turn itself brings 0.5 m/s across that.
            foreach (var speed in new[] { 20f, 60 })
            {
                var t = new Thumped { Feels = true, Floats = true, Used = true, Out = P3.Ahead, Hull = Thumped.Eyes - P3.Ahead * 0.3f }; t.For(1); var was = t.Kept;
                for (var i = 1; i <= 160 / speed * 60; i++) { var turned = speed * i / 60; t.View = Q4.About(P3.Right, turned < 80 ? turned : 160 - turned); t.Step(); var by = (t.Kept - was).Length; was = t.Kept; Check(by <= 1.7f / 60, "turned by " + turned.ToString("F0") + " degrees at " + speed + " a second, the body goes " + (by * 100).ToString("F1") + " cm in a frame"); }
                t.For(2); PackFree(t, t.Hull, t.Out, "the wall, after lying on it and getting up again");
            }
        }

        static void ThudTouches()
        {
            // Run 226 on 1 January 2027: back first at 10 m/s the pack was 6.6 cm in the hull in two of four runs, and 2.0 cm free in the others. Whether the ball just touches the hull in that step is a matter of a hair.
            // next, slant: how far behind the hull the next thing is, and how steep: 80 degrees is a rib beside him. deeper: metres that his eyes are further in for three frames, as the game moves a player in steps of its own.
            foreach (var floats in new[] { false, true }) foreach (var speed in new[] { 3f, 5, 10, 20 }) foreach (var (next, slant, deeper) in new (float?, float, float)[] { (null, 0, 0), (0, 0, 0), (0.05f, 0, 0), (0.28f, 0, 0), (0.6f, 0, 0), (0.05f, -80, 0), (0.28f, 65, 0), (0.28f, 0, 0.12f), (0.6f, 0, 0.12f), (0.28f, 80, 0.12f) }) foreach (var late in new[] { 0, 6 })
            {
                if (deeper > 0 && late == 0) continue; Thumped t = new Thumped { Feels = true, Floats = floats, Next = next, NextOut = Slanted(slant), Smooth = true }, sees = new Thumped { Feels = true, Floats = floats, Smooth = true }; const int there = 24; foreach (var one in new[] { t, sees }) { one.For(1); one.Goes = -P3.Ahead * speed; one.Out = P3.Ahead; one.Hull = one.Eyes_ - P3.Ahead * (0.3f + speed * there / 60); }
                for (var i = 1 - there; i < 90; i++)
                {
                    // His own PC stops him there. The others see him stand still for a moment, and hear of the blow then.
                    foreach (var one in new[] { t, sees }) { if (i == 0) one.Gone -= P3.Ahead * deeper; if (i == 3) one.Gone += P3.Ahead * deeper; if (i == 1) one.Goes = new P3(); if (i == late + 1) { one.Hit(-P3.Ahead, speed); one.Goes = P3.Ahead * (speed * 0.05f); } one.Step(); }
                    var said = ", " + (i / 60f).ToString("F2") + " s after he is there at " + speed + " m/s" + (floats ? ", floating" : "") + (next == null ? "" : next == 0 ? ", and the hull isn't seen any more" : ", and what is seen then is " + next * 100 + " cm behind the hull and slanted by " + slant + " degrees") + (deeper > 0 ? ", " + deeper * 100 + " cm further in for three frames" : "") + ", told " + late + " frames late"; PackFree(t, t.Hull, t.Out, "the hull" + said);
                    // And it is all as if he had gone on seeing the hull. Seeing nothing, his arms and legs have a little less room for a moment.
                    if (next != 0) for (var b = 0; b < Bones.Count; b++) Check(Q4.Apart(sees.Motion.Pose.Turn[b], t.Motion.Pose.Turn[b]) < 0.2f, Bones.Names[b] + " stands " + Q4.Apart(sees.Motion.Pose.Turn[b], t.Motion.Pose.Turn[b]).ToString("F1") + " degrees off" + said);
                    Check((sees.Kept - t.Kept).Length < 0.002f, "the body is " + ((sees.Kept - t.Kept).Length * 100).ToString("F1") + " cm off" + said);
                }
            }
            // Past the edge of something, the wall half a metre behind it counts, before he is there.
            foreach (var speed in new[] { 3f, 10 })
            {
                var edge = new Thumped(); edge.For(1); edge.Goes = -P3.Ahead * speed; edge.Out = P3.Ahead; edge.Hull = edge.Eyes_ - P3.Ahead * (0.3f + 2); edge.For(2 / speed); PackFree(edge, edge.Hull, edge.Out, "what has the edge, at " + speed + " m/s");
                edge.Hull -= P3.Ahead * 0.5f; edge.For(0.5f / speed); PackFree(edge, edge.Hull, edge.Out, "the wall behind an edge that he got past at " + speed + " m/s"); Check(edge.Kept.Length > 0.08f, "the body doesn't stop where its pack does"); Check(Math.Abs(P3.Dot(edge.Eyes_ - edge.Hull, edge.Out) - 0.3f) < 0.001f, "he isn't there, so this proves nothing");
            }
        }

        static readonly int[] sLimbEnds = { Bones.LeftKnee, Bones.RightKnee, Bones.LeftFoot, Bones.RightFoot, Bones.LeftElbow, Bones.RightElbow, Bones.LeftHand, Bones.RightHand };

        static void ThudAlong()
        {
            // goes: m/s towards what struck him. A part that hit him has him in front of it, and one that he flew into drifts ahead of him.
            foreach (var to in sSides) foreach (var goes in new[] { -17f, -3, 6 })
            {
                if (to.Unit.Y < -0.3f) continue;
                var t = new Thumped().Hit(to, 20, along: true); t.Goes = to.Unit * goes; t.For(0.4f);
                for (var i = 0; i < 60 && t.Thud.Stop.Much == 1; i++)
                {
                    var j = t.Step(); var at = Thumped.Eyes + t.Gone + to.Unit * 0.3f; PackFree(t, at, -to.Unit, "the part that struck him from " + to + " and goes on with him at " + goes + " m/s");
                    foreach (var bone in sLimbEnds) { var free = -P3.Dot(t.Motion.Place + t.Motion.Turned * j.At(bone) - at, to.Unit); Check(free > -0.01f, Bones.Names[bone] + " is " + (-free * 100).ToString("F1") + " cm in the part that struck him from " + to + " and goes on with him at " + goes + " m/s"); }
                }
                if (goes < 0) continue;
                // Also when nobody said that it is loose: he can't get past what struck him.
                Thumped said = new Thumped().Hit(to, 20, along: true), not = new Thumped().Hit(to, 20); said.Goes = not.Goes = to.Unit * goes; said.For(0.5f); not.For(0.5f);
                foreach (var bone in sLimbEnds) Near((said.Motion.Joints.At(bone) - not.Motion.Joints.At(bone)).Length, 0, 0.001, Bones.Names[bone] + ", drifting on from " + to);
            }
        }
    }
}
