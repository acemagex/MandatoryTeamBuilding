// How parts move: what this PC tells the others about those it moves, and how the bodies here go along with what others move.
//
// 25 times a second everyone tells what has become different from what the others would guess (Telling), and says nothing about
// the rest. What comes in makes a path for each thing (Course), and in every physics step a body gets the speed that brings it
// to where its path is at the moment that is shown (Follower, Timeline). docs/design/netcode/n2-timeline.md has the reasons.
//
// Which groups there are, who has one, and what is to be mended when two PCs have different groups is the rest of the ship's.
// That uses only what is public here, and this uses only what IShip has.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;
using static ShipCoop.Vectors;
using Group = ShipCoop.Sharing.Group;

namespace ShipCoop
{
    public sealed class Movement
    {
        // What it needs from the rest of the ship, which is Sharing.
        public interface IShip
        {
            int Visit { get; }
            int Me { get; }                                // this PC's player. 0 hosts
            bool Follows { get; }                          // joining player: the host decides
            int Made { get; }                              // joining: the last change to the ship that is finished here
            Dictionary<Rigidbody, Group>.ValueCollection Groups { get; }
            Group GroupOf(ulong part);                     // null: it is in none
            bool Shaking(Group group);                     // hosting: it may be coming apart, so nothing said about it would be right
            void Told();                                   // hosting: all others were told about just now
            void Eyes(List<Vec> into);                     // hosting: where the others are, as this PC shows them
            bool Mine(Group group);                        // this PC moves it because of what this player does: in their hands, on their ropes or, joining, just thrown. Hosting: also what several players pull at
            ulong Others(Group group);                     // hosting: a guest moves it, and names it after this part. 0: nobody does
            int Turn(ulong group);                         // Move.Turn, for a group of this name
            ushort Took { get; }                           // Travel.Took
            void HasTaken(int player, ushort number);      // hosting: a guest's
            bool HangsOn(Rigidbody body);                  // this player does, right now
            bool Accept(int player, Move move, double time);   // hosting: whether this guest may move it
            bool Counts(int player, Move move);            // joining: whether that is whose PC moves it by now
            void Send(Msg type, byte[] body, bool loose);  // to the host, or to everyone. loose: it may get lost
            void SendExcept(int player, Msg type, byte[] body, bool loose);   // hosting: to everyone but the one it came from
            void Dead(List<Someone> into);                 // puts in the pieces of the dead
            string Grips(Group group, ulong named);        // who has it and how, for the log. named: what the PC that moves it calls it
            void Say(string text);                         // into the log
        }

        // Something that another PC moves, by the part it is named after there, and what was said about it last.
        public sealed class Path
        {
            public readonly ulong Name;
            public Move Move;                              // Parts 0: nothing was said yet, or it isn't a group of its own any more
            public double At;                              // when it was so, in session time
            public bool Said { get { return Move.Parts > 0; } }
            public bool Asked { get { return (Move.Flags & Travel.Asked) != 0; } }   // no group of its own there: only an answer to where this part is

            internal readonly Follower Follower = new Follower();
            internal Move Later; internal double LaterAt;  // about pieces that aren't made here yet. Parts 0 and no part: nothing
            internal bool Waits;
            internal Group Group; internal Rigidbody Body; internal Transform Part;   // what goes along it here, or null
            internal bool Steered, Rested, Astray, Met;    // its body is set up for that; it lies where it should, and sleeps; the log knows that it is far off; it is stuck, and somebody is near its way
            internal int Place = -1, Round;                // in the list of those that have a body
            internal Path(ulong name) { Name = name; }
        }

        // What the others know of a group that this PC may move.
        sealed class Known
        {
            public readonly Telling Telling = new Telling();
            public int Turn = Untold;                      // as it was last told
            public bool Mine;                              // it was, when this PC last looked
            public Stance Own;                             // and how it was then
            public int Parts, Round; public float Reach;   // metres from its middle to its furthest corner
        }

        sealed class Question { public float Until; public readonly Known Known = new Known(); }

        const int Untold = -1;
        const float NextTo = 1, Gentle = 1, Usual = 10;    // metres; the speed at which physics pushes a followed body, and any other, out of what it is in
        const float Asking = 3;                            // seconds that one question about a part counts
        readonly List<Someone> mSomeone = new List<Someone>(); bool mKnowsWho;   // in this physics step, and only once a stuck part asks
        const double Far = 1; const int Lines = 3;         // metres; how many of the parts that are held up get a line in the log in each half minute. One of them is kept for what is this far off

