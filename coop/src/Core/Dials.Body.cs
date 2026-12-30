// The numbers of bodies that can be tuned while playing: docs\design\dev-menu.md, "How a living body moves", "Bodies" and "Cutters on players, and wounds". A limit that is a border of the code
// says so. BodyFeel.cs takes those of a living body. Cutters, Wounds and Deaths are open for the other parts of the mod: they add theirs in a file of their own.
namespace ShipCoop
{
    public static partial class Dials
    {
        // Looks, until a hit is judged by the figure as it is shown (N6a): then all PCs need the same ones, and these are rules.
        public static class Body
        {
            public static readonly Dial HipsDown = Dial.Look("Hips stay, looking down", 80, 0, 100, "°", "The view turns down this far before the hips follow.");   // higher, they whip round
            public static readonly Dial HipsUp = Dial.Look("Hips stay, looking up", 30, 0, 100, "°", "The view turns up this far before the hips follow.");
            public static readonly Dial HipsSide = Dial.Look("Hips stay, looking aside", 45, 0, 100, "°", "The view turns to the side this far before the hips follow.");
            public static readonly Dial HipsRoll = Dial.Look("Hips stay, rolling", 20, 0, 100, "°", "The view rolls this far before the hips follow.");
            public static readonly Dial BusyLimit = Dial.Look("Hips stay, while busy", 35, 0, 120, "°", "The same while a cutter is out, a tool is in use or a part is held.");
            public static readonly Dial BusyAfter = Dial.Look("Busy for longer", 1.5f, 0.05f, 10, "s", "How long it counts as busy afterwards.");   // at 0 it would never be busy
            public static readonly Dial LimitSpeed = Dial.Look("Hips brought in", 140, 10, 720, "° per s", "How fast the hips come closer when a limit narrows.");
            public static readonly Dial CatchUp = Dial.Look("Hips catch up", 0.5f, 0.05f, 3, "s", "The time to get back under the view once the player moves.");
            public static readonly Dial SpineShare = Dial.Look("Spine's share", 60, 0, 100, "%", "Of the turn between hips and view. The neck takes the rest.");

            public static readonly Dial PullAhead = Dial.Look("Air pulls, boots ahead", 80, 0, 100, "°", "How far air that pulls turns the body, with the boots ahead.");
            public static readonly Dial PullAside = Dial.Look("Air pulls, boots aside", 60, 0, 90, "°", "The same with the boots to the side or behind.");
            public static readonly Dial PullEase = Dial.Look("Air pulls, how soon", 1.4f, 0.05f, 3, "s", "The time to turn there and back.");

            public static readonly Dial SwingAhead = Dial.Look("Legs trail, ahead", 9, 0, 30, "° per m/s", "How far the legs trail when the body flies ahead or back.");
            public static readonly Dial SwingSide = Dial.Look("Legs trail, aside", 6, 0, 30, "° per m/s", "The same to the side.");
            public static readonly Dial FoldUp = Dial.Look("Knees fold", 8, 0, 30, "° per m/s", "How far the knees bend or open when the body goes up or down.");
            public static readonly Dial SwingTurn = Dial.Look("Legs trail, turning", 0.1f, 0, 1, "s", "Degrees for each degree a second that the hips turn.");
            public static readonly Dial SwingMost = Dial.Look("Legs trail at most", 32, 0, 60, "°", "The thighs swing no further than this.");   // it adds up with the wall's and the clip's own, and a thigh has no stop
            public static readonly Dial FoldMost = Dial.Look("Knees fold at most", 40, 0, 80, "°", "The knees swing no further than this.");
            public static readonly Dial LegSpeed = Dial.Look("Legs swing", 7, 1, 30, "", "How fast the legs swing.");
            public static readonly Dial LegDamping = Dial.Look("Legs settle", 0.65f, 0.1f, 1, "", "How soon the swinging ends. At 1 they don't swing back.");
            public static readonly Dial LegMemory = Dial.Look("Legs feel a push", 0.45f, 0.05f, 3, "s", "How long the legs feel a change of speed.");
            public static readonly Dial TuckSoon = Dial.Look("Feet up at a wall", 0.25f, 0, 1, "s", "How long before the boots would touch a wall they come up.");
            public static readonly Dial TuckThigh = Dial.Look("Feet up, thighs", -110, -110, 0, "°", "How far the thighs go up at a wall, at most.");
            public static readonly Dial TuckKnee = Dial.Look("Feet up, knees", 100, 0, 110, "°", "How far the knees bend at a wall, at most.");

