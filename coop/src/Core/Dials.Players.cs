// What friends agree on: the crew's rules. Everybody sees them in F8, in this order, and the host's count. No game code here.
// After each its numbers, for whoever tunes: docs\design\dev-menu.md, "Grapple, tether, throw" and "Bumping".
// The names in Kept are those of the settings file. They stay as they are, so that nobody loses their settings.
namespace ShipCoop
{
    public static partial class Dials
    {
        public static partial class Grapple
        {
            public static readonly Dial
                Allowed = Dial.Switch("Grapple players", true, "Hold another player with the grapple. They tap their thrust-up key to break free (2 to 6 seconds).").Kept("Grappling players", "Allowed"),
                Stun = Dial.Crew("Shock after breaking free", 3, 0, 10, "s", "How long the shock lasts for whoever was holding them.").Kept("Grappling players", "StunSeconds").By(0.5f),
                Safe = Dial.Crew("Safe after breaking free", 3, 0, 10, "s", "How long nobody can grapple them again after that.").Kept("Grappling players", "SafeSeconds").By(0.5f);
            public static readonly Dial
                Slack = Dial.Rule("Line goes slack at", 2.5f, 1, 9, "m", "Closer than this, the line doesn't pull."),
                Pull = Dial.Rule("Pull", 6, 0, 30, "m/s²", "How hard the line pulls, at most."),
                Fastest = Dial.Rule("Fastest", 8, 1, 30, "m/s", "The line pulls nobody faster than this."),
                Eager = Dial.Rule("Eagerness", 1.5f, 0.2f, 5, "per s", "The speed that the line wants, in m/s for each metre too far."),
                Aim = Dial.Rule("Aim", 45, 10, 150, "cm", "How near the aim has to pass a player to catch them."),
                Gap = Dial.Rule("Holds through a gap of", 4, 1, 9, "s", "A gap in somebody's connection this long doesn't end a hold. The connection itself ends at 10 s."),
                Reach = Dial.Rule("Tears at", 125, 100, 300, "%", "How long the line gets before it tears, next to the tool's own reach."),
                TapsSlow = Dial.Rule("Slowest taps", 2, 1, 5, "per s", "Slower tapping doesn't free anybody."),
                TapsFast = Dial.Rule("Fastest taps", 8, 3, 15, "per s", "Faster tapping doesn't help more."),
                FreeSlow = Dial.Rule("Free with the slowest", 6, 1, 30, "s", "How long somebody has to tap at the slowest that counts. For tethers too."),
                FreeFast = Dial.Rule("Free with the fastest", 2, 0.5f, 20, "s", "How long somebody has to tap at the fastest that counts. For tethers too."),
                Drain = Dial.Rule("Lost without tapping", 5, 0, 50, "% per s", "How much of the way to being free is lost again.");
        }

        public static partial class Throw
        {
            public static readonly Dial
                Allowed = Dial.Switch("Throw and push players", true, "Push while holding someone throws them; the push also shoves players in front of you. A death from it is on whoever did it.").Kept("Throwing players", "Allowed"),
                Speed = Dial.Crew("Push and throw speed", 10, 0, 30, "m/s", "For a fully charged push. One that isn't charged usually goes half as fast.").Kept("Throwing players", "Speed").By(1);
            public static readonly Dial
                Tap = Dial.Rule("Push that isn't charged", 50, 0, 100, "%", "How fast it goes, next to a fully charged one."),
                Cone = Dial.Rule("Push catches within", 20, 5, 60, "°", "How far off straight ahead a push still catches somebody."),
                Loose = Dial.Rule("Lines let go after a throw", 1, 0, 5, "s", "For so long no line pulls somebody who was just thrown or pushed.");
        }

        public static partial class Tether
        {
            public static readonly Dial
                Allowed = Dial.Switch("Tether players", true, "Tether another player with the tether tool, to a part or to another player. They tap their thrust-up key to break free, with no shock.").Kept("Tethering players", "Allowed"),
                Strength = Dial.Crew("Tether strength", 100, 0, 200, "%", "How hard a tether pulls a player. 100% is the usual pull.").Kept("Tethering players", "Strength").By(10);
            public static readonly Dial
                Slack = Dial.Rule("Goes slack at", 1.5f, 0.5f, 10, "m", "Closer than this, a tether doesn't pull."),
                Pull = Dial.Rule("Pull", 6, 0, 30, "m/s²", "How hard it pulls, at most. Times the crew's strength."),
                Fastest = Dial.Rule("Fastest", 8, 1, 30, "m/s", "It pulls nobody faster than this. Times the crew's strength."),
                Eager = Dial.Rule("Eagerness", 1.5f, 0.2f, 5, "per s", "The speed that it wants, in m/s for each metre too far."),
                Longest = Dial.Rule("Longest", 80, 10, 200, "m", "Further apart than this, it lets go."),
                Aim = Dial.Rule("Aim", 50, 10, 150, "cm", "How near the aim has to pass a player to tether them.");
        }

        public static partial class Cutters
        {
            public static readonly Dial
                Allowed = Dial.Switch("Friendly fire", true, "The splitsaw takes off limbs and cuts players in two, the stinger burns holes. Whoever kills a player pays for their clone.").Kept("Cutters hurt players", "Allowed"),
                FreePlay = Dial.Switch("Cutters kill in Free Play", true, "There, too, as long as friendly fire is on. You are back at the start after a few seconds.").Kept("Cutters hurt players", "FreePlay");
        }

        public static partial class Bump
        {
            public static readonly Dial
                Allowed = Dial.Switch("Bump into players", true, "Players bounce off each other softly instead of passing through.").Kept("Bumping into players", "Allowed");
            public static readonly Dial
                Wide = Dial.Rule("How thick a player is", 30, 10, 60, "cm", "Around a line from the eyes down."),
                Tall = Dial.Rule("How tall a player is", 1.2f, 0.5f, 2, "m", "From the eyes down."),
                Clear = Dial.Rule("Clear of each other first", 15, 0, 100, "cm", "So far apart two players have to be once before they can bump."),
                Share = Dial.Rule("Speed given up", 60, 0, 100, "%", "Of the speed towards each other, by each of the two."),
                Hardest = Dial.Rule("Speed given up, at most", 6, 1, 15, "m/s", "However fast they meet."),
                Stop = Dial.Rule("Hardness of the hit", 40, 5, 100, "m/s²", "How quickly that speed is taken away."),
                Push = Dial.Rule("Push while they touch", 10, 0, 50, "m/s²", "How hard they are moved apart again."),
                Part = Dial.Rule("Speed apart", 1, 0, 5, "m/s", "How fast they move apart again, at most."),
                Deep = Dial.Rule("Too deep", 20, 5, 50, "cm", "So far into each other, they are let through after a while: there is no room."),
                Patience = Dial.Rule("Let through after", 1.5f, 0.2f, 10, "s", "When they are too deep into each other for so long.");
        }

        public static partial class Pairs
        {
            public static readonly DialPair
                Taps = new DialPair("The slowest taps have to be slower than the fastest.", () => Grapple.TapsSlow < (float)Grapple.TapsFast, Grapple.TapsSlow, Grapple.TapsFast),
                Tether = new DialPair("The tether would let go before it pulls.", () => Dials.Tether.Slack < (float)Dials.Tether.Longest, Dials.Tether.Slack, Dials.Tether.Longest),
                Free = new DialPair("Faster tapping would take longer.", () => Grapple.FreeFast <= (float)Grapple.FreeSlow, Grapple.FreeFast, Grapple.FreeSlow);
        }
    }
}
