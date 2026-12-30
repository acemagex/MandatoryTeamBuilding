namespace ShipCoop
{
    // What the mod is called, for everything that says it: the game's menus, F8, the log and the reports. Its file, its id and its settings keep theirs.
    public static class ModName
    {
        public const string Name = "Mandatory Team Building";

        // Its lines in the game's log begin with it. Earlier names count too, as a report also takes from the log of the start before.
        static readonly string[] sInLog = { Name, "Comp. HSSB Co-Op", "Ship Co-op" };
        public static bool IsIn(string line)
        {
            foreach (var name in sInLog) if (line.Contains(name)) return true;
            return false;
        }
    }
}
