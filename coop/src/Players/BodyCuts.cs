// Holes and cuts in bodies that are in the scene. The cutting and all the numbers happen on a second thread, then the new meshes come one in a
// frame, and only when the last is there does the body change, all at once. Until then it looks as before: about 0.1 s for a hole, and 0.2 to 0.4 s
// for a cut in two, where nearly every part of the suit changes. That is for whoever orders the cut to cover, with a flash, blood or the sound of it.
// When cutting the suit fails on this PC, the pieces are there all the same: the suit as it was, with the rest of the body drawn in to where each piece ends (BodyPiece).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace ShipCoop
{
    public sealed class BodyCuts
    {
        readonly BodyKit mKit; readonly Journal mLog;
        readonly Queue<IEnumerator> mWaiting = new Queue<IEnumerator>();   // one after the other: the second hole in a body has to know about the first
        readonly List<BodyPart> mNew = new List<BodyPart>();               // made for the cut that is being worked on, and not on a body yet
        Steps mNow;
        BodyLook mHeld;                      // the look that is being cut: it stays until the new one is on, whatever else happens to the body
        Action<BodyLook[]> mTold;            // who waits for the pieces, until they have been told

        readonly CutInsides mInsides;        // what comes after a cut: bones and organs in its ends
        public BodyCuts(BodyKit kit, Journal log) { mKit = sKit = kit; mLog = log; mInsides = new CutInsides(kit, log); ThreadPool.QueueUserWorkItem(_ => { try { sPainted = Tissues.Paint(); } catch (Exception) { } }); Coats.Prepare(kit); }   // without it, it is painted when it is needed
        static volatile Flesh.Picture sPainted; static BodyKit sKit;

        public bool Busy => mNow != null || mWaiting.Count > 0;
        public bool Filling => mInsides.Busy;   // for tests
        public bool Fails;                   // for trying out what is shown then: every cut fails

        // What a cut laid open looks like on this PC, on this player's body or on a piece of it. Flesh has a picture (Tissues.cs), the others are plain. The pink suit gets
        // light grey cloth, as pink would look like flesh.
        static Material sFlesh, sBurnt, sCap; static readonly Material[] sCloth = new Material[Avatar.Suits.Length]; static readonly int sPink = Array.IndexOf(Avatar.SuitNames, "pink");
        public static Material End(bool patched, int player)
        {
            switch (Ends.Of(Ends.Level, patched))
            {
                case CutEnd.Cap: return Grey;
                case CutEnd.Flesh: return sFlesh != null ? sFlesh : (sFlesh = Fleshy());
                case CutEnd.Burnt: return sBurnt != null ? sBurnt : (sBurnt = Plain("burnt cloth", new Color(0.03f, 0.03f, 0.03f), 0.1f));
                default:
                    var suit = player >= 0 && player < sCloth.Length ? player : 0;
                    return sCloth[suit] != null ? sCloth[suit] : (sCloth[suit] = Plain("cloth", suit == sPink ? new Color(0.7f, 0.7f, 0.7f) : Color.Lerp(Avatar.Suits[suit], Color.black, 0.2f), 0.1f));
            }
        }

        // A patch on the suit, and what it closes. It was a 0.32 grey: beside a suit in the dock's shade that is as dark as a hole.
        public static Material Grey => sCap != null ? sCap : (sCap = Plain("cap", new Color(0.56f, 0.57f, 0.59f), 0.3f));

        // The dark inside of a suit, where its plates or its cloth broke.
        static Material sLining; public static Material Lining => sLining != null ? sLining : (sLining = Plain("lining", new Color(0.035f, 0.035f, 0.04f), 0.1f));

        // What is under the paint of a plate, along its breaks: a dark primer, as on the pictures that the owner said yes to (2026-12-30). One sees the breaks by their steps, so they don't have to be pale.
        static Material sBare; public static Material Bare => sBare != null ? sBare : (sBare = Plain("bare edge", new Color(0.23f, 0.19f, 0.17f), 0.35f));

        // It was a plain 0.30 red: almost black in the dock's shade, as that is only 7% of the light, and pale brown where a lamp shone on it, as it was too smooth (run 133).
        static Material Fleshy()
        {
            // The game has HDRP/Lit twice, and the one that Plain finds may lack the kind with bumps and wetness. Unity then draws without them and says nothing. The
            // suits are drawn with that kind, so the flesh starts from a material of theirs.
            var all = (sKit?.Materials ?? new Material[0]).Where(o => o != null).ToArray();
            var suit = all.Where(o => o.shader.name == "HDRP/Lit" && o.IsKeywordEnabled("_NORMALMAP") && o.IsKeywordEnabled("_MASKMAP") && !NotFlesh.Any(o.IsKeywordEnabled)).OrderBy(o => o.shaderKeywords.Length).FirstOrDefault();
            var red = new Color(0.62f, 0.09f, 0.08f); var m = Plain("flesh", red, 0.2f); if (!m.HasProperty("_BaseColorMap")) return m;
            var made = new List<Texture2D>();
            Texture2D Make(string what, byte[] from, bool color)
            {
                var one = new Texture2D(Tissues.Wide, Tissues.High, color ? TextureFormat.RGB24 : TextureFormat.RGBA32, true, !color) { name = "ShipCoop flesh " + what, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; made.Add(one);
                one.SetPixelData(from, 0); one.Apply(true, true); return one;
            }
            try
            {
                var painted = sPainted ?? Tissues.Paint(); var color = Make("color", painted.Color, true);
                if (suit == null) { m.SetTexture("_BaseColorMap", color); m.SetColor("_BaseColor", Color.white); FleshFrom = "the color alone, as no suit material has bumps and wetness: " + string.Join("; ", all.Select(o => o.name + " is " + o.shader.name + " " + string.Join(" ", o.shaderKeywords))); return m; }
                Texture2D bumps = Make("bumps", painted.Bumps, false), wet = Make("wet", painted.Wet, false);
                // Its keywords stay as they are. Everything else that the suit has set is set anew.
                var w = new Material(suit) { name = m.name, hideFlags = HideFlags.HideAndDontSave };
                foreach (var (map, picture) in new[] { ("_BaseColorMap", color), ("_NormalMap", bumps), ("_MaskMap", wet), ("_DetailMap", null), ("_EmissiveColorMap", null) }) if (w.HasProperty(map)) { w.SetTexture(map, picture); w.SetTextureScale(map, Vector2.one); w.SetTextureOffset(map, Vector2.zero); }
                foreach (var (what, to) in new[] { ("_NormalScale", 1f), ("_SmoothnessRemapMin", 0), ("_SmoothnessRemapMax", 1), ("_AORemapMin", 0), ("_AORemapMax", 1), ("_MetallicRemapMin", 0), ("_MetallicRemapMax", 1), ("_Metallic", 0), ("_DetailAlbedoScale", 0), ("_DetailNormalScale", 0), ("_DetailSmoothnessScale", 0) }) if (w.HasProperty(what)) w.SetFloat(what, to);
                w.SetColor("_BaseColor", Color.white); if (w.HasProperty("_EmissiveColor")) w.SetColor("_EmissiveColor", Color.black);
                FleshFrom = "the suit's " + suit.name + ", whose shader is " + (suit.shader == m.shader ? "" : "not ") + "the one found by name, " + string.Join(" ", suit.shaderKeywords); UnityEngine.Object.Destroy(m); return w;
            }
            catch (Exception e) { foreach (var one in made) UnityEngine.Object.Destroy(one); Debug.LogWarning("ShipCoop: the ends of cuts stay plain red, as their picture couldn't be made: " + e); FleshFrom = "nothing, as its picture failed"; }
            return m;
        }
        static readonly string[] NotFlesh = { "_ALPHATEST_ON", "_SURFACE_TYPE_TRANSPARENT" };
        public static string FleshFrom { get; private set; } = "";   // for tests: which material the flesh was made from

        internal static Material Plain(string what, Color color, float smooth)
        {
            var m = new Material(Shader.Find("HDRP/Lit") ?? Shader.Find("Standard")) { name = "ShipCoop " + what, hideFlags = HideFlags.HideAndDontSave };
            foreach (var name in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(name)) m.SetColor(name, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        // who: gives the body when its turn comes, or null when it is gone. A cut that waits before this one may have made two bodies of it, and only the
        // caller knows which of them is meant.
        // Ask Ends.Holes first: with gore off there are none. The line as the bone sees it: Wound.Seen makes that from one in the world. Whoever decides about the hit does so once, and sends bone and line.
        // wound: its number, for PlayerBody.Patch.
        public void Hole(Func<PlayerBody> who, int bone, P3 start, P3 along, float radius, int wound = ShapePart.Never)
        {
            mWaiting.Enqueue(MakeChange(who, "a hole", null, shape => { var made = Wound.Hole(mKit.Body, shape, bone, start, along, radius); return made == null ? null : new[] { made }; }, wound, null));
        }

        // Two things have crushed somebody: what is hard on the suit is broken as far as they went in (Crush.cs). The fate says where they stopped, and how hard it was. Does nothing to a piece that has nothing hard.
        public void Broken(Func<PlayerBody> who, Fate fate)
        {
            mWaiting.Enqueue(MakeChange(who, "a broken suit", null, shape => { var made = Crush.Between(mKit.Body, shape, fate.Crushed, Might.Share(fate.Might)); return made == null ? null : new[] { made }; }, ShapePart.Never, null));
        }

        // A patch kit has closed these (PlayerBody.Opened): grey patches over the holes and a cap over a stump, on the suit. last: the kit's number. What isn't there on this PC, as with gore off, gets none.
        public void Close(Func<PlayerBody> who, List<Opening> closes, int last)
        {
            mWaiting.Enqueue(MakeChange(who, "a patch", null, shape => { var made = SuitPatch.Make(mKit.Body, shape, closes); return made == null ? null : new[] { made }; }, last, null));
        }

        // An arm or a leg of someone who lives on, or of a body. The plane is from Wound.Across, as the one who decides about the hit has sent it. The body itself goes on
        // with a stump. loose: gets what came off, in the same frame, and makes a body of it in the same pose; or null when nothing did,
        // which is so on every PC.
        // since: when a splitsaw made it, as its ends glow then (SawMarks.Hot). The same in Limp and InTwo.
        public void Off(Func<PlayerBody> who, int bone, P3 normal, float away, int wound, Action<BodyLook> loose, float since = ShapePart.Cold)
        {
            mWaiting.Enqueue(MakeChange(who, "a limb", piece => BodyFirst(piece.Off(bone, normal, away)), shape => BodyFirst(Wound.Off(mKit.Body, shape, bone, normal, away)), wound, looks => { if (loose != null) loose(looks == null ? null : looks[0]); }, since));
        }

        // The same for a body that is limp already: a hand may hold what comes off, so both pieces are handed over, as with InTwo. The first is what stays.
        public void Limp(Func<PlayerBody> who, int bone, P3 normal, float away, Action<BodyLook[]> ready, float since = ShapePart.Cold) { mWaiting.Enqueue(MakePieces(who, "a limb", piece => BodyFirst(piece.Off(bone, normal, away)), shape => BodyFirst(Wound.Off(mKit.Body, shape, bone, normal, away)), ready, since)); }

        static T[] BodyFirst<T>(T[] two) { return two == null ? null : new[] { two[1], two[0] }; }

        // pose: how the body stood, from whoever decides; every PC needs the same. The plane is in the body's own space. first: which bones go with the piece
        // that lies along normal, or null to work it out. ready: gets that piece and the other one, makes a body of each and takes the old one away, all in that
        // frame. The Lump of a look says which bones that piece has, and which hang together. ready gets null when the plane only grazes, which is so on every PC, or when
        // the body is gone.
        public void InTwo(Func<PlayerBody> who, BodyPose pose, P3 normal, float away, bool[] first, Action<BodyLook[]> ready, float since = ShapePart.Cold)
        {
            var stood = new BodyPose(); stood.Copy(pose);
            mWaiting.Enqueue(MakePieces(who, "a cut in two", piece => piece.InTwo(stood, normal, away, first), shape => Wound.InTwo(mKit.Body, shape, stood, normal, away, first), ready, since));
        }

        // Limbs torn off at some of the joints in Wound.Tears. The first piece is the one with the pelvis.
        public void Torn(Func<PlayerBody> who, int[] joints, Action<BodyLook[]> ready) { mWaiting.Enqueue(MakePieces(who, "torn limbs", piece => piece.Torn(joints), shape => Wound.Torn(mKit.Body, shape, joints), ready)); }

        // What is no cut, and yet has to come after those that were asked for before it.
        public void Then(Action act) { mWaiting.Enqueue(Once(act)); }
        static IEnumerator Once(Action act) { act(); yield break; }

        // Once in each frame.
        public void Update()
        {
            if (mNow == null) { if (mWaiting.Count == 0) { mInsides.Update(); return; } mNow = new Steps(mWaiting.Dequeue()); }
            try { if (mNow.Run()) return; }
            catch (Exception e) { mLog.LogWarning("Couldn't cut a body: " + e); }
            // The end, good or bad. What isn't on a body by now never will be.
            foreach (var p in mNew) p.Destroy();
            mNew.Clear(); mNow = null;
            if (mHeld != null) { mHeld.Leave(); mHeld = null; }
            var told = mTold; mTold = null; if (told == null) return;
            try { told(null); } catch (Exception e) { mLog.LogWarning("After a cut that made no pieces: " + e); }
        }

        // The body, held as it looks now. Null when it is gone.
        PlayerBody Take(Func<PlayerBody> who, string what)
        {
            var body = who(); if (body == null || body.Gone) { mLog.LogInfo("Too late for " + what + ": that body is gone"); return null; }
            mHeld = body.Look; mHeld.Use(); return body;
        }

        // The body stays the same one and looks different. parts: what it is afterwards, and then what came off; null for a hole, which takes nothing away. cut: the same for its suit.
        IEnumerator MakeChange(Func<PlayerBody> who, string what, Func<BodyPiece, IList<BodyPiece>> parts, Func<BodyShape, IList<Wounded>> cut, int wound, Action<BodyLook[]> ready, float since = ShapePart.Cold)
        {
            mTold = ready; var body = Take(who, what); if (body == null) yield break;
            var was = mHeld; var into = parts == null ? new[] { was.Is } : parts(was.Is); if (into == null) yield break;
            var looks = new BodyLook[into.Count]; if (!was.StandsIn) yield return Try(what, Change(was, body.By == SeenBy.Alive, what, cut, wound, since, into, looks));
            if (was.StandsIn && parts == null) mLog.LogInfo("The suit shows nothing of " + what + ", as it couldn't be cut before");
            if (looks[0] == null) { if (parts == null) yield break; StandIn(was, into, looks); }   // nobody can touch a hole, so that one is just missing here
            if (body.Gone || who() != body) yield break;   // it is gone, or they have a new spare
            if (body.Look != was) { mTold = null; mWaiting.Enqueue(MakeChange(who, what, parts, cut, wound, ready, since)); yield break; }   // it looks different by now, so this has to be made in that
            try { body.Wear(looks[0]); }
            catch (Exception e) when (parts != null && !looks[0].StandsIn) { Failed(what, e); StandIn(was, into, looks); body.Wear(looks[0]); }
            mInsides.Add(looks);
            if (looks.Length == 1) { mNew.Clear(); yield break; }
            looks[1].Use(); mNew.Clear(); mTold = null;
            try { ready(new[] { looks[1] }); } finally { looks[1].Leave(); }
        }

        IEnumerator Change(BodyLook was, bool own, string what, Func<BodyShape, IList<Wounded>> cut, int wound, float since, IList<BodyPiece> into, BodyLook[] looks)
        {
            IList<Wounded> made = null; ReadyMesh[] whole = null, seen = null, cast = null, off = null;
            yield return BodyMeshes.Aside(what, () =>
            {
                made = cut(was.Shape); if (made == null && into.Count == 1) return;   // a hole that hits nothing
                Fit(made, into);
                foreach (var m in made) for (var p = was.Shape.Parts.Length; p < m.Shape.Parts.Length; p++) m.Shape.Parts[p].Wound = wound;
                CutHeat.Light(mKit.Body, made, was.Shape.Parts.Length, since);
                whole = BodyMeshes.Ready(made[0].Shape.Whole(made[0].Same)); if (made.Count > 1) off = BodyMeshes.Ready(made[1].Shape.Whole(made[1].Same));
                if (!own) return;
                OwnView.Take(made[0].Shape, mKit.EyesInSuit, out var s, out var c, made[0].Same); seen = BodyMeshes.Ready(s); cast = BodyMeshes.Ready(c);
            });
            if (made == null) yield break;

            var look = Cut(was, made[0], into[0]); yield return Make(whole, look.Whole);
            // The figure for the others too, although nobody here sees it yet: it is what lies there when this player dies.
            if (own) { look.Seen = Same(was.Seen, made[0]); look.Cast = Same(was.Cast, made[0]); yield return Make(seen, look.Seen); yield return Make(cast, look.Cast); }
            if (off != null) { var loose = Cut(was, made[1], into[1]); yield return Make(off, loose.Whole); looks[1] = loose; }
            looks[0] = look;
        }

        IEnumerator MakePieces(Func<PlayerBody> who, string what, Func<BodyPiece, IList<BodyPiece>> parts, Func<BodyShape, IList<Wounded>> cut, Action<BodyLook[]> ready, float since = ShapePart.Cold)
        {
            mTold = ready; var body = Take(who, what); if (body == null) yield break;
            var was = mHeld; var into = parts(was.Is); if (into == null) yield break;
            var looks = new BodyLook[into.Count]; if (!was.StandsIn) yield return Try(what, Pieces(was, what, cut, since, into, looks));
            if (looks.Contains(null)) StandIn(was, into, looks);
            if (body.Gone || who() != body) yield break;
            if (body.Look != was) { mTold = null; mWaiting.Enqueue(MakePieces(who, what, parts, cut, ready, since)); yield break; }
            foreach (var l in looks) l.Use();   // so that nothing goes when the old body does
            mNew.Clear(); mTold = null;
            try { ready(looks); mInsides.Add(looks); } finally { foreach (var l in looks) l.Leave(); }
        }

        IEnumerator Pieces(BodyLook was, string what, Func<BodyShape, IList<Wounded>> cut, float since, IList<BodyPiece> into, BodyLook[] looks)
        {
            IList<Wounded> made = null; ReadyMesh[][] meshes = null;
            yield return BodyMeshes.Aside(what, () => { made = cut(was.Shape); Fit(made, into); CutHeat.Light(mKit.Body, made, was.Shape.Parts.Length, since); meshes = made.Select(m => BodyMeshes.Ready(m.Shape.Whole(m.Same))).ToArray(); });
            for (var i = 0; i < made.Count; i++) { var look = Cut(was, made[i], into[i]); yield return Make(meshes[i], look.Whole); looks[i] = look; }
        }

        // The message says which pieces there are. A suit that came apart in another way is as good as none.
        static void Fit(IList<Wounded> made, IList<BodyPiece> into)
        {
            if (made == null || made.Count != into.Count) throw new InvalidOperationException((made == null ? "no" : made.Count.ToString()) + " pieces instead of " + into.Count);
            for (var i = 0; i < made.Count; i++) for (var b = 0; b < Bones.Count; b++) if (made[i].Shape.Has(b) != into[i].Has(b)) throw new InvalidOperationException("piece " + i + " and " + Bones.Names[b] + " don't belong together");
        }

        // Cutting is the one thing here that can go wrong, and everything goes on after it.
        IEnumerator Try(string what, IEnumerator cutting)
        {
            var steps = new Steps(cutting);
            while (true)
            {
                var more = false; try { if (Fails) throw new InvalidOperationException("on purpose"); more = steps.Run(); } catch (Exception e) { Failed(what, e); }
                if (!more) yield break;
                yield return null;
            }
        }

        void Failed(string what, Exception why)
        {
            mLog.LogWarning("Couldn't make " + what + ": " + why);
            foreach (var p in mNew) p.Destroy(); mNew.Clear();
        }

        static void StandIn(BodyLook was, IList<BodyPiece> into, BodyLook[] looks) { for (var i = 0; i < looks.Length; i++) looks[i] = was.Instead(into[i]); }

        static BodyLook Cut(BodyLook was, Wounded made, BodyPiece piece) { return new BodyLook { Shape = made.Shape, Whole = Same(was.Whole, made), Is = piece, Cut = piece }; }

        static List<BodyPart> Same(List<BodyPart> was, Wounded made) { return was.Where(p => p.Part < made.Same.Length && made.Same[p.Part]).ToList(); }

        IEnumerator Make(ReadyMesh[] meshes, List<BodyPart> into)
        {
            foreach (var m in meshes) { var p = m.Make(mKit.Binds); mNew.Add(p); into.Add(p); yield return null; }
        }
    }
}