        readonly IShip mShip;
        readonly Dictionary<ulong, Path> mPaths = new Dictionary<ulong, Path>();
        readonly List<Path> mGoing = new List<Path>();     // those that have a body here
        readonly Dictionary<ulong, Known> mKnown = new Dictionary<ulong, Known>();
        readonly Dictionary<ulong, Question> mQuestions = new Dictionary<ulong, Question>();   // hosting: parts that a guest wants to know the place of
        readonly HashSet<ulong> mGone = new HashSet<ulong>();   // names that no group here has any more, and the others don't know it yet
        readonly News mNews = new News();
        readonly Teller mTeller = new Teller();
        readonly List<Move> mPassing = new List<Move>();
        readonly Action<Travel, bool> mSay;
        int mRound, mEmpty;

        public Movement(IShip ship)
        {
            mShip = ship;
            mSay = (said, certain) => { MovesOut += said.Groups.Length; if (certain) Certain += said.Groups.Length; mShip.Send(Msg.Moves, said.ToBytes(), !certain); };
        }

        // Session time by the game's own: now, or in FixedUpdate that of the physics step.
        public static double Moment { get { return Coop.Frames.At(Time.timeAsDouble); } }
        internal static double Stamp { get { return Coop.Frames.At(Time.fixedTimeAsDouble); } }   // of where the bodies are, in Update

        // For the log.
        public readonly Spread Lateness = new Spread(0.002, 500), Missing = new Spread(0.001, 1000);   // seconds on the way; metres that a followed body was from where it should be, at each physics step
        public readonly Dictionary<ulong, int> Jumped = new Dictionary<ulong, int>();
        public int Behind;                                 // told about a group that had changed meanwhile
        public int MovesIn, MovesOut, Certain, Jumps, Kept;     // the last two: put in place; told before their cut was made
        int mSteers, mRests, mGhosts, mKnocks, mMostMoving, mLines;

        // Every half minute, and then it starts counting again.
        public string Report()
        {
            var off = Missing; var times = Coop.Times; int lost = 0, late = 0;
            for (var i = 0; i < Session.MaxPlayers; i++) { lost += times.Moves(i).Lost; late += times.Moves(i).Overtaken; }
            var text = "Movement: shown " + (times.Delay * 1000).ToString("F0") + " ms late" + Alone() + ". " + Lateness.Count + " messages, on their way for " + Lateness.Ms() + ", " + lost + " lost, " + late + " overtaken. " +
                mSteers + " steps steered and " + mRests + " at rest, " + (off.Under(0.5) * 1000).ToString("F0") + "/" + (off.Under(0.95) * 1000).ToString("F0") + "/" + (off.Under(0.99) * 1000).ToString("F0") + " mm off, " +
                mKnocks + " knocked, " + mGhosts + " went through something, " + Jumps + " put in place so far. " + Kept + " told before their cut was made. " +
                Behind + " behind a cut. At most " + mMostMoving + " groups moving, " + MovesOut + " told, " + mTeller.Left + " had to wait";
            Lateness.Clear(); Missing.Clear(); mSteers = mRests = mGhosts = mKnocks = mMostMoving = mLines = Kept = mTeller.Left = 0;
            return text;
        }

        static string Alone()
        {
            var text = "";
            for (var i = 0; i < Session.MaxPlayers; i++) if (Coop.Times.Alone(i)) text += (text == "" ? ", but player " : " and ") + i;
            return text == "" ? "" : text + " later than that";
        }

        // ---- Groups come and go

        Path PathOf(ulong name) { Path path; if (!mPaths.TryGetValue(name, out path)) mPaths[name] = path = new Path(name); return path; }

        // What another PC said about the group that it names after this part. Null when it names that after another one, or said nothing yet.
        public Path About(ulong part) { Path path; return mPaths.TryGetValue(part, out path) && path.Said && !path.Asked ? path : null; }

