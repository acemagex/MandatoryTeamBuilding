// DRAFT for N6, compiled, never run in the game. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// Goes into src\Players\. The bodies of the dead: which pieces there are, who moves them, and how the others follow. What a body looks like, how
// it dies, what is cut off it and when it goes away is told to it from outside: that is the player's body (B7 to B10) and the damage work.
using System;
using System.Collections.Generic;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed class LimpBodies
    {
        // Layers. Moved: what this PC moves, on the game's "Barge_Salvaged", as player-rig.md chose it. Shown: what another PC moves. That one has no
        // name in the game, and touches nothing but this player: a part that hits it here would be stopped by something that isn't there for the PC that moves the part.
        public const int Moved = 20, Shown = 26, Player = 13;

        // Filled in by Holding (N4) and the timeline (N2).
        public interface IShip
        {
            int Me { get; }
            int Visit { get; }
            int By(ulong piece);                           // whose PC moves it
            int Turn(ulong piece);
            bool Gripped(ulong piece);                     // anybody has a hand or a rope on it
            double Shown(int by, double game);             // the session time that is shown at this moment of the game's time: Timeline.At
            double Heard(int by);                          // Timeline.Moves(by).Known
            void Shove(int player, Shove shove);           // hosting: Holding's
        }

        // The figure that went limp (PlayerBody.GoLimp): a body, a joint to the limb above and a collider for each limb. The colliders are on objects of their own.
        public interface IFigure
        {
            Rigidbody Limb(int limb);
            ConfigurableJoint Joint(int limb);             // null for the pelvis, and once it is cut. Limb is null for one that this body doesn't have
            GameObject Hull(int limb);
            void Show(int limb, bool shown);               // whether it is drawn: a figure for somebody who joins isn't, until its place is known
        }

        sealed class Piece
        {
            public ulong Name; public int Limbs, Shape;    // Limbs 0: it isn't cut off here yet, and its path waits for it. Shape: the body's cut by which it got these limbs
            public LimpFollower Follower; public readonly Calming Calming = new Calming();
            public bool Mine, Rested, Told;                // Told: the others hear about it from this PC
            public float Drag = Stance.PartDrag;
        }

        sealed class Body
        {
            public int Number, Has;                        // Has: which limbs it had at the start. The pelvis is missing when it is only an arm or a leg that somebody lost
            public IFigure Figure;      // null: it isn't dead here yet
            public readonly List<int> Joined = new List<int>();     // which joints hold, after each cut. [0]: when it died
            public readonly Bends Bends = new Bends();
            public readonly uint[] Packed = new uint[Limbs.Count];
            public readonly JointDrive[] Drives = new JointDrive[Limbs.Count];
            public readonly Piece[] Named = new Piece[Limbs.Count];     // by their uppermost limb, also those that aren't cut off here yet
            public readonly Piece[] Of = new Piece[Limbs.Count]; public readonly List<Piece> Pieces = new List<Piece>();
            public int Cuts { get { return Joined.Count - 1; } }
        }

        const float Reach = 1.1f, NextTo = 1;              // metres from its middle to a boot: how strict its turning is (Telling). And from there to this player: it is gentle then, as parts are
        const float MostSpin = 30;                         // rad/s. Unity's own limit is 7, and a limb that has to catch up turns faster than the path it is on

        readonly IShip mShip; readonly Build mBuild;
        readonly Dictionary<int, Body> mBodies = new Dictionary<int, Body>(); readonly List<Body> mAll = new List<Body>();
        readonly Dictionary<Rigidbody, ulong> mNames = new Dictionary<Rigidbody, ulong>();
        readonly List<ulong> mGone = new List<ulong>();    // the speakers can forget these
        readonly HashSet<int> mOver = new HashSet<int>();  // bodies that are gone: a late word doesn't bring them back
        readonly Limp mLimp = new Limp(); readonly Rot[] mBends = new Rot[Limbs.Count]; readonly LimpFollower.Limb[] mNow = new LimpFollower.Limb[Limbs.Count];

        public LimpBodies(IShip ship, Build build)
        {
            mShip = ship; mBuild = build;
            for (var layer = 0; layer < 32; layer++) Physics.IgnoreLayerCollision(Shown, layer, layer != Player);
        }

        Body For(int number) { Body body; if (!mBodies.TryGetValue(number, out body)) { mBodies[number] = body = new Body { Number = number }; mAll.Add(body); } return body; }
        Piece For(Body body, int limb) { return body.Named[limb] ?? (body.Named[limb] = new Piece { Name = Limbs.Name(body.Number, limb), Follower = new LimpFollower(mBuild, body.Bends, body.Joined, limb) }); }
        Piece Find(ulong name) { Body body; return Limbs.Is(name) && mBodies.TryGetValue(Limbs.Body(name), out body) && body.Figure != null ? body.Named[Limbs.Limb(name)] : null; }

        // ---- For Holding, Impacts and the figure: limbs by name

        public ulong NameOf(Rigidbody body) { ulong name; return body != null && mNames.TryGetValue(body, out name) ? name : 0; }

        public Rigidbody Limb(ulong name) { Body body; return Limbs.Is(name) && mBodies.TryGetValue(Limbs.Body(name), out body) && body.Figure != null ? body.Figure.Limb(Limbs.Limb(name)) : null; }

        public ulong GroupOf(ulong limb)                   // the piece that it is in here. 0: there is no such body
        {
            Body body; if (!Limbs.Is(limb) || !mBodies.TryGetValue(Limbs.Body(limb), out body)) return 0;
            var piece = body.Of[Limbs.Limb(limb)]; return piece == null ? 0 : piece.Name;
        }

        // ---- What happens to a body. In the timeline's own moment (N3): on the PC that decides it at once, and on the others when they see it

        // Somebody died. Call it on every PC, the host's too, in the moment that Killed names (Agenda, N3): then the figure is where they were when it
        // happened. figure: theirs, limp already or just now. It goes on from how it is here, so nothing jumps, and the difference to the host's body
        // fades. limbs: Limbs.All, or less for somebody who had lost an arm or a leg before. For that arm or leg, call it too: it is a body with a number of its own, and
        // its owner lives on. joined: Limbs.All, or less when it was a cut. start: all these limbs together when it happened, turned like the uppermost of them. bends: 11 numbers.
        // fresh: for somebody who joins. There is no figure yet, and nothing to start from: this new one shows up where it belongs with the first word about it.
        public void Make(int number, int limbs, int joined, IFigure figure, Stance start, uint[] bends, bool fresh)
        {
            mOver.Remove(number);                          // after 4,095 bodies
            var body = For(number);
            if (body.Figure != null) return;
            joined &= Limbs.Joints(limbs);
            body.Figure = figure; body.Has = limbs; body.Joined.Add(joined);
            for (var i = 0; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(limbs, i)) continue;
                var limb = figure.Limb(i); var joint = figure.Joint(i);
                mNames[limb] = Limbs.Name(number, i);
                limb.centerOfMass = V(mBuild.Middle[i]); limb.mass = mBuild.Mass[i]; limb.interpolation = RigidbodyInterpolation.Interpolate; limb.maxAngularVelocity = MostSpin;
                if (joint != null) body.Drives[i] = joint.slerpDrive;
                if (!Limbs.Has(joined, i)) Loosen(figure, i);
                if (fresh) { figure.Show(i, false); limb.detectCollisions = false; }
                else
                {
                    if (i > 0) body.Bends.Before(i, start.Time, Limbs.Unpack(bends[i]));   // a tag may have been quicker
                    limb.velocity = V(start.Speed.Add(start.Spin.Cross(V(limb.worldCenterOfMass).Minus(start.At)))); limb.angularVelocity = V(start.Spin);
                }
                Own(body, i, false);
            }
            start.Shape = 0; start.By = 0; start.Coasts = true;
            Sort(body, start, fresh);
        }

        // Unity takes a joint away at the end of the frame, and some physics steps may come before that. So it holds nothing from now on.
        static void Loosen(IFigure figure, int limb)
        {
            var joint = figure.Joint(limb); if (joint == null) return;
            joint.xMotion = joint.yMotion = joint.zMotion = joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
            joint.slerpDrive = new JointDrive(); UnityEngine.Object.Destroy(joint);
        }

        // cut: 1 for its first, and so on: the host counts. joints: a bit for each limb that comes off the one above it. The host picks them once, so nothing lands on
        // different sides. What is drawn, and what flies about, is the caller's.
        public void Cut(int number, int cut, int joints)
        {
            var body = For(number);
            if (body.Figure == null || cut != body.Joined.Count) return;   // they arrive in order, and are made in order
            body.Joined.Add(body.Joined[body.Joined.Count - 1] & ~joints);
            for (var i = 1; i < Limbs.Count; i++) if (Limbs.Has(joints, i)) Loosen(body.Figure, i);
            Sort(body, new Stance(), false);
        }

        // Hosting, while the ship loads: a body that was here in the last shift, after Make (not fresh) and its cuts. One call for each piece, which lies where it lay.
        // first: its uppermost limb. at, turn: that one's.
        public void Lay(int number, int first, Vec at, Rot turn, uint[] bends)
        {
            Body body; if (!mBodies.TryGetValue(number, out body) || body.Figure == null || body.Named[first] == null || body.Named[first].Limbs == 0) return;
            var limbs = body.Named[first].Limbs;
            for (var i = 0; i < Limbs.Count; i++) mBends[i] = Limbs.Unpack(bends[i]);
            mLimp.Bend(mBuild, limbs, mBends);
            for (var i = first; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(limbs, i)) continue;
                var limb = body.Figure.Limb(i); var there = V(at.Add(turn.Of(mLimp.At[i]))); var turned = Q((turn * mLimp.Turn[i]).Unit());
                limb.transform.SetPositionAndRotation(there, turned); limb.position = there; limb.rotation = turned;
                limb.velocity = limb.angularVelocity = Vector3.zero; limb.Sleep();
            }
        }

        public void Gone(int number)
        {
            mOver.Add(number);
            Body body; if (!mBodies.TryGetValue(number, out body)) return;
            if (body.Figure != null) for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(body.Has, i)) mNames.Remove(body.Figure.Limb(i));
            for (var i = 0; i < Limbs.Count; i++) mGone.Add(Limbs.Name(number, i));   // Look tells nobody about them any more. The host's word that the body is gone is a message of the damage work
            mBodies.Remove(number); mAll.Remove(body);
        }

        // Which pieces there are now. The uppermost limb of a piece names it, and a joint never heals. So a piece keeps its name, and only
        // what came off gets a new one.
        void Sort(Body body, Stance start, bool fresh)
        {
            var left = body.Has; body.Pieces.Clear();
            while (left != 0)
            {
                var first = Limbs.First(left); var limbs = Limbs.With(first, body.Joined[body.Cuts]); left &= ~limbs;
                var piece = For(body, first);
                if (piece.Limbs == 0) Begin(body, piece, first, limbs, body.Of[first], start, fresh);
                if (piece.Limbs != limbs) { piece.Shape = body.Cuts; piece.Calming.Again(); piece.Rested = false; }   // the others stay as they are: nobody has to hear anything new about them
                piece.Limbs = limbs; body.Pieces.Add(piece);
                for (var i = first; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) body.Of[i] = piece;
            }
        }

        void Begin(Body body, Piece piece, int first, int limbs, Piece from, Stance start, bool fresh)
        {
            if (from == null ? fresh : from.Follower.Fresh) { piece.Follower.Fresh = true; return; }   // nobody has seen it yet. The first word about it says where it is
            if (from != null && from.Mine) { piece.Mine = true; piece.Drag = from.Drag; return; }      // it goes on here by itself. Whose it is now is asked in the next step
            Vec named; Rot turn; var whole = start;
            if (from == null)
            {
                body.Bends.At(start.Time, mBends); mLimp.Bend(mBuild, body.Has, mBends);
                turn = (start.Turn * mLimp.Turn[first]).Unit(); named = start.At.Add(start.Turn.Of(mLimp.At[first].Minus(mLimp.Middle(mBuild, body.Has))));
            }
            else
            {
                if (!from.Follower.Course.Last(out whole)) return;
                var limb = body.Figure.Limb(first); named = V(limb.position); turn = R(limb.rotation); whole.Coasts = true;
            }
            body.Bends.At(whole.Time, mBends); mLimp.Bend(mBuild, limbs, mBends);
            whole.Shape = body.Cuts;
            piece.Follower.Course.Before(whole.Piece(named, turn, mLimp.Middle(mBuild, limbs)));   // until the PC that moves it says more. False: it has said it already
        }

        // ---- What comes in, from Follow (Ship\WithBodies.cs). While a piece is this PC's own, only the newest counts, for when it isn't any more

        // How its limbs are bent: from a tag, or from behind the player in a packet.
        public void Bent(Tag tag, double time, uint[] bends)
        {
            if (mOver.Contains(Limbs.Body(tag.Group))) return;
            var body = For(Limbs.Body(tag.Group));
            for (var i = Limbs.First(tag.Parts) + 1; i < Limbs.Count; i++) if (Limbs.Has(tag.Parts, i)) body.Bends.Add(i, time, Limbs.Unpack(bends[i]));
            Changed(body, tag.Parts);
        }

        // certain: from Tags, and not from a packet that may get lost.
        public void Heard(int by, Tag tag, Brief now, double time, double known, bool certain)
        {
            if (tag.Parts <= 0 || tag.Parts > Limbs.All || mOver.Contains(Limbs.Body(tag.Group))) return;
            var body = For(Limbs.Body(tag.Group)); var piece = For(body, Limbs.Limb(tag.Group)); var course = piece.Follower.Course;
            if (certain && course.Count > 0 && course.Newest.By != by && time <= course.Newest.Time) Again(body, piece, tag.Parts, time);   // the one who had it before was ahead with their clock. This won't be said again
            if (certain && (tag.Flags & Tag.Bent) != 0) Bent(tag, time, tag.Bends);
            if (piece.Mine) course.Clear();
            course.Add(now.Stance(tag, time, by), known); piece.Rested = false;
        }

        // Their clock was put back.
        public void Again(int by, double time)
        {
            foreach (var body in mAll) foreach (var piece in body.Named) if (piece != null && piece.Follower.Course.Count > 0 && piece.Follower.Course.Newest.By == by) Again(body, piece, piece.Limbs, time);
        }

        void Again(Body body, Piece piece, int limbs, double time)
        {
            piece.Follower.Course.Again(time); piece.Rested = false;
            for (var i = Limbs.Limb(piece.Name) + 1; i < Limbs.Count; i++) if (Limbs.Has(limbs, i)) body.Bends.Again(i, time);
            Changed(body, limbs);
        }

        static void Changed(Body body, int limbs) { foreach (var piece in body.Pieces) if ((piece.Limbs & limbs) != 0) { piece.Rested = false; if (!piece.Mine) piece.Follower.Bent(); } }

        // ---- Every physics step

        // player: where this PC's player is, as for Follow.FixedUpdate.
        public void FixedUpdate(Vector3 player, bool inShip)
        {
            var game = Time.fixedTimeAsDouble;
            foreach (var body in mAll)
            {
                if (body.Figure == null) continue;
                foreach (var piece in body.Pieces)
                {
                    var mine = mShip.By(piece.Name) == mShip.Me;
                    if (mine != piece.Mine) { if (mine) Take(body, piece, game); else Give(body, piece, game); }
                    if (!mine) Steer(body, piece, game, player, inShip);
                }
            }
        }

        // It has the speeds it was steered with, and goes on with them.
        void Take(Body body, Piece piece, double game)
        {
            piece.Follower.Course.Clear(); piece.Follower.Stop(); piece.Calming.Again(); piece.Drag = Stance.PartDrag;
            if (piece.Follower.Fresh) { piece.Follower.Fresh = false; Show(body, piece); }
            Here(body, piece, game, true);
        }

        // Its path begins with how it is here. The next one's first word may be here already. It says some things only once, so it stays.
        void Give(Body body, Piece piece, double game)
        {
            var now = Here(body, piece, game, false); now.By = 0; now.Coasts = true; now.Middle = new Vec();
            piece.Follower.Course.Before(now);
        }

        Stance Here(Body body, Piece piece, double game, bool mine)
        {
            double fastest, turns; var now = Read(body, piece, mShip.Shown(0, game), out fastest, out turns); var first = Limbs.Limb(piece.Name);
            piece.Mine = mine; piece.Rested = false;
            for (var i = first; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(piece.Limbs, i)) continue;
                if (i > first) body.Bends.Here(i, now.Time, Limbs.Unpack(body.Packed[i]), mine);
                body.Figure.Limb(i).detectCollisions = true; Own(body, i, mine);
            }
            return now;
        }

        static void Show(Body body, Piece piece) { for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(piece.Limbs, i)) body.Figure.Show(i, true); }

        void Own(Body body, int limb, bool mine)
        {
            var figure = body.Figure; figure.Hull(limb).layer = mine ? Moved : Shown;
            var joint = Limbs.Has(body.Joined[body.Cuts], limb) ? figure.Joint(limb) : null; if (joint != null) joint.slerpDrive = mine ? body.Drives[limb] : new JointDrive();   // or the suit's own stiffness would pull against how it is steered
            var rigid = figure.Limb(limb); rigid.drag = rigid.angularDrag = mine ? Stance.PartDrag : 0;
        }

        // The thinking is in Core\Limp.cs (LimpFollower), where it can be tested.
        void Steer(Body body, Piece piece, double game, Vector3 player, bool inShip)
        {
            var first = Limbs.Limb(piece.Name); var root = body.Figure.Limb(first); var follower = piece.Follower;
            if (piece.Rested) { if (root.IsSleeping()) return; piece.Rested = false; }
            for (var i = first; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(piece.Limbs, i)) continue;
                var limb = body.Figure.Limb(i); mNow[i] = new LimpFollower.Limb { At = V(limb.position), Turn = R(limb.rotation), Speed = V(limb.velocity), Spin = V(limb.angularVelocity) };
            }
            var by = follower.Course.Newest.By; var near = inShip && (root.worldCenterOfMass - player).sqrMagnitude < (Reach + NextTo) * (Reach + NextTo);
            var what = follower.Step(piece.Limbs, mNow, mShip.Shown(by, game), mShip.Heard(by), game, near);
            if (what == Follower.What.Free)                // nothing is known about it right now: it drifts, and goes on from where it is then
            {
                if (!follower.Fresh) for (var i = first; i < Limbs.Count; i++) if (Limbs.Has(piece.Limbs, i) && !body.Figure.Limb(i).detectCollisions) body.Figure.Limb(i).detectCollisions = true;   // it may have been a ghost until now
                return;
            }
            if (what == Follower.What.Put) Show(body, piece);
            for (var i = first; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(piece.Limbs, i)) continue;
                var limb = body.Figure.Limb(i); var given = follower.Given[i];
                if (limb.detectCollisions == follower.Ghost) limb.detectCollisions = !follower.Ghost;
                if (what == Follower.What.Rest) { limb.velocity = limb.angularVelocity = Vector3.zero; limb.Sleep(); continue; }
                if (what == Follower.What.Put) { limb.transform.SetPositionAndRotation(V(given.At), Q(given.Turn)); limb.position = V(given.At); limb.rotation = Q(given.Turn); }   // both: the first forgets what it would have been drawn between
                limb.velocity = V(given.Speed); limb.angularVelocity = V(given.Spin);
            }
            piece.Rested = what == Follower.What.Rest;
        }

        // ---- Telling, together with the groups of parts (Follow.Update): every second physics step

        public void Look(double stamp, Speaker[] speakers, Vec[] eyes)
        {
            for (var i = 0; i < mGone.Count; i++) foreach (var speaker in speakers) if (speaker != null) speaker.Gone(mGone[i]);
            mGone.Clear();
            foreach (var body in mAll)
            {
                if (body.Figure == null) continue;
                foreach (var piece in body.Pieces)
                {
                    if (!piece.Mine || mShip.By(piece.Name) != mShip.Me)
                    {
                        if (piece.Told)
                        {
                            double a, b; var last = Read(body, piece, stamp, out a, out b);   // as it is now. The last look was up to 0.04 s ago
                            foreach (var speaker in speakers) if (speaker != null) { if (mShip.Me != 0) speaker.Over(piece.Name, last); else speaker.Forget(piece.Name); }
                        }
                        piece.Told = false;
                        continue;
                    }
                    double fastest, turns; var now = Read(body, piece, stamp, out fastest, out turns); var held = mShip.Gripped(piece.Name);
                    piece.Calming.Look(stamp, now.Speed, fastest, turns, held);
                    now.Drag = piece.Calming.Calm ? Limbs.LateDrag : Stance.PartDrag;
                    for (var i = 0; i < Limbs.Count; i++)
                    {
                        if (!Limbs.Has(piece.Limbs, i)) continue;
                        var limb = body.Figure.Limb(i);
                        if (now.Drag != piece.Drag) limb.drag = limb.angularDrag = now.Drag;
                        if (piece.Calming.Rests && !limb.IsSleeping()) { limb.velocity = limb.angularVelocity = Vector3.zero; limb.Sleep(); }
                    }
                    piece.Drag = now.Drag;
                    if (piece.Calming.Rests) now.Speed = now.Spin = new Vec();
                    piece.Told = true;
                    var turn = mShip.Turn(piece.Name); var flags = piece.Calming.Calm ? Tag.Calm : (byte)0; var bends = (piece.Limbs & (piece.Limbs - 1)) == 0 ? null : body.Packed;
                    for (var to = 0; to < speakers.Length; to++)
                        if (speakers[to] != null && !(piece.Calming.Rests && speakers[to].Quiet(piece.Name, piece.Limbs, piece.Shape, turn)))
                            speakers[to].Look(piece.Name, now, piece.Limbs, turn, Reach, held, mShip.Me == 0 ? Math.Max(0, now.At.Minus(eyes[to]).Size() - Reach) : 0, flags, bends);
                }
            }
        }

        // A piece as physics has it, and how it is bent (body.Packed).
        Stance Read(Body body, Piece piece, double time, out double fastest, out double turns)
        {
            Vec at = new Vec(), speed = new Vec(); double mass = 0; fastest = turns = 0;
            var first = Limbs.First(piece.Limbs);
            for (var i = first; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(piece.Limbs, i)) continue;
                var limb = body.Figure.Limb(i); Vec goes = V(limb.velocity), spins = V(limb.angularVelocity); var m = mBuild.Mass[i];
                at = at.Add(V(limb.worldCenterOfMass).Times(m)); speed = speed.Add(goes.Times(m)); mass += m;
                fastest = Math.Max(fastest, goes.Size()); turns = Math.Max(turns, spins.Size());
                if (i > first) body.Packed[i] = Limbs.Pack(R(body.Figure.Limb(Limbs.Up[i]).rotation).Back * R(limb.rotation));
            }
            var root = body.Figure.Limb(first);
            return new Stance { Time = time, At = at.Times(1 / mass), Speed = speed.Times(1 / mass), Turn = R(root.rotation), Spin = V(root.angularVelocity), Shape = piece.Shape, Drag = piece.Drag, By = (byte)mShip.Me };
        }

        // Hosting, for somebody who joins: how a piece is that another player moves (Known.All). Its own ones Look tells by itself.
        public void Fill(ref Tag tag, double time)
        {
            var piece = Find(tag.Group); Stance last;
            if (piece == null || !piece.Follower.Course.Last(out last)) return;
            var body = mBodies[Limbs.Body(tag.Group)]; double fastest, turns; var now = Read(body, piece, time, out fastest, out turns);
            tag.Parts = piece.Limbs; tag.Shape = piece.Shape; tag.Now = Brief.Of(now); tag.Flags = (byte)(tag.Flags & Tag.Calm);
            if ((piece.Limbs & (piece.Limbs - 1)) != 0) { tag.Flags |= Tag.Bent; tag.Bends = (uint[])body.Packed.Clone(); }
        }

        // ---- Explosions. The game's own reach the ship's parts and the player, never a body (player-rig.md, section 5). Hosting: right where the
        // host's blast is made for the parts

        // speed, reach: m/s that it gives a limb right next to it, and the metres at which nothing is left of it. From damage-and-death.md, D10: 4 m/s, or 10
        // for a demolition charge, and twice the blast's own radius. The game's own pushes are impulses (read), and too weak to be seen on 112 kg.
        public void Blast(Vector3 at, float speed, float reach)
        {
            foreach (var body in mAll)
            {
                if (body.Figure == null) continue;
                foreach (var piece in body.Pieces)
                {
                    var root = body.Figure.Limb(Limbs.First(piece.Limbs));
                    if ((root.worldCenterOfMass - at).sqrMagnitude > (reach + Reach) * (reach + Reach)) continue;
                    var by = mShip.By(piece.Name);
                    if (by == mShip.Me) Push(piece.Name, at, speed, reach);
                    else mShip.Shove(by, new Shove { Visit = mShip.Visit, Part = piece.Name, Blast = true, At = V(at), Force = speed, Reach = reach, Mode = (byte)ForceMode.VelocityChange });
                }
            }
        }

        // Each limb by itself: one near the blast flies ahead, and pulls the rest along. Also for a Shove that came in.
        public void Push(ulong name, Vector3 at, float speed, float reach)
        {
            var piece = Find(name); if (piece == null || piece.Limbs == 0) return;
            var body = mBodies[Limbs.Body(name)];
            if (!piece.Mine) { if (mShip.By(name) != mShip.Me) return; Take(body, piece, Time.fixedTimeAsDouble); }   // it is, since this frame: whoever dies in a blast is pushed by the same one
            for (var i = 0; i < Limbs.Count; i++) if (Limbs.Has(piece.Limbs, i)) { var limb = body.Figure.Limb(i); limb.velocity += V(Limp.Blown(V(limb.worldCenterOfMass), V(at), speed, reach)); }
        }

        // ---- Hands, grapple and boots have to find what another PC moves too

        public static void Patch(PatchSet patches)
        {
            foreach (var type in new[] { typeof(GrabRaycastSystem), typeof(GrappleRaycastSystem), typeof(GrapplePushRaycastSystem) })
            {
                patches.Add(type, "get_BaseLayerMask", after: "AlsoShown");
                patches.Add(type, "get_ValidLayerMask", after: "AlsoShown");
            }
            patches.Add(typeof(PushOffBuffableData), "get_PushLayer", after: "AlsoShown");
        }

        // Only if the game would find it on the other layer, so its own rule stays in charge.
        static void AlsoShown(ref LayerMask __result) { if ((__result.value >> Moved & 1) != 0) __result = __result.value | 1 << Shown; }

        static Vec V(Vector3 v) { return new Vec(v.x, v.y, v.z); }
        static Vector3 V(Vec v) { return new Vector3(v.X, v.Y, v.Z); }
        static Rot R(Quaternion q) { return new Rot(q.x, q.y, q.z, q.w); }
        static Quaternion Q(Rot r) { return new Quaternion((float)r.X, (float)r.Y, (float)r.Z, (float)r.W); }
    }
}
