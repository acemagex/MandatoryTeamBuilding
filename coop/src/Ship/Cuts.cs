// Cuts, broken joints and lost parts. The host notes them and tells everyone. A joining player asks for their own, and makes
// what the host says.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace ShipCoop
{
    public sealed partial class Sharing
    {
        static bool sOurs, sBreaking;
        readonly Dictionary<ulong, Split> mExpected = new Dictionary<ulong, Split>();
        float mExpectedUntil;
        readonly HashSet<ulong> mFinishing = new HashSet<ulong>();   // cuts of the host's that the game was still making when they left. They are in our list already
        readonly Dictionary<ulong, string> mLoose = new Dictionary<ulong, string>();   // parts already taken loose, and from which neighbours they were not ("" for all)
        readonly Dictionary<ulong, float> mAsked = new Dictionary<ulong, float>();       // joining: parts this player pulled loose, and when
        readonly Dictionary<ulong, float> mLostAt = new Dictionary<ulong, float>();      // joining: parts that went here before the host said so, and when
        int mAgreed;
        float mLongest;
        public int Made, Different, Missing, Refused, LostHere;   // for the log

        void OnSplits(Split[] splits)
        {
            mNextGroups = 0;
            if (!Follows)
            {
                foreach (var split in splits) { Touched by; if (mTouched.TryGetValue(split.Part, out by)) for (var i = 0; i < split.Pieces.Length; i++) mTouched[PartNames.Piece(split.Part, i)] = by; }
                foreach (var split in splits) Shake(split.Part);
                if (mFinishing.Count > 0) splits = splits.Where(s => !mFinishing.Remove(s.Part)).ToArray();   // no change of this PC's own, for which the ship would have to be loaded again
                // One message has one moment, so a new one begins where that changes.
                for (int from = 0, i = 1; i <= splits.Length; i++)
                {
                    if (i < splits.Length && i - from < CutsDone.MaxSplits && splits[i].When.By == splits[from].When.By && splits[i].When.Time == splits[from].When.Time) continue;
                    var some = splits.Skip(from).Take(i - from).ToArray(); from = i;
                    At(some[0].When, () => Announce(Msg.Cuts, step => new CutsDone { Visit = Log.Visit, Step = step, Splits = some }.ToBytes()));
                }
                return;
            }
            foreach (var split in splits)
            {
                Split want; Group whole;
                if (mGroupOf.TryGetValue(split.Part, out whole)) for (var i = 0; i < split.Pieces.Length; i++) mGroupOf[PartNames.Piece(split.Part, i)] = whole;   // what they were in until now: they go on as that did
                if (!mExpected.TryGetValue(split.Part, out want)) continue;
                mExpected.Remove(split.Part);
                mProgress.Cut(Time.frameCount);
                Made++;
                if (split.Pieces.Length == want.Pieces.Length && split.Pieces.Zip(want.Pieces, (a, b) => a.Like(b)).All(ok => ok)) continue;
                Different++;
                mLog.LogWarning("Sharing: a cut gave " + split.Pieces.Length + " pieces that differ from the host's " + want.Pieces.Length);
            }
        }

        void Announce(Msg type, Func<int, byte[]> make)
        {
            var body = Log.Add(type, make);
            Changed = true;
            mSend(type, body);
        }

        void FindLost()
        {
            var lost = Cutting.TakeLost();
            if (lost.Length == 0) return;
            mNextGroups = 0;
            if (Follows)
            {
                LostHere += lost.Length;
                foreach (var name in lost) mLostAt[name] = Time.realtimeSinceStartup;
                mLog.LogInfo("Sharing: lost here before the host said so: " + string.Join(" ", lost.Take(60).Select(n => n.ToString("x")).ToArray()));
                return;
            }
            foreach (var name in lost) Shake(name);
            for (var i = 0; i < lost.Length; i += 5000)
                Announce(Msg.Gone, step => new PartsGone { Visit = Log.Visit, Step = step, Parts = lost.Skip(i).Take(5000).ToArray() }.ToBytes());
        }

        static ulong NameOf(EntityManager manager, Entity entity)
        {
            StructurePart part;
            return manager.Exists(entity) && manager.HasComponent<StructurePart>(entity) && (part = manager.GetComponentObject<StructurePart>(entity)) != null ? Cutting.NameOf(part) : 0;
        }

        int mKeepMissing;
        // The two stay joined for whoever said this. Here the second isn't there, so nothing can hold them together.
        void KeepMissing(ulong part, ulong with) { if (++mKeepMissing <= 20) mLog.LogInfo("Sharing: " + part.ToString("x") + " should stay joined to " + with.ToString("x") + ", which isn't here" + (mLostAt.ContainsKey(with) ? " any more, lost before the host said so" : "")); }

        bool Break(JointsBroken joints)
        {
            var part = Cutting.Find(joints.Part);
            if (part == null || !EntityBlueprintComponent.IsValid(part.EntityBlueprintComponent)) return false;
            mNextGroups = 0;
            var commands = new EntityCommandBuffer(Allocator.TempJob);
            var keep = new NativeList<Entity>(Allocator.TempJob);
            sOurs = true;
            try
            {
                foreach (var name in joints.Keep) { var other = Cutting.Find(name); if (other == null) { KeepMissing(joints.Part, name); continue; } var entity = other.Entity; keep.Add(entity); }
                Main.EventSystem.Post(joints.All ? RemoveHierarchyJointsEvent.GetEvent(part, commands) : RemoveHierarchyJointsEvent.GetEvent(part, keep, commands));
                commands.Playback(part.EntityManager);
            }
            finally { sOurs = false; commands.Dispose(); keep.Dispose(); }
            if (!Follows) Note(joints);
            return true;
        }

        void Note(JointsBroken joints) { Cutting.TellNow(); Shake(joints.Part); mNextGroups = 0; Announce(Msg.Joints, step => { joints.Step = step; joints.Visit = Log.Visit; return joints.ToBytes(); }); }

        // Before the game takes a part loose from its neighbours.
        static bool BeforeJoints(RemoveHierarchyJointsEvent __0)
        {
            var start = Timing.Start();
            try { return ReadJoints(__0); } finally { Timing.Stop("mod: reading broken joints", start); }
        }

        static bool ReadJoints(RemoveHierarchyJointsEvent __0)
        {
            if (sNow == null || sOurs) return true;
            try
            {
                var name = Cutting.NameOf(__0.RemoveJointsFor);
                if (name == 0) return true;
                // Pulled loose by this player. Other joints, such as of burning parts, are the host's business.
                if (sNow.Follows)
                {
                    float asked;
                    if (!sBreaking || (sNow.mAsked.TryGetValue(name, out asked) && Time.time - asked < 0.5f)) return false;
                    sNow.mAsked[name] = Time.time;
                }
                var joints = new JointsBroken { Visit = sNow.Log.Visit, Part = name, All = !__0.KeepJointsWith.IsCreated };
                if (!joints.All)
                {
                    string gone;
                    if (!sNow.Follows && sNow.mLoose.TryGetValue(name, out gone) && gone == "") return true;   // already loose from everything
                    var manager = __0.RemoveJointsFor.EntityManager;
                    var keep = new List<ulong>();
                    for (var i = 0; i < __0.KeepJointsWith.Length && i < JointsBroken.MaxKeep; i++) { var n = NameOf(manager, __0.KeepJointsWith[i]); if (n != 0) keep.Add(n); }
                    joints.Keep = keep.ToArray();
                }
                if (sBreaking && !sNow.Follows) sNow.Touch(name, 0);
                if (sNow.Follows) { sNow.mPulls[0]++; sNow.mSend(Msg.Joints, joints.ToBytes()); return false; }
                // While parts burn away the game says this again every frame.
                var same = string.Join(" ", joints.Keep.Select(k => k.ToString("x")).ToArray());
                string before;
                if (sNow.mLoose.TryGetValue(name, out before) && (before == "" || before == same)) return true;
                sNow.mLoose[name] = same;
                sNow.Note(joints);
                return true;
            }
            catch (Exception e) { sNow.mLog.LogWarning("Sharing: couldn't read a broken joint: " + e); return true; }
        }

        static void BeforeBreak() { sBreaking = true; }
        static void AfterBreak() { sBreaking = false; }

        // Joining: ask the host for this player's own cuts. Other splits, such as explosions, are the host's business.
        static void BeforeCut(CuttingTargetable __instance) { Cutting.Asking = sNow != null && sNow.Follows; if (sNow != null && !sNow.Follows) Cutting.ByPlayer = name => sNow.Touch(name, 0); }
        static void AfterCut() { Cutting.Asking = false; Cutting.ByPlayer = null; }

        public bool LostOnlyHere(ulong part) { return mLostAt.ContainsKey(part); }   // for tests: gone here, and the host hasn't said so
    }
}