        // The groups have been looked for again. before: the group that each part was in until now.
        public void Regrouped(Dictionary<ulong, Group> before)
        {
            mRound++;
            var count = 0;
            foreach (var group in mShip.Groups)
            {
                count++;
                Known known;
                if (!mKnown.TryGetValue(group.Name, out known)) mKnown[group.Name] = known = new Known();
                known.Round = mRound;
                if (known.Parts != group.Parts.Count) { known.Parts = group.Parts.Count; known.Reach = Reach(group); }
                group.Reach = known.Reach;
                SetGoal(group);
                if (mShip.Follows) GoesOn(group, before);
            }
            for (var i = mGoing.Count - 1; i >= 0; i--) if (mGoing[i].Round != mRound) Leave(mGoing[i]);
            if (mGone.Count > 0) mGone.RemoveWhere(name => { Known known; return mKnown.TryGetValue(name, out known) && known.Round == mRound; });
            if (mKnown.Count > count)
                foreach (var name in mKnown.Where(k => k.Value.Round != mRound).Select(k => k.Key).ToArray())
                {
                    // Part of another group now. The others would go on taking it for one of its own.
                    if (mShip.Follows ? mKnown[name].Mine : Cutting.Find(name) != null) mGone.Add(name);
                    mKnown.Remove(name);
                }
            foreach (var path in mPaths.Values.Where(p => p.Group == null && !p.Waits && Cutting.Find(p.Name) == null).ToArray()) mPaths.Remove(path.Name);
        }

        static float Reach(Group group)
        {
            var middle = group.Body.worldCenterOfMass; float far = 0;
            foreach (var name in group.Parts) { var part = Cutting.Find(name); var box = part == null ? null : Sharing.Box(part); if (box != null) far = Mathf.Max(far, Vector3.Distance(middle, box.Value.center) + box.Value.extents.magnitude); }
            return far;
        }

        // Which path this group goes along, if another PC moves it: that of its own name, or where some of its parts are in other
        // groups there, that of the biggest one.
        public void SetGoal(Group group)
        {
            Path best = null;
            if (mShip.Follows)
                foreach (var name in group.Parts)
                {
                    Path path;
                    if (!mPaths.TryGetValue(name, out path) || !path.Said || (path.Asked && name != group.Name)) continue;
                    if (best == null || path.Move.Parts > best.Move.Parts || (path.Move.Parts == best.Move.Parts && path.At > best.At)) best = path;
                }
            else { var name = mShip.Others(group); if (name != 0) best = PathOf(name); }
            group.Goal = best != null && best.Said ? best : null;
            if (best == null && mShip.Follows) best = PathOf(group.Name);   // a piece that nobody has said anything about yet
            if (best != null) Goes(best, group); else if (group.Path != null) Leave(group.Path);
        }

        void Goes(Path path, Group group)
        {
            if (group.Path != null && group.Path != path) Leave(group.Path);
            if (!ReferenceEquals(path.Body, group.Body)) { LetGo(path); path.Body = group.Body; }
            if (path.Group != null && path.Group != group && path.Group.Path == path) path.Group.Path = null;
            var part = path.Name == group.Name ? group.Anchor : Cutting.Find(path.Name);
            path.Part = part == null ? null : part.transform;
            path.Group = group; group.Path = path; path.Round = mRound; path.Rested = false;
            if (path.Place < 0) { path.Place = mGoing.Count; mGoing.Add(path); }
        }

        void Leave(Path path)
        {
            LetGo(path);
            if (path.Group != null && path.Group.Path == path) path.Group.Path = null;
            path.Group = null; path.Body = null; path.Part = null;
            if (path.Place < 0) return;
            var last = mGoing[mGoing.Count - 1];
            mGoing[path.Place] = last; last.Place = path.Place;
            mGoing.RemoveAt(mGoing.Count - 1);
            path.Place = -1;
        }

        // Its body goes its own way again.
        static void LetGo(Path path)
        {
            path.Follower.Stop(); path.Rested = false;
            if (!path.Steered) return;
            path.Steered = false;
            if (path.Body == null) return;
            path.Body.maxDepenetrationVelocity = Usual;
            if (!path.Body.detectCollisions) path.Body.detectCollisions = true;
        }

