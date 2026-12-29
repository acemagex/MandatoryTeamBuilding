// The judge for the shared timeline: up to four PCs, each with things of its own that it moves and copies of what the others
// move. Clocks, packets, paths, news and steering are the mod's own; frames, physics steps and the connection are made up.
// It uses Body, Computer, Scene, Between, sScenes and AsPlayed of JudgeTests.cs. Only what Movement.cs does with them is
// written out here again, as that file needs the game.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("shared")]
        static void Sharings()
        {
            Test("the host moves it, a guest sees it", SharedByHost);
            Test("a guest carries it, the host and another guest see it", SharedByGuest);
            Test("a player and what they carry stay together", SharedTogether);
            Test("the host's game stands still now and then", SharedStutter);
            Test("a guest's clock jumps", SharedClockJump);
            Test("a guest's clock runs fast, and packets get lost in rows", SharedDrift);
            Test("eight hundred groups at once", SharedMany);
        }

        // Something that one PC moves, and what the others make of it.
        sealed class Thing
        {
            public ulong Name; public int Owner; public Scene Scene; public bool Person, Handled; public Thing With;   // With: it moves exactly as that does
            public Body Body = new Body();
            public readonly Telling Telling = new Telling();
            public readonly Track Truth = new Track();     // in real time, which is the host's stopwatch here
        }

        sealed class Copied
        {
            public Thing Thing; public Body Body, Before;
            public readonly Follower Follower = new Follower();
            public ShownPlayer Player;
            public readonly Track Shown = new Track();     // what is drawn
            public readonly List<double> Off = new List<double>();   // metres between that and where it really was at the moment that is shown
            public Score Score { get { return Score.Of(Thing.Truth, Shown, Settled); } }
        }

        const double Settled = 8;                          // seconds: by then the clocks agree and the delay is known

        sealed class Member
        {
            public int Me; public Computer Computer; public Rough Rough;
            public RoughLane In, Out, Asks, Answers;       // of a guest: from the host and to it, and its pings
            public readonly SessionClock Clock = new SessionClock();
            public readonly Timeline Time = new Timeline(4);
            public readonly Teller Teller = new Teller();
            public readonly List<Thing> Mine = new List<Thing>();
            public readonly Dictionary<ulong, Copied> Copies = new Dictionary<ulong, Copied>();
            public double NextPing, Jump, Bytes, Drew; public int Steps, Told; public ushort Number;
            public double Session(double watch) { return Me == 0 ? watch : Clock.At(watch) + Jump; }
        }

        sealed class Party
        {
            public readonly List<Member> Members = new List<Member>();
            public readonly List<Thing> Things = new List<Thing>();
            public Action<double> Each;                    // once in a millisecond of real time: for whatever goes wrong

            // connections: one for each guest.
            public Party(int seed, IEnumerable<Thing> things, params string[] connections)
            {
                for (var i = 0; i <= connections.Length; i++)
                {
                    var rough = i == 0 ? null : Rough.Parse(connections[i - 1]) ?? new Rough();
                    if (rough != null) rough.Start = 0;
                    var m = new Member { Me = i, Rough = rough, Computer = new Computer(seed * 100 + i, i == 0 ? 0 : 1000.5 * i, rough == null ? 0 : rough.Drift) };
                    m.Computer.Next = 0.003 * i;
                    if (i > 0) { m.In = new RoughLane(rough, seed * 100 + 10 * i, false); m.Out = new RoughLane(rough, seed * 100 + 10 * i + 1, true); m.Asks = new RoughLane(rough, seed * 100 + 10 * i + 2, true); m.Answers = new RoughLane(rough, seed * 100 + 10 * i + 3, false); }
                    Members.Add(m);
                }
                foreach (var thing in things)
                {
                    Things.Add(thing);
                    if (thing.Scene != null && thing.Scene.Begin != null) thing.Scene.Begin(thing.Body, 0);
                    foreach (var m in Members)
                        if (m.Me == thing.Owner) m.Mine.Add(thing);
                        else m.Copies[thing.Name] = new Copied { Thing = thing, Body = thing.Body.Copy(), Before = thing.Body.Copy(), Player = thing.Person ? new ShownPlayer(thing.Owner) : null };
                }
            }

            public Copied Seen(int by, Thing thing) { return Members[by].Copies[thing.Name]; }

            public Party Run(double seconds)
            {
                for (var t = 0.0; t < seconds; t += 0.001)
                {
                    if (Each != null) Each(t);
                    foreach (var m in Members)
                    {
                        if (m.Me > 0) Ping(m, t);
                        if (t >= m.Computer.Next) Frame(m);
                    }
                }
                return this;
            }

            static void Ping(Member m, double t)
            {
                if (t >= m.NextPing) { m.NextPing = t + 0.2; m.Asks.AddLoose(BitConverter.GetBytes(m.Computer.Watch(t)), t); }
                if (m.Asks.NextLoose <= t) foreach (var asked in m.Asks.TakeLoose(t)) m.Answers.AddLoose(asked.Value.Concat(BitConverter.GetBytes(asked.Key)).ToArray(), asked.Key);
                if (m.Answers.NextLoose > t) return;
                foreach (var answer in m.Answers.TakeLoose(t)) { var hosts = BitConverter.ToDouble(answer.Value, 8); m.Clock.Heard(BitConverter.ToDouble(answer.Value, 0), hosts, hosts, m.Computer.Watch(answer.Key)); }
            }

            void Frame(Member m)
            {
                var c = m.Computer; var begun = false;
                Action begin = () =>                       // Coop.BeginFrame: before the first physics step
                {
                    if (begun) return;
                    begun = true;
                    if (c.Began < 3.5) return;             // still loading
                    Take(m);
                    m.Time.Frame(c.Game, c.Frames.At(c.Game));
                };
                // Stutter is about the PC that moves things: here the host's, by the settings of the first guest.
                var stand = m.Me == 0 && Members.Count > 1 ? Members[1].Rough.Stand(c.Next) : 0;
                c.Frame(stand, m.Session, () => { begin(); Physics(m); });
                begin();
                if (c.Began < 3.5) return;
                if (m.Steps - m.Told >= 2) { m.Told = m.Steps; Tell(m); }
                Draw(m);
            }

            void Physics(Member m)
            {
                var c = m.Computer;
                m.Steps++;
                foreach (var thing in m.Mine)
                {
                    var b = thing.Body;
                    if (thing.With != null) { thing.Body = thing.With.Body.Copy(); thing.Truth.Add(c.Real(c.Fixed), thing.Body.Named, thing.Body.Turn); continue; }
                    if (thing.Scene != null && thing.Scene.Push != null) thing.Scene.Push(b, c.Fixed);
                    if (!thing.Person) { b.Vx *= 0.998; b.Vy *= 0.998; b.Vz *= 0.998; b.Spin = b.Spin.Times(0.998); }
                    b.Step(Tests.Step);
                    if (Things.Count < 50 || m.Steps % 5 == 0) thing.Truth.Add(c.Real(c.Fixed), b.Named, b.Turn);
                }
                if (c.Began < 3.5) return;
                foreach (var copy in m.Copies.Values)
                {
                    if (copy.Player != null) continue;
                    var b = copy.Body; var f = copy.Follower; var by = copy.Thing.Owner;
                    copy.Before = b.Copy();
                    var what = f.Step(Solid(b), m.Time.At(c.Fixed, by), m.Time.Moves(by).Known, 0, c.Fixed, false);
                    if (what == Follower.What.Put) { b.Turn = f.Turn; var arm = b.Turn.Of(b.Arm); b.X = f.At.X - arm.X; b.Y = f.At.Y - arm.Y; b.Z = f.At.Z - arm.Z; }
                    if (what == Follower.What.Put || what == Follower.What.Steer) { b.Speed = f.Speed; b.Spin = f.Spin; }
                    if (what == Follower.What.Rest) { b.Speed = new Vec(); b.Spin = new Vec(); }
                    b.Step(Tests.Step);
                }
            }

            // Follow.Heard, and what Players does with a position.
            void Take(Member m)
            {
                if (m.Me > 0) { foreach (var message in m.In.TakeLoose(m.Computer.Began)) Heard(m, 0, message, true); while (m.In.Any && m.In.Due <= m.Computer.Began) { var due = m.In.Due; Heard(m, 0, new KeyValuePair<double, byte[]>(due, m.In.Take()), false); } return; }
                foreach (var from in Members.Skip(1))
                {
                    foreach (var message in from.Out.TakeLoose(m.Computer.Began)) Heard(m, from.Me, message, true);
                    while (from.Out.Any && from.Out.Due <= m.Computer.Began) { var due = from.Out.Due; Heard(m, from.Me, new KeyValuePair<double, byte[]>(due, from.Out.Take()), false); }
                }
            }

            void Heard(Member m, int from, KeyValuePair<double, byte[]> message, bool loose)
            {
                var arrived = m.Session(m.Computer.Watch(message.Key)); var body = message.Value.Skip(2).ToArray();
                if (m.Me == 0) foreach (var other in Members.Skip(1)) if (other.Me != from) { if (loose) other.In.AddLoose(message.Value, message.Value[0] == 1 ? message.Key : m.Computer.Began); else other.In.Add(message.Value, m.Computer.Began); }
                if (message.Value[0] == 1)
                {
                    var pose = ShipCoop.Posed.From(body); int by = message.Value[1]; var row = m.Time.Poses(by);
                    var news = row.Heard(pose.Number, pose.Pose.Time, 0, true, arrived);
                    if (news == ShipCoop.Source.News.Old) return;
                    if (news == ShipCoop.Source.News.Again) m.Copies[1000000 + (ulong)by].Player.Again(pose.Pose.Time);
                    m.Copies[1000000 + (ulong)by].Player.Add(pose, row.KnownBefore);
                    return;
                }
                var said = Travel.From(body); var source = m.Time.Moves(said.By);
                if (loose)
                {
                    var next = source.Heard(said.Number, said.Time, said.Nth, said.Whole, arrived);
                    if (next == ShipCoop.Source.News.Old) return;
                    if (next == ShipCoop.Source.News.Again) foreach (var copy in m.Copies.Values) if (copy.Thing.Owner == said.By) copy.Follower.Course.Again(said.Time);
                }
                foreach (var move in said.Groups) m.Copies[move.Part].Follower.Course.Add(Travel.Stance(move, said.Time, said.By), loose ? source.KnownBefore : source.Known);
            }

            void Tell(Member m)
            {
                var stamp = m.Computer.Frames.At(m.Computer.Fixed);
                foreach (var thing in m.Mine)
                {
                    var b = thing.Body;
                    if (thing.Person)
                    {
                        var at = b.Named; var pose = new Pose { Visit = 1, Time = stamp, X = at.X, Y = at.Y, Z = at.Z, Qx = (float)b.Turn.X, Qy = (float)b.Turn.Y, Qz = (float)b.Turn.Z, Qw = (float)b.Turn.W };
                        Send(m, 1, new Posed { Pose = pose, Number = ++m.Number, Speed = b.Speed, Spin = b.Spin }.ToBytes(), false);
                        continue;
                    }
                    var state = new Stance { Time = stamp, At = b.Middle, Turn = b.Turn, Speed = b.Speed, Spin = b.Spin, Middle = new Vec(-b.Arm.X, -b.Arm.Y, -b.Arm.Z), Drag = Stance.PartDrag, By = (byte)m.Me };
                    bool certain;
                    if (thing.Telling.Look(ref state, b.Arm.Size() + 1, thing.Handled, out certain)) m.Teller.Add(thing.Telling, state, Travel.Record(state, thing.Name, 1, 0), certain);
                }
                m.Teller.Send(1, stamp, (byte)m.Me, 0, (said, certain) => Send(m, 2, said.ToBytes(), certain));
            }

            void Send(Member m, byte type, byte[] body, bool certain)
            {
                var data = new[] { type, (byte)m.Me }.Concat(body).ToArray();
                m.Bytes += data.Length * (m.Me == 0 ? Members.Count - 1 : 1);
                foreach (var lane in m.Me > 0 ? new[] { m.Out } : Members.Skip(1).Select(o => o.In).ToArray()) if (certain) lane.Add(data, m.Computer.Began); else lane.AddLoose(data, m.Computer.Began);
            }

            void Draw(Member m)
            {
                var c = m.Computer;
                foreach (var copy in m.Copies.Values)
                {
                    int by = copy.Thing.Owner; Vec at; Rot turn;
                    if (copy.Player != null)
                    {
                        Pose p;
                        if (!copy.Player.At(m.Time.At(c.Game, by), m.Time.Poses(by).Known, c.Game - m.Drew, out p)) continue;
                        at = new Vec(p.X, p.Y, p.Z); turn = new Rot(p.Qx, p.Qy, p.Qz, p.Qw);
                    }
                    else { var drawn = Between(copy.Before, copy.Body, (c.Game - c.Fixed) / Tests.Step); at = drawn.Named; turn = drawn.Turn; }
                    if (Things.Count < 50) copy.Shown.Add(c.Began, at, turn);
                    double x, y, z;
                    if (c.Began > Settled && copy.Thing.Truth.At(m.Time.At(c.Game, by), out x, out y, out z)) copy.Off.Add(at.Minus(new Vec((float)x, (float)y, (float)z)).Size());
                }
                m.Drew = c.Game;
            }
        }

        static Thing Part(ulong name, int owner, Scene scene) { return new Thing { Name = name, Owner = owner, Scene = scene, Handled = scene.Name == "carried" }; }
        static Thing Person(int owner, Scene scene) { return new Thing { Name = 1000000 + (ulong)owner, Owner = owner, Scene = scene, Person = true }; }
        static double Worst1(List<double> all) { var sorted = all.OrderBy(v => v).ToArray(); return sorted.Length == 0 ? double.MaxValue : sorted[(int)(0.99 * (sorted.Length - 1))]; }

        // The targets of docs/design/netcode-design.md.
        static void Meets(List<string> bad, string what, Copied seen, double behind)
        {
            var score = seen.Score; var knocked = seen.Thing.Scene.Name == "knocked";
            Line(what, score);
            if (score.Behind > behind) bad.Add(what + ": shown " + score.Behind.ToString("F0") + " ms late, should be " + behind.ToString("F0") + " at most");
            if (score.Still > 1 && !knocked) bad.Add(what + ": it stands still");
            if (score.Back > (knocked ? 3 : 0.5)) bad.Add(what + ": it goes back");
            if (score.Speed > 0.1) bad.Add(what + ": its speed is off by " + score.Speed.ToString("F2"));
            if (!knocked && score.Speed99 > 0.4) bad.Add(what + ": its speed is off by " + score.Speed99.ToString("F2") + " in the worst 1%");
            if (score.Off99 > (knocked ? 125 : 30)) bad.Add(what + ": off its path by " + score.Off99.ToString("F0") + " mm in the worst 1%");   // of a knock only two moments are known, 40 ms apart
        }

        static Party Scenes(int owner, params string[] connections)
        {
            var things = sScenes.Select((s, i) => Part((ulong)i + 1, owner, s)).ToList();
            things.Add(Person(owner, sScenes[1]));
            return new Party(1, things, connections);
        }

        static void SharedByHost()
        {
            Console.WriteLine("     " + "".PadRight(28) + Score.Head);
            var bad = new List<string>();
            foreach (var way in new[] { new { Name = "as played", Text = AsPlayed, Behind = 135 }, new { Name = "far", Text = "Far", Behind = 200 }, new { Name = "wifi", Text = "ping=60 wobble=40 loss=3", Behind = 180 }, new { Name = "home", Text = "ping=1", Behind = 82 } })
            {
                var party = Scenes(0, way.Text).Run(68);
                foreach (var thing in party.Things) Meets(bad, (thing.Person ? "player" : thing.Scene.Name) + ", " + way.Name, party.Seen(1, thing), way.Behind);
                Check(party.Members[1].Time.Jumps == 0, way.Name + ": the playback jumped");
            }
            Check(bad.Count == 0, string.Join("; ", bad.ToArray()));
        }

        static void SharedByGuest()
        {
            var bad = new List<string>();
            // One delay for all: with somebody far away in the game, the host shows the near guest as late as the far one.
            foreach (var way in new[] { new { Name = "", Text = AsPlayed, Host = 135, Way = 28.5 }, new { Name = ", with a far one", Text = "Far", Host = 200, Way = 75.0 } })
            {
                var party = Scenes(1, AsPlayed, way.Text).Run(68);
                foreach (var thing in party.Things) { var what = thing.Person ? "player" : thing.Scene.Name; Meets(bad, what + ", at the host" + way.Name, party.Seen(0, thing), way.Host); Meets(bad, what + ", at a guest" + way.Name, party.Seen(2, thing), 28.5 + way.Way + 110); }
            }
            Check(bad.Count == 0, string.Join("; ", bad.ToArray()));
        }

        // The part moves exactly as its holder does. So whatever is between them on the screen is wrong.
        static void SharedTogether()
        {
            var bad = new List<string>();
            foreach (var way in new[] { AsPlayed, "Far", "ping=60 wobble=40 loss=3" })
            {
                Thing player = Person(1, sScenes[1]), load = Part(1, 1, sScenes[1]); load.With = player;
                var party = new Party(2, new[] { player, load }, way, way).Run(68);
                for (var by = 0; by <= 2; by += 2)
                {
                    Track a = party.Seen(by, player).Shown, b = party.Seen(by, load).Shown; var apart = new List<double>();
                    for (var i = 0; i < a.Times.Count; i++) { var k = b.Times.BinarySearch(a.Times[i]); if (k >= 0 && a.Times[i] > Settled) apart.Add(b.Places[k].Minus(a.Places[i]).Size()); }
                    var worst = Worst1(apart);
                    Console.WriteLine("     load against its holder, " + (by == 0 ? "at the host" : "at a guest") + ", " + way + ": worst 1% " + (worst * 1000).ToString("F0") + " mm");
                    if (worst > 0.02) bad.Add(way + ", seen by " + by + ": " + (worst * 1000).ToString("F0") + " mm");
                }
            }
            Check(bad.Count == 0, string.Join("; ", bad.ToArray()));
        }

        // Half a second in every ten. What coasts goes on, and is where it was before the pause once the news is back: the host's
        // whole ship stood still for that long, so it has to go back a little. It glides.
        static void SharedStutter()
        {
            var party = Scenes(0, "Stutter").Run(68); var coasting = party.Seen(1, party.Things[0]);
            double most = 0; var shown = coasting.Shown;
            for (var i = 1; i < shown.Times.Count; i++) if (shown.Times[i] > Settled) most = Math.Max(most, shown.Places[i].Minus(shown.Places[i - 1]).Size() / Math.Max(0.002, shown.Times[i] - shown.Times[i - 1]));
            Check(most < 5 + Course.FadeFastest + 0.5, "it went " + most.ToString("F1") + " m/s");
            Check(coasting.Follower.Puts <= 1, "it was put somewhere " + coasting.Follower.Puts + " times");   // once at the start
            Check(Worst1(coasting.Off) < 2.6, "off by " + Worst1(coasting.Off));
            Check(coasting.Off.OrderBy(v => v).ElementAt(coasting.Off.Count / 2) < 0.02, "half of the time it is off by more than 2 cm");
        }

        // For five seconds the clock of the guest who moves everything is wrong, and then it is right again.
        static void SharedClockJump()
        {
            foreach (var jump in new[] { 0.2, -0.2, 1.5, -1.5 })
            {
                var party = Scenes(1, AsPlayed, AsPlayed); var wrong = jump;
                party.Each = t => party.Members[1].Jump = t >= 20 && t < 25 ? wrong : 0;
                party.Run(45);
                foreach (var by in new[] { 0, 2 })
                    foreach (var thing in party.Things.Where(x => x.Scene.Name != "knocked"))
                    {
                        var seen = party.Seen(by, thing); var shown = seen.Shown; double most = 0, fastest = 0; var what = (thing.Person ? "player" : thing.Scene.Name) + ", " + jump + " s, seen by " + by + ": ";
                        for (var i = 1; i < shown.Times.Count; i++)
                        {
                            if (shown.Times[i] < Settled) continue;
                            var v = shown.Places[i].Minus(shown.Places[i - 1]).Size() / Math.Max(0.002, shown.Times[i] - shown.Times[i - 1]);
                            if (shown.Times[i] < 19.9) fastest = Math.Max(fastest, v); else most = Math.Max(most, v);
                        }
                        Check(most < fastest + Course.FadeFastest + 1, what + "it went " + most.ToString("F1") + " m/s");
                        Check(seen.Off[seen.Off.Count - 1] < 0.05, what + "in the end it is off by " + seen.Off[seen.Off.Count - 1]);
                    }
            }
        }

        static void SharedDrift()
        {
            var bad = new List<string>();
            foreach (var way in new[] { AsPlayed + " drift=200", "ping=150 wobble=10 loss=0.5 drift=100", "ping=57 wobble=6 loss=2 burst=3" })
            {
                var party = Scenes(0, way).Run(68);
                foreach (var thing in party.Things.Where(t => t.Scene.Name != "knocked")) Meets(bad, (thing.Person ? "player" : thing.Scene.Name) + ", " + way.Replace(AsPlayed, "played"), party.Seen(1, thing), 200);
            }
            // One way 20 ms longer than the other can't be seen from a ping. It shifts everything by half of that, evenly.
            var uneven = Scenes(0, "ping=100 uneven=20").Run(68);
            foreach (var thing in uneven.Things.Where(t => t.Scene.Name != "knocked")) Meets(bad, thing.Scene.Name + ", uneven", uneven.Seen(1, thing), 175);
            Check(bad.Count == 0, string.Join("; ", bad.ToArray()));
        }

        // As in the second after a reactor blows up: everything flies, and each is knocked about once in two seconds.
        static void SharedMany()
        {
            var random = new Random(6);
            var things = Enumerable.Range(0, 800).Select(i => { var next = 4 + random.NextDouble() * 2; var r = new Random(i); return new Thing { Name = (ulong)i + 1, Owner = 0, Scene = new Scene { Name = "flying",
                Begin = (b, t) => { b.X = r.NextDouble() * 15; b.Y = r.NextDouble() * 9; b.Z = r.NextDouble() * 28; b.Vx = r.NextDouble() * 4 - 2; b.Vz = r.NextDouble() * 4 - 2; b.Spin = new Vec(0, (float)r.NextDouble(), 0); },
                Push = (b, t) => { if (t < next) return; next = t + 1 + 2 * r.NextDouble(); b.Vx = r.NextDouble() * 4 - 2; b.Vy = r.NextDouble() * 4 - 2; b.Vz = r.NextDouble() * 4 - 2; } } }; }).ToArray();
            var party = new Party(3, things, AsPlayed).Run(20);
            var off = party.Members[1].Copies.Values.SelectMany(c => c.Off).OrderBy(v => v).ToArray();
            Console.WriteLine("     800 groups: half of them within " + (off[off.Length / 2] * 1000).ToString("F0") + " mm, 95% within " + (off[(int)(0.95 * off.Length)] * 1000).ToString("F0") + " mm, " + (party.Members[0].Bytes / 16.5 / 1000).ToString("F0") + " KB/s, " + party.Members[0].Teller.Left + " had to wait");
            Check(off[off.Length / 2] < 0.05, "half of them are off by more than " + off[off.Length / 2]); Check(off[(int)(0.95 * off.Length)] < 1, "one in twenty is off by more than " + off[(int)(0.95 * off.Length)]);
            Check(party.Members[0].Bytes / 16.5 < 90000, "too many bytes: " + party.Members[0].Bytes / 16.5);
        }
    }
}
