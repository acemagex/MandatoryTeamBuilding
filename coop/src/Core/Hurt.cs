// One event for every hurt, whatever caused it (docs\design\damage-and-death.md, section 3): who, by whom, why, where and how much.
// Whoever wants to do something about it listens with Hurts.Listen. No game code here, so it can be tested on its own.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    // The numbers are those of the cases in the design, and will be sent: only ever add at the end.
    public enum HurtCause : byte
    {
        Unknown, Splitsaw, StingerHead, Stinger, Fire, Current, Cold, Radiation, NoAir, Helmet, Explosion, Reactor, Decompression,
        Impact, Crushed, Furnace, Processor, Barge, Bounds, OwnCutter, LimbOff
    }

    public static class Causes
    {
        // What the game calls its kinds of damage, without what they all end with.
        const string End = "_DamageTypeAsset";
        static readonly Dictionary<string, HurtCause> sByName = new Dictionary<string, HurtCause>
        {
            { "Furnace", HurtCause.Furnace }, { "Processed", HurtCause.Processor },
            { "Explosion", HurtCause.Explosion }, { "BlueExplosion", HurtCause.Explosion }, { "XLTankExplosion", HurtCause.Explosion },
            { "Crushed", HurtCause.Crushed }, { "HelmetShattered", HurtCause.Helmet }, { "OxygenLeaking", HurtCause.Helmet },
            { "Impact", HurtCause.Impact }, { "Bounds", HurtCause.Bounds }, { "Electrical", HurtCause.Current }, { "Heat", HurtCause.Fire },
            { "Cold", HurtCause.Cold }, { "Radiation", HurtCause.Radiation }, { "Asphyxiation", HurtCause.NoAir }
        };
        public static IEnumerable<string> GameNames => sByName.Keys.Select(n => n + End);   // for tests

        public static HurtCause Of(string damageType) => damageType != null && damageType.EndsWith(End, StringComparison.Ordinal) && sByName.TryGetValue(damageType.Substring(0, damageType.Length - End.Length), out var cause) ? cause : HurtCause.Unknown;

        // Which one names what happened when there are several in one frame: ours, then the game's own order.
        static readonly HurtCause[] sFirst =
        {
            HurtCause.Splitsaw, HurtCause.StingerHead, HurtCause.LimbOff, HurtCause.Stinger, HurtCause.Furnace, HurtCause.Processor, HurtCause.Barge, HurtCause.Reactor, HurtCause.Explosion,
            HurtCause.Crushed, HurtCause.Helmet, HurtCause.Decompression, HurtCause.Impact, HurtCause.Bounds, HurtCause.OwnCutter, HurtCause.Current, HurtCause.Fire, HurtCause.Cold,
            HurtCause.Radiation, HurtCause.NoAir, HurtCause.Unknown
        };
        public static int Rank(HurtCause cause) => Array.IndexOf(sFirst, cause);
    }

    public sealed class Hurt
    {
        public const int Nobody = -1;

        public int Who, By = Nobody;          // players. By is somebody else, or nobody
        public int Life;                      // which of their lives, a number that no other death has
        public HurtCause Cause;
        public HurtCause Last;                // what took the health in the end. Another one than Cause when that only led to it: a blast, and then a wall
        public ulong With;                    // the ship part that did it, or 0
        public bool Placed; public Vec At;    // where on the player, in the world
        public Vec On;                        // of what they hit: the same place as their own body sees it, as that has moved on by the time they die
        public Vec Way;                       // which way it pushes them, one long, or 0 0 0
        public Vec Against; public float Fast, Push;   // of what crushed them: On is where the one thing met them and this is where the other one did, how fast the faster one was, in m/s, and how hard the two met, in kg m/s (Might.cs)
        public bool Came;                     // the part came at them, and not they at it
        public float Strength;                // m/s for what hit them, else the health that it takes
        public float Lost; public int Pips;   // of the health, before upgrades make it less, and of the suit
        public bool Deadly;
        public double When;                   // Session.Now of this PC

        public Hurt Copy() => (Hurt)MemberwiseClone();

        public override string ToString()
        {
            return Cause + (Last != Cause ? " by way of " + Last : "") + (Cause == HurtCause.Impact || Last == HurtCause.Impact ? " at " + Strength.ToString("F1") + " m/s" : "") + (Push > 0 ? " with " + Push.ToString("F0") + " kg m/s" : "") + ", health -" + Lost.ToString("F1") + (Pips > 0 ? ", suit -" + Pips : "") + (Deadly ? ", DEADLY" : "");
        }
    }

    // Who does something about it. Each on its own: when one breaks, it is off for this ship, and the others go on.
    public static class Hurts
    {
        sealed class One { public Fuse Fuse; public Action<Hurt> Do; }
        static readonly List<One> sAll = new List<One>();

        public static Action<Fuse, Exception> Blew = (fuse, e) => fuse.Blow();   // Coop.Blew in the game: it logs it and tells the player

        // Once, at the start. In the order in which they come here.
        public static void Listen(FeatureId id, Action<Hurt> act) { sAll.Add(new One { Fuse = new Fuse(id), Do = act }); }

        public static void Tell(Hurt hurt)
        {
            foreach (var one in sAll)
            {
                if (one.Fuse.Blown) continue;
                try { one.Do(hurt); }
                catch (Exception e) { Blew(one.Fuse, e); }
            }
        }

        public static void TestClear() { sAll.Clear(); }
    }
}
