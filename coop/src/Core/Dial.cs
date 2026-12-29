// A number that can be tuned while playing: what it is called, what it usually is, and how far it may go.
// It is declared in one line in a Dials*.cs file and used like the constant it replaces. No game code here.
// What the menu, the message and the saved sets make of it, and the traps: docs/design/dev-menu.md.
using System;
using System.Globalization;

namespace ShipCoop
{
    public enum Sort
    {
        Crew,       // friends agree on it: in F8 for everybody, kept in the host's settings file
        Rule,       // can change what is hit, hurt, moved or paid
        Look,       // only what is seen and heard
    }

    public enum Counts { AtOnce, NextTime, NextShip }   // when a change shows. NextTime: with the next body, the next drop

    public sealed class Dial
    {
        public readonly Sort Sort;
        public readonly string Name, Unit, About;
        public readonly float Usual, Least, Most;
        public readonly bool OnOff;                             // 0 or 1

        public float Step { get; private set; }                 // one turn of the wheel
        public Counts Counts { get; private set; }
        public string Section { get; private set; }             // where a crew rule stands in the settings file
        public string Setting { get; private set; }
        public string[] Before { get; private set; } = new string[0];   // its keys in earlier versions

        public string Key { get; internal set; }                // "grapple.slack", from where it stands. The list sets it
        public string Group { get; internal set; }              // "Grapple", for the menu
        public float Now { get; internal set; }                 // what counts here: the host's, or ours
        public float Own { get; internal set; }                 // ours, for when we host or play alone
        public float Then { get; internal set; }                // what was usual when Own was chosen: another version may have had something else

        Dial(Sort sort, string name, float usual, float least, float most, string unit, string about, bool onOff)
        {
            Sort = sort; Name = name; Unit = unit; About = about; Usual = usual; Least = least; Most = most; OnOff = onOff;
            Step = onOff ? 1 : Round((most - least) / 50);
            Now = Own = Then = usual;
        }

        // ---- Declaring one

        public static Dial Switch(string name, bool usual, string about) => new Dial(Sort.Crew, name, usual ? 1 : 0, 0, 1, "", about, true);
        public static Dial Crew(string name, float usual, float least, float most, string unit, string about) => new Dial(Sort.Crew, name, usual, least, most, unit, about, false);
        public static Dial Rule(string name, float usual, float least, float most, string unit, string about) => new Dial(Sort.Rule, name, usual, least, most, unit, about, false);
        public static Dial Look(string name, float usual, float least, float most, string unit, string about) => new Dial(Sort.Look, name, usual, least, most, unit, about, false);

        public Dial Kept(string section, string setting) { Section = section; Setting = setting; return this; }
        public Dial Was(params string[] keys) { Before = keys; return this; }
        public Dial By(float step) { Step = step; return this; }
        public Dial Next() { Counts = Counts.NextTime; return this; }
        public Dial NextShip() { Counts = Counts.NextShip; return this; }

        // ---- Using it

        // "var x = Slack" is the dial and not the number: write "float x = Slack". And "==" between two dials asks whether they are the same one.
        public static implicit operator float(Dial dial) => dial.Now;
        public bool On => Now >= 0.5f;
        public int Whole => (int)Math.Round(Now);               // for a number of things
        public bool Changed => Now != Usual;
        public bool Fits(float value) => value >= Least && value <= Most && (!OnOff || value == 0 || value == 1);   // "not a number" fits nowhere

        // ---- As text, which has the point on every PC, also where people write 9,5

        public override string ToString() => Text(Now);
        public string Show(float value) => OnOff ? (value >= 0.5f ? "on" : "off") : Unit == "" ? Text(value) : Text(value) + (Unit[0] == '%' || Unit[0] == '°' ? "" : " ") + Unit;
        internal static string Text(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        // What somebody typed: with a comma as well, and with or without the unit.
        public bool Typed(string text, out float value)
        {
            text = (text ?? "").Trim();
            if (Unit != "" && text.EndsWith(Unit, StringComparison.OrdinalIgnoreCase)) text = text.Substring(0, text.Length - Unit.Length).TrimEnd();
            return float.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
                && !float.IsNaN(value) && !float.IsInfinity(value);   // both can be written as words
        }

        // Down to 1, 2 or 5 of its size: a fiftieth of 0 to 30 is 0.6, and a wheel that turns by 0.5 is easier to read.
        static float Round(float step)
        {
            if (!(step > 0)) return 0;
            var exact = step * 1.0001;                          // 0.02 is a little less than that as a float
            var size = Math.Pow(10, Math.Floor(Math.Log10(exact)));
            var much = exact / size;
            return (float)((much >= 5 ? 5 : much >= 2 ? 2 : 1) * size);
        }
    }

    // Some that only fit together. Why: the sentence for whoever turns one of them too far.
    public sealed class DialPair
    {
        public readonly string Why;
        public readonly Func<bool> Holds;
        public readonly Dial[] Of;

        public DialPair(string why, Func<bool> holds, params Dial[] of) { Why = why; Holds = holds; Of = of; }
    }
}
