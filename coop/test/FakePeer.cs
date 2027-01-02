// Plays another PC's part without a second copy of the game, on this PC only.
// FakePeer join <port> <code> <gameId> <version> <build> <name> <folder or -> <leave after seconds or 0>  records every ship the host shares
// FakePeer host <port> <code> <gameId> <version> <build> <name> <folder> <shuffle>                        shares the recorded ships in turn
// FakePeer reads <folder>                                                                                whether this build can read what was recorded (RecordedMessages.cs). 1: not all
// Names start with "Test", which is how these tell the real player from each other.
using System;
using System.Linq;
using System.Threading;

namespace ShipCoop
{
    static class FakePeer
    {
        internal static void Main(string[] a)
        {
            if (a[0] == "reads") { var not = RecordedMessages.Unreadable(a[1]); if (not != null) { Console.WriteLine(not); Environment.Exit(1); } return; }
            var host = a[0] == "host";
            // A slow line: everything passes through here and is held up for this many seconds each way.
            double line; double.TryParse(Environment.GetEnvironmentVariable("SHIPCOOP_LINE"), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out line);
            var port = int.Parse(a[1]);
            if (line > 0) { var other = port + 1; if (host) SlowLine(port, other, line); else SlowLine(other, port, line); port = other; }
            var carried = new System.Collections.Generic.Dictionary<ulong, System.Collections.Generic.KeyValuePair<double, Move>>(); var lastCarried = 0.0;   // hosting: what the guest moves
            var settings = new Settings { Host = host, Address = "127.0.0.1", Port = port, Code = a[2], GameId = a[3], ModVersion = a[4], ModBuild = a[5], Name = a[6] };
            var folder = a[7];
            var leave = host || a[8] == "0" ? double.MaxValue : double.Parse(a[8]);
            var leaveAt = double.MaxValue;
            var real = -1; var realName = "";
            string[] ships = null;
            var hostLeaves = host && a.Length > 9 ? double.Parse(a[9]) : 0;   // seconds after sharing a ship
            var ends = Environment.GetEnvironmentVariable("SHIPCOOP_ENDS") == "1";   // end the session with a reason. The seconds then count from when the real player has the ship, as loading takes 20 to 35 s
            var fromShip = ends || Environment.GetEnvironmentVariable("SHIPCOOP_FROMSHIP") == "1";
            var newRules = host && Environment.GetEnvironmentVariable("SHIPCOOP_NEWRULES") == "1"; var toldRules = false;   // two rules are different when the real player comes back
            // Hosting, for a real player whose connection goes (-GoesOn): makes a third of its cuts, waits until they are gone, makes a
            // third without them, and the rest while they come back. Like a real host it goes on before it has told them the story.
            var goesOn = host && Environment.GetEnvironmentVariable("SHIPCOOP_GOESON") == "1"; var cutsLeft = int.MaxValue; var stoppedAt = 0.0; var back = false; var live = 0;
            var heldBack = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, Frame>>();
            var story = new System.Collections.Generic.List<Frame>(); var places = new System.Collections.Generic.Dictionary<ulong, Move>(); byte[] safeParts = null; var storyVisit = 0;
            Action<Frame> happened = x =>
            {
                if (x.Type == Msg.Moves) { var m = Travel.From(x.Body); storyVisit = m.Visit; foreach (var g in m.Groups) { if (g.Parts == 0) places.Remove(g.Part); else places[g.Part] = g; } }
                else if (x.Type == Msg.Safe) safeParts = x.Body;
                else if (x.Type != Msg.Owners && x.Type != Msg.Use && x.Type != Msg.Salvage && x.Type != Msg.Blast && x.Type != Msg.Flash) story.Add(x);   // nobody hears of those later, but for a fuel line's press
            };
            var turn = 0;
            var shared = 0;
            var matched = 0;
            var nextShip = double.MaxValue;
            var career = false;   // the shifts of a career follow from each other. So its ships come in the order they were recorded, and each stays until all of its changes are sent (run 224)
            if (host)
            {
                var random = new Random(int.Parse(a[8]));
                ships = System.IO.Directory.GetFiles(folder, "*.level");
                career = ships.Any(f => LevelInfo.From(System.IO.File.ReadAllBytes(f)).Career);
                ships = (career ? ships.OrderBy(f => f, StringComparer.Ordinal) : ships.OrderBy(f => random.Next())).ToArray();
            }
            // -Fails. Hosting: this breaks here, and from then on nothing of it is answered or sent. The sharing once the real player has had the ship for
            // 20 seconds, the pay in the middle of the salvage (LastNews). Joining: says in the chat what it heard of the real player's features, once they
            // are in the next ship, and that grappling broke here. It also asks for its ten cuts in every ship, not only in the first.
            FeatureId fails; Enum.TryParse(Environment.GetEnvironmentVariable("SHIPCOOP_FAILS"), out fails); var failAt = double.MaxValue; var broke = false; var unanswered = 0; Frame lastNews = null;
            var heardOff = new System.Collections.Generic.SortedSet<byte>();
            // -Misses. Hosting: leaves out the fourth change to the ship. 1: it answers when it is asked for that one. 2: only when the whole ship is asked for.
            int misses; int.TryParse(Environment.GetEnvironmentVariable("SHIPCOOP_MISSES"), out misses); var steps = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<int, Frame>>();
            var stay = host && Environment.GetEnvironmentVariable("SHIPCOOP_STAY") == "1";   // wait for the real player to come back
            var fromHab = host && Environment.GetEnvironmentVariable("SHIPCOOP_FROMHAB") == "1"; HostsHab hab = null;   // -Kept fromhab: the ship as it was shared, without what was recorded in it, and what the guest hears of this host's stay in the Hab
            // Changes to the ship: recorded with their times when joining, sent again when hosting.
            System.IO.BinaryWriter record = null;
            var began = 0.0;
            var replay = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, Frame>>();
            var atOnce = Environment.GetEnvironmentVariable("SHIPCOOP_ATONCE") == "1";
            var counts = new System.Collections.Generic.SortedDictionary<string, int>();
            long changeBytes = 0;
            ShipParts parts = null;
            var asked = 0;
            var held = new Move(); var holdFrom = 0.0; var throwSaid = 3.25; bool gaveBack = false, thrown = false; var heldSeen = new Move();
            var clash = !host && Environment.GetEnvironmentVariable("SHIPCOOP_CLASH") == "1";
            ulong fought = 0; var holder = 0; var fightAt = new Move(); var lastHeld = 0.0; var lastBurn = 0.0; var again = 0; var gotIt = 0.0;
            // Who has what (src\Core\Owners.cs). Joining: as the host says. Hosting: this one decides, as a real host does, from what the host
            // had when it was recorded, and what the real player has. They take a part and then tell how a group moves, and which part is in
            // which group this one only knows from that.
            var owners = new System.Collections.Generic.Dictionary<ulong, Owner>(); var judge = new Judge(); var judged = 0; var lastJudged = 0.0;
            var groupOf = new System.Collections.Generic.Dictionary<ulong, ulong>(); var gripped = new System.Collections.Generic.HashSet<ulong>();
            Func<ulong, int> pulls = group => { Owner o; if (owners.TryGetValue(group, out o)) for (var p = 0; p < Session.MaxPlayers; p++) if (Owning.Rank(o.Of(p)) > 1) return p + 1; return 0; };   // the first one who has it, + 1; or 0
            Func<ulong, int> turnOf = group => { Owner o; return owners.TryGetValue(group, out o) ? o.Turn : 0; };
            var drift = Environment.GetEnvironmentVariable("SHIPCOOP_DRIFT") == "1";
            var gentle = !host && Environment.GetEnvironmentVariable("SHIPCOOP_GENTLE") == "1";   // leaves the ship alone: its cuts would fail the goals of Industrial Action (run 295)
            byte[] lastSafe = null;
            var moveBy = double.MaxValue; var lastSaid = 0.0; ushort row = 0;   // from the recorded session's time to this one's; when the last recorded movement was so; movement that may get lost has a number, and that is the last one
            var made = 0;      // the last change to the ship that we heard of, which counts as made at once
            var recordTo = Environment.GetEnvironmentVariable("SHIPCOOP_RECORD"); Recording recording = null;   // where this one is and what it moves, to compare with what the real player saw
            var busy = host && Environment.GetEnvironmentVariable("SHIPCOOP_BUSY") == "1"; var resting = new System.Collections.Generic.Dictionary<ulong, Move>(); var lastBusy = 0.0; var busyTurn = 0; var busyVisit = 0;   // the changes begin at once, not once the guest is in the ship, and parts go on moving after them
            var joinsLate = Environment.GetEnvironmentVariable("SHIPCOOP_LATE") == "1";
            ulong moved = 0; var lastWhere = 0.0;
            var answers = new System.Collections.Generic.HashSet<ulong>(); var wanted = new System.Collections.Generic.Dictionary<ulong, double>();
            // The way there and back, and a host that never agrees to a part being melted.
            double lag; double.TryParse(Environment.GetEnvironmentVariable("SHIPCOOP_LAG"), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out lag);
            var refuse = Environment.GetEnvironmentVariable("SHIPCOOP_REFUSE") == "1";
            // Seconds from one ship to the next. A career's host shares it as soon as their countdown is over. In Free Play the real player goes into the menu or somewhere else first (test/game/AwayTest.cs).
            var between = career ? 1 : Environment.GetEnvironmentVariable("SHIPCOOP_AWAY") == "1" ? 8 : 2;
            var values = Environment.GetEnvironmentVariable("SHIPCOOP_VALUES"); var recorded = (string)null;   // a set that this one has when it hosts. A guest gets the real player's
            if (host && !string.IsNullOrEmpty(values)) Console.WriteLine("Values on purpose here too: " + (Dials.List.Load(System.IO.File.ReadAllText(values)) ? Dials.List.Short() : "can't be read"));
            var late = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, Frame>>();
            var lateCuts = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, CutRequest>>(); var cutsAsked = 0; var lastStep = 0; string[][] shipLines = null; var toldAll = false;
            var presses = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, Frame>>();
            var connected = false; var lastShift = ""; var lastDied = ""; int died = 0, lives = 0, diedIn = -1; var kills = new System.Collections.Generic.HashSet<string>(); double nextDied = 0; Died realDied = null;
            var poses = 0; var blasts = 0;
            var slow = Environment.GetEnvironmentVariable("SHIPCOOP_SLOW") == "1"; var stays = 0; var worked = false;   // still on the end screen when the host comes home (test/game/SlowTest.cs)
            byte[] board = null; var boardIn = 0;   // the host's board, and the stay in the Hab in which it was last recorded
            var crew = new Crew(); var mySign = new Sign(); var signAt = 0.0; var tookBack = false; var crewOn = Environment.GetEnvironmentVariable("SHIPCOOP_CREW") == "1";
            var others = 0;
            var lastReport = 0.0;
            var lastSent = 0.0;
            var lastFlash = 0.0;
            var lastRopes = 0.0;
            var ropesSeen = -1;
            var hooksSeen = Rope.None;
            Pose seen = new Pose { Qw = 1 }, before = seen; ushort poseNumber = 0; byte took = 0; double flying = 0; var flight = new Vec(); int throws = 0; ushort tethers = 0; var tetherAgain = 0.0; var chilled = 0UL; byte[] lastCold = null;
            // Orders from the test inside the game, as pings on a part that can't exist: where to stand, and what to do there.
            const ulong Order = ulong.MaxValue;
            var told = false;
            var holdBone = (byte)Bones.Spine3; var holdAt = new Vec(); var order = 0; var stand = new Vec(); var aside = 0f; var shotAt = 0.0; var orderAt = 0.0; var launched = false; Blast lastBlast = null; var caughtAt = 0.0; var victim = 0; var reels = false; var drifts = new P3(); var faces = new Q4(); var handAt = 0.0; var handSince = 0.0; var handSays = "";   // handAt: when it last said that it holds the real player by hand
            var bodies = new System.Collections.Generic.Dictionary<PieceName, BodyMoves>(); BodyMoves bears = null; BodiesHere lying = null; var bearsFrom = 0.0; var fell = 1000 * port;   // the dead: where each piece was last, and the one that this player carries
            // -Hurts: it can be hurt, dies and comes back, floats still, and hurts the real player when they say so in the chat (Dummy.cs).
            var hurts = Environment.GetEnvironmentVariable("SHIPCOOP_HURTS") == "1"; Dummy dummy = null; var since = -1.0;   // since: when its life began, or -1 for long ago
            // Hosting with -Crew: the first countdown in the recording, and all that comes after it, waits for order 26, as the guest's test in the Hab may take
            // longer than the real host did there. For two minutes at most.
            var pauses = host && crewOn && !hurts; var pausedAt = 0.0; var busyAt = 0.0; var inHab = false; var waitsAgain = false;   // busyAt: when the test last told it something for its Hab. waitsAgain: also with the countdown of its next stay there
            Action<string> goesOnNow = why => { pauses = false; if (pausedAt == 0) return; Say("goes on with its countdown after " + (Session.Now - pausedAt).ToString("F1") + " s: " + why); began += Session.Now - pausedAt; pausedAt = 0; moveBy = double.MaxValue; };
            var hitJudge = new HitJudge(hurts); var hits = new System.Random(3); ushort claims = 0; var nextClaim = 0.0; var cutShown = 0; var aliveIn = 0; var toldLives = -1;   // who hits whom, as in the game: the shooter says so, and the host judges
            var lineDies = double.MaxValue; var lineOn = 0;   // when its radio goes dead after a fall, and in which ship
            var takesBack = false;
            using (var session = new Session(settings))
            while (true)
            {
                if (Session.Now > lineDies) { lineDies = double.MaxValue; session.Send(Msg.Cry, new CryNews { Visit = lineOn, What = Uttered.Cut, Loud = 100 }.ToBytes()); }
                // How this player has a part from now on, as a real one tells the host.
                Action<ulong, Grasp> grip = (part, how) => session.Send(Msg.Gripped, new Gripped { Visit = parts.Visit, Parts = new[] { new System.Collections.Generic.KeyValuePair<ulong, Grasp>(part, how) } }.ToBytes());
                Action<int> decide = visit =>
                {
                    judged = visit; lastJudged = Session.Now;
                    var news = new System.Collections.Generic.List<Owner>(); ulong into;
                    judge.Look(part => groupOf.TryGetValue(part, out into) ? into : part, session.Time, news);
                    if (news.Count == 0) return;
                    foreach (var o in news) { owners[o.Group] = o; if (Owning.Rank(o.Of(real)) > 1 || o.By != 0) Say("player " + o.By + " moves " + o.Group.ToString("x") + ", grips " + o.Grips.ToString("x")); }
                    for (var i = 0; i < news.Count; i += 80) session.Send(Msg.Owners, new Owners { Visit = visit, Groups = news.Skip(i).Take(80).ToArray() }.ToBytes());
                };
                // How groups move now, in as many messages as it takes. While a recording is played, at the moment of the last one in it: the row goes on in order.
                Action<int, Move[], bool> tell = (visit, groups, loose) =>
                {
                    var now = replay.Count > 0 && lastSaid > 0 ? lastSaid : session.Time;
                    if (recording != null) foreach (var g in groups) recording.Add(now, Recording.Group(g.Part), true, g.At, g.Qx, g.Qy, g.Qz, g.Qw);
                    for (var i = 0; i < groups.Length; i += Travel.MostGroups)
                    {
                        var said = new Travel { Visit = visit, Time = now, By = (byte)session.Me, Groups = groups.Skip(i).Take(Travel.MostGroups).ToArray() };
                        if (loose) { said.Number = ++row; said.Nth = (byte)(i / Travel.MostGroups); said.Whole = i + Travel.MostGroups >= groups.Length; session.SendLoose(Msg.Moves, said.ToBytes()); }
                        else session.Send(Msg.Moves, said.ToBytes());
                    }
                };
                // It has died, for whatever reason: everyone hears it, and it is gone until its next life.
                // by: the wound that killed it at once, or null. Its body is as the real player sees it stand, and their PC moves it for everybody.
                Action<Killed, WoundNews> falls = (death, by) =>
                {
                    if (death == null) return;
                    var fallen = new Fallen { Visit = seen.Visit, Number = ++fell, Mover = (byte)real, Cause = death.Cause, Bone = Fallen.NoBone };
                    if (by != null) { fallen.Bone = (byte)by.Bone; fallen.At = new P3(by.At.X, by.At.Y, by.At.Z); fallen.Way = new P3(by.Way.X, by.Way.Y, by.Way.Z).Unit; }
                    session.Send(Msg.Fallen, fallen.ToBytes());
                    death.Visit = seen.Visit; death.Shift = diedIn; death.When = session.Time;
                    session.Send(Msg.Killed, death.ToBytes()); hitJudge.Died(session.Me, death.Life, death.When); Say("dies of " + death.Cause + ", by " + (death.Killer == Killed.Nobody ? "nobody" : "player " + death.Killer));
                };
                Action<Killed> dies = death => falls(death, null);
                Action<WoundNews> wounded = news =>
                {
                    if (dummy == null || news.Victim != session.Me) return;
                    falls(dummy.Hit(news, Session.Now), news.Does == HitDoes.Deadly ? news : null); if (!dummy.Dead) Say("is hurt: health " + dummy.Health.ToString("F0") + ", loses " + dummy.Loses.ToString("F1") + " a second");
                };
                // Of the dead piece nearest to that point, takes hold of it and carries it up for three seconds, or tears the left arm and the right shin off.
                Action<bool, Vec> handles = (takes, at) =>
                {
                    var near = bodies.Values.Where(b => b.Visit == seen.Visit).OrderBy(b => b.At[0].At.Minus(at).Size()).FirstOrDefault(); if (near == null) { Say("NO BODY has been heard of"); return; }
                    if (takes) { bears = new BodyMoves { Visit = seen.Visit, Piece = near.Piece, Turn = (ushort)(near.Turn + 1), Limbs = near.Limbs, At = near.At }; bearsFrom = session.Time; }
                    else session.Send(Msg.BodyCut, new BodyCut { Visit = seen.Visit, Player = near.Piece.Player, Number = near.Piece.Number, Is = CutKind.Torn, Bone = near.Piece.Bone, Way = P3.Up, Joints = 1 << 2 | 1 << 9 }.ToBytes());
                    Say((takes ? "takes " : "tears at ") + near.Piece);
                };
                // What the real player, or a test, wants it to do. comes: it flies in front of them first.
                Action<string, Dummy.Attack, bool> does = (word, attack, comes) =>
                {
                    if (dummy == null) return;
                    if (dummy.Dead) { Say("can't " + word + ": it is dead"); return; }
                    if (word == "patch") { var patched = dummy.Patch(); patched.Visit = seen.Visit; session.Send(Msg.Patched, patched.ToBytes()); hitJudge.Patched(session.Me, patched); Say("patched up to wound " + patched.Last); }
                    else if (word == "die") dies(dummy.Die(HurtCause.Impact, Killed.Nobody, Session.Now));
                    else if (word == "come") { dummy.Stop(); dummy.Come(); }
                    else if (word == "stop") dummy.Stop();
                    else if (word == "take" || word == "tear") handles(word == "take", new Vec((float)seen.X, (float)seen.Y, (float)seen.Z));
                    else if (attack != null && dummy.Handless) { Say("has no hand for it"); session.Send(Msg.Chat, new Chat { Text = "I can't, my tool arm is gone." }.ToBytes()); }
                    else if (attack != null) { dummy.Do(attack, comes, Session.Now); Say("goes for " + attack.Name); }
                };
                Action<int, HitClaim> hitJudged = (from, claim) =>
                {
                    var why = hitJudge.Judge(from, claim, true, true, 50, hits.Next(), session.Time, out var news);
                    Say("player " + from + "'s " + claim.Tool + " on player " + claim.Victim + ", " + claim.Does + " at " + Bones.Names[claim.Bone] + ": " + (why == Refusal.None ? "counts" : "doesn't count, " + why));
                    if (why == Refusal.None) { session.Send(Msg.Wound, news.ToBytes()); wounded(news); }
                };
                Frame f;
                while (session.TryReceive(out f))
                {
                    if (host && broke && fails == FeatureId.Sharing && Messages.Of(f.Type)?.About == About.Changes) { if (unanswered++ == 0) Say("doesn't answer to " + f.Type); continue; }
                    if (host && f.Type == Msg.Cut)
                    {
                        if (++cutsAsked % 4 == 0) Say("refuses a cut"); else { var wants = CutRequest.From(f.Body); wants.Split.When = f.When; lateCuts.Enqueue(new System.Collections.Generic.KeyValuePair<double, CutRequest>(Session.Now + lag, wants)); }
                    }
                    if (host && f.Type == Msg.Where && !drift && replay.Count == 0)
                    {
                        var about = PartsGone.From(f.Body); var file = Environment.GetEnvironmentVariable("SHIPCOOP_SHIP");
                        if (shipLines == null && System.IO.File.Exists(file)) shipLines = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.IO.File.ReadAllLines(file), l => l.Split((char)32)));
                        var found = new System.Collections.Generic.List<Move>();
                        if (shipLines != null) foreach (var n in System.Linq.Enumerable.Concat(about.Parts, toldAll ? new ulong[0] : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(shipLines, x => Convert.ToUInt64(x[1], 16))))))
                        {
                            var w = System.Linq.Enumerable.FirstOrDefault(shipLines, x => x[0] == n.ToString("x")); if (w == null) continue;
                            Func<int, float> num = k => float.Parse(w[k], System.Globalization.CultureInfo.InvariantCulture); var e = w.Length;
                            found.Add(new Move { Part = n, Flags = w[0] == w[1] ? (byte)0 : Travel.Asked, Turn = turnOf(n), Parts = System.Linq.Enumerable.Count(shipLines, x => x[1] == w[1]), At = new Vec(num(2), num(3), num(4)), Qx = num(e - 4), Qy = num(e - 3), Qz = num(e - 2), Qw = num(e - 1) });
                        }
                        if (shipLines != null) toldAll = true;   // the whole ship as written down, not as it was in the last message
                        if (found.Count > 0) tell(about.Visit, found.ToArray(), false);
                    }
                    if (host && f.Type == Msg.Gripped)
                    {
                        var said = Gripped.From(f.Body);
                        foreach (var p in said.Parts) { judge.Said(f.From, p.Key, p.Value); if (p.Value != Grasp.None) gripped.Add(p.Key); else { gripped.Remove(p.Key); Say("they have done with " + p.Key.ToString("x")); } }
                        decide(said.Visit);
                        foreach (var p in said.Parts) if (p.Value == Grasp.None) groupOf.Remove(p.Key);
                        continue;
                    }
                    if (host && (f.Type == Msg.Pulled || f.Type == Msg.Shove || f.Type == Msg.Knock)) { int n; counts.TryGetValue(f.Type.ToString(), out n); counts[f.Type.ToString()] = n + 1; continue; }
                    if (!host && f.Type == Msg.Owners) foreach (var o in Owners.From(f.Body).Groups) owners[o.Group] = o;
                    if ((f.Type >= Msg.Cut && f.Type <= Msg.Moves || !host && f.Type == Msg.Owners) && !(host && f.Type == Msg.Burn))   // a host answers those below
                    {
                        int n;
                        counts.TryGetValue(f.Type.ToString(), out n);
                        counts[f.Type.ToString()] = n + 1;
                        changeBytes += f.Body.Length;
                        if (record != null) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); }
                        if (!host) made = f.Type == Msg.Cuts ? CutsDone.From(f.Body).Step : f.Type == Msg.Joints ? JointsBroken.From(f.Body).Step : f.Type == Msg.Gone ? PartsGone.From(f.Body).Step : made;
                        if (clash && f.Type == Msg.Gone && Array.IndexOf(PartsGone.From(f.Body).Parts, fought) >= 0) { Say("what we fought over is gone"); grip(fought, Grasp.None); fought = 0; holder = 0; }
                        if (clash && f.Type == Msg.Burn && Session.Now - lastBurn > 0.1) { lastBurn = Session.Now; session.Send(Msg.Burn, f.Body); }
                        if (clash && f.Type == Msg.Cuts) foreach (var s in CutsDone.From(f.Body).Splits)   // the same part, across the host's cut, and too late
                        {
                            if (again >= 10) break;
                            var across = s.Slices[0].Normal; var flat = (float)Math.Sqrt(across.X * across.X + across.Y * across.Y);
                            again++;
                            session.Send(Msg.Cut, new CutRequest { Visit = parts.Visit, Split = new Split { Part = s.Part, Gap = 0.02f, Slices = new[] { new Slice { Point = s.Slices[0].Point, Normal = flat < 0.1f ? new Vec(1, 0, 0) : new Vec(-across.Y / flat, across.X / flat, 0) } } } }.ToBytes());
                        }
                        if (host && f.Type == Msg.Moves)
                        {
                            var theirs = Travel.From(f.Body);
                            System.Collections.Generic.KeyValuePair<double, Move> was; var unknown = false;
                            foreach (var m in theirs.Groups)
                            {
                                if (m.Parts == 0) continue;
                                if (gripped.Contains(m.Part) && !groupOf.ContainsKey(m.Part)) groupOf[m.Part] = m.Part;
                                if (judge.By(m.Part) != f.From) foreach (var part in gripped) if (!groupOf.ContainsKey(part)) { groupOf[part] = m.Part; unknown = true; }
                            }
                            if (unknown) decide(theirs.Visit);
                            foreach (var m in theirs.Groups) if (m.Parts == 0) carried.Remove(m.Part); else if (!carried.TryGetValue(m.Part, out was) || was.Key <= theirs.Time) carried[m.Part] = new System.Collections.Generic.KeyValuePair<double, Move>(theirs.Time, m);
                            continue;
                        }
                        if (f.Type == Msg.Moves)
                        {
                            var moves = Travel.From(f.Body);
                            foreach (var m in moves.Groups)
                            {
                                var who = pulls(m.Part); if (m.Parts == 0) continue;
                                if (drift && who == 1 && Session.Now - lastWhere > 1)
                                {
                                    lastWhere = Session.Now;
                                    if (moved == 0) { moved = m.Part; Say("the host moves " + moved.ToString("x")); }
                                    var middle = System.Linq.Enumerable.First(parts.Parts, p => p.Id == moved);
                                    var near = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Select(parts.Parts, p => p), p => (p.X - middle.X) * (p.X - middle.X) + (p.Y - middle.Y) * (p.Y - middle.Y) + (p.Z - middle.Z) * (p.Z - middle.Z)), 60));
                                    foreach (var p in near) answers.Add(p.Id);
                                    session.Send(Msg.Where, new PartsGone { Visit = parts.Visit, Parts = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(near, p => p.Id)) }.ToBytes());
                                }
                                if (drift && who == 0 && m.Part == moved) moved = 0;
                                if (!clash) continue;
                                if (fought == 0 && who == 1) { fought = m.Part; Say("the host holds " + fought.ToString("x") + ", pulling at it too"); grip(fought, Grasp.Rope); }
                                if (m.Part != fought) continue;
                                fightAt = m;
                            }
                            if (!clash && !drift && !gentle && held.Part == 0 && record != null && Session.Now - began > 6) { held = heldSeen = moves.Groups.FirstOrDefault(m => m.Parts > 0 && pulls(m.Part) == 0); if (held.Part != 0) { holdFrom = Session.Now; Say("holding " + held.Part.ToString("x")); grip(held.Part, Grasp.Hands); } }
                            foreach (var m in moves.Groups) if (m.Part == held.Part) heldSeen = m;
                        }
                        continue;
                    }
                    if (host && f.Type == Msg.Burn) { if (!refuse) late.Enqueue(new System.Collections.Generic.KeyValuePair<double, Frame>(Session.Now + lag, f)); int n; counts.TryGetValue("Burn", out n); counts["Burn"] = n + 1; }   // agree, as a real host does
                    if (f.Type == Msg.Pose)
                    {
                        if (f.From != real) { others++; continue; }
                        seen = Posed.From(f.Body).Pose;
                        if (seen.Victim != victim) { victim = seen.Victim; Say(victim == 0 ? "they let go" : "they hold player " + (victim - 1)); caughtAt = Session.Now; }
                        if (seen.Reels != reels) { reels = seen.Reels; Say(reels ? "they reel player " + (victim - 1) + " in" : "they reel nobody in"); }
                        if (victim == session.Me + 1 && order == 2 && Session.Now - caughtAt > 3) { caughtAt = double.MaxValue; Say("breaking free"); session.Send(Msg.Freed, new Freed { Visit = seen.Visit, Holders = (byte)(1 << f.From) }.ToBytes()); }
                        if (seen.Rope != hooksSeen) { hooksSeen = seen.Rope; Say("grapple: " + seen.Rope + (seen.Rope == Rope.None ? "" : " on " + seen.Hook.Part.ToString("x"))); }
                        if (poses++ == 0 && leave < double.MaxValue) leaveAt = Session.Now + leave;
                        continue;
                    }
                    if (!host && (f.Type == Msg.Use || f.Type == Msg.Switched))
                    {
                        if (record != null) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); }
                        if (f.Type == Msg.Switched) { foreach (var s in Switched.From(f.Body).States) Say("switch " + s.Part.ToString("x") + " knows " + s.Known.ToString("x2") + ", on " + s.On.ToString("x2")); continue; }
                        var use = Use.From(f.Body);
                        Say("player " + use.Player + " used " + use.Part.ToString("x") + "/" + use.Which.ToString("x") + ", step " + use.Step);
                        if (use.Player == 0 && !refuse) presses.Enqueue(new System.Collections.Generic.KeyValuePair<double, Frame>(Session.Now + 8, f));
                        continue;
                    }
                    if (host && f.Type == Msg.Use) { var use = Use.From(f.Body); use.Player = (byte)f.From; Say("asked to use " + use.Part.ToString("x") + "/" + use.Which.ToString("x") + ", step " + use.Step + (refuse ? ", refused" : "")); if (refuse) continue; session.Send(Msg.Use, use.ToBytes()); continue; }
                    if (host && f.Type == Msg.Together)   // what the real host wrote down at the end, so only once everything is sent
                    {
                        var ask = Together.From(f.Body);
                        var ship = Environment.GetEnvironmentVariable("SHIPCOOP_SHIP");
                        if (replay.Count > 0 || string.IsNullOrEmpty(ship) || !System.IO.File.Exists(ship)) continue;
                        var lines = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.IO.File.ReadAllLines(ship), l => l.Split(' ')));
                        var me = System.Linq.Enumerable.FirstOrDefault(lines, w => w[0] == ask.Part.ToString("x"));
                        if (me == null) continue;
                        var whole = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(lines, w => w[1] == me[1]), w => Convert.ToUInt64(w[0], 16)));
                        Say("asked what " + ask.Part.ToString("x") + " is joined to: " + whole.Length + " parts");
                        session.Send(Msg.Together, new Together { Visit = ask.Visit, Part = ask.Part, Parts = whole }.ToBytes());
                        continue;
                    }
                    if (f.Type == Msg.Ropes) { var ropes = Ropes.Read(f.Body); if (ropes.From.Length != ropesSeen) { ropesSeen = ropes.From.Length; Say("tethers: " + ropesSeen + (ropesSeen == 0 ? "" : ", last from " + ropes.From[ropesSeen - 1].Part.ToString("x") + " to " + ropes.To[ropesSeen - 1].Part.ToString("x"))); } continue; }
                    if (f.Type == Msg.Sound)
                    {
                        var sound = Sound.From(f.Body);
                        Say("sound: " + sound.Kind + " " + sound.Line + ", " + sound.Id);
                        if (record != null) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); }
                        // Say another line back, as another player would.
                        if (!host && sound.Kind == Sounds.Say && sound.Line.Contains("voiceLog")) session.Send(Msg.Sound, new Sound { Visit = sound.Visit, Kind = Sounds.Say, Keys = new[] { "character", "event", "outcome" }, Values = new[] { "control", "barge_deposit", "positive" } }.ToBytes());
                        continue;
                    }
                    if (f.Type == Msg.Leash)
                    {
                        var leash = Leash.From(f.Body);
                        Say(leash.Broke ? "player " + f.From + " broke free of the tether from player " + leash.Owner : "player " + f.From + (leash.On ? " tethered player " + leash.Victim + (leash.OtherPlayer == Leash.NoPlayer ? " to a part" : " to player " + leash.OtherPlayer) : " let go of the tether on player " + leash.Victim));
                        if (leash.Broke && order == 11) order = 1;
                        continue;
                    }
                    if (f.Type == Msg.Chat)
                    {
                        var text = Chat.From(f.Body).Text; Say("player " + f.From + " said: " + text);
                        if (f.From == real && hab != null && hab.Said(text.Trim())) Say("does so");
                        if (f.From == real) { var word = text.Trim().TrimEnd('.', '!').ToLowerInvariant(); Dummy.Words.TryGetValue(word, out var attack); does(word, attack, true); }
                        continue;
                    }
                    if (f.Type == Msg.TurnedOff) { var off = TurnedOff.From(f.Body); heardOff.Add((byte)off.Which); Say("player " + f.From + " goes without " + off.Which + (off.ForGood ? " until they restart the game" : " in ship " + off.Visit)); continue; }
                    if (f.Type == Msg.Rules) { Dials.List.Take(DialSet.From(f.Body, Dials.List)); Say("from the host: " + Dials.List.Values()); continue; }
                    if (f.Type == Msg.Launch) { var l = Launch.From(f.Body); Say("player " + f.From + (l.Push ? " pushed" : " threw") + " player " + l.Victim + " at " + l.Speed.ToString("F1") + " m/s"); if (l.Victim == session.Me) { took = l.Name; flying = Session.Now; flight = l.Way.Times(l.Speed); } continue; }
                    if (f.Type == Msg.Alive) { var alive = Alive.From(f.Body); hitJudge.Here(f.From, true); hitJudge.Lives(f.From, alive.Life, alive.Since); Say("player " + f.From + " lives, number " + alive.Life + " since " + alive.Since.ToString("F1")); continue; }
                    if (f.Type == Msg.HitClaim) { hitJudged(f.From, HitClaim.From(f.Body)); continue; }
                    if (f.Type == Msg.LimbAsk)
                    {
                        var ask = LimbAsk.From(f.Body); if (!host) continue;
                        var why = hitJudge.Sells(f.From, ask, (int)Math.Round((double)Dials.Wounds.NewLimb), out var sold);
                        Say("player " + f.From + " wants a new limb " + ask.Limb + ": " + (why == Refusal.None ? "sold, player " + sold.Payer + " pays $" + sold.Price : "not sold, " + why)); if (why == Refusal.None) session.Send(Msg.LimbBack, sold.ToBytes()); else if (sold != null) session.SendTo(f.From, Msg.LimbBack, sold.ToBytes()); continue;
                    }
                    if (f.Type == Msg.LimbBack) { var grown = LimbBack.From(f.Body); Say("player " + grown.Player + " has a new limb " + grown.Limb + ", player " + grown.Payer + " pays $" + grown.Price); continue; }
                    if (f.Type == Msg.Fallen) { var fallen = Fallen.From(f.Body); Say("player " + f.From + (fallen.Back ? " is back" : " fell, body " + fallen.Number + ", of " + fallen.Cause + (fallen.Fate.Any ? ", " + fallen.Fate : "") + (fallen.Pose == null ? ", without a pose" : "") + ", moved by player " + fallen.Mover)); continue; }
                    if (f.Type == Msg.BodyCut) { var cut = BodyCut.From(f.Body); Say("player " + f.From + (host ? " asks for " : " orders ") + cut.Is + " on player " + cut.Player + "'s body " + cut.Number + " at " + Bones.Names[cut.Bone]); if (host) session.Send(Msg.BodyCut, f.Body); continue; }
                    if (f.Type == Msg.Bodies)   // hosting, it only knows what the test in the game has told it (DeadTest.Later)
                    {
                        var lie = BodiesHere.From(f.Body); var says = lie.All.Length + " bodies in " + lie.All.Sum(b => b.Pieces.Length) + " pieces";
                        if (!host) Say("is told that here lie " + says); else if (lie.All.Length > 0) { lying = lie; Say("was told that here lie " + says); }
                        else { if (lying != null && lying.Visit == lie.Visit) lie = lying; session.SendTo(f.From, Msg.Bodies, lie.ToBytes()); Say("was asked who lies here: " + lie.All.Length); }
                        continue;
                    }
                    if (f.Type == Msg.BodyMoves)
                    {
                        var m = BodyMoves.From(f.Body); BodyMoves last; if (!bodies.TryGetValue(m.Piece, out last) || last.Limbs != m.Limbs || m.Rests) Say(m.Piece + ", limbs " + Convert.ToString(m.Limbs, 2) + ", moved by player " + f.From + ", turn " + m.Turn + (m.Rests ? ", rests" : ""));
                        if (bears != null && bears.Piece.Equals(m.Piece) && m.Turn > bears.Turn) { bears = null; Say("player " + f.From + " took it over"); }
                        if (last == null || m.When >= last.When) bodies[m.Piece] = m;
                        continue;
                    }
                    if (f.Type == Msg.Wound) { var hit = WoundNews.From(f.Body); Say("player " + hit.Victim + " was hit by player " + hit.By + ": " + hit.Does + " at " + Bones.Names[hit.Bone] + ", " + hit.Cause); wounded(hit); continue; }
                    if (f.Type == Msg.Patched) { var patched = Patched.From(f.Body); hitJudge.Patched(f.From, patched); Say("player " + f.From + " has closed their wounds up to " + patched.Last); continue; }
                    if (f.Type == Msg.Hurt) { var hurt = HurtNews.From(f.Body); Say("player " + f.From + " hit something: " + hurt.Cause + " at " + hurt.Speed.ToString("F1") + " m/s, health -" + hurt.Health.ToString("F0")); continue; }
                    if (f.Type == Msg.Freed) { Say("player " + f.From + " broke free from " + Freed.From(f.Body).Holders); if (order == 3 || order == 34 || order == 25) order = 1; continue; }
                    if (f.Type == Msg.HandHold) { var hand = HandHold.From(f.Body); var says = "player " + f.From + (hand.Hands == 0 ? " lets go of" : " holds") + " player " + hand.Victim + (hand.Hands == 0 ? "" : " by hand " + hand.Hands + (hand.Bone == HandHold.NoBone ? "" : ", at " + Bones.Names[hand.Bone])); if (says != handSays) Say(handSays = says);
                        if (hand.Victim != session.Me || hand.Hands == 0) handSince = 0; else if (handSince == 0) handSince = Session.Now; else if (order == 2 && Session.Now - handSince > 3) { handSince = 0; Say("breaking free of their hand"); session.Send(Msg.Freed, new Freed { Visit = hand.Visit, Holders = (byte)(1 << f.From) }.ToBytes()); }
                        continue; }
                    if (f.Type == Msg.Mark)
                    {
                        var mark = Mark.From(f.Body);
                        if (mark.At.Part != Order) { Say("ping " + (mark.On ? "on " + mark.At.Part.ToString("x") : "off")); if (f.From == real) session.Send(Msg.Mark, mark.ToBytes()); continue; }   // point at the same thing. Only for the real player: several of these would answer each other without end
                        if ((int)mark.At.Normal.X == 12)   // the host turns the tether's strength, and does on what it was doing
                        {
                            if (host) { Dials.List.Turn(Dials.Tether.Strength, mark.At.Normal.Y); session.Send(Msg.Rules, Dials.List.Set().ToBytes(Dials.List)); Say("has turned one. " + Dials.List.Values()); }
                            continue;
                        }
                        // 36: a part gives off cold by the host's word, or none any more when it is 0. Its name comes in four numbers of 16 bits, as a float holds 24. All else that is cold stays as the recording has it.
                        if ((int)mark.At.Normal.X == 36)
                        {
                            chilled = (ulong)mark.At.Point.X << 48 | (ulong)mark.At.Point.Y << 32 | (ulong)mark.At.Point.Z << 16 | (ulong)mark.At.Normal.Y;
                            var chills = lastCold == null ? null : ColdNow.From(lastCold); if (chills == null || chills.Visit != mark.Visit) chills = new ColdNow { Visit = mark.Visit };
                            if (chilled != 0) chills.Chills = new[] { chilled };
                            if (host) session.Send(Msg.Cold, chills.ToBytes()); Say("order 36, cold comes from " + (chilled == 0 ? "what was recorded" : chilled.ToString("x"))); continue;
                        }
                        // 33: a step of the host's story is over, the one with the number Y.
                        if ((int)mark.At.Normal.X == 33)
                        {
                            var over = new StepOver { Step = (byte)mark.At.Normal.Y };
                            if (host) session.Send(Msg.Step, over.ToBytes());
                            Say("order 33, " + over.Which.Note + (host ? "" : ": NOTHING said, as only a host may")); continue;
                        }
                        // 35: it leaves at once, for a test that knows better than a number of seconds when that has to be.
                        if ((int)mark.At.Normal.X == 35) { leaveAt = 0; Say("order 35, it leaves now"); continue; }
                        // 31: its line to the host breaks soon, and that isn't the end: it gets back in by itself.
                        if ((int)mark.At.Normal.X == 31) { takesBack = true; Say("order 31, its line breaks soon"); continue; }
                        // 29: the host's story stands where the step with the number Y is the next one. 100 more: and their shift is on.
                        // 32: the same, and that step plays now with an empty bay, so their Hab loads again. The recording stops here, as it is about the ship that was in it.
                        if ((int)mark.At.Normal.X == 29 || (int)mark.At.Normal.X == 32)
                        {
                            var reloads = (int)mark.At.Normal.X == 32;
                            var next = StoryBook.Steps[(int)mark.At.Normal.Y % 100]; var tale = new HostStory { Work = mark.At.Normal.Y >= 100 };
                            foreach (var one in StoryBook.Before(next)) if (StoryBook.IsTold(one.Key)) tale.Counts[one.Key] = one.Value;
                            if (host) { busyAt = Session.Now; session.Send(Msg.Story, tale.ToBytes()); }
                            if (host && reloads) { replay.Clear(); session.Send(Msg.HabAgain, new HabAgain { Plays = true }.ToBytes()); session.Send(Msg.LeftBay, null); }
                            Say("order " + (reloads ? 32 : 29) + ", the host's story is at " + next.Note + (tale.Work ? ", at work" : "") + (reloads ? ", and their Hab loads again" : "") + (host ? "" : ": NOTHING said, as only a host may")); continue;
                        }
                        // 30: the host is in the middle of Industrial Action, with Y goals met. Their shift doesn't end: the recording stops here.
                        if ((int)mark.At.Normal.X == 30)
                        {
                            var goals = (int)mark.At.Normal.Y; var tale = new HostStory { Work = true };
                            foreach (var one in StoryBook.Before(StoryBook.Steps.First(s => s.Asks == StoryBook.StrikeAsks))) if (StoryBook.IsTold(one.Key)) tale.Counts[one.Key] = one.Value;
                            tale.Counts[Strike.Begun] = 1; tale.Counts[Strike.TalkOver] = 1; tale.Counts[Strike.Passed] = goals; tale.Counts[StoryBook.StrikeCounter + "Goal_CompletionTracker"] = goals;
                            if (host) { replay.Clear(); session.Send(Msg.Story, tale.ToBytes()); }
                            Say("order 30, the host is in Industrial Action with " + goals + " goals met" + (host ? "" : ": NOTHING said, as only a host may")); continue;
                        }
                        // 26: the guest's test in the Hab is done, so a recording that waits with its countdown goes on. With Y 1 it waits again in its next stay there, or else never more.
                        if ((int)mark.At.Normal.X == 26) { waitsAgain = mark.At.Normal.Y == 1; Say("order 26" + (waitsAgain ? ", and it waits again in the next stay" : "")); goesOnNow("the guest is done"); continue; }
                        // 24: it is whole again, in a new life that began a while ago, and drifts past the real player at Y m/s, through that point and to their right as they look now (Dummy.Drift).
                        if ((int)mark.At.Normal.X == 24)
                        {
                            if (dummy == null) { Say("order 24 does nothing without -Hurts"); continue; }
                            dummy.Anew(Session.Now); since = session.Time - 10; lives++; order = 24; stand = mark.At.Point; aside = mark.At.Normal.Y; orderAt = Session.Now;
                            var view = new Q4(seen.Qx, seen.Qy, seen.Qz, seen.Qw); drifts = view * new P3(1, 0, 0); faces = view * Q4.About(P3.Up, 180); Say("order 24, life " + dummy.Life + ", at " + aside.ToString("F1") + " m/s"); continue;
                        }
                        // 27: where the hand of order 25 goes: that point on the suit, as the bone Y sees it (Under.At). Without it, it goes to the joint in the chest, and is drawn in there.
                        if ((int)mark.At.Normal.X == 27) { holdBone = (byte)mark.At.Normal.Y; holdAt = mark.At.Point; Say("order 27, at " + Bones.Names[holdBone]); continue; }
                        // 28: asks the host who lies here, as whoever comes into the ship does.
                        if ((int)mark.At.Normal.X == 28) { session.Send(Msg.Bodies, new BodiesHere { Visit = mark.Visit }.ToBytes()); Say("order 28"); continue; }
                        // 25: it stands there, faces the real player as they look now, and holds them by hand, until another order or until they break free.
                        if ((int)mark.At.Normal.X == 25)
                        {
                            order = 25; stand = mark.At.Point; aside = 0; orderAt = Session.Now; handAt = 0; faces = new Q4(seen.Qx, seen.Qy, seen.Qz, seen.Qw) * Q4.About(P3.Up, 180); Say("order 25"); continue;
                        }
                        // The dead. 20: this one dies where it is, only limp, with 1 in two through the chest, or with 2 frozen. The real player's PC moves the body. 23: it is back.
                        // Of the piece nearest to that point, 21: takes hold of it and carries it up for three seconds, 22: tears the left arm and the right shin off.
                        if ((int)mark.At.Normal.X >= 20 && (int)mark.At.Normal.X <= 23)
                        {
                            var what = (int)mark.At.Normal.X; var facing = new Q4(before.Qx, before.Qy, before.Qz, before.Qw); var place = new P3(before.X, before.Y, before.Z) + facing * new P3(0, -1.65f, 0);
                            if (what == 20 && mark.At.Normal.Y == 1) session.Send(Msg.Cry, new CryNews { Visit = mark.Visit, What = Uttered.Scream, Loud = 100 }.ToBytes());   // in the frame of the cut
                            if (what == 20) { bool two = mark.At.Normal.Y == 1, ice = mark.At.Normal.Y == 2; session.Send(Msg.Fallen, new Fallen { Visit = mark.Visit, Number = ++fell, Mover = (byte)real, Cause = two ? HurtCause.Splitsaw : ice ? HurtCause.Cold : HurtCause.Impact, Fate = ice ? new Fate(Coat.Frosted, true) : Fate.Whole, Bone = two ? (byte)Bones.Spine2 : Fallen.NoBone, Way = two ? P3.Up : new P3(), Speed = new P3(0, 0.1f, 0), Pose = two || ice ? new BodyPose() : null, Place = place, Facing = facing }.ToBytes()); }
                            else if (what == 23) session.Send(Msg.Fallen, new Fallen { Visit = mark.Visit, Number = fell, Back = true }.ToBytes());
                            else handles(what == 21, mark.At.Point);
                            if (what == 20) { lineDies = Session.Now + 0.05; lineOn = mark.Visit; }   // a player's PC says so a frame or more after the fall
                            Say("order " + what); continue;
                        }
                        // 15: cuts off the limb of the bone Y, 16: a kit closes its wounds, 17: it dies, 18: the cut through their trunk, 19: only how a bone lies. For 15, 18 and 19 the
                        // point says how the bone Y lies, as in Dummy.Knows, and is the way ahead when Z is 1. Afterwards it does on what it was doing. Only with -Hurts.
                        var wish = (int)mark.At.Normal.X;
                        if (wish > 19 && wish != 34) { Say("order " + wish + " isn't known here, so nothing changes"); continue; }
                        if (wish >= 15 && wish <= 19)
                        {
                            if (dummy == null) { Say("order " + wish + " does nothing without -Hurts"); continue; }
                            var bone = (int)mark.At.Normal.Y; if (bone < 0 || bone >= Bones.Count) { Say("no such bone: " + bone); continue; }
                            var lies = new P3(mark.At.Point.X, mark.At.Point.Y, mark.At.Point.Z); if (wish != 16 && wish != 17 && lies.Length > 0.001f) dummy.Knows(bone, lies, mark.At.Normal.Z == 1);
                            if (wish != 19) Say("order " + wish);
                            does(wish == 16 ? "patch" : wish == 17 ? "die" : "", wish == 15 ? Dummy.Limb(bone) : wish == 18 ? Dummy.Words["kill"] : null, false);
                            continue;
                        }
                        if (order == 0) session.Send(Msg.Ropes, new Ropes { Visit = mark.Visit }.ToBytes());
                        if (order == 11) session.Send(Msg.Leash, new Leash { Visit = mark.Visit, Owner = (byte)session.Me, Victim = (byte)real, OtherPlayer = (byte)session.Me, Number = tethers }.ToBytes());   // whatever comes next, this tether is over
                        order = (int)mark.At.Normal.X; stand = mark.At.Point; aside = mark.At.Normal.Y; shotAt = 0; orderAt = Session.Now; launched = false;   // 1: stand there, 2: also break free after 3 s, 3: hold them and reel them in, 34: only hold them, 4: an explosion there,
                        // 14: stand there and glide to and fro, a metre to each side, 13: stand there and say that this one is like Y (PlayerState.Packed: burning, short of air and so on),
                        // 8: hold the real player, then throw them up their way after 1.5 s, 9: stand there and push them after 1 s,
                        // 5: the stinger at that point, Y metres to the real player's right of it, 6: a splitsaw cut there, 7: say the real player killed this one, 0: back to normal
                        Say("order " + order);
                        if (order == 11) { session.Send(Msg.Leash, new Leash { Visit = mark.Visit, Owner = (byte)session.Me, Victim = (byte)real, OtherPlayer = (byte)session.Me, On = true, Number = ++tethers }.ToBytes()); tetherAgain = Session.Now + 2; Say("tethered player " + real + " to this one"); }   // 11: tether the real player to this one
                        if (order == 10) { session.Send(Msg.Chat, new Chat { Text = "Copy that. Heading to the barge with the reactor." }.ToBytes()); Say("said something"); order = 0; }
                    if (order == 7 && dummy != null) { dies(dummy.Die(HurtCause.Impact, (byte)real, Session.Now)); order = 0; }
                    if (order == 7) { died++; lives++; for (var twice = 0; twice < 2; twice++) session.Send(Msg.Killed, new Killed { Visit = mark.Visit, Shift = diedIn, Life = session.Me * 1000000 + lives, Killer = (byte)real, Cause = HurtCause.Impact, Last = HurtCause.Impact, When = session.At(Session.Now) }.ToBytes()); Say("killed by player " + real); order = 0; }
                    if (order == 4 && lastBlast != null) { lastBlast.Visit = mark.Visit; lastBlast.At = stand; session.Send(Msg.Blast, lastBlast.ToBytes()); order = 0; }
                        continue;
                    }
                    if ((f.Type == Msg.Safe || f.Type == Msg.Hazards || f.Type == Msg.Rooms || f.Type == Msg.Cold) && record != null) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); continue; }
                    if (f.Type == Msg.Ready) { var sign = Sign.From(f.Body); hab?.Take(f.From, sign); Say("player " + f.From + (sign.Ready ? " is ready" : " isn't ready") + (sign.Away ? ", still on the end screen" : "") + (sign.Call ? ", in a call" : "") + (sign.Vote != 0 ? ", votes for " + sign.Vote : "")); continue; }
                    if (f.Type == Msg.Step) { var over = StepOver.From(f.Body); Say("the host's story: " + over.Which.Note + " is over" + (over.Failed > 0 ? ", with " + over.Failed + " goals failed" : "")); continue; }
                    if (f.Type == Msg.Story) { var tale = HostStory.From(f.Body); Say("the host's story stands at " + tale.Counts.Count + " counters" + (tale.Work ? ", at work" : "") + (tale.Back ? ", its missed steps come back from rank " + tale.Rank + " on" : "") + ", " + f.Body.Length + " bytes, over: " + string.Join(", ", tale.Counts.Select(c => StoryBook.OverWith(c.Key, c.Value)).Where(s => s != null).Select(s => s.Note).ToArray()));
                        // Recorded from Industrial Action on. A test says itself where the story stands before that (order 29).
                        if (record != null && tale.Counts.ContainsKey(Strike.Begun)) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); }
                        continue;
                    }
                    if (f.Type == Msg.HabAgain) { Say("the host's Hab loads again, as the story " + (HabAgain.From(f.Body).Plays ? "goes on" : "was skipped") + " there"); continue; }
                    if (f.Type == Msg.Board) { board = f.Body; boardIn = 0; Say("the host's board has " + HostBoard.From(board).Ships.Length + " ships, " + board.Length + " bytes"); continue; }
                    if (f.Type == Msg.Crew)
                    {
                        // The host says it only once, perhaps before anything was recorded. So it goes in front of each stay in the Hab.
                        var home = Crew.From(f.Body).Round;
                        if (record != null && board != null && home != 0 && home != boardIn) { boardIn = home; record.Write(Session.Now - began); record.Write((byte)Msg.Board); record.Write(board.Length); record.Write(board); }
                        if (record != null) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); }
                        crew = Crew.From(f.Body);
                        continue;
                    }
                    if (f.Type == Msg.Salvage || f.Type == Msg.Shift)
                    {
                        if (record != null) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); }
                        if (f.Type == Msg.Salvage) { foreach (var i in Salvaged.From(f.Body).Items) Say("salvage: " + i.How + " " + i.Part.ToString("x") + (i.Group ? " and what is joined to it" : "") + ", by " + i.By); continue; }
                        var shift = ShiftNews.From(f.Body);
                        var line_ = "shift " + shift.Number + " " + shift.State + ": " + string.Join("; ", System.Linq.Enumerable.Select(shift.Players, x => x.Name + (x.Here ? "" : " (away)") + " pay " + x.Pay.ToString("F0") + ", salvaged " + x.Salvaged.ToString("F0") + ", destroyed " + x.Destroyed.ToString("F0") + ", deaths " + x.Deaths + ", kills " + x.Kills + ", accidents " + x.Accidents + ", clones " + x.OwnCost.ToString("F0") + "+" + x.KillCost.ToString("F0"))) + "; nobody " + shift.OthersSalvaged.ToString("F0") + "/" + shift.OthersDestroyed.ToString("F0");
                        if (line_ != lastShift) { lastShift = line_; Say(line_); }
                        if (shift.State == ShiftState.Working) worked = true;
                        if (shift.State == ShiftState.Working && shift.Number != diedIn) { diedIn = shift.Number; died = 0; kills.Clear(); }   // the game counts from nothing in every shift
                        if (shift.State == ShiftState.Working && Session.Now > nextDied) { nextDied = Session.Now + 2; session.Send(Msg.Died, new Died { Visit = shift.Visit, Number = shift.Number, Run = 1, Times = died, Excused = died, Kills = kills.Count, Price = 150000 }.ToBytes()); }   // each time it died, the real player had killed it
                        continue;
                    }
                    if (f.Type == Msg.Stickers) { var worn = Stickers.From(f.Body).Worn; Say("player " + f.From + " has " + worn.Count + " stickers" + string.Join("", worn.Select(p => ", " + p.Value + " in " + p.Key).ToArray())); continue; }
                    if (f.Type == Msg.Killed) { var k = Killed.From(f.Body); hitJudge.Died(f.From, k.Life, k.When); var life = f.From + " " + k.Life; if (k.Killer == session.Me) kills.Add(life); else kills.Remove(life); Say("player " + f.From + " died, life " + k.Life + " in shift " + k.Shift + ", " + (k.By < 0 ? "by nobody" : "killed by player " + k.By) + ", of " + k.Cause + (k.Last != k.Cause ? " and then " + k.Last : "") + ", " + (session.Time - k.When).ToString("F2") + " s before this was heard, by the clock here"); continue; }
                    if (f.Type == Msg.Died) { var d = Died.From(f.Body); if (f.From == real) realDied = d; var said = "player " + f.From + " died " + d.Times + " times, " + d.Excused + " by others, killed " + d.Kills + (d.Late > 0 ? " and " + d.Late + " before" : "") + ", at " + d.Price.ToString("F0") + " a clone, shift " + d.Number; if (said != lastDied) { lastDied = said; Say(said); } continue; }
                    if (f.Type == Msg.Flash) continue;
                    if (f.Type == Msg.Blast)
                    {
                        if (blasts++ < 5) { var b = Blast.From(f.Body); Say("explosion at " + b.At.X.ToString("F1") + " " + b.At.Y.ToString("F1") + " " + b.At.Z.ToString("F1") + ", size " + b.Size.X.ToString("F1") + ", push " + b.Push.ToString("F0") + " within " + b.Reach.ToString("F0") + " m"); }
                        if (record != null) { record.Write(Session.Now - began); record.Write((byte)f.Type); record.Write(f.Body.Length); record.Write(f.Body); }
                        continue;
                    }
                    if (host && f.Type == Msg.Again)
                    {
                        var from = Again.Read(f.Body).From; Say("asked for " + (from < 0 ? "the whole ship again" : "all changes from " + from + " on") + (from > 0 && misses != 1 ? ", and doesn't answer" : ""));
                        if (from < 0) { back = true; misses = 0; turn--; matched--; nextShip = 0; toldAll = false; }
                        else if (misses == 1) foreach (var x in steps) if (x.Key >= from) session.Send(x.Value.Type, x.Value.Body, Happened.LongAgo);
                        continue;
                    }
                    if (f.Type == Msg.Where) { foreach (var n in PartsGone.From(f.Body).Parts) { if (!wanted.ContainsKey(n)) Say("asked about " + n.ToString("x")); wanted[n] = Session.Now + 3; } continue; }
                    if (f.Type == Msg.Connected) { Say("connected to " + f.Text + ", player " + f.From); if (!f.Text.StartsWith("Test")) { real = f.From; realName = f.Text; connected = true; nextShip = 0; hab?.Back(real); }
                        if (goesOn && heldBack.Count > 0) { back = true; live = 0; nextShip = Session.Now + 1; replay = heldBack; heldBack = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, Frame>>(); began = Session.Now - stoppedAt; moveBy = double.MaxValue; cutsLeft = int.MaxValue; } }
                    else if (f.Type == Msg.Disconnected) { Say("player " + f.From + " disconnected: " + f.Text); if (connected && f.From == real && stay)
                        {
                            stay = connected = false; turn--; nextShip = double.MaxValue; toldAll = false;   // who comes back is told once more at the end
                            if (goesOn)
                            {
                                if (heldBack.Count == 0) { heldBack = replay; replay = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, Frame>>(); }
                                var cuts = heldBack.Count(x => x.Value.Type == Msg.Cuts); var alone = 0;
                                while (alone < cuts / 2) { var next = heldBack.Dequeue(); stoppedAt = next.Key; happened(next.Value); if (next.Value.Type == Msg.Cuts) alone++; }
                                Say(cuts < 2 ? "NOTHING left to cut while the player is gone" : "makes " + alone + " cuts while the player is gone, and has " + (cuts - alone) + " left");
                            }
                            replay.Clear(); lateCuts.Clear(); carried.Clear(); owners.Clear(); judge.Clear(); groupOf.Clear(); gripped.Clear();
                        }
                        else if (connected && f.From == real && takesBack) { takesBack = connected = false; Say("waits to get back in"); }
                        else if (connected && f.From == real) { if (host) Say("TOTAL " + matched + " of " + turn + " ships matched"); if (recording != null) recording.Dispose(); return; } }
                    else if (folder == "-") { if (f.Type == Msg.ShipParts) Say("got the ship"); }
                    else if (f.Type == Msg.Level) System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, shared.ToString("00") + ".level"), f.Body);
                    else if (f.Type == Msg.ShipParts)
                    {
                        System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, shared.ToString("00") + ".parts"), f.Body);
                        parts = ShipParts.From(f.Body);
                        if (record != null) record.Dispose();
                        owners.Clear(); held = heldSeen = new Move(); fought = 0; holder = 0; gaveBack = thrown = false; throwSaid = 3.25; holdFrom = 0;   // another ship, and its turns begin at 0 again
                        record = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(folder, shared.ToString("00") + ".changes")));
                        began = Session.Now;
                        Say("recorded ship " + shared++ + ", " + ShipParts.From(f.Body).Parts.Length + " parts");
                        if (fails != 0)
                        {
                            asked = 0;
                            session.Send(Msg.ShipResult, ShipResult.Compare(parts, parts).ToBytes());
                            if (heardOff.Count > 0) { session.Send(Msg.Chat, new Chat { Text = "Heard " + string.Join(" ", heardOff) }.ToBytes()); session.Send(Msg.TurnedOff, new TurnedOff { Visit = parts.Visit, Which = FeatureId.Grappling }.ToBytes()); }
                        }
                    }
                    else if (f.Type == Msg.ShipResult)
                    {
                        var r = ShipResult.From(f.Body);
                        if (r.Match) matched++;
                        Say("CHECK ship " + System.IO.Path.GetFileNameWithoutExtension(ships[turn - 1]) + ": " + r + ", worst " + r.Worst.ToString("F4") + " m");
                        nextShip = Session.Now + between;
                        if (fromShip && hostLeaves > 0) leaveAt = Session.Now + hostLeaves;
                        if (fails != 0 && !broke) failAt = Session.Now + 20;
                        var file = System.IO.Path.ChangeExtension(ships[turn - 1], ".changes");
                        if (System.IO.File.Exists(file) && !busy && !back && !fromHab)
                        {
                            began = Session.Now; moveBy = double.MaxValue;
                            replay.Clear(); owners.Clear(); judge.Clear(); groupOf.Clear(); gripped.Clear();
                            using (var read = new System.IO.BinaryReader(System.IO.File.OpenRead(file)))
                                while (read.BaseStream.Position < read.BaseStream.Length)
                                {
                                    var at = read.ReadDouble();
                                    replay.Enqueue(new System.Collections.Generic.KeyValuePair<double, Frame>(at, new Frame { Type = (Msg)read.ReadByte(), Body = read.ReadBytes(read.ReadInt32()) }));
                                }
                            Say("sending " + replay.Count + " changes" + (atOnce ? " at once" : ""));
                            if (fails == FeatureId.Pay && !broke)
                            {
                                lastNews = LastNews(replay.Select(x => x.Value), real);
                                if (lastNews != null) failAt = double.MaxValue; else Say("NOTHING is left to salvage after its pay breaks");
                            }
                            if (goesOn) { var cuts = replay.Count(x => x.Value.Type == Msg.Cuts); cutsLeft = Math.Max(1, cuts / 3); if (cuts < 3) Say("NOTHING to go on with: only " + cuts + " cuts were recorded"); }
                        }
                    }
                    else if (f.Type == Msg.Problem && session.IsHost) Say("player " + f.From + " is reporting a problem");   // their report follows once they have typed
                    else if (f.Type == Msg.Problem) { var said = Problem.From(f.Body).Text; Say("the host reported a problem" + (said == "" ? "" : ": " + said) + ", sending a report"); session.Send(Msg.Report, Reports.Pack(Reports.With("the stand-in saw it too", "A report from the stand-in player"))); }
                    else if (f.Type == Msg.Report) { var text = Reports.Unpack(f.Body); Say("got a report: " + f.Body.Length + " bytes, " + text.Length + " characters, " + text.Split('\n').Length + " lines" + (Reports.Words(text) == "" ? "" : ", with the words: " + Reports.Words(text))); }
                    else Say("got " + f.Type);
                }
                if (career && replay.Count > 0 && nextShip > 0 && nextShip < double.MaxValue) nextShip = Session.Now + between;   // 0 is for somebody who needs the same ship again, and doesn't wait
                if (host && Session.Now > nextShip && turn < ships.Length)
                {
                    nextShip = double.MaxValue;
                    if (broke) session.Send(Msg.TurnedOff, new TurnedOff { Visit = LevelInfo.From(System.IO.File.ReadAllBytes(ships[turn])).Visit, Which = fails }.ToBytes());   // whoever comes back hears it first
                    var level = System.IO.File.ReadAllBytes(ships[turn]);
                    if (hab != null && hab.Home) { var home = LevelInfo.From(level); home.HabStart = true; level = home.ToBytes(); Say("is at home, so whoever comes now lands in the Hab of its ship"); }   // as a host's who went on with a half-finished ship from the main menu
                    if (newRules && toldRules) { foreach (var dial in new[] { Dials.Cutters.Allowed, Dials.Bump.Allowed }) Dials.List.Turn(dial, 1 - dial); Say("has changed the rules. " + Dials.List.Values()); }
                    toldRules = true;
                    session.Send(Msg.Rules, Dials.List.Set().ToBytes(Dials.List));   // before the ship, as a real host does
                    session.Send(Msg.Level, level);
                    session.Send(Msg.ShipParts, System.IO.File.ReadAllBytes(System.IO.Path.ChangeExtension(ships[turn], ".parts")));
                    if (back)
                    {
                        foreach (var x in story) session.Send(x.Type, x.Body, Happened.LongAgo);
                        tell(storyVisit, places.Values.Select(g => { g.Turn = turnOf(g.Part); return g; }).ToArray(), false);   // not with the recorded turn: what is said later would count as older
                        if (safeParts != null) session.Send(Msg.Safe, safeParts);
                        Say("told the whole story: " + story.Count + " changes and " + places.Count + " places, after " + live + " cuts that came before it" + (goesOn && live == 0 ? ". NOTHING came too early" : ""));
                    }
                    if (fromHab && hab == null)
                    {
                        hab = new HostsHab(LevelInfo.From(level).Visit, HostsHab.Recorded(System.IO.Path.ChangeExtension(ships[turn], ".changes")), (type, body) => session.Send(type, body));
                        Say("is at work in it, " + (hab.Whole ? "and knows its Hab" : "and NOTHING of its Hab was recorded"));
                    }
                    turn++;
                    if (hostLeaves > 0) leaveAt = Session.Now + hostLeaves + (fromShip ? 120 : 0);
                    var changes = System.IO.Path.ChangeExtension(ships[turn - 1], ".changes");
                    if (busy && System.IO.File.Exists(changes))
                    {
                        began = Session.Now; moveBy = double.MaxValue; lastSaid = 0; replay.Clear(); resting.Clear();
                        using (var read = new System.IO.BinaryReader(System.IO.File.OpenRead(changes)))
                            while (read.BaseStream.Position < read.BaseStream.Length) { var at = read.ReadDouble(); replay.Enqueue(new System.Collections.Generic.KeyValuePair<double, Frame>(at, new Frame { Type = (Msg)read.ReadByte(), Body = read.ReadBytes(read.ReadInt32()) })); }
                        Say("sending " + replay.Count + " changes while the guest is away");
                    }
                }
                if (hab != null && connected && hab.Look(Session.Now, new[] { real }, real, realName)) Say("leaves the Hab for its shift");
                if (Session.Now > failAt)
                {
                    failAt = double.MaxValue; broke = true; Say("its " + fails + " breaks");
                    session.Send(Msg.TurnedOff, new TurnedOff { Visit = seen.Visit, Which = fails }.ToBytes());
                    // Two more that no other run has from a host in the middle of a ship.
                    if (fails == FeatureId.Sharing) { Dials.List.Turn(Dials.Throw.Allowed, 1 - Dials.Throw.Allowed); session.Send(Msg.Rules, Dials.List.Set().ToBytes(Dials.List)); session.Send(Msg.Problem, new Problem { Text = "its sharing broke" }.ToBytes()); }
                }
                if (broke && fails == FeatureId.Sharing) { replay.Clear(); lateCuts.Clear(); late.Clear(); presses.Clear(); carried.Clear(); lastSafe = null; }
                while (replay.Count > 0 && (atOnce || Session.Now - began > replay.Peek().Key)) 
                {
                    if (pauses && replay.Peek().Value.Type == Msg.Crew && Crew.From(replay.Peek().Value.Body).Left >= 0)
                    {
                        if (pausedAt == 0) { pausedAt = Session.Now; Say("waits with its countdown until the guest is done"); }
                        if (Session.Now - Math.Max(pausedAt, busyAt) < 120) break;
                        goesOnNow("NOTHING came from the guest");
                    }
                    var step = replay.Dequeue(); var r = step.Value;
                    if (r.Type == Msg.Crew) { var was = inHab; inHab = Crew.From(r.Body).Round != 0; if (was && !inHab && waitsAgain) { waitsAgain = false; pauses = true; } }
                    if (misses > 0) happened(r);
                    if (goesOn)
                    {
                        if (misses == 0) happened(r);
                        if (r.Type == Msg.Cuts && back) live++;
                        if (r.Type == Msg.Cuts && --cutsLeft == 0) { stoppedAt = step.Key; heldBack = replay; replay = new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<double, Frame>>(); Say("waits with its other cuts until the player is gone"); }
                    }
                    if (broke && fails == FeatureId.Pay && r.Type == Msg.Shift) continue;
                    if (joinsLate && r.Type == Msg.Salvage || (joinsLate || atOnce) && r.Type == Msg.Use) continue;   // someone who joins later never hears of these, but for a fuel line's press
                    if (joinsLate && r.Type == Msg.Safe) { lastSafe = r.Body; continue; }   // and is told this at the end
                    if (r.Type == Msg.Owners)
                    {
                        // Only what the host had. What this player had then has nobody now: the real one has its number.
                        var said = Owners.From(r.Body);
                        foreach (var o in said.Groups) judge.Said(0, o.Group, o.Of(0));
                        decide(said.Visit);
                        continue;
                    }
                    if (r.Type == Msg.Moves)
                    {
                        var said = Travel.From(r.Body);
                        moveBy = Math.Min(moveBy, session.Time - said.Time); said.Time += moveBy;   // the same moments, as if they were now
                        for (var i = 0; i < said.Groups.Length; i++) said.Groups[i].Turn = turnOf(said.Groups[i].Part);
                        r.Body = said.ToBytes();
                        lastSaid = Math.Max(lastSaid, said.Time); r.Loose = said.Number != 0;
                        busyVisit = said.Visit;
                        if (busy) foreach (var g in said.Groups) { if (g.Parts == 0) resting.Remove(g.Part); else { var rest = g; rest.Speed = rest.Spin = new Vec(); resting[g.Part] = rest; } }
                        if (recording != null) foreach (var g in said.Groups) if (g.Parts > 0) recording.Add(said.Time, Recording.Group(g.Part), true, g.At, g.Qx, g.Qy, g.Qz, g.Qw);
                    }
                    if (drift && r.Type == Msg.Moves)
                    {
                        var all = Travel.From(r.Body);
                        var pass = new System.Collections.Generic.List<Move>();
                        foreach (var m in all.Groups)
                        {
                            var who = pulls(m.Part);
                            if (who == 1 && moved == 0) moved = m.Part;                             // the first is the group itself
                            if (who == 1 && m.Part != moved) answers.Add(m.Part);
                            double until;
                            if (!answers.Contains(m.Part) || (wanted.TryGetValue(m.Part, out until) && Session.Now < until)) pass.Add(m);
                            if (who == 0 && m.Part == moved) moved = 0;
                        }
                        if (pass.Count == 0 && all.Groups.Length > 0) continue;
                        all.Groups = pass.ToArray();
                        r.Body = all.ToBytes();
                    }
                    if (carried.Count > 0 && r.Type == Msg.Moves)
                    {
                        var all = Travel.From(r.Body); var some = all.Groups.Length;
                        all.Groups = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Where(all.Groups, m => !carried.ContainsKey(m.Part)));
                        if (all.Groups.Length == 0 && some > 0) continue;
                        r.Body = all.ToBytes();
                    }
                    if (r.Type == Msg.Blast) { var b = Blast.From(r.Body); if (blasts++ < 40) Say("sends an explosion, push " + b.Push.ToString("F1") + " within " + b.Reach.ToString("F0") + " m, splash " + b.Splash + " within " + b.SplashReach.ToString("F1") + " m"); if (b.Push > 0 && (lastBlast == null || b.Push > lastBlast.Push)) lastBlast = b; }
                    if (r.Type == Msg.Cuts) lastStep = CutsDone.From(r.Body).Step; else if (r.Type == Msg.Joints) lastStep = JointsBroken.From(r.Body).Step; else if (r.Type == Msg.Gone) lastStep = PartsGone.From(r.Body).Step;
                    if (misses > 0 && (r.Type == Msg.Cuts || r.Type == Msg.Joints || r.Type == Msg.Gone))
                    {
                        steps.Add(new System.Collections.Generic.KeyValuePair<int, Frame>(lastStep, r));
                        if (steps.Count == 4) { Say("leaves out change " + lastStep); continue; }
                    }
                    if (r.Type == Msg.Shift) { var news = ShiftNews.From(r.Body); foreach (var p in news.Players) if (p.Player == real) { p.Name = realName; if (realDied != null) { p.Deaths = realDied.Times; p.Kills = realDied.Kills; p.Accidents = realDied.Times - realDied.Excused; p.OwnCost = p.Accidents * realDied.Price; p.KillCost = p.Kills * realDied.Price; } } r.Body = news.ToBytes(); }   // recorded with the name this stand-in had then
                    if (r.Type == Msg.Cold) { lastCold = r.Body; if (chilled != 0) { var chills = ColdNow.From(r.Body); chills.Chills = new[] { chilled }; r.Body = chills.ToBytes(); } }
                    if (r.Loose) { var said = Travel.From(r.Body); said.Number = ++row; session.SendLoose(r.Type, said.ToBytes()); }   // in one row with what this one says itself
                    else session.Send(r.Type, r.Body);
                    if (r == lastNews) { lastNews = null; failAt = 0; break; }   // before anything else of the recording, however late this is
                }
                if (host && judged != 0 && Session.Now - lastJudged > 0.1) decide(judged);   // some things only come true after a while (Judge.Settle)
                // As a busy ship: ten times a second something that may get lost, and once a second something that came to rest.
                if (busy && resting.Count > 0 && replay.Count == 0 && Session.Now - lastBusy > 0.1)
                {
                    lastBusy = Session.Now;
                    var some = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(System.Linq.Enumerable.Skip(resting.Values, busyTurn * 13 % resting.Count), 13));
                    tell(busyVisit, some, true);
                    if (++busyTurn % 10 == 0) tell(busyVisit, new[] { some[0] }, false);
                }
                if (lastSafe != null && replay.Count == 0) { session.Send(Msg.Safe, lastSafe); lastSafe = null; Say("told what is safe"); }
                while (lateCuts.Count > 0 && replay.Count == 0 && Session.Now >= lateCuts.Peek().Key) { var c = lateCuts.Dequeue().Value; session.Send(Msg.Cuts, new CutsDone { Visit = c.Visit, Step = ++lastStep, Splits = new[] { c.Split } }.ToBytes(), c.Split.When); Say("made a cut"); }
                // As a real host: what the guest carried goes on at the same speed after they let go. While they have it, they hear nothing of it.
                if (carried.Count > 0 && Session.Now - lastCarried > 0.1)
                {
                    lastCarried = Session.Now;
                    var list = new System.Collections.Generic.List<Move>(); var visit = turn;
                    foreach (var c in carried)
                    {
                        var m = c.Value.Value;
                        if (judge.By(m.Part) != 0) continue;
                        list.Add(Travel.Record(Travel.Stance(m, c.Value.Key, 0).Carried(session.Time - c.Value.Key), m.Part, m.Parts, turnOf(m.Part)));
                    }
                    if (list.Count > 0) tell(seen.Visit, list.ToArray(), true);
                }
                // Joining: ask for some cuts, as a player would, and carry something away.
                if (fought > 1)
                {
                    Owner o; owners.TryGetValue(fought, out o); var now = o.By == session.Me ? session.Me + 1 : Owning.Rank(o.Of(0)) > 1 ? 1 : 0;
                    if (now != holder) { holder = now; gotIt = Session.Now; Say("holder is now " + (holder == 0 ? "nobody" : holder == 1 ? "the host, and it adds up what both pull" : "me") + ", at " + fightAt.At.X.ToString("F2") + " " + fightAt.At.Y.ToString("F2") + " " + fightAt.At.Z.ToString("F2")); }
                }
                if (fought > 1 && holder != 0 && Session.Now - lastHeld > 0.05)
                {
                    lastHeld = Session.Now;
                    var m = fightAt;
                    if (holder == 1) session.SendLoose(Msg.Pulled, new Pulled { Visit = parts.Visit, Time = session.Time, Pulls = new[] { new Pull { Part = fought, Middle = true, Want = new Vec(m.At.X - 2, m.At.Y, m.At.Z), Spring = 1, Damper = 1, Turn = Sums.Straight } } }.ToBytes());   // to the side, away from the host
                    else
                    {
                        m.At = new Vec(fightAt.At.X - (float)Math.Min(4, (Session.Now - gotIt) * 0.4), fightAt.At.Y, fightAt.At.Z); m.Speed = new Vec(Session.Now - gotIt < 10 ? -0.4f : 0, 0, 0); m.Spin = new Vec(); m.Flags = 0; m.Shape = made;
                        tell(parts.Visit, new[] { m }, false);
                    }
                }
                if (!clash && !drift && !gentle && record != null && parts != null && asked < 10 && Session.Now - began > 3 + asked * 0.2)
                {
                    var p = parts.Parts[parts.Parts.Length * asked++ / 10];
                    session.Send(Msg.Cut, new CutRequest { Visit = parts.Visit, Split = new Split { Part = p.Id, Gap = 0.02f, Slices = new[] { new Slice { Normal = new Vec(1, 0, 0) } } } }.ToBytes());
                    if (asked == 10) Say("asked for 10 cuts");
                }
                // A throw: pull for 2 s, let go, tell the host for 1 s more, give it back, then see whether it keeps going.
                if (holdFrom > 0 && Environment.GetEnvironmentVariable("SHIPCOOP_THROW") == "1")
                {
                    var t = Session.Now - holdFrom;
                    float mx = 0, my = 0, mz = 0; foreach (var p in parts.Parts) { mx += p.X / parts.Parts.Length; my += p.Y / parts.Parts.Length; mz += p.Z / parts.Parts.Length; }
                    float dx = held.At.X - mx, dy = held.At.Y - my, dz = held.At.Z - mz, far = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    const float fast = 2;
                    var way = new Vec(fast * dx / far, fast * dy / far, fast * dz / far);
                    if (!gaveBack && Session.Now - lastSent > 0.04)
                    {
                        var m = held;
                        m.At = new Vec(held.At.X + way.X * (float)t, held.At.Y + way.Y * (float)t, held.At.Z + way.Z * (float)t); m.Speed = way; m.Spin = new Vec(); m.Shape = made;
                        gaveBack = t >= 3; m.Flags = 0;
                        if (t >= 2 && !thrown) { thrown = true; grip(held.Part, Grasp.Thrown); }
                        tell(parts.Visit, new[] { m }, false);
                        if (gaveBack) grip(held.Part, Grasp.None);   // after how it was in the end, as a real one
                    }
                    if (t > throwSaid) { throwSaid += 0.25; var v = heldSeen.Speed; Say("throw: " + t.ToString("F2") + " s, the host has it at " + Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z).ToString("F2") + " of " + fast + " m/s" + ", on its own"); }
                    if (t > 6) holdFrom = 0;
                }
                else if (holdFrom > 0)
                {
                    var t = Math.Min(Session.Now - holdFrom, 3);
                    if (!gaveBack && Session.Now - lastSent > 0.04)
                    {
                        var m = held;
                        m.At = new Vec(held.At.X + (float)t, held.At.Y, held.At.Z); m.Speed = new Vec(t < 3 ? 1 : 0, 0, 0); m.Spin = new Vec(); m.Shape = made;
                        gaveBack = Session.Now - holdFrom >= 4; m.Flags = 0;
                        tell(parts.Visit, new[] { m }, false);
                        if (gaveBack) grip(held.Part, Grasp.None);
                    }
                    if (Session.Now - holdFrom > 4.5) { Say("carried it 3 m, and the host has it " + heldSeen.At.Apart(new Vec(held.At.X + 3, held.At.Y, held.At.Z)).ToString("F3") + " m from there"); holdFrom = 0; }
                }
                // Ready-up, as told in test/game/CrewTest.cs.
                if (!host && crew.Round != mySign.Round) { mySign = new Sign { Round = crew.Round }; signAt = Session.Now + 5; tookBack = false; if (crew.Round != 0) Say("the host is in the Hab, " + crew.Offers.Length + " ships on the board"); if (slow && worked && crew.Round != 0) { stays++; mySign.Away = true; signAt = Session.Now + 75; session.Send(Msg.Ready, mySign.ToBytes()); Say("still on the end screen"); } }
                if (!host && slow && mySign.Away && stays == 2 && Session.Now > signAt) { mySign.Away = false; session.Send(Msg.Ready, mySign.ToBytes()); Say("home in the Hab"); }   // in the other stays never
                if (!host && crew.Round != 0 && crewOn && (mySign.Ready ? !hurts && session.Me == 1 && !tookBack && crew.Auto && crew.Left >= 0 && crew.Left < 2.5 : Session.Now > signAt))
                {
                    mySign.Ready = !mySign.Ready; if (!mySign.Ready) { tookBack = true; signAt = Session.Now + 5; }
                    if (crew.Offers.Length > 0 && !hurts) mySign.Vote = crew.Offers[session.Me % 2 == 0 && crew.Offers.Length > 1 ? 1 : 0].Key;   // two ships between them, so that one gets several votes
                    session.Send(Msg.Ready, mySign.ToBytes()); Say(mySign.Ready ? "ready" : "not ready after all");
                }
                while (presses.Count > 0 && Session.Now >= presses.Peek().Key) session.Send(Msg.Use, presses.Dequeue().Value.Body);   // 8 s later, so it is pressed now
                while (late.Count > 0 && Session.Now >= late.Peek().Key) { var burn = late.Dequeue().Value; session.Send(Msg.Burn, burn.Body, burn.When); }
                if (Session.Now > leaveAt && ends)
                {
                    // As a host does on the way to another career: back to the main menu, and only then the end.
                    Say("ending the session"); session.Send(Msg.LeftBay, null); Thread.Sleep(2000); session.End("The test host ended the session"); if (recording != null) recording.Dispose(); return;
                }
                if (Session.Now > leaveAt) { Say("leaving"); if (recording != null) recording.Dispose(); return; }
                if (session.State == Link.Failed) { Say("failed: " + session.Status); return; }

                if (hurts && dummy == null && poses > 0) dummy = new Dummy(session.Me, Session.Now);
                if (dummy != null)
                {
                    dies(dummy.Step(Session.Now));
                    if (dummy.Back(Session.Now)) { since = session.Time; lives++; dummy.Leave(); session.Send(Msg.Fallen, new Fallen { Visit = seen.Visit, Number = fell, Back = true }.ToBytes()); Say("is back, life " + dummy.Life); }
                    if (dummy.Fires(Session.Now))
                    {
                        var claim = dummy.Claim(dummy.Doing);
                        if (claim == null) Say("doesn't know how that bone lies");
                        else { claim.Visit = seen.Visit; claim.Number = ++claims; claim.Victim = (byte)real; claim.When = session.Time; Say("hits " + dummy.Doing.Name); if (host) hitJudged(session.Me, claim); else session.Send(Msg.HitClaim, claim.ToBytes()); }
                    }
                }
                // Float 4 m in front of the real player, side by side, circling a little and facing them.
                if (poses > 0 && !(dummy != null && dummy.Dead) && Session.Now - lastSent > 0.038)   // 25 times a second, as the mod does
                {
                    lastSent = Session.Now;
                    if (bears != null)
                    {
                        var up = Math.Min(3, session.Time - bearsFrom); bears.When = session.Time; bears.Rests = session.Time - bearsFrom > 3.3;
                        var now = new BodyMoves { Visit = bears.Visit, Piece = bears.Piece, Turn = bears.Turn, Limbs = bears.Limbs, When = bears.When, Rests = bears.Rests, At = bears.At.Select(b => new Brief { At = b.At.Add(new Vec(0, (float)up * 0.5f, 0)), Turn = b.Turn, Speed = new Vec(0, up < 3 ? 0.5f : 0, 0) }).ToArray() };
                        bodies[now.Piece] = now; if (now.Rests) { session.Send(Msg.BodyMoves, now.ToBytes()); bears = null; Say("let go of it"); } else session.SendLoose(Msg.BodyMoves, now.ToBytes());
                    }
                    var p = seen;
                    var t = Session.Now;
                    float fx = 2 * (p.Qx * p.Qz + p.Qw * p.Qy), fy = 2 * (p.Qy * p.Qz - p.Qw * p.Qx), fz = 1 - 2 * (p.Qx * p.Qx + p.Qy * p.Qy);
                    float rx = 1 - 2 * (p.Qy * p.Qy + p.Qz * p.Qz), ry = 2 * (p.Qx * p.Qy + p.Qw * p.Qz), rz = 2 * (p.Qx * p.Qz - p.Qw * p.Qy);
                    var side = (session.Me - 1.5f) * 1.6f + 0.3f * (float)Math.Sin(t);
                    var mine = new Pose
                    {
                        Visit = p.Visit, Time = session.Time, X = p.X + fx * 4 + rx * side, Y = p.Y + fy * 4 + ry * side + 0.3f + 0.3f * (float)Math.Cos(t), Z = p.Z + fz * 4 + rz * side,
                        Qx = -p.Qz, Qy = p.Qw, Qz = p.Qx, Qw = -p.Qy   // turned around to face the player
                    };
                    // Go through every tool and every push in turn.
                    var pushes = new[] { Push.Forward, Push.Up, Push.Left, Push.RollLeft, Push.Brake, Push.None, Push.Back, Push.Down, Push.Right, Push.RollRight, Push.LookUp, Push.LookRight, Push.LookDown, Push.LookLeft };
                    mine.Tool = Environment.GetEnvironmentVariable("SHIPCOOP_CUTTER") == "1" ? Tool.Cutter : (Tool)(((int)(t / 4) + session.Me) % 5);
                    mine.Push = pushes[((int)(t / 1.5) + session.Me * 3) % pushes.Length];
                    // With the cutter: the stinger for two seconds, pointing past the real player, then shots with the splitsaw.
                    if (mine.Tool == Tool.Cutter && order == 0 && dummy == null)
                    {
                        var s = 2 * (float)Math.Sin(t * 2);
                        var middle = new Vec(p.X - fx * 3, p.Y - fy * 3, p.Z - fz * 3);
                        if (t % 4 < 2) { mine.Beam = Beam.Melting; mine.Hit = new Vec(middle.X + rx * s, middle.Y + ry * s, middle.Z + rz * s); }
                        else { mine.Saw = true; mine.SawTurn = t % 4 < 3 ? 0 : 90; }
                        if (mine.Saw && t - lastFlash > 0.8)
                        {
                            lastFlash = t;
                            session.Send(Msg.Flash, new CutFlash { Visit = p.Visit, Seconds = 0.4f, FromA = middle, FromB = middle,
                                ToA = new Vec(middle.X + rx * 2, middle.Y + ry * 2, middle.Z + rz * 2), ToB = new Vec(middle.X - rx * 2, middle.Y - ry * 2, middle.Z - rz * 2) }.ToBytes());
                        }
                    }
                    // With the grapple: a line past the real player, after a short flight, and a tether across.
                    var beyond = new Vec(p.X - fx * 5 + rx * 1.5f, p.Y - fy * 5 + ry * 1.5f, p.Z - fz * 5 + rz * 1.5f);
                    if (mine.Tool == Tool.Grapple && t % 4 > 0.6 && dummy == null)
                    {
                        var far = (float)Math.Min(1, (t % 4 - 0.6) / 0.4);
                        mine.Rope = far < 1 ? Rope.Flying : Rope.Hooked;
                        mine.Hook = new RopeEnd { Point = new Vec(mine.X + (beyond.X - mine.X) * far, mine.Y + (beyond.Y - mine.Y) * far, mine.Z + (beyond.Z - mine.Z) * far), Normal = new Vec(fx, fy, fz) };
                    }
                    if (t - lastRopes > 2 && order == 0 && dummy == null)
                    {
                        lastRopes = t;
                        session.Send(Msg.Ropes, new Ropes { Visit = p.Visit, From = new[] { new RopeEnd { Point = new Vec(p.X + fx * 3 - rx * 2, p.Y + fy * 3 - ry * 2, p.Z + fz * 3 - rz * 2), Normal = new Vec(rx, ry, rz) } },
                            To = new[] { new RopeEnd { Point = new Vec(p.X + fx * 3 + rx * 2, p.Y + fy * 3 + ry * 2, p.Z + fz * 3 + rz * 2), Normal = new Vec(-rx, -ry, -rz) } } }.ToBytes());
                    }
                    if (order == 25 ? t - handAt > 1 : handAt > 0)
                    {
                        handAt = order == 25 ? t : 0;   // their chest, 0.9 m in front of this one's eyes: the eyes are a metre apart then
                        session.Send(Msg.HandHold, new HandHold { Visit = p.Visit, Victim = (byte)real, Hands = order == 25 ? HandHold.Left : (byte)0, Bone = holdBone, At = holdAt, Spot = new Vec(0, -0.35f, 0.1f), Wanted = new Vec(0, -0.35f, 0.9f) }.ToBytes()); if (order != 25) Say("let go of player " + real);
                    }
                    if (order > 0)
                    {
                        if (order == 13) { mine.State = PlayerState.From((ushort)aside); mine.Pull = new Vec(0, 0, 1); }   // burning, short of air and so on
                        var glide = order == 14 ? (float)Math.Sin(t * 2) : 0;
                        mine.X = stand.X + rx * glide; mine.Y = stand.Y + ry * glide; mine.Z = stand.Z + rz * glide; mine.Beam = Beam.None; mine.Saw = false; mine.Push = Push.None; mine.Rope = Rope.None; mine.Tool = order == 25 ? Tool.None : Tool.Grapple;   // the game puts the tool away for a hand that takes hold, and it would hide this one in the picture from the side
                        if (order == 25) { mine.Qx = faces.X; mine.Qy = faces.Y; mine.Qz = faces.Z; mine.Qw = faces.W; }
                        if (order == 24)
                        {
                            var past = Dummy.Drift(new P3((float)stand.X, (float)stand.Y, (float)stand.Z), drifts, aside, Session.Now - orderAt);
                            mine.X = past.X; mine.Y = past.Y; mine.Z = past.Z; mine.Qx = faces.X; mine.Qy = faces.Y; mine.Qz = faces.Z; mine.Qw = faces.W;
                        }
                        if (order == 5 || order == 6)
                        {
                            // 3 m in front of the real player, facing them, aiming at the point (their middle) or beside it.
                            // The stinger misses to the side, the splitsaw (which sweeps sideways) over their head.
                            float ux = 2 * (p.Qx * p.Qy - p.Qw * p.Qz), uy = 1 - 2 * (p.Qx * p.Qx + p.Qz * p.Qz), uz = 2 * (p.Qy * p.Qz + p.Qw * p.Qx);
                            float ox = order == 5 ? rx : ux, oy = order == 5 ? ry : uy, oz = order == 5 ? rz : uz;
                            var aim = new Vec(stand.X + ox * aside, stand.Y + oy * aside, stand.Z + oz * aside);
                            mine.X = aim.X + fx * 3; mine.Y = aim.Y + fy * 3; mine.Z = aim.Z + fz * 3; mine.Tool = Tool.Cutter;   // level with the aim: the beam passes that far from them all the way
                            if (order == 5 && aside == 0)
                            {
                                // On their chest, which it heats before each hole, as a real one does.
                                var hot = Math.Max(0, Math.Min(1, 1 - (Math.Max(nextClaim, orderAt + Dials.Cutters.Burn) - Session.Now) / Dials.Cutters.Burn));
                                mine.Beam = Beam.Body; mine.Hit = aim; mine.On = new BodySpot { Player = real, Bone = Bones.Spine3, Share = (float)hot }.Packed; mine.OnAt = new Vec(0, 0, 0.12f);
                            }
                            else if (order == 5) { mine.Beam = Beam.Melting; mine.Hit = new Vec(aim.X - fx * 2, aim.Y - fy * 2, aim.Z - fz * 2); }
                            else
                            {
                                mine.Saw = true;
                                if (t - shotAt > 1.5)
                                {
                                    shotAt = t;   // sweeping across them from left to right, 2 m beyond them, in both beams
                                    var far = new Vec(aim.X - fx * 2, aim.Y - fy * 2, aim.Z - fz * 2);
                                    session.Send(Msg.Flash, new CutFlash { Visit = p.Visit, Seconds = 0.4f, FromA = new Vec(far.X - rx * 1.5f, far.Y - ry * 1.5f, far.Z - rz * 1.5f), ToA = new Vec(far.X + rx * 1.5f, far.Y + ry * 1.5f, far.Z + rz * 1.5f),
                                        FromB = new Vec(far.X - rx * 1.5f, far.Y - ry * 1.5f, far.Z - rz * 1.5f), ToB = new Vec(far.X + rx * 1.5f, far.Y + ry * 1.5f, far.Z + rz * 1.5f) }.ToBytes());
                                }
                            }
                        }
                        if ((order == 8 && Session.Now - orderAt > 1.5) || (order == 9 && Session.Now - orderAt > 1))
                        {
                            if (!launched)
                            {
                                launched = true;
                                float ux = 2 * (p.Qx * p.Qy - p.Qw * p.Qz), uy = 1 - 2 * (p.Qx * p.Qx + p.Qz * p.Qz), uz = 2 * (p.Qy * p.Qz + p.Qw * p.Qx);
                                // Away from this stand-in, as fast as asked (12 m/s if not).
                                float ax = p.X - stand.X, ay = p.Y - stand.Y, az = p.Z - stand.Z, al = (float)Math.Sqrt(ax * ax + ay * ay + az * az);
                                var way = al > 0.1f ? new Vec(ax / al, ay / al, az / al) : new Vec(ux, uy, uz);
                                session.Send(Msg.Launch, new Launch { Visit = p.Visit, Victim = (byte)real, Way = way, Speed = aside > 0 ? aside : 12, Push = order == 9, Name = Flung.Name(session.Me, ++throws) }.ToBytes());
                                Say((order == 9 ? "pushed" : "threw") + " the real player");
                            }
                            if (order == 8) order = 1;
                        }
                        // Said again every 2 s, as a real player's PC does (Tethering.Again): a tether that isn't heard of for 7 s is dropped, and then nobody can break free of it.
                        if (order == 11 && Session.Now > tetherAgain) { tetherAgain = Session.Now + 2; session.Send(Msg.Leash, new Leash { Visit = p.Visit, Owner = (byte)session.Me, Victim = (byte)real, OtherPlayer = (byte)session.Me, On = true, Number = tethers }.ToBytes()); }
                        if (order == 3 || order == 8 || order == 34) { mine.Rope = Rope.Hooked; mine.Victim = (byte)(real + 1); mine.Reels = order != 34; mine.Hook = new RopeEnd { Point = new Vec(p.X, p.Y, p.Z) }; }
                    }
                    if (dummy != null)
                    {
                        mine.Tool = dummy.Handless ? Tool.None : dummy.Doing != null ? Tool.Cutter : order == 0 ? Tool.Grapple : mine.Tool; if (order == 0) mine.Push = Push.None;
                        if (before.Visit != p.Visit) dummy.Leave();
                        if (order == 0) dummy.Float(ref mine, p, Session.Now);
                        if (dummy.Doing != null)
                        {
                            // Only looks: at about the place that the claim is about, of somebody who stands straight.
                            float ux = 2 * (p.Qx * p.Qy - p.Qw * p.Qz), uy = 1 - 2 * (p.Qx * p.Qx + p.Qz * p.Qz), uz = 2 * (p.Qy * p.Qz + p.Qw * p.Qx); dummy.Doing.Place(out var right, out var up);
                            var aim = new Vec(p.X + rx * right + ux * up, p.Y + ry * right + uy * up, p.Z + rz * right + uz * up);
                            mine.Saw = dummy.Doing.Tool == HitTool.Splitsaw;
                            if (dummy.Heats(Session.Now, out var hot, out var onThem)) { mine.Beam = Beam.Body; mine.Hit = aim; mine.On = new BodySpot { Player = real, Bone = dummy.Doing.Bone, Share = hot }.Packed; mine.OnAt = onThem; }
                            else if (!mine.Saw && dummy.Fired) { mine.Beam = Beam.Melting; mine.Hit = aim; }
                            if (mine.Saw && dummy.Fired && cutShown != claims)
                            {
                                cutShown = claims; var far = new Vec(aim.X - fx * 0.5f, aim.Y - fy * 0.5f, aim.Z - fz * 0.5f); Vec left = new Vec(far.X - rx, far.Y - ry, far.Z - rz), other = new Vec(far.X + rx, far.Y + ry, far.Z + rz);
                                session.Send(Msg.Flash, new CutFlash { Visit = p.Visit, Seconds = 0.4f, FromA = far, ToA = left, FromB = far, ToB = other }.ToBytes());
                            }
                        }
                    }
                    if (p.Visit != aliveIn || lives != toldLives)
                    {
                        aliveIn = p.Visit; toldLives = lives;   // a while ago, so that it can be hit at once
                        var alive = new Alive { Visit = p.Visit, Life = dummy != null ? dummy.Life : session.Me * 1000000 + lives + 1, Since = since < 0 ? session.Time - 10 : since };
                        hitJudge.Here(session.Me, true); hitJudge.Lives(session.Me, alive.Life, alive.Since); session.Send(Msg.Alive, alive.ToBytes());
                    }
                    // Only when it aims at their middle does it say that it hit them: what passes beside them must not hurt.
                    if ((order == 5 || order == 6) && aside == 0 && Session.Now - orderAt > (order == 5 ? Dials.Cutters.Burn : 0.3) && Session.Now > nextClaim)
                    {
                        nextClaim = Session.Now + (order == 5 ? Dials.Cutters.Burn : 1.5);
                        var claim = new HitClaim { Visit = p.Visit, Number = ++claims, Victim = (byte)real, Tool = order == 5 ? HitTool.Stinger : HitTool.Splitsaw, Does = order == 5 ? HitDoes.Hole : HitDoes.Deadly, Bone = Bones.Spine3, At = new Vec(0, 0, 0.5f), Way = new Vec(0, 0, -1), When = session.Time };
                        if (host) hitJudged(session.Me, claim); else session.Send(Msg.HitClaim, claim.ToBytes());
                    }
                    mine.Strain = (byte)(order == 2 && victim == session.Me + 1 && caughtAt < double.MaxValue ? Math.Min(100, (Session.Now - caughtAt) / 3 * 100) : 0);
                    // How fast it goes, from the last one. A second of nothing, or another ship, says nothing about that.
                    // Thrown: it flies off, slower and slower, a fifth of its speed in metres. After three seconds it glides back.
                    if (flying > 0 && Session.Now - flying > 6) flying = 0;
                    if (flying > 0) { var flown = Session.Now - flying; var off = flight.Times(0.2 * (1 - Math.Exp(-flown / 0.2)) * Math.Min(1, (6 - flown) / 3)); mine.X += off.X; mine.Y += off.Y; mine.Z += off.Z; }
                    var said = new Posed { Pose = mine, Number = ++poseNumber, Took = took }; var passed = mine.Time - before.Time;
                    if (before.Visit == mine.Visit && passed > 0.01 && passed < 1)
                    {
                        said.Speed = new Vec((float)((mine.X - before.X) / passed), (float)((mine.Y - before.Y) / passed), (float)((mine.Z - before.Z) / passed));
                        said.Spin = new Rot(before.Qx, before.Qy, before.Qz, before.Qw).To(new Rot(mine.Qx, mine.Qy, mine.Qz, mine.Qw)).Times(1 / passed);
                    }
                    before = mine;
                    session.SendPose(said);
                    if (recordTo != null && recording == null) recording = new Recording(recordTo.Replace("{me}", session.Me.ToString()), session.Me, settings.ModVersion + ", a stand-in");
                    if (recording != null && recorded != Dials.List.Short()) recording.Values(mine.Time, recorded = Dials.List.Short());
                    if (recording != null) recording.Add(mine.Time, Recording.Player(session.Me), true, new Vec(mine.X, mine.Y, mine.Z), mine.Qx, mine.Qy, mine.Qz, mine.Qw);
                    if (!told)
                    {
                        told = true;
                        var worn = new Stickers();   // one in every place, every other one shiny
                        for (var i = 0; i < 19; i++) worn.Worn[i < 8 ? "StickerSlot_Cutter_" + i.ToString("00") : "StickerSlot_Grapple_" + (i - 8).ToString("00")] = i % 2 == 0 ? "Salvager_Reactor_Class_2_StickerAsset" : "ShipSpecialist_Gecko_Shiny_StickerAsset";
                        session.Send(Msg.Stickers, worn.ToBytes());
                        session.Send(Msg.Checks, new Checks { Done = 0x1B, Bad = 0x24 }.ToBytes()); }
                }
                if (connected && Session.Now - lastReport > 5)
                {
                    lastReport = Session.Now;
                    Say("positions received: " + poses + ", latest " + seen.X.ToString("F1") + " " + seen.Y.ToString("F1") + " " + seen.Z.ToString("F1") + ", from other test players: " + others + (counts.Count == 0 ? "" : ", changes: " + string.Join(", ", System.Linq.Enumerable.Select(counts, c => c.Value + " " + c.Key)) + ", " + changeBytes / 1024 + " KB"));
                }
                Thread.Sleep(5);
            }
        }

        // The news that the pay breaks after: this player has some pay in it, and at least half of what was salvaged in that shift has been sent, but not all.
        // So the rest comes without news, and has to be paid too. None when the recording has no such moment.
        static Frame LastNews(System.Collections.Generic.IEnumerable<Frame> changes, int player)
        {
            Func<Frame, int> salvaged = f => f.Type == Msg.Salvage ? Salvaged.From(f.Body).Items.Count(i => i.How == Outcome.Salvaged) : 0;
            var shift = changes.TakeWhile(f => f.Type != Msg.Shift || ShiftNews.From(f.Body).State != ShiftState.Ended).ToArray(); int all = shift.Sum(salvaged), sent = 0;
            foreach (var f in shift)
            {
                sent += salvaged(f);
                if (f.Type == Msg.Shift && sent < all && sent * 2 >= all && ShiftNews.From(f.Body).Players.Any(p => p.Player == player && p.Pay >= 1)) return f;
            }
            return null;
        }

        static void SlowLine(int from, int to, double seconds)
        {
            var listen = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, from);
            listen.Start();
            Go(() =>
            {
                while (true)
                {
                    var near = listen.AcceptTcpClient(); near.NoDelay = true;
                    var far = new System.Net.Sockets.TcpClient { NoDelay = true };
                    try { far.Connect("127.0.0.1", to); } catch (System.Net.Sockets.SocketException) { near.Close(); continue; }
                    Pass(near, far, seconds); Pass(far, near, seconds);
                }
            });
        }

        static void Go(ThreadStart work) { new Thread(() => { try { work(); } catch (Exception) { } }) { IsBackground = true }.Start(); }

        static void Pass(System.Net.Sockets.TcpClient from, System.Net.Sockets.TcpClient to, double seconds)
        {
            var wait = new System.Collections.Concurrent.BlockingCollection<System.Collections.Generic.KeyValuePair<double, byte[]>>();
            Go(() =>
            {
                var buffer = new byte[65536];
                try { int n; while ((n = from.GetStream().Read(buffer, 0, buffer.Length)) > 0) { var part = new byte[n]; Array.Copy(buffer, part, n); wait.Add(new System.Collections.Generic.KeyValuePair<double, byte[]>(Session.Now + seconds, part)); } }
                finally { wait.CompleteAdding(); }
            });
            Go(() =>
            {
                try { foreach (var part in wait.GetConsumingEnumerable()) { while (Session.Now < part.Key) Thread.Sleep(1); to.GetStream().Write(part.Value, 0, part.Value.Length); } }
                finally { to.Close(); from.Close(); }
            });
        }

        static void Say(string text) { Console.WriteLine(Session.Now.ToString("F1") + "s " + text); Console.Out.Flush(); }
    }
}
