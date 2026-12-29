// While a guest is connected and the host is in a career, the host chooses the ship for everyone (Core\HostBoard.cs says when). A guest's
// game would sell the ship in the bay as soon as they claimed one on their own job board: their copy of the host's, or their own.
// The host's ships on that board are ShipBoard.cs. This also holds before those are there, and when they can't be shown.
using BBI.Unity.Game;

namespace ShipCoop
{
    static class Choosing
    {
        public static bool TestOld;   // for tests: as it was before B-024
        public static int Stopped;   // for tests

        const string HostChooses = "The host chooses the ship for everyone. Leave the session to claim one of your own.";
        const string OnItsWay = "The host chooses the ship for everyone, and their list is on its way. Leave the session to claim one of your own.";

        public static void Patch(PatchSet patches)
        {
            patches.Add(typeof(JobBoardScreenController), "SetupCurrentlySelectedShipForSpawn", before: "BeforeClaim");
            patches.Add(typeof(JobBoardScreenController), "ClaimNewShipButtonClicked", before: "BeforeAsked", optional: true);   // the one above is enough to protect the ship
        }

        // Whether this player may claim a ship now, and if not, why.
        public static Claim Now
        {
            get
            {
                var coop = Coop.Instance; var session = coop.Session;
                if (TestOld || session == null || session.IsHost) return Claim.Free;
                var following = Campaign.Following && Campaign.InCareer; var level = coop.Level;   // following: the ship in their bay is the host's
                return Claims.For(following || (session.Joined && session.State != Link.Failed), following || (HabCrew.Now != null && HabCrew.Now.Round != 0),
                    level == null ? (bool?)null : level.Career, ShipBoard.Said, ShipBoard.Coming);
            }
        }

        public static void Tell() { Coop.Instance.Tell(Now == Claim.OnItsWay && !ShipBoard.Shown ? OnItsWay : HostChooses, 10); }

        // The button, before the game asks anything. With the host's ships there, it is a vote (ShipBoard.cs).
        static bool BeforeAsked(JobBoardScreenController __instance)
        {
            if (ShipBoard.Shown || Now == Claim.Free) return true;
            Stopped++;
            Tell();
            HabCrew.CloseSoon(__instance);
            return false;
        }

        // What takes the ship and sells the one in the bay, whatever way led there. For every card, also that of the ship in the bay: the game
        // sells it for that one too. A shift on their own ship never comes by here.
        static bool BeforeClaim()
        {
            if (Now == Claim.Free) return true;
            Stopped++;
            Tell();
            return false;
        }
    }
}
