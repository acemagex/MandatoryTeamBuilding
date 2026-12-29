// What the PCs tell each other of the dead: how a body begins, each further cut in the host's order, and where its pieces are. Which pieces there are nobody has to say, as every
// PC works that out of the cuts (BodyPiece). The half that needs the game is Ship\SharedBodies.cs. No game code here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    // A pose without its fingers, in 150 bytes.
    public static class PackedPose
    {
        static readonly int[] sBones = Enumerable.Range(0, Bones.Count).Where(b => !Bones.IsFinger(b)).ToArray();

        public static Vec V(P3 p) => new Vec(p.X, p.Y, p.Z);
        public static P3 P(Vec v) => new P3(v.X, v.Y, v.Z);
        public static Rot R(Q4 q) => new Rot(q.X, q.Y, q.Z, q.W);
        public static Q4 Q(Rot r) => new Q4((float)r.X, (float)r.Y, (float)r.Z, (float)r.W);

        public static void Write(BinaryWriter w, Q4 turn) { var bits = Brief.Quarter(R(turn)); w.Write((uint)bits); w.Write((ushort)(bits >> 32)); }
        public static Q4 ReadTurn(BinaryReader r) { ulong low = r.ReadUInt32(), high = r.ReadUInt16(); return Q(Brief.Quarter(low | high << 32)); }

        public static void Write(BinaryWriter w, BodyPose pose) { foreach (var b in sBones) Write(w, pose.Turn[b]); V(pose.Move).Write(w); }
        public static BodyPose Read(BinaryReader r) { var pose = new BodyPose(); foreach (var b in sBones) pose.Turn[b] = ReadTurn(r); pose.Move = P(Vec.Read(r)); return pose; }
    }

    // A player to all: they have died, and this is how their body begins. Or Back: they live again, so they are to be seen again.
    public sealed class Fallen
    {
        public const byte NoBone = 255;

        public int Visit, Number;            // Number: of this death. With the player it is the body's name
        public bool Back;
        public byte Mover;                   // whose PC moves the body at first
        public HurtCause Cause; public byte Bone = NoBone; public P3 At, Way;   // the hit that killed them, as that bone sees it. NoBone: only limp
        public P3 Speed, Spin;               // m/s, and radians a second
        public Fate Fate = Fate.Whole;       // what the death has made of the body. Stiff and flat only with a pose
        public BodyPose Pose; public P3 Place; public Q4 Facing = Q4.None;      // no pose: that PC can't make a body, and the others take the one that they see

        public byte[] ToBytes() => Wire.Write(w =>
        {
            w.Write(Visit); w.Write(Number); w.Write((byte)((Back ? 1 : 0) | (Pose != null ? 2 : 0))); if (Back) return;
            w.Write(Mover); w.Write((byte)Cause); w.Write(Bone); PackedPose.V(At).Write(w); PackedPose.V(Way).Write(w); PackedPose.V(Speed).Write(w); PackedPose.V(Spin).Write(w); Fate.Write(w);
            if (Pose == null) return;
            PackedPose.V(Place).Write(w); PackedPose.Write(w, Facing); PackedPose.Write(w, Pose);
        });

        public static Fallen From(byte[] body) => Wire.Parse(body, r =>
        {
            var f = new Fallen { Visit = r.ReadInt32(), Number = r.ReadInt32() }; var bits = r.ReadByte(); if (bits > 2) throw new InvalidDataException("Bad death");
            if (f.Back = bits == 1) return f;
            f.Mover = r.ReadByte(); f.Cause = (HurtCause)r.ReadByte(); f.Bone = r.ReadByte(); f.At = PackedPose.P(Vec.Read(r)); f.Way = PackedPose.P(Vec.Read(r)); f.Speed = PackedPose.P(Vec.Read(r)); f.Spin = PackedPose.P(Vec.Read(r)); f.Fate = Fate.Read(r);
            if (f.Mover >= Session.MaxPlayers || f.Cause > HurtCause.LimbOff || (f.Bone >= Bones.Count && f.Bone != NoBone) || !HitRules.Near(PackedPose.V(f.At))) throw new InvalidDataException("Bad death");
            if (f.Bone != NoBone && !(f.Way.Length > 0.9f && f.Way.Length < 1.1f)) throw new InvalidDataException("Bad direction");
            if (bits == 2) { f.Place = PackedPose.P(Vec.Read(r)); f.Facing = PackedPose.ReadTurn(r); f.Pose = PackedPose.Read(r); }
            return f;
        });
    }

    public enum CutKind : byte { Hole, Limb, InTwo, Torn, Furnace, Processor, Thawed }   // furnace and processor: a machine has taken the whole piece, and nothing is left of it. Thawed: no cut at all, but a frozen piece that bends again

    // Something done to a body that lies there. Whoever does it asks the host, and the host tells everybody, also the one who asked. So all make the same cuts in the same order, each of
    // them only when that comes, and nobody has to say what came of it.
    public sealed class BodyCut
    {
        public int Visit, Number;            // Number: as in Fallen, or below 0 for a limb of somebody who lives on: Loose
        public byte Player;
        public CutKind Is;
        public bool Same;                    // made by the same swing as the one before, so it doesn't count as another cut
        public byte Bone; public P3 At;      // a place on the piece that it is about, as that bone sees it. A limb comes off where the plane says, and doesn't need it
        public P3 Way; public float Away;    // the way of the beam, or the plane: of a limb as its bone sees it, and of a cut in two in the space of the pose
        public BodyPose Pose;                // how the piece lay then, for a cut in two: the bones that lie beyond the plane go with the first half
        public ushort Joints;                // for torn limbs: a bit for each of Wound.Tears
        public bool ByMachine => Is == CutKind.Furnace || Is == CutKind.Processor;

        // The number of a loose limb: by the wound that took it off.
        public static int Loose(int wound) => -1 - wound;

        public byte[] ToBytes() => Wire.Write(w =>
        {
            w.Write(Visit); w.Write(Number); w.Write(Player); w.Write((byte)((int)Is | (Same ? 8 : 0))); w.Write(Bone); PackedPose.V(At).Write(w); PackedPose.V(Way).Write(w); w.Write(Away); w.Write(Joints);
            if (Is == CutKind.InTwo) PackedPose.Write(w, Pose);
        });

        public static BodyCut From(byte[] body) => Wire.Parse(body, r =>
        {
            var c = new BodyCut { Visit = r.ReadInt32(), Number = r.ReadInt32(), Player = r.ReadByte() }; var bits = r.ReadByte(); c.Is = (CutKind)(bits & 7); c.Same = (bits & 8) != 0;
            c.Bone = r.ReadByte(); c.At = PackedPose.P(Vec.Read(r)); c.Way = PackedPose.P(Vec.ReadDirection(r)); c.Away = r.ReadSingle(); c.Joints = r.ReadUInt16(); if (c.Is == CutKind.InTwo) c.Pose = PackedPose.Read(r);
            if (bits > 15 || c.Is > CutKind.Thawed || c.Player >= Session.MaxPlayers || c.Bone >= Bones.Count || !HitRules.Near(PackedPose.V(c.At)) || !(Math.Abs(c.Away) < 10) || c.Joints >> Wound.Tears.Length != 0) throw new InvalidDataException("Bad cut of a body");
            return c;
        });

        public int[] Torn => Enumerable.Range(0, Wound.Tears.Length).Where(i => (Joints >> i & 1) != 0).Select(i => Wound.Tears[i]).ToArray();
    }

    // Which piece of which body. The same on every PC, whoever holds it and whatever was cut off it: its lowest bone, and where along that one it begins, as a limb can be in two or more.
    public struct PieceName : IEquatable<PieceName>
    {
        public int Number; public byte Player, Bone, From;

        public static PieceName Of(int player, int number, BodyPiece piece)
        {
            var bone = 0; while (bone < Bones.Count - 1 && !piece.Has(bone)) bone++;
            return new PieceName { Player = (byte)player, Number = number, Bone = (byte)bone, From = (byte)Math.Round(piece.From(bone) * 200) };
        }

        // The same piece, as two PCs may name it: whoever dies has their own pose to cut, and the others have it from a message, so the place can round to the next number.
        public bool Is(PieceName other) => Number == other.Number && Player == other.Player && Bone == other.Bone && Math.Abs(From - other.From) <= 1;
        public bool Equals(PieceName other) => Number == other.Number && Player == other.Player && Bone == other.Bone && From == other.From;
        public override bool Equals(object other) => other is PieceName name && Equals(name);
        public override int GetHashCode() => unchecked(((Number * 31 + Player) * 31 + Bone) * 31 + From);
        public override string ToString() => "player " + Player + "'s body " + Number + " from " + Bones.Names[Bone] + (From > 0 ? " at " + From / 2 + "%" : "");
    }

    // Whoever moves a piece to all: where each of its limbs is. It may get lost, and is said again in a moment, but the last one, when it has come to rest, arrives for certain.
    public sealed class BodyMoves
    {
        public int Visit; public PieceName Piece;
        public ushort Turn;                  // one more each time that somebody else takes it over. The highest one counts, and of two the lower player
        public bool Rests;
        public int Limbs;                    // a bit for each limb that it has
        public double When;                  // the session's time
        public Brief[] At;                   // for each of those limbs, the lowest first: the middle of its weight, and how the bone that carries it is turned

        public byte[] ToBytes()
        {
            var head = Wire.Write(w => { w.Write(Visit); w.Write(Piece.Number); w.Write(Piece.Player); w.Write(Piece.Bone); w.Write(Piece.From); w.Write(Turn); w.Write((ushort)(Limbs | (Rests ? 0x8000 : 0))); w.Write(When); });
            var body = new byte[head.Length + At.Length * Brief.Size]; head.CopyTo(body, 0);
            for (var i = 0; i < At.Length; i++) At[i].Write(body, head.Length + i * Brief.Size);
            return body;
        }

        public static BodyMoves From(byte[] body) => Wire.Parse(body, r =>
        {
            var m = new BodyMoves { Visit = r.ReadInt32(), Piece = new PieceName { Number = r.ReadInt32(), Player = r.ReadByte(), Bone = r.ReadByte(), From = r.ReadByte() }, Turn = r.ReadUInt16() };
            int bits = r.ReadUInt16(); m.Rests = (bits & 0x8000) != 0; m.Limbs = bits & 0x7FFF; m.When = r.ReadDouble();
            if (m.Piece.Player >= Session.MaxPlayers || m.Piece.Bone >= Bones.Count || m.Limbs == 0 || m.Limbs > ShipCoop.Limbs.All || !HitRules.Time(m.When)) throw new InvalidDataException("Bad place of a body");
            var count = 0; for (var i = 0; i < ShipCoop.Limbs.Count; i++) if (ShipCoop.Limbs.Has(m.Limbs, i)) count++;
            var rest = r.ReadBytes(count * Brief.Size); if (rest.Length != count * Brief.Size) throw new InvalidDataException("Message is too short");
            m.At = new Brief[count]; for (var i = 0; i < count; i++) m.At[i] = Brief.Read(rest, i * Brief.Size);
            return m;
        });
    }

    // One piece as this PC knows it: who moves it for the others, and where that one said that it is.
    public sealed class BodyTrack
    {
        const int Most = 16;             // places that wait for their moment: more than a second
        const double Ahead = 0.2;        // seconds that it goes on by itself when nothing comes
        const double Starts = 0.1;       // seconds: how long before the first news after a rest it set off

        readonly List<BodyMoves> mSaid = new List<BodyMoves>();   // the oldest first

        public int Mover { get; private set; }
        public ushort Turn { get; private set; }
        public bool Known => mSaid.Count > 0;

        public BodyTrack(int mover, ushort turn = 0) { Mover = mover; Turn = turn; }

        // This player moves it from now on.
        public void Take(int player) { Mover = player; Turn++; mSaid.Clear(); }

        // It has other limbs than before, so what was said until now is about something else.
        public void Cut() { mSaid.Clear(); }

        // limbs: those that the piece has here. False when it doesn't count: somebody else has it by now, or it isn't cut the same way here, yet or any more.
        public bool Hear(int from, BodyMoves said, int limbs)
        {
            var later = (short)(said.Turn - Turn); if (later < 0 || (later == 0 && from > Mover)) return false;
            if (later > 0 || from != Mover) { Mover = from; Turn = said.Turn; mSaid.Clear(); }
            if (said.Limbs != limbs) return false;
            if (mSaid.Count > 0 && mSaid[0].Limbs != said.Limbs) mSaid.Clear();   // from before it lost a limb: places of different limbs don't go together
            var at = mSaid.Count; while (at > 0 && mSaid[at - 1].When > said.When) at--;
            if (at > 0 && mSaid[at - 1].When == said.When) return false;
            mSaid.Insert(at, said); if (mSaid.Count > Most) mSaid.RemoveAt(0);
            return true;
        }

        // Where its limbs are at that moment, in the order of the message. rests: they stay there. False when nobody has said anything.
        public bool At(double when, Brief[] into, out bool rests)
        {
            rests = false; if (mSaid.Count == 0) return false;
            while (mSaid.Count > 1 && mSaid[1].When <= when) mSaid.RemoveAt(0);
            var a = mSaid[0]; var b = mSaid.Count > 1 ? mSaid[1] : null; var passed = when - a.When;
            if (passed <= 0 || (b == null && a.Rests)) { rests = a.Rests; Array.Copy(a.At, into, a.At.Length); return true; }
            if (b == null) { var on = Math.Min(passed, Ahead); for (var i = 0; i < a.At.Length; i++) { into[i] = a.At[i]; into[i].At = a.At[i].At.Add(a.At[i].Speed.Times(on)); into[i].Turn = Rot.By(a.At[i].Spin, on) * a.At[i].Turn; } return true; }
            var begins = a.Rests ? Math.Max(a.When, b.When - Starts) : a.When; var takes = b.When - begins; var part = Math.Max(0, (when - begins) / takes);
            for (var i = 0; i < a.At.Length; i++)
            {
                Vec way = b.At[i].At.Minus(a.At[i].At), turn = a.At[i].Turn.To(b.At[i].Turn);
                into[i] = new Brief { At = a.At[i].At.Add(way.Times(part)), Turn = a.At[i].Turn.Turned(turn.Times(part)).Unit(), Speed = part > 0 ? way.Times(1 / takes) : new Vec(), Spin = part > 0 ? turn.Times(1 / takes) : new Vec() };
            }
            return true;
        }
    }

    // The cuts that the host has ordered, one after the other. One can come a moment before the news that its body lies there, which waits until this player sees them die. A body from before is still
    // being made again here for a while (KeptBody.cs), and its cuts wait as long as that takes.
    public sealed class CutsToCome
    {
        public const double Longest = 3;     // seconds. By then that body never comes: this PC can't make it
        readonly List<KeyValuePair<double, BodyCut>> mAll = new List<KeyValuePair<double, BodyCut>>();

        public int Count => mAll.Count;
        public void Add(double now, BodyCut cut) { mAll.Add(new KeyValuePair<double, BodyCut>(now, cut)); }
        public void Clear() { mAll.Clear(); }
        public void Drop(Func<BodyCut, bool> which) { mAll.RemoveAll(p => which(p.Value)); }

        // The next one whose body is here. Those of one body stay in their order, as they all wait for the same.
        public BodyCut Next(double now, Func<BodyCut, bool> here, Func<BodyCut, bool> comes = null)
        {
            for (var i = 0; i < mAll.Count; i++)
            {
                var cut = mAll[i].Value; if (!here(cut) && (now - mAll[i].Key < Longest || (comes != null && comes(cut)))) continue;
                mAll.RemoveAt(i--); if (here(cut)) return cut;
            }
            return null;
        }
    }
}