        // Joining: a new piece goes on as the whole did, until there is news about it, some 0.1 s later. The game gives it a speed of
        // its own (HierarchyParent: the sum over its parts, of which only the cut ones have any, divided by all of them), and that is wrong.
        void GoesOn(Group group, Dictionary<ulong, Group> before)
        {
            Group from = null; var path = group.Path;
            if (path == null || path.Name != group.Name || group.Anchor == null || group.Body.isKinematic || mShip.Mine(group)) return;
            foreach (var name in group.Parts) if (before.TryGetValue(name, out from)) break;   // of a part that was just cut, its pieces are in there too
            if (from == null || from.Name == group.Name) return;   // it was a group before
            Stance whole; Known known; Path wholes;
            if (!mPaths.TryGetValue(from.Goal == null ? from.Name : from.Goal.Name, out wholes) || !wholes.Follower.Course.Last(out whole))
            {
                // It was in this player's own hands, and this is the half that isn't any more.
                if (!mKnown.TryGetValue(from.Name, out known) || !known.Mine) return;
                whole = known.Own; whole.By = 0; whole.Coasts = true; whole.Time = Coop.Times.At(Time.fixedTimeAsDouble, 0);
            }
            Vector3 at; Quaternion turn;
            var now = Read(group.Body, group.Anchor.transform, out at, out turn);
            path.Follower.Course.Before(whole.Piece(now.At, now.Turn, now.Middle));
        }

        // The part isn't on its own any more, so what was said about it says nothing now.
        public void Forget(ulong name)
        {
            Path path;
            if (!mPaths.TryGetValue(name, out path)) return;
            path.Move = new Move(); path.Waits = false;
            path.Follower.Course.Clear(); LetGo(path);
            if (path.Group != null) SetGoal(path.Group);
        }

        // Joining: it isn't asked any more where this part is.
        public void Answered(ulong name) { Path path; if (mPaths.TryGetValue(name, out path) && path.Asked) Forget(name); }

        // ---- What comes in

        // from: whose message it is. On a joining player's PC that is the host, and said.By tells whose groups they are.
        public void Hear(Travel said, Frame frame)
        {
            if (said.Visit != mShip.Visit) return;
            var by = mShip.Follows ? said.By : frame.From;
            if (by == mShip.Me) return;
            MovesIn += said.Groups.Length;
            var source = Coop.Times.Moves(by);
            if (frame.Loose)
            {
                var arrived = Coop.Instance.SessionTime(frame.At);
                Lateness.Add(arrived - said.Time);
                var news = source.Heard(said.Number, said.Time, said.Nth, said.Whole, arrived);
                if (news == Source.News.Old) return;
                if (!mShip.Follows) mShip.HasTaken(by, said.Took);
                if (news == Source.News.Again)
                {
                    mNews.Clear();
                    foreach (var path in mPaths.Values) { var course = path.Follower.Course; if (course.Count > 0 && course.Newest.By == by) course.Again(said.Time); }
                }
            }
            mPassing.Clear();
            foreach (var move in said.Groups)
            {
                if (!mNews.Newest(move.Part, by, said.Time, frame.Loose)) continue;
                if (mShip.Follows) { if (move.Parts == 0 || mShip.Counts(by, move)) Take(move, said.Time, by, frame.Loose, source); continue; }
                if (!mShip.Accept(by, move, said.Time))
                {
                    // They have dropped what they knew about it, so they have to hear it again.
                    var group = mShip.GroupOf(move.Part); Known known;
                    if (group != null && mKnown.TryGetValue(group.Name, out known)) known.Telling.Forget();
                    continue;
                }
                Take(move, said.Time, by, frame.Loose, source);
                var passed = move; passed.Turn = mShip.Turn(mShip.GroupOf(move.Part).Name); passed.Flags &= Travel.Coasts;
                mPassing.Add(passed);
            }
            // The others see what a player carries at that player's own moments, not at ours. An empty one says that all goes on as before.
            if (mShip.Follows || (mPassing.Count == 0 && said.Groups.Length > 0)) return;
            mShip.SendExcept(by, Msg.Moves, new Travel { Visit = said.Visit, Time = said.Time, Number = said.Number, By = (byte)by, Nth = said.Nth, Whole = said.Whole && mPassing.Count == said.Groups.Length, Groups = mPassing.ToArray() }.ToBytes(), frame.Loose);
        }

