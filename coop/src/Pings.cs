// Pointing at parts and places for the others. One ping for each player; it fades by itself.
// It lies over the picture, so a ping can also be seen through walls.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using UnityEngine;

namespace ShipCoop
{
    public sealed class Pings
    {

        public static KeyCode Key = KeyCode.B;   // the game uses the middle mouse button itself, for interacting and throwing

        sealed class One
        {
            public RopeEnd At;
            public float Since;
            public StructurePart Part;
            public Renderer[] Shapes = new Renderer[0];
            public string What = "", Who, Words;   // Words: both together, for the screen
        }

        readonly Dictionary<int, One> mAll = new Dictionary<int, One>();
        readonly Action<Msg, byte[]> mSend;
        readonly Journal mLog;
        float mNext;

        public int Received;   // for tests
        public int Count { get { return mAll.Count; } }
        public bool Has(int player) { return mAll.ContainsKey(player); }
        public string What(int player) { One one; return !mAll.TryGetValue(player, out one) ? "nothing" : one.Part == null ? "a place" : one.Part.name + ", " + one.Shapes.Length + " shapes, called \"" + one.What + "\""; }

        public Pings(Action<Msg, byte[]> send, Journal log) { mSend = send; mLog = log; }

        public void Clear() { mAll.Clear(); }
        public void Remove(int player) { mAll.Remove(player); }
        public void Only(int me) { if (mAll.Count > (mAll.ContainsKey(me) ? 1 : 0)) foreach (var other in mAll.Keys.Where(k => k != me).ToArray()) mAll.Remove(other); }

        // Press: the key went down, and the player is in the game rather than in a menu.
        public void Update(int visit, int me, bool press)
        {
            foreach (var old in mAll.Where(p => Time.realtimeSinceStartup - p.Value.Since > Dials.Pings.Lasts || (p.Value.At.Part != 0 && (p.Value.Part == null || Cutting.Find(p.Value.At.Part) != p.Value.Part))).Select(p => p.Key).ToArray()) mAll.Remove(old);
            if (press && Time.realtimeSinceStartup > mNext) Press(visit, me);
        }

        void Press(int visit, int me)
        {
            var eyes = LynxCameraController.MainCameraTransform;
            if (eyes == null) return;
            mNext = Time.realtimeSinceStartup + 0.2f;
            One mine;
            Vector3 at;
            var part = Aim(eyes, out at);
            if (mAll.TryGetValue(me, out mine) && ((part != null && part == mine.Part) || Vector3.Angle(eyes.forward, Place(mine) - eyes.position) < Dials.Pings.SameSpot))
            {
                mAll.Remove(me);
                mSend(Msg.Mark, new Mark { Visit = visit }.ToBytes());
                Sound("sfx_mech_scanner_toggle");
                return;
            }
            var name = Cutting.NameOf(part);
            if (name != 0) at = part.transform.InverseTransformPoint(at);
            var mark = new Mark { Visit = visit, On = true, At = new RopeEnd { Part = name, Point = new Vec(at.x, at.y, at.z) } };
            Show(me, mark);
            mSend(Msg.Mark, mark.ToBytes());
        }

        // The first thing in the middle of the screen, or a point in front of the player when there is nothing.
        static StructurePart Aim(Transform eyes, out Vector3 at)
        {
            var body = eyes.GetComponentInParent<Rigidbody>();
            foreach (var hit in Physics.RaycastAll(eyes.position, eyes.forward, Dials.Pings.Reach, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (hit.rigidbody != null && hit.rigidbody == body) continue;
                if (hit.collider.GetComponentInParent<Player>() != null) continue;
                // The barge has walls that only stop parts, not the eye.
                if (hit.collider.GetComponentInParent<StructurePart>() == null && LayerMask.LayerToName(hit.collider.gameObject.layer).Contains("Blocker")) continue;
                at = hit.point;
                return hit.collider.GetComponentInParent<StructurePart>();
            }
            at = eyes.position + eyes.forward * Dials.Pings.InAir;
            return null;
        }

        public void Receive(int from, Mark mark)
        {
            Received++;
            if (mark.On) { Show(from, mark); RimLight.Speaks(from, Time.timeAsDouble); } else mAll.Remove(from);
        }

        void Show(int player, Mark mark)
        {
            var part = mark.At.Part == 0 ? null : Cutting.Find(mark.At.Part);
            if (mark.At.Part != 0 && part == null) { mAll.Remove(player); return; }   // just gone here
            mAll[player] = new One
            {
                At = mark.At, Part = part, Since = Time.realtimeSinceStartup, What = NameOf(part),
                Shapes = part == null ? new Renderer[0] : part.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is LineRenderer) && r.GetComponentInParent<StructurePart>() == part).ToArray()
            };
            Sound("sfx_mech_scanner_highlight");
        }

        static void Sound(string name) { Main.EventSystem.Post(MasterSFXEvent.GetEvent(Listening.Id(name))); }

        static Vector3 Place(One one)
        {
            var p = new Vector3(one.At.Point.X, one.At.Point.Y, one.At.Point.Z);
            return one.Part == null ? p : one.Part.transform.TransformPoint(p);
        }

        // ---- Drawing, in the units of the helmet display

