// What cutters do to bodies, as it is seen on this PC. The living are cut when a message says so: Hole, Limb, Dies, Patched, NewLife. What that costs them isn't decided here. The dead are cut by this
// player's own cutter, as long as nobody else sees them (Bodies.cs). How it looks: the gore setting (Gore.cs), which changes nothing else.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using BepInEx.Configuration;
using UnityEngine;

namespace ShipCoop
{
    public enum WoundKind : byte { Hole, Limb, InTwo, Torn }

    // What was just done to a body, for whoever makes it seen and heard (Wounds.Told). At the moment of the wound and at every gore level: the pieces follow a little later (BodyCuts).
    public struct FreshWound
    {
        public WoundKind Is;
        public int Player, Number;   // Number: as in Wounds.Hole and Limb. For the dead another one for each wound
        public bool Dead, Own;       // Own: this player's own living body
        public int Bone; public PlayerBody Body;   // the bone with the hole, or the one that is left beside the cut, and whose
        public Transform On;         // that bone as it is now. Later the wound can be on another piece: ask Wounds.Where each time
        public Vector3 At, Out;      // in the space of that bone: the middle of the hole or the cut, and out of the body from there
        internal Vector3? Asked;     // for a hole: the place that Wounds.Where asks about, as At can lie beyond the end of a limb that was cut
        public Vector3 Speed;        // of the body, in the world, in m/s. Nothing for a hole in another player: nobody says it
    }

    // Where a wound is by now (Wounds.Where). Nearly always on the bone that it was made in. After a cut in two through that limb it can be on the half without the bone, and then it goes along with the next one, as its
    // skin does (BodyPiece.Keeps). Point and Way take a place and a direction as the wound's own bone sees them, so whoever uses them needn't know.
    public struct WoundPlace
    {
        public PlayerBody Body; public int Bone; public Transform On;   // whose, and the bone that it goes along with
        public Matrix4x4 Seen;                                          // how that one sees the wound's own bone. Nothing changes when it is the same one
        public WoundPlace(PlayerBody body, int bone) { Body = body; Bone = bone; On = body.Bone(bone); Seen = Matrix4x4.identity; }
        public WoundPlace(PlayerBody body, int bone, P3 from, Q4 turned) : this(body, bone) { Seen = Matrix4x4.TRS(BodyMeshes.V(from), BodyMeshes.V(turned), Vector3.one); }
        public Vector3 Point(Vector3 at) => On.TransformPoint(Seen.MultiplyPoint3x4(at));
        public Vector3 Way(Vector3 way) => On.TransformDirection(Seen.MultiplyVector(way));
    }

    public sealed class Wounds
    {
        // Whoever breaks while hearing one of these isn't told again until they ask anew. The others go on.
        public static event Action<FreshWound> Told = w => { };
        public static event Action<int, int> Closed = (player, number) => { };   // a living player's wounds up to this number. All of them in a new life: int.MaxValue
        public static event Action<int, int[]> Healed = (player, numbers) => { };   // exactly these are gone, with the limb that they were in: a living player has a new one

        public static float HoleSize => Dials.Wounds.Hole / 200;   // metres: the radius of what a stinger burns

        readonly Coop mCoop;
        public readonly BodyCuts Cuts; public readonly OwnArms Arms;
        readonly List<Swing> mSwings = new List<Swing>(); bool mBroken;

        // One cut of this player's splitsaw, and what it goes through of those that lie there.
        sealed class Swing { public CutFlash Flash; public float Start; public Swath<DeadBody> Through; }

        public Wounds(Coop coop, ConfigEntry<Gore> level)
        {
            mCoop = coop; Cuts = new BodyCuts(coop.Kit, coop.Log); Arms = new OwnArms(coop.Kit, coop.Log);
            Ends.Level = level.Value; level.SettingChanged += (s, e) => { Ends.Level = level.Value; Repaint(); };
        }

