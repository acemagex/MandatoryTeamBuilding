// Every number that decides how a body moves, as it stands now. Degrees, metres and seconds. The usual ones and how far each may go: Dials.Body.cs.
// The rules that use them are in BodyMotion.cs. All PCs in a session must use the same ones, or players see each other's legs elsewhere.
using From = ShipCoop.Dials.Body;

namespace ShipCoop
{
    public sealed class BodyFeel
    {
        static BodyFeel sNow; static int sNumber;
        public static BodyFeel Now { get { if (sNow == null || sNumber != Dials.Number) { sNumber = Dials.Number; sNow = new BodyFeel(); } return sNow; } }

        // ---- The hips stay behind the view

        public float HipsDown = From.HipsDown, HipsUp = From.HipsUp, HipsSide = From.HipsSide, HipsRoll = From.HipsRoll;   // how far the view can turn away before it drags them along
        public float BusyLimit = From.BusyLimit;   // the same, while a tool is aimed or a part held: nothing of the own body is in view then
        public float BusyAfter = From.BusyAfter;   // still busy for this long afterwards, so the body doesn't swing between two cuts
        public float LimitSpeed = From.LimitSpeed;   // degrees a second in which the limit narrows
        public float CatchUp = From.CatchUp;   // the time to get back under the view, nearly all of the way
        public float SpineShare = From.SpineShare / 100;   // of the turn between hips and view; the neck takes the rest

        // ---- Air that pulls turns the whole body, boots first

        public float PullAhead = From.PullAhead, PullAside = From.PullAside;   // how far off the view it may bring the hips: with the boots ahead of the player, and to the side or behind, where the neck has to bend back
        public float PullEase = From.PullEase;   // the way there and back, as long as air_pull_start takes

        // ---- Legs

        public float ThighRight = -40, ThighLeft = -32, KneeRight = 55, KneeLeft = 45, FootDown = 25;   // how they hang when no clip says so
        public float SwingAhead = From.SwingAhead, SwingSide = From.SwingSide, FoldUp = From.FoldUp;   // degrees for each m/s that the body is ahead of its legs
        public float SwingTurn = From.SwingTurn;   // degrees for each degree a second that the hips turn
        public float SwingMost = From.SwingMost, FoldMost = From.FoldMost;
        public float LegSpeed = From.LegSpeed, LegDamping = From.LegDamping;   // how fast they swing (radians a second), and how soon that ends: 1 is without coming back
        public float LegMemory = From.LegMemory;   // how long a change of speed is felt
        public float TuckSoon = From.TuckSoon, TuckThigh = From.TuckThigh, TuckKnee = From.TuckKnee;   // in front of a wall the feet are pulled up as far as they have to be: so many seconds before they would touch it, and no further than this

        // ---- Leaning towards what the hands hold

        public float LeanMost = From.LeanMost, LeanTwist = From.LeanTwist, LeanShift = From.LeanShift / 100;   // the spine bends, the chest turns the shoulder forward, then the whole body moves
        public float ArmUse = From.ArmUse / 100;   // an arm looks better not quite straight
        public float GripEase = From.GripEase;   // a hand's way to a grip and back
        public float StumpEase = From.StumpEase;   // and to a stump and back: as long as the clips take to bring the two together, or the hand would be there long before
        public float HandFollow = From.HandFollow;   // seconds in which a hand goes over from one grip to another nearby
        public float HandSpeed = From.HandSpeed;   // m/s at most: further away it takes longer, or the hand would be there within a frame or two, and pull the chest along as fast
        public float HandTurn = From.HandTurn;   // degrees a second at most: the same for a hand that has to turn a lot on its way
        public float TurnedAside = From.TurnedAside;   // the head goes this far off the chest, then the chest follows

        // ---- A hole in a living body, and a limb that is off

        public float HoleJerk = From.HoleJerk;   // degrees that the part that a stinger hits gives way, for a moment
        public float HoleFold = From.HoleFold / 100, HoleSide = From.HoleSide / 100, HoleBack = From.HoleBack / 100;   // how far the body bends around a hole: 1 is as in the approved poses. And how much of that for one in the side, and in the back
        public float HoleSpeed = From.HoleSpeed / 100;   // the tempo of it all: at 1 it is over after 7.7 s
        public float HoleHand = From.HoleHand;   // seconds that a hand takes to a hole and back
        public float HoleBow = From.HoleBow, HoleBowFor = From.HoleBowFor;   // degrees that the head hangs down at first, only on the others, and for how many seconds. It ends sooner when the player looks around

        // ---- A blow: the hull, a loose part, somebody's push

        public float BlowFrom = From.BlowFrom, BlowFull = From.BlowFull;   // m/s: below the first it does nothing, and from the second on it can't get any worse. What flies off goes by the same two
        public float BlowBend = From.BlowBend / 100, BlowPush = From.BlowPush / 100, BlowTempo = From.BlowTempo / 100, BlowHead = From.BlowHead;
        public float BlowLean = From.BlowLean;   // degrees that the whole body tips away from the hardest blow

        // ---- Clips

        public float Fade = From.Fade, FadeFast = From.FadeFast;
        public float FadeTurn = From.FadeTurn;   // degrees a second: where a joint has further to go than that allows, the fade takes longer
        public float BusyArms = From.BusyArms / 100;   // how much of a blow the arms show while a clip needs the hands somewhere: at the collar, or on the legs
        public float ThrustAfter = From.ThrustAfter;   // a push must last this long before the body stretches out for it
    }
}
