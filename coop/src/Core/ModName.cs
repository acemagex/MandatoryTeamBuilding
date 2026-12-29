namespace ShipCoop
{
    // What the mod is called, for everything that says it: the game's menus, F8, the log and the reports. Its file, its id and its settings keep theirs.
    public static class ModName
    {
        public const string Long = "Comprehensive Hardspace Shipbreaker Co-Op mod", Short = "Comp. HSSB Co-Op";

        // Its lines in the game's log begin with the short name. Earlier ones count too, as a report also takes from the log of the start before.
        static readonly string[] sInLog = { Short, "Comp. HSSB Co-Op", "Ship Co-op" };
        public static bool IsIn(string line)
        {
            foreach (var name in sInLog) if (line.Contains(name)) return true;
            return false;
        }
    }
}
