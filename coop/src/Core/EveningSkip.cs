// What the key that skips dialog does to a story scene in the evening, and when such a scene is over (Evening.cs). No game code, so
// the tests can check it.
namespace ShipCoop
{
    public enum EveningKey { Nothing, Begin, End }

    public static class EveningSkip
    {
        public const float Hush = 1.5f;       // seconds after the press in which a voice that still begins is stopped too. The next morning's is at least 6 s away
        public const float Patience = 0.7f;   // seconds that a scene of the third kind gets to hear of its own end, from the voice that was stopped
        public const float ToBed = 4;         // seconds from the end of a scene until the game is told again to go to bed. By itself it takes 1

        // A scene that is only announced is started, and not ended: nobody loses one they haven't heard, and nobody sits there with nothing going on.
        public static EveningKey Pressed(bool scene, bool begun, bool over) => !scene || over ? EveningKey.Nothing : begun ? EveningKey.End : EveningKey.Begin;

        // The count from which on the game goes to bed. It asks for more than the scene's length and the pause after it, and reckons in floats.
        public static float Past(double length, float pause) => (float)length + pause + 0.01f;

        // Whether we have to tell a scene of the third kind that it is over, as nothing in the game does.
        public static bool Tell(bool waits, float since) => waits && since >= Patience;

        // Whether the way to bed got lost: the scene is over, and the Hab has been neither in bed nor in the morning since.
        public static bool Again(bool over, float since) => over && since >= ToBed;
    }
}