        // Another gore level: all ends that lie open look different at once. A hole that is there stays, and one that isn't doesn't come.
        void Repaint()
        {
            foreach (var body in Enumerable.Range(0, Session.MaxPlayers).Select(mCoop.FigureOf).Concat(mCoop.Dead.Pieces.Select(p => p.Figure))) if (body != null) body.Repaint();
            Arms.Repaint();
        }

        // ---- The living

        bool Me(int player) { return player == mCoop.MyNumber; }

        // bone, start, along: as Wound.Seen gives them. number: of the wound, one after the other for each player and life. A patch kit closes all up to one.
        // again: this figure is new, and the wound isn't. Then there is no fresh blood, and no limb that drifts off.
        public void Hole(int player, int number, int bone, P3 start, P3 along, bool again = false)
        {
            var body = mCoop.FigureOf(player); if (body == null) return;
            var mine = Me(player) ? Doing.MyBody() : null; var life = body.Life;
            var at = Enters(body, bone, start, along); body.Pierce(number, bone, at, along);
            if (!again) Tell(() => new FreshWound { Is = WoundKind.Hole, Player = player, Number = number, Own = Me(player), Body = body, Bone = bone, On = body.Bone(bone), At = BodyMeshes.V(at), Asked = BodyMeshes.V(body.Look.Is.Within(bone, at)), Out = -BodyMeshes.V(along.Unit), Speed = mine == null ? Vector3.zero : mine.velocity });
            if (!again) body.Flinches(bone, at, along);
            if (Ends.Holes(Ends.Level)) Cuts.Hole(() => body.Life == life ? body : null, bone, start, along, HoleSize, number);
            mCoop.Dead.Note(mCoop.Dead.Scars(player), new Scar { Wound = number, Cut = new BodyCut { Is = CutKind.Hole, Bone = (byte)bone, At = at, Way = along.Unit } });
        }

        // An arm or a leg comes off, by a plane from Wound.Across. speed: the player's, in m/s. Without an own body (OwnBody = false) only the game's arm loses its end, and nothing drifts off here.
        // sawn: a splitsaw did it, so its ends glow.
        public void Limb(int player, int number, int bone, P3 normal, float away, Vector3 speed, bool again = false, bool sawn = false)
        {
            if (mCoop.Kit.Body == null || !Wound.Stump(mCoop.Kit.Body, bone, normal, away, out var at)) return;
            var game = Me(player) ? UnityEngine.Object.FindObjectOfType<GrabController>() : null; var mine = game == null ? null : Doing.MyBody(); var me = mine == null ? null : mine.GetComponentsInChildren<Collider>(true);
            var since = sawn && !again ? SawMarks.Hot() : ShapePart.Cold; if (game != null) Arms.Off(game, player, bone, normal, away, number, since);
            var body = mCoop.FigureOf(player); if (body == null) return; var life = body.Life; var scar = new Scar { Wound = number, Cut = new BodyCut { Is = CutKind.Limb, Bone = (byte)bone, Way = normal, Away = away } };
            body.Lose(bone, at, normal, number, again);   // now: the limb does nothing any more. The rest can take half a second
            if (again) { Cuts.Off(() => body.Life == life ? body : null, bone, normal, away, number, look => { }); mCoop.Dead.Note(mCoop.Dead.Scars(player), scar); return; }
            Tell(() => new FreshWound { Is = WoundKind.Limb, Player = player, Number = number, Own = Me(player), Body = body, Bone = bone, On = body.Bone(bone), At = BodyMeshes.V(at), Out = BodyMeshes.V(normal.Unit), Speed = speed });
            Cuts.Off(() => body.Life == life ? body : null, bone, normal, away, number, look => { if (look != null) mCoop.Dead.Loose(player, body, look, body.Bone(bone).rotation * BodyMeshes.V(normal), speed, me, number); }, since);
            mCoop.Dead.Note(mCoop.Dead.Scars(player), scar);
        }

