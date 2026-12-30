// The figure of another player: their suit, the tool in their hand, beams, sounds and gas.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ShipCoop
{
    // Another player. Starts as a plain figure, which also stays if the game's suit can't be used.
    public sealed class Avatar
    {
        // By player number; the host is first.
        public static readonly Color[] Suits = { new Color(1f, 0.69f, 0.1f), new Color(0.1f, 0.4f, 1f), new Color(0.15f, 0.8f, 0.2f), new Color(0.9f, 0.15f, 0.75f) };
        public static readonly string[] SuitNames = { "yellow", "blue", "green", "pink" };

        public readonly GameObject Root;
        public readonly Beams Beams;
        public readonly ToolSounds Sounds = new ToolSounds();
        GameObject mPlain;

        public bool Dressed { get; private set; }
        public PlayerBody Body => mBody;      // null while the suit is stiff, or can't bend on this PC

        public Avatar(int player)
        {
            mPlayer = player;
            Root = new GameObject("ShipCoop player") { hideFlags = HideFlags.DontSave };
            UnityEngine.Object.DontDestroyOnLoad(Root);
            Beams = new Beams(Root.transform);
            mPlain = new GameObject("plain");
            mPlain.transform.SetParent(Root.transform, false);
            var shader = Shader.Find("HDRP/Lit") ?? Shader.Find("HDRP/Unlit") ?? Shader.Find("Standard");
            var suit = Suits[player];
            // The root is at the player's eyes, looking along +Z.
            Part(PrimitiveType.Sphere, new Vector3(0, 0, -0.05f), new Vector3(0.36f, 0.38f, 0.38f), suit, shader);
            Part(PrimitiveType.Sphere, new Vector3(0, 0, 0.04f), new Vector3(0.28f, 0.22f, 0.30f), new Color(0.1f, 0.8f, 1f), shader);
            Part(PrimitiveType.Capsule, new Vector3(0, -0.75f, -0.08f), new Vector3(0.5f, 0.55f, 0.4f), suit, shader);
            Part(PrimitiveType.Cube, new Vector3(0, -0.6f, -0.36f), new Vector3(0.4f, 0.55f, 0.2f), new Color(0.25f, 0.25f, 0.28f), shader);
        }

        readonly int mPlayer;
        public int Player { get { return mPlayer; } }

        // ---- Where the figure is. Whoever aims at a player, draws a line to them or pulls them asks here, and doesn't reckon it from the eyes.

        public static Vector3 ChestBelow(Transform eyes) { return eyes.position - eyes.up * 0.45f; }   // of someone who stands straight

        bool Posed => mBody != null && mBody.Motion.Known;
        public Vector3 Chest => Posed ? mBody.Bone(Bones.Spine2).position : ChestBelow(Root.transform);

        // From the head down to the boots. The same array each time, so that nothing is made in every frame.
        public Vector3[] Spots()
        {
            for (var i = 0; i < mSpots.Length; i++) mSpots[i] = Posed ? mBody.Bone(sSpots[i]).position : Root.transform.position - Root.transform.up * (0.2f * i - 0.1f);
            return mSpots;
        }

        static readonly int[] sSpots = { Bones.Head, Bones.Spine3, Bones.Spine2, Bones.Spine1, Bones.Pelvis, Bones.LeftKnee, Bones.RightKnee, Bones.LeftFoot, Bones.RightFoot };
        readonly Vector3[] mSpots = new Vector3[sSpots.Length];

        // ---- The suit

        PlayerBody mBody;
        readonly BodySenses mSenses = new BodySenses();
        double mSteppedAt;
        bool mStiff;       // a body went wrong here, so it isn't tried again
        bool mUses;        // the tool is in use in this frame
        Transform mSuit;   // the stiff one, which has no bones

        // Swaps the plain figure for the real suit as soon as that is ready, and a stiff suit for one that bends as soon as that can be made.
        public void Dress(Wardrobe suits, BodyKit kit, ClipStore moves)
        {
            if (mBody != null || !suits.Ready(mPlayer)) return;
            if (kit.Ready && !mStiff) Bend(suits, kit, moves);
            if (Dressed) return;
            Dressed = true;
            mSuit = suits.Make(mPlayer, Root.transform).transform;
            UnityEngine.Object.Destroy(mPlain);
        }

        void Bend(Wardrobe suits, BodyKit kit, ClipStore moves)
        {
            PlayerBody body;
            try { body = new PlayerBody(kit, kit.Look, moves, mPlayer, Root.transform, suits.Paint(mPlayer), false); }
            catch (Exception e) { mStiff = true; Coop.Instance.Log.LogWarning("Couldn't make the body of player " + mPlayer + ", so their suit stays stiff: " + e); return; }
            Undress();
            mBody = body; Dressed = true;
        }

        // They died: their figure as it stands, with the tool in its hand, for whoever makes a limp body of it. This one gets dressed anew for the next life. Null for a stiff suit.
        public PlayerBody Release()
        {
            if (!Posed) return null;
            var body = mBody; body.Root.transform.SetParent(null, true);
            mBody = null; mHeld = null; Undress(); return body;
        }

        // Tool, stickers and jets go with the suit, and are made again in the places of the next one.
        void Undress()
        {
            if (mHeld != null) UnityEngine.Object.Destroy(mHeld);
            if (mJets != null) mJets.Remove();
            if (mSuit != null) UnityEngine.Object.Destroy(mSuit.gameObject);
            if (mPlain != null) UnityEngine.Object.Destroy(mPlain);
            if (mBody != null) mBody.Destroy();
            mHeld = null; mJets = null; mSuit = mRail = null; mBody = null; mArms = null; mStraight = null;
            mTool = Tool.None; mStuck = false; Dressed = false;
        }

        // Poses the body for this frame. Once the root is in its place, and before Act and Muzzle, as the tool hangs on the hand.
        // time: when the pose is from. Not the time between frames: the shared clock is put right now and then, and the legs would swing for that.
        // part: what this player has in their hands, or null. walls: what counts as one, or 0.
        public void Move(Pose pose, double time, GameObject part, int walls)
        {
            mUses = pose.Beam != Beam.None || pose.Rope != Rope.None || Beams.Swings;
            if (mBody == null) return;
            try
            {
                var now = new BodyInput
                {
                    Seconds = (float)Math.Max(0, time - mSteppedAt),
                    Eyes = new P3(pose.X, pose.Y, pose.Z), View = new Q4(pose.Qx, pose.Qy, pose.Qz, pose.Qw),
                    Used = BodyInput.Uses(pose.Push), Busy = BodyInput.Aims(pose.Tool, pose.Beam, pose.Rope),
                    Pull = pose.State.Pulled ? new P3(pose.Pull.X, pose.Pull.Y, pose.Pull.Z) : new P3(),
                    Tool = mHeld != null   // not the tool's name: the scanner has no model, and an empty hand shouldn't be held out
                };
                mSteppedAt = time;
                mSenses.Walls(ref now, mBody, walls);
                mSenses.Holds(ref now, part, mBody); if ((Suffering.Acted & BodyState.Bracing) != 0) mSenses.Braces(mBody, pose.Push, time);
                mSenses.Holds(ref now, Coop.Instance.Grasp, mPlayer, mBody, Coop.Instance.Kit.Girth);
                mBody.Step(now, pose.Push, pose.Tool, mUses || (part != null && pose.Tool == Tool.None));   // the hand that had the tool is on the part
            }
            catch (Exception e)   // the next frame puts the stiff suit on
            {
                mStiff = true; Undress();
                Coop.Instance.Log.LogWarning("The body of player " + mPlayer + " went wrong, so they get a stiff suit: " + e);
            }
        }

        // ---- Tool and jets

        Dictionary<string, string> mWorn;   // which sticker is in which place; replaced, never changed
        bool mStuck;
        Tool mTool;
        GameObject mHeld;
        Transform mRail;
        Quaternion mRailRest;
        Jets mJets;
        MeshFilter[] mArms;
        Mesh[] mStraight;

        public void Hide()
        {
            Beams.Hide();
            Sounds.Silence();
            Root.SetActive(false);
            if (mJets != null) mJets.Forget();
            if (mBody != null) { mBody.Anew(); mSenses.Reset(); }
        }

        public GameObject Held { get { return mHeld; } }
        public Tool Holding { get { return mTool; } }
        public int Stickers { get; private set; }   // how many are shown on the tool in hand

        public void Wear(Dictionary<string, string> stickers)
        {
            if (ReferenceEquals(stickers, mWorn)) return;
            mWorn = stickers;
            mStuck = false;
        }

        public void Act(Gear gear, Tool tool, Push push, bool saw = false, float sawTurn = 0)
        {
            if (!Dressed || !gear.Ready) return;
            if (mBody != null && !mUses) tool = mBody.Clips.Shown;   // it changes in the middle of the move for it
            if (mBody != null && mBody.Lost(Bones.RightHand)) tool = Tool.None;
            if (tool != mTool) { mTool = tool; Hold(gear); mStuck = false; }
            if (!mStuck)
            {
                mStuck = true;   // also when it fails: the tool is shown without them
                Stickers = 0;
                try
                {
                    var shown = mHeld == null ? 0 : ToolStickers.Put(mHeld, gear.Spots(mTool), mWorn);
                    if (shown < 0) mStuck = false; else Stickers = shown;   // too early: try again
                }
                catch (Exception e) { Coop.Instance.Log.LogWarning("Couldn't show stickers on a tool: " + e.Message); }
            }
            mSaw = saw;
            Rail(gear, saw && mTool == Tool.Cutter && mHeld != null, sawTurn);
            if (mJets == null && gear.Smoke != null) mJets = new Jets(Root.transform, mBody != null ? mBody.PackPlace : mSuit, gear.Smoke);
            if (mJets != null) mJets.Fire(push);
        }

        // The splitsaw has a rail on the front that turns with the cut; the stinger has none.
        void Rail(Gear gear, bool on, float turn)
        {
            if (mRail == null)
            {
                if (!on) return;
                mRail = gear.MakeRail(mHeld);
                if (mRail == null) return;
                mRailRest = mRail.localRotation;
                mRail.localRotation = mRailRest * Quaternion.AngleAxis(turn, Vector3.forward);
            }
            if (mRail.gameObject.activeSelf != on) mRail.gameObject.SetActive(on);
            if (on) mRail.localRotation = Quaternion.Slerp(mRail.localRotation, mRailRest * Quaternion.AngleAxis(turn, Vector3.forward), Mathf.Clamp01(Time.deltaTime * 12));
        }

        bool mSaw;

        // Where the beams or the grapple line come out: the front of the tool, or about where a hand would be.
        public Vector3 Muzzle
        {
            get
            {
                var shape = mHeld == null ? null : mHeld.GetComponent<MeshFilter>();
                if (shape == null || shape.sharedMesh == null || (mTool != Tool.Cutter && mTool != Tool.Grapple)) return Root.transform.TransformPoint(new Vector3(0.25f, -0.3f, 0.6f));
                var tip = mTool == Tool.Cutter ? OwnCutter.Tip(mSaw) : null;
                if (tip != null) return mHeld.transform.TransformPoint(tip.Value);
                if (mTool == Tool.Grapple) return mHeld.transform.TransformPoint(OwnRopes.Barrel(shape.sharedMesh));
                var box = shape.sharedMesh.bounds;
                return mHeld.transform.TransformPoint(new Vector3(box.center.x, box.center.y, box.max.z));
            }
        }

        void Hold(Gear gear)
        {
            if (mHeld != null) UnityEngine.Object.Destroy(mHeld);
            mRail = null;   // it was part of the tool
            mHeld = gear.Make(mTool, mBody != null ? mBody.ToolPlace : mSuit);
            if (mBody != null) return;   // its hand goes to the tool by itself
            if (mArms == null)
            {
                mArms = mSuit.GetComponentsInChildren<MeshFilter>(true).Where(f => gear.Bent.ContainsKey(f.sharedMesh)).ToArray();
                mStraight = mArms.Select(f => f.sharedMesh).ToArray();
            }
            for (var i = 0; i < mArms.Length; i++) mArms[i].sharedMesh = mHeld == null ? mStraight[i] : gear.Bent[mStraight[i]];
        }

        void Part(PrimitiveType type, Vector3 position, Vector3 size, Color color, Shader shader)
        {
            var part = GameObject.CreatePrimitive(type);
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());   // looks only: it must not push anything
            part.transform.SetParent(mPlain.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            var renderer = part.GetComponent<Renderer>();
            if (shader != null) renderer.material = new Material(shader);
            var material = renderer.material;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_UnlitColor")) material.SetColor("_UnlitColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }
    }
}