        void Take(Move move, double time, int by, bool loose, Source source)
        {
            if (move.Parts == 0) { Forget(move.Part); return; }   // no group is named after it there any more
            var path = PathOf(move.Part); var course = path.Follower.Course;
            if (path.Group != null && mShip.Mine(path.Group)) course.Clear();   // only the newest counts, for when somebody else takes it
            // The one who had it before was ahead with their clock. This won't be said again.
            if (!loose && course.Count > 0 && course.Newest.By != by && time <= course.Newest.Time) course.Again(time);
            var state = Travel.Stance(move, time, by);
            // Hosting, a guest's groups are never ahead of the ship here. It only has to be seen when they have other parts.
            if (!mShip.Follows) state.Shape = move.Parts;
            if (!course.Add(state, loose ? source.KnownBefore : source.Known)) return;
            path.Rested = false;
            if (mShip.Follows && move.Shape > mShip.Made) { path.Later = move; path.LaterAt = time; path.Waits = true; Kept++; return; }
            path.Waits = false;
            Say(path, move, time);
        }

        void Say(Path path, Move move, double time)
        {
            var same = path.Group != null && path.Move.Parts == move.Parts && path.Asked == ((move.Flags & Travel.Asked) != 0);
            path.Move = move; path.At = time;
            if (same && path.Group.Goal == path) return;
            var group = mShip.GroupOf(path.Name);
            if (group != null) SetGoal(group);
        }

        // Joining: what the last changes to the ship led to can be seen now, so what was said about it counts.
        public void CatchUp()
        {
            foreach (var path in mPaths.Values.Where(p => p.Waits && p.Later.Shape <= mShip.Made).ToArray()) { path.Waits = false; Say(path, path.Later, path.LaterAt); }
        }

        // Where it is at the moment that is shown now.
        public static void Now(Path path, out Vector3 at, out Quaternion turn)
        {
            Stance shown; Vec place; Rot turned;
            if (path.Follower.Course.Last(out shown)) { shown = shown.Carried(Coop.Times.At(Time.timeAsDouble, shown.By) - shown.Time); place = shown.Named; turned = shown.Turn; }
            else { place = path.Move.At; turned = new Rot(path.Move.Qx, path.Move.Qy, path.Move.Qz, path.Move.Qw); }
            at = V(place); turn = Q(turned);
        }

        // ---- Every physics step

        // Hosting: this PC's again.
        bool Back(Path path)
        {
            if (mShip.Follows || mShip.Others(path.Group) == path.Name) return false;
            path.Follower.Course.Clear(); path.Move = new Move(); path.Group.Goal = null; Leave(path);
            return true;
        }

        // Hosting: a guest has gone. At once, as no step comes any more when nobody else is left.
        public void TakeBack() { for (var i = mGoing.Count - 1; i >= 0; i--) Back(mGoing[i]); }

        // eyes: this player's place, or null when they are in no ship.
        // eyes: this player's, or null; speed: theirs, m/s.
        public void Step(Vector3? eyes, float speed)
        {
            mKnowsWho = false;
            var game = Time.fixedTimeAsDouble; var made = mShip.Follows ? mShip.Made : int.MaxValue; var moving = 0;
            for (var i = mGoing.Count - 1; i >= 0; i--)
            {
                var path = mGoing[i]; var body = path.Body;
                if (body == null || path.Part == null) continue;   // it is gone, or being taken apart
                if (path.Rested) { if (body.IsSleeping()) continue; path.Rested = false; }   // something here bumped into it: back it goes
                if (Back(path)) continue;
                // What others said of it before is over. Once this player has done with it, it goes its own way here until the host says where it is.
                if (mShip.Mine(path.Group)) { LetGo(path); path.Follower.Course.Clear(); continue; }
                if (body.isKinematic) { LetGo(path); continue; }
                if (!path.Steered) { path.Steered = true; body.maxDepenetrationVelocity = Gentle; }

                var by = path.Follower.Course.Newest.By; var reach = path.Group.Reach + NextTo;
                var near = eyes != null && (body.worldCenterOfMass - eyes.Value).sqrMagnitude < reach * reach;
                Vector3 at; Quaternion turn;
                var follower = path.Follower; int ghosts = follower.Ghosts, hits = follower.Hits;
                var what = follower.Step(Read(body, path.Part, out at, out turn), Coop.Times.At(game, by), Coop.Times.Moves(by).Known, made, game, near);
                if (follower.Early && !(path.Met = Somebody(path, eyes, speed))) follower.Pass(game);
                if (follower.Ghosts > ghosts && mLines < Lines - 1) HeldUp(path, V(at), "goes through something after " + follower.Waited.ToString("F2") + " s" + (path.Met ? ", as somebody was near its way" : ""));
                if (follower.Missing < Follower.Stuck) path.Astray = path.Met = false;
                else if (follower.Missing > Far && !path.Astray && what != Follower.What.Free) { path.Astray = true; if (mLines < Lines) HeldUp(path, V(at), "is far off"); }
                mGhosts += follower.Ghosts - ghosts; mKnocks += follower.Hits - hits;
                if (body.detectCollisions == follower.Ghost) body.detectCollisions = !follower.Ghost;
                if (what == Follower.What.Free) continue;
                if (what == Follower.What.Rest)
                {
                    if (body.IsSleeping()) path.Rested = true;
                    else if (body.velocity.sqrMagnitude > 0 || body.angularVelocity.sqrMagnitude > 0) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                    mRests++;
                    continue;
                }
                if (what == Follower.What.Put) Put(path, body, at, turn);
                var spin = V(follower.Spin);
                body.velocity = V(follower.Speed); body.angularVelocity = spin;
                if (mShip.HangsOn(body)) View.Did(Cause.HeldSteered, spin.magnitude * Mathf.Rad2Deg, body);
                Missing.Add(follower.Missing);
                mSteers++; moving++;
            }
            mMostMoving = Math.Max(mMostMoving, moving);
        }

