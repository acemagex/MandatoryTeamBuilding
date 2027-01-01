// What a blow does to a player, for everybody to see: the body closes round the place that was struck (Core\Body\Thud.cs), and bits of suit and blood fly off (OurBlood). Both by the same strength, from the speed.
// The one it happens to says so (HurtNews), and every PC shows it, with its own gore level. What flies off without that comes with B8a.
//   Knocked: every hard touch of this player, also one that costs nothing. In Free Play none costs anything, so there it is the only one that says so.
//   Shoved:  another player's throw or push, before anything is hit: the body bends, and nothing flies.
//   Take:    what cost health: a blast, and a knock that didn't come by Knocked.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    static class Debris
    {
        const float Loose = 0.3f;                // of the speed of the blow: less than this is left of it after the hull
        const float Softest = 3;                 // m/s: less than this says nothing to anybody. Players touch things all the time
        const float Feet = 1.2f;                 // metres from the place that was struck to the feet
        const float Heavy = 100;                 // kg: from here on a loose part strikes like the hull, as in the game. A light one hardly moves anybody
        const double Same = 0.5;                 // seconds between a knock and what the game takes for it

        static Coop Coop => Coop.Instance;
        static readonly HurtsOut sOut = new HurtsOut();
        static readonly System.Random sSeeds = new System.Random();
        struct Late { public int Player; public double Came; public HurtNews News; }
        static readonly List<Late> sLate = new List<Late>();
        static float sKnock, sHard; static bool sTold; static double sKnockAt = double.MinValue;   // the last knock: m/s, how hard the thing was, and whether it was said
        public static int Shown; public static float Deep;   // for tests. Deep: metres that the game's own place of the last knock lay behind the surface, or -1 when no surface was found there
        static readonly Fuse sFuse = new Fuse(FeatureId.Harm);   // these are only looks: what hurts, and who threw whom, goes on without them
        static bool On => Harm.Able && !sFuse.Blown;

        // Where this player's eyes are, seen from their body, and which way they look. The camera itself is drawn up to a step behind the body, so at 10 m/s a place that is measured from it can be 20 cm too far away.
        // And the game puts it where the body is drawn only after every Update (Cinemachine, in LateUpdate). Here it still stands where the body was drawn in the frame before, so that is what it is measured from. Until 1 January 2027 it was measured from where
        // the body is drawn now: then the eyes seemed to be as far behind as the player flies in a frame, 10 cm at 8.6 m/s with 83 frames a second, and the wall that they bend at stood up to that much in the hull (run 226).
        static Vector3 sArm, sDrawn; static Quaternion sTurn, sDrawnTurn; static bool sKnown; static int sSeen;
        static void See()
        {
            var body = Doing.MyBody(); var eyes = LynxCameraController.MainCameraTransform; if (body == null || eyes == null) { sKnown = false; return; }
            Vector3 at = body.transform.position; var turn = body.transform.rotation; if (!sKnown || sSeen != Time.frameCount - 1) { sDrawn = at; sDrawnTurn = turn; }   // nothing is known of the frame before
            var back = Quaternion.Inverse(sDrawnTurn); sArm = back * (eyes.position - sDrawn); sTurn = back * eyes.rotation; sDrawn = at; sDrawnTurn = turn; sSeen = Time.frameCount; sKnown = true;
        }
        static bool Eyes(out Vector3 at, out Quaternion view)
        {
            var body = Doing.MyBody(); at = body == null ? Vector3.zero : body.position + body.rotation * sArm; view = body == null ? Quaternion.identity : body.rotation * sTurn; return body != null && sKnown;
        }

        // How hard something strikes, 0 to 1. What can't be moved counts like the hull, as in the game, but not our own dead: somebody else may be moving those. Only the shapes of a dead body have its layer, not what moves them.
        public static float Hard(Collider thing)
        {
            var all = thing == null ? null : thing.attachedRigidbody; return all == null || (all.isKinematic && thing.gameObject.layer != LimpBody.Layer) ? 1 : Mathf.Clamp01(all.mass / Heavy);
        }

        static void Failed(Exception e) { if (sFuse.Blow()) Coop.Log.LogWarning("Harm: the body doesn't bend by a blow, until the next ship: " + e); }

        static Vec V(Vector3 v) => new Vec(v.x, v.y, v.z);
        static Vector3 U(Vec v) => new Vector3(v.X, v.Y, v.Z);

        // Before the game takes it. pushed: they were thrown, pushed or in a blast not long ago.
        public static void Knocked(Collision hit, bool pushed)
        {
            if (!On) return;
            try
            {
                var way = hit.relativeVelocity;   // where it pushes the player
                var full = way.magnitude; if (!(full >= Softest) || hit.contactCount == 0) return;
                float hard = Hard(hit.collider), speed = full * hard; var tells = speed >= Softest;
                var now = Session.Now; if (now - sKnockAt > Same || full > sKnock) { sKnock = full; sHard = hard; sTold = tells; sKnockAt = now; }
                if (tells) Say(HurtCause.Impact, Surface(hit), way, speed, 0, pushed, now);
            }
            catch (Exception e) { Failed(e); }
        }

        // Where the thing's surface is, on the line from the eyes to the place that the game names. That one can lie in the hull: the game moves a player by 17 cm in a step at 8.6 m/s, and their ball can be in there for one.
        // A body that bends at such a place stands in the hull itself (run 226: 7 to 9 cm at 10 m/s).
        static Vector3 Surface(Collision hit)
        {
            var named = hit.GetContact(0).point; Deep = -1; if (hit.collider == null || !Eyes(out var eyes, out _)) return named;
            var way = named - eyes; if (!hit.collider.Raycast(new Ray(eyes, way), out var met, way.magnitude)) return named;
            Deep = Vector3.Distance(met.point, named); return met.point;
        }

        // way: where they are sent. speed: m/s that they get by it.
        public static void Shoved(Vector3 way, float speed) { if (On && speed >= Softest) try { Say(HurtCause.Impact, null, way, speed, 0, true, Session.Now); } catch (Exception e) { Failed(e); } }

        // Every hurt of this player comes here.
        public static void Take(Hurt hurt)
        {
            var hit = hurt.Last == HurtCause.Impact; var blast = hurt.Cause == HurtCause.Explosion || hurt.Cause == HurtCause.Reactor; if ((!hit && !blast) || !On) return;
            try
            {
                // The game takes a knock for its full speed, however light the thing was. One that was said already only gets what it cost, if it still waits. Mostly it has gone by then, as the game works off what hurts only every few frames.
                var same = hit && Session.Now - sKnockAt < Same && sKnock > hurt.Strength - 0.5f; if (same && sTold) { sOut.Costs(hurt.Lost); return; }
                if (Eyes(out var eyes, out var view)) Say(hurt.Cause, hurt.Placed ? U(hurt.At) : eyes + view * new Vector3(0, -0.4f, 0), U(hurt.Way), hit ? hurt.Strength * (same ? sHard : 1) : 0, hurt.Lost, blast || hurt.By != Hurt.Nobody, hurt.When);   // a blast is everywhere: the chest
            }
            catch (Exception e) { Failed(e); }
        }

        // at: in the world, or null for a push.
        static void Say(HurtCause cause, Vector3? at, Vector3 way, float speed, float health, bool pushed, double when)
        {
            if (Coop == null || !Eyes(out var eyes, out var view)) return;
            var back = Quaternion.Inverse(view); var seen = at == null ? Vector3.zero : back * (at.Value - eyes); if (seen.magnitude > 2.5f) return;
            sOut.Add(new HurtNews
            {
                Visit = Coop.Visit, Cause = cause, Pushed = pushed, At = V(seen), Way = V((back * way).normalized), Moving = V(Vector3.ClampMagnitude(Doing.MyBody().velocity, 100)),
                Speed = Mathf.Clamp(speed, 0, 200), Health = Mathf.Clamp(health, 0, 1000), Seed = sSeeds.Next(), When = Coop.SessionTime(when)
            });
        }

        public static void Receive(int from, HurtNews news) { if (sLate.Count < 50) sLate.Add(new Late { Player = from, Came = Session.Now, News = news }); }

        public static void Update() { if (!On) { Drop(); return; } try { See(); Tell(); } catch (Exception e) { Drop(); Failed(e); } }
        static void Drop() { sLate.Clear(); sOut.Clear(); }

        static void Tell()
        {
            var now = Session.Now; var mine = sOut.Next(now);
            if (mine != null)
            {
                // In the world from the body too: from the camera the wall would stand up to 20 cm in front of the hull. The camera only when the blow has just taken the body away.
                var camera = LynxCameraController.MainCameraTransform; if (Eyes(out var at, out var view)) Show(at, view, Coop.Me, mine); else if (camera != null) Show(camera.position, camera.rotation, Coop.Me, mine);
                if (Coop.Session != null && Coop.Visit != 0) Coop.Session.Send(Msg.Hurt, mine.ToBytes());
            }
            // The others are seen a little late, and what happens to them with them.
            for (var i = 0; i < sLate.Count; i++)
            {
                var one = sLate[i]; if (now - one.Came < 0.5 && Coop.ShownOf(one.Player) < one.News.When) continue;
                sLate.RemoveAt(i--);
                var body = Coop.Visible().Contains(one.Player) ? Coop.BodyOf(one.Player) : null; if (body != null) Show(body.position, body.rotation, one.Player, one.News);
            }
        }

        static void Show(Vector3 eyes, Quaternion view, int player, HurtNews news)
        {
            var place = eyes + view * U(news.At); var off = view * U(news.Way); var push = news.Pushes; if (off.sqrMagnitude < 0.5f) off = push ? view * Vector3.forward : (eyes - place).normalized;
            var figure = Coop.FigureOf(player); Shown++;
            // The game takes a player for a ball round the eyes, so where it was touched says which way the thing lies. Sliding along it is a softer blow than flying into it.
            var to = push ? -off : (place - eyes).normalized; var speed = push || to == Vector3.zero ? news.Speed : news.Speed * Mathf.Lerp(0.3f, 1, -Vector3.Dot(off, to));
            // The hull stops them, or gives back a twentieth. Who still moves towards what struck them, or away from it, has a loose part in front of them that goes the same way.
            var along = !push && Mathf.Abs(Vector3.Dot(U(news.Moving), to)) > speed * Loose; if (speed >= Softest) Coop.Log.LogInfo("Blow: player " + player + (push ? " pushed" : "") + " at " + news.Speed.ToString("F1") + " m/s, counts as " + speed.ToString("F1") + ", " + U(news.At).magnitude.ToString("F2") + " m from the eyes, " + (along ? "goes along" : "stays") + ", seen coming " + (figure != null && figure.Motion.Sees));
            if (figure != null && speed > 0) figure.GivesWay(to, speed, push ? (Vector3?)null : place, Vector3.Distance(place, eyes), along);
            if (push) return;
            var down = figure == null ? view * Vector3.down : BodyMeshes.V(figure.Motion.Turned * -P3.Up);
            OurBlood.Hit(place, off, speed, news.Health, news.Pushed, AirAt.Is(place), (uint)news.Seed, U(news.Moving), player, down * Feet);
        }

        public static void Clear() { Drop(); sKnown = false; sKnockAt = double.MinValue; }
    }
}
