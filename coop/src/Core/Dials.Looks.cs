// How pings, the light at a visor's rim, others' gas and strained lines look, and how fast "level me" turns: docs\design\dev-menu.md. No game code here.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static class Pings
        {
            public static readonly Dial Lasts = Dial.Look("A ping stays", 10, 2, 60, "s", "Then it is gone for everybody.");
            public static readonly Dial Fade = Dial.Look("A ping fades for", 2, 0, 10, "s", "At the end of its time.");
            public static readonly Dial Reach = Dial.Look("Pings reach", 250, 20, 1000, "m", "How far away a part can be to be pointed at.");
            public static readonly Dial InAir = Dial.Look("Ping at nothing", 25, 2, 200, "m", "How far away it stands when there is nothing in the aim.");
            public static readonly Dial SameSpot = Dial.Look("Takes a ping away", 3, 0.5f, 20, "°", "A second one this near to it on the screen takes it away.");
        }

        public static class VisorLight
        {
            public static readonly Dial Lasts = Dial.Look("A visor lights up for", 1.2f, 0.2f, 10, "s", "The rim of a team-mate's visor, when they write or ping.");
            public static readonly Dial Strength = Dial.Look("Light at a visor's rim", 100, 0, 500, "%", "How bright it is. 0 is none.");
        }

        public static class Gas
        {
            // At 110 four nozzles use up all the puffs that Gear.cs has for one player.
            public static readonly Dial Much = Dial.Look("Others' gas", 55, 5, 110, "per s", "Puffs from each nozzle of a thruster pack.");
            public static readonly Dial Speed = Dial.Look("Gas speed", 3.2f, 0.5f, 15, "m/s", "How fast it leaves the nozzle.").Next();
        }

        public static class Ropes
        {
            public static readonly Dial RedFrom = Dial.Look("Line begins to flash red at", 35, 0, 95, "%", "Of the way to breaking free.");
            public static readonly Dial RedAll = Dial.Look("Line is all red from", 75, 5, 100, "%", "Of the way to breaking free. It crackles too.");
            public static readonly Dial Shake = Dial.Look("A strained line shakes by", 7, 0, 50, "cm", "Right before it breaks.");
        }

        public static class Level
        {
            public static readonly Dial Speed = Dial.Rule("Fastest turn", 100, 10, 360, "° per s", "How fast \"level me\" turns a player, at most.");
            public static readonly Dial Slowest = Dial.Rule("Slowest turn", 6, 1, 50, "° per s", "Towards its end.");
            public static readonly Dial SpeedUp = Dial.Rule("Speeds up by", 250, 20, 2000, "° per s²", "At its beginning.");
            public static readonly Dial Ease = Dial.Rule("Slows down", 3.5f, 0.5f, 10, "per s", "The speed towards the end, in degrees per second for each degree that is left.");
        }

        public static partial class Pairs
        {
            public static readonly DialPair Red = new DialPair("The line would be all red before it begins to flash.", () => Ropes.RedFrom < (float)Ropes.RedAll, Ropes.RedFrom, Ropes.RedAll);
            public static readonly DialPair Turn = new DialPair("The slowest turn has to be slower than the fastest.", () => Level.Slowest <= (float)Level.Speed, Level.Slowest, Level.Speed);
        }
    }
}
