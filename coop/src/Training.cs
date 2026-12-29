// The training can't be shared, so nobody hosts in it: Host is refused there, and loading it ends a session, telling everyone why.
// Free Play is never part of it. Later training ships and lessons, in careers past the first training, are shared: they worked in the
// 0.17.2 play test (the author, 2026-12-23), so the mark the game puts on such ships doesn't count here.
using BBI.Unity.Game;

namespace ShipCoop
{
    public static class Training
    {
        public const string Refused = "You can't host in the training. You can start co-op once you've finished it.";
        public const string Ended = "You've stopped hosting, as the training can't be shared. You can start co-op once you've finished it.";
        public const string ForGuests = "The host has started a training, which can't be shared, so they've stopped hosting. Join again when they host their next ship";

        // A career whose training isn't finished loads the training instead of a ship from the job board.
        public static bool In(GameSession.SessionType type)
        {
            var service = PlayerProfileService.Instance;
            return type == GameSession.SessionType.Career && service != null && service.ValidProfileLoaded() && !service.Profile.TutorialCompleted;
        }

        public static bool TestGap;   // for tests: as while the training loads, when the game doesn't say yet that it is a career

        public static bool Here { get { return !TestGap && Game.Scene != SceneLoader.SceneType.FrontEnd && In(GameSession.CurrentSessionType); } }
    }
}