        // Whether this player, what they move or one of the dead is near the way that a part still has to go. What they push with something in their hands is held up in every step too, and the others
        // only hear of that push later. No other player can be hit here: they have nothing solid on this PC, and on their own they ask the same.
        bool Somebody(Path path, Vector3? eyes, float speed)
        {
            if (!mKnowsWho)
            {
                mKnowsWho = true; mSomeone.Clear(); mShip.Dead(mSomeone); if (eyes != null) mSomeone.Add(new Someone { At = V(eyes.Value), Reach = Someone.Person, Speed = speed });
                foreach (var group in mShip.Groups) if (group.Body != null && mShip.Mine(group)) mSomeone.Add(new Someone { At = V(group.Body.worldCenterOfMass), Reach = group.Reach, Speed = group.Body.velocity.magnitude });
            }
            foreach (var who in mSomeone) if (path.Follower.Meets(who, path.Group.Reach)) return true;
            return false;
        }

        // Into the log, so that one can see later what holds up a part here that flies on where it is moved. Before this step changes its speed.
        void HeldUp(Path path, Vec at, string what)
        {
            mLines++;
            try
            {
                Stance there; path.Follower.Course.Last(out there); var body = path.Body; int here = path.Group.Parts.Count, parts = path.Move.Parts;
                mShip.Say("Held up: " + path.Part.name.Replace("(Clone)", "") + " " + what + ", " + path.Follower.Missing.ToString("F2") + " m from where player " + there.By + " has it. " + body.mass.ToString("F0") + " kg, " + here + (here == 1 ? " part" : " parts") +
                    " here and " + parts + " there, " + body.velocity.magnitude.ToString("F1") + " m/s here and " + there.Speed.Size().ToString("F1") + " there. In its way: " + InTheWay.Of(body, V(path.Follower.To.Minus(path.Follower.From))) + ". Held by: " + mShip.Grips(path.Group, path.Name) + ". At " + V(at).ToString("F1"));
            }
            catch (Exception e) { mShip.Say("Held up: a part, and what is in its way can't be told: " + e.GetBaseException().Message); }
        }

        void Put(Path path, Rigidbody body, Vector3 at, Quaternion turn)
        {
            var follower = path.Follower;
            var rest = Q(follower.Turn) * Quaternion.Inverse(turn);
            var place = V(follower.At) + rest * (body.position - at); var turned = rest * body.rotation;
            var far = Vector3.Distance(V(follower.At), at);
            body.transform.SetPositionAndRotation(place, turned);   // both: the first forgets what it would have been drawn between
            body.position = place; body.rotation = turned;
            Jumps++; int n; Jumped.TryGetValue(path.Name, out n); Jumped[path.Name] = n + 1;
            var me = Doing.MyBody();
            if (mShip.HangsOn(body)) View.Did(Cause.HeldPlaced, far, body);
            else if (me != null && (me.position - body.worldCenterOfMass).sqrMagnitude < 25) View.Did(Cause.NearPlaced, far, body);
        }

