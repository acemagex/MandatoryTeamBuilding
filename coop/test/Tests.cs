// Tests the connection code without the game. Uses this PC's loopback address only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("messages")]
        static void MessageTests()
        {
            // C# lets two names have one number, and two branches that both take the next one merge without a conflict.
            Test("no two messages have the same number", () => { var twice = string.Join(", ", Enum.GetNames(typeof(Msg)).GroupBy(n => Enum.Parse(typeof(Msg), n)).Where(g => g.Count() > 1).Select(g => string.Join(" and ", g))); Check(twice == "", twice); });
            Test("pose round trip", PoseRoundTrip);
            Test("bad poses are refused", BadPoses);
            Test("breaking free takes 2 to 6 seconds", Struggling);
            Test("level round trip, bad references refused", Levels);
            Test("part lists compare", Parts);
            Test("a lying part count is refused", LyingCount);
            Test("oversized and unknown messages are refused", BadFrames);
            Test("a text can't claim to be longer than its message", LyingText);
            Test("texts read back as they were written", TextsReadBack);
            Test("only private addresses may connect", PrivateOnly);
        }

        [Group("connect")]
        static void ConnectTests()
        {
            Test("connect, talk both ways, say goodbye", Talk);
            Test("wrong code is refused", WrongCode);
            Test("different game version is refused", () => Mismatch(s => s.GameId = "other", "versions of the game"));
            Test("different mod version is refused", () => Mismatch(s => s.ModVersion = "9", "versions of the co-op mod"));
            Test("a different build of the same version is refused", () => Mismatch(s => s.ModBuild = "other", "builds of co-op mod"));
            Test("four players see each other", FourPlayers);
            Test("a fifth player is refused", FifthPlayer);
            Test("a free place is used again", FreePlace);
            Test("a reconnecting player takes back their place", TakeBack);
            Test("players with the same name each get one of their own, and have it again when they come back", OwnNames);
            Test("one bad player doesn't disturb the others", OneBadPlayer);
            Test("a bad message isn't blamed on who has that number now", OldNumber);
            Test("a stalled login doesn't hold up the others", StalledLogin);
            Test("a fake host is detected", FakeHost);
            Test("joining before the host starts works", JoinFirst);
            Test("reconnects after the connection drops", Reconnect);
            Test("garbage doesn't stop the host", Garbage);
            Test("a busy port is reported", BusyPort);
            Test("closing while waiting is quick", QuickClose);
            Test("a goodbye reaches a host whose PC is too busy to read it at once", LateBye);
            Test("whoever leaves doesn't wait for ever for a host that reads no more", ByeToNobody);
            Test("whoever hosts again right after leaving gets the port", HostAgain);
        }

        // A lot of traffic, so away from the ones that watch the clock.
        [Group("floods")]
        static void FloodTests()
        {
            Test("a flood of passed-on messages drops only its sender", () => Flood(Msg.Ropes, new Ropes { Visit = 1, From = new RopeEnd[64], To = new RopeEnd[64] }.ToBytes()));
            Test("a flood of questions the host answers drops only its sender", () => Flood(Msg.Together, new Together { Visit = 1, Part = 5 }.ToBytes()));
            Test("what a stalled connection held back still gets through", HeldBack);
            Test("a flood while the host loads isn't blamed on the others", FloodWhileLoading);
        }

        [Group("ending")]
        static void EndingTests()
        {
            Test("a host who ends the session says why, and nobody keeps trying", Ending);
        }

        [Group("ready")]
        static void ReadyUpTests()
        {
            Test("the countdown begins once everyone is ready, or when the host starts it", ReadyTests.Countdown);
            Test("once everyone is ready, a longer countdown drops to 3 s", ReadyTests.Soon);
            Test("the host is asked before starting without someone who is still on the end screen", ReadyTests.Asking);
            Test("and before starting without someone who is in a call", ReadyTests.Calls);
            Test("what the host chose goes together with the host being ready, whatever the others do", ReadyTests.Holding);
            Test("ready-up messages arrive whole, and bad ones are refused", ReadyTests.Messages);
            Test("the host's board arrives whole, and a bad one is refused", ReadyTests.Board);
            Test("a guest claims nothing while the host is in a career", ReadyTests.Claiming);
        }

        [Group("rough")]
        static void RoughTests()
        {
            Test("bad connection settings are read", RoughSettings);
            Test("lost in a row, a longer way out than back, and standing still", RoughLanes);
            Test("silence on a bad connection is noticed", RoughSilence);
            Test("a slow, lossy connection delivers everything in order", RoughTalk);
            Test("only movement may get lost", LooseOnly);
            Test("a goodbye still gets through a slow connection", RoughBye);
        }

        // These two take some seconds over a real connection, so each has a group of its own.
        [Group("loose")]
        static void LooseTests()
        {
            Test("nothing that may get lost stays behind here", AllLeave);
            Test("a lost position doesn't hold up the next ones", LooseTalk);
        }

        [Group("gaps")]
        static void GapTests()
        {
            Test("a short gap is survived", ShortGap);
            Test("a long gap is noticed, and reconnects", LongGap);
        }

        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static void Near(double a, double b, double by, string what) { Check(Math.Abs(a - b) <= by, what + ": " + a + " vs " + b); }
        static Push Turn(TurnJets jets, double down, double right, double left, bool leveling)
        {
            var push = Push.None;
            for (var i = 0; i < 60; i++) push = jets.Step(down, right, left, 1 / 120.0, leveling);
            return push;
        }

        static void Expect(Push got, Push want, string what) { if (got != want) throw new Exception(what + ": " + got + " instead of " + want); }

        static void Turns()
        {
            Expect(Turn(new TurnJets(), 60, 0, 0, false), Push.LookDown, "looking down");
            Expect(Turn(new TurnJets(), -60, 0, 0, false), Push.LookUp, "looking up");
            Expect(Turn(new TurnJets(), 0, 60, 0, false), Push.LookRight, "looking right");
            Expect(Turn(new TurnJets(), -50, -50, 0, false), Push.LookUp | Push.LookLeft, "looking up and left");
            Expect(Turn(new TurnJets(), 8, 8, 0, false), Push.None, "careful aiming");
            Expect(Turn(new TurnJets(), 0, 0, 90, false), Push.None, "rolling follows the keys");
            Expect(Turn(new TurnJets(), 0, 0, 60, true), Push.RollLeft, "leveling by rolling left");
            Expect(Turn(new TurnJets(), 0, 0, -6, true), Push.RollRight, "the slow end of leveling");
            var jets = new TurnJets();
            Turn(jets, 60, 0, 0, false);
            Expect(Turn(jets, 0, 0, 0, false), Push.None, "stopped looking");
        }
        static void Throws(Action action, string what)
        {
            try { action(); } catch (InvalidDataException) { return; } catch (EndOfStreamException) { return; }
            throw new Exception("Accepted: " + what);
        }

        static Pose At(double time, float x) { return new Pose { Visit = 1, Time = time, X = x, Qw = 1 }; }
        static Posed Said(Pose pose) { return new Posed { Pose = pose, Number = (ushort)Interlocked.Increment(ref sSaid) }; }
        static int sSaid;

        static void PoseRoundTrip()
        {
            var p = new Pose { Visit = 5, Time = 1.5, X = 1, Y = -2, Z = 3, Qx = 0.5f, Qy = 0.5f, Qz = -0.5f, Qw = 0.5f, Push = Push.Up | Push.RollRight | Push.Leveling, Tool = Tool.Cutter, Beam = Beam.Melting, Hit = new Vec(4, -5, 6), On = 78, OnAt = new Vec(4, -6, 6), Saw = true, SawTurn = -90, Rope = Rope.Hooked, Hook = new RopeEnd { Part = 77, Point = new Vec(1, 2, 3), Normal = new Vec(0, 1, 0) } };
            Check(Pose.From(p.ToBytes()).Equals(p), "changed");
            var said = new Posed { Pose = p, Number = 65000, Speed = new Vec(1, -2, 3), Spin = new Vec(0, 4, -5), Took = 65 };
            Check(ShipCoop.Posed.From(said.ToBytes()).Equals(said), "changed with its speeds");
            Check(BitConverter.ToInt32(said.ToBytes(), 0) == 5, "the ship isn't the first thing in it");
            p.Beam = Beam.None; p.On = 0; p.OnAt = new Vec();
            Check(Pose.From(p.ToBytes()).Equals(p), "changed without a beam");
            p.Victim = 3; Check(Pose.From(p.ToBytes()).Equals(p), "changed with somebody on the grapple"); p.Reels = true; Check(Pose.From(p.ToBytes()).Equals(p), "changed while they are reeled in");
            p.Victim = 0; Check(!Pose.From(p.ToBytes()).Reels, "reels in nobody");
        }

        static void BadPoses()
        {
            Throws(() => Pose.From(At(0, float.NaN).ToBytes()), "NaN");
            Throws(() => Pose.From(At(0, float.PositiveInfinity).ToBytes()), "infinity");
            Throws(() => Pose.From(At(double.NaN, 0).ToBytes()), "NaN time");
            Throws(() => Pose.From(new Pose().ToBytes()), "zero rotation");
            Throws(() => Pose.From(new Pose { Qw = 1, Push = (Push)16384 }.ToBytes()), "unknown push");
            Turns();
            Throws(() => Pose.From(new Pose { Qw = 1, Tool = (Tool)5 }.ToBytes()), "unknown tool");
            Throws(() => Pose.From(new Pose { Qw = 1, Beam = (Beam)5 }.ToBytes()), "unknown beam");
            Throws(() => Pose.From(new Pose { Qw = 1, Hit = new Vec(float.NaN, 0, 0) }.ToBytes()), "beam to nowhere");
            Throws(() => Pose.From(new Pose { Qw = 1, SawTurn = float.NaN }.ToBytes()), "NaN turn");
            Throws(() => Pose.From(new Pose { Qw = 1, SawTurn = 1000 }.ToBytes()), "turned too far");
            var flash = CutFlash.From(new CutFlash { Visit = 3, Seconds = 0.5f, FromA = new Vec(1, 2, 3), ToB = new Vec(4, 5, 6) }.ToBytes());
            Check(flash.Visit == 3 && flash.Seconds == 0.5f && flash.FromA.Y == 2 && flash.ToB.Z == 6, "cut flash");
            Throws(() => Pose.From(new Pose { Qw = 1, Rope = (Rope)3 }.ToBytes()), "unknown rope");
            Throws(() => Pose.From(new Pose { Qw = 1, Rope = Rope.Hooked, Hook = new RopeEnd { Point = new Vec(0, float.NaN, 0) } }.ToBytes()), "hooked to nowhere");
            var tied = new Ropes { Visit = 4, From = new[] { new RopeEnd { Part = 5, Point = new Vec(1, 0, 0) } }, To = new[] { new RopeEnd { Part = 6, Normal = new Vec(0, 0, 1) } } };
            Check(Ropes.Read(tied.ToBytes()).Like(tied) && !new Ropes { Visit = 4 }.Like(tied) && !tied.Like(null), "tethers");
            var said = new Sound { Visit = 4, Kind = Sounds.Say, Id = 77, Keys = new[] { "character", "event" }, Values = new[] { "weaver", "narr" } };
            var heard = Sound.From(said.ToBytes());
            Check(heard.Line == "character=weaver, event=narr" && heard.Id == 77 && heard.Kind == Sounds.Say, "a spoken line");
            Throws(() => Sound.From(new Sound { Kind = Sounds.Say }.ToBytes()), "nothing said");
            Throws(() => Sound.From(new Sound { Kind = (Sounds)9 }.ToBytes()), "unknown sound");
            Throws(() => Sound.From(new Sound { Kind = Sounds.Say, Keys = new[] { new string((char)97, 121) }, Values = new[] { "" } }.ToBytes()), "too long a word");
            Throws(() => Ropes.Read(new Ropes { From = new RopeEnd[65], To = new RopeEnd[65] }.ToBytes()), "too many tethers");
            var blast = Blast.From(new Blast { Visit = 4, Effect = new[] { 1, -2, 3, 4 }, At = new Vec(1, 2, 3), Size = new Vec(5, 5, 5), Push = 300, Reach = 12, Hurt = -20, HurtReach = 2, HurtKind = new[] { 7, 8, -9, 10 } }.ToBytes());
            Check(blast.Visit == 4 && blast.Effect[1] == -2 && blast.At.Z == 3 && blast.Size.X == 5 && blast.Push == 300 && blast.Reach == 12 && blast.Hurt == -20 && blast.HurtReach == 2 && blast.HurtKind[2] == -9, "blast");
            Throws(() => Blast.From(new Blast { Effect = new int[4], Hurt = float.NaN }.ToBytes()), "NaN explosion damage");
            Throws(() => Blast.From(new Blast { Effect = new int[4], HurtReach = -1 }.ToBytes()), "explosion damage reaching less than nothing");
            Throws(() => Blast.From(new Blast { Effect = new int[4], Push = float.NaN }.ToBytes()), "NaN push");
            Throws(() => Blast.From(new Blast { Effect = new int[4], Reach = float.PositiveInfinity }.ToBytes()), "endless reach");
            Check(Pose.From(new Pose { Qw = 1, Victim = 4 }.ToBytes()).Victim == 4, "victim");
            Throws(() => Pose.From(new Pose { Qw = 1, Victim = 5 }.ToBytes()), "no such victim");
            Check(Pose.From(new Pose { Qw = 1, Strain = 100 }.ToBytes()).Strain == 100, "strain");
            Throws(() => Pose.From(new Pose { Qw = 1, Strain = 101 }.ToBytes()), "too much strain");
            var mark = Mark.From(new Mark { Visit = 6, On = true, At = new RopeEnd { Part = 9, Point = new Vec(1, 2, 3) } }.ToBytes());
            Check(mark.Visit == 6 && mark.On && mark.At.Part == 9 && mark.At.Point.Z == 3, "ping");
            Throws(() => Mark.From(new Mark { At = new RopeEnd { Point = new Vec(float.NaN, 0, 0) } }.ToBytes()), "ping nowhere");
            Check(Freed.From(new Freed { Visit = 2, Holders = 5 }.ToBytes()).Holders == 5, "freed");
            Throws(() => Freed.From(new Freed { Holders = 0 }.ToBytes()), "freed from nobody");
            Throws(() => Freed.From(new Freed { Holders = 16 }.ToBytes()), "freed from a fifth player");
            Check(Launch.SpeedAt(10, 1) == 10 && Launch.SpeedAt(10, 0) == 5 && Launch.SpeedAt(10, 0.5f) == 7.5f && Launch.SpeedAt(10, 3) == 10 && Launch.SpeedAt(10, float.NaN) == 5 && Launch.SpeedAt(0, 1) == 0, "a charged push is faster than a tap");
            Check(Launch.Limited(25, 10) == 10 && Launch.Limited(4, 10) == 4, "no push beats the host's limit");
            // At the usual strength a tether pulls just as it did before the slider: 6 m/s2, up to 8 m/s, easing off near the end.
            foreach (var far in new[] { 0f, 1.4f, 1.6f, 3f, 7f, 40f })
                foreach (var going in new[] { -5f, 0f, 3f, 7.99f, 9f })
                {
                    var missing = Math.Min(8f, (far - 1.5f) * 1.5f) - going;
                    Check(Leash.PullAt(far, going, 1, 0.02f) == (far <= 1.5f || missing <= 0 ? 0 : Math.Min(missing / 0.02f, 6f)), "the usual pull at " + far + " m, " + going + " m/s");
                    Check(Leash.PullAt(far, going, 0, 0.02f) == 0, "no pull at 0%");
                }
            Check(Leash.PullAt(40, 0, 2, 0.02f) == 12 && Leash.PullAt(40, 0, 0.5f, 0.02f) == 3 && Leash.PullAt(40, 4.5f, 0.5f, 0.02f) == 0 && Leash.PullAt(40, 15, 2, 0.02f) == 12, "stronger and weaker pulls");
            var leash = Leash.From(new Leash { Visit = 4, Owner = 1, Victim = 2, Anchor = new RopeEnd { Part = 77, Point = new Vec(1, 2, 3) }, On = true, Number = 60000 }.ToBytes());
            Check(leash.Owner == 1 && leash.Victim == 2 && leash.OtherPlayer == Leash.NoPlayer && leash.Anchor.Part == 77 && leash.Anchor.Point.Z == 3 && leash.On && !leash.Broke && leash.Number == 60000, "tether");
            Check(Leash.Newer(2, 1) && !Leash.Newer(1, 1) && !Leash.Newer(1, 2) && Leash.Newer(3, 65000) && !Leash.Newer(65000, 3), "which tether is the newer one");
            Check(Leash.From(new Leash { Owner = 0, Victim = 1, OtherPlayer = 2, Broke = true }.ToBytes()).OtherPlayer == 2, "tether between players");
            Throws(() => Leash.From(new Leash { Owner = 0, Victim = 1, OtherPlayer = 1 }.ToBytes()), "a player tethered to themself");
            Throws(() => Leash.From(new Leash { Owner = 0, Victim = 9 }.ToBytes()), "a tether on a ninth player");
            Throws(() => Leash.From(new Leash { Owner = 0, Victim = 1, On = true, Broke = true }.ToBytes()), "a tether both on and broken");
            Throws(() => Leash.From(new Leash { Owner = 0, Victim = 1, Anchor = new RopeEnd { Point = new Vec(float.NaN, 0, 0) } }.ToBytes()), "a tether to nowhere");
            Check(Chat.From(new Chat { Text = " hi <b>there</b> " }.ToBytes()).Text == "hi bthere/b", "chat cleaned");
            Check(Chat.From(new Chat { Text = new string('x', 500) }.ToBytes()).Text.Length == Chat.Longest, "chat cut short");
            Throws(() => Chat.From(new Chat { Text = "  " }.ToBytes()), "empty chat");
            var thrown = Launch.From(new Launch { Visit = 2, Victim = 1, Way = new Vec(0, 0.6f, 0.8f), Speed = 12, Push = true, Name = 65 }.ToBytes());
            Check(thrown.Victim == 1 && thrown.Way.Y == 0.6f && thrown.Speed == 12 && thrown.Push && thrown.Name == 65, "launch");
            Throws(() => Launch.From(new Launch { Victim = 1, Way = new Vec(0, 0, 3), Speed = 12 }.ToBytes()), "launch with no clear way");
            Throws(() => Launch.From(new Launch { Victim = 1, Way = new Vec(0, 0, 1), Speed = 500 }.ToBytes()), "launch too fast");
            Throws(() => Launch.From(new Launch { Victim = 1, Way = new Vec(0, 0, 1), Speed = float.NaN }.ToBytes()), "launch at no speed at all");
            Throws(() => Launch.From(new Launch { Victim = 4, Way = new Vec(0, 0, 1), Speed = 1 }.ToBytes()), "launch of a fifth player");
            Throws(() => Checks.From(new Checks { Done = 3, Bad = 2 }.ToBytes()), "done and a problem at once");
            Throws(() => CutFlash.From(new CutFlash { Seconds = 0 }.ToBytes()), "no time");
            Throws(() => CutFlash.From(new CutFlash { Seconds = float.NaN }.ToBytes()), "NaN seconds");
            Throws(() => Pose.From(new byte[3]), "short");
            Throws(() => ShipCoop.Posed.From(new byte[ShipCoop.Posed.More + 3]), "short, with its speeds");
            Throws(() => ShipCoop.Posed.From(Said(At(0, 0)).ToBytes().Concat(new byte[1]).ToArray()), "long, with its speeds");
            Throws(() => Pose.From(At(0, 0).ToBytes().Concat(new byte[1]).ToArray()), "long");
        }

        // Seconds until free at this many taps each second, or 0 if never within a minute.
        static double Escape(double taps)
        {
            var s = new Struggle(); var next = 0.0;
            for (var t = 0.0; t < 60; t += 1 / 60.0) { if (taps > 0 && t >= next) { s.Tap(); next += 1 / taps; } if (s.Step(1 / 60.0)) return t; }
            return 0;
        }

        static void Struggling()
        {
            Check(Escape(0) == 0 && Escape(1) == 0, "free without trying");
            var last = 99.0;
            foreach (var taps in new[] { 2.5, 3, 4, 5, 6, 7, 8 }) { var t = Escape(taps); Check(t >= 2 && t <= 7 && t <= last + 0.1, taps + " taps per second took " + t); last = t; }
            Check(Escape(2.5) > 5, "the slowest: " + Escape(2.5));
            Check(Escape(8) < 3 && Escape(30) >= 2, "the fastest: " + Escape(8));
            var s = new Struggle();
            for (var i = 0; i < 5; i++) s.Tap();
            for (var i = 0; i < 60; i++) s.Step(1 / 60.0);
            var high = s.Progress;
            for (var i = 0; i < 120; i++) s.Step(1 / 60.0);
            Check(high > 0.1 && s.Progress < high - 0.05, "it does not drain");
            s.Reset();
            Check(s.Progress == 0 && s.Taps == 0, "reset");
            // Thrusting up when it starts, and holding on: no tap. Then each press is one, however long it is held.
            for (var i = 0; i < 30; i++) s.Key(true);
            Check(s.Taps == 0, "the key was already down");
            for (var i = 0; i < 30; i++) s.Key(i % 10 >= 5);
            Check(s.Taps == 3, "three presses were " + s.Taps + " taps");
            s.Reset(); s.Key(true);
            Check(s.Taps == 0, "still down from before");
        }

        static void Levels()
        {
            var level = new LevelInfo { Visit = 3, Ship = new string('a', 32), Title = "Ship <b>", HabStart = true, Layout = new byte[] { 1, 2, 3 } };
            var back = LevelInfo.From(level.ToBytes());
            Check(back.Visit == 3 && back.Ship == level.Ship && back.HabStart && back.Title == "Ship b" && back.Layout.SequenceEqual(level.Layout), "changed");
            level.Ship = "..\\evil";
            Throws(() => LevelInfo.From(level.ToBytes()), "path as ship");
        }

        static Part P(ulong id, float x) { return new Part { Id = id, X = x }; }

        static void Parts()
        {
            var a = new ShipParts { Visit = 1, Parts = new[] { P(1, 1), P(2, 2), P(3, 3) } };
            var b = ShipParts.From(new ShipParts { Visit = 1, Parts = new[] { P(3, 3), P(2, 2.001f), P(1, 1) } }.ToBytes());
            Check(ShipResult.Compare(a, b).Match, "order shouldn't matter");
            b.Parts = new[] { P(1, 1), P(2, 2.5f), P(4, 4), P(5, 5) };
            var r = ShipResult.From(ShipResult.Compare(a, b).ToBytes());
            Check(!r.Match && r.Same == 1 && r.Moved == 1 && r.OnlyHost == 1 && r.OnlyJoin == 2 && r.Worst == 0.5f, r.ToString());
            b.Parts = new[] { P(1, 1), P(2, float.NaN), P(3, 3) };
            Check(!ShipResult.Compare(a, b).Match, "NaN position matched");
            Check(!ShipResult.Compare(new ShipParts(), new ShipParts()).Match, "empty ships aren't a match");
        }

        static void LyingCount()
        {
            var bytes = new ShipParts { Parts = new Part[2] }.ToBytes();
            BitConverter.GetBytes(int.MaxValue).CopyTo(bytes, 4);
            Throws(() => ShipParts.From(bytes), "huge count");
        }
        static void BadFrames()
        {
            Throws(() => Wire.Read(new MemoryStream(Wire.Pack(Msg.Pose, new byte[2000])), 1024), "too long");
            Throws(() => Wire.Read(new MemoryStream(new byte[] { 255, 255, 255, 255, 1 }), 1024), "negative length");
            Throws(() => Wire.Read(new MemoryStream(Wire.Pack(Msg.Connected, null)), 1024), "local message from outside");
        }

        // Four bytes of length that claim 200 million letters, with only a few behind them.
        static readonly byte[] sLie = { 0x80, 0x84, 0xAF, 0x5F, 65, 65, 65 };

        // Refused by our own check, not because the reading ran out of bytes after making room for the text.
        static void Refuses(Action action, string what)
        {
            try { action(); } catch (InvalidDataException) { return; }
            throw new Exception("Accepted: " + what);
        }

        static void LyingText()
        {
            var hello = Wire.Write(w => { w.Write(Wire.Protocol); w.Write(sLie); });
            var sound = Wire.Write(w => { w.Write(1); w.Write((byte)Sounds.Say); w.Write(3u); w.Write((byte)1); w.Write(sLie); });
            var stickers = Wire.Write(w => { w.Write((byte)1); w.Write(sLie); });
            var level = Wire.Write(w => { w.Write(1); w.Write(false); w.Write(false); w.Write(sLie); });
            Refuses(() => Hello.From(hello), "a lying hello");
            Refuses(() => Chat.From(sLie), "a lying chat");
            Refuses(() => Sound.From(sound), "a lying sound");
            Refuses(() => Stickers.From(stickers), "lying stickers");
            Refuses(() => LevelInfo.From(level), "a lying level");
            Refuses(() => Wire.Parse(new byte[] { 255, 255, 255, 255, 15, 65 }, r => r.ReadString()), "a negative length");
            Refuses(() => Wire.Parse(new byte[] { 255, 255, 255, 255, 255, 255 }, r => r.ReadString()), "a length without an end");
            Refuses(() => Wire.Parse(new byte[] { 1, 2 }, r => r.ReadInt32()), "a message that is cut short");
            Refuses(() => Chat.From(Wire.Write(w => w.Write(new string('a', 100000)))), "a chat much longer than allowed");
        }

        static void TextsReadBack()
        {
            var texts = new[] { "", "a", "Zo\u00eb \u6f22\u5b57 \ud83d\ude80", new string('x', 127), new string('x', 128), new string('\u00e9', 40000) };
            var body = Wire.Write(w => { foreach (var text in texts) w.Write(text); });
            Wire.Parse(body, r => { foreach (var text in texts) Check(r.ReadString() == text, "a text of " + text.Length); return 0; });
            var longest = new string('\u6f22', Chat.Longest);
            Check(Chat.From(new Chat { Text = longest }.ToBytes()).Text == longest, "the longest chat");
        }

        static void PrivateOnly()
        {
            foreach (var a in new[] { "127.0.0.1", "10.1.2.3", "172.16.0.1", "172.31.0.1", "192.168.1.5", "169.254.1.1", "100.64.0.1" })
                Check(Session.IsPrivate(IPAddress.Parse(a)), a + " refused");
            foreach (var a in new[] { "8.8.8.8", "172.32.0.1", "192.169.0.1", "100.128.0.1", "2001:4860::1" })
                Check(!Session.IsPrivate(IPAddress.Parse(a)), a + " allowed");
        }

        // ---- Real connections

        static Settings Make(bool host)
        {
            return new Settings { Host = host, Address = "127.0.0.1", Port = sPort, Code = host ? "ABCD-2345" : "abcd2345", Name = host ? "Host" : "Laptop", ModVersion = "1", ModBuild = "b", GameId = "g" };
        }

        static void Wait(Func<bool> until, string what, double seconds = 8)
        {
            var end = Session.Now + seconds;
            while (!until()) { Check(Session.Now < end, "Timed out: " + what); Thread.Sleep(5); }
        }

        static Frame Next(Session s, Msg type)
        {
            Frame found = null;
            Wait(() => { Frame f; while (found == null && s.TryReceive(out f)) if (f.Type == type) found = f; return found != null; }, "waiting for " + type);
            return found;
        }

        static void Talk()
        {
            using (var host = new Session(Make(true)))
            using (var join = new Session(Make(false)))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                Check(host.Others().Single().Name == "Laptop" && join.Others().Single().Name == "Host" && join.Me == 1, "names");
                host.Send(Msg.Level, new LevelInfo { Visit = 9, Ship = new string('b', 32) }.ToBytes());
                Check(LevelInfo.From(Next(join, Msg.Level).Body).Visit == 9, "level");
                host.Send(Msg.ShipParts, new ShipParts { Visit = 9, Parts = new Part[20000] }.ToBytes());
                Check(ShipParts.From(Next(join, Msg.ShipParts).Body).Parts.Length == 20000, "parts");
                join.SendPose(Said(At(1, 5)));
                Check(ShipCoop.Posed.From(Next(host, Msg.Pose).Body).Pose.X == 5, "pose");
                join.Leave(Goodbye);
                Check(Next(host, Msg.Disconnected).Text == "left", "reason");
            }
        }

        const double Goodbye = 8;   // seconds, as Wait has them: a busy PC may read it late, and these tests are about what the others are told

        static Session JoinAs(string name) { var s = Make(false); s.Name = name; return new Session(s); }

        static Frame NextFrom(Session s, Msg type, int from)
        {
            Frame f;
            do f = Next(s, type); while (f.From != from);
            return f;
        }

        static string Names(Session s) { return string.Join(",", s.Others().Select(p => p.Id + p.Name)); }

        static void FourPlayers()
        {
            using (var host = new Session(Make(true)))
            using (var a = JoinAs("A"))
            {
                Next(a, Msg.Connected);
                using (var b = JoinAs("B"))
                {
                    Next(b, Msg.Connected);
                    using (var c = JoinAs("C"))
                    {
                        Next(c, Msg.Connected);
                        Wait(() => Names(host) == "1A,2B,3C" && Names(a) == "0Host,2B,3C" && Names(b) == "0Host,1A,3C" && Names(c) == "0Host,1A,2B", "everyone's names");
                        a.SendPose(Said(At(1, 11))); b.SendPose(Said(At(1, 22))); c.SendPose(Said(At(1, 33))); host.SendPose(Said(At(1, 44)));
                        var all = new[] { host, a, b, c };
                        foreach (var s in all)
                        {
                            var want = new Dictionary<int, float> { { 0, 44 }, { 1, 11 }, { 2, 22 }, { 3, 33 } };
                            want.Remove(s.Me);
                            Wait(() =>
                            {
                                Frame f;
                                while (s.TryReceive(out f))
                                    if (f.Type == Msg.Pose) { Check(want.ContainsKey(f.From) && ShipCoop.Posed.From(f.Body).Pose.X == want[f.From], "position from the wrong player"); want.Remove(f.From); }
                                return want.Count == 0;
                            }, "positions for player " + s.Me);
                        }
                        // A cut by one player is seen by all the others, and not by themselves.
                        b.Send(Msg.Flash, new CutFlash { Visit = 1, Seconds = 0.2f }.ToBytes());
                        foreach (var s in new[] { host, a, c }) Check(Next(s, Msg.Flash).From == 2, "flash from the wrong player");
            b.Send(Msg.Mark, new Mark { Visit = 1 }.ToBytes());
            foreach (var s in new[] { host, a, c }) Check(Next(s, Msg.Mark).From == 2, "ping from the wrong player");
            b.Send(Msg.Freed, new Freed { Visit = 1, Holders = 1 }.ToBytes());
            foreach (var s in new[] { host, a, c }) Check(Next(s, Msg.Freed).From == 2, "escape of the wrong player");
            b.Send(Msg.Checks, new Checks { Done = 5, Bad = 2 }.ToBytes());
            foreach (var s in new[] { host, a, c }) { var f = Next(s, Msg.Checks); Check(f.From == 2 && Checks.From(f.Body).Done == 5, "a checklist from the wrong player"); }
            b.Send(Msg.Stickers, new Stickers { Worn = { { "place", "sticker" } } }.ToBytes());
            foreach (var s in new[] { host, a, c }) { var f = Next(s, Msg.Stickers); Check(f.From == 2 && Stickers.From(f.Body).Worn["place"] == "sticker", "stickers from the wrong player"); }
            host.Send(Msg.Stickers, new Stickers().ToBytes());
            foreach (var s in new[] { a, b, c }) { var f = Next(s, Msg.Stickers); Check(f.From == 0 && Stickers.From(f.Body).Worn.Count == 0, "the host's stickers"); }
            b.Send(Msg.Ropes, new Ropes { Visit = 1 }.ToBytes());
            foreach (var s in new[] { host, a, c }) Check(Next(s, Msg.Ropes).From == 2, "tethers from the wrong player");
            b.Send(Msg.Sound, new Sound { Visit = 1, Kind = Sounds.Say, Id = 3, Keys = new[] { "event" }, Values = new[] { "x" } }.ToBytes());
            foreach (var s in new[] { host, a, c }) { var f = Next(s, Msg.Sound); Check(f.From == 2 && Sound.From(f.Body).Id == 3, "a sound from the wrong player"); }
                        host.Send(Msg.Burn, new Burning { Visit = 1, Part = 5, Amount = 1, Max = 2 }.ToBytes());
                        foreach (var s in new[] { a, b, c }) Check(Burning.From(Next(s, Msg.Burn).Body).Part == 5, "glow from the host");
                        host.SendTo(2, Msg.LeftBay, null);
                        host.Send(Msg.Level, new LevelInfo { Visit = 7, Ship = new string('b', 32) }.ToBytes());
                        Next(b, Msg.LeftBay);
                        Next(b, Msg.Level);
                        foreach (var s in new[] { a, c })
                        {
                            Frame f = null;
                            Wait(() => s.TryReceive(out f) && f.Type != Msg.Connected, "a message");
                            Check(f.Type == Msg.Level, "got a message meant for someone else");
                        }
                        c.Leave(Goodbye);
                    }
                    Check(NextFrom(a, Msg.Disconnected, 3).Text == "left", "reason passed on");
                    Wait(() => Names(b) == "0Host,1A" && Names(host) == "1A,2B", "C gone");
                }
            }
        }

        static void FifthPlayer()
        {
            using (var host = new Session(Make(true)))
            using (var a = JoinAs("A")) using (var b = JoinAs("B")) using (var c = JoinAs("C"))
            {
                Wait(() => host.Others().Length == 3, "three joined");
                using (var d = JoinAs("D")) { Wait(() => d.State == Link.Failed, "refusal"); Check(d.Status.Contains("full"), d.Status); }
                Check(a.State == Link.Connected && b.State == Link.Connected && c.State == Link.Connected, "others were disturbed");
            }
        }

        static void FreePlace()
        {
            using (var host = new Session(Make(true)))
            using (var a = JoinAs("A"))
            {
                Next(a, Msg.Connected);
                using (var b = JoinAs("B"))
                {
                    Next(b, Msg.Connected);
                    a.Dispose();
                    Wait(() => Names(host) == "2B", "A gone");
                    using (var c = JoinAs("C")) { Next(c, Msg.Connected); Wait(() => c.Me == 1 && Names(b) == "0Host,1C", "C in A's place"); }
                }
            }
        }

        // Logs in by hand, then leaves everything else to the test.
        static TcpClient RawLogin(string name, byte[] key)
        {
            var client = new TcpClient("127.0.0.1", sPort);
            var s = client.GetStream();
            s.ReadTimeout = 5000;
            var nonce = Wire.Read(s, 1024).Body;
            var hello = new Hello { Protocol = Wire.Protocol, ModVersion = "1", ModBuild = "b", GameId = "g", Name = name, Key = key, Nonce = new byte[16] };
            hello.Proof = Login.Proof("ABCD2345", "join", nonce, hello.Nonce, name);
            var b = Wire.Pack(Msg.Hello, hello.ToBytes());
            s.Write(b, 0, b.Length);
            Check(Wire.Read(s, 1024).Type == Msg.Welcome, "not welcomed");
            return client;
        }

        static void TakeBack()
        {
            using (var host = new Session(Make(true)))
            {
                Wait(() => host.Status.StartsWith("Waiting"), "listening");
                var key = Login.Random(16);
                using (RawLogin("A", key)) using (RawLogin("B", Login.Random(16))) using (RawLogin("C", Login.Random(16)))
                {
                    Wait(() => Names(host) == "1A,2B,3C", "full");
                    using (RawLogin("A2", key))   // the old connection is still open, as after a network dropout
                    {
                        Wait(() => Names(host) == "1A2,2B,3C", "replaced");
                        Check(Next(host, Msg.Disconnected).Text == "reconnected", "reason");
                        Thread.Sleep(300);
                        Check(Names(host) == "1A2,2B,3C", "the old connection removed the new one");
                    }
                }
            }
        }

        static void OwnNames()
        {
            byte[] hosts = Login.Random(16), ann = Login.Random(16), bo = Login.Random(16); var given = new PlayerNames();
            Func<byte[], Session> join = key => { var s = Make(false); s.Name = "Host"; s.Key = key; return new Session(s); };
            var make = Make(true); make.Key = hosts; make.Names = given;
            using (var host = new Session(make))
            {
                using (var a = join(ann))
                {
                    Next(a, Msg.Connected);
                    using (var b = join(bo))
                    {
                        Next(b, Msg.Connected);
                        Wait(() => Names(host) == "1Host 2,2Host 3" && Names(a) == "0Host,2Host 3" && Names(b) == "0Host,1Host 2", "names of their own");
                        Check(host.MyName == "Host" && a.MyName == "Host 2" && b.MyName == "Host 3", "they don't know it themselves: " + a.MyName + ", " + b.MyName);
                    }
                }
                Wait(() => host.Others().Length == 0, "both gone");
                using (var b = join(bo)) { Next(b, Msg.Connected); Check(b.Me == 1 && b.MyName == "Host 3", "somebody who comes back is taken for another one: " + b.MyName); }
            }
            // The host stops and begins again, with the same ship and the same shift.
            var again = Make(true); again.Key = hosts; again.Names = given;
            using (var host = new Session(again))
            using (var a = join(ann)) { Next(a, Msg.Connected); Check(host.MyName == "Host" && a.MyName == "Host 2", "in the host's next session: " + a.MyName); }
        }

        static void OneBadPlayer()
        {
            using (var host = new Session(Make(true)))
            using (var a = JoinAs("A"))
            {
                Next(a, Msg.Connected);
                var bad = new[]
                {
                    Wire.Pack(Msg.Relayed, new byte[] { 1, (byte)Msg.Pose }), Wire.Pack(Msg.Level, null), Wire.Pack(Msg.PlayerLeft, new byte[] { 1, 0 }),
                    Wire.Pack(Msg.Pose, Said(At(1, float.NaN)).ToBytes()), Wire.Pack(Msg.Ping, null)
                };
                foreach (var message in bad)
                    using (var client = RawLogin("Bad", Login.Random(16)))
                    {
                        Wait(() => host.Others().Length == 2, "bad player in");
                        client.GetStream().Write(message, 0, message.Length);
                        Check(NextFrom(host, Msg.Disconnected, 2).Text.Contains("unexpected"), "reason");
                    }
                using (var client = RawLogin("Kicked", Login.Random(16)))
                {
                    Wait(() => host.Others().Length == 2, "in");
                    var odd = Wire.Pack(Msg.Died, new byte[] { 1 }); client.GetStream().Write(odd, 0, odd.Length);
                    host.Kick(Next(host, Msg.Died), "kicked");
                    Check(NextFrom(host, Msg.Disconnected, 2).Text == "kicked", "kick reason");
                }
                Check(a.State == Link.Connected, "A was dropped");
                a.SendPose(Said(At(1, 5)));
                Check(ShipCoop.Posed.From(Next(host, Msg.Pose).Body).Pose.X == 5, "A still works");
            }
        }

        static void Send(TcpClient client, Msg type, byte[] body, int times)
        {
            var one = Wire.Pack(type, body);
            var many = new byte[one.Length * 500];
            for (var i = 0; i < 500; i++) one.CopyTo(many, i * one.Length);
            try { for (var i = 0; i < times; i += 500) client.GetStream().Write(many, 0, many.Length); }
            catch (IOException) { }   // dropped meanwhile
        }

        // A guest that reads slowly must not pay for what another one sends.
        static void Flood(Msg type, byte[] body)
        {
            using (var host = new Session(Make(true)))
            {
                Wait(() => host.Status.StartsWith("Waiting"), "listening");
                using (var slow = RawLogin("Slow", Login.Random(16)))   // never reads
                using (var bad = RawLogin("Bad", Login.Random(16)))
                {
                    Wait(() => Names(host) == "1Slow,2Bad", "both in");
                    var gone = new List<Frame>();
                    Action read = () => { Frame f; while (host.TryReceive(out f)) if (f.Type == Msg.Disconnected) gone.Add(f); };
                    var sender = new Thread(() => Send(bad, type, body, 150000)) { IsBackground = true };
                    sender.Start();
                    Wait(() => { read(); return gone.Count > 0; }, "someone dropped", 20);
                    Check(gone[0].From == 2 && gone[0].Text.Contains("Too many"), "dropped player " + gone[0].From + ": " + gone[0].Text);
                    Thread.Sleep(300); read();
                    Check(gone.Count == 1 && Names(host) == "1Slow", "the other one went too");
                }
            }
        }

        static void OldNumber()
        {
            using (var host = new Session(Make(true)))
            {
                Wait(() => host.Status.StartsWith("Waiting"), "listening");
                using (var first = RawLogin("First", Login.Random(16)))
                {
                    Wait(() => Names(host) == "1First", "in");
                    var b = Wire.Pack(Msg.Died, new byte[] { 1 }); first.GetStream().Write(b, 0, b.Length);
                    // Nobody reads the host's pings here, so Windows resets the connection when it closes, and the host loses what it hasn't read yet. A fixed 200 ms was too short once, on a busy PC.
                    Wait(() => host.Others().Single().Waiting > 0, "the message with the host");
                }
                Wait(() => Names(host) == "", "gone");
                using (RawLogin("Second", Login.Random(16)))
                {
                    Wait(() => Names(host) == "1Second", "the number taken again");
                    host.Kick(Next(host, Msg.Died), "bad");
                    Thread.Sleep(300);
                    Check(Names(host) == "1Second", "the wrong player was dropped");
                }
            }
        }

        // Ten seconds of busy play at once, the longest a connection may stall.
        static void HeldBack()
        {
            using (var host = new Session(Make(true)))
            using (var a = JoinAs("A"))
            using (var b = JoinAs("B"))
            {
                Wait(() => a.Others().Length == 2 && b.Others().Length == 2, "all in");
                for (var i = 0; i < 1000; i++) a.Send(Msg.Flash, new CutFlash { Visit = i, Seconds = 0.2f }.ToBytes());
                for (var i = 0; i < 1000; i++) Check(CutFlash.From(Next(b, Msg.Flash).Body).Visit == i, "message " + i + " missing or out of order");
                Check(a.State == Link.Connected && host.Others().Length == 2, "someone was dropped");
            }
        }

        // The host's game takes nothing in while it loads.
        static void FloodWhileLoading()
        {
            using (var host = new Session(Make(true)))
            using (var a = JoinAs("A"))
            {
                Next(a, Msg.Connected);
                using (var bad = RawLogin("Bad", Login.Random(16)))
                {
                    Wait(() => host.Others().Length == 2, "in");
                    var died = new Died { Visit = 1, Times = 1 }.ToBytes();
                    Send(bad, Msg.Died, died, 5000);
                    Thread.Sleep(500);
                    for (var i = 0; i < 100; i++) a.Send(Msg.Died, died);
                    Thread.Sleep(500);
                    Check(host.Others().Any(p => p.Name == "A"), "A was dropped for what the other one sent");
                    Send(bad, Msg.Died, died, 1000);
                    Wait(() => Names(host) == "1A", "the sender dropped");
                }
                var from = 0; Frame f;
                while (host.TryReceive(out f)) if (f.Type == Msg.Died && f.From == 1) from++;
                Check(from == 100, "only " + from + " of A's messages arrived");
                for (var i = 0; i < 6000; i++) { a.Send(Msg.Died, new Died { Visit = 1, Times = 1 }.ToBytes()); if (i % 1000 == 999) for (var n = 0; n < 1000; n++) Next(host, Msg.Died); }
                Check(a.State == Link.Connected, "A was dropped though the host kept up");
            }
        }

        static void StalledLogin()
        {
            using (var host = new Session(Make(true)))
            {
                Wait(() => host.Status.StartsWith("Waiting"), "listening");
                using (new TcpClient("127.0.0.1", sPort)) using (new TcpClient("127.0.0.1", sPort))
                {
                    var start = Session.Now;
                    using (var a = JoinAs("A")) Next(a, Msg.Connected);
                    Check(Session.Now - start < 2, "held up");
                }
            }
        }

        static void WrongCode()
        {
            using (var host = new Session(Make(true)))
            {
                var settings = Make(false);
                settings.Code = "WRONG";
                using (var join = new Session(settings))
                {
                    Wait(() => join.State == Link.Failed, "refusal");
                    Check(join.Status.Contains("Wrong session code"), join.Status);
                }
                using (var join = new Session(Make(false))) Next(join, Msg.Connected);   // the host still works
            }
        }

        static void Mismatch(Action<Settings> change, string expected)
        {
            using (new Session(Make(true)))
            {
                var settings = Make(false);
                change(settings);
                using (var join = new Session(settings)) { Wait(() => join.State == Link.Failed, "refusal"); Check(join.Status.Contains(expected), join.Status); }
            }
        }

        static void FakeHost()
        {
            var listener = new TcpListener(IPAddress.Loopback, sPort);
            listener.Start();
            using (var join = new Session(Make(false)))
            using (var client = listener.AcceptTcpClient())
            {
                var s = client.GetStream();
                var b = Wire.Pack(Msg.Challenge, new byte[16]); s.Write(b, 0, b.Length);
                Wire.Read(s, 1024);
                b = Wire.Pack(Msg.Welcome, Wire.Write(w => { w.Write((byte)1); w.Write("Host"); w.Write(new byte[32]); })); s.Write(b, 0, b.Length);
                Wait(() => join.State == Link.Failed, "detection");
            }
            listener.Stop();
        }

        static void JoinFirst()
        {
            using (var join = new Session(Make(false)))
            {
                Thread.Sleep(500);
                using (new Session(Make(true))) Next(join, Msg.Connected);
            }
        }

        static void Reconnect()
        {
            using (var join = new Session(Make(false)))
            {
                using (new Session(Make(true))) Next(join, Msg.Connected);
                Next(join, Msg.Disconnected);
                using (var host = new Session(Make(true)))
                {
                    Next(join, Msg.Connected);
                    host.Send(Msg.LeftBay, null);
                    Next(join, Msg.LeftBay);
                }
            }
        }

        static void RoughSettings()
        {
            Check(Rough.Parse("Off") == null && Rough.Parse("") == null && Rough.Parse(null) == null, "off");
            var r = Rough.Parse("ping=150 wobble=40, loss=3 speed=64 gap=2/30");
            Check(r.Ping == 0.15 && r.Wobble == 0.04 && r.Loss == 0.03 && r.Speed == 65536 && r.Gap == 2 && r.Every == 30, "own");
            r = Rough.Parse("ping=100 uneven=60 loss=4 burst=3 hitch=0.5/10 drift=200");
            Check(r.Uneven == 0.06 && r.Burst == 3 && r.Hitch == 0.5 && r.HitchEvery == 10 && r.Drift == 0.0002 && r.Gap == 0, "own, the newer ones");
            foreach (var name in new[] { "far", "Wifi", "Terrible", "Drops", "Stutter" }) Check(Rough.Parse(name).Ping > 0, name);
            foreach (var bad in new[] { "ping", "ping=x", "ping=-1", "ping=NaN", "loss=90", "gap=5", "gap=30/2", "gap=0/0", "burst=0", "burst=1.5", "hitch=1", "hitch=2/1", "hitch=11/60", "ping=50 uneven=60", "uneven=1", "drift=-5", "Awful" })
            {
                var refused = false;
                try { Rough.Parse(bad); } catch (FormatException) { refused = true; }
                Check(refused, "accepted " + bad);
            }
        }

        // The lanes themselves, at made-up times.
        static void RoughLanes()
        {
            // The same share lost, but in threes.
            foreach (var burst in new[] { 1, 3 })
            {
                var lane = new RoughLane(Rough.Parse("ping=100 uneven=60 loss=6 burst=" + burst), 5, false);
                const int all = 20000;
                for (var i = 0; i < all; i++) lane.AddLoose(BitConverter.GetBytes(i), i * 0.01);
                var came = lane.TakeLoose(1000);
                var there = new HashSet<int>(came.Select(c => BitConverter.ToInt32(c.Value, 0)));
                var runs = new List<int>(); var run = 0;
                for (var i = 0; i < all; i++) if (!there.Contains(i)) run++; else if (run > 0) { runs.Add(run); run = 0; }
                var lost = 1 - came.Count / (double)all;
                Check(lost > 0.045 && lost < 0.075, "lost " + lost);
                Check(burst == 1 ? runs.Count(n => n == 1) > runs.Count * 0.85 : runs.All(n => n >= 3), "lost in a row, with burst=" + burst + ": " + string.Join(" ", runs.Take(30).Select(n => n.ToString()).ToArray()));
                foreach (var c in came) Near(c.Key - BitConverter.ToInt32(c.Value, 0) * 0.01, 0.08, 1e-6, "the way out");
            }
            var back = new RoughLane(Rough.Parse("ping=100 uneven=60"), 5, true);
            back.AddLoose(new byte[1], 3); back.Add(new byte[1], 3);
            Check(back.TakeLoose(3.01).Count == 0, "too early");
            Near(back.TakeLoose(3.1).Single().Key, 3.02, 1e-6, "the way back"); Near(back.Due, 3.02, 1e-6, "the way back, in order");

            // The game stands still every ten seconds, and nothing else does.
            var rough = Rough.Parse("hitch=0.5/10 drift=100"); rough.Start = 100;
            var stood = 0.0; var times = 0;
            for (var t = 100.0; t < 135; t += 0.01) { var s = rough.Stand(t); if (s > 0) times++; stood += s; t += s; }
            Check(times == 3 && stood == 1.5, "stood still " + times + " times, " + stood + " s");
            Near(rough.Ahead(1100), 0.1, 1e-6, "a fast clock");
        }

        // A connection on which nothing in order ever arrives.
        sealed class Mute : MemoryStream, ILoose
        {
            readonly ManualResetEvent mEnd = new ManualResetEvent(false);
            public void SendLoose(byte[] frame) { }
            public Action<byte[], double> Arrived { get; set; }
            public double CameIn { get { return 0; } }
            public bool Apart => true;
            public int Ahead => 0;
            public override int ReadTimeout { get; set; }
            public override int WriteTimeout { get; set; }
            public override int Read(byte[] buffer, int offset, int count) { mEnd.WaitOne(); return 0; }
            protected override void Dispose(bool disposing) { mEnd.Set(); base.Dispose(disposing); }
        }

        // The mod's own patience: the bad connection has to notice silence just as a real one does, also while loose messages come in.
        static void RoughSilence()
        {
            var inner = new Mute();
            using (var rough = new RoughStream(inner, Rough.Parse("ping=20")))
            {
                var loose = 0;
                rough.Arrived = (bytes, at) => loose++;
                rough.ReadTimeout = 600;
                var stop = false;
                var talk = new Thread(() => { while (!stop) { inner.Arrived(new byte[1], Session.Now); Thread.Sleep(20); } }) { IsBackground = true };
                talk.Start();
                var start = Session.Now;
                string said = null;
                try { said = "read " + rough.Read(new byte[4], 0, 4); } catch (IOException e) { said = e.Message; }
                stop = true; talk.Join();
                var took = Session.Now - start;
                Check(said == "No answer from the other player", "said: " + said);
                Check(took >= 0.59 && took < 10, "took " + took);
                Check(loose > 0, "no loose message came through");
            }
        }

        static Session JoinRough(string rough) { var s = Make(false); s.Rough = Rough.Parse(rough); return new Session(s); }

        static void RoughTalk()
        {
            using (var host = new Session(Make(true)))
            using (var join = JoinRough("ping=200 wobble=50 loss=10 speed=200"))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                for (var i = 1; i <= 100; i++) { join.Send(Msg.Cut, BitConverter.GetBytes(i)); host.Send(Msg.Gone, BitConverter.GetBytes(i)); }
                var start = Session.Now;
                host.Send(Msg.ShipParts, new ShipParts { Visit = 9, Parts = new Part[5000] }.ToBytes());   // 100 KB
                for (var i = 1; i <= 100; i++) { Check(BitConverter.ToInt32(Next(host, Msg.Cut).Body, 0) == i, "order to the host"); Check(BitConverter.ToInt32(Next(join, Msg.Gone).Body, 0) == i, "order from the host"); }
                Check(ShipParts.From(Next(join, Msg.ShipParts).Body).Parts.Length == 5000, "parts");
                Check(Session.Now - start > 0.3, "too fast: " + (Session.Now - start));
                Wait(() => host.Others().Single().PingMs > 0 && join.Others().Single().PingMs > 0, "pings");
                Check(host.Others().Single().PingMs >= 190 && join.Others().Single().PingMs >= 190, "ping " + host.Others().Single().PingMs);
            }
        }

        // Over a connection that loses nothing, each position and each movement comes. So one that doesn't was never sent. The next position is
        // only sent when this one is there, as it would take its place.
        static void AllLeave()
        {
            using (var host = new Session(Make(true)))
            using (var join = new Session(Make(false)))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                for (int turn = 0, moves = 0; turn < 100; turn++)
                {
                    host.SendPose(Said(new Pose { Time = turn, Qw = 1 }));
                    for (var i = 0; i < 3; i++) { host.SendLoose(Msg.Moves, BitConverter.GetBytes(turn * 3 + i)); host.Send(Msg.Gone, new byte[4]); }
                    var posed = false;
                    Wait(() =>
                    {
                        for (Frame f; join.TryReceive(out f); )
                        {
                            if (f.Type == Msg.Pose) { Check((int)ShipCoop.Posed.From(f.Body).Pose.Time == turn, "another position than that of turn " + turn); posed = true; }
                            if (f.Type == Msg.Moves) Check(BitConverter.ToInt32(f.Body, 0) == moves++, "movement " + (moves - 1) + " didn't come");
                        }
                        return posed && moves == turn * 3 + 3;
                    }, "the position and the three movements of turn " + turn, 30);
                }
                Check(join.Others().Single().LooseLost == 0, "some count as lost");
            }
        }

        // The same lossy connection twice: positions sent loosely, and sent as they were before 0.13.2, where a lost one held up the rest.
        // A busy PC sends less in a second and stretches every gap. So nothing here goes by its clock: a turn lasts until its last certain message is
        // there, and there are turns until enough has been lost. Two times are only compared when both messages left one right after the other.
        static void LooseTalk()
        {
            const int each = 10, most = 400;   // of either kind in a turn, so that a lost one has others right behind it; and turns. About 60 are enough
            const double late = 0.05;          // seconds. A lost one that is sent again takes 0.1 longer than the others, and the wobble is 0.01
            using (var host = new Session(Make(true)))
            using (var join = JoinRough("ping=70 wobble=10 loss=5"))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                var info = join.Others().Single(); var posed = new HashSet<int>();                              // the turns whose position came
                var looseAt = new Dictionary<int, double>(); var certainAt = new Dictionary<int, double>();   // when each arrived; the two with one number were sent together
                int turns = 0, settled, lost, behind, waited, heldUp, unposed, inARow;
                do
                {
                    host.SendPose(Said(new Pose { Time = turns, Qw = 1 }));
                    for (var i = turns * each; i < (turns + 1) * each; i++) { host.SendLoose(Msg.Moves, BitConverter.GetBytes(i)); host.Send(Msg.Gone, BitConverter.GetBytes(i)); }
                    turns++;
                    Wait(() =>
                    {
                        for (Frame f; join.TryReceive(out f); )
                        {
                            if (f.Type == Msg.Pose) { Check(f.Loose, "a position isn't marked as loose"); posed.Add((int)ShipCoop.Posed.From(f.Body).Pose.Time); }
                            if (f.Type == Msg.Moves) { Check(f.Loose, "not marked as loose"); looseAt[BitConverter.ToInt32(f.Body, 0)] = f.At; }
                            if (f.Type == Msg.Gone) { Check(BitConverter.ToInt32(f.Body, 0) == certainAt.Count, "order"); certainAt[certainAt.Count] = f.At; }
                        }
                        return certainAt.Count == turns * each;
                    }, "the certain messages of turn " + turns, 30);

                    // What left three turns ago is here by now, or lost: the host wrote it before a certain message that has come in since.
                    settled = Math.Max(0, turns - 3);
                    lost = behind = waited = heldUp = unposed = inARow = 0;
                    for (int turn = 0, row = 0; turn < settled; turn++)
                    {
                        var held = false;
                        for (int n = 0, i = turn * each; n < each; n++, i++)
                        {
                            double at, before, after;
                            if (looseAt.TryGetValue(i, out at)) { held |= certainAt[i] - at > late; continue; }
                            lost++;
                            if (n == 0 || n == each - 1 || !looseAt.TryGetValue(i - 1, out before) || !looseAt.TryGetValue(i + 1, out after)) continue;
                            behind++; if (after - before > late) waited++;
                        }
                        if (held) heldUp++;
                        if (posed.Contains(turn)) row = 0; else { unposed++; inARow = Math.Max(inARow, ++row); }
                    }
                }
                while (turns < most && (behind < 20 || heldUp < 10 || unposed < 3));

                var counted = info.LooseLost;
                Console.WriteLine("     " + turns + " turns on a connection that loses 5%: " + lost + " of " + settled * each + " sent loosely were lost, and " + waited + " of " + behind + " right behind one waited; the old way was held up in " + heldUp + " turns");
                Console.WriteLine("     " + unposed + " positions didn't come, at most " + inARow + " in a row; " + counted + " counted as lost, pings too");
                Check(behind >= 20 && unposed >= 3, "hardly anything was lost, so it isn't sent loosely: " + lost + " messages, " + unposed + " positions");
                Check(heldUp >= 10, "a lost one held up the old way in only " + heldUp + " turns, so there is nothing to compare with");
                Check(waited * 2 < behind, "held up: " + waited + " of the " + behind + " right behind a lost one");
                // All that didn't come was lost on the way, and none of it here. Of the positions one may also have made room for the next before it left.
                Check(lost <= counted && lost < settled * each * 0.15, lost + " of " + settled * each + " didn't come, " + counted + " counted as lost");
                Check(inARow < 8, inARow + " positions in a row didn't come");
            }
        }

        // Only movement may be sent loosely. Anyone sending something else that way is dropped.
        static void LooseOnly()
        {
            using (var host = new Session(Make(true)))
            using (var join = JoinRough("ping=1"))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                join.SendLoose(Msg.Moves, new byte[3]);
                Check(Next(host, Msg.Moves).Loose, "movement");
                join.SendLoose(Msg.Cut, new byte[3]);
                Check(Next(host, Msg.Disconnected).Text.Contains("loosely"), "reason");
            }
        }

        static void ShortGap()
        {
            using (var host = new Session(Make(true)))
            {
                using (var join = JoinRough("ping=20 gap=1.5/2"))
                {
                    Next(join, Msg.Connected); Next(host, Msg.Connected);
                    for (var i = 0; i < 25; i++) { Thread.Sleep(100); join.Send(Msg.Cut, BitConverter.GetBytes(i)); }   // into the gap
                    for (var i = 0; i < 25; i++) Check(BitConverter.ToInt32(Next(host, Msg.Cut).Body, 0) == i, "lost in the gap");
                    Check(join.State == Link.Connected, "dropped by a short gap");
                }
                Next(host, Msg.Disconnected);
            }
        }

        static void LongGap()
        {
            using (var host = new Session(Make(true)))
            using (var join = JoinRough("ping=20"))
            {
                Next(join, Msg.Connected); Next(host, Msg.Connected);
                join.Rough.GapNow(13);
                Wait(() => join.State != Link.Connected, "noticing the gap", 30);
                Next(host, Msg.Disconnected);
                Wait(() => join.State == Link.Connected && host.Others().Length == 1, "coming back", 30);
            }
        }

        // How many connections a host has open, also of those who are still logging in.
        static int Open(Session host) { return ((HashSet<Stream>)typeof(Session).GetField("mStreams", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(host)).Count; }

        // Ends the session while somebody is logging in: the busy one only gets to say who they are when the end has begun, so they can't be in before.
        static void EndMeanwhile(Session host, BusyDoor busy, string why, double atMost)
        {
            var end = new Thread(() => host.End(why, atMost)) { IsBackground = true };
            end.Start();
            var ending = typeof(Session).GetField("mEnding", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Wait(() => ending.GetValue(host) != null, "the end");
            busy.Busy = false;
            Check(end.Join((int)(atMost * 1000) + 10000), "the host doesn't come to an end");
        }

        // A guest whose connection is there, and who reads nothing from it until their door isn't Busy any more.
        static Session LoggingIn(out BusyDoor door) { var s = Make(false); s.Rough = Rough.Parse("ping=300"); s.Door = door = new BusyDoor(false) { Busy = true }; return new Session(s); }

        // The host waits 1.5 s at most for the others to hang up. On a busy PC they can need longer, and then they aren't told. So it waits longer here:
        // it goes as soon as the last one has hung up, and one that went earlier would leave somebody trying again for good.
        static void Ending()
        {
            const string Why = "The training can't be shared"; const double Enough = 30;
            using (var host = new Session(Make(true)))
            using (var join = JoinAs("A"))
            using (var far = JoinRough("ping=300"))
            using (var busy = JoinRough("ping=100 speed=200"))
            {
                Wait(() => host.Others().Length == 3 && new[] { join, far, busy }.All(s => s.State == Link.Connected), "all there", 20);
                // The last one still has half a second of ship to read, and keeps talking after the host is gone.
                var talking = true;
                var talk = new Thread(() => { while (talking) { busy.Send(Msg.Cut, new byte[4]); Thread.Sleep(50); } }) { IsBackground = true };
                talk.Start();
                host.SendTo(busy.Me, Msg.ShipParts, new byte[100000]);
                host.End(Why, Enough);
                Check(host.State == Link.Off, "the host is still " + host.State);
                foreach (var s in new[] { join, far, busy })
                {
                    Wait(() => s.State == Link.Failed, "giving up", Enough);
                    Check(s.Ended && s.Status == Why, "status: " + s.Status);
                    var told = new List<string>(); Frame f;
                    while (s.TryReceive(out f)) if (f.Type == Msg.Disconnected && f.From == 0) told.Add(f.Text);
                    Check(told.Count == 1 && told[0] == "ended: " + Why, "told: " + string.Join(" / ", told.ToArray()));
                }
                talking = false; talk.Join();
            }
            // Whoever is still logging in then is told the same.
            using (var host = new Session(Make(true)))
            using (var far = JoinRough("ping=1000"))
            {
                Wait(() => host.Others().Length == 1 && far.State == Link.Connected, "there", 20);
                BusyDoor door;
                using (var late = LoggingIn(out door))
                {
                    Wait(() => Open(host) > 1, "the connection");
                    EndMeanwhile(host, door, Why, Enough);
                    Wait(() => late.State == Link.Failed, "refusal", Enough);
                    Check(late.Status == Why && !late.Ended && !late.Joined, late.Status);
                    Wait(() => far.State == Link.Failed, "giving up beside it", Enough);
                    Check(far.Status == Why && far.Ended, far.Status);
                }
            }
            // Also when nobody has joined yet.
            BusyDoor alone;
            using (var host = new Session(Make(true)))
            using (var far = LoggingIn(out alone))
            {
                Wait(() => Open(host) > 0, "the connection");   // only someone whose connection has arrived can be told
                EndMeanwhile(host, alone, Why, Enough);
                Wait(() => far.State == Link.Failed, "refusal with nobody there", Enough);
                Check(far.Status == Why && !far.Ended && !far.Joined, far.Status);
            }
            using (var host = new Session(Make(true)))
            using (var join = new Session(Make(false)))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                join.Send(Msg.Reject, Wire.Write(w => w.Write("no")));   // only a host may
                Check(Next(host, Msg.Disconnected).Text.StartsWith("sent something unexpected"), "a guest ended it");
                Check(!join.Ended && host.State != Link.Failed, "the host stopped");
            }
        }

        static void RoughBye()
        {
            using (var host = new Session(Make(true)))
            {
                var join = JoinRough("ping=600");
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                join.Leave(Goodbye);
                Check(Next(host, Msg.Disconnected).Text == "left", "reason");
            }
            // Who closes sooner still lets out what is on its way, as Steam does. Nothing comes in here meanwhile, so nothing breaks the connection off.
            var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
            try
            {
                using (var near = new TcpClient())
                {
                    near.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
                    using (var far = listener.AcceptTcpClient())
                    {
                        var rough = new RoughStream(near.GetStream(), Rough.Parse("ping=600")); rough.Write(new byte[] { 1, 2, 3 }, 0, 3); rough.Dispose();
                        var stream = far.GetStream(); stream.ReadTimeout = 8000; var got = new byte[3];
                        Check(stream.Read(got, 0, 3) == 3 && got[2] == 3, "closing lost what was on its way");
                    }
                }
            }
            finally { listener.Stop(); }
        }

        // The connections of a PC that is too busy to read what has come in, for as long as Busy is set.
        sealed class BusyDoor : Door
        {
            readonly NetworkDoor mDoor;
            public volatile bool Busy, Held;   // Held: it wanted to read, and waits

            public BusyDoor(bool host) { mDoor = new NetworkDoor(host, "127.0.0.1", sPort); }
            public override Stream Open(Action<string> status) { return new BusyStream(this, mDoor.Open(status)); }
            public override void Close() { mDoor.Close(); }
        }

        sealed class BusyStream : Stream
        {
            readonly BusyDoor mDoor; readonly Stream mInner; volatile bool mClosed;

            public BusyStream(BusyDoor door, Stream inner) { mDoor = door; mInner = inner; }
            public override int Read(byte[] buffer, int offset, int count) { while (mDoor.Busy && !mClosed) { mDoor.Held = true; Thread.Sleep(5); } return mInner.Read(buffer, offset, count); }
            public override void Write(byte[] buffer, int offset, int count) { mInner.Write(buffer, offset, count); }
            protected override void Dispose(bool disposing) { mClosed = true; if (disposing) mInner.Dispose(); base.Dispose(disposing); }
            public override int ReadTimeout { get { return mInner.ReadTimeout; } set { mInner.ReadTimeout = value; } }
            public override int WriteTimeout { get { return mInner.WriteTimeout; } set { mInner.WriteTimeout = value; } }
            public override bool CanTimeout { get { return true; } }
            public override bool CanRead { get { return true; } }
            public override bool CanWrite { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Flush() { }
        }

        static Session Busy(bool host, out BusyDoor door) { var s = Make(host); s.Door = door = new BusyDoor(host); return new Session(s); }

        static void LateBye()
        {
            BusyDoor door;
            using (var host = Busy(true, out door))
            using (var join = new Session(Make(false)))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                door.Busy = true; Wait(() => door.Held, "the host to stop reading");
                join.Leave(Goodbye);
                Thread.Sleep(500);   // the host still pings five times a second. One that comes in after a close breaks the connection off
                Check(!join.WaitGone(0), "closed before the host had read the goodbye");
                door.Busy = false;
                Check(Next(host, Msg.Disconnected).Text == "left", "reason");
                Check(join.WaitGone(8000), "still not closed after the host has hung up");
            }
        }

        static void ByeToNobody()
        {
            BusyDoor door;
            using (var host = Busy(true, out door))
            using (var join = new Session(Make(false)))
            {
                Next(host, Msg.Connected); Next(join, Msg.Connected);
                door.Busy = true; Wait(() => door.Held, "the host to stop reading");
                join.Leave(0.3);
                Check(join.WaitGone(8000), "waits for ever");
                Check(join.State == Link.Off, "still " + join.State);
                door.Busy = false;
                Next(host, Msg.Disconnected);
            }
        }

        static void HostAgain()
        {
            BusyDoor door;
            using (var first = new Session(Make(true)))
            using (var join = Busy(false, out door))
            {
                Next(first, Msg.Connected); Next(join, Msg.Connected);
                door.Busy = true; Wait(() => door.Held, "the guest to stop reading");
                first.Leave(1);   // the guest doesn't hang up, so the port stays taken for that long
                var again = Make(true); again.After = first;
                using (var second = new Session(again))
                {
                    Wait(() => second.State == Link.Failed || second.Status.StartsWith("Waiting"), "the second hosting");
                    Check(second.State != Link.Failed, second.Status);
                    door.Busy = false;
                    Next(second, Msg.Connected);
                }
            }
        }

        static void Garbage()
        {
            using (var host = new Session(Make(true)))
            {
                Wait(() => host.Status.StartsWith("Waiting"), "listening");
                using (var client = new TcpClient("127.0.0.1", sPort))
                {
                    var s = client.GetStream(); s.ReadTimeout = 3000;   // less than the host gives a login, or it would hang up on anybody by then
                    Check(Wire.Read(s, 1024).Type == Msg.Challenge, "the host didn't ask who it is");
                    var junk = System.Text.Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n\r\n");
                    s.Write(junk, 0, junk.Length);
                    // Until the host hangs up. Closing this end sooner can throw the junk away before the host has read it, and then this shows nothing.
                    bool ended; try { ended = s.ReadByte() < 0; } catch (IOException e) { ended = e.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionReset }; }
                    Check(ended, "the host didn't hang up on junk");
                }
                using (var join = new Session(Make(false))) Next(join, Msg.Connected);
            }
        }

        static void BusyPort()
        {
            using (var first = new Session(Make(true)))
            {
                Wait(() => first.Status.StartsWith("Waiting"), "listening");
                using (var second = new Session(Make(true))) Wait(() => second.State == Link.Failed && second.Status.Contains("Can't host"), "busy port");
            }
        }

        static void QuickClose()
        {
            var session = new Session(Make(true));
            Wait(() => session.Status.StartsWith("Waiting"), "listening");
            var start = Session.Now;
            session.Dispose();
            Check(Session.Now - start < 0.9, "took " + (Session.Now - start));
        }
    }
}
