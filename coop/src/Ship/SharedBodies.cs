// The dead lie in the same place for everybody, in the same pieces. One PC moves each piece and tells the others where its limbs are: at first the PC of whoever died, and then that of
// whoever took hold of it last. The others steer their limbs there, a moment behind like everything that others do. Cuts go through the host, who puts them in order. The messages, the names
// of the pieces and who moves what: Core\Body\DeadNews.cs. The bodies themselves: Players\Bodies.cs, which this drives.
//
// Whoever joins later, or comes along to the next shift, asks the host what lies there (BodiesHere), until an answer comes. The host gives every body its name for that, and says all of them in one
// message, at a moment at which nothing is being done to any of them. So a cut that arrives before that message is in it already, and one that arrives after it isn't.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Coop { public SharedBodiesFeature SharedDead; }

    public sealed class SharedBodiesFeature : Feature
    {
        const int AtOnce = 5;            // pieces in one go, 12 times a second. The others wait their turn, and whoever has waited longest is next. With more, a guest comes near to what the host lets one player send
        const float Gain = 12;           // of what a limb is off, this share is caught up in each second
        const float Close = 0.03f;       // metres: from there it is put where it rests
        const float Waits = 1;           // seconds after which it is put there from anywhere
        const float TooFar = 3;          // metres: not steered but put there
        const float Fastest = 40;        // m/s
        const int MostRested = 500;      // pieces of bodies that aren't here, as for whoever came later
        const float Nearby = 1.5f;       // metres: a body at rest that this player bumps into is theirs to move

        const float Word = 1;            // seconds that a dead player's own PC has to say how they fell. After that everybody makes a body of their own, or they would stand there

        const float Asked = 2;           // seconds, and then once more: the host may still be loading, or has only just begun with this
        const float Fresh = 5;           // seconds in which a body can be here and not in the host's list yet: the host sees that death a moment later

        sealed class One { public DeadBody Dead; public int Player, Number, Mover; public double Since; }

        sealed class Piece
        {
            public BodyTrack Track; public PieceName Name;
            public bool Held, ToldRest, Placed;
            public double ToldAt, RestsSince;
        }

        readonly Coop mCoop;
        readonly List<One> mAll = new List<One>();
        readonly Dictionary<LimpBody, Piece> mPieces = new Dictionary<LimpBody, Piece>();
        readonly Dictionary<PieceName, KeyValuePair<int, BodyMoves>> mRested = new Dictionary<PieceName, KeyValuePair<int, BodyMoves>>();   // the last word on each, and whose: it is only said once, and can come before the piece is cut here
        readonly CutsToCome mCuts = new CutsToCome();
        readonly Brief[] mStand = new Brief[Limbs.Count];
        readonly List<KeyValuePair<LimpBody, Piece>> mTells = new List<KeyValuePair<LimpBody, Piece>>();
        int mDeaths = BitConverter.ToInt32(Login.Random(4), 0) & 0x3FFFFFFF;   // not from 0, or whoever restarts the game would name two bodies the same
        readonly List<KeyValuePair<double, Death>> mAwaited = new List<KeyValuePair<double, Death>>();
        bool mDown; int mTurn;
        readonly HashSet<int> mWant = new HashSet<int>(); double mTellsAt;   // the host: who has asked
        bool mHeard; double mAsksAt;                                         // a guest

        public int Lists;   // for tests: told or heard
        public int Followed, Taken, Told, Made, Backs;   // for tests, and for the log. Backs: how often this player has said that they live again

        public SharedBodiesFeature(Coop coop) { mCoop = coop; }

        public override FeatureId Is => FeatureId.Bodies;
        public override When Runs => When.Together;

        int Me => mCoop.Session.Me;

        public override void Receive(Inbox on)
        {
            on.Receive(Messages.Fallen, (frame, fallen) => { if (mCoop.Knows(frame.From)) Falls(frame.From, fallen); });
            on.Receive(Messages.BodyCut, (frame, cut) => { if (!mCoop.Knows(frame.From)) return; if (mCoop.Session.IsHost) Order(cut); else mCuts.Add(Session.Now, cut); });
            on.Receive(Messages.BodyMoves, (frame, moves) => { if (mCoop.Knows(frame.From)) Moves(frame.From, moves); });
            on.Receive(Messages.Bodies, (frame, said) => { if (!mCoop.Knows(frame.From)) return; if (mCoop.Session.IsHost) mWant.Add(frame.From); else Lie(said); });
        }

        public override void Begin(int visit)
        {
            var dead = mCoop.Dead; dead.Carried = true; dead.Asks = Asks; dead.Led = Led; dead.Moves = Mine; dead.Awaits = Awaits;
            dead.Fell += Fell; dead.CameApart += CameApart; dead.CameOff += CameOff; dead.Came += Came;
            if (!mCoop.Session.IsHost) return;
            foreach (var lies in dead.All) Add(new One { Dead = lies, Player = lies.Player, Number = ++mDeaths, Mover = Me });
            mWant.UnionWith(mCoop.OtherIds());   // also whoever is there already, as every name is a new one
        }

        // The bodies stay, and each PC moves and cuts its own again.
        public override void End()
        {
            if (Made + Told + Taken > 0) mCoop.Log.LogInfo("Bodies shared: " + Summary());
            var dead = mCoop.Dead; dead.Carried = false; dead.Asks = null; dead.Led = null; dead.Moves = null; dead.Awaits = null;
            dead.Fell -= Fell; dead.CameApart -= CameApart; dead.CameOff -= CameOff; dead.Came -= Came;
            mWant.Clear(); mHeard = false; mAsksAt = mTellsAt = 0; mAll.Clear(); mPieces.Clear(); mRested.Clear(); mCuts.Clear(); mTells.Clear(); mAwaited.Clear(); mDown = false;
        }

        // ---- Who has died

        // This player. dead: null when this PC can't make a body of them. The others can, and then one of them moves it.
        void Fell(DeadBody dead, Death death)
        {
            if (!mCoop.Connected || mDown) return;   // mDown: they fell already, without a body of their own, and this is the game's own death that follows
            var mover = dead != null ? Me : mCoop.OtherIds().DefaultIfEmpty(Me).Min(); mDown = true; mDeaths++;
            var said = new Fallen
            {
                Visit = mCoop.Visit, Number = mDeaths, Mover = (byte)mover, Cause = death.Cause, Bone = death.Bone < 0 ? Fallen.NoBone : (byte)death.Bone, At = death.At, Way = death.Bone < 0 ? new P3() : death.Way.Unit,
                Speed = BodyMeshes.P(death.Speed), Spin = BodyMeshes.P(death.Spin), Fate = death.Fate ?? Fate.Whole, Pose = dead == null ? null : death.Pose, Place = BodyMeshes.P(death.Place), Facing = BodyMeshes.P(death.Facing)
            };
            mCoop.Session.Send(Msg.Fallen, said.ToBytes());
            if (dead != null) Add(new One { Dead = dead, Player = Me, Number = mDeaths, Mover = mover });
        }

        // Another one, at the moment at which this player sees them die.
        void Falls(int player, Fallen said)
        {
            mAwaited.RemoveAll(a => a.Value.Player == player); if (said.Back) { if (mCoop.Dead.Fallen(player)) mCoop.Wounds.NewLife(player); return; }
            if (Find(player, said.Number) != null || Comes(player, said.Number)) return;   // said twice, or it is in the host's list
            var death = new Death { Player = player, Cause = said.Cause, Bone = said.Bone == Fallen.NoBone ? -1 : said.Bone, At = said.At, Way = said.Way, Speed = Slow(said.Speed), Spin = Slow(said.Spin), Place = BodyMeshes.V(said.Place), Facing = BodyMeshes.V(said.Facing), Pose = said.Pose, Fate = said.Fate, Elsewhere = said.Mover != Me };
            var figure = mCoop.FigureOf(player);
            if (death.Pose != null && figure != null) { var stands = figure.Pose(); for (var b = 0; b < Bones.Count; b++) if (Bones.IsFinger(b)) death.Pose.Turn[b] = stands.Turn[b]; }   // nobody says how those are bent
            var dead = mCoop.Dead.Fall(death); if (dead == null) { mCoop.Log.LogInfo("Bodies: none for player " + player + " on this PC"); return; }
            Add(new One { Dead = dead, Player = player, Number = said.Number, Mover = said.Mover }); Made++;
        }

        bool Comes(int player, int number) => mCoop.Dead.Coming.Any(k => k.Is(player, number));   // from the host's list, and not made yet

        void Add(One one) { one.Since = Session.Now; mAll.Add(one); foreach (var piece in one.Dead.Pieces) Of(one, piece); }

        void Awaits(Death death) { if (!mAwaited.Any(a => a.Value.Player == death.Player)) mAwaited.Add(new KeyValuePair<double, Death>(Session.Now + Word, death)); }

        // Their PC has said nothing. That body is only here: cut at once, and moved by nobody else. If the word comes later after all, it is the one that everybody has.
        void Without()
        {
            if (mAwaited.Count == 0 || Session.Now < mAwaited[0].Key) return; var death = mAwaited[0].Value; mAwaited.RemoveAt(0);
            if (!Hitting.Dead(death.Player)) return;   // they live again by now
            mCoop.Log.LogInfo("Bodies: player " + death.Player + " didn't say how they fell"); mCoop.Dead.Fall(death);
        }

        static Vector3 Slow(P3 speed) => Vector3.ClampMagnitude(BodyMeshes.V(speed), Fastest);

        // An arm or a leg of somebody who lives on has come off: a body of its own, named after its wound, until they die.
        void CameOff(DeadBody limb, int wound) { Add(new One { Dead = limb, Player = limb.Player, Number = BodyCut.Loose(wound), Mover = limb.Player }); }

        // ---- Who lay there before

        // The host, to whoever has asked.
        void TellAll()
        {
            if (mWant.Count == 0 || Session.Now < mTellsAt || mCuts.Count > 0 || !mCoop.Dead.Settled) return;
            mTellsAt = Session.Now + 0.5; var here = Here(); var said = here.ToBytes(); foreach (var player in mWant) mCoop.Session.SendTo(player, Msg.Bodies, said);
            mCoop.Log.LogInfo("Bodies: told " + string.Join(", ", mWant.Select(mCoop.NameOf)) + " of " + here.All.Length + " that lie here, " + said.Length + " bytes"); mWant.Clear(); Lists++;
        }

        // All of them right now, as everybody calls them.
        public BodiesHere Here()
        {
            Names();
            var all = mCoop.Dead.Kept(dead => mAll.FirstOrDefault(o => o.Dead == dead)?.Number, (piece, kept) =>
            {
                if (!mPieces.TryGetValue(piece, out var it)) return;
                kept.Mover = (byte)it.Track.Mover; kept.Is.Turn = it.Track.Turn; if (it.Track.Mover != Me) kept.Is.Rests = it.Placed;   // only its mover looks whether it rests
            });
            all = all.Where((k, i) => !all.Skip(i + 1).Any(o => o.Is(k.Player, k.Number))).ToList();   // a name once: of two loose limbs that are called the same, the newer one
            return new BodiesHere { Visit = mCoop.Visit, All = all.ToArray() };
        }

        // The host names those that are still being made again too, or nobody could cut them until then.
        void Names() { if (mCoop.Session.IsHost) foreach (var body in mCoop.Dead.Coming) Names(body); }
        void Names(KeptBody body) { if (body.Number == 0) body.Named(++mDeaths); }

        // A guest: these lie here, and nothing else from before does.
        void Lie(BodiesHere said)
        {
            mHeard = true; Lists++; Func<int, int, bool> listed = (player, number) => said.All.Any(k => k.Is(player, number));
            foreach (var dead in mCoop.Dead.All.ToArray())
            {
                var one = mAll.FirstOrDefault(o => o.Dead == dead); if (dead.Watched || (one != null && (listed(one.Player, one.Number) || Session.Now - one.Since < Fresh))) continue;
                mCoop.Dead.Remove(dead);
            }
            var own = mCoop.Dead.Own; var mine = said.All.FirstOrDefault(k => k.Down && k.Player == Me);   // this player lay dead when the connection broke, and still does
            if (own != null && mine != null && Whose(own) == null) Add(new One { Dead = own, Player = Me, Number = mine.Number, Mover = Me });
            var all = said.All.Where(k => !mAll.Any(o => o.Player == k.Player && o.Number == k.Number && (k.Number >= 0 || o.Dead.Old == k.Old))).ToArray(); mCuts.Drop(c => all.Any(k => k.Is(c.Player, c.Number)) && !Comes(c.Player, c.Number));   // made already, before the host said this. But one that is still being made is as the first list had it, and what came since isn't in that
            foreach (var piece in all.SelectMany(k => k.Pieces)) if (piece.Is.Rests) mRested[piece.Is.Piece] = new KeyValuePair<int, BodyMoves>(piece.Mover, piece.Is); else mRested.Remove(piece.Is.Piece);
            mAwaited.RemoveAll(a => all.Any(k => k.Down && k.Player == a.Value.Player)); mCoop.Dead.Lay(all);
            mCoop.Log.LogInfo("Bodies: " + said.All.Length + " lie here by the host's word, and " + all.Length + " of them are new here");
        }

        // One of those is made. Whoever moved its pieces goes on with that.
        void Came(DeadBody dead, KeptBody of)
        {
            var host = mCoop.Session.IsHost; if (host) Names(of); var one = new One { Dead = dead, Player = of.Player, Number = of.Number, Mover = Owning.Host, Since = Session.Now }; mAll.Add(one); var left = of.Pieces.ToList();
            foreach (var piece in dead.Pieces)
            {
                var its = new BodyMoves { Piece = PieceName.Of(of.Player, of.Number, piece.Figure.Look.Is), Limbs = piece.Plan.Has }; var was = KeptPiece.Find(left, p => p.Is.Piece, p => p.Is.Limbs, its); if (was == null) { New(one, piece, one.Mover, 0); continue; }
                left.Remove(was);
                var it = New(one, piece, was.Mover, was.Is.Turn); if (host && was.Mover != Me && !mCoop.Knows(was.Mover)) Take(piece, it);   // whoever moved it has left
            }
        }

        // ---- The pieces

        One Whose(DeadBody dead) => mAll.FirstOrDefault(o => o.Dead == dead);
        One Whose(LimpBody piece) { foreach (var one in mAll) if (one.Dead.Pieces.Contains(piece)) return one; return null; }

        // The newest of that name: a limb of somebody's earlier life can have the same, as those are called after their wounds. From before this shift they have a number that nobody else has.
        One Find(int player, int number) { for (var i = mAll.Count - 1; i >= 0; i--) if (mAll[i].Player == player && mAll[i].Number == number && !(number < 0 && mAll[i].Dead.Old)) return mAll[i]; return null; }

        // A body as every PC calls it, and the one that is called so here. False and null: it is only on one PC.
        public bool Shares(DeadBody dead, out int player, out int number)
        {
            foreach (var one in mAll) if (one.Dead == dead) { player = one.Player; number = one.Number; return true; }
            player = dead.Player; number = 0; return false;
        }
        public DeadBody Called(int player, int number) => Find(player, number)?.Dead;

        // What is known of a piece. Null for a body that was here before anybody else.
        Piece Of(One one, LimpBody piece)
        {
            if (mPieces.TryGetValue(piece, out var known)) { known.Name.Player = (byte)one.Player; known.Name.Number = one.Number; return known; }   // a loose limb belongs to the body once its player dies
            return New(one, piece, one.Mover, 0);
        }

        Piece New(One one, LimpBody piece, int mover, ushort turn)
        {
            var made = mPieces[piece] = new Piece { Track = new BodyTrack(mover, turn), Name = PieceName.Of(one.Player, one.Number, piece.Figure.Look.Is) };
            foreach (var last in mRested.Values) if (last.Value.Piece.Is(made.Name) && last.Value.Limbs == piece.Plan.Has) made.Track.Hear(last.Key, last.Value, piece.Plan.Has);
            return made;
        }

        // A cut has been made here: whoever moved the whole moves all of its pieces.
        void CameApart(LimpBody was, LimpBody[] into)
        {
            if (!mPieces.TryGetValue(was, out var old)) return; var one = Whose(was); if (one == null) return;
            mPieces.Remove(was); foreach (var piece in into) New(one, piece, old.Track.Mover, old.Track.Turn).Held = piece == was && old.Held;
        }

        void Forget()
        {
            var all = mCoop.Dead.All; if (mAll.RemoveAll(o => !all.Contains(o.Dead)) == 0 && mPieces.Count <= mAll.Sum(o => o.Dead.Pieces.Count)) return;
            foreach (var gone in mPieces.Keys.Where(p => Whose(p) == null).ToArray()) mPieces.Remove(gone);
            foreach (var gone in mRested.Keys.Where(n => Find(n.Player, n.Number) == null && !mCoop.Dead.Comes(n.Player, n.Number)).ToArray()) mRested.Remove(gone);
        }

        // ---- Cuts

        // This player does something to a body. False: nobody else has that one, so it is done at once.
        bool Asks(DeadBody dead, BodyCut cut)
        {
            var one = Whose(dead); if (one == null || !mCoop.Connected) return false;
            cut.Visit = mCoop.Visit; cut.Player = (byte)one.Player; cut.Number = one.Number;
            if (mCoop.Session.IsHost) Order(cut); else mCoop.Session.Send(Msg.BodyCut, cut.ToBytes());
            return true;
        }

        // The host's part. It makes the cut from the message too, as a pose is rounded on its way.
        void Order(BodyCut cut) { var body = cut.ToBytes(); mCoop.Session.Send(Msg.BodyCut, body); mCuts.Add(Session.Now, BodyCut.From(body)); }

        // ---- Who moves a piece, and where it is

        // Asked for each piece in every second physics step. held: by this player's hand or grapple. True: somebody else's PC says where it is.
        bool Led(LimpBody piece, bool held)
        {
            if (!mCoop.Connected) return false;
            if (!mPieces.TryGetValue(piece, out var it)) { var one = Whose(piece); if (one == null) return false; it = Of(one, piece); }
            if (held && !it.Held && it.Track.Mover != Me) Take(piece, it);
            it.Held = held;
            return it.Track.Mover != Me && it.Track.Known;   // until something is heard of it, it goes on by itself
        }

        // Also one that nobody else has.
        bool Mine(LimpBody piece) { var mover = MoverOf(piece); return !mCoop.Connected || mover < 0 || mover == Me; }

        void Take(LimpBody piece, Piece it) { it.Track.Take(Me); it.ToldRest = it.Placed = false; it.ToldAt = 0; piece.Stir(); Taken++; }

        void Moves(int from, BodyMoves said)
        {
            var knew = mRested.TryGetValue(said.Piece, out var last); if (said.Rests && (knew ? last.Value.When <= said.When : mRested.Count < MostRested)) mRested[said.Piece] = new KeyValuePair<int, BodyMoves>(from, said);
            var one = Find(said.Piece.Player, said.Piece.Number); if (one == null) { if (said.Rests) mCoop.Dead.Rested(from, said); return; }
            var its = KeptPiece.Find(one.Dead.Pieces, p => Of(one, p).Name, p => p.Plan.Has, said);   // of two with the same name the one with those limbs. Without one, a cut may not be made here yet
            if (its == null) foreach (var piece in one.Dead.Pieces) { var name = Of(one, piece).Name; if (name.Is(said.Piece) && (its == null || name.Equals(said.Piece))) its = piece; }
            if (its != null) mPieces[its].Track.Hear(from, said, its.Plan.Has);
        }

        public override void FixedUpdate()
        {
            if (mPieces.Count == 0 || !mCoop.Connected) return;   // whoever leaves has no session any more, and a physics step comes before End
            Followed = 0; foreach (var pair in mPieces) if (pair.Value.Track.Mover != Me && pair.Value.Track.Known && Steer(pair.Key, pair.Value)) { Take(pair.Key, pair.Value); break; }
        }

        // True: this player has bumped into it while it lay there, so it is theirs to move.
        bool Steer(LimpBody piece, Piece it)
        {
            if (piece.Figure.Gone) return false; Followed++;
            var now = Time.fixedTimeAsDouble; if (!it.Track.At(Coop.Times.At(now, it.Track.Mover), mStand, out var rests)) return false;
            var far = 0f; var fastest = 0f; var k = 0;
            for (var i = 0; i < Limbs.Count; i++)
            {
                var limb = piece.Limb(i); if (limb == null) continue;
                far = Mathf.Max(far, Vector3.Distance(Vectors.V(mStand[k++].At), limb.worldCenterOfMass)); if (!limb.IsSleeping()) fastest = Mathf.Max(fastest, limb.velocity.magnitude);
            }
            if (!rests) { it.RestsSince = 0; it.Placed = false; }
            else
            {
                if (it.RestsSince == 0) it.RestsSince = now;
                if (it.Placed)
                {
                    if (fastest < Calming.Knock) return false;
                    var me = Doing.MyBody(); if (me != null && Vector3.Distance(me.worldCenterOfMass, piece.Middle()) < Nearby) return true;
                    if (far < Close * 2) return false;
                    it.Placed = false; it.RestsSince = now;   // something else has moved it. The other PC sees that too, or it goes back
                }
                if (far < Close || now - it.RestsSince > Waits) { Put(piece, true); it.Placed = true; return false; }
            }
            if (far > TooFar) { Put(piece, false); return false; }
            k = 0;
            for (var i = 0; i < Limbs.Count; i++)
            {
                var limb = piece.Limb(i); if (limb == null) continue; var to = mStand[k++];
                limb.velocity = Vector3.ClampMagnitude(Vectors.V(to.Speed) + (Vectors.V(to.At) - limb.worldCenterOfMass) * Gain, Fastest);
                limb.angularVelocity = Vectors.V(to.Spin.Add(Vectors.R(limb.rotation).To(to.Turn).Times(Gain)));
            }
            return false;
        }

        // For the log, as this limb has just hit the player. One that something holds up here, as the player does, comes at them faster than it flies there: by Gain for each metre.
        public string Moved(LimpBody piece, Rigidbody touched)
        {
            if (!mCoop.Connected || !mPieces.TryGetValue(piece, out var it) || it.Track.Mover == Me) return "moved here";
            var by = "moved by player " + it.Track.Mover; if (!it.Track.At(Coop.Times.At(Time.fixedTimeAsDouble, it.Track.Mover), mStand, out var rests)) return by + ", who hasn't said where it is";
            for (int i = 0, k = 0; i < Limbs.Count; i++)
            {
                var limb = piece.Limb(i); if (limb == null) continue; var to = mStand[k++];
                if (ReferenceEquals(limb, touched)) return by + ", " + Vector3.Distance(Vectors.V(to.At), limb.worldCenterOfMass).ToString("F2") + " m from where it is there, at " + Vectors.V(to.Speed).magnitude.ToString("F1") + " m/s there" + (rests ? ", at rest" : "");
            }
            return by;
        }

        void Put(LimpBody piece, bool rests)
        {
            var k = 0;
            for (var i = 0; i < Limbs.Count; i++)
            {
                var limb = piece.Limb(i); if (limb == null) continue; var to = mStand[k++]; var turn = Vectors.Q(to.Turn);
                limb.rotation = turn; limb.position = Vectors.V(to.At) - turn * limb.centerOfMass;
                limb.velocity = rests ? Vector3.zero : Vectors.V(to.Speed); limb.angularVelocity = rests ? Vector3.zero : Vectors.V(to.Spin); if (rests) limb.Sleep();
            }
        }

        // ---- In every frame

        public override void Update()
        {
            if (!mCoop.Connected) return;
            if (mDown && !mCoop.Dead.Watching && !Hitting.Down && Injury.Living()) { mDown = false; Backs++; mCoop.Session.Send(Msg.Fallen, new Fallen { Visit = mCoop.Visit, Number = mDeaths, Back = true }.ToBytes()); }
            Without(); Forget();
            for (BodyCut cut; (cut = mCuts.Next(Session.Now, c => Find(c.Player, c.Number) != null, c => mCoop.Dead.Comes(c.Player, c.Number))) != null; ) mCoop.Dead.Do(Find(cut.Player, cut.Number).Dead, cut);
            if (mCoop.Session.IsHost) TellAll();
            else if (!mHeard && Session.Now >= mAsksAt && !mCoop.HostIsWithout(FeatureId.Bodies)) { mAsksAt = Session.Now + Asked; mCoop.Session.Send(Msg.Bodies, new BodiesHere { Visit = mCoop.Visit }.ToBytes()); }
        }

        public override void Late()
        {
            if (!mCoop.Connected || !Coop.TellNow || ++mTurn % 2 != 0 || mPieces.Count == 0) return;
            mTells.Clear();
            foreach (var pair in mPieces)
            {
                var it = pair.Value; if (it.Track.Mover != Me || pair.Key.Figure.Gone) continue;
                if (!pair.Key.Calming.Rests) it.ToldRest = false; else if (it.ToldRest) continue;
                mTells.Add(pair);
            }
            if (mTells.Count > AtOnce) mTells.Sort((a, b) => a.Value.ToldAt.CompareTo(b.Value.ToldAt));
            for (var i = 0; i < mTells.Count && i < AtOnce; i++) Tell(mTells[i].Key, mTells[i].Value);
        }

        void Tell(LimpBody piece, Piece it)
        {
            var said = new BodyMoves { Visit = mCoop.Visit, Piece = it.Name, Turn = it.Track.Turn, Rests = piece.Calming.Rests, Limbs = piece.Plan.Has, When = Movement.Stamp, At = piece.Says() };
            it.ToldAt = Session.Now; it.ToldRest = said.Rests; Told++;
            if (said.Rests) mCoop.Session.Send(Msg.BodyMoves, said.ToBytes()); else mCoop.Session.SendLoose(Msg.BodyMoves, said.ToBytes());
        }

        // Their pieces are the host's from now on. When it was the host who left, the session is over, and everybody has their own.
        public override void Left(int player, bool onPurpose)
        {
            if (!mCoop.Session.IsHost) return; mWant.Remove(player);
            foreach (var pair in mPieces) if (pair.Value.Track.Mover == player) Take(pair.Key, pair.Value);
        }

        // For the tests: who moves a piece, and how far it is off at most from where they said that it is. -1: nobody has said anything.
        public int MoverOf(LimpBody piece) => mPieces.TryGetValue(piece, out var it) ? it.Track.Mover : -1;
        public float Off(LimpBody piece)
        {
            if (!mPieces.TryGetValue(piece, out var it) || !it.Track.At(Coop.Times.At(Time.timeAsDouble, it.Track.Mover), mStand, out _)) return -1;
            var far = 0f; for (int i = 0, k = 0; i < Limbs.Count; i++) { var limb = piece.Limb(i); if (limb != null) far = Mathf.Max(far, Vector3.Distance(Vectors.V(mStand[k++].At), limb.worldCenterOfMass)); }
            return far;
        }

        public string Summary() => mAll.Count + " bodies in " + mPieces.Count + " pieces, " + Followed + " of them moved by others. " + Made + " deaths of others, " + Taken + " taken over, " + Told + " told";
    }
}
