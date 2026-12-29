// Who is under the crosshair, and which spot of them. What one sees there is what a stinger's beam meets: the triangle of the suit as it stands on this screen (Core\Body\SuitAim.cs), and not the
// rounded shapes of a limp body.
//
// For this player's stinger it is worked out once in a frame, late: when the camera and everybody are where they will be seen. The beam (Beams.cs), the heat and the hole (Damage\Hitting.cs, Burns.cs,
// Players\Wounds.cs) and the reticle (RedAim.cs) all take it from here, so none of them can say something else than the others.
using System;
using System.Collections.Generic;
using System.Threading;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    // Player: the living one, or -1 for a body that lies there: then Dead and Piece say which. Bone, At: the spot on the resting suit, as that bone sees it, the same on every PC. Place, Way: where it is in the world, and
    // where the line goes, one metre long. Far: how far it is, in metres.
    public struct Under
    {
        public PlayerBody Body; public int Player; public DeadBody Dead; public LimpBody Piece; public int Bone; public P3 At; public Vector3 Place, Way; public float Far;

        // The way as one of that body's bones sees it.
        public P3 Along(int bone) => BodyMeshes.P(Quaternion.Inverse(Body.Bone(bone).rotation) * Way).Unit;
    }

    static class UnderAim
    {
        // ---- This player's stinger

        static ScalpelController sStinger; static LateInFrame sLate; static int sWanted = -9, sLooked = -9; static bool sHas, sTold; static Under sOn;

        // Late in every frame in which this player's stinger is on somebody, with the place: its beam ends there.
        public static Action<Vector3> Met;

        // Whoever has the stinger in hand says so in every frame. It doesn't have to be switched on.
        public static void Watch(ScalpelController stinger)
        {
            sStinger = stinger; sWanted = Time.frameCount; if (Coop.Instance.Kit.Ready) Get(Coop.Instance, Coop.Instance.Kit.Look);   // so that it is ready before anybody comes by
        }

        static void Turn()
        {
            try { if (Time.frameCount <= sWanted + 1) Late(); }
            catch (Exception e) { sHas = false; if (!sTold) Coop.Instance.Log.LogWarning("What is under the crosshair can't be told, so the stinger's beam goes through people: " + e); sTold = true; }   // it may work again in the next frame
            if (sSuits.Count > 0 && Time.unscaledTime > sSuits[0].Used + Keeps) sSuits.RemoveAt(0);
        }

        // On whom it is, and where. Until this frame has had its late turn, that is from the one before.
        public static bool Stinger(out Under on)
        {
            on = sOn; if (!sHas || Time.frameCount > sLooked + 1 || on.Body == null || on.Body.Gone) return false;
            return on.Dead != null || Coop.Instance.FigureOf(on.Player) == on.Body;   // or they have left or died since
        }

        // Works it out, if nobody has in this frame.
        public static void Late()
        {
            if (sLooked == Time.frameCount) return;
            sLooked = Time.frameCount; sHas = false; var coop = Coop.Instance; var eyes = LynxCameraController.MainCameraTransform; if (coop == null || eyes == null || sStinger == null || sStinger.Data == null) return;
            sHas = First(coop, eyes.position, eyes.position + eyes.forward * sStinger.Data.Range, sStinger.Data.LayerMask, out sOn);
            if (sHas && Met != null) Met(sOn.Place);
        }

        // ---- Any line

        public static double Took;             // for tests: milliseconds, the last time that somebody was near the line
        public static int Looked;              // the same: how many triangles of the last suit it was held against
        public static string Wrong;            // for tests: why it goes by the rounded shapes

        // The first one on the way, living or dead, unless something of the ship is before them.
        public static bool First(Coop coop, Vector3 from, Vector3 to, LayerMask walls, out Under on) => First(coop, from, to, out on) && !Physics.Linecast(from, on.Place, walls);

        public static bool First(Coop coop, Vector3 from, Vector3 to, out Under on)
        {
            on = new Under { Player = -1, Way = to - from, Far = (to - from).magnitude }; if (on.Far < 0.001f || !coop.Kit.Ready) return false;
            on.Way /= on.Far; var start = Timing.Start(); var near = false;
            foreach (var id in coop.Visible()) near |= Look(coop, coop.FigureOf(id), id, null, null, from, ref on);
            if (!coop.Dead.Watching) foreach (var dead in coop.Dead.All) foreach (var piece in dead.Pieces) near |= Look(coop, piece.Figure, -1, dead, piece, from, ref on);
            if (near) { Timing.Stop("mod: what is under the crosshair", start); Took = (Timing.Start() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }
            return on.Body != null;
        }

        const float Tall = 1.6f;   // metres: nothing of a body is further from the middle of what is left of it

        // True when it was near enough to be worth a look.
        static bool Look(Coop coop, PlayerBody body, int player, DeadBody dead, LimpBody piece, Vector3 from, ref Under on)
        {
            if (body == null || body.Gone) return false;
            var middle = 0; while (middle < Bones.Count - 1 && !body.Look.Is.Has(middle)) middle++;
            var off = body.Bone(middle).position - from; var along = Vector3.Dot(off, on.Way); if (along < -Tall || along - Tall > on.Far || (off - on.Way * along).sqrMagnitude > Tall * Tall) return false;
            if (!Meets(coop, body, from, on.Way, on.Far, out var spot)) return true;
            on.Body = body; on.Player = player; on.Dead = dead; on.Piece = piece; on.Bone = spot.Bone; on.At = spot.At; on.Place = BodyMeshes.V(spot.Place); on.Far = spot.Far;
            return true;
        }

        static bool Meets(Coop coop, PlayerBody body, Vector3 from, Vector3 way, float reach, out SuitSpot spot)
        {
            var suit = Find(coop, body); if (suit == null) return Rounded(coop, body, from, way, reach, out spot);
            try { var met = suit.Aim.Meets(Stand(coop, body), BodyMeshes.P(from), BodyMeshes.P(way), reach, out spot); Looked = suit.Aim.Looked; return met; }
            catch (Exception e) { Broke(coop, suit, e); return Rounded(coop, body, from, way, reach, out spot); }
        }

        // Where a spot is on this body, as it stands here: another player's beam ends there. bone, at: as in Under.
        public static Vector3 Place(Coop coop, PlayerBody body, int bone, P3 at)
        {
            var suit = Find(coop, body);
            if (suit != null) try { return BodyMeshes.V(suit.Aim.Place(Stand(coop, body), bone, at)); } catch (Exception e) { Broke(coop, suit, e); }
            return body.Bone(bone).TransformPoint(BodyMeshes.V(at));
        }

        // ---- The suits. All bodies without a wound share the kit's, and a wounded one has its own. Getting one ready takes some milliseconds, on another thread

        sealed class Suit { public BodyShape Of; public BodyPiece Is; public PlayerBody By; public SuitAim Aim; public Exception Wrong; public volatile bool Ready; public bool Told; public float Used; }
        static readonly List<Suit> sSuits = new List<Suit>();   // the last used one at the end
        const float Keeps = 10;   // seconds: a wounded suit has tens of megabytes, and nobody else may need it any more

        static Suit Get(Coop coop, BodyLook look)
        {
            var of = look.Shape;
            if (sLate == null) { sLate = new GameObject("ShipCoop aim late") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<LateInFrame>(); sLate.Then = Turn; }
            var i = sSuits.Count - 1; while (i >= 0 && !ReferenceEquals(sSuits[i].Of, of)) i--; Suit suit;
            if (i >= 0) { suit = sSuits[i]; if (i < sSuits.Count - 1) { sSuits.RemoveAt(i); sSuits.Add(suit); } }
            else
            {
                var made = suit = new Suit { Of = of, Is = look.Is }; var skeleton = coop.Kit.Body; sSuits.Add(suit);
                new Thread(() => { try { made.Aim = new SuitAim(of, skeleton); } catch (Exception e) { made.Wrong = e; } made.Ready = true; }) { IsBackground = true, Name = "ShipCoop aim" }.Start();
            }
            suit.Used = Time.unscaledTime; return suit;
        }

        // Null while it isn't ready, and when it can't be.
        static Suit Find(Coop coop, PlayerBody body)
        {
            if (body.Look.StandsIn) { Wrong = "the suit couldn't be cut"; return null; }   // then what is drawn is drawn in to where the body ends
            var suit = Get(coop, body.Look); suit.By = body; if (!suit.Ready) suit = Before(coop, body);
            if (suit == null) { Wrong = "the suit isn't ready"; return null; }
            if (suit.Wrong != null) { Broke(coop, suit, suit.Wrong); return null; }
            Wrong = null; return suit;
        }

        // The suit it had before its newest hole, while the new one is being got ready: only that hole is missing in it. Otherwise the beam's end would jump just when the hole appears. After a cut there is none, as the old one
        // still has what came off. The kit's will do as well for a body that has all its limbs, but no other body's, with holes that this one doesn't have.
        static Suit Before(Coop coop, PlayerBody body)
        {
            Suit kits = null;
            for (var i = sSuits.Count - 1; i >= 0; i--)
            {
                var one = sSuits[i]; if (!one.Ready || one.Wrong != null || !ReferenceEquals(one.Is, body.Look.Is)) continue;
                if (one.By == body) return one;
                if (ReferenceEquals(one.Of, coop.Kit.Look.Shape)) kits = one;
            }
            return kits;
        }

        static void Broke(Coop coop, Suit suit, Exception e)
        {
            suit.Wrong = e; Wrong = e.Message; if (suit.Told) return;
            suit.Told = true; coop.Log.LogWarning("Beams on this suit go by its rounded shapes, up to 20 cm beside what is seen: " + e);
        }

        static readonly Moved[] sMoved = new Moved[Bones.All];

        // How its bones stand here, as the graphics card gets it.
        static Moved[] Stand(Coop coop, PlayerBody body)
        {
            var binds = coop.Kit.Binds;
            for (var b = 0; b < sMoved.Length; b++)
            {
                var m = body.Bone(b).localToWorldMatrix * binds[b];
                sMoved[b] = new Moved { Right = new P3(m.m00, m.m10, m.m20), Up = new P3(m.m01, m.m11, m.m21), Ahead = new P3(m.m02, m.m12, m.m22), At = new P3(m.m03, m.m13, m.m23) };
            }
            return sMoved;
        }

        // ---- Without the suit: by the shapes of a limp body, as the splitsaw does. The spot is then on the shape's skin

        static BodyLook sLook; static LimpPlan sPlan;

        static bool Rounded(Coop coop, PlayerBody body, Vector3 from, Vector3 way, float reach, out SuitSpot spot)
        {
            spot = new SuitSpot(); if (sLook != body.Look) { sPlan = new LimpPlan(coop.Kit.Body, body.Look.Is); sLook = body.Look; }
            P3 start = BodyMeshes.P(from), end = BodyMeshes.P(from + way * reach); LimpHull hull = null; var nearest = 2f;
            foreach (var h in sPlan.Lines)
            {
                var t = body.Bone(sPlan.Bone[h.Limb]);
                if (Struck.Beam(start, end, BodyMeshes.P(t.TransformPoint(BodyMeshes.V(h.From))), BodyMeshes.P(t.TransformPoint(BodyMeshes.V(h.To))), h.Radius, out var far) && far < nearest) { nearest = far; hull = h; }
            }
            if (hull == null) return false;
            var bone = Bones.Worked(hull.Bone); var on = body.Bone(bone); var back = Quaternion.Inverse(on.rotation); P3 along = BodyMeshes.P(back * way), hit = BodyMeshes.P(back * (from + way * (reach * nearest) - on.position));
            var at = Struck.Enters(coop.Kit.Body, sPlan, bone, HitRules.Before(hit, along), along); var place = on.TransformPoint(BodyMeshes.V(at));
            spot = new SuitSpot { Bone = bone, At = at, Place = BodyMeshes.P(place), Far = Vector3.Dot(place - from, way) };
            return true;
        }
    }
}