        // A player has died, as it is shown here: their figure goes limp, with the holes and stumps that it has. Splitsaw: it is cut in two by the plane through at with the normal way. StingerHead: a hole
        // along the line through at. Both as that bone sees them, like in Hole. bone -1, or any other cause: only limp. The others aren't shown again until NewLife, and this player looks out of the body until then.
        // False: there is no body, as this PC can't make one. Said again before NewLife, it does nothing more.
        public bool Dies(int player, HurtCause cause, int bone, P3 at, P3 way)
        {
            if (mCoop.Dead.Fallen(player)) return true; var death = new Death { Player = player, Cause = cause, Bone = bone, At = at, Way = way };
            if (mCoop.Dead.Carried && !Me(player)) { if (mCoop.Dead.Awaits != null) mCoop.Dead.Awaits(death); return true; }   // their own PC says it in a moment, with their pose
            return mCoop.Dead.Fall(death) != null;
        }

        public void Patched(int player, int number)
        {
            var body = mCoop.FigureOf(player);
            if (body != null)
            {
                var closes = body.Opened(number); body.Patch(number); var life = body.Life;
                if (closes.Count > 0) { Cuts.Close(() => body.Life == life ? body : null, closes, number); mCoop.Dead.Note(mCoop.Dead.Scars(player), new Scar { Wound = number }); }   // the same figure also when they die before it is ready: their body has the patches then
            }
            if (Me(player)) Arms.Patch(number);
            Close(player, number);
        }

        readonly HashSet<int>[] mWithOld = Enumerable.Range(0, Session.MaxPlayers).Select(p => new HashSet<int>()).ToArray();   // for each player: the wounds that went with a limb which they have a new one of

        // Where a wound is by now: on whichever piece of the body has that place. A later cut or a hand can change it, so ask in every frame. Null when nobody has it: the limb was closed or
        // is gone with its body, or, for a moment, a player's figure is just becoming their dead body.
        public WoundPlace? Where(FreshWound wound)
        {
            var body = wound.Body; if (body == null || body.Gone) return null; var at = BodyMeshes.P(wound.Asked ?? wound.At);
            if (body == mCoop.FigureOf(wound.Player) && (wound.Dead || !mWithOld[wound.Player].Contains(wound.Number)) && body.Look.Is.Holds(wound.Bone, at) > 0) return new WoundPlace(body, wound.Bone);
            return mCoop.Dead.Where(body, wound.Player, !wound.Dead, wound.Bone, at);
        }

        // Blood and sounds must never stop a wound, nor each other.
        internal void Tell(Func<FreshWound?> made)
        {
            FreshWound wound;
            try { var one = made(); if (one == null) return; wound = one.Value; } catch (Exception e) { mCoop.Log.LogWarning("A wound neither bleeds nor sounds: " + e); return; }
            foreach (var hears in Told.GetInvocationList()) try { ((Action<FreshWound>)hears)(wound); } catch (Exception e) { Told -= (Action<FreshWound>)hears; mCoop.Log.LogWarning("Somebody who hears of wounds isn't told any more: " + e); }
        }
        void Close(int player, int number)
        {
            foreach (var hears in Closed.GetInvocationList()) try { ((Action<int, int>)hears)(player, number); } catch (Exception e) { Closed -= (Action<int, int>)hears; mCoop.Log.LogWarning("Somebody who hears of closed wounds isn't told any more: " + e); }
        }

        // Where a beam goes into a body, as that bone sees it. When that can't be worked out: where the beam is nearest to the bone.
        internal P3 Enters(PlayerBody body, int bone, P3 start, P3 along)
        {
            try { return body.Enters(bone, start, along); }
            catch (Exception e) { mCoop.Log.LogWarning("Where a beam goes into a body: " + e); return start - along.Unit * P3.Dot(start, along.Unit); }
        }

        // They have a new spare: whole again.
        public void NewLife(int player)
        {
            try
            {
                var body = mCoop.FigureOf(player); if (body != null) { body.Heal(); body.Hurts.End(); }
                if (Me(player)) Arms.End();
                mCoop.Dead.NewLife(player); mWithOld[player].Clear(); Close(player, int.MaxValue);
            }
            catch (Exception e) { mCoop.Log.LogWarning("Couldn't make player " + player + " whole again: " + e); }
        }

