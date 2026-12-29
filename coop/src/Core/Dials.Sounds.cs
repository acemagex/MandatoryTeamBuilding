// How loud others sound, and how far: docs\design\dev-menu.md. First their tools, which are the game's own sounds (ToolSounds.cs), then
// those of our own bank (OurSounds.cs), whose usual reach is the one that is written into it.
using System.Linq;

namespace ShipCoop
{
    public static partial class Dials
    {
        public static partial class Sounds
        {
            public static readonly Dial Stinger = Dial.Look("Others' stinger", 50, 0, 150, "%", "Next to one's own, and times the player's own volume for it.");
            public static readonly Dial StingerReach = Dial.Look("Stinger reach", 35, 5, 100, "m", "Beyond this nothing is heard of it.");
            public static readonly Dial Saw = Dial.Look("Others' splitsaw", 60, 0, 150, "%", "Next to one's own, and times the player's own volume for it.");
            public static readonly Dial SawReach = Dial.Look("Splitsaw reach", 50, 5, 100, "m", "Beyond this nothing is heard of it.");
            public static readonly Dial Grapple = Dial.Look("Others' grapple", 40, 0, 150, "%", "Next to one's own, and times the player's own volume for it.");
            public static readonly Dial GrappleReach = Dial.Look("Grapple reach", 25, 5, 100, "m", "Beyond this nothing is heard of it.");
            public static readonly Dial Tether = Dial.Look("Others' tethers", 40, 0, 150, "%", "Placing and recalling them. Next to one's own, and times the player's own volume for it.");
            public static readonly Dial TetherReach = Dial.Look("Tethers reach", 25, 5, 100, "m", "Beyond this nothing is heard of it.");
            public static readonly Dial Scanner = Dial.Look("Others' scanner", 40, 0, 150, "%", "Its switch. Next to one's own, and times the player's own volume for it.");
            public static readonly Dial ScannerReach = Dial.Look("Scanner reach", 12, 5, 100, "m", "Beyond this nothing is heard of it.");
            public static readonly Dial Jets = Dial.Look("Others' jets", 35, 0, 150, "%", "Next to one's own, and times the player's own volume for it. Less than half of it when they only turn.");
            public static readonly Dial JetsReach = Dial.Look("Jets reach", 15, 5, 100, "m", "Beyond this nothing is heard of it.");
            public static readonly Dial Full = Dial.Look("Tools at their loudest within", 3, 0.5f, 20, "m", "From there on they fade towards their reach.");
            public static readonly Dial Tail = Dial.Look("Tools wind down for", 1.5f, 0, 10, "s", "Then they are faded out: some of these sounds never end by themselves.").Next();
            public static readonly Dial Body = Dial.Look("Bone and flesh of others", 100, 0, 150, "%", "Next to the game's own volume for effects.");
            public static readonly Dial BodyReach = Dial.Look("Bone and flesh reach", SoundList.BodyReach, 5, 100, "m", "With air. Beyond this nothing is heard of it.");
            public static readonly Dial Blood = Dial.Look("Blood and burning of others", 100, 0, 150, "%", "Next to the game's own volume for effects.");
            public static readonly Dial BloodReach = Dial.Look("Blood and burning reach", SoundList.BloodReach, 5, 100, "m", "With air. Beyond this nothing is heard of it.");
            public static readonly Dial Suit = Dial.Look("Suits of others", 100, 0, 150, "%", "Next to the game's own volume for effects.");
            public static readonly Dial SuitReach = Dial.Look("Suits reach", SoundList.SuitReach, 5, 100, "m", "With air. Beyond this nothing is heard of it.");
            public static readonly Dial Sizzle = Dial.Look("Sizzle of a splitsaw's cut", 50, 0, 150, "%", "At both ends of somebody who was cut, one's own too, for as long as they glow.");
            public static readonly Dial DullReach = Dial.Look("Injuries reach without air", SoundList.DullReach, 0, 50, "m", "The dull sound of others' bodies. 0 is none at all.");
            public static readonly Dial DullQuieter = Dial.Look("Injuries are quieter without air", SoundList.DullQuieter, 0, 40, "dB", "Than the same with air.");
        }

        public static partial class Pairs
        {
            public static readonly DialPair Tools = new DialPair("The sound would be gone before it fades.", () => new float[] { Sounds.StingerReach, Sounds.SawReach, Sounds.GrappleReach, Sounds.TetherReach, Sounds.ScannerReach, Sounds.JetsReach }.All(reach => Sounds.Full < reach),
                Sounds.Full, Sounds.StingerReach, Sounds.SawReach, Sounds.GrappleReach, Sounds.TetherReach, Sounds.ScannerReach, Sounds.JetsReach);
        }
    }
}