        // Where physics has it. Its transform may be drawn up to a step behind that.
        static Follower.Body Read(Rigidbody body, Transform part, out Vector3 at, out Quaternion turn)
        {
            var root = body.transform; var back = Quaternion.Inverse(root.rotation);
            at = body.position + body.rotation * (back * (part.position - root.position));
            turn = body.rotation * (back * part.rotation);
            return new Follower.Body { At = V(at), Turn = R(turn), Speed = V(body.velocity), Spin = V(body.angularVelocity), Middle = V(Quaternion.Inverse(turn) * (body.worldCenterOfMass - at)) };
        }

        // ---- Telling, in Update: right after the physics steps of this frame

        // Every second physics step, together with this player's own position (Coop.TellNow), so that both are from the same one.
        public void Tell()
        {
            var stamp = Stamp; var any = false;
            mTeller.Eyes.Clear(); if (!mShip.Follows) mShip.Eyes(mTeller.Eyes);   // a guest only tells of what they hold, and that always fits
            foreach (var group in mShip.Groups) if (group.Body != null && group.Anchor != null) any |= Look(group, group.Name, group.Anchor.transform, mKnown[group.Name], stamp, 0);
            foreach (var name in mGone) mTeller.Gone(name, mShip.Turn(name));
            any |= mGone.Count > 0;
            mGone.Clear();
            if (mQuestions.Count > 0) Answer(stamp);
            mShip.Told();
            // The host always says something: that is how the others know that all goes on as before. A guest only while they move something, and a little longer.
            mEmpty = any || !mShip.Follows ? 0 : Math.Min(100, mEmpty + 1);
            if (mEmpty < 5) mTeller.Send(mShip.Visit, stamp, (byte)mShip.Me, mShip.Took, mSay);
        }

        // False: it isn't this PC's to tell about.
        bool Look(Group group, ulong name, Transform part, Known known, double stamp, byte asked)
        {
            var body = group.Body; var mine = mShip.Mine(group);
            var done = mShip.Follows && known.Mine && !mine;   // the host goes on from here, so this has to arrive. Just after it, it is told that this player has let go (Holding.Over)
            var taken = mShip.Follows && mine && !known.Mine;   // and the first one too: a loose one could be there before the news that they have it, and wouldn't count
            known.Mine = mine;
            if (mShip.Follows ? !mine && !done : mShip.Others(group) != 0) { known.Telling.Forget(); known.Turn = Untold; return false; }
            if (!mShip.Follows && mShip.Shaking(group)) { known.Telling.Forget(); return false; }
            var turn = mShip.Turn(name); var shape = mShip.Follows ? mShip.Made : group.Shape;
            if (known.Telling.Quiet && !mine && !done && turn == known.Turn && known.Telling.Told.Shape == shape && (body.isKinematic || body.IsSleeping())) return true;
            var state = Now(body, part, stamp, shape);
            var tell = known.Telling.Look(ref state, group.Reach, mine, out var certain, state.Speed.Size() * Travel.Swift);
            known.Own = state;
            if (turn != known.Turn || done || taken) { tell = certain = true; known.Turn = turn; }
            if (tell) mTeller.Add(known.Telling, state, Travel.Record(state, name, group.Parts.Count, turn, asked), certain);
            return true;
        }

        Stance Now(Rigidbody body, Transform part, double stamp, int shape)
        {
            Vector3 at; Quaternion turn;
            var now = Read(body, part, out at, out turn);
            return new Stance { Time = stamp, At = now.At.Add(now.Turn.Of(now.Middle)), Turn = now.Turn, Speed = now.Speed, Spin = now.Spin, Middle = now.Middle, Shape = shape, Drag = Stance.PartDrag, By = (byte)mShip.Me };
        }

        // A group as it is, to be told in one message.
        Move Record(Group group, double stamp) { return Travel.Record(Now(group.Body, group.Anchor.transform, stamp, mShip.Follows ? mShip.Made : group.Shape), group.Name, group.Parts.Count, mShip.Turn(group.Name)); }

