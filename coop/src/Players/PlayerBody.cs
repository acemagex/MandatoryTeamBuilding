// One player's body that bends: the bones in the scene and the suit's parts on them. How it moves is worked out in BodyMotion.cs; this only puts it there.
// Shapes and materials alone: no colliders and none of the game's scripts.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShipCoop
{
    // Who looks at it. Alive: its own player, whose arms are the game's, so ours are left out. Limp: the same player, out of its helmet, once it is dead: the game's arms are gone, so ours are there.
    public enum SeenBy { Others, Alive, Limp }

    public sealed class PlayerBody
    {
        public readonly GameObject Root;
        public readonly BodyMotion Motion;
        public readonly BodyClips Clips;
        public readonly Thud Thud;              // how it gives way to a blow
        public readonly WoundHold Hurts;        // how it bends round a wound and holds it
        public readonly Rolls Rolls;            // how it goes along with a roll
        public readonly Transform ToolPlace;    // the suit's own space, hung on the right hand: Gear.Make puts a tool in it as it did in the stiff suit
        public readonly Transform PackPlace;    // the same, on the upper back, for the jets
        public SeenBy By { get; private set; }
        public bool Own => By != SeenBy.Others; // seen from inside, by the player themselves
        public BodyLook Look { get; private set; }
        public bool Gone { get; private set; }
        public BodyState Is;                    // what lasts on this player: choking, burning, bracing, pulled by air. Lost limbs it knows by itself

        sealed class Worn { public BodyPart Part; public ShadowCastingMode Shadow; public bool StandsIn; public SkinnedMeshRenderer Shown; }

        readonly BodyKit mKit; readonly ClipStore mStore; readonly int mPlayer;
        Stumps mStumps = new Stumps();
        readonly Transform[] mBones = new Transform[Bones.All];
        // The pack hangs on one of its own, which stays where the upper back is but where the helmet would be in it (BodyMotion.Slid). To wounds, messages and clips it is still a part of the upper back.
        readonly Transform mPack; readonly Transform[] mPackBones; bool mSlides; float mMay = 1;
        const float Gives = 0.3f, Back = 0.06f;   // seconds until it is back in its place when something goes through it meanwhile; and m/s on a body that has died
        readonly Func<Material, Material> mPaint;
        List<Worn> mWorn = new List<Worn>();
        List<GameObject> mEnds = new List<GameObject>();   // for a suit that stands in for a piece: the places its skin is drawn in to

        // look: the kit's, or a wounded one. paint: this player's own copy of one of the suit's materials.
        public PlayerBody(BodyKit kit, BodyLook look, ClipStore clips, int player, Transform parent, Func<Material, Material> paint, bool own)
        {
            mKit = kit; mStore = clips; mPlayer = player; mPaint = paint; By = own ? SeenBy.Alive : SeenBy.Others; Motion = new BodyMotion(kit.Body); Clips = new BodyClips(clips, kit.Body, player * 1.3f); Thud = new Thud(kit.Body); Rolls = new Rolls(kit.Body);
            Hurts = new WoundHold(kit.Body, clips[Flinch.Poses], kit.Girth, work => Task.Run(work), e => Coop.Instance.Log.LogWarning("No hand of player " + player + " goes to a wound any more, they only bend over it: " + e), clips[StomachHit.Name]);
            Root = new GameObject("ShipCoop body"); Root.transform.SetParent(parent, false);
            for (var i = 0; i < mBones.Length; i++)
            {
                mBones[i] = new GameObject(Bones.Names[i]).transform;
                mBones[i].SetParent(Bones.Up[i] < 0 ? Root.transform : mBones[Bones.Up[i]], false);
                mBones[i].localPosition = BodyMeshes.V(kit.Body.From[i]);
            }
            mPack = new GameObject("pack slides").transform; mPack.SetParent(mBones[Bones.Spine3], false); mPackBones = (Transform[])mBones.Clone(); mPackBones[Bones.Spine3] = mPack;
            BodyMotion.ToolPlace(kit.Body, BodyMeshes.P(kit.SuitPlace), out var at, out var turned); ToolPlace = new GameObject("tool").transform;
            ToolPlace.SetParent(mBones[Bones.RightHand], false); ToolPlace.localPosition = BodyMeshes.V(at); ToolPlace.localRotation = BodyMeshes.V(turned);
            var stands = new Joints(kit.Body); stands.Set(kit.Body.Standing); PackPlace = Place("pack", Bones.Spine3, stands); PackPlace.SetParent(mPack, false);
            try { Wear(look); } catch { UnityEngine.Object.Destroy(Root); throw; }
        }

        // A place that is the suit's own space when the body stands like this, and from then on goes with a bone.
        Transform Place(string name, int bone, Joints pose)
        {
            var t = new GameObject(name).transform; t.SetParent(mBones[bone], false); var back = pose.Turned(bone).Back;
            t.localPosition = BodyMeshes.V(back * (BodyMeshes.P(mKit.SuitPlace) - pose.At(bone))); t.localRotation = BodyMeshes.V(back);
            return t;
        }

        // Changes the suit, all of it in this frame, so a body never has two skins or none. What stays the same isn't touched.
        public void Wear(BodyLook look)
        {
            look.Use();
            var next = new List<Worn>(); var ends = new List<GameObject>();
            try
            {
                var lumps = look.StandsIn ? Lumps(look, ends) : null;
                if (By == SeenBy.Others) Add(look.Whole, look, lumps, ShadowCastingMode.On, next);
                else if (By == SeenBy.Alive) { Add(look.Seen, look, lumps, ShadowCastingMode.On, next); Add(look.Cast, look, lumps, ShadowCastingMode.ShadowsOnly, next); }
                else foreach (var helmet in new[] { false, true }) Add(look.Whole.Where(p => look.Shape.Parts[p.Part].Kind == SuitPart.Helmet == helmet).ToList(), look, lumps, helmet ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On, next);
            }
            catch { Remove(next, mWorn); foreach (var e in ends) UnityEngine.Object.Destroy(e); look.Leave(); throw; }   // then the old one stays
            Remove(mWorn, next); foreach (var e in mEnds) if (e != null) UnityEngine.Object.Destroy(e);
            mWorn = next; mEnds = ends;
            Look?.Leave();
            Look = look; mSlides = Slides(look);
            if (Coat != Coat.None) foreach (var w in mWorn) Cover(w);
        }

        // Only a pack that nothing has happened to: a hole or a cut goes through it and the back alike, and a patch lies on both.
        bool Slides(BodyLook look)
        {
            if (look.StandsIn) return false; var kit = mKit.Look.Whole;
            foreach (var p in kit) if (mKit.Look.Shape.Parts[p.Part].Kind == SuitPart.Pack && !look.Whole.Contains(p)) return false;
            foreach (var p in look.Whole) if (look.Shape.Parts[p.Part].Kind == SuitPart.Patch && look.Shape.Follows(p.Part)[Bones.Spine3]) return false;
            return true;
        }

        public float PackSlid => mPack.localPosition.magnitude;   // metres

        // On a body that has died nothing works that out any more, so it goes back by itself.
        public void PackBack(float seconds) { if (mPack.localPosition != Vector3.zero) mPack.localPosition = Vector3.MoveTowards(mPack.localPosition, Vector3.zero, Back * seconds); }

        // Limp: it isn't alive any more, and its player still looks out of it. Others: they have another one by now and see this one from outside, as everybody does.
        public void See(SeenBy by) { if (by == By) return; By = by; Wear(Look); }

        // The same player's suit on bones of its own, standing exactly as this one does right now: for a piece that came off. Its player looks out of the one with the head.
        public PlayerBody Sibling(BodyLook look)
        {
            var other = new PlayerBody(mKit, look, mStore, mPlayer, null, mPaint, false) { Is = Is };
            try
            {
                if (By == SeenBy.Limp && look.Is.Has(Bones.Head)) other.See(By);
                other.mStumps.Patch(mStumps.Patched); other.mHoles.AddRange(mHoles); other.Repaint(); other.Wears(Coat); other.Root.transform.SetPositionAndRotation(Root.transform.position, Root.transform.rotation);
                for (var i = 0; i < mBones.Length; i++) other.mBones[i].SetPositionAndRotation(mBones[i].position, mBones[i].rotation);
                other.mPack.localPosition = mPack.localPosition;
            }
            catch { other.Destroy(); throw; }
            return other;
        }

        // A new life in the same figure: all limbs are there again, and no hole is.
        public int Life { get; private set; }   // goes up with each new spare. A cut that was still being made for the one before isn't for this one
        public void Heal() { Life++; mStumps = new Stumps(); mHoles.Clear(); Thud.End(); Wears(Coat.None); if (Look != mKit.Look) Wear(mKit.Look); }

        // In anybody's picture in the last frame.
        public bool Visible { get { foreach (var w in mWorn) if (w.Shown != null && w.Shown.isVisible) return true; return false; } }

        static void Remove(List<Worn> what, List<Worn> but) { foreach (var w in what) if (!but.Contains(w) && w.Shown != null) UnityEngine.Object.Destroy(w.Shown.gameObject); }

        // The bones for a suit that wasn't cut: for each lump of the piece a set in which all others are drawn in to it.
        sealed class LumpBones { public int First; public bool[] Has; public Transform[] Skin; }

        List<LumpBones> Lumps(BodyLook look, List<GameObject> ends)
        {
            var lump = look.Lump; var all = new List<LumpBones>(); var made = new Dictionary<Drawn, Transform>();
            foreach (var first in lump.Where(l => l >= 0).Distinct())
                all.Add(new LumpBones { First = first, Has = lump.Select(l => l == first).ToArray(), Skin = look.Is.Draw(first, look.Cut).Select(d => { if (!made.TryGetValue(d, out var t)) made[d] = t = End(d, ends); return t; }).ToArray() });
            return all;
        }

        // Unity stretches along an object's own axes only. So one is turned to where it has to go, and one in it is turned back.
        Transform End(Drawn d, List<GameObject> ends)
        {
            if (d.Same) return mBones[d.On];
            var t = new GameObject("end").transform; ends.Add(t.gameObject); t.SetParent(mBones[d.On], false); t.localPosition = BodyMeshes.V(d.At);
            if (d.Point) { t.localScale = Vector3.one * Drawn.Small; return t; }
            var turned = Q4.Between(P3.Right, d.Way); t.localRotation = BodyMeshes.V(turned); t.localScale = new Vector3(d.Long, 1, 1);
            var back = new GameObject("skin").transform; back.SetParent(t, false); back.localRotation = BodyMeshes.V(turned.Back); return back;
        }

        void Add(List<BodyPart> parts, BodyLook look, List<LumpBones> lumps, ShadowCastingMode shadow, List<Worn> into)
        {
            if (lumps != null)
            {
                foreach (var p in parts)
                {
                    var follows = look.Shape.Follows(p.Part);   // a helmet isn't shown once more for each leg
                    foreach (var l in lumps) if (follows.Where((yes, b) => yes && l.Has[b]).Any()) into.Add(new Worn { Part = p, Shadow = shadow, StandsIn = true, Shown = BodyMeshes.Wear(p, Root.transform, l.Skin, mBones[l.First], Painted(p), shadow) });
                }
                return;
            }
            foreach (var p in parts)
            {
                var worn = mWorn.FirstOrDefault(w => w.Part == p && w.Shadow == shadow && !w.StandsIn);
                if (worn != null && worn.Shown != null) worn.Shown.rootBone = mBones[look.Middle];   // or half a body is looked for where the other half was
                into.Add(worn ?? new Worn { Part = p, Shadow = shadow, Shown = BodyMeshes.Wear(p, Root.transform, look.Shape.Parts[p.Part].Kind == SuitPart.Pack ? mPackBones : mBones, mBones[look.Middle], Painted(p), shadow) });
            }
        }

        Material Painted(BodyPart part)
        {
            if (part.Material == ShapePart.Grey) return BodyCuts.Grey; if (part.Material == ShapePart.Torn) return BodyCuts.Lining; if (part.Material == ShapePart.Edge) return BodyCuts.Bare; if (part.Material == ShapePart.Crease) return VisorLook.Crease; if (part.Material == ShapePart.Hollow) return VisorLook.Hole;
            if (part.Material < 0) return BodyCuts.End(part.Wound <= mStumps.Patched, mPlayer);
            var m = mKit.Materials[part.Material]; return m == null ? null : mPaint(m);
        }

        // What a patch kit closes that closes all wounds up to this number: ask before Patch, for BodyCuts.Close.
        public List<Opening> Opened(int last)
        {
            var all = mHoles.Where(h => h.Number <= last).Select(h => new Opening { Number = h.Number, Bone = h.Bone, At = h.In, Way = h.Way, Wide = h.Wide }).ToList(); mStumps.Opened(last, all); return all;
        }

        // A patch kit has closed all wounds up to this number: grey caps on what was open, until the patches are ready that go over it. One that was made meanwhile has a higher number and stays open,
        // also when its cut is ready only later.
        public void Patch(int last)
        {
            mHoles.RemoveAll(h => h.Number <= last); if (last <= mStumps.Patched) return;
            mStumps.Patch(last); Repaint();
        }

        // Also when the player on this PC chooses another gore level: only what lies open changes.
        public void Repaint() { foreach (var w in mWorn) if (w.Part.Material < 0 && w.Shown != null) w.Shown.sharedMaterial = Painted(w.Part); }

        // Soot or frost on the whole suit, from now on and also on what it wears later.
        public Coat Coat { get; private set; }
        public void Wears(Coat coat) { if (coat == Coat) return; Coat = coat; foreach (var w in mWorn) Cover(w); }
        void Cover(Worn w) { if (w.Part.Material != -1 && w.Shown != null && w.Shadow != ShadowCastingMode.ShadowsOnly) Coats.Put(w.Shown, Coat, mPlayer); }

        // What a splitsaw has laid open glows until it has cooled, and what a patch kit has closed doesn't (SawMarks.cs).
        public void Glow() { foreach (var w in mWorn) if (w.Part.Material == -1 && w.Shadow != ShadowCastingMode.ShadowsOnly && w.Shown != null) SawMarks.Paint(w.Shown, -1, Since(Look.Shape.Parts[w.Part.Part])); }
        float Since(ShapePart end) { return end.Wound <= mStumps.Patched ? ShapePart.Cold : end.Since; }

        // Those ends, for whoever makes them heard. An own arm is among them too, though the game's arms show that one.
        public void Hot(List<HotEnd> into, bool own)
        {
            var parts = Look.Shape.Parts;
            for (var p = 0; p < parts.Length; p++)
            {
                var end = parts[p]; if (end.Material != -1 || end.Count == 0 || end.Bone < 0) continue; var left = SawMarks.Left(Since(end)); if (left <= 0) continue;
                into.Add(new HotEnd { Number = unchecked((uint)(Root.GetInstanceID() * 64 + p)), Place = mBones[end.Bone].TransformPoint(BodyMeshes.V(end.Middle)), Own = own, Left = left });
            }
        }

        // An arm or a leg that is cut off, wherever: it holds nothing and steps on nothing any more. Say it when the wound comes in, not when the cut is ready.
        // This one is for a limb of which nobody knows where it was cut: no hand goes to its stump.
        public void Lose(int bone) { mStumps.Lose(bone); }
        public bool Lost(int bone) { return mStumps.Lost(bone); }

        // The usual one, at every gore level: until a patch kit closes the stump, the other hand holds it. from: as Wound.Stump gives it. number: the wound's. again: the wound is an old one, so nothing jolts.
        public void Lose(int bone, P3 from, P3 normal, int number, bool again = false) { mStumps.Lose(bone, from, normal, number); if (!again) Hurts.Lost(number); }

        // A stinger has just made a hole in somebody who lives: they bend round it, and a hand goes there. at, along: as Enters and Wound.Seen give them.
        public void Flinches(int bone, P3 at, P3 along) { Hurts.Hole(bone, at, along); }

        // It wasn't shown for a while: neither how it moved nor what struck it goes on.
        public void Anew() { Motion.Reset(); Thud.End(); Rolls.End(); Hurts.Anew(); }

        // Works out this frame's pose and puts it on the bones. The tool to show is Clips.Shown: it changes in the middle of a move. uses: they work with it in this frame.
        public void Step(BodyInput now, Push push, Tool tool, bool uses)
        {
            var feel = BodyFeel.Now; var holds = Hurts.Can; Clips.Is = Is | (holds ? mStumps.Is & BodyState.NoToolArm : mStumps.Is); if (Motion.Jumps(now)) Thud.End();   // the clips for a stump only play when nobody knows how far out the suit goes
            Clips.Step(feel, Mathf.Min(now.Seconds, 1), Motion.Against(push, now.View), tool, uses || now.RightHand.On);   // the first time after a while can be any length
            var aims = now.Tool || (Own && Points(Clips.Shown));
            Rolls.Step(Mathf.Min(now.Seconds, 1), Clips.Head > 0.5f ? Push.None : push, Clips.Pose, mKit.Girth, Motion.Joints, aims, Clips.Hands); now.ToolOut = Rolls.ToolOut;   // a clip that has the head has all of the body: a glove finds the leg that burns only there
            Hurts.Step(feel, now.Seconds, now.Used, now.View, aims, mStumps, Motion, Clips.Pose, Clips.Hands, Clips.LeftFree);
            Thud.Step(feel, Mathf.Min(now.Seconds, 1), now.Used, now.View, Clips.Pose); now.Nods = Thud.Nods; now.Stop = Thud.Stop;
            mMay = Mathf.MoveTowards(mMay, mSlides ? 1 : 0, now.Seconds / Gives); now.Stuck = 1 - mMay; now.Slides = Mathf.Max(Thud.Slides, Rolls.Slides);
            now.ClipHands = Clips.Hands; now.LeftFree = Clips.LeftFree; now.ClipHead = Clips.Head; now.ClipLegs = Mathf.Max(Clips.Legs, Thud.Legs); if (holds) Hurts.Into(ref now); else now.Stump = mStumps.For(Clips.Lasts);
            if ((Is & BodyState.Pulled) == 0) now.Pull = new P3();   // one thing says that it is over, not two
            if (Lost(Bones.RightHand)) { now.RightHand = new Grip(); now.Tool = false; }
            if (Lost(Bones.LeftHand)) now.LeftHand = new Grip();
            if (Lost(Bones.RightFoot)) now.RightFoot = new Grip();
            if (Lost(Bones.LeftFoot)) now.LeftFoot = new Grip();
            Motion.Step(feel, now, Clips.Pose);
            Show(Motion.Joints, Motion.Place, Motion.Turned); mPack.localPosition = BodyMeshes.V(Motion.Slid);
        }

        static bool Points(Tool tool) => tool != Tool.None && tool != Tool.Scanner;   // the tools that the others see in that hand (Avatar.Move). The own body isn't told, as the game's arms show them

        // The hull, a loose part or somebody's push has met this body. to: towards what did it, in the world. at: where, or nothing for a push. speed: m/s. far: metres from the eyes to there. along: it is loose, and goes on with them.
        public void GivesWay(Vector3 to, float speed, Vector3? at, float far = 0, bool along = false)
        {
            var way = BodyMeshes.P(to).Unit; Thud.Hit(BodyFeel.Now, new Thump { To = Motion.Turned.Back * way, Speed = speed, Push = at == null, At = at == null ? new P3() : BodyMeshes.P(at.Value), Out = at == null ? new P3() : -way, Far = far, Along = along });
        }

        public void Show(Joints body, P3 place, Q4 turned)
        {
            Root.transform.SetPositionAndRotation(BodyMeshes.V(place), BodyMeshes.V(turned));
            for (var i = 0; i < Bones.Count; i++) mBones[i].localRotation = BodyMeshes.V(body.Pose.Turn[i]);
            mBones[Bones.LeftTwist].localRotation = BodyMeshes.V(body.Rolled(false)); mBones[Bones.RightTwist].localRotation = BodyMeshes.V(body.Rolled(true));
            mBones[Bones.Pelvis].localPosition = BodyMeshes.V(body.At(Bones.Pelvis));
        }

        // For everything that asks where a player is: ropes, beams, sounds, hits, the name above the head.
        public Transform Bone(int bone) { return mBones[bone]; }
        public Vector3 Eyes => BodyMeshes.V(Motion.Place + Motion.Turned * Motion.Joints.Eyes);

        // What a beam can go through (Struck.cs), as this figure stands right now. far: how much of the beam's way it is to there.
        LimpPlan mPlan; BodyLook mPlanOf;
        LimpPlan Plan { get { if (mPlanOf != Look) { mPlan = new LimpPlan(mKit.Body, Look.Is); mPlanOf = Look; } return mPlan; } }
        void Stands(LimpHull hull, out P3 from, out P3 to) { var t = mBones[mPlan.Bone[hull.Limb]]; from = BodyMeshes.P(t.TransformPoint(BodyMeshes.V(hull.From))); to = BodyMeshes.P(t.TransformPoint(BodyMeshes.V(hull.To))); }
        public bool Meets(P3 from, P3 to, out float far)
        {
            far = 2; foreach (var hull in Plan.Lines) { Stands(hull, out var a, out var b); if (Struck.Beam(from, to, a, b, hull.Radius, out var here) && here < far) far = here; }
            return far <= 1;
        }
        // Where a beam first touches it, for sparks: a graze counts too. way: one metre long. far: metres. outward: away from the body there, or nothing for a beam that begins inside.
        public bool Touches(P3 from, P3 way, float reach, out float far, out P3 outward)
        {
            far = reach; outward = new P3(); var any = false;
            foreach (var hull in Plan.Lines)
            {
                Stands(hull, out var a, out var b); if (!Struck.Touches(from, way, a, b, hull.Radius, out var here) || here > far) continue;
                any = true; far = here; var line = b - a; var off = from + way * here - a; var ll = P3.Dot(line, line); off -= line * (ll < 1e-9f ? 0 : Mathf.Clamp01(P3.Dot(off, line) / ll)); outward = here > 0 ? off.Unit : new P3();
            }
            return any;
        }
        // The same for a splitsaw's beam. far: metres from the tool. grazes: also when it only touches them, which cuts nothing off.
        public bool Meets(Sweep sweep, float range, out float far, bool grazes = false)
        {
            far = float.MaxValue; foreach (var hull in Plan.Lines) { Stands(hull, out var a, out var b); if (sweep.Through(a, b, grazes ? hull.Radius / Struck.Middle : hull.Radius, range, out _, out var at)) far = Mathf.Min(far, (at - sweep.From).Length); }
            return far < float.MaxValue;
        }

        // Where a beam goes into this body, and which way is out of it there: both as that bone sees them. The first is on the suit as it rests (SuitAim.cs), so it is the same on every PC. Where that has nothing, it is on the
        // rounded shapes (Struck.cs). start: half a metre before the spot, as in every claim (HitRules.Before, Bodies.Do). It looks through the whole suit, so it is for once in a hole and not for every frame.
        const float Early = 0.5f;
        public P3 Enters(int bone, P3 start, P3 along) => !Look.StandsIn && SuitAim.Enters(Look.Shape, mKit.Body, bone, start, along, Early, out var at) ? at : Struck.Enters(mKit.Body, Plan, bone, start, along);
        public P3 Outward(int bone, P3 at) => Struck.Out(mKit.Body, Plan, bone, at);

        // What stingers have burnt through it, also when the gore setting shows no holes. number: the wound's, as a patch kit closes them. at: where it went in. Where it came out nobody says, so that is by the shapes.
        readonly List<BodyHole> mHoles = new List<BodyHole>(); public IList<BodyHole> Holes => mHoles;
        public void Pierce(int number, int bone, P3 at, P3 along) { var way = along.Unit; mHoles.Add(new BodyHole { Number = number, Bone = bone, In = at, Out = Struck.Enters(mKit.Body, Plan, bone, at + way, -way), Way = way, Wide = Wounds.HoleSize }); }

        // How the body stands right now, to be sent or cut.
        public BodyPose Pose() { var p = new BodyPose(); p.Copy(Motion.Pose); return p; }

        public void Destroy()
        {
            if (Gone) return;
            Gone = true;
            if (Root != null) UnityEngine.Object.Destroy(Root);
            Look.Leave();
        }
    }
}
