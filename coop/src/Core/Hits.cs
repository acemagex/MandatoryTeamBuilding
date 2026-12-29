// Players hurting each other with their cutters: what a hit costs, and the news of a death, without the game, so that they can be tested on
// their own. Whether it is a hit: HitClaims.cs. Whoever kills another player directly pays for that player's clone.
using System;
using System.IO;

namespace ShipCoop
{
    public static class Reach
    {
        public const float BlameSeconds = 10f;     // dying this soon after another player's hit is their doing (their fire included)
    }

    // To everyone: the sender has died, and of what. If a player is named for it, that one pays for the clone. It is said again when it turns
    // out otherwise, and to whoever comes into the ship: the number of the life says that it is the same death.
    public sealed class Killed
    {
        public const byte Nobody = 255, NoBone = 255;
        const int Bones = 53;           // of the figure
        const float Near = 3;           // metres: further from their eyes it isn't on them

        public int Visit, Shift, Life;  // Shift: the host's number of the shift, or -1
        public byte Killer = Nobody;    // player number
        public HurtCause Cause, Last;   // Last: what took the health in the end, as with a blast and then a wall
        public ulong With;              // the ship part that did it, or 0
        public bool Came;               // the part came at them, and not they at it
        public byte Bone = NoBone;
        public bool Placed; public Vec At;   // seen from their eyes, in metres to the right, up and ahead
        public Vec Way;                 // which way it pushed them, likewise. One long, or 0 0 0
        public float Strength;          // m/s for what hit them, else health
        public double When;             // session time

        public int By => Killer == Nobody ? Hurt.Nobody : Killer;
        public static byte Number(int player) => player < 0 ? Nobody : (byte)player;

        public byte[] ToBytes()
        {
            return Wire.Write(w =>
            {
                w.Write(Visit); w.Write(Shift); w.Write(Life); w.Write(Killer); w.Write((byte)Cause); w.Write((byte)Last); w.Write(With); w.Write(Came); w.Write(Bone);
                w.Write(Placed); At.Write(w); Way.Write(w); w.Write(Strength); w.Write(When);
            });
        }

        public static Killed From(byte[] body)
        {
            var k = Wire.Parse(body, r => new Killed { Visit = r.ReadInt32(), Shift = r.ReadInt32(), Life = r.ReadInt32(), Killer = r.ReadByte(), Cause = (HurtCause)r.ReadByte(), Last = (HurtCause)r.ReadByte(), With = r.ReadUInt64(), Came = r.ReadBoolean(), Bone = r.ReadByte(),
                Placed = r.ReadBoolean(), At = Vec.Read(r), Way = Vec.Read(r), Strength = r.ReadSingle(), When = r.ReadDouble() });
            if (k.Killer >= Session.MaxPlayers && k.Killer != Nobody) throw new InvalidDataException("Bad killer");
            if (k.Cause > HurtCause.LimbOff || k.Last > HurtCause.LimbOff || (k.Bone >= Bones && k.Bone != NoBone)) throw new InvalidDataException("Bad cause of death");
            var way = k.Way.X * k.Way.X + k.Way.Y * k.Way.Y + k.Way.Z * k.Way.Z;
            if (k.At.Apart(new Vec()) > Near || !(way == 0 || (way > 0.8f && way < 1.2f)) || !(k.Strength >= 0 && k.Strength < 1e6f) || !(k.When > -1e9 && k.When < 1e9)) throw new InvalidDataException("Bad place of death");
            return k;
        }
    }
}
