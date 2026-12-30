// How a player's body goes along with a roll, on the real suit: each roll as a clip and with pictures, and how deep hands and forearms go into the suit.
using System;
using System.IO;
using System.Linq;

namespace ShipCoop
{
    static partial class Bench
    {
        const float RollLasts = 4, RollAfter = 4, RollGoes = 2.5f, RollRests = 1;   // seconds: how long the key is held, and what is filmed after it. And of the two keys one after the other, how long the first is held, and nothing after it. The second one is held until he will stop as straight as he began

        static void RollFilms(BodyShape suit, string some)
        {
            sGirth = new Girth(sBody, suit); var whole = suit.Whole(); whole.Add(Thrusters());
            var all = new[]
            {
                new { Name = "1-roll-left", Tool = Tool.None, With = Push.None, First = Push.RollLeft, Then = Push.None }, new { Name = "2-roll-right", Tool = Tool.None, With = Push.None, First = Push.RollRight, Then = Push.None }, new { Name = "3-roll-right-tool", Tool = Tool.Cutter, With = Push.None, First = Push.RollRight, Then = Push.None },
                new { Name = "4-roll-left-then-right", Tool = Tool.None, With = Push.None, First = Push.RollLeft, Then = Push.RollRight }, new { Name = "5-roll-left-and-forward", Tool = Tool.None, With = Push.Forward, First = Push.RollLeft, Then = Push.None },
                new { Name = "6-roll-tap", Tool = Tool.None, With = Push.None, First = Push.RollRight, Then = Push.None }, new { Name = "7-roll-left-tool", Tool = Tool.Cutter, With = Push.None, First = Push.RollLeft, Then = Push.None }
            }.Where(r => some == "" || r.Name.Contains(some)).ToArray();
            float[] once = { 0.5f, 1, 2, 3.5f, 4.4f, 5.2f, 7 }, both = { 1, 2.4f, 3.4f, 4.5f, 6.5f, 7.4f, 9.5f }, tap = { 0.2f, 0.4f, 0.7f, 1.1f, 1.8f, 2.6f, 3.8f }; const int Wide = 250, High = 350; var sheet = new Picture(once.Length * Wide, all.Length * High);
            for (var n = 0; n < all.Length; n++)
            {
                var roll = all[n]; var p = new Player(); Do(Calm, roll.With, roll.Tool)(p); var from = p.Film.Count; p.Motion.Girth = sGirth;
                var two = roll.Then != Push.None; var times = two ? both : roll.Name.EndsWith("tap") ? tap : once;
                Do(two ? RollGoes : roll.Name.EndsWith("tap") ? 0.3f : RollLasts, roll.With | roll.First, roll.Tool)(p); if (two) Do(RollRests, roll.With, roll.Tool)(p); while (two && p.Rolled + p.Spins / 2 < 0) Do(Frame, roll.With | roll.Then, roll.Tool)(p); Do(RollAfter, roll.With, roll.Tool)(p);
                Console.WriteLine("  " + roll.Name + ": it has turned by " + p.Rolled.ToString("F0") + " degrees"); Measure(p.Film, from, whole); Helmets("", p.Film, from, whole); Leads(p.Film, from);
                if (roll.Tool != Tool.None || roll.With != Push.None) { var calm = new Player(); Do(Calm + RollLasts, roll.With, roll.Tool)(calm); Console.WriteLine("    the same without a roll:"); Measure(calm.Film, from, whole); }
                for (var t = 0; t < times.Length; t++) { var snap = p.Film[from + (int)(times[t] / Frame)]; var middle = new P3(0, 1.05f, 0.1f); Draw(sheet, t * Wide, n * High, Wide, High, middle + new P3(0.5f, 0.1f, 3.1f), middle, 42, whole, Standing(snap)); }
                Out(roll.Name, p.Film); File.WriteAllText(Path.Combine(sOut, "scenes", roll.Name + ".json"), "{\"from\": " + N(Calm) + ", \"tool\": " + (roll.Tool != Tool.None ? "true" : "false") + ", \"rate\": " + Rate + ", \"standing\": " + N(sBody.Eyes) + "}\n");
            }
            sheet.Save(Path.Combine(sOut, "rolls.png"));
        }

        // How far the shoulders and the hips have rolled against the view, twice a second: above 0 they are ahead of it on the way that it turns. And how fast each hand moves against the chest.
        static void Leads(System.Collections.Generic.List<Snap> film, int from)
        {
            float Rolls(Q4 of) => of.AngleAbout(P3.Ahead); var chest = new System.Text.StringBuilder(); var hips = new System.Text.StringBuilder(); var hands = new System.Text.StringBuilder();
            for (var f = from; f + 30 < film.Count; f += 30)
            {
                Joints j = Standing(film[f]), next = Standing(film[f + 30]); Q4 view = j.Turned(Bones.Head), up = j.Turned(Bones.Spine3); chest.Append(' ').Append((-Rolls(view.Back * up)).ToString("F0")); hips.Append(' ').Append((-Rolls(view.Back * j.Turned(Bones.Pelvis))).ToString("F0"));
                foreach (var hand in new[] { Bones.LeftHand, Bones.RightHand }) hands.Append(hand == Bones.LeftHand ? " " : "/").Append((((next.Turned(Bones.Spine3).Back * (next.At(hand) - next.At(Bones.Spine3))) - (up.Back * (j.At(hand) - j.At(Bones.Spine3)))).Length * 200).ToString("F0"));
            }
            Console.WriteLine("     every half second, against the head, in degrees to the right: shoulders" + chest + "; hips" + hips + "; hands against the chest, cm a second, left/right:" + hands);
        }
    }
}