            public static readonly Dial LeanMost = Dial.Look("Spine leans", 35, 0, 60, "°", "How far the spine bends towards a grip. Only on the others.");
            public static readonly Dial LeanTwist = Dial.Look("Chest turns", 25, 0, 60, "°", "How far the chest turns a shoulder towards a grip.");
            public static readonly Dial LeanShift = Dial.Look("Body moves", 25, 0, 50, "cm", "How far the whole body then moves towards a grip.");
            public static readonly Dial ArmUse = Dial.Look("Arm stretched", 96, 80, 98, "%", "How straight an arm gets.");   // in a nearly straight one the elbow jitters
            public static readonly Dial GripEase = Dial.Look("Hand to a grip", 0.25f, 0.1f, 3, "s", "How long a hand takes to a grip and back.");
            public static readonly Dial StumpEase = Dial.Look("Hand to a stump", 1.05f, 0.05f, 3, "s", "How long a hand takes to a stump and back.");   // as long as those clips take: below 0.95 it jerks
            public static readonly Dial HandFollow = Dial.Look("Hand to the next grip", 0.15f, 0.02f, 1, "s", "How long a hand takes from one grip to one nearby.");
            public static readonly Dial HandSpeed = Dial.Look("Hand's speed", 3, 0.5f, 20, "m/s", "A hand goes no faster than this from grip to grip.");
            public static readonly Dial HandTurn = Dial.Look("Hand's turn", 400, 50, 2000, "° per s", "A hand turns no faster than this on its way.");
            public static readonly Dial TurnedAside = Dial.Look("Chest follows the head", 60, 20, 90, "°", "The head turns this far off the chest, then the chest follows.");

            public static readonly Dial HoleJerk = Dial.Look("Hole, jerk", 6, 0, 30, "°", "How far the part that a stinger hits gives way, for a moment.");
            public static readonly Dial HoleFold = Dial.Look("Hole, bend", 100, 0, 130, "%", "How far the body bends round a hole or over a stump. 100: as in the approved poses.");
            public static readonly Dial HoleSide = Dial.Look("Hole in the side, bend", 80, 0, 130, "%", "The same for a hole in the side, on top of that.");
            public static readonly Dial HoleBack = Dial.Look("Hole in the back, bend", 50, 0, 130, "%", "How far it arches for a hole in the back.");
            public static readonly Dial HoleSpeed = Dial.Look("Hole, tempo", 100, 40, 200, "%", "How fast it all goes. At 100 it is over after 7.7 s.");
            public static readonly Dial HoleHand = Dial.Look("Hand to a wound", 0.75f, 0.2f, 3, "s", "How long a hand takes to a hole or a stump and back.");
            public static readonly Dial HoleBow = Dial.Look("Hole, head hangs", 25, 0, 40, "°", "How far the head hangs down at first. Only on the others.");
            public static readonly Dial HoleBowFor = Dial.Look("Hole, head hangs for", 2.5f, 0.5f, 6, "s", "How long. It ends sooner when the player looks around.");

            public static readonly Dial BlowFrom = Dial.Look("Blow, felt from", 2, 0, 10, "m/s", "Slower than this, hitting something does nothing.");   // below BlowFull whatever the two say
            public static readonly Dial BlowFull = Dial.Look("Blow, full at", 20, 12, 40, "m/s", "From here on it gets no worse. Bits and blood go by the same.");
            public static readonly Dial BlowBend = Dial.Look("Blow, bend", 100, 0, 130, "%", "How far the body closes round the place that was struck.");
            public static readonly Dial BlowLean = Dial.Look("Blow, leans away", 25, 0, 60, "°", "How far the whole body then tips away from it, about the head. 0: not at all.");
            public static readonly Dial BlowPush = Dial.Look("Push, bend", 45, 0, 100, "%", "How much of that a push does, before anything is hit.");
            public static readonly Dial BlowTempo = Dial.Look("Blow, tempo", 100, 40, 200, "%", "How soon he opens again. At 100 a full blow lasts 3.7 s.");
            public static readonly Dial BlowHead = Dial.Look("Blow, head goes on", 28, 0, 40, "°", "How far the head goes on, at most. Only on the others.");

            public static readonly Dial Fade = Dial.Look("Fade", 0.3f, 0.02f, 0.7f, "s", "From one move to the next.");   // the shortest clip that begins a move takes 0.7 s
            public static readonly Dial FadeFast = Dial.Look("Fade, sudden", 0.12f, 0.02f, 0.7f, "s", "The same for blows and other sudden moves.");
            public static readonly Dial FadeTurn = Dial.Look("Fade, joints", 270, 100, 2000, "° per s", "A joint turns no faster while a move fades into another.");
            public static readonly Dial BusyArms = Dial.Look("Blow on busy arms", 25, 0, 100, "%", "How much of a blow the arms show while the hands are busy.");
            public static readonly Dial ThrustAfter = Dial.Look("Thrust shows after", 0.15f, 0, 1, "s", "A push lasts this long before the body stretches out for it.");
        }

        // Which move plays, where there is more than one.
        public static class Moves
        {
            public static readonly Dial Fire = Dial.Look("Burning, which move", 0, 0, 2, "", "0: by chance, once for each fire. 1: always the first. 2: always the second. From the next fire on.").By(1).Next();
        }

