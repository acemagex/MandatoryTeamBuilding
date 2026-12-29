// What the games say to each other. No game code here, so it can be tested on its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ShipCoop
{
    // Up to 99 the numbers are those that the first author's versions had: never put a new one there. New ones count from 100, and 200 and up are never sent.
    public enum Msg : byte
    {
        Challenge = 1, Hello, Welcome, Reject, Ping, Pong, Bye, PlayerJoined, PlayerLeft, Relayed,   // handled by Session
        Pose = 20, Level, ShipParts, ShipResult, LeftBay, Cut, Cuts, Gone, Joints, Burn, Moves, Flash = Moves + 2, Where, Report, Problem, Together, Use, Switched, Ropes, Sound, Blast, Mark, Freed, Salvage, Shift, Died, Checks, Safe, Loose, Killed, Launch, Rules, Chat, Leash, Hazards, Rooms, Stickers, Cold, Ready, Crew,
        TurnedOff = 100, Gripped, Owners, Pulled, Shove, Knock, Again, Fallen, BodyCut, BodyMoves, Bodies,
        HitClaim = 120, Wound, Patched, Alive, Hurt,                 // hits and wounds (HitClaims.cs, WoundNews.cs)
        LimbAsk = 125, LimbBack,                                  // a new limb from the kiosk (NewLimbs.cs)
        Cry = 130,                                                // what somebody in pain is heard to utter (Throat.cs)
        Board = 140,                                              // the Hab (HostBoard.cs)
        HandHold = 150,                                           // who holds whom by hand (HandHold.cs)
        Step = 160, Story, HabAgain,                              // the story (StepOver.cs, HostStory.cs, HabAgain.cs)
        Connected = 200, Disconnected, Notice                     // local only, never sent
    }

    public sealed class Frame
    {
        public Msg Type;
        public byte[] Body;
        public double At;   // when it arrived, by Session.Now
        public int From;    // which player it came from; the host is 0
        public string Text; // local messages: a name or a reason
        public bool Loose;  // it could get lost or overtake others
        public Happened When;   // of a message that is shown in time (Messages.cs): the moment, and whose. The body is without it
        internal PlayerInfo Sender;   // whose connection it came over, to count what waits; none for local messages
    }

    public static class Wire
    {
        public const int Protocol = 118;
        public const int MaxBeforeLogin = 1024, MaxFrame = 8 * 1024 * 1024;
        public const int MaxName = 24;

        public static byte[] Pack(Msg type, byte[] body)
        {
            body = body ?? new byte[0];
            var bytes = new byte[5 + body.Length];
            BitConverter.GetBytes(body.Length).CopyTo(bytes, 0);
            bytes[4] = (byte)type;
            body.CopyTo(bytes, 5);
            return bytes;
        }

        public static Frame Read(Stream stream, int max)
        {
            var head = ReadExactly(stream, 5);
            var length = BitConverter.ToInt32(head, 0);
            if (length < 0 || length > max) throw new InvalidDataException("Message too large");
            if (head[4] >= (byte)Msg.Connected) throw new InvalidDataException("Unknown message");
            return new Frame { Type = (Msg)head[4], Body = ReadExactly(stream, length) };
        }

        static byte[] ReadExactly(Stream stream, int count)
        {
            var bytes = new byte[count];
            for (var done = 0; done < count; )
            {
                var n = stream.Read(bytes, done, count - done);
                if (n <= 0) throw new EndOfStreamException("Connection closed");
                done += n;
            }
            return bytes;
        }

        public static byte[] Write(Action<BinaryWriter> write)
        {
            using (var memory = new MemoryStream())
            using (var writer = new BinaryWriter(memory))
            {
                write(writer);
                writer.Flush();
                return memory.ToArray();
            }
        }

        public static T Parse<T>(byte[] body, Func<BinaryReader, T> read)
        {
            using (var reader = new BodyReader(body))
            {
                try
                {
                    var value = read(reader);
                    if (reader.BaseStream.Position != body.Length) throw new InvalidDataException("Message has extra data");
                    return value;
                }
                catch (EndOfStreamException) { throw new InvalidDataException("Message is cut short"); }
            }
        }

        // The game's own reader (Mono) reserves room for as many letters as a text claims to have, before looking whether
        // they are there. The one in Windows, which the offline tests run on, no longer does.
        sealed class BodyReader : BinaryReader
        {
            public BodyReader(byte[] body) : base(new MemoryStream(body)) { }

            public override string ReadString()
            {
                uint length = 0;
                for (var shift = 0; ; shift += 7)
                {
                    if (shift > 28) throw new InvalidDataException("Bad text length");
                    var part = ReadByte();
                    length |= (uint)(part & 127) << shift;
                    if (part < 128) break;
                }
                if (length > BaseStream.Length - BaseStream.Position) throw new InvalidDataException("A text longer than its message");
                return Encoding.UTF8.GetString(ReadBytes((int)length));
            }
        }

        public static string Text(string value, int max)
        {
            var kept = (value ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').Take(max).ToArray();
            return new string(kept).Trim();
        }
    }

    // ---- Logging in. The code itself is never sent: each side proves it knows it.

    public sealed class Hello
    {
        public int Protocol;
        public string ModVersion = "", ModBuild = "", GameId = "", Name = "";
        public byte[] Key = new byte[16], Nonce = new byte[16], Proof = new byte[32];

        public byte[] ToBytes()
        {
            return Wire.Write(w => { w.Write(Protocol); w.Write(ModVersion); w.Write(ModBuild); w.Write(GameId); w.Write(Name); w.Write(Key); w.Write(Nonce); w.Write(Proof); });
        }

        public static Hello From(byte[] body)
        {
            // The version comes first and alone, so any later version can still be told apart.
            if (body.Length < 4) throw new InvalidDataException("Short hello");
            var version = BitConverter.ToInt32(body, 0);
            if (version != Wire.Protocol) return new Hello { Protocol = version };
            return Wire.Parse(body, r => new Hello
            {
                Protocol = r.ReadInt32(), ModVersion = r.ReadString(), ModBuild = r.ReadString(), GameId = r.ReadString(), Name = r.ReadString(),
                Key = r.ReadBytes(16), Nonce = r.ReadBytes(16), Proof = r.ReadBytes(32)
            });
        }
    }

    public static class Login
    {
        const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // 32 letters, none easily confused

        public static byte[] Random(int count)
        {
            var bytes = new byte[count];
            using (var random = new RNGCryptoServiceProvider()) random.GetBytes(bytes);
            return bytes;
        }

        public static string NewCode() { return new string(Random(10).Select(b => Letters[b % 32]).ToArray()); }

        public static string CleanCode(string code)
        {
            return new string((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
        }

        public static byte[] Proof(string code, string role, byte[] hostNonce, byte[] joinNonce, string name)
        {
            using (var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(CleanCode(code))))
                return hmac.ComputeHash(Wire.Write(w => { w.Write("ShipCoop"); w.Write(role); w.Write(hostNonce); w.Write(joinNonce); w.Write(name); }));
        }

        public static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            var difference = 0;
            for (var i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }
    }

    // ---- In the game

    // What a player's thruster pack is doing: the way it pushes them, not the way the gas goes.
    [Flags]
    public enum Push { None = 0, Forward = 1, Back = 2, Up = 4, Down = 8, Left = 16, Right = 32, Brake = 64, RollLeft = 128, RollRight = 256,
        LookUp = 512, LookDown = 1024, LookLeft = 2048, LookRight = 4096,
        Leveling = 8192, All = 16383 }   // Leveling: the turn is level me, not just looking around

    // Which jets would turn a player the way they are turning. Speeds are in degrees per second.
    public sealed class TurnJets
    {
        const double Smooth = 0.06;   // seconds, so single mouse movements don't make it flicker
        double mDown, mRight, mLeft;
        bool mFiring;

        // leveling: the whole turn counts, however slow. Otherwise rolling is left out, as that follows the keys,
        // and careful aiming stays quiet.
        public Push Step(double down, double right, double rollLeft, double seconds, bool leveling)
        {
            if (seconds <= 0) return Push.None;
            var f = 1 - Math.Exp(-seconds / Smooth);
            mDown += (down - mDown) * f; mRight += (right - mRight) * f; mLeft += ((leveling ? rollLeft : 0) - mLeft) * f;
            var speed = Math.Sqrt(mDown * mDown + mRight * mRight + mLeft * mLeft);
            mFiring = speed > (leveling ? 4 : mFiring ? 10 : 20);
            if (!mFiring) return Push.None;
            var push = Push.None;
            var enough = speed * 0.35;
            if (mDown > enough) push |= Push.LookDown; else if (mDown < -enough) push |= Push.LookUp;
            if (mRight > enough) push |= Push.LookRight; else if (mRight < -enough) push |= Push.LookLeft;
            if (leveling && mLeft > enough) push |= Push.RollLeft; else if (leveling && mLeft < -enough) push |= Push.RollRight;
            return push;
        }

        public void Forget() { mDown = mRight = mLeft = 0; mFiring = false; }
    }

    public enum Tool : byte { None = 0, Grapple = 1, Cutter = 2, Scanner = 3, Charge = 4 }   // numbered like the game's

    // What the stinger's beam ends on.
    public enum Beam : byte { None = 0, Air = 1, Hard = 2, Melting = 3, Body = 4 }   // Body: on a player, dead or alive

    public struct Pose
    {
        public int Visit;       // which loaded ship this belongs to
        public double Time;     // when they were there, in session time: the host's stopwatch, seconds
        public float X, Y, Z, Qx, Qy, Qz, Qw;
        public Push Push;
        public Tool Tool;
        public Beam Beam;
        public Vec Hit;         // where the beam ends
        public ulong On;        // the part it ends on, or 0, and where that part was here. For Beam.Body a BodySpot, and the place on that body. Whoever shows the beam moves its end along with the part, as they see that a moment later
        public Vec OnAt;
        public bool Saw;        // the cutter is a splitsaw, with its rail on; otherwise the stinger
        public float SawTurn;   // how far the rail is turned, in degrees
        public Rope Rope;       // the grapple
        public RopeEnd Hook;    // where its line ends
        public byte Victim;     // the player it holds, player number + 1, or 0
        public bool Reels;      // whether its line pulls that one in now (HeldLine). Only said while it holds somebody
        public byte Strain;     // held by a grapple: how close this player is to breaking free, 0 to 100
        public PlayerState State;   // on fire, short of air and so on, as it is now
        public Vec Pull;            // while air pulls them (State.Pulled): which way, one long

        public byte[] ToBytes()
        {
            var p = this;
            return Wire.Write(w =>
            {
                w.Write(p.Visit); w.Write(p.Time); w.Write(p.X); w.Write(p.Y); w.Write(p.Z);
                w.Write(p.Qx); w.Write(p.Qy); w.Write(p.Qz); w.Write(p.Qw);
                w.Write((ushort)p.Push); w.Write((byte)p.Tool); w.Write((byte)p.Beam); p.Hit.Write(w); if (p.Beam != Beam.None) { w.Write(p.On); p.OnAt.Write(w); } w.Write(p.Saw); w.Write(p.SawTurn); w.Write((byte)p.Rope); if (p.Rope != Rope.None) p.Hook.Write(w); w.Write(p.Victim); if (p.Victim != 0) w.Write(p.Reels); w.Write(p.Strain); w.Write(p.State.Packed); if (p.State.Pulled) p.Pull.Write(w);
            });
        }

        public static Pose From(byte[] body)
        {
            var p = Wire.Parse(body, r => { var pose = new Pose
            {
                Visit = r.ReadInt32(), Time = r.ReadDouble(), X = r.ReadSingle(), Y = r.ReadSingle(), Z = r.ReadSingle(),
                Qx = r.ReadSingle(), Qy = r.ReadSingle(), Qz = r.ReadSingle(), Qw = r.ReadSingle(),
                Push = (Push)r.ReadUInt16(), Tool = (Tool)r.ReadByte(), Beam = (Beam)r.ReadByte(), Hit = Vec.Read(r)
            }; if (pose.Beam != Beam.None) { pose.On = r.ReadUInt64(); pose.OnAt = Vec.Read(r); } pose.Saw = r.ReadBoolean(); pose.SawTurn = r.ReadSingle(); pose.Rope = (Rope)r.ReadByte(); if (pose.Rope != Rope.None) pose.Hook = RopeEnd.Read(r); pose.Victim = r.ReadByte(); if (pose.Victim != 0) pose.Reels = r.ReadBoolean(); pose.Strain = r.ReadByte(); pose.State = PlayerState.From(r.ReadUInt16()); if (pose.State.Pulled) pose.Pull = Vec.ReadDirection(r); return pose; });
            var length = Math.Sqrt(p.Qx * p.Qx + p.Qy * p.Qy + p.Qz * p.Qz + p.Qw * p.Qw);
            if (double.IsNaN(p.Time) || double.IsInfinity(p.Time) || !Sane(p.X) || !Sane(p.Y) || !Sane(p.Z) || !(length > 0.9 && length < 1.1))
                throw new InvalidDataException("Bad position");
            if ((p.Push & ~Push.All) != 0 || p.Tool > Tool.Charge || p.Beam > Beam.Body || (p.Beam == Beam.Body && !BodySpot.Good(p.On, p.OnAt)) || p.Rope > Rope.Hooked || p.Victim > Session.MaxPlayers || p.Strain > 100 || !(p.SawTurn >= -360 && p.SawTurn <= 360)) throw new InvalidDataException("Bad player state");
            return p;
        }

        static bool Sane(float v) { return v > -1e6f && v < 1e6f; }   // also false for NaN
    }

    // The host's ship, as the host's game laid it out. Sending only the seed isn't enough: the game
    // fills a ship's slots in the order their pieces load, so one seed can give different ships.
    // A line of text chat, to everyone.
    public sealed class Chat
    {
        public const int Longest = 200;
        public string Text = "";

        public byte[] ToBytes() { return Wire.Write(w => w.Write(Text)); }
        public static Chat From(byte[] body)
        {
            if (body.Length > 5 + Longest * 4) throw new InvalidDataException("Chat too long");   // the host passes it on as it came
            var c = Wire.Parse(body, r => new Chat { Text = Wire.Text(r.ReadString(), Longest) });
            if (c.Text.Length == 0) throw new InvalidDataException("Empty chat");
            return c;
        }
    }

    // Somebody reported a problem. From the host, with what they typed: the others are asked for their logs. From a guest, as they press the key, before
    // they have typed anything: the host keeps its own side of that moment. The guest's report follows.
    public sealed class Problem
    {
        public string Text = "";

        public byte[] ToBytes() { return Wire.Write(w => w.Write(Text)); }
        public static Problem From(byte[] body) { return Wire.Parse(body, r => new Problem { Text = Wire.Text(r.ReadString(), Reports.MostWords) }); }
    }

    public sealed class LevelInfo
    {
        public int Visit;
        public string Ship = "", Title = "";
        public bool HabStart;
        public bool Career;         // a campaign ship. Every player loads it under their own career
        public bool Saved;          // Layout is a half-finished ship as the game saved it, compressed
        public byte[] Layout = new byte[0];
        public static readonly string NoShip = new string('0', 32);   // career ships don't come from a list

        public static byte[] Zip(byte[] bytes)
        {
            using (var memory = new MemoryStream())
            {
                using (var zip = new System.IO.Compression.GZipStream(memory, System.IO.Compression.CompressionMode.Compress, true)) zip.Write(bytes, 0, bytes.Length);
                return memory.ToArray();
            }
        }

        const int MaxSave = 200 * 1024 * 1024;
        public static byte[] Unzip(byte[] bytes)
        {
            try
            {
                using (var zip = new System.IO.Compression.GZipStream(new MemoryStream(bytes), System.IO.Compression.CompressionMode.Decompress))
                using (var memory = new MemoryStream())
                {
                    var buffer = new byte[65536];
                    for (int n; (n = zip.Read(buffer, 0, buffer.Length)) > 0; ) { if (memory.Length + n > MaxSave) throw new InvalidDataException("Saved ship too large"); memory.Write(buffer, 0, n); }
                    return memory.ToArray();
                }
            }
            catch (Exception e) { if (e is InvalidDataException) throw; throw new InvalidDataException("Broken saved ship: " + e.Message); }
        }

        public byte[] ToBytes()
        {
            return Wire.Write(w => { w.Write(Visit); w.Write(Career); w.Write(Saved); w.Write(Ship); w.Write(Title); w.Write(HabStart); w.Write(Layout.Length); w.Write(Layout); });
        }

        public static LevelInfo From(byte[] body)
        {
            var level = Wire.Parse(body, r =>
            {
                var l = new LevelInfo { Visit = r.ReadInt32(), Career = r.ReadBoolean(), Saved = r.ReadBoolean(), Ship = r.ReadString(), Title = Wire.Text(r.ReadString(), 60), HabStart = r.ReadBoolean() };
                var length = r.ReadInt32();
                if (length < 0 || length > body.Length) throw new InvalidDataException("Bad layout length");
                l.Layout = r.ReadBytes(length);
                return l;
            });
            if (level.Ship.Length != 32 || !level.Ship.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) throw new InvalidDataException("Bad ship reference");
            return level;
        }
    }

    public struct Part { public ulong Id; public float X, Y, Z; }

    public sealed class ShipParts
    {
        const int Size = 20;

        public int Visit;
        public Part[] Parts = new Part[0];

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write(Parts.Length);
                foreach (var p in Parts) { w.Write(p.Id); w.Write(p.X); w.Write(p.Y); w.Write(p.Z); }
            });
        }

        public static ShipParts From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var ship = new ShipParts { Visit = r.ReadInt32() };
                var count = r.ReadInt32();
                if (count < 0 || count != (body.Length - 8) / Size) throw new InvalidDataException("Bad part count");
                ship.Parts = new Part[count];
                for (var i = 0; i < count; i++) ship.Parts[i] = new Part { Id = r.ReadUInt64(), X = r.ReadSingle(), Y = r.ReadSingle(), Z = r.ReadSingle() };
                return ship;
            });
        }
    }

    public sealed class ShipResult
    {
        const float Near = 0.01f;   // metres

        public int Visit, Same, Moved, OnlyHost, OnlyJoin;
        public float Worst;         // largest position difference, metres

        public bool Match { get { return Same > 0 && Moved == 0 && OnlyHost == 0 && OnlyJoin == 0; } }

        public static ShipResult Compare(ShipParts host, ShipParts join)
        {
            if (host.Visit != join.Visit) throw new ArgumentException("Different ships");
            var left = host.Parts.GroupBy(p => p.Id).ToDictionary(g => g.Key, g => new Queue<Part>(g));
            var result = new ShipResult { Visit = host.Visit };
            foreach (var p in join.Parts)
            {
                Queue<Part> same;
                if (!left.TryGetValue(p.Id, out same) || same.Count == 0) { result.OnlyJoin++; continue; }
                var q = same.Dequeue();
                var apart = Math.Max(Math.Abs(p.X - q.X), Math.Max(Math.Abs(p.Y - q.Y), Math.Abs(p.Z - q.Z)));
                if (apart <= Near) result.Same++; else result.Moved++;   // NaN counts as moved
                if (apart > result.Worst) result.Worst = apart;
            }
            result.OnlyHost = left.Values.Sum(q => q.Count);
            return result;
        }

        public byte[] ToBytes()
        {
            return Wire.Write(w => { w.Write(Visit); w.Write(Same); w.Write(Moved); w.Write(OnlyHost); w.Write(OnlyJoin); w.Write(Worst); });
        }

        public static ShipResult From(byte[] body)
        {
            return Wire.Parse(body, r => new ShipResult
            {
                Visit = r.ReadInt32(), Same = r.ReadInt32(), Moved = r.ReadInt32(), OnlyHost = r.ReadInt32(), OnlyJoin = r.ReadInt32(), Worst = r.ReadSingle()
            });
        }

        public override string ToString()
        {
            return Match ? "same ship when loaded, all " + Same + " parts match"
                         : "ships differed when loaded: " + Same + " parts match, " + Moved + " moved (up to " + Worst.ToString("F2") + " m), " + OnlyHost + " only on host, " + OnlyJoin + " only on the other PC";
        }
    }
}
