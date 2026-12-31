// What the key does to a story scene in the evening, when the game takes one for over, and the game's names for the keys, without the game.
namespace ShipCoop
{
    static partial class Tests
    {
        [Group("evening")]
        static void EveningTests()
        {
            Test("the key ends a scene that is running, and starts one that is only announced", EveningPressed);
            Test("the game takes a scene of any length for over", EveningPast);
            Test("a scene that waits for its end is told once nothing else does", EveningTold);
            Test("the way to bed is sent again when it got lost", EveningBed);
            Test("a scene in the box of a message ends only once the button is taken", BoxReady);
            Test("a scene that is ended still adds the counters it has ahead of it", BoxCounters);
            Test("every kind of key has the game's name", KeysNamed);
        }

        static void EveningPressed()
        {
            Check(EveningSkip.Pressed(scene: true, begun: true, over: false) == EveningKey.End, "one that is running");
            Check(EveningSkip.Pressed(scene: true, begun: false, over: false) == EveningKey.Begin, "one that is only announced");
            Check(EveningSkip.Pressed(scene: false, begun: false, over: false) == EveningKey.Nothing, "an ordinary morning");
            Check(EveningSkip.Pressed(scene: false, begun: true, over: true) == EveningKey.Nothing, "on the way to bed");
            Check(EveningSkip.Pressed(scene: true, begun: false, over: true) == EveningKey.Nothing, "the game starts none when one is over, so neither do we");
        }

        // As Hab3DController.Update asks: the length as a float, and then more than that and the pause together.
        static void EveningPast()
        {
            foreach (var length in new[] { 0, 23.26, 45.95, 58, 60.75, 61, 74.7, 89.12, 600 })
                foreach (var pause in new[] { 0f, 3, 5.5f })
                {
                    var past = EveningSkip.Past(length, pause);
                    Check(past > (float)length + pause, length + " s and " + pause + " s");
                    Check(past < length + pause + 0.05, "no more than needed: " + past);
                }
        }

        static void EveningTold()
        {
            Check(!EveningSkip.Tell(waits: true, since: 0.1f), "too soon: the stopped voice does it");
            Check(EveningSkip.Tell(waits: true, since: EveningSkip.Patience), "never told");
            Check(!EveningSkip.Tell(waits: false, since: 5), "it knows already, and would count twice");
            Check(EveningSkip.Hush < 6, "the next morning's own voice would be stopped too");
        }

        static void EveningBed()
        {
            Check(!EveningSkip.Again(over: true, since: 1.2f), "the screen is still getting dark");
            Check(EveningSkip.Again(over: true, since: EveningSkip.ToBed), "never sent again");
            Check(!EveningSkip.Again(over: false, since: 60), "in the morning");
        }

        static void BoxReady()
        {
            Check(!BoxSkip.Ready(taken: false, at: 0.4), "the button would be taken after it was given back, and stay grey for good");
            Check(BoxSkip.Ready(taken: true, at: 0.4), "taken at once, as at rank 7");
            Check(BoxSkip.Ready(taken: false, at: BoxSkip.Patience), "a scene that never takes it could not be ended");
        }

        // The longest of the scenes has two: one in the middle, and one that gives the button back.
        static void BoxCounters()
        {
            var two = new[] { 238.3, 279.1 };
            Check(BoxSkip.Next(two, 10) == 0, "both are still to come");
            Check(BoxSkip.Next(two, 238.3) == 1, "the first is there and would be added twice");
            Check(!BoxSkip.Told(two, 240), "the button isn't back yet");
            Check(BoxSkip.Next(two, 280) == 2 && BoxSkip.Told(two, 280), "all of it is told, so the rest may play");
            Check(!BoxSkip.Told(new double[0], 30), "a scene without any is ended by stopping it");
        }

        static void KeysNamed()
        {
            foreach (var key in new[] { "N N", "F8 F8", "Space Space", "Alpha5 Key5", "Keypad5 Pad5", "KeypadEnter PadEnter", "Mouse0 LeftButton", "Mouse3 Button4", "MouseX MouseX", "Mouse9 Mouse9", "LeftAlt LeftAlt" })
            {
                var two = key.Split(' ');
                Check(KeyNames.OfGame(two[0]) == two[1], two[0] + " is called " + KeyNames.OfGame(two[0]));
            }
        }
    }
}