        // Those that went limp. The joints' own limits aren't here: they are how far a person bends.
        public static class Bodies
        {
            public static readonly Dial Kept = Dial.Rule("Bodies that stay", 8, Staying.Fewest, Staying.Most, "", "When there are more, the oldest goes.").By(1);
            public static readonly Dial LimbsKept = Dial.Rule("Loose limbs that stay", 8, 0, 20, "", "Those of players who live on.").By(1);
            public static readonly Dial Pieces = Dial.Rule("Pieces in all", 100, 40, 200, "", "Of all bodies together.");
            public static readonly Dial Leaves = Dial.Rule("An old body goes after", 5, 0, 60, "s", "At the latest. Sooner if nobody sees it.");
            public static readonly Dial Stiff = Dial.Rule("Suit's stiffness", 20, 2, 100, "Nm", "How strongly a limp body's suit goes back to its shape.");   // above 100 the joints' greatest force decides
            public static readonly Dial Damp = Dial.Rule("Suit's damping", 45, 10, 100, "%", "Of its stiffness. How soon a limp body stops swinging.");
            public static readonly Dial Weight = Dial.Rule("A body's weight", 100, 25, 300, "%", "Of 112 kg.");
            public static readonly Dial DragLate = Dial.Rule("A body slows down", 1, Limbs.Drag, 3, "", "How much, once nothing has touched it for a while.");
            public static readonly Dial DragAfter = Dial.Rule("It slows down after", 5, 1, 60, "s", "Without a touch for this long.");
            public static readonly Dial Cuts = Dial.Rule("Cuts through a body", 3, 1, 5, "", "More than this do nothing.").By(1);
            public static readonly Dial Holes = Dial.Rule("Holes in a body", 6, 1, 10, "", "More than this do nothing.").By(1);
        }

        public static partial class Cutters
        {
            public static readonly Dial Burn = Dial.Rule("Stinger burns through in", 1, 0.2f, 5, "s", "So long on one spot of somebody. A spot that the beam has left cools as fast.");   // much shorter, and a beam that sweeps across a helmet would kill
            public static readonly Dial Near = Dial.Rule("Counts as the same spot", 15, 2, 50, "cm", "The beam may wander this far. Two holes are at least this far apart.");
            public static readonly Dial Through = Dial.Rule("Splitsaw counts within", 60, 20, 100, "%", "Of a limb's thickness, from its middle. More makes it easier to hit. A stinger hits what is under the crosshair.");
            public static readonly Dial Shoulder = Dial.Rule("Arm off, no nearer than", 8, Wound.AtShoulder * 100, 20, "cm", "Closer to the shoulder than this, a cut is deadly.");
            public static readonly Dial Hip = Dial.Rule("Leg off, no nearer than", 10, Wound.AtHip * 100, 25, "cm", "Closer to the hip than this, a cut is deadly.");
            public static readonly Dial Slant = Dial.Rule("Limb cut at a slant", 45, 0, Wound.Steepest, "°", "At most. A cut that is steeper is made less so.");
        }

        public static partial class Wounds
        {
            public static readonly Dial Hole = Dial.Rule("Width of a hole", 5, 1, 8, "cm", "What a stinger burns through a suit.").Next();   // dividing the skin for a smaller one takes too long
            public static readonly Dial Apart = Dial.Rule("Pieces part", 0.5f, 0, 5, "m/s", "How fast halves and limbs drift apart.").Next();
        }

        public static partial class Deaths
        {
            public static readonly Dial BlastPush = Dial.Rule("Blast throws a body", 4, 0, 20, "m/s", "One that is right beside it.").Next();
            public static readonly Dial ChargePush = Dial.Rule("Demolition charge throws a body", 10, 0, 30, "m/s", "One that is right beside it.").Next();
            public static readonly Dial ReactorPush = Dial.Rule("Reactor throws a body", 8, 0, 30, "m/s", "One that is right beside it.").Next();
            public static readonly Dial PushReach = Dial.Rule("Blast's reach", 2, 1, 4, "", "Times as far as it pushes parts, until the throw is nothing.").Next();
            public static readonly Dial ViewTurn = Dial.Look("View of the dead turns", 90, 10, 720, "° per s", "How fast the view follows the limp head, at most.");
            public static readonly Dial ViewAside = Dial.Look("View of the dead turns to their body", 90, 0, 120, "°", "At most, from where the limp head looks. At 0 one's own body is below the picture.");
            public static readonly Dial ViewOut = Dial.Look("View of the dead leans out", 0.45f, 0, 0.8f, "m", "Ahead of the face, while it turns to the body. Under 0.4 the chest hides the other half after a cut in two, and at 0 it looks down the neck, into the empty suit.");
        }
    }
}