        // They live, and have a new limb from the kiosk. These wounds went with the old one, which belongs to no body any more, as from an earlier life. The figure is whole now: whoever calls this shows the other wounds again, in the
        // same frame. Those bleed on meanwhile.
        public void NewLimb(int player, int[] healed)
        {
            if (mCoop.Dead.Fallen(player)) return;   // or the others would see somebody dead stand there again
            var body = mCoop.FigureOf(player); if (body != null) body.Heal();
            if (Me(player)) Arms.End();
            mCoop.Dead.NewLife(player); mWithOld[player].UnionWith(healed);   // the new limb has their places again, and they don't go on on it (Where)
            foreach (var hears in Healed.GetInvocationList()) try { ((Action<int, int[]>)hears)(player, healed); } catch (Exception e) { Healed -= (Action<int, int[]>)hears; mCoop.Log.LogWarning("Somebody who hears of healed wounds isn't told any more: " + e); }
        }

        // They were shown dead, and no death came of it. Without this their body would stay, and the next one would be their second.
        public void TakeBack(int player) { mCoop.Dead.TakeBack(player); NewLife(player); }

        // ---- In every frame

        public void Update(bool inShip)
        {
            if (!mCoop.Kit.Ready) return;
            Cuts.Update(); Arms.Update();
            if (!inShip) { Arms.End(); mBroken = false; }
            if (!inShip || mBroken || mCoop.Dead.All.Count == 0 || mCoop.Dead.Watching) { mSwings.Clear(); return; }
            try { Stinger(); Saw(); }
            catch (Exception e) { mBroken = true; mCoop.Log.LogWarning("Your cutter goes through the dead without a trace until the next ship: " + e); }
        }

        // ---- This player's own cutter, and the dead. The game's own search for what it hits leaves them out

        // This player has made a cut with the splitsaw. With nobody lying there it has nothing to do here: whoever falls later isn't for this one (Swath). The living are Hitting.cs's.
        public void Swung(CutFlash flash) { if (mCoop.Dead.All.Count > 0) mSwings.Add(new Swing { Flash = flash, Start = Time.time, Through = new Swath<DeadBody>(mCoop.Dead.All) }); }

        // What is under the crosshair (UnderAim.cs) is what is hit. The living are Hitting.cs's.
        void Stinger()
        {
            if (!OwnCutter.StingerAims(out _, out _) || !UnderAim.Stinger(out var on) || on.Dead == null) return;
            OwnCutter.Meets(on.Place);
            var spot = mCoop.Burns.Lying(on.Dead, on.Piece, on.Bone, on.At, on.Dead.Holes < Dials.Bodies.Holes.Whole);
            if (spot != null) mCoop.Dead.Ask(on.Dead, new BodyCut { Is = CutKind.Hole, Bone = (byte)spot.Bone, At = spot.At, Way = on.Along(spot.Bone) });
        }

        static P3 Seen(Transform bone, P3 place) { return BodyMeshes.P(Quaternion.Inverse(bone.rotation) * (BodyMeshes.V(place) - bone.position)); }
        static P3 Along(Transform bone, P3 way) { return BodyMeshes.P(Quaternion.Inverse(bone.rotation) * BodyMeshes.V(way)); }
        static P3 P(Vec v) { return new P3(v.X, v.Y, v.Z); }

