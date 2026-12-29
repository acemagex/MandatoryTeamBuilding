// The stand-in who can be hurt and who hurts (Dummy.cs), without the game: the owner tries both sides of a cutter with it, alone.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("dummy")]
        static void DummyTests()
        {
            Test("holes and stumps take its health, and a kit stops that", DummyBleeds);
            Test("a deadly hit, four holes, and who is to blame", DummyDies);
            Test("it comes back after eight seconds, and what was meant for its last life does nothing", DummyComesBack);
            Test("each word is a claim that a host accepts", DummyClaims);
            Test("it comes near, shows its cutter for a second, and then does it once", DummyWarns);
            Test("its stinger heats the spot first, for as long as the dial says", DummyHeats);
            Test("it drifts past somebody, in a new life", DummyDrifts);
            Test("it floats still while they look around it, and follows when they go", DummyFloats);
            Test("the whole way: a word in the chat hurts them, a hit kills it, and it comes back", DummyInASession);
        }

        static WoundNews Hurts(HitDoes does, int number, int life, int bone = Bones.LeftElbow, byte by = 0) =>
            new WoundNews { Visit = 7, Victim = 1, Life = life, Number = number, By = by, Does = does, Bone = (byte)bone, Way = new Vec(0, 1, 0), Wide = 50, When = 10,
                Cause = does == HitDoes.Limb ? HurtCause.LimbOff : does == HitDoes.Hole ? HurtCause.Stinger : HurtCause.Splitsaw };
        static bool Around(float a, float b) => Math.Abs(a - b) < 0.01f;

        static void DummyBleeds()
        {
            var d = new Dummy(1, 0); Check(d.Life == 1000001 && d.Health == 100, "its first life");
            Check(d.Step(50) == null && d.Health == 100, "unhurt, it loses nothing");
            Check(d.Hit(Hurts(HitDoes.Hole, 5, d.Life), 50) == null && Around(d.Health, 75), "a hole costs 25"); d.Step(52); Check(Around(d.Health, 70), "and 2.5 a second: " + d.Health);
            d.Hit(Hurts(HitDoes.Hole, 6, d.Life), 52); d.Step(54); Check(Around(d.Health, 40), "two holes together no more than one: " + d.Health);
            var kit = d.Patch(); Check(kit.Last == 6 && kit.Life == d.Life, "the kit closes up to the newest"); Check(d.Step(200) == null && Around(d.Health, 40), "and it bleeds no more");
            d.Hit(Hurts(HitDoes.Limb, 7, d.Life), 200); Check(!d.Handless, "the other arm"); d.Hit(Hurts(HitDoes.Limb, 8, d.Life, Bones.RightHand), 200); Check(d.Handless, "the hand with the tool");
            d.Step(201); Check(Around(d.Health, 27), "each stump 6.5: " + d.Health);
            var death = d.Step(210); Check(death != null && death.Cause == HurtCause.LimbOff && death.Killer == 0 && d.Dead, "dead of it");
        }

        static void DummyDies()
        {
            var d = new Dummy(1, 0); var death = d.Hit(Hurts(HitDoes.Deadly, 1, d.Life, Bones.Spine2, 2), 1);
            Check(death != null && death.Cause == HurtCause.Splitsaw && death.Killer == 2 && death.Life == 1000001, "at once");
            Check(d.Hit(Hurts(HitDoes.Deadly, 2, 1000001, Bones.Spine2), 1.1) == null && d.Die(HurtCause.Impact, 0, 2) == null, "only once");
            d = new Dummy(1, 0); for (var i = 1; i < 4; i++) { Check(d.Hit(Hurts(HitDoes.Hole, i, d.Life), 1) == null, "hole " + i); if (i == 1) d.Patch(); }
            death = d.Hit(Hurts(HitDoes.Hole, 4, d.Life, by: 3), 1); Check(death != null && death.Cause == HurtCause.Stinger && death.Killer == 3, "the fourth hole");
            d = new Dummy(1, 0); d.Hit(Hurts(HitDoes.Limb, 1, d.Life, by: 2), 0); d.Hit(Hurts(HitDoes.Limb, 2, d.Life, Bones.LeftKnee, 3), 5);
            Check(d.Step(8) == null, "two stumps, and 72 lost"); death = d.Step(20); Check(death != null && death.Killer == 2, "on whoever took the first");
            Check(new Dummy(1, 0).Hit(Hurts(HitDoes.Deadly, 1, 1000001).Copy(), 1) != null, "a hit that is new"); var old = Hurts(HitDoes.Deadly, 1, 1000001); old.Old = true; Check(new Dummy(1, 0).Hit(old, 1) == null, "one from before it joined");
        }

        static void DummyComesBack()
        {
            var d = new Dummy(2, 0); Check(!d.Back(100), "it lives"); d.Die(HurtCause.Impact, Killed.Nobody, 100); Check(!d.Back(107.9) && d.Dead, "not yet"); Check(d.Back(108) && !d.Back(109) && !d.Dead && d.Health == 100 && d.Life == 2000002, "back, once");
            var late = Hurts(HitDoes.Deadly, 1, 2000001); late.Victim = 2; Check(d.Hit(late, 108) == null, "it hit the last life"); Check(d.Step(500) == null && d.Health == 100, "whole again");
        }

        static void DummyClaims()
        {
            var d = new Dummy(1, 0); Check(d.Claim(Dummy.Words["arm"]) == null, "it can't know how a bone lies"); var number = 0;
            foreach (var word in Dummy.Words)
            {
                var bone = word.Value.Bone; d.Knows(bone, new P3(0, 0.1f, 0), false); d.Knows(bone, new P3(0, 0, 1), true);
                var claim = d.Claim(word.Value); claim.Visit = 7; claim.Number = (ushort)++number; claim.Victim = 0; claim.When = 10 + number * 2;
                var host = Crew(); Check(Ask(host, 1, HitClaim.From(claim.ToBytes())) == ShipCoop.Refusal.None, word.Key);
                if (word.Value.Does == HitDoes.Limb) { var at = new P3(claim.At.X, claim.At.Y, claim.At.Z); Check(Around(at.Length, 0.1f) && Around(new P3(claim.Way.X, claim.Way.Y, claim.Way.Z).Length, 1), "a plane 10 cm along the bone"); }
            }
            Check(Dummy.Limb(Bones.RightKnee).Bone == Bones.RightKnee, "a test names any limb");
        }

        static void DummyWarns()
        {
            var d = new Dummy(1, 0); var they = new Pose { Qw = 1 }; var mine = new Pose(); d.Float(ref mine, they, 0); they.Z = 30;
            d.Do(Dummy.Words["arm"], true, 1); var fired = new List<double>();
            for (var t = 1.0; t < 20; t += 0.04) { d.Float(ref mine, they, t); if (d.Fires(t)) fired.Add(t); }
            Check(fired.Count == 1 && fired[0] > 4.9 && fired[0] < 6.1, "once, a second after it has come for as long as it may: " + string.Join(", ", fired)); Check(d.Doing == null, "and the cutter is away again");
            d.Do(Dummy.Words["arm"], false, 100); Check(!d.Fires(100.9) && d.Fires(101.1) && d.Doing != null && d.Fired, "on the spot for a test");
            d.Do(Dummy.Words["arm"], false, 200); d.Stop(); Check(!d.Fires(202), "stop"); d.Do(Dummy.Words["arm"], false, 300); d.Die(HurtCause.Impact, 0, 300.5); Check(!d.Fires(302), "it died before that");
            d.Back(400); d.Hit(Hurts(HitDoes.Limb, 1, d.Life, Bones.RightElbow), 400); d.Do(Dummy.Words["arm"], false, 400); Check(!d.Fires(402), "without its tool arm");
        }

        // Its stinger heats them first, as a real one does, and for as long as the dial says.
        static void DummyHeats()
        {
            foreach (var burn in new[] { 1f, 2.5f })
            {
                Dials.List.Pretend(Dials.Cutters.Burn, burn);
                try
                {
                    var d = new Dummy(1, 0); d.Do(Dummy.Words["shoot"], false, 10); Check(!d.Heats(10.5, out _, out _), "it can't know how a bone lies"); d.Knows(Bones.LeftShoulder, new P3(0, 0.1f, 0), false); d.Knows(Bones.LeftShoulder, new P3(0, 0, 1), true);
                    Check(!d.Fires(10) && !d.Heats(10, out _, out _), "cold at first"); Check(!d.Fires(10 + burn / 2), "not yet"); Check(d.Heats(10 + burn / 2, out var share, out var at) && Around(share, 0.5f) && Around(at.Z, 0.06f), "half through: " + share);
                    var spot = new BodySpot { Player = 0, Bone = d.Doing.Bone, Share = share }; Check(BodySpot.Good(spot.Packed, at), "what a real PC would take"); Check(!d.Fires(9.98 + burn) && d.Fires(10.02 + burn), "through after " + burn + " s");
                    Check(d.Heats(10.1 + burn, out share, out _) && share == 0, "and then there is nothing to heat"); d.Fires(12 + burn); Check(!d.Heats(12 + burn, out _, out _), "the cutter is away");
                    d.Do(Dummy.Words["arm"], false, 20); Check(!d.Heats(20.5, out _, out _) && !d.Fires(20.9) && d.Fires(21.1), "a saw heats nothing");
                }
                finally { Dials.List.Pretend(Dials.Cutters.Burn, Dials.Cutters.Burn.Usual); }
            }
        }

        static void DummyDrifts()
        {
            var d = new Dummy(1, 0); var life = d.Life; d.Hit(Hurts(HitDoes.Hole, 1, life, Bones.Spine2), 1); Check(d.Loses > 0 && d.Health < Dummy.Whole, "it is hurt");
            d.Anew(2); Check(d.Life == life + 1 && d.Loses == 0 && d.Health == Dummy.Whole && !d.Dead, "whole again, and another life");
            var middle = new P3(10, 2, 5); Func<double, P3> at = since => Dummy.Drift(middle, new P3(2, 0, 0), 0.5f, since);
            Check(Around(at(0).X, 7.5f) && Around(at(Dummy.Waits).X, 7.5f), "it waits at the start: " + at(0).X); Check(Around(at(Dummy.Waits + 1).X, 8), "half a metre in a second: " + at(Dummy.Waits + 1).X);
            Check(Around(at(Dummy.Waits + 5).X, 10) && Around(at(Dummy.Waits + 60).X, 12.5f) && Around(at(60).Y, 2) && Around(at(60).Z, 5), "through the middle, and there it ends");
        }

        static void DummyFloats()
        {
            var d = new Dummy(1, 0); var they = new Pose { X = 10, Y = 2, Z = 5, Qw = 1 }; var mine = new Pose(); d.Float(ref mine, they, 0);
            Check(Around(mine.X, 10) && Around(mine.Y, 2) && Around(mine.Z, 8.5f), "3.5 m in front: " + mine.X + " " + mine.Y + " " + mine.Z);
            var looks = new Q4(mine.Qx, mine.Qy, mine.Qz, mine.Qw) * P3.Ahead; Check(looks.Z < -0.99f, "and faces them");
            var turn = Q4.About(P3.Up, 120); they.Qx = turn.X; they.Qy = turn.Y; they.Qz = turn.Z; they.Qw = turn.W; for (var t = 0.0; t < 3; t += 0.04) d.Float(ref mine, they, t); Check(Around(mine.Z, 8.5f), "it stays there while they turn");
            they.Z = -20; for (var t = 3.0; t < 30; t += 0.04) d.Float(ref mine, they, t); var off = new P3(mine.X - they.X, mine.Y - they.Y, mine.Z - they.Z); Check(Math.Abs(off.Length - 3.5f) < 0.3f, "it has followed: " + off.Length);
            d.Leave(); they.X = 500; d.Float(ref mine, they, 31); Check(Math.Abs(mine.X - 500) < 4, "right there in the next ship");
        }

        static void DummyInASession()
        {
            using (var other = new StandIn("join", "Test-1", "-", 0, "SHIPCOOP_HURTS=1"))
            using (var host = new Session(Make(true)))
            {
                var got = new List<Frame>(); Action look = () => { host.SendPose(Said(At(host.Time, 7))); while (host.TryReceive(out var f)) got.Add(f); };
                Func<Msg, int, Frame> next = (type, after) => { Frame found = null; Wait(() => { look(); found = got.Skip(after).FirstOrDefault(f => f.Type == type); return found != null; }, type.ToString(), 20); return found; };
                var alive = Alive.From(next(Msg.Alive, 0).Body); Check(alive.Life == 1000001 && alive.Visit == 1, "it says that it lives");
                foreach (var ahead in new[] { 0, 1 }) host.Send(Msg.Mark, new Mark { Visit = 1, On = true, At = new RopeEnd { Part = ulong.MaxValue, Point = ahead == 1 ? new Vec(0, 0, 1) : new Vec(0, 0.1f, 0), Normal = new Vec(19, Bones.LeftElbow, ahead) } }.ToBytes());
                host.Send(Msg.Chat, new Chat { Text = "Arm!" }.ToBytes()); var claim = HitClaim.From(next(Msg.HitClaim, 0).Body);
                Check(claim.Victim == 0 && claim.Does == HitDoes.Limb && claim.Bone == Bones.LeftElbow, "it cuts off their arm"); Check(got.Any(f => f.Type == Msg.Pose && ShipCoop.Posed.From(f.Body).Pose.Tool == Tool.Cutter), "with the cutter in its hand before that");

                var news = Hurts(HitDoes.Deadly, 1, alive.Life, Bones.Spine2); news.Visit = 1; var from = got.Count; host.Send(Msg.Wound, news.ToBytes());
                var death = Killed.From(next(Msg.Killed, from).Body); Check(death.Life == alive.Life && death.Cause == HurtCause.Splitsaw && death.Killer == 0 && death.Visit == 1, "it dies of a deadly cut");
                Thread.Sleep(300); look(); var quiet = got.Count(f => f.Type == Msg.Pose); for (var i = 0; i < 10; i++) { Thread.Sleep(50); look(); } Check(got.Count(f => f.Type == Msg.Pose) == quiet, "and sends no more positions");
                from = got.Count; alive = Alive.From(next(Msg.Alive, from).Body); Check(alive.Life == 1000002 && host.Time - alive.Since < 2, "back with a new life, and safe for a while"); next(Msg.Pose, from);
            }
        }
    }
}