        // Hosting: guests ask where a part is that they have loose and that is joined to something here. They go on asking for as long
        // as they want to know, and are told as if it were a group.
        public void Want(ulong name)
        {
            Question question; Known known;
            if (!mQuestions.TryGetValue(name, out question))
            {
                mQuestions[name] = question = new Question();
                if (mKnown.TryGetValue(name, out known)) known.Telling.Forget();   // it is one, and they have missed that
            }
            question.Until = Time.time + Asking;
        }

        void Answer(double stamp)
        {
            foreach (var name in mQuestions.Keys.ToArray())
            {
                var question = mQuestions[name]; var group = mShip.GroupOf(name); var part = Cutting.Find(name);
                if (Time.time > question.Until || group == null || part == null) { mQuestions.Remove(name); continue; }
                if (group.Name != name) Look(group, name, part.transform, question.Known, stamp, Travel.Asked);
            }
        }

        // Hosting: a guest moved a group under this name, and not any more. The others still go by it, if it has another name here.
        public void Gone(ulong name) { if (!mKnown.ContainsKey(name)) mGone.Add(name); }

        // For someone who has just joined: where everything is now.
        public IEnumerable<byte[]> Story()
        {
            var stamp = Stamp; var all = new List<Move>();
            foreach (var group in mShip.Groups) if (group.Body != null && group.Anchor != null) all.Add(Record(group, stamp));
            for (var i = 0; i < all.Count; i += Travel.MostGroups) yield return new Travel { Visit = mShip.Visit, Time = stamp, By = (byte)mShip.Me, Groups = all.GetRange(i, Math.Min(Travel.MostGroups, all.Count - i)).ToArray() }.ToBytes();
        }

        // Where the groups that move are, for measuring. Ours by physics, and when that was; the others' as they are drawn now.
        public void Record(Recording to)
        {
            var left = 60;
            foreach (var group in mShip.Groups)
            {
                if (group.Body == null || group.Anchor == null || group.Body.isKinematic || left == 0) continue;
                var ours = mShip.Follows ? mShip.Mine(group) : mShip.Others(group) == 0;
                if (!ours && group.Goal == null) continue;
                var move = ours ? Record(group, 0) : group.Goal.Move;
                if (V(move.Speed).magnitude < 0.005f && V(move.Spin).magnitude < 0.01f) continue;
                left--;
                if (ours) { to.Add(Stamp, Recording.Group(move.Part), true, move.At, move.Qx, move.Qy, move.Qz, move.Qw); continue; }
                var part = Cutting.Find(move.Part);
                if (part == null) continue;
                var at = part.transform.position; var q = part.transform.rotation;
                to.Add(Moment, Recording.Group(move.Part), false, V(at), q.x, q.y, q.z, q.w);
            }
        }

        // ---- The beginning and the end

        // Everyone starts with everything in the same place.
        public void Start()
        {
            foreach (var group in mShip.Groups)
            {
                if (group.Anchor == null) continue;
                var known = mKnown[group.Name];
                // As it was at the very beginning, so that whatever the host says about it is newer.
                if (mShip.Follows) { var move = Record(group, 0); move.Shape = 0; move.Speed = move.Spin = new Vec(); Take(move, 0, 0, false, Coop.Times.Moves(0)); }
                else { known.Telling.Tell(Now(group.Body, group.Anchor.transform, Stamp, group.Shape), true); known.Turn = mShip.Turn(group.Name); }
            }
        }

        // From here on this PC decides for itself, or the ship isn't shared any more: nothing here is followed.
        public void Decide()
        {
            for (var i = mGoing.Count - 1; i >= 0; i--) { mGoing[i].Group.Goal = null; Leave(mGoing[i]); }
            mPaths.Clear(); mKnown.Clear(); mGone.Clear(); mQuestions.Clear(); mNews.Clear();
            foreach (var group in mShip.Groups) { group.Goal = null; group.Path = null; mKnown[group.Name] = new Known { Parts = group.Parts.Count, Reach = group.Reach }; }
        }

        // The sharing ends, perhaps in the middle of a ship: the game goes on with every body as it is.
        public void Stop() { foreach (var path in mGoing) LetGo(path); }

        // And from here on the host does. Where everything is comes with the story of the ship.
        public void Follow() { Decide(); }
    }
}
