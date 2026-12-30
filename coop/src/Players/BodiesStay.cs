// The dead stay for as long as their ship does. In the Hab they are only a list (Core\Body\KeptBody.cs), and in the next shift they are made again: out of sight, from the whole figure, with the same
// wounds in the same order and through the same queue as every cut (BodyCuts.cs). Then their pieces are put where they lay. No blood, no sound and no push comes of that. The same goes for a guest who
// comes later, from the host's list (Ship\SharedBodies.cs), and for a ship from the save (Ship\KeepBodies.cs). In a career that is every shift: the way to the Hab saves the ship and loads it again.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Bodies
    {
        // The one that is being made. Figures: what it is in so far, the living one first. They are out of sight until all of it is done.
        sealed class Making { public KeptBody Of; public readonly List<PlayerBody> Figures = new List<PlayerBody>(); public int Next; public bool Crushed; }   // Crushed: that has had its turn

        readonly List<KeptBody> mComing = new List<KeptBody>();   // still to be made, the oldest first
        readonly Dictionary<int, List<Scar>> mScars = new Dictionary<int, List<Scar>>();   // of the lives that go on now
        Making mMaking; int mShip, mUnsettled; bool mIn, mAsked, mTold; float mSince; Task<KeptBody[]> mReading;

        public event Action<DeadBody, KeptBody> Came;   // one is there again
        public IList<KeptBody> Coming => mComing;
        public bool Settled => mUnsettled == 0 && mAsked && mReading == null;   // nothing is being done to anybody right now that Kept wouldn't tell yet, and those from the save are in it
        public DeadBody Own => mMine;                   // this player's, while they look out of it

        // ---- What was done to them

        // A body takes the list of its player's life along. So a wound that was still being made when they died is in it too.
        internal List<Scar> Scars(int player) { if (!mScars.TryGetValue(player, out var all)) mScars.Add(player, all = new List<Scar>()); return all; }

        // In its turn, once the cut that was asked for before it is made: the list never says more than there is.
        internal void Note(List<Scar> to, Scar scar) { mUnsettled++; mCoop.Wounds.Cuts.Then(() => { mUnsettled--; Scar.Add(to, scar); }); }

        void Stands(DeadBody dead) { dead.Stood = dead.Pieces[0].Pose(out dead.Place, out dead.Facing); }

        // ---- What is remembered

        // All of them, the oldest first, also those that are still to be made. name: what everybody calls it, or null for one that only this PC has, which is left out. more: whatever else is known of a piece.
        public List<KeptBody> Kept(Func<DeadBody, int?> name, Action<LimpBody, KeptPiece> more = null)
        {
            IEnumerable<KeptBody> These(bool again) => mAll.Where(d => d.Again == again && !d.Goes).Select(d => Pack(d, name(d), more)).Where(k => k != null);
            var all = These(true).Concat(mComing).Concat(These(false)).ToList(); return all.Skip(all.Count - BodiesHere.Most).ToList();
        }

        KeptBody Pack(DeadBody dead, int? name, Action<LimpBody, KeptPiece> more)
        {
            var down = !dead.Limb && Fallen(dead.Player) && dead == Last(dead.Player); if (name == null || (dead.Pieces.Count == 0 && !down)) return null;
            try
            {
                var scars = new List<Scar>(); foreach (var s in dead.Before.Where(s => s.Wound <= dead.Wound).Concat(dead.Scars)) Scar.Add(scars, s);
                var pieces = dead.Pieces.Where(p => p.Plan.Has != 0).Select(p =>
                {
                    var one = new KeptPiece { Is = new BodyMoves { Piece = PieceName.Of(dead.Player, name.Value, p.Figure.Look.Is), Limbs = p.Plan.Has, Rests = p.Calming.Rests, At = p.Says() }, Fate = p.Fate }; more?.Invoke(p, one); return one;
                }).ToArray();
                return new KeptBody
                {
                    Player = (byte)dead.Player, Number = name.Value, Limb = dead.Limb, Old = dead.Old, Down = down, Cuts = (byte)Mathf.Min(dead.Cuts, 255), Holes = (byte)Mathf.Min(dead.Holes, 255), Remains = dead.Remains,
                    Pose = dead.Stood, Place = BodyMeshes.P(dead.Place), Facing = BodyMeshes.P(dead.Facing), Scars = scars.ToArray(), Pieces = pieces
                }.Copy();
            }
            catch (Exception e) { mCoop.Log.LogWarning("Bodies: that of player " + dead.Player + " can't be kept, so it is only here and now: " + e); return null; }
        }

        // From here on they lie there from before: nobody is about to get up from one, and no loose limb is of somebody who lives. What has become of them stays: also the frozen stay frozen.
        static KeptBody Older(KeptBody body) { body.Old = true; body.Down = false; return body; }

        // ---- When they are there

        void Stay(bool inShip)
        {
            KeepBodies.Update();
            if (mCoop.Visit != mShip) { if (mAll.Count > 0) Try("the bodies", Clear); StopMaking(); mComing.Clear(); mShip = mCoop.Visit; mAsked = mTold = false; mReading = null; KeepBodies.Leave(); }
            // As soon as the ship is there and not only in the bay: from the Hab, one can go back to the menu, which saves it again.
            if (!mAsked && mShip != 0 && mCoop.ShipReady) { mAsked = true; mReading = KeepBodies.OfThisShip(); }
            if (mReading != null && mReading.IsCompleted) Read();
            if (mIn && !inShip) { mTold = false; Try("the bodies of this shift", () => { StopMaking(); var kept = Kept(d => 0).Where(k => k.Pieces.Length > 0).Select(Older).ToList(); Clear(); mComing.AddRange(kept); }); }
            if (inShip && !mIn) mSince = Time.time; mIn = inShip; if (inShip && !mBroken) Again();
        }

        // For the save, which has waited until the file is read. That can be before the next frame.
        public KeptBody[] ForTheSave() { if (mReading != null && mReading.IsCompleted) Read(); return Kept(d => 0).Where(k => k.Pieces.Length > 0).ToArray(); }

        void Read() { var read = mReading.Result; mReading = null; if (read.Length > 0) mCoop.Log.LogInfo("Bodies: " + read.Length + " lie in this ship from before"); mComing.InsertRange(0, read.Select(Older)); }

        // The host's list. What is remembered here and isn't in it doesn't lie there any more.
        public void Lay(IList<KeptBody> all)
        {
            mTold = true; Unlay(c => !all.Any(k => k.Is(c.Player, c.Number)));
            foreach (var k in all) { if (mComing.Any(c => c.Is(k.Player, k.Number))) continue; mComing.Add(k); Hides(k); }
        }

        // These aren't made any more, also the one that is half done. False: there were none.
        bool Unlay(Predicate<KeptBody> which) { var any = mComing.RemoveAll(which) > 0; if (mMaking != null && !mComing.Contains(mMaking.Of)) StopMaking(); return any; }

        // Its player is still dead, so nobody sees them standing. This one knows by themself whether they are.
        void Hides(KeptBody body) { if (body.Down && body.Player != mCoop.MyNumber) mCoop.Hide(body.Player, true); }

        // Whoever has it already has put a piece of it somewhere else by now, before it is made here.
        public void Rested(int from, BodyMoves said)
        {
            foreach (var k in mComing) if (k.Is(said.Piece.Player, said.Piece.Number)) foreach (var p in k.Pieces) if (p.Is.Piece.Is(said.Piece) && p.Is.Limbs == said.Limbs && (short)(said.Turn - p.Is.Turn) >= 0) { p.Is = said; p.Mover = (byte)from; return; }
        }

        // Whether that one will be here in a moment, so that what is done to it can wait.
        public bool Comes(int player, int number) => mCoop.Kit.Ready && !mCoop.Suits.Failed && mComing.Any(k => k.Is(player, number));

        // A guest gets them from the host, and has nothing of their own to say about them. Where the host can't, everybody has what they remember.
        bool Waits => !mTold && mCoop.Connected && !mCoop.Session.IsHost && mCoop.Features.IsOn(FeatureId.Bodies) && !mCoop.HostIsWithout(FeatureId.Bodies);

        // ---- Making them

        const float Finds = 3;   // seconds that they wait for this player to be there, or a body could push them before it is known who they are (Under)

        void Again()
        {
            if (mMaking != null || mComing.Count == 0 || Waits || (Doing.MyBody() == null && Time.time < mSince + Finds)) return; var of = mComing[0]; var painted = mCoop.Suits.Ready(of.Player); if (of.Pieces.Length > 0 && !(mCoop.Kit.Ready && painted)) return;   // asked in every frame: the first time starts the painting
            var it = mMaking = new Making { Of = of };
            GoOn(it, () =>
            {
                if (of.Pieces.Length == 0) return;   // a machine has all of it
                var figure = new PlayerBody(mCoop.Kit, mCoop.Kit.Look, mCoop.Moves, of.Player, null, mCoop.Suits.Paint(of.Player), false); it.Figures.Add(Unseen(figure));
                var pose = new BodyPose(); pose.Copy(of.Pose); for (var b = 0; b < Bones.Count; b++) if (Bones.IsFinger(b)) pose.Turn[b] = mCoop.Kit.Body.Standing.Turn[b];   // nobody has said how those were bent
                var stands = new Joints(mCoop.Kit.Body); stands.Set(pose); figure.Show(stands, of.Place, of.Facing);
            });
        }

        static PlayerBody Unseen(PlayerBody figure) { figure.Root.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(figure.Root); return figure; }

        // Does this and then goes on until it lies there, all in the order in which it happened: the wounds of their life, what crushed them, and what was done to the body since. So a suit breaks as it did the first time. An error costs this one body.
        void GoOn(Making it, Action act)
        {
            if (mMaking != it) return;   // the ship is another one by now, or its players are in the Hab
            try
            {
                act();
                var scars = it.Of.Scars;
                while (it.Figures.Count > 0 && (it.Next < scars.Length || !it.Crushed))
                {
                    var crushes = !it.Crushed && (it.Next == scars.Length || scars[it.Next].Wound == 0); if (crushes) it.Crushed = true;
                    if (crushes ? Crushes(it) : Wounded(it, scars[it.Next++])) { mCoop.Wounds.Cuts.Then(() => GoOn(it, () => { })); return; }
                }
                mMaking = null; mComing.Remove(it.Of); Lies(it);
            }
            catch (Exception e) { mCoop.Log.LogWarning("Bodies: that of player " + it.Of.Player + " from before can't be made again: " + e); mMaking = null; mComing.Remove(it.Of); Drop(it); }
        }

        void StopMaking() { var it = mMaking; mMaking = null; if (it != null) Drop(it); }
        static void Drop(Making it) { foreach (var f in it.Figures) f.Destroy(); it.Figures.Clear(); }

        // As Breaks does it to one who has just died. True: it takes a while. What was cut off in their life is no part of this body, and all that is one still.
        bool Crushes(Making it)
        {
            var fate = it.Of.Pieces.Select(p => p.Fate).FirstOrDefault(f => f.Crushed != null); if (fate == null) return false;
            var figure = it.Figures[0]; mCoop.Wounds.Cuts.Broken(() => mMaking == it && !figure.Gone ? figure : null, fate); return true;
        }

        // As Wounds.cs did it to the living one and Do to the dead one. True: it takes a while, and the next one waits for that.
        bool Wounded(Making it, Scar scar)
        {
            var cuts = mCoop.Wounds.Cuts; var all = it.Figures; var cut = scar.Cut;
            if (cut == null)
            {
                var closes = all[0].Opened(scar.Wound); all[0].Patch(scar.Wound); if (closes.Count == 0) return false;
                var whole = all[0]; cuts.Close(() => mMaking == it ? whole : null, closes, scar.Wound); return true;
            }
            var at = cut.At; if (cut.Is == CutKind.Limb && !Wound.Stump(mCoop.Kit.Body, cut.Bone, cut.Way, cut.Away, out at)) return false;
            // A beam can go in beyond the end of a limb that was cut, and then no piece has that place, but only one has the bone.
            var which = scar.Wound > 0 ? 0 : BodyPiece.Which(all.Select(f => f.Look.Is).ToArray(), cut.Bone, at); if (which < 0 && cut.Is == CutKind.Hole) which = all.FindIndex(f => f.Look.Is.Has(cut.Bone)); if (which < 0) return false;
            var figure = all[which]; Func<PlayerBody> who = () => mMaking == it && !figure.Gone ? figure : null;
            Action<BodyLook[]> parts = looks =>
            {
                if (looks == null || who() == null) return; var keep = Mathf.Max(0, Array.FindIndex(looks, l => l.Is.Has(Bones.Pelvis)));
                for (var i = 0; i < looks.Length; i++) if (i != keep) all.Add(Unseen(figure.Sibling(looks[i]))); figure.Wear(looks[keep]);
            };
            switch (cut.Is)
            {
                case CutKind.Hole:
                    var number = scar.Wound > 0 ? scar.Wound : ShapePart.Never; figure.Pierce(number, cut.Bone, at, cut.Way); if (!Ends.Holes(Ends.Level)) return false;
                    cuts.Hole(who, cut.Bone, HitRules.Before(at, cut.Way), cut.Way, Wounds.HoleSize, number); return true;
                case CutKind.Limb when scar.Wound > 0:
                    figure.Lose(cut.Bone, at, cut.Way, scar.Wound); cuts.Off(who, cut.Bone, cut.Way, cut.Away, scar.Wound, look => { if (look != null && who() != null) all.Add(Unseen(figure.Sibling(look))); }); return true;
                case CutKind.Limb: cuts.Limp(who, cut.Bone, cut.Way, cut.Away, parts); return true;
                case CutKind.InTwo: cuts.InTwo(who, cut.Pose, cut.Way, cut.Away, null, parts); return true;
                case CutKind.Torn: cuts.Torn(who, cut.Torn, parts); return true;
                default: all.RemoveAt(which); figure.Destroy(); return false;   // a machine has it
            }
        }

        // All its wounds are made. What the record has no place for isn't there any more: a limb of somebody who lived on is one piece of all that came out, and the rest was never dead.
        void Lies(Making it)
        {
            var of = it.Of; var remains = of.Remains;
            if (of.Limb && !of.Old) { if (mLives.TryGetValue(of.Player, out var life)) remains = life; else mLives.Add(of.Player, remains); }   // it goes with that player's body once they die
            var dead = new DeadBody(of.Player, remains, of.Limb) { Old = of.Old, Again = true, Cuts = of.Cuts, Holes = of.Holes, Stood = of.Pose, Place = BodyMeshes.V(of.Place), Facing = BodyMeshes.V(of.Facing) };
            dead.Scars.AddRange(of.Scars);
            try
            {
                foreach (var piece in of.Pieces)
                {
                    var figure = KeptPiece.Find(it.Figures, f => PieceName.Of(of.Player, of.Number, f.Look.Is), f => new LimpPlan(mCoop.Kit.Body, f.Look.Is, f.Look.Lump).Has, piece.Is); if (figure == null) continue;
                    it.Figures.Remove(figure); var limp = Make(figure, Vector3.zero, Vector3.zero); if (limp.Plan.Has != piece.Is.Limbs) { limp.Destroy(); continue; }
                    dead.Pieces.Add(limp); if (piece.Fate.Any) limp.Become(piece.Fate);   // before it is put where it lies, as that wakes it. It needs no pose: it still stands as it did when it went limp
                    limp.Lies(piece.Is.At, piece.Is.Rests);
                }
            }
            catch { foreach (var piece in dead.Pieces) piece.Destroy(); throw; }
            Drop(it); if (dead.Pieces.Count < of.Pieces.Length) mCoop.Log.LogWarning("Bodies: only " + dead.Pieces.Count + " of " + of.Pieces.Length + " pieces of player " + of.Player + "'s body from before are here again");
            if (dead.Pieces.Count == 0 && !of.Down) return;
            for (var i = 0; i < dead.Pieces.Count; i++) for (var k = i + 1; k < dead.Pieces.Count; k++) Past(dead.Pieces[i], dead.Pieces[k].Touch);
            mAll.Insert(mAll.FindLastIndex(d => d.Again) + 1, dead); Hides(of); foreach (var piece in dead.Pieces) Under(piece);   // before whoever died meanwhile: the oldest goes first
            mCoop.Log.LogInfo("Bodies: player " + of.Player + "'s from before is here again, " + (dead.Limb ? "a limb" : "in " + dead.Pieces.Count) + ", and " + mAll.Count + " are here");
            if (Came != null) Came(dead, of);
        }
    }
}
