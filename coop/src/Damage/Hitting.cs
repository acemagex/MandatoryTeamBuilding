// Whoever shoots decides (docs\design\damage-and-death.md, sections 3 and 8): this PC looks whether its own player's cutter goes through another
// player as they stand on this screen, and claims it. The host says whether it counts and tells everyone, and the one who was hit takes the
// damage when their screen gets to that moment (Harm.cs). Every PC shows it at that moment: a hole, a lost limb, or a body cut in two
// (Wounds.cs). The rules without the game are in Core\HitClaims.cs, and what everybody has lost and what is open in Core\WoundBook.cs.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class Hitting
    {
        static Coop Coop => Coop.Instance;
        static Vec V(P3 p) => new Vec(p.X, p.Y, p.Z);
        static Vec V(Vector3 p) => new Vec(p.x, p.y, p.z);
        static P3 P(Vec v) => new P3(v.X, v.Y, v.Z);

        // For tests: what this player's cutter did, and a stinger's beam from one place to another in place of the real one.
        public static int Claimed, Counted, Unanswered;
        public static Func<KeyValuePair<Vector3, Vector3>?> TestStinger;

        // ---- How the others stand here

        // What a beam can go through, for each player. Made anew only when their suit is another one, as after a lost limb.
        sealed class Shape { public BodyLook Of; public LimpPlan Plan; }
        static readonly Shape[] sShapes = new Shape[Session.MaxPlayers];

        internal static LimpPlan PlanOf(int player, PlayerBody body)
        {
            var one = sShapes[player] ??= new Shape();
            if (one.Of != body.Look) { one.Plan = new LimpPlan(Coop.Kit.Body, body.Look.Is); one.Of = body.Look; }
            return one.Plan;
        }

        // One of these shapes in the world.
        static void Stands(PlayerBody body, LimpPlan plan, LimpHull hull, out P3 from, out P3 to)
        {
            var t = body.Bone(plan.Bone[hull.Limb]);
            from = BodyMeshes.P(t.TransformPoint(BodyMeshes.V(hull.From))); to = BodyMeshes.P(t.TransformPoint(BodyMeshes.V(hull.To)));
        }

        // As a bone sees it.
        static P3 Place(Transform bone, P3 at) => BodyMeshes.P(Quaternion.Inverse(bone.rotation) * (BodyMeshes.V(at) - bone.position));
        static P3 Along(Transform bone, P3 way) => BodyMeshes.P(Quaternion.Inverse(bone.rotation) * BodyMeshes.V(way)).Unit;

        // ---- The stinger: it heats a spot on somebody first, and then burns through it, once (Burns.cs)

        // On whom its beam is, and which spot of them (UnderAim.cs). False: it is off, or on nobody.
        static bool Aims(out Under on)
        {
            on = new Under(); if (TestStinger == null) return OwnCutter.StingerAims(out _, out _) && UnderAim.Stinger(out on);
            var test = TestStinger(); return test != null && UnderAim.First(Coop, test.Value.Key, test.Value.Value, out on);
        }

        static void Stinger(double now)
        {
            if (!Aims(out var on) || on.Dead != null) return;   // Players\Wounds.cs has the dead
            if (TestStinger == null) OwnCutter.Meets(on.Place);
            var spot = Coop.Burns.Living(on.Player, on.Body, on.Bone, on.At, Hurts(on.Player, now)); if (spot == null) return;   // a beam that is swept across somebody only warms them
            var way = on.Along(spot.Bone); var does = HitRules.Fits(HitTool.Stinger, HitDoes.Deadly, spot.Bone) ? HitDoes.Deadly : HitDoes.Hole;
            Claim(on.Player, HitTool.Stinger, does, spot.Bone, HitRules.Before(spot.At, way), way, now);
        }

        // Whether the host would let it count: nothing gets hot on somebody who can't be hurt. The host decides all the same.
        static bool Hurts(int player, double now) => (!Harm.FreePlay || Dials.Cutters.FreePlay.On) && Coop.SessionTime(now) - sBegan[player] >= HitRules.Safe;
        static readonly double[] sBegan = new double[Session.MaxPlayers];   // since when each of the others lives, by the session's clock, as they said it

        // ---- The splitsaw: one cut at a time, two beams that swing out from the tool

        sealed class Swing { public CutFlash Flash; public double Start; public float Done; public readonly HashSet<int> Hit = new HashSet<int>(); }   // Hit: of whom it has gone through which part
        static readonly List<Swing> sSwings = new List<Swing>();

        // This player has made a cut.
        public static void Swung(CutFlash flash) { if (Harm.On) sSwings.Add(new Swing { Flash = flash, Start = Session.Now }); }

        const int Trunk = 0, Parts = 8;   // the trunk with the head, and each limb as Bones.Limb counts it
        static int PartOf(LimpHull hull) => hull.Limb <= Limbs.Head ? Trunk : Bones.Limb(hull.Bone);

        struct Met { public LimpHull Hull; public float When; public P3 At, Normal; }

        static void Saw(double now)
        {
            if (sSwings.Count == 0) return;
            var muzzle = OwnCutter.Muzzle(true); var looks = OwnCutter.SawLooks(out _, out var walls);
            if (muzzle == null || looks == null) { sSwings.Clear(); return; }
            for (var i = sSwings.Count - 1; i >= 0; i--)
            {
                var swing = sSwings[i]; var part = Mathf.Clamp01((float)(now - swing.Start) / swing.Flash.Seconds);
                var two = Two(swing.Flash);
                foreach (var player in Coop.Visible())
                {
                    var body = swing.Hit.Contains(player * Parts + Trunk) ? null : Coop.FigureOf(player); if (body == null) continue;
                    // All that the whole cut will go through, if nobody moves until then: that is less than a second. Each limb comes off when the beam gets there, and the trunk ends it.
                    var met = Meets(body, PlanOf(player, body), two, looks.Range, muzzle.Value, walls); if (met.Count > 0) OwnCutter.Cuts();
                    foreach (var some in met.GroupBy(m => PartOf(m.Hull)).OrderBy(g => g.Min(m => m.When)))
                        if (some.Any(m => m.When > swing.Done - 0.001f && m.When <= part) && swing.Hit.Add(player * Parts + some.Key) && !Cut(player, body, some.Key, some.ToList(), now)) { swing.Hit.Add(player * Parts + Trunk); break; }
                }
                swing.Done = part; if (part >= 1) sSwings.RemoveAt(i);
            }
        }

        // The cut is where the line on the screen is, and not where the beam comes from.
        static Sweep[] Two(CutFlash cut) { var from = BodyMeshes.P(LynxCameraController.MainCameraTransform.position); return new[] { new Sweep(from, P(cut.FromA), P(cut.ToA)), new Sweep(from, P(cut.FromB), P(cut.ToB)) }; }

        // Whether this cut would go through that player, if they stay as they are: the reticle asks before it is made.
        public static bool Through(int player, CutFlash cut)
        {
            var body = Coop.FigureOf(player); var muzzle = OwnCutter.Muzzle(true); var looks = OwnCutter.SawLooks(out _, out var walls);
            return body != null && muzzle != null && looks != null && Meets(body, PlanOf(player, body), Two(cut), looks.Range, muzzle.Value, walls).Count > 0;
        }

        static List<Met> Meets(PlayerBody body, LimpPlan plan, Sweep[] two, float range, Vector3 muzzle, int walls)
        {
            var all = new List<Met>();
            foreach (var hull in plan.Lines)
            {
                Stands(body, plan, hull, out var a, out var b);
                foreach (var sweep in two)
                    if (sweep.Through(a, b, hull.Radius, range, out var when, out var at) && !Physics.Linecast(muzzle, BodyMeshes.V(at), walls, QueryTriggerInteraction.Ignore))
                        all.Add(new Met { Hull = hull, When = when, At = at, Normal = sweep.Normal });
            }
            return all;
        }

        // Through the trunk or the head it is deadly. A limb comes off where the beam got nearest to the body, and when that is too near, it is deadly as well. False then.
        static bool Cut(int player, PlayerBody body, int part, List<Met> met, double now)
        {
            var hit = part == Trunk ? met.OrderBy(m => m.When).First() : met.OrderBy(m => m.Hull.Bone).First();
            var bone = Bones.Worked(hit.Hull.Bone); var t = body.Bone(bone); P3 at = Place(t, hit.At), normal = Along(t, hit.Normal);
            var limb = bone; var plane = normal;
            if (part != Trunk && Wound.Across(Coop.Kit.Body, body.Look.Shape, ref limb, at, ref plane, out var away)) { Claim(player, HitTool.Splitsaw, HitDoes.Limb, limb, plane * away, plane, now); return true; }
            Claim(player, HitTool.Splitsaw, HitDoes.Deadly, bone, at, normal, now); return false;
        }

        // ---- The claim, and what the host says to it

        static readonly HitsShown sShown = new HitsShown();

        static void Claim(int victim, HitTool tool, HitDoes does, int bone, P3 at, P3 way, double now)
        {
            var claim = new HitClaim { Visit = Coop.Visit, Number = sShown.Claim(now), Victim = (byte)victim, Tool = tool, Does = does, Bone = (byte)bone, At = V(at), Way = V(way), When = Coop.SessionTime(now) };
            Claimed++;
            Coop.Log.LogInfo("Hit: this player's " + Name(tool) + " goes through " + Coop.NameOf(victim) + ", " + Bones.Names[bone] + ", number " + claim.Number);
            if (Coop.Session.IsHost) Judge(Coop.Session.Me, claim); else Coop.Session.Send(Msg.HitClaim, claim.ToBytes());
        }

        static string Name(HitTool tool) => tool == HitTool.Stinger ? "stinger" : tool == HitTool.Splitsaw ? "splitsaw" : "blast";

        // The host's part.
        static readonly HitJudge sJudge = new HitJudge(true);
        static readonly System.Random sSeeds = new System.Random();
        static readonly CutterSeen sSeen = new CutterSeen();

        // Another player's position has come in, and nothing is drawn of it yet.
        public static void Holds(int player, Pose pose) { sSeen.Shows(player, pose.Tool, pose.Time); }

        public static void Judge(int from, HitClaim claim)
        {
            if (Coop.Level == null || claim.Visit != Coop.Visit) return;
            var now = Session.Now; var armed = from == Coop.Session.Me || sSeen.Had(from, claim.When);
            var why = sJudge.Judge(from, claim, Dials.Cutters.Allowed.On && (!Harm.FreePlay || Dials.Cutters.FreePlay.On), armed, (byte)Mathf.RoundToInt(Wounds.HoleSize * 2000), sSeeds.Next(), Coop.SessionTime(now), out var news);
            if (why != Refusal.None) { Coop.Log.LogInfo("Hit: the " + Name(claim.Tool) + " of player " + from + " on player " + claim.Victim + " doesn't count: " + why); return; }
            Coop.Session.Send(Msg.Wound, news.ToBytes());
            Take(news);
        }

        // ---- On every PC: this hit counts, or somebody has died

        // What each player has lost, and what is still to come: with when it came, as others are seen a little late. News is a wound, Death what their own PC says.
        static readonly WoundBook sBook = new WoundBook();
        struct Next { public double Came; public int Player; public WoundNews News; public Killed Death; public LimbBack Back; }
        static readonly Queue<Next> sComing = new Queue<Next>();
        static readonly object sMyself = new object();   // for the book: this player's wounds are shown once, whether they see a body of their own or not
        public static int Shown;                         // for tests

        static void Take(WoundNews news)
        {
            sJudge.Heard(news.Number);
            if (news.By == Coop.Session.Me && !news.Old && sShown.Answered(news.Claim)) Counted++;
            if (news.Old && news.Closed && news.Victim == Coop.Session.Me) return;
            sComing.Enqueue(new Next { Came = Session.Now, Player = news.Victim, News = news });
        }

        // The one who was hit, and whoever watches, see the shooter a little late, and so the hit comes when their beam gets there.
        const double Longest = 0.5;
        static bool Arrived(Next next)
        {
            if (next.Back != null) return true;   // it only waits for its turn, after the wounds that came before it
            if (next.Death != null) return Coop.ShownOf(next.Player) >= next.Death.When;
            return next.News.Old || next.News.By == Killed.Nobody || next.News.By == Coop.Session.Me || Coop.ShownOf(next.News.By) >= next.News.When;   // one's own beam is seen at once
        }

        static void Coming(double now)
        {
            while (sComing.Count > 0 && (Arrived(sComing.Peek()) || now - sComing.Peek().Came > Longest)) Come(sComing.Dequeue());
            for (var id = 0; id < Session.MaxPlayers; id++)
                foreach (var wound in sBook.ToShow(id, id == Coop.Session.Me ? sMyself : Coop.FigureOf(id))) Show(wound);
        }

        static void Come(Next next)
        {
            if (next.Back != null) { Grows(next.Back); return; }
            if (next.Death != null) { if (next.Death.Visit == Coop.Visit && sBook.Dies(next.Player, next.Death.Life, 0)) Falls(next.Player, next.Death.Cause, -1, new Vec(), new Vec()); return; }
            var news = next.News; if (news.Visit != Coop.Visit) return; bool mine = news.Victim == Coop.Session.Me, deadly = news.Does == HitDoes.Deadly;
            if (mine)
            {
                if (Down) { if (deadly) sDownBy = Math.Max(sDownBy, news.Number); return; }   // whoever lies there dead only has that to come
                if (deadly && sAlive != null && sAlive.Life == news.Life && news.Number <= sAlive.Not) return;   // said again by the host, and answered already
                if (!Harm.Hit(news)) { if (deadly) Refuses(news); return; }
            }
            if (!sBook.Add(news) || !deadly || !sBook.Dies(news.Victim, news.Life, news.Number)) return;
            if (mine) { sDownBy = news.Number; sUp = 0; }
            Falls(news.Victim, news.Cause, news.Bone, news.At, news.Way);
        }

        // This player lies there dead, by a hit that counts, and the game's own death is still to come, after a moment. It comes in the pause menu as well: the game only keeps its death screen until they are
        // back. When it doesn't let them die after all, as when it keeps them safe, they get up and say so. The others wait for that word, however long it takes: this PC may just hang.
        const float Comes = 3;           // seconds. Not of the clock, as switching windows can stop a PC for seconds
        static int sDownBy; static float sUp;   // the number of that hit
        public static bool Down => sDownBy > 0;

        static void Rise()
        {
            if (!Down || !Injury.Living()) return;
            sUp += Mathf.Min(Time.deltaTime, 0.1f); if (sUp > Comes) Up();
        }

        static void Up()
        {
            if (!Down) return; var by = sDownBy; sDownBy = 0;
            Coop.Log.LogWarning("Hit: this player was shown dead, but no death came of it. They get up again");
            if (Coop.Wounds != null) Coop.Wounds.TakeBack(Coop.MyNumber);
            if (Coop.Session != null && Harm.Here && sAlive != null) Answers(by);
        }

        // The host counts a hit that can't do anything to this player now. Everybody else shows them dead, so they have to hear that it isn't so.
        static void Refuses(WoundNews news)
        {
            if (sAlive == null || news.Life != sAlive.Life || news.Life != Noticing.Past.Life || ShortDeath.Now || !Injury.Living()) return;   // that life is over: its death says enough
            Coop.Log.LogInfo("Hit: wound " + news.Number + " doesn't kill this player, as nothing can hurt them now"); Answers(news.Number);
        }

        static void Answers(int hit) { sAlive.Not = Math.Max(sAlive.Not, hit); sBook.Rises(Coop.Session.Me, sAlive.Life, sAlive.Not); Say(); }

        // For whoever has the bodies (Ship\SharedBodies.cs).
        public static bool Dead(int player) => sBook.Dead(player);

        static void Falls(int player, HurtCause cause, int bone, Vec at, Vec way) { Shown++; Look("the death of player " + player, wounds => wounds.Dies(player, cause, bone, P(at), P(way))); }

        static void Show(WoundBook.Showing one)
        {
            var wound = one.News; Shown++;
            Look("wound " + wound.Number + " of player " + wound.Victim, wounds =>
            {
                P3 at = P(wound.At), way = P(wound.Way);
                if (wound.Does == HitDoes.Hole) wounds.Hole(wound.Victim, wound.Number, wound.Bone, at, way, one.Again);
                else wounds.Limb(wound.Victim, wound.Number, wound.Bone, way, P3.Dot(at, way), Coop.SpeedOf(wound.Victim), one.Again, wound.Cause == HurtCause.LimbOff);
                if (sBook.IsClosed(wound)) wounds.Patched(wound.Victim, wound.Number);
            });
        }

        // A wound that can't be drawn still counts: without this an error in the looks would turn off all of Harm, and with it who pays for a clone.
        static void Look(string what, Action<Wounds> draw)
        {
            if (Coop.Wounds == null) return;
            try { draw(Coop.Wounds); } catch (Exception e) { Coop.Log.LogWarning("Hit: " + what + " isn't shown as it should be: " + e); }
        }

        // A patch kit has closed all wounds of this player up to that one. Or a med kit has stopped their stumps from bleeding, and closed none.
        public static void Kit(int last, bool stops = false)
        {
            if (Coop.Session == null) return;
            var said = new Patched { Visit = Coop.Visit, Life = Noticing.Past.Life, Last = last, Stops = stops };
            Coop.Session.Send(Msg.Patched, said.ToBytes());
            Closed(Coop.Session.Me, said);
        }
        public static event Action<int, int> Stopped = (player, number) => { };   // for whoever draws the blood: the stumps up to that wound bleed no more
        static void Closed(int player, Patched patched)
        {
            if (patched.Stops) { if (sBook.IsNow(player, patched.Life)) Look("the med kit of player " + player, wounds => Stopped(player, patched.Last)); return; }
            if (Coop.Session.IsHost) sJudge.Patched(player, patched);
            sBook.Patched(player, patched.Life, patched.Last);
            Look("the kit of player " + player, wounds => wounds.Patched(player, patched.Last));
        }

        // ---- A new limb from the kiosk (LimbShop.cs)

        // This player buys one for themselves. The host's answer goes to everybody, or there is none.
        public static void Buys(int limb)
        {
            var ask = new LimbAsk { Visit = Coop.Visit, Life = Noticing.Past.Life, Limb = (byte)limb };
            if (Coop.Session.IsHost) Sells(Coop.Session.Me, ask); else Coop.Session.Send(Msg.LimbAsk, ask.ToBytes());
        }

        static void Sells(int to, LimbAsk ask)
        {
            if (Coop.Level == null || ask.Visit != Coop.Visit || Harm.FreePlay) return;
            var why = sJudge.Sells(to, ask, Mathf.RoundToInt(Dials.Wounds.NewLimb), out var back);
            if (why != Refusal.None)
            {
                Coop.Log.LogInfo("Hit: no new limb " + ask.Limb + " for player " + to + ": " + why + (back == null ? "" : ". They have bought it already and are told so again"));
                if (back != null) Coop.Session.SendTo(to, Msg.LimbBack, back.ToBytes());
                return;
            }
            Coop.Session.Send(Msg.LimbBack, back.ToBytes());
            sComing.Enqueue(new Next { Came = Session.Now, Player = to, Back = back });
        }

        // Whoever is shown here gets all other wounds once more in this same frame (Coming).
        static void Grows(LimbBack back)
        {
            if (back.Visit != Coop.Visit) return;
            LimbShop.Sells(back);
            var gone = sBook.NewLimb(back); if (gone.Length > 0) Look("the new limb of player " + back.Player, wounds => wounds.NewLimb(back.Player, gone));
        }

        // ---- Who lives, for the host

        static Alive sAlive;                    // what this PC said last about its own player
        static double sSince;                   // since when they live, in this ship, by this PC's own clock: the session's can become another one's
        static readonly HashSet<int> sThere = new HashSet<int>(); static double sLook;

        static void Lives(double now)
        {
            int[] there = null;
            if (now >= sLook)
            {
                sLook = now + 0.5; there = Coop.InShip(4).Select(o => o.Key).ToArray();
                if (Coop.Session.IsHost) for (var id = 0; id < Session.MaxPlayers; id++) sJudge.Here(id, id == Coop.Session.Me || there.Contains(id));   // also while the host's own player is dead
            }
            if (sAlive == null || sAlive.Visit != Coop.Visit || sAlive.Life != Noticing.Past.Life)
            {
                if (!Injury.Living()) return;   // the number goes up with the death, and the life begins later
                sAlive = new Alive { Visit = Coop.Visit, Life = Noticing.Past.Life }; sSince = now;
                sBook.Lives(Coop.Session.Me, sAlive.Life);
                Say();
            }
            else if (Coop.Session.IsHost && !sJudge.Knows(Coop.Session.Me, sAlive.Life) && !Down && !Coop.Dead.Watching) Say();   // a guest until now. Alone, nobody comes to whom it would be said, and the kiosk sells only to those who live
            if (there == null) return;
            if (there.Any(id => !sThere.Contains(id)))
            {
                if (!Down && !Coop.Dead.Watching) Say();   // whoever comes may be the host, back with a new game. From somebody who lies there dead it would mean that they have got up
                if (Coop.Session.IsHost) foreach (var sold in sJudge.Sales()) Coop.Session.Send(Msg.LimbBack, sold.ToBytes());   // before the wounds, as one of these can be deadly, and nobody sells to the dead
                if (Coop.Session.IsHost) foreach (var old in sJudge.Old()) Coop.Session.Send(Msg.Wound, old.ToBytes());   // the others know them, and take each only once
            }
            sThere.Clear(); sThere.UnionWith(there);
        }

        public static double SafeLeft => sAlive == null ? HitRules.Safe : Math.Max(0, sSince + HitRules.Safe - Session.Now);   // for tests: seconds

        static void Say()
        {
            sAlive.Since = Coop.SessionTime(sSince);
            Coop.Session.Send(Msg.Alive, sAlive.ToBytes());
            if (Coop.Session.IsHost) sJudge.Lives(Coop.Session.Me, sAlive.Life, sAlive.Since, sAlive.Not);
        }

        public static void Died(int player, Killed killed)
        {
            if (Coop.Session == null) return;
            if (Coop.Session.IsHost) sJudge.Died(player, killed.Life, killed.When);
            if (Math.Abs(Coop.SessionTime(Session.Now) - killed.When) < 10) sComing.Enqueue(new Next { Came = Session.Now, Player = player, Death = killed });   // an old one is said again to whoever comes
        }

        public static void Died(Hurt hurt)
        {
            if (!hurt.Deadly) return;
            sDownBy = 0; OwnWounds.NewLife();
            if (Coop.Session == null) return;
            if (Coop.Session.IsHost) sJudge.Died(Coop.Session.Me, hurt.Life, Coop.SessionTime(hurt.When));
            if (sBook.Dies(Coop.Session.Me, hurt.Life, 0)) Falls(Coop.Session.Me, hurt.Cause, -1, new Vec(), new Vec());
        }

        // ---- What the feature calls

        public static void Receive(Inbox on, Func<int, bool> knows)
        {
            on.Receive(Messages.HitClaim, (frame, claim) => { if (knows(frame.From) && Coop.Session.IsHost) Judge(frame.From, claim); });
            on.Receive(Messages.Wound, (frame, news) => { if (news.Visit == Coop.Visit) Take(news); });
            on.Receive(Messages.Alive, (frame, alive) =>
            {
                if (!knows(frame.From)) return;
                sBegan[frame.From] = alive.Since;
                if (Coop.Session.IsHost) sJudge.Lives(frame.From, alive.Life, alive.Since, alive.Not);
                bool anew = sBook.Lives(frame.From, alive.Life), up = !anew && sBook.Rises(frame.From, alive.Life, alive.Not); if (Coop.Wounds == null) return;
                if (anew) Coop.Wounds.NewLife(frame.From); else if (up) Coop.Wounds.TakeBack(frame.From);
            });
            on.Receive(Messages.LimbAsk, (frame, ask) => { if (knows(frame.From) && Coop.Session.IsHost) Sells(frame.From, ask); });
            on.Receive(Messages.LimbBack, (frame, back) => { if (back.Visit != Coop.Visit) return; sJudge.Heard(back.Last); sComing.Enqueue(new Next { Came = Session.Now, Player = back.Player, Back = back }); });
            on.Receive(Messages.Patched, (frame, patched) => { if (knows(frame.From) && patched.Visit == Coop.Visit) Closed(frame.From, patched); });
        }

        // This player's own number can be another one in the next session, and their wounds go with them.
        static int sMe = -1;
        static void Number() { if (!Coop.Numbered || Coop.Session.Me == sMe) return; if (sMe >= 0) sBook.Moves(sMe, Coop.Session.Me); sMe = Coop.Session.Me; }

        public static void Joined(int player, bool another) { Number(); sJudge.Back(player); sThere.Remove(player); if (another) { sJudge.Gone(player); sBook.Forget(player); if (Coop.Wounds != null) Coop.Wounds.NewLife(player); sSeen.Gone(player); } }

        public static void Update()
        {
            if (Coop.Session == null || !Harm.Here) { sSwings.Clear(); sComing.Clear(); Up(); return; }
            var now = Session.Now;
            if (sVisit != Coop.Visit) Ship();
            Number(); Lives(now);
            if (Harm.On) { Stinger(now); Saw(now); } else sSwings.Clear();
            Coming(now); Rise();
            foreach (var number in sShown.Undo(now)) { Unanswered++; Coop.Log.LogInfo("Hit: number " + number + " doesn't count, as the host said nothing"); }
        }

        // Another ship, or the next shift on this one: everybody has all their limbs again.
        static int sVisit;
        static void Ship()
        {
            sVisit = Coop.Visit; sJudge.Whole(); sBook.Clear(); sDownBy = 0; OwnWounds.NewLife();
            if (Coop.Wounds != null) for (var id = 0; id < Session.MaxPlayers; id++) Coop.Wounds.NewLife(id);
        }

        // At the start of the game, and when this is off. Not for each ship: a guest can say Alive while the host still loads, and says it only once.
        public static void Clear()
        {
            // Whoever lies dead here would stay out of sight, as nobody listens any more for their next life. This player's own wounds are let go in OwnWounds.
            if (Coop != null && Coop.Wounds != null) { foreach (var id in sBook.Players) if (id != Coop.MyNumber) Coop.Wounds.NewLife(id); if (Down) Coop.Wounds.TakeBack(Coop.MyNumber); }
            sDownBy = 0; sJudge.Clear(); sSwings.Clear(); sComing.Clear(); sThere.Clear(); sBook.Clear(); sAlive = null; sLook = 0; sVisit = 0;
            Array.Clear(sShapes, 0, sShapes.Length); Array.Clear(sBegan, 0, sBegan.Length);
        }
    }
}