        void Saw()
        {
            if (mSwings.Count == 0) return;
            var muzzle = OwnCutter.Muzzle(true); var looks = OwnCutter.SawLooks(out _, out var walls); if (muzzle == null || looks == null) { mSwings.Clear(); return; }
            for (var i = mSwings.Count - 1; i >= 0; i--)
            {
                var swing = mSwings[i]; var part = Mathf.Clamp01((Time.time - swing.Start) / swing.Flash.Seconds); var from = BodyMeshes.P(LynxCameraController.MainCameraTransform.position);   // the cut is where the line on the screen is
                var two = new[] { new Sweep(from, P(swing.Flash.FromA), P(swing.Flash.ToA)), new Sweep(from, P(swing.Flash.FromB), P(swing.Flash.ToB)) };
                foreach (var body in mCoop.Dead.All.ToArray())
                {
                    var left = swing.Through.Left(body, out var came); if (came) Say(swing, body, "came");
                    if (!left || body.Cuts >= Dials.Bodies.Cuts.Whole) continue;
                    var hits = body.Pieces.SelectMany(p => Hits(p, two, looks.Range, muzzle.Value, walls)).ToList(); if (hits.Count > 0) OwnCutter.Cuts();
                    var first = swing.Through.Meets(body, hits.Select(h => h.When).ToArray(), part); if (first < 0) continue;
                    var piece = hits[first].Piece; Say(swing, body, "is cut"); Cut(body, piece, hits.Where(h => h.Piece == piece).ToList());
                }
                if (swing.Through.Over(part)) mSwings.RemoveAt(i);
            }
        }

        // For the log: how long a swing takes, and how late a death arrives in it, is nowhere else to be seen.
        void Say(Swing swing, DeadBody body, string what) { mCoop.Log.LogInfo("Bodies: " + (body.Limb ? "a limb" : "the body") + " of player " + body.Player + " " + what + " " + (Time.time - swing.Start).ToString("F2") + " s into a swing of " + swing.Flash.Seconds.ToString("F2") + " s with this player's splitsaw"); }

        struct Hit { public LimpBody Piece; public LimpHull Hull; public float When; public P3 At, Normal; }

        // All that the whole cut will go through, if nothing moves until then: that is less than a second.
        static List<Hit> Hits(LimpBody piece, Sweep[] two, float range, Vector3 muzzle, int walls)
        {
            var all = new List<Hit>();
            foreach (var hull in piece.Plan.Lines)
            {
                piece.Stands(hull, out var a, out var b);
                foreach (var sweep in two) if (sweep.Through(a, b, hull.Radius, range, out var when, out var at) && !Physics.Linecast(muzzle, BodyMeshes.V(at), walls, QueryTriggerInteraction.Ignore)) all.Add(new Hit { Piece = piece, Hull = hull, When = when, At = at, Normal = sweep.Normal });
            }
            return all;
        }

        // Through the trunk or the head: in two, along the whole plane. Otherwise each arm and leg that it goes through comes off, where it is nearest to the body.
        void Cut(DeadBody body, LimpBody piece, List<Hit> hits)
        {
            var more = false; var trunk = hits.FindIndex(h => h.Hull.Limb <= Limbs.Head);
            if (trunk >= 0) InTwo(piece, body, hits[trunk], false);
            else foreach (var limb in hits.GroupBy(h => Bones.Limb(h.Hull.Bone)))
            {
                var hit = limb.OrderBy(h => h.Hull.Bone).First(); var bone = hit.Hull.Bone; var t = piece.Figure.Bone(bone); var normal = Along(t, hit.Normal);
                if (Wound.Across(mCoop.Kit.Body, piece.Figure.Look.Shape, ref bone, Seen(t, hit.At), ref normal, out var away)) mCoop.Dead.Ask(body, new BodyCut { Is = CutKind.Limb, Bone = (byte)bone, Way = normal.Unit, Away = away / normal.Length, Same = more });
                else { InTwo(piece, body, hit, more); break; }   // at the shoulder or the hip
                more = true;
            }
        }

        void InTwo(LimpBody piece, DeadBody body, Hit hit, bool same)
        {
            var pose = piece.Pose(out var place, out var facing); var normal = BodyMeshes.P(Quaternion.Inverse(facing) * BodyMeshes.V(hit.Normal));
            normal = normal.Unit;
            mCoop.Dead.Ask(body, new BodyCut { Is = CutKind.InTwo, Bone = (byte)hit.Hull.Bone, At = Seen(piece.Figure.Bone(hit.Hull.Bone), hit.At), Way = normal, Away = P3.Dot(normal, BodyMeshes.P(Quaternion.Inverse(facing) * (BodyMeshes.V(hit.At) - place))), Pose = pose, Same = same });
        }
    }
}
