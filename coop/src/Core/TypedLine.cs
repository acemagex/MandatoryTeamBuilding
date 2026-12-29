// A line of text while it is typed: letters, backspaces and Enter, as the keyboard gives them for each frame. No game code here.
namespace ShipCoop
{
    public sealed class TypedLine
    {
        readonly int mLongest;
        public string Text { get; private set; } = "";
        public TypedLine(int longest) { mLongest = longest; }

        // True at Enter. What came after it in the same frame is left out.
        public bool Add(string typed)
        {
            foreach (var c in typed)
            {
                if (c == '\b') { if (Text.Length > 0) Text = Text.Substring(0, Text.Length - 1); }
                else if (c == '\n' || c == '\r') return true;
                else if (!char.IsControl(c) && Text.Length < mLongest) Text += c;
            }
            return false;
        }
    }
}
