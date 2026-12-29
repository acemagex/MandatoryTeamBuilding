// The dead, so that they can be made again: for the next shift on the same ship, for whoever comes later, and after the game was closed. A body is how it stood when it went limp, all that was
// done to it, in that order, and where its pieces lie now and what has become of each (Fate.cs). Which pieces those are every PC works out of the cuts (BodyPiece). The cuts and the places are kept as
// the messages that tell them (DeadNews.cs), so what is refused there is refused here. Nothing here says how a wound looks: that is up to each player's gore setting.
// The half that needs the game: Players\BodiesStay.cs makes them, Ship\SharedBodies.cs tells the others and Ship\KeepBodies.cs has the file. No game code here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace ShipCoop
{
    // One thing that was done to a body, also while its player still lived.
    public sealed class Scar
    {
        public const int Most = 120;   // of one body

        public int Wound;     // the number that it had while they lived, one after the other in each life. 0: they were dead
        public BodyCut Cut;   // At of a hole: where it goes in. Null: a patch kit has closed all wounds up to that number

        // Once each: a wound is said again to a figure that is new. When there are too many, the oldest hole goes and never a cut, as the pieces come from those.
        public static void Add(List<Scar> to, Scar scar)
        {
            if (scar.Wound > 0 && to.Any(s => s.Wound == scar.Wound && s.Cut == null == (scar.Cut == null))) return;
            if (to.Count >= Most) { var hole = to.FindIndex(s => s.Cut != null && s.Cut.Is == CutKind.Hole); if (hole < 0) return; to.RemoveAt(hole); }
            to.Add(scar);
        }

        internal void Write(BinaryWriter w) { var cut = Cut == null ? new byte[0] : Cut.ToBytes(); w.Write(Wound); w.Write((ushort)cut.Length); w.Write(cut); }
        internal static Scar Read(BinaryReader r)
        {
            var s = new Scar { Wound = r.ReadInt32() }; var cut = r.ReadBytes(r.ReadUInt16()); if (cut.Length > 0) s.Cut = BodyCut.From(cut);
            if (s.Wound < 0 || (s.Cut == null && s.Wound == 0)) throw new InvalidDataException("Bad wound of a body");
            return s;
        }
    }

    // Where one piece is, as whoever moves it would say it.
    public sealed class KeptPiece
    {
        public byte Mover; public BodyMoves Is; public Fate Fate = Fate.Whole;

        // Which of these it is, or null. Two can have the same name: a stump of which a cut in two left nothing begins where the limb came off, and so does that limb. So it goes by the limbs too. Not by
        // the order: of a body that was cut in two, the half in a player's hand keeps its place there. For two that are alike in both, take each away once it is found.
        public static T Find<T>(IEnumerable<T> all, Func<T, PieceName> name, Func<T, int> limbs, BodyMoves of) where T : class
        {
            T near = null;
            foreach (var one in all) { var its = name(one); if (!its.Is(of.Piece) || limbs(one) != of.Limbs) continue; if (its.Equals(of.Piece)) return one; near = near ?? one; }
            return near;
        }
    }

    public sealed class KeptBody
    {
        const int MostPieces = 60;

        public byte Player; public int Number;   // its name, as in Fallen: Named. 0 while nobody else has it
        public bool Limb, Old;                   // as in DeadBody: of somebody who lives on, and of an earlier life
        public bool Down;                        // its player isn't back yet, so nobody sees them standing
        public byte Cuts, Holes;                 // since the death
        public Remains Remains = new Remains();
        public BodyPose Pose; public P3 Place; public Q4 Facing = Q4.None;   // when it went limp
        public Scar[] Scars = new Scar[0]; public KeptPiece[] Pieces = new KeptPiece[0];

        // Its pieces are called after it.
        public void Named(int number) { Number = number; foreach (var p in Pieces) p.Is.Piece.Number = number; }
        public bool Is(int player, int number) => Player == player && Number == number;

        internal void Write(BinaryWriter w)
        {
            w.Write(Player); w.Write(Number); w.Write((byte)((Limb ? 1 : 0) | (Old ? 2 : 0) | (Down ? 4 : 0))); w.Write(Cuts); w.Write(Holes); Remains.Write(w);
            PackedPose.V(Place).Write(w); PackedPose.Write(w, Facing); PackedPose.Write(w, Pose);
            w.Write((byte)Scars.Length); foreach (var s in Scars) s.Write(w);
            w.Write((byte)Pieces.Length); foreach (var p in Pieces) { var at = p.Is.ToBytes(); w.Write(p.Mover); w.Write((ushort)at.Length); w.Write(at); p.Fate.Write(w); }
        }

        internal static KeptBody Read(BinaryReader r)
        {
            var k = new KeptBody { Player = r.ReadByte(), Number = r.ReadInt32() }; var bits = r.ReadByte(); k.Limb = (bits & 1) != 0; k.Old = (bits & 2) != 0; k.Down = (bits & 4) != 0;
            k.Cuts = r.ReadByte(); k.Holes = r.ReadByte(); k.Remains = Remains.Read(r); k.Place = PackedPose.P(Vec.Read(r)); k.Facing = PackedPose.ReadTurn(r); k.Pose = PackedPose.Read(r);
            if (k.Player >= Session.MaxPlayers || bits > 7) throw new InvalidDataException("Bad body");
            k.Scars = new Scar[Count(r, Scar.Most)]; for (var i = 0; i < k.Scars.Length; i++) k.Scars[i] = Scar.Read(r);
            k.Pieces = new KeptPiece[Count(r, MostPieces)];
            for (var i = 0; i < k.Pieces.Length; i++)
            {
                var p = k.Pieces[i] = new KeptPiece { Mover = r.ReadByte(), Is = BodyMoves.From(r.ReadBytes(r.ReadUInt16())), Fate = Fate.Read(r) };
                if (p.Mover >= Session.MaxPlayers || p.Is.Piece.Player != k.Player || p.Is.Piece.Number != k.Number || p.Fate.Gone) throw new InvalidDataException("Bad piece of a body");
            }
            return k;
        }

        internal static int Count(BinaryReader r, int most) { int count = r.ReadByte(); if (count > most) throw new InvalidDataException("Too many of a body"); return count; }

        // As everybody else will read it. Throws when they wouldn't, and then it isn't told or kept either.
        public KeptBody Copy() => Wire.Parse(Wire.Write(Write), Read);
    }

    // The host to a player: all the dead that lie in this ship, the oldest first. From a guest, with none: they ask for it, and again until it comes.
    public sealed class BodiesHere
    {
        public const int Most = 40;   // more than all the dials allow

        public int Visit; public KeptBody[] All = new KeptBody[0];

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); Write(w, All); });
        public static BodiesHere From(byte[] body) => Wire.Parse(body, r =>
        {
            var here = new BodiesHere { Visit = r.ReadInt32(), All = Read(r) };
            if (here.All.Select(b => new KeyValuePair<byte, int>(b.Player, b.Number)).Distinct().Count() != here.All.Length) throw new InvalidDataException("One body twice");
            return here;
        });

        internal static void Write(BinaryWriter w, KeptBody[] all) { w.Write((byte)all.Length); foreach (var b in all) b.Write(w); }
        internal static KeptBody[] Read(BinaryReader r) { var all = new KeptBody[KeptBody.Count(r, Most)]; for (var i = 0; i < all.Length; i++) all[i] = KeptBody.Read(r); return all; }
    }

    // The dead of each career's half-finished ship, in one file beside the game's saves, which stay as they are. An entry only counts with exactly the ship's file that was saved with it. After any
    // other save, one put back from a copy, or one that the game made without the mod, the bay is clean. So it is when anything in this file is wrong.
    public static class KeptBodies
    {
        public const string FileName = "Ship Co-op bodies.dat";
        const int Begins = 0x32444253;   // "SBD2". Another number when the messages in it change
        const int MostShips = 20, Print = 32, Largest = 16 * 1024 * 1024;

        sealed class One { public string Career; public byte[] Ship; public KeptBody[] Bodies; }

        // Of a ship's file, as it is right now. It is open for no longer than it takes to read it: the game can't write it meanwhile.
        public static byte[] PrintOf(string ship)
        {
            using (var all = new MemoryStream())
            {
                using (var from = new FileStream(ship, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) from.CopyTo(all);
                return Sum(all.ToArray());
            }
        }

        // ship: the print of its file. It is only asked for when this career has an entry, as nothing else needs the whole file read. say: why there are none, when that isn't as usual.
        public static KeptBody[] Of(string file, string career, Func<byte[]> ship, Action<string> say)
        {
            var one = Read(file, say)?.Find(o => o.Career == career); if (one == null) return new KeptBody[0];
            if (!one.Ship.SequenceEqual(ship())) { say("those in the file belong to another save of this ship, or to another ship"); return new KeptBody[0]; }
            return one.Bodies;
        }

        // In the place of what this career had. Without bodies its entry goes, and without entries so does the file. False: the file can't be read right now, so it stays as it is, for the other careers.
        public static bool Keep(string file, string career, Func<byte[]> ship, KeptBody[] bodies, Action<string> say)
        {
            var all = Read(file, say); if (all == null) return false;
            if (all.RemoveAll(o => o.Career == career) == 0 && bodies.Length == 0) return true;
            if (bodies.Length > 0) all.Add(new One { Career = career, Ship = ship(), Bodies = bodies });
            if (all.Count > MostShips) all.RemoveRange(0, all.Count - MostShips);
            if (all.Count == 0) { File.Delete(file); return true; }
            var body = Wire.Write(w => { w.Write(Begins); w.Write((byte)all.Count); foreach (var o in all) { w.Write(o.Career); w.Write(o.Ship); BodiesHere.Write(w, o.Bodies); } });
            var half = file + ".tmp"; File.WriteAllBytes(half, body.Concat(Sum(body)).ToArray());
            if (File.Exists(file)) File.Replace(half, file, null); else File.Move(half, file);
            return true;
        }

        static byte[] Sum(byte[] of) { using (var sha = SHA256.Create()) return sha.ComputeHash(of); }

        // What is wrong with the file itself stays wrong, so it counts as empty and the next save makes a good one in its place. Null: something else is in the way, perhaps only now.
        static List<One> Read(string file, Action<string> say)
        {
            try { return File.Exists(file) ? All(file) : new List<One>(); }
            catch (InvalidDataException e) { say("\"" + FileName + "\" can't be used: " + e.Message); return new List<One>(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { say("\"" + FileName + "\" can't be read right now: " + e.Message); return null; }
        }

        static List<One> All(string file)
        {
            if (new FileInfo(file).Length > Largest) throw new InvalidDataException("it is too large");
            var bytes = File.ReadAllBytes(file); if (bytes.Length < Print) throw new InvalidDataException("it is too short");
            var body = bytes.Take(bytes.Length - Print).ToArray(); if (!Sum(body).SequenceEqual(bytes.Skip(body.Length))) throw new InvalidDataException("it was changed, or only half of it was written");
            return Wire.Parse(body, r =>
            {
                if (r.ReadInt32() != Begins) throw new InvalidDataException("it is from another version of the mod");
                var all = new List<One>(); for (int i = 0, count = KeptBody.Count(r, MostShips); i < count; i++) all.Add(new One { Career = r.ReadString(), Ship = r.ReadBytes(Print), Bodies = BodiesHere.Read(r) });
                return all;
            });
        }
    }
}
