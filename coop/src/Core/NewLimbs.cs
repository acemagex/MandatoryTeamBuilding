// A new limb from the kiosk (docs\design\replacement-limb.md): what the buyer asks the host, what the host tells everyone, which limb is next, and the texts. Whether there is one to sell, and who pays, is in HitJudge.Sells,
// and the line in the kiosk in Damage\LimbShop.cs. No game code here, so it can be tested on its own.
using System;
using System.Globalization;
using System.IO;

namespace ShipCoop
{
    // Buyer to host: I buy this one, for myself. Nobody buys for somebody else (the owner, 27 December 2026).
    public sealed class LimbAsk
    {
        public int Visit, Life;
        public byte Limb;               // as Bones.Limb counts them

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write(Life); w.Write(Limb); });
        public static LimbAsk From(byte[] body)
        {
            var a = Wire.Parse(body, r => new LimbAsk { Visit = r.ReadInt32(), Life = r.ReadInt32(), Limb = r.ReadByte() });
            if (!NewLimbs.Is(a.Limb)) throw new InvalidDataException("No such limb"); return a;
        }
    }

    // Host to all: that player has it now, and this one pays. Both in one message, so nobody pays for nothing. It is said again, at a price of 0, to whoever may have missed it.
    public sealed class LimbBack
    {
        public int Visit, Life;
        public int Last;                // the wounds of the old limb up to this number are gone. A later one is in the new limb
        public int Price;
        public byte Player, Limb, Payer;

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write(Life); w.Write(Last); w.Write(Price); w.Write(Player); w.Write(Limb); w.Write(Payer); });
        public static LimbBack From(byte[] body)
        {
            var b = Wire.Parse(body, r => new LimbBack { Visit = r.ReadInt32(), Life = r.ReadInt32(), Last = r.ReadInt32(), Price = r.ReadInt32(), Player = r.ReadByte(), Limb = r.ReadByte(), Payer = r.ReadByte() });
            if (!NewLimbs.Is(b.Limb) || b.Player >= Session.MaxPlayers || b.Payer >= Session.MaxPlayers || b.Last < 0 || b.Price < 0 || b.Price > Dials.Wounds.NewLimb.Most) throw new InvalidDataException("Bad limb"); return b;
        }
    }

    public static class NewLimbs
    {
        // The hands first, as nothing else can be done without them. The legs change only the looks.
        static readonly int[] sOrder = { OpenWounds.ToolArm, OpenWounds.OtherArm, Bones.Limb(Bones.RightHip), Bones.Limb(Bones.LeftHip) };

        public static bool Is(int limb) => Array.IndexOf(sOrder, limb) >= 0;

        // There is room for one line in the kiosk. 0: nothing is missing.
        public static int Next(OpenWounds of) { foreach (var limb in sOrder) if (of.Lost(limb)) return limb; return 0; }

        static string Name(int limb) => limb == OpenWounds.ToolArm ? "NEW TOOL ARM" : limb == OpenWounds.OtherArm ? "NEW ARM" : "NEW LEG";
        static string Money(int price) => "$" + price.ToString("N0", CultureInfo.InvariantCulture);
        static string Big(string name) => name.Replace('<', '(').Replace('>', ')').ToUpperInvariant();   // a name is never a command for the text it stands in

        // In the kiosk
        public static string Line(int limb) => Name(limb);
        public static string About(int limb) => (limb == OpenWounds.ToolArm ? "Company arm, right. Holds tools." : limb == OpenWounds.OtherArm ? "Company arm, left. Holds on." : "Company leg. Fits either boot.") +
            " Comes with a sleeve that closes the suit where the old one came off. Other holes need a patch kit. Whoever cut off the old one pays. After an accident, that is you.";

        // got: this player has bought it, and has it now. Whoever pays for their own limb pays only then. For somebody else's the host's word is enough, as nothing else is heard of it.
        public static bool Pays(LimbBack back, int me, bool got) => back.Payer == me && back.Price > 0 && (got || back.Player != me);

        // by: who pays, when it isn't the buyer.
        public static string Bought(int limb, int price, string by) => Name(limb) + (by != null ? ". BILLED TO: " + Big(by) : price > 0 ? ": " + Money(price) : "");
        public static string Billed(string who, int price) => "LIMB BILLED TO YOU: " + Big(who) + ". " + Money(price);
        public const string None = "NO LIMB DELIVERED. TRY AGAIN";
        public const string Alone = "NO LIMBS WITHOUT CO-OP. HOST OR JOIN, THEN TRY AGAIN";   // the host decides each sale. Whoever hosts alone is one
    }
}
