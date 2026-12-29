// What the game calls a key in its list of pictures, from Unity's name for it, which is the one in our settings file.
namespace ShipCoop
{
    public static class KeyNames
    {
        static readonly string[] sMouse = { "LeftButton", "RightButton", "MiddleButton", "Button4", "Button5", "Button6", "Button7" };

        // Most are the same, some but for a capital letter. A key that the game has no picture for keeps its name.
        public static string OfGame(string unity)
        {
            if (unity.StartsWith("Alpha")) return "Key" + unity.Substring(5);
            if (unity.StartsWith("Keypad")) return "Pad" + unity.Substring(6);
            return unity.StartsWith("Mouse") && int.TryParse(unity.Substring(5), out var button) && button < sMouse.Length ? sMouse[button] : unity;
        }
    }
}