        internal static Texture2D Shape(Func<float, float, float> inside)   // how far inside the edge, in pixels
        {
            const int size = 64;
            var made = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++) for (var x = 0; x < size; x++) pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(inside(x + 0.5f - size / 2, y + 0.5f - size / 2)));
            made.SetPixels(pixels);
            made.Apply();
            return made;
        }

        const float Whole = 26;      // the marker, from its middle to its corners

        // A diamond in the colour of the suit with corners around it, or around the whole part when that is larger. Below that: who, what they point at, and how far away it is.
        public void Show(int me, Func<int, string> name)
        {
            if (mAll.Count == 0) return;
            var camera = LynxCameraController.MainCamera;
            if (camera == null) return;
            foreach (var pair in mAll)
            {
                var one = pair.Value;
                if (one.At.Part != 0 && one.Part == null) continue;
                var color = Color.Lerp(Avatar.Suits[pair.Key], Color.white, 0.3f);
                var age = Time.realtimeSinceStartup - one.Since;
                color.a = Mathf.Clamp01((Dials.Pings.Lasts - age) / Mathf.Max(0.01f, Dials.Pings.Fade));
                var who = pair.Key == me ? "You" : name(pair.Key);
                if (one.Words == null || one.Who != who) { one.Who = who; one.Words = one.What == "" ? who : who + ": " + one.What; }
                var place = Place(one); var far = BoxPlaces.Metres(Vector3.Distance(camera.transform.position, place));
                var at = Hud.At(camera, place, out var deep);
                if (!Hud.InPicture(at, deep)) { Hud.Arrow(camera, place, one.Words, far, null, color); continue; }
                Corners(one, camera, at, color);
                var size = 26 + 40 * Mathf.Clamp01(1 - age * 3);   // comes in large
                Hud.Shape(HudShapes.Diamond, at.x - size / 2, at.y - size / 2, size, size, color); Hud.Shape(HudShapes.Dot, at.x - 4, at.y - 4, 8, 8, color);
                var words = new ScreenSpot { X = at.x, Y = at.y + Whole + 10 + Hud.NameHigh };
                Hud.Name(Hud.Free(words, Hud.NameWide(one.Words, null), Hud.NameHigh, false), one.Words, far, null, color);
            }
        }

        static void Corners(One one, Camera camera, Vector2 at, Color color)
        {
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue; var inside = false;
            foreach (var shape in one.Shapes)
            {
                if (shape == null) continue;
                var box = shape.bounds;
                for (var i = 0; i < 8 && !inside; i++)
                {
                    var corner = Hud.At(camera, box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)), out var deep);
                    inside = deep <= 0.05f;   // the player is in the middle of it
                    left = Mathf.Min(left, corner.x); right = Mathf.Max(right, corner.x); top = Mathf.Min(top, corner.y); bottom = Mathf.Max(bottom, corner.y);
                }
            }
            const float gap = 6;
            if (inside || left > right || (left < 0 && right > Hud.Width && top < 0 && bottom > Hud.Height)) { left = right = at.x; top = bottom = at.y; }
            left = Mathf.Min(left - gap, at.x - Whole); right = Mathf.Max(right + gap, at.x + Whole); top = Mathf.Min(top - gap, at.y - Whole); bottom = Mathf.Max(bottom + gap, at.y + Whole);
            Hud.Corners(left, top, right, bottom, Mathf.Clamp(Mathf.Min(right - left, bottom - top) * 0.2f, 10, 40), 3, color);
        }

        // What the game calls a part, in the player's language. Nothing for a place, or when it has no name for it.
        static string NameOf(StructurePart part)
        {
            try
            {
                var info = part == null ? null : part.ObjectInfoAsset; var id = info == null ? null : info.Data.ObjectName;
                return string.IsNullOrEmpty(id) || !Main.Instance.LocalizationService.TryLocalize(id, out var said) || string.IsNullOrEmpty(said) || said.Contains("LocID") ? "" : said;
            }
            catch (Exception) { return ""; }   // the ping is worth more than the name
        }
    }

    sealed class PingsFeature : Feature
    {
        readonly Coop mCoop;
        int mMe;                          // this player's number in them
        public PingsFeature(Coop coop) { mCoop = coop; }
        public override FeatureId Is => FeatureId.Pings;
        public override When Runs => When.InShip;   // also alone, to mark something for yourself
        public override void Receive(Inbox on) { on.Receive(Messages.Mark, (frame, mark) => { if (mCoop.Knows(frame.From)) mCoop.Marks.Receive(frame.From, mark); }); }
        public override void Begin(int visit) { Again(); }
        void Again() { mMe = mCoop.Me; mCoop.Marks = new Pings(mCoop.SendToOthers, mCoop.Log); }

        public override void Update()
        {
            if (mMe != mCoop.Me) Again();   // they are kept by player number
            if (!mCoop.WithOthers) mCoop.Marks.Only(mMe);
            var press = mCoop.TestPing || (Pings.Key != KeyCode.None && !Talk.Typing && Input.GetKeyDown(Pings.Key));
            mCoop.TestPing = false;
            mCoop.Marks.Update(mCoop.Visit, mMe, mCoop.Playing && press);
        }

        public override void Left(int player, bool onPurpose) { mCoop.Marks.Remove(player); }
        public override void Boxes() { if (mCoop.MarksPlaces) mCoop.Marks.Show(mMe, mCoop.NameOf); }
        public override void End() { mCoop.Marks = null; }
    }
}
