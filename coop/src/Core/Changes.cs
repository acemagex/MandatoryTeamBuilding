// What the games say to each other about changes to the ship. No game code here, so it can be tested on its own.
//
// The host decides every change. A joining player asks for a cut (Msg.Cut); the host makes it and tells everyone
// what came of it (Msg.Cuts), numbered so that all PCs make the same changes in the same order.
// Everything inside a cut is measured from the part itself, so it still fits if the part has drifted.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    public struct Vec
    {
        public float X, Y, Z;
        public Vec(float x, float y, float z) { X = x; Y = y; Z = z; }

        public void Write(BinaryWriter w) { w.Write(X); w.Write(Y); w.Write(Z); }

        public static Vec Read(BinaryReader r)
        {
            var v = new Vec(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (!Sane(v.X) || !Sane(v.Y) || !Sane(v.Z)) throw new InvalidDataException("Bad number");
            return v;
        }

        public static Vec ReadDirection(BinaryReader r)
        {
            var v = Read(r);
            var length = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
            if (!(length > 0.9 && length < 1.1)) throw new InvalidDataException("Bad direction");
            return v;
        }

        public static bool Sane(float v) { return v > -1e6f && v < 1e6f; }   // also false for NaN

        // The most along one axis, not the distance: Sums.Size of the difference is that.
        public float Apart(Vec o) { return Math.Max(Math.Abs(X - o.X), Math.Max(Math.Abs(Y - o.Y), Math.Abs(Z - o.Z))); }
    }

    public struct Slice { public Vec Point, Normal, Tangent; }

    public struct Force
    {
        public float Amount;
        public byte Mode;   // numbered like Unity's ForceMode

        public void Write(BinaryWriter w) { w.Write(Amount); w.Write(Mode); }

        public static Force Read(BinaryReader r)
        {
            var f = new Force { Amount = r.ReadSingle(), Mode = r.ReadByte() };
            if (!Vec.Sane(f.Amount) || !(f.Mode <= 2 || f.Mode == 5)) throw new InvalidDataException("Bad force");
            return f;
        }
    }

    // What came out of a cut, to notice when two PCs got something different.
    public struct Piece
    {
        public const float Near = 0.005f;   // metres
        public Vec Center, Size;
        public bool Like(Piece o) { return Center.Apart(o.Center) <= Near && Size.Apart(o.Size) <= Near; }   // false for NaN
    }

    public sealed class Split
    {
        public const int MaxSlices = 64, MaxPieces = 1024;

        public ulong Part;
        public Slice[] Slices = new Slice[0];
        public bool Tangents;                        // some splits come without
        public float Gap;
        public Vec Point, ImpactDirection;           // the direction may be zero
        public Force Push, Impact;
        public float[] Vaporize = new float[4];      // the limits below which the game burns a piece away
        public Piece[] Pieces = new Piece[0];        // empty in a request
        public Happened When;                        // on the host: the moment of the shot, and whose. Not sent here: it is in front of the message

        public void Write(BinaryWriter w)
        {
            w.Write(Part);
            w.Write((byte)Slices.Length); w.Write(Tangents);
            foreach (var s in Slices) { s.Point.Write(w); s.Normal.Write(w); if (Tangents) s.Tangent.Write(w); }
            w.Write(Gap); Point.Write(w); ImpactDirection.Write(w); Push.Write(w); Impact.Write(w);
            foreach (var v in Vaporize) w.Write(v);
            w.Write((ushort)Pieces.Length);
            foreach (var p in Pieces) { p.Center.Write(w); p.Size.Write(w); }
        }

        public static Split Read(BinaryReader r)
        {
            var s = new Split { Part = r.ReadUInt64() };
            if (s.Part == 0) throw new InvalidDataException("Cut without a part");
            var slices = r.ReadByte();
            if (slices < 1 || slices > MaxSlices) throw new InvalidDataException("Bad number of slices");
            s.Tangents = r.ReadBoolean();
            s.Slices = new Slice[slices];
            for (var i = 0; i < slices; i++)
                s.Slices[i] = new Slice { Point = Vec.Read(r), Normal = Vec.ReadDirection(r), Tangent = s.Tangents ? Vec.Read(r) : new Vec() };
            s.Gap = r.ReadSingle();
            if (!(s.Gap >= 0 && s.Gap < 100)) throw new InvalidDataException("Bad gap");
            s.Point = Vec.Read(r); s.ImpactDirection = Vec.Read(r); s.Push = Force.Read(r); s.Impact = Force.Read(r);
            for (var i = 0; i < 4; i++) { s.Vaporize[i] = r.ReadSingle(); if (float.IsNaN(s.Vaporize[i])) throw new InvalidDataException("Bad number"); }
            var pieces = r.ReadUInt16();
            if (pieces > MaxPieces) throw new InvalidDataException("Too many pieces");
            s.Pieces = new Piece[pieces];
            for (var i = 0; i < pieces; i++) s.Pieces[i] = new Piece { Center = Vec.Read(r), Size = Vec.Read(r) };
            return s;
        }
    }

    // From a joining player to the host: "I made this cut."
    public sealed class CutRequest
    {
        public int Visit;
        public Split Split;

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); Split.Write(w); }); }

        public static CutRequest From(byte[] body)
        {
            var cut = Wire.Parse(body, r => new CutRequest { Visit = r.ReadInt32(), Split = Split.Read(r) });
            if (cut.Split.Pieces.Length != 0) throw new InvalidDataException("A request can't decide the pieces");
            return cut;
        }
    }

    // From the host: everything the game split in one go. Kept together, as the game then works out
    // what is still joined to what.
    public sealed class CutsDone
    {
        public const int MaxSplits = 256;

        public int Visit, Step;
        public Split[] Splits = new Split[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Step); w.Write((ushort)Splits.Length); foreach (var s in Splits) s.Write(w); }); }

        public static CutsDone From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var done = new CutsDone { Visit = r.ReadInt32(), Step = r.ReadInt32() };
                var count = r.ReadUInt16();
                if (count < 1 || count > MaxSplits) throw new InvalidDataException("Bad number of cuts");
                done.Splits = new Split[count];
                for (var i = 0; i < count; i++) done.Splits[i] = Split.Read(r);
                return done;
            });
        }
    }

    // A part that came loose from its neighbours, or from all except a few. From the host to everyone,
    // or (with step 0) from a joining player who pulled it loose.
    public sealed class JointsBroken
    {
        public const int MaxKeep = 1000;

        public int Visit, Step;
        public ulong Part;
        public bool All;
        public ulong[] Keep = new ulong[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Step); w.Write(Part); w.Write(All); w.Write((ushort)Keep.Length); foreach (var k in Keep) w.Write(k); }); }

        public static JointsBroken From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var joints = new JointsBroken { Visit = r.ReadInt32(), Step = r.ReadInt32(), Part = r.ReadUInt64(), All = r.ReadBoolean() };
                var count = r.ReadUInt16();
                if (joints.Part == 0 || count > MaxKeep || (joints.All && count > 0)) throw new InvalidDataException("Bad broken joint");
                joints.Keep = new ulong[count];
                for (var i = 0; i < count; i++) joints.Keep[i] = r.ReadUInt64();
                return joints;
            });
        }
    }

    // How far someone has burned through a part, or through the group it is in. Joining players tell the host, who tells everyone.
    public sealed class Burning
    {
        public int Visit;
        public ulong Part;
        public float Amount, Max;

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Part); w.Write(Amount); w.Write(Max); }); }

        public static Burning From(byte[] body)
        {
            var burn = Wire.Parse(body, r => new Burning { Visit = r.ReadInt32(), Part = r.ReadUInt64(), Amount = r.ReadSingle(), Max = r.ReadSingle() });
            if (burn.Part == 0 || !(burn.Amount >= 0 && Vec.Sane(burn.Amount)) || !(burn.Max > 0 && Vec.Sane(burn.Max))) throw new InvalidDataException("Bad burning");
            return burn;
        }
    }

    // One shot with the splitsaw, for the others to see. Two beams sweep from the middle to the ends.
    public sealed class CutFlash
    {
        public int Visit;
        public float Seconds;
        public Vec FromA, ToA, FromB, ToB;           // places in the bay
        public ulong Part;                           // the part it is on, or 0, and where that was for the player who fired
        public Vec PartAt; public Rot PartTurn = new Rot(0, 0, 0, 1);

        // As it is for somebody who sees that part there. Others see it a moment later, and what drifts at 5 m/s is half a metre further by then.
        public CutFlash On(Vec at, Rot turn)
        {
            var by = turn * PartTurn.Back; Func<Vec, Vec> moved = p => at.Add(by.Of(p.Minus(PartAt)));
            return new CutFlash { Visit = Visit, Seconds = Seconds, FromA = moved(FromA), ToA = moved(ToA), FromB = moved(FromB), ToB = moved(ToB), Part = Part, PartAt = at, PartTurn = turn };
        }

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write(Seconds); FromA.Write(w); ToA.Write(w); FromB.Write(w); ToB.Write(w);
                w.Write(Part); PartAt.Write(w); w.Write((float)PartTurn.X); w.Write((float)PartTurn.Y); w.Write((float)PartTurn.Z); w.Write((float)PartTurn.W);
            });
        }

        public static CutFlash From(byte[] body)
        {
            var flash = Wire.Parse(body, r => new CutFlash { Visit = r.ReadInt32(), Seconds = r.ReadSingle(), FromA = Vec.Read(r), ToA = Vec.Read(r), FromB = Vec.Read(r), ToB = Vec.Read(r),
                Part = r.ReadUInt64(), PartAt = Vec.Read(r), PartTurn = new Rot(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) });
            var t = flash.PartTurn; var length = Math.Sqrt(t.X * t.X + t.Y * t.Y + t.Z * t.Z + t.W * t.W);
            if (!(flash.Seconds > 0 && flash.Seconds <= 5 && length > 0.9 && length < 1.1)) throw new InvalidDataException("Bad cut flash");
            return flash;
        }
    }

    // An explosion on the host's PC, for the others to see and hear. What it does to the ship comes separately.
    public sealed class Blast
    {
        public int Visit;
        public int[] Effect = new int[4];   // the game's own name for it
        public Vec At, Size;
        public float Push, Reach;          // how hard it pushes players, and how far away
        public float Hurt, HurtReach;      // the health it takes from a player (the game's own number, below 0), and how far away
        public int[] HurtKind = new int[4];   // the game's own kind of damage
        public Element Splash;             // it also freezes players, sets them on fire or gives them a shock
        public float SplashReach;

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); foreach (var n in Effect) w.Write(n); At.Write(w); Size.Write(w); w.Write(Push); w.Write(Reach); w.Write(Hurt); w.Write(HurtReach); foreach (var n in HurtKind) w.Write(n); w.Write((byte)Splash); w.Write(SplashReach); }); }

        public static Blast From(byte[] body)
        {
            var blast = Wire.Parse(body, r => new Blast { Visit = r.ReadInt32(), Effect = new[] { r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32() }, At = Vec.Read(r), Size = Vec.Read(r), Push = r.ReadSingle(), Reach = r.ReadSingle(),
                Hurt = r.ReadSingle(), HurtReach = r.ReadSingle(), HurtKind = new[] { r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32() }, Splash = (Element)r.ReadByte(), SplashReach = r.ReadSingle() });
            if (blast.Splash >= Element.Unknown || !(blast.SplashReach >= 0 && blast.SplashReach <= 100)) throw new InvalidDataException("Bad splash");
            if (!Vec.Sane(blast.Push) || !(blast.Reach >= 0 && blast.Reach < 1000)) throw new InvalidDataException("Bad explosion");
            if (!(blast.Hurt > -1000 && blast.Hurt < 1000) || !(blast.HurtReach >= 0 && blast.HurtReach < 1000)) throw new InvalidDataException("Bad explosion damage");
            return blast;
        }
    }

    // A ping: this player points at a part, or at a place when Part is 0. Off: they took it back.
    public sealed class Mark
    {
        public int Visit;
        public bool On;
        public RopeEnd At;

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(On); At.Write(w); }); }
        public static Mark From(byte[] body) { return Wire.Parse(body, r => new Mark { Visit = r.ReadInt32(), On = r.ReadBoolean(), At = RopeEnd.Read(r) }); }
    }

    // The sender broke free from the players who had them on a grapple: one bit for each player number.
    // A player holding another with the grapple threw them, or pushed them with the grapple's area push (Push): the thrown
    // player's own game sends them off.
    public sealed class Launch
    {
        // How fast a push goes: the host's speed when fully charged (1), a part of it for a tap or without the game's charging upgrade (0).
        public static float SpeedAt(float most, float charge) { var tap = Dials.Throw.Tap / 100; return most * (tap + (1 - tap) * (charge >= 1 ? 1 : charge > 0 ? charge : 0)); }
        // What the one pushed makes of it: never more than the host allows, whatever the message says.
        public static float Limited(float speed, float most) { return Math.Min(speed, most); }

        public int Visit;
        public byte Victim;
        public Vec Way;        // where to, of length 1
        public float Speed;    // m/s, added to how they move
        public bool Push;      // the area push, not a throw of someone held
        public byte Name;      // which throw it is (Flung.Name). Their next position says it back (Posed.Took)

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Victim); w.Write(Way.X); w.Write(Way.Y); w.Write(Way.Z); w.Write(Speed); w.Write(Push); w.Write(Name); }); }
        public static Launch From(byte[] body)
        {
            var l = Wire.Parse(body, r => new Launch { Visit = r.ReadInt32(), Victim = r.ReadByte(), Way = new Vec(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), Speed = r.ReadSingle(), Push = r.ReadBoolean(), Name = r.ReadByte() });
            var length = Math.Sqrt(l.Way.X * l.Way.X + l.Way.Y * l.Way.Y + l.Way.Z * l.Way.Z);
            if (l.Victim >= Session.MaxPlayers || !(length > 0.9 && length < 1.1) || !(l.Speed >= 0 && l.Speed <= Dials.Throw.Speed.Most)) throw new InvalidDataException("Bad launch");
            return l;
        }
    }

    // A player tethered by another. Sent by the one who placed it, again every few seconds while it holds, and Off when they
    // let go; or by the one tethered, with Broke, when they break free. The other end is a point on a part, or another player.
    public sealed class Leash
    {
        public const byte NoPlayer = 255;

        // How hard it pulls now, in m/s2: strength 1 is the usual pull, going is how fast the player already moves toward the far end, step the time between two steps of the physics.
        public static float PullAt(float distance, float going, float strength, float step)
        {
            if (distance <= Dials.Tether.Slack) return 0;
            var missing = Math.Min(Dials.Tether.Fastest * strength, (distance - Dials.Tether.Slack) * Dials.Tether.Eager) - going;
            return missing <= 0 ? 0 : Math.Min(missing / step, Dials.Tether.Pull * strength);   // a tether can't push
        }

        public int Visit;
        public byte Owner, Victim, OtherPlayer = NoPlayer;
        public RopeEnd Anchor;
        public bool On, Broke;
        public ushort Number;                                      // which tether it is: its owner counts them up. An old "it is still on" doesn't tie anybody up again
        public static bool Newer(ushort a, ushort b) { return (short)(ushort)(a - b) > 0; }

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Owner); w.Write(Victim); w.Write(OtherPlayer); Anchor.Write(w); w.Write(On); w.Write(Broke); w.Write(Number); }); }
        public static Leash From(byte[] body)
        {
            var l = Wire.Parse(body, r => new Leash { Visit = r.ReadInt32(), Owner = r.ReadByte(), Victim = r.ReadByte(), OtherPlayer = r.ReadByte(), Anchor = RopeEnd.Read(r), On = r.ReadBoolean(), Broke = r.ReadBoolean(), Number = r.ReadUInt16() });
            if (l.Owner >= Session.MaxPlayers || l.Victim >= Session.MaxPlayers || (l.OtherPlayer != NoPlayer && (l.OtherPlayer >= Session.MaxPlayers || l.OtherPlayer == l.Victim)) || (l.On && l.Broke)
                || !Vec.Sane(l.Anchor.Point.X) || !Vec.Sane(l.Anchor.Point.Y) || !Vec.Sane(l.Anchor.Point.Z)) throw new InvalidDataException("Bad tether");
            return l;
        }
    }

    public sealed class Freed
    {
        public int Visit;
        public byte Holders;

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Holders); }); }
        public static Freed From(byte[] body)
        {
            var freed = Wire.Parse(body, r => new Freed { Visit = r.ReadInt32(), Holders = r.ReadByte() });
            if (freed.Holders == 0 || freed.Holders >= 1 << Session.MaxPlayers) throw new InvalidDataException("Bad escape");
            return freed;
        }
    }

    // How far someone is with the list of things to test: one bit for each.
    public sealed class Checks
    {
        public uint Done, Bad;
        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Done); w.Write(Bad); }); }
        public static Checks From(byte[] body)
        {
            var checks = Wire.Parse(body, r => new Checks { Done = r.ReadUInt32(), Bad = r.ReadUInt32() });
            if ((checks.Done & checks.Bad) != 0) throw new InvalidDataException("Bad checklist");
            return checks;
        }
    }

    // The stickers on someone's tools, by the names in the game's files. Sent when they change and again when someone joins.
    public sealed class Stickers
    {
        public const int Max = 32, MaxName = 80;   // the game has 19 places
        public Dictionary<string, string> Worn = new Dictionary<string, string>();   // place, sticker

        public byte[] ToBytes()
        {
            var pairs = Worn.Where(p => Fits(p.Key) && Fits(p.Value)).OrderBy(p => p.Key, StringComparer.Ordinal).Take(Max).ToArray();
            return Wire.Write(w => { w.Write((byte)pairs.Length); foreach (var p in pairs) { w.Write(p.Key); w.Write(p.Value); } });
        }

        static bool Fits(string name) { return !string.IsNullOrEmpty(name) && Wire.Text(name, MaxName) == name; }

        public static Stickers From(byte[] body)
        {
            if (body.Length > 1 + Max * 2 * (2 + MaxName * 4)) throw new InvalidDataException("Too many stickers");
            return Wire.Parse(body, r =>
            {
                var s = new Stickers();
                var count = r.ReadByte();
                if (count > Max) throw new InvalidDataException("Too many stickers");
                for (var i = 0; i < count; i++)
                {
                    var place = r.ReadString();
                    var name = r.ReadString();
                    if (!Fits(place) || !Fits(name) || s.Worn.ContainsKey(place)) throw new InvalidDataException("Bad sticker");
                    s.Worn[place] = name;
                }
                return s;
            });
        }
    }

    // Mashing a key to get off a grapple. How long that takes: Dials.Grapple. Holding the key does nothing.
    public sealed class Struggle
    {
        readonly Queue<double> mTaps = new Queue<double>();
        double mNow;

        public double Progress { get; private set; }
        public int Taps { get; private set; }

        public void Tap() { mTaps.Enqueue(mNow); Taps++; }

        // Whether the key is down, every frame. One already down when it starts has to be let go first.
        bool mDown = true;
        public void Key(bool down) { if (down && !mDown) Tap(); mDown = down; }

        // True once free.
        public bool Step(double seconds)
        {
            mNow += seconds;
            while (mTaps.Count > 0 && mNow - mTaps.Peek() > 1) mTaps.Dequeue();
            double slow = Dials.Grapple.TapsSlow, fast = Dials.Grapple.TapsFast, least = 1.0 / Dials.Grapple.FreeSlow, most = 1.0 / Dials.Grapple.FreeFast;
            var speed = mTaps.Count < slow ? Dials.Grapple.Drain / -100.0 : least + (most - least) * Math.Min(1, (mTaps.Count - slow) / (fast - slow));
            Progress = Math.Max(0, Math.Min(1, Progress + speed * seconds));
            return Progress >= 1;
        }

        public void Reset() { mTaps.Clear(); Progress = 0; Taps = 0; mDown = true; }
    }

    // Something a player set off that everyone should hear. Say: a spoken line. Hush: stop a speaker.
    public enum Sounds : byte { Say = 1, Hush }

    public sealed class Sound
    {
        public int Visit;
        public Sounds Kind;
        public string[] Keys = new string[0], Values = new string[0];   // Say: which line. Hush: the speaker
        public uint Id;   // Say: the recording

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write((byte)Kind); w.Write(Id);
                w.Write((byte)Keys.Length); for (var i = 0; i < Keys.Length; i++) { w.Write(Keys[i]); w.Write(Values[i]); }
            });
        }

        public static Sound From(byte[] body)
        {
            if (body.Length > 2000) throw new InvalidDataException("Bad sound");
            var s = Wire.Parse(body, r =>
            {
                var x = new Sound { Visit = r.ReadInt32(), Kind = (Sounds)r.ReadByte(), Id = r.ReadUInt32() };
                var n = r.ReadByte(); if (n > 8) throw new InvalidDataException("Bad sound");
                x.Keys = new string[n]; x.Values = new string[n];
                for (var i = 0; i < n; i++) { x.Keys[i] = r.ReadString(); x.Values[i] = r.ReadString(); }
                return x;
            });
            if (s.Kind < Sounds.Say || s.Kind > Sounds.Hush || s.Keys.Concat(s.Values).Any(t => t.Length > 120) || s.Keys.Length == 0) throw new InvalidDataException("Bad sound");
            return s;
        }

        public string Line { get { return string.Join(", ", Keys.Select((k, i) => k + "=" + Values[i]).ToArray()); } }
    }

    public enum Rope : byte { None, Flying, Hooked }

    // Where a grapple or tether holds on: measured from a part of the ship, or from the bay when Part is 0.
    public struct RopeEnd
    {
        public ulong Part;
        public Vec Point, Normal;

        public void Write(BinaryWriter w) { w.Write(Part); Point.Write(w); Normal.Write(w); }
        public static RopeEnd Read(BinaryReader r) { return new RopeEnd { Part = r.ReadUInt64(), Point = Vec.Read(r), Normal = Vec.Read(r) }; }
        public bool Like(RopeEnd o) { return Part == o.Part && Point.Apart(o.Point) < 0.02f && Normal.Apart(o.Normal) < 0.05f; }
    }

    // All tethers one player has out, for the others to see. Sent when they change, and now and then for newcomers.
    public sealed class Ropes
    {
        public const int Max = 64;
        public int Visit;
        public RopeEnd[] From = new RopeEnd[0], To = new RopeEnd[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write((byte)From.Length); for (var i = 0; i < From.Length; i++) { From[i].Write(w); To[i].Write(w); } }); }

        public static Ropes Read(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var ropes = new Ropes { Visit = r.ReadInt32() };
                var count = r.ReadByte();
                if (count > Max) throw new InvalidDataException("Too many tethers");
                ropes.From = new RopeEnd[count]; ropes.To = new RopeEnd[count];
                for (var i = 0; i < count; i++) { ropes.From[i] = RopeEnd.Read(r); ropes.To[i] = RopeEnd.Read(r); }
                return ropes;
            });
        }

        public bool Like(Ropes o)
        {
            if (o == null || o.Visit != Visit || o.From.Length != From.Length) return false;
            for (var i = 0; i < From.Length; i++) if (!From[i].Like(o.From[i]) || !To[i].Like(o.To[i])) return false;
            return true;
        }
    }

    public enum Gone : byte { Destroyed, Furnace, Processor, Barge }

    // From the host: parts that were burned away, destroyed or salvaged.
    public sealed class PartsGone
    {
        public int Visit, Step;
        public Gone Why;
        public ulong[] Parts = new ulong[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Step); w.Write((byte)Why); w.Write(Parts.Length); foreach (var p in Parts) w.Write(p); }); }

        public static PartsGone From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var gone = new PartsGone { Visit = r.ReadInt32(), Step = r.ReadInt32(), Why = (Gone)r.ReadByte() };
                var count = r.ReadInt32();
                if (gone.Why > Gone.Barge || count < 1 || count != (body.Length - 13) / 8) throw new InvalidDataException("Bad list of lost parts");
                gone.Parts = new ulong[count];
                for (var i = 0; i < count; i++) gone.Parts[i] = r.ReadUInt64();
                return gone;
            });
        }
    }

    // Parts that are joined move as one, so only one part of each group is named.
    // Parts says how many there are in the group; 0 means this part has joined another group, so forget about it.
    // Where the named part of a group is and how it is turned, and how the group moves: its middle goes at Speed, and it turns
    // around that by Spin. Middle is where that lies, in the named part's own space. The message is Travel.
    public struct Move { public ulong Part; public int Parts; public Vec At; public float Qx, Qy, Qz, Qw; public Vec Speed, Spin, Middle;
        public int Shape;       // the last change to the ship that this fits: from the host, the one since which the group has these parts; from a joining player, the last one it has made
        public int Turn;        // how often groups had changed hands when this one last did (Owners.cs): what was said before that says nothing any more
        public byte Flags; }    // see Travel

    // Which parts are joined to one. A joining player asks with an empty list; the host answers with every part in that group.
    // Someone pressed a switch. Step is the game's own number for what happened: starting to press, or done.
    public sealed class Use
    {
        public int Visit;
        public ulong Part;
        public uint Which;
        public byte Step, Player;

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Part); w.Write(Which); w.Write(Step); w.Write(Player); }); }

        public static Use From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var use = new Use { Visit = r.ReadInt32(), Part = r.ReadUInt64(), Which = r.ReadUInt32(), Step = r.ReadByte(), Player = r.ReadByte() };
                if (use.Part == 0 || use.Step > 5) throw new InvalidDataException("Bad switch");
                return use;
            });
        }
    }

    public struct SwitchState { public ulong Part; public uint Which; public byte Known, On; }

    // From the host: which doors should be open and which rooms should have air, by the switch that changes them.
    public sealed class Switched
    {
        public const int Max = 500;
        public int Visit;
        public SwitchState[] States = new SwitchState[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write((ushort)States.Length); foreach (var s in States) { w.Write(s.Part); w.Write(s.Which); w.Write(s.Known); w.Write(s.On); } }); }

        public static Switched From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var it = new Switched { Visit = r.ReadInt32() };
                var count = r.ReadUInt16();
                if (count > Max) throw new InvalidDataException("Too many switches");
                it.States = new SwitchState[count];
                for (var i = 0; i < count; i++) it.States[i] = new SwitchState { Part = r.ReadUInt64(), Which = r.ReadUInt32(), Known = r.ReadByte(), On = r.ReadByte() };
                return it;
            });
        }
    }

    public enum RoomAir : byte { None, Air, Hole, Unsure }   // Unsure is never sent

    public struct RoomNow { public Vec At; public RoomAir Air; }

    // From the host: which rooms have air or are getting it, which have none, and which are open to space. A room goes by where
    // it was when the ship loaded.
    public sealed class RoomsNow
    {
        public const int Max = 1000;
        const int Size = 13;
        public int Visit;
        public RoomNow[] Rooms = new RoomNow[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write((ushort)Rooms.Length); foreach (var r in Rooms) { r.At.Write(w); w.Write((byte)r.Air); } }); }

        public static RoomsNow From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var it = new RoomsNow { Visit = r.ReadInt32() };
                var count = r.ReadUInt16();
                if (count > Max || count != (body.Length - 6) / Size) throw new InvalidDataException("Bad list of rooms");
                it.Rooms = new RoomNow[count];
                for (var i = 0; i < count; i++)
                {
                    it.Rooms[i] = new RoomNow { At = Vec.Read(r), Air = (RoomAir)r.ReadByte() };
                    if (it.Rooms[i].Air >= RoomAir.Unsure) throw new InvalidDataException("Bad air");
                }
                return it;
            });
        }
    }

    // From the host: every part that is on fire, and every part that is live. Both may be empty.
    public sealed class HazardsNow
    {
        public const int Max = 2000;
        public int Visit;
        public ulong[] Burning = new ulong[0], Live = new ulong[0];

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write((ushort)Burning.Length); w.Write((ushort)Live.Length);
                foreach (var n in Burning) w.Write(n);
                foreach (var n in Live) w.Write(n);
            });
        }

        public static HazardsNow From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var it = new HazardsNow { Visit = r.ReadInt32() };
                int burning = r.ReadUInt16(), live = r.ReadUInt16();
                if (burning > Max || live > Max || burning + live != (body.Length - 8) / 8) throw new InvalidDataException("Bad list of fires");
                it.Burning = new ulong[burning]; it.Live = new ulong[live];
                for (var i = 0; i < burning; i++) it.Burning[i] = r.ReadUInt64();
                for (var i = 0; i < live; i++) it.Live[i] = r.ReadUInt64();
                return it;
            });
        }
    }

    public sealed class Together
    {
        public int Visit;
        public ulong Part;
        public ulong[] Parts = new ulong[0];

        public byte[] ToBytes() { return Wire.Write(w => { w.Write(Visit); w.Write(Part); w.Write(Parts.Length); foreach (var p in Parts) w.Write(p); }); }

        public static Together From(byte[] body)
        {
            return Wire.Parse(body, r =>
            {
                var it = new Together { Visit = r.ReadInt32(), Part = r.ReadUInt64() };
                var count = r.ReadInt32();
                if (it.Part == 0 || count < 0 || count != (body.Length - 16) / 8) throw new InvalidDataException("Bad list of joined parts");
                it.Parts = new ulong[count];
                for (var i = 0; i < count; i++) it.Parts[i] = r.ReadUInt64();
                if (count > 0 && !it.Parts.Contains(it.Part)) throw new InvalidDataException("A part that isn't in its own group");
                return it;
            });
        }

        // What to take loose here so that the host's group is on its own. These parts stay joined to each other. Empty if it already is.
        // Either side of the join will do, so it is the smaller one.
        public static ulong[] Loosen(ulong[] here, ulong[] hosts)
        {
            var theirs = new HashSet<ulong>(hosts);
            var inside = here.Where(theirs.Contains).ToArray();
            if (inside.Length == 0 || inside.Length == here.Length) return new ulong[0];
            return inside.Length * 2 <= here.Length ? inside : here.Where(n => !theirs.Contains(n)).ToArray();
        }
    }

    // Names that are the same on every PC. Parts the ship came with have one from the game; a piece's
    // name follows from the part it was cut from and its place among the pieces.
    public static class PartNames
    {
        static ulong Mix(ulong parent, int index, byte kind)
        {
            unchecked
            {
                var hash = 14695981039346656037UL;   // FNV-1a
                for (var i = 0; i < 8; i++) hash = (hash ^ (byte)(parent >> (8 * i))) * 1099511628211UL;
                for (var i = 0; i < 4; i++) hash = (hash ^ (byte)(index >> (8 * i))) * 1099511628211UL;
                hash = (hash ^ kind) * 1099511628211UL;
                return hash == 0 ? 1 : hash;   // 0 means "no name"
            }
        }

        public static ulong Piece(ulong parent, int index) { return Mix(parent, index, 1); }

        // In case the game gives several parts the same id, the host's list decides which is which.
        public static ulong[] Host(Part[] parts)
        {
            var seen = new Dictionary<ulong, int>();
            return parts.Select(p =>
            {
                int n;
                seen.TryGetValue(p.Id, out n);
                seen[p.Id] = n + 1;
                return n == 0 ? p.Id : Mix(p.Id, n, 2);
            }).ToArray();
        }

        // The host's names for our own parts, 0 for any the host doesn't have.
        public static ulong[] Join(Part[] host, Part[] mine)
        {
            var names = Host(host);
            var left = Enumerable.Range(0, host.Length).GroupBy(i => host[i].Id).ToDictionary(g => g.Key, g => g.ToList());
            var result = new ulong[mine.Length];
            for (var i = 0; i < mine.Length; i++)
            {
                List<int> same;
                if (!left.TryGetValue(mine[i].Id, out same) || same.Count == 0) continue;
                var best = same[0];
                foreach (var j in same) if (Far(host[j], mine[i]) < Far(host[best], mine[i])) best = j;
                same.Remove(best);
                result[i] = names[best];
            }
            return result;
        }

        static double Far(Part a, Part b) { double x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z; return x * x + y * y + z * z; }
    }

    // The numbered changes to one ship. The host keeps them all, for players who join later.
    public sealed class ShipLog
    {
        public readonly int Visit;
        public int Steps { get; private set; }
        readonly List<KeyValuePair<Msg, byte[]>> mAll = new List<KeyValuePair<Msg, byte[]>>();

        public ShipLog(int visit) { Visit = visit; }

        // Host: keeps a change made with the next number, and returns it for sending.
        public byte[] Add(Msg type, Func<int, byte[]> make)
        {
            var body = make(Steps + 1);
            Steps++;
            mAll.Add(new KeyValuePair<Msg, byte[]>(type, body));
            return body;
        }

        // Joining: keeps a change that was taken (Row.cs), in case this player hosts later.
        public void Keep(Msg type, byte[] body) { mAll.Add(new KeyValuePair<Msg, byte[]>(type, body)); Steps++; }

        // All of them, or from this number on.
        public KeyValuePair<Msg, byte[]>[] All(int from = 1) { return mAll.Skip(from - 1).ToArray(); }
    }
}
