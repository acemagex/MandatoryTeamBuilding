// What the co-op menu says: its rows, its questions and the crew's line (docs\design\co-op-menu.md). No game code here, so that the tests can
// ask for every case. Names in capitals come from the game's own font, which writes them so: here they are as people write them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ShipCoop
{
    // In the game's question box.
    public sealed class CoopQuestion
    {
        public string Title = "", Text = "", No = "", Yes = "";   // without Yes there is only one button
        public CoopDoes Does;                                     // what Yes does
        public bool Hold;                                         // Yes has to be held: a slip would cost everybody the shift
    }

    public static class CoopWords
    {
        public const string Button = "CO-OP", GoesOn = "Site remains active";
        public static readonly string[] Tabs = { "Crew", "Crew rules", "Your game" };
        public static readonly string[] Gores = { "Full", "Reduced", "Off" };
        static readonly float[] sTools = { 0, 0.5f, 1 };
        static readonly string[] sToolNames = { "Off", "Low", "Normal" };

        // These told the player to press F8, and ByF8 still does, when CO-OP isn't there. noCareer: they are on the page with the careers, which has no CO-OP.
        public static string HostHint(bool noCareer) => "To let friends join you, " + Menu(noCareer) + "HOST.";
        public static string JoinAgain(bool noCareer) => " To go back, " + Menu(noCareer) + "GO THERE.";
        static string Menu(bool noCareer) => (noCareer ? "choose or start a career. Then " : "") + "open CO-OP in the menu and choose ";
        public const string ByF8 = " To go to the host's ship, press F8, Disconnect, then join again.";
        static readonly string[] sWays = { ByF8, JoinAgain(true), JoinAgain(false) };
        public static string WithoutWay(string why) => sWays.Aggregate(why, (left, way) => left.Replace(way, ""));   // the reason alone, whichever of them it was said with

        public const string NoSteam = "Steam isn't ready. Check that it is running and online, then start the game again.", NoSteamAtWork = "Steam isn't ready. Go to the main menu once.";

        public static CoopRow[] Rows(CoopTab tab, CoopSeen seen, DialList rules)
        {
            return (tab == CoopTab.Rules ? Rules(seen, rules) : tab == CoopTab.Yours ? Yours(seen) : seen.Together ? Crew(seen).Concat(Session(seen)) : Alone(seen)).ToArray();
        }

        const string Ended = "The session has ended", Lost = "Connection lost";

        static CoopRow Head(string name) => new CoopRow { Shape = CoopShape.Head, Name = name };
        static CoopRow Press(CoopDoes does, string name, string button, string about) => new CoopRow { Shape = CoopShape.Button, Does = does, Name = name, Button = button, About = about };

        // ---- The crew's tab

        static IEnumerable<CoopRow> Alone(CoopSeen seen)
        {
            var busy = seen.Link != CoopLink.None;
            var over = seen.Link == CoopLink.Over; var gone = over || seen.Link == CoopLink.Lost;
            yield return Head(gone ? "Session" : seen.Steam ? "Host" : "Steam isn't ready");
            if (gone) yield return Press(CoopDoes.Cancel, over ? Ended : Lost, "Leave", (over ? Sentence(seen.Why) : "Trying to reach the host again.") + "\nYou can go on alone. To host or join somebody, leave first.");
            else if (busy) yield return Press(CoopDoes.Cancel, seen.Link == CoopLink.Asking ? "Creating a session" : "Joining", "Cancel", "Waiting for " + (seen.Link == CoopLink.Asking ? "Steam." : "the host's answer."));
            else
            {
                var host = Press(CoopDoes.Host, "Host for Steam friends", "Host", !seen.Steam ? (seen.AtWork ? NoSteamAtWork : NoSteam) : seen.CantHost != "" ? seen.CantHost
                    : "Opens a session for up to three friends. " + (seen.AtWork ? "They load the ship you are in, as it is now." : "Invite them, then continue your career or start Free Play.")
                    + "\nTo join, choose a friend who is hosting, or accept an invite in Steam.");
                host.Grey = !seen.Steam || seen.CantHost != "";
                yield return host;
            }
            yield return Head("Join a friend");
            var hosts = seen.Friends.Where(f => f.Hosts).ToArray();
            if (!seen.Steam || hosts.Length == 0) yield return new CoopRow { Shape = CoopShape.Words, Name = seen.Steam ? "No friend is hosting right now" : "No friends to show without Steam", Grey = true };
            else foreach (var friend in hosts)
            {
                var join = Press(CoopDoes.Join, friend.Name, "Join", "Joins " + friend.Name + " and loads the ship that they are in.");
                join.Tag = "is hosting"; join.Friend = friend.Id; join.Grey = busy;
                yield return join;
            }
            yield return Head("Help");
            yield return Report(seen);
        }

        // A row for each player, whoever asks: the host first.
        static IEnumerable<CoopRow> Crew(CoopSeen seen)
        {
            yield return Head("Crew, " + seen.Players.Length + " of " + ShipCoop.Session.MaxPlayers);
            foreach (var player in seen.Players.OrderBy(p => p.Id))
            {
                var me = player.Id == seen.Me;
                yield return new CoopRow
                {
                    Shape = CoopShape.Words, Name = player.Name, Suit = player.Id, Signal = me ? CoopSignal.None : player.Signal,
                    Tag = player.Id == 0 ? me ? "You, host" : "Host" : me ? "You" : "",
                    Says = player.Different != "" ? (me ? "Your" : "Their") + " ship is different" : Where(player.Where, me && seen.Astray),
                    About = player.Different == "" ? "" : "What is different about " + (me ? "your" : player.Name + "'s") + " ship: " + player.Different
                };
            }
        }

        public static string Where(CoopWhere where, bool astray = false) => where switch
        {
            CoopWhere.InShip => "In the ship", CoopWhere.NoShip => "No ship yet", CoopWhere.InHab => "In the Hab",
            CoopWhere.Ready => "Ready", CoopWhere.NotReady => "Not ready", CoopWhere.EndScreen => "On the end screen", CoopWhere.InCall => "In a call", CoopWhere.Unknown => "",
            _ => astray || where == CoopWhere.Out ? "Not in the ship" : "Not in the ship yet"
        };

        static IEnumerable<CoopRow> Session(CoopSeen seen)
        {
            if (seen.Guest && seen.Astray)
            {
                yield return Head(seen.HostName + "'s ship");
                yield return Press(CoopDoes.GoThere, "You are not in it", "Go there", (seen.Why == "" ? "" : seen.Why + "\n") + "Joins " + seen.HostName + " again and loads the ship as it is now.");
            }
            if (!seen.Guest)
            {
                yield return Head("Invite");
                if (seen.HomeNetwork) yield return new CoopRow { Shape = CoopShape.Words, Name = "Hosting on your home network", Says = "Address and code: F8", Grey = true };
                else if (seen.Full) yield return new CoopRow { Shape = CoopShape.Words, Name = "The crew is full", Grey = true };
                else
                {
                    foreach (var friend in seen.Friends.Where(f => !seen.Players.Any(p => p.Name == f.Name)))   // whoever is here already is a row above
                    {
                        var invite = Press(CoopDoes.Invite, friend.Name, friend.Invited ? "Invited" : "Invite", "Asks " + friend.Name + " to join you. They get an invite in Steam.");
                        invite.Tag = "is in the game"; invite.Friend = friend.Id;
                        yield return invite;
                    }
                    yield return Press(CoopDoes.OpenSteam, "Invite friends", "Open Steam", "Opens Steam's own list of friends, also with those who don't have the game open.");
                }
            }
            yield return Head("Session");
            yield return Report(seen);
            yield return seen.Guest ? Press(CoopDoes.Leave, "Disconnect", "Leave", "Leaves " + seen.HostName + "'s session." + (seen.AtWork ? " You can carry on in your own copy of the ship." : ""))
                : Press(CoopDoes.End, "End session", "End", "Ends it for everybody." + (seen.Players.Length > 1 ? " The others can carry on, each in their own copy of the ship." : ""));
        }

        static CoopRow Report(CoopSeen seen) => Press(CoopDoes.Report, "Report a problem", "Write", "Saves what the mod has noted in the last minutes, and asks what went wrong." + (seen.Guest ? " " + seen.HostName + " gets it too." : ""));

        // ---- The crew's rules. A guest sees the host's, in grey, and can still choose one to read what it does

        static IEnumerable<CoopRow> Rules(CoopSeen seen, DialList rules)
        {
            var guest = rules.Following;
            yield return Head(guest ? "Set by " + seen.HostName + ". You can only look" : seen.Link == CoopLink.Hosting ? "Changes reach the others at once" : "They count when you host");
            foreach (var dial in rules.Crew)
            {
                var value = guest ? dial.Now : dial.Own;
                yield return new CoopRow
                {
                    Shape = dial.OnOff ? CoopShape.Switch : CoopShape.Slider, Does = CoopDoes.Rule, Dial = dial, Name = dial.Name, About = dial.About, Grey = guest,
                    On = value == 1, Says = dial.OnOff ? OnOff(value == 1) : value == 0 && dial == Dials.Throw.Speed ? "Off" : dial.Show(value), Share = dial.OnOff ? 0 : (value - dial.Least) / (dial.Most - dial.Least)
                };
            }
        }

        static string OnOff(bool on) => on ? "Enabled" : "Disabled";

        // What a rule becomes, so many steps further, or null when it is at its end. A switch goes over whichever way.
        public static float? Turned(Dial dial, int by)
        {
            if (by == 0) return null;
            if (dial.OnOff) return dial.Own == 1 ? 0 : 1;
            var to = (float)Math.Round(Math.Max(dial.Least, Math.Min(dial.Most, dial.Own + by * dial.Step)), 4);
            return to == dial.Own ? (float?)null : to;
        }

        // With the mouse on the slider: share of its way, in steps.
        public static float At(Dial dial, float share)
        {
            var value = dial.Least + Math.Max(0, Math.Min(1, share)) * (dial.Most - dial.Least);
            return (float)Math.Round(Math.Max(dial.Least, Math.Min(dial.Most, dial.Least + (float)Math.Round((value - dial.Least) / dial.Step) * dial.Step)), 4);
        }

        // ---- The player's own four

        static IEnumerable<CoopRow> Yours(CoopSeen seen)
        {
            yield return Head("Only for you. Nobody else's game changes");
            yield return new CoopRow { Shape = CoopShape.Switch, Does = CoopDoes.LevelMe, Name = "Level me", On = seen.LevelMe, Says = OnOff(seen.LevelMe), About = "Hold both roll buttons (Q and E) while still to turn level with the spawn platform." };
            yield return new CoopRow { Shape = CoopShape.Switch, Does = CoopDoes.Chat, Name = "Text chat", On = seen.Chat, Says = OnOff(seen.Chat), About = "Press Enter to type to the others. Their lines show like the crew's comms." };
            yield return new CoopRow { Shape = CoopShape.List, Does = CoopDoes.Gore, Name = "Gore", Says = Gores[Math.Max(0, Math.Min(2, seen.Gore))], About = "Changes only what you see and hear. Bodies are there for everyone." };
            yield return new CoopRow { Shape = CoopShape.List, Does = CoopDoes.Tools, Name = "Other players' cutters and grapples", Says = Loud(seen.Tools), About = "How loud you hear them." };
        }

        // The settings file can have any number.
        static string Loud(float tools) { var i = Array.IndexOf(sTools, tools); return i >= 0 ? sToolNames[i] : (int)Math.Round(tools * 100) + "%"; }

        // The next one in a list of the game goes round at its ends.
        public static int Round(int now, int by, int many) => ((now + by) % many + many) % many;

        public static float Louder(float tools, int by)
        {
            var i = Array.IndexOf(sTools, tools);
            if (i < 0) return by > 0 ? sTools.FirstOrDefault(t => t > tools) : sTools.Last(t => t < tools || t == 0);   // to the nearest on that side
            return sTools[Round(i, by, sTools.Length)];
        }

        // ---- One line about the crew, in the pause menu. Its first word is ours (Button)

        public static string Line(CoopSeen seen)
        {
            if (!seen.Together) return seen.Link switch { CoopLink.Asking => "creating a session", CoopLink.Joining => "joining", CoopLink.Lost => Lost.ToLowerInvariant(), CoopLink.Over => Ended.ToLowerInvariant(), _ => "off" };
            var others = seen.Players.Where(p => p.Id != seen.Me).OrderBy(p => p.Id).Select(p => p.Name + (p.Ping < 0 ? "" : " " + p.Ping + " ms")).ToArray();
            return others.Length == 0 ? "hosting, nobody has joined yet" : seen.Players.Length + " players. " + string.Join(", ", others);
        }

        // ---- The questions

        public static string Names(string[] names) => names.Length == 0 ? "nobody" : names.Length == 1 ? names[0] : string.Join(", ", names.Take(names.Length - 1).ToArray()) + " and " + names[names.Length - 1];

        // Before DISCONNECT and END SESSION. Null: it needs no question. A host who is alone in it takes it from nobody.
        public static CoopQuestion Before(CoopDoes does, CoopSeen seen)
        {
            var others = seen.Others;
            if (does == CoopDoes.Leave) return new CoopQuestion { Title = "Disconnect?", Text = "You leave " + seen.HostName + "'s session." + (seen.AtWork ? "\n\nYou stay in the ship, in your own copy of it." : ""), No = "No", Yes = "Leave", Does = does };
            if (does != CoopDoes.End || others.Length == 0) return null;
            return new CoopQuestion
            {
                Title = "End session?", No = "No", Yes = "End", Does = does,
                Text = Names(others) + (others.Length == 1 ? " is still playing. It ends for them too." : " are still playing. It ends for them too.") + (seen.AtWork ? "\n\nThe others stay in the ship, each on their own." : "")
            };
        }

        // On the way home in the bay, for a guest.
        public const string LeadOnly = "SITE LEAD ONLY";

        // Before this player goes. home: by the way home of a career, which ends the shift, and not to the main menu. everybody: that end is the whole crew's. Null: the game asks its own question.
        public static CoopQuestion BeforeGoing(bool home, bool host, bool everybody, string[] others) => !host || others.Length == 0 ? null : !home ? LeaveSite(others.Length) : everybody ? EndShift(others) : null;

        // The host at the end of a shift, and before they leave it.
        public static CoopQuestion EndShift(string[] others) => new CoopQuestion { Title = "End the shift?", Text = "It ends for the whole crew:\n" + Names(others) + ".", No = "No", Yes = "Yes", Hold = true, Does = CoopDoes.EndShift };

        public static CoopQuestion LeaveSite(int others) => new CoopQuestion
        {
            Title = "Leave the site?", No = "No", Yes = "Leave", Hold = true, Does = CoopDoes.LeaveSite,
            Text = others == 1 ? "1 cutter will lose contact.\n\nThey go on alone, in their own copy." : others + " cutters will lose contact.\n\nThey go on alone, each in their own copy."
        };

        static readonly Regex sTwo = new Regex(@"co-op mod \(([^,()]+), and the host has ([^()]+)\)"), sOther = new Regex(@"^The host has co-op mod (.+), but this PC has (.+?)\.?$");
        static readonly string[] sNoUse = { "different versions", "different builds", "but this PC has", "Wrong session code", "That session has ended", "friends list", "same Steam account", "That isn't a co-op mod session" };

        // In the main menu, when hosting or joining came to nothing. host: whom they wanted to join, or nothing if it isn't known. again: what TRY AGAIN would do.
        public static CoopQuestion Failed(string why, string host, CoopDoes again)
        {
            var hosting = again == CoopDoes.Host;
            var known = string.IsNullOrEmpty(host) ? "the host" : host;
            var ask = new CoopQuestion { Title = hosting ? "Couldn't host" : string.IsNullOrEmpty(host) ? "Couldn't join" : "Couldn't join " + host, No = "Close" };
            var two = sTwo.Match(why); var other = sOther.Match(why);
            if (two.Success || other.Success)
            {
                var yours = two.Success ? two.Groups[1].Value : other.Groups[2].Value; var theirs = two.Success ? two.Groups[2].Value : other.Groups[1].Value;
                ask.Text = "You have different versions of the mod.\nYours: " + yours + ". " + Capital(known) + " has " + theirs + ".\n\nBoth PCs need the same one.";
                return ask;
            }
            foreach (var said in new[] { "Couldn't join: ", "Couldn't connect. " }) if (why.StartsWith(said, StringComparison.Ordinal)) why = why.Substring(said.Length);   // the title says so already
            ask.Text = Sentence(why);
            if (again != CoopDoes.Nothing && !sNoUse.Any(why.Contains)) { ask.Yes = "Try again"; ask.Does = again; }
            return ask;
        }

        // The same place, when it had worked and the host has gone.
        public static CoopQuestion HostGone(string why) => new CoopQuestion { Title = Ended, Text = Sentence(why), No = "Close" };

        static string Capital(string text) => text == "" ? "" : char.ToUpperInvariant(text[0]) + text.Substring(1);
        static string Sentence(string text) { text = Capital(text.Trim()); return text == "" || ".!?".IndexOf(text[text.Length - 1]) >= 0 ? text : text + "."; }
    }
}
