// Reads the cuts the game makes, and makes cuts that came from another PC.
// Without a shared ship no part has a name, and then the game's own cutting is left alone.
//
// How the game cuts: a tool (or an explosion, or a hard knock) posts RequestHierarchySplitEvent. HierarchyProcessor
// queues it and splits up to 15 parts per frame in HandleQueuedSplits. A cut can carry on into parts that are joined
// to the first one. Those are queued directly, so they only show up when they are split.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using HarmonyLib;
using UnityEngine;

namespace ShipCoop
{
    public static class Cutting
    {
        public static Action<Split[]> Done;    // everything split in one go
        public static Action<string> Problem = text => { };

        // Joining players: the game may only cut what we tell it to.
        public static bool OnlyOurs;
        public static bool Asking;             // the game is making this player's own cut
        public static Action<Split> AskHost;
        public static Action<ulong> ByPlayer;  // hosting: set while the game makes the host's own cut

        static readonly Dictionary<ulong, StructurePart> sParts = new Dictionary<ulong, StructurePart>();
        static readonly Dictionary<StructurePart, ulong> sNames = new Dictionary<StructurePart, ulong>();
        static readonly List<Split> sBatch = new List<Split>();
        struct Making { public Split Split; public int Frame; }
        static readonly Dictionary<ulong, Making> sMaking = new Dictionary<ulong, Making>();
        static readonly System.Reflection.ConstructorInfo sQueued = AccessTools.Constructor(AccessTools.Inner(typeof(HierarchyProcessor), "QueuedSplit"), new[] { typeof(StructurePart), typeof(SplitInfo) });
        // Hosting: two players can cut the same part at almost the same time. The second cut goes through the pieces of the first.
        sealed class Old { public float At; public ulong[] Names; public Piece[] Pieces; public Matrix4x4[] Moved; public Quaternion[] Turned; }
        static readonly Dictionary<ulong, Old> sOld = new Dictionary<ulong, Old>();
        static readonly Dictionary<ulong, int> sRequested = new Dictionary<ulong, int>();   // the game's own cuts that are still to be made, and in which frame they came
        static readonly List<Split> sLater = new List<Split>();
        // Hosting: whose cut it is, and of which moment. The game hands one and the same list of planes on to every part that a cut carries
        // on into, also when that takes more than a frame, so the list tells. A cut that nobody asked for is the host's own, and now.
        struct Whose { public Plane[] Planes; public Happened When; }
        static readonly Whose[] sWhose = new Whose[64];   // the last ones. A cut takes a few frames, and the busiest second on record had 19
        static int sNextWhose;
        static void Is(Plane[] planes, Happened when) { if (!OnlyOurs) sWhose[sNextWhose++ % sWhose.Length] = new Whose { Planes = planes, When = when }; }
        static Happened Of(Plane[] planes) { foreach (var known in sWhose) if (planes != null && ReferenceEquals(known.Planes, planes)) return known.When; return Coop.Moment; }
        static bool sPosting;
        public static int Late;                // cuts that went through pieces instead
        static Split sNow;
        static StructurePart sNowPart;

        static class Its   // filled in by Patch, so a problem here only turns this feature off
        {
            public static readonly Private<System.Collections.IList> Queue = new Private<System.Collections.IList>(typeof(HierarchyProcessor), "mQueuedSplitBuffer");
            public static readonly Private<HierarchyProcessor, HashSet<StructurePart>> CarriesOn = new Private<HierarchyProcessor, HashSet<StructurePart>>("mFollowThroughSplitPartBuffer");
            public static readonly Private<float>[] Vaporize = new[] { "m_PreSplitVaporizationMass", "m_PreSplitVaporizationMassPercent", "m_PostSplitVaporizationVolume", "m_PostSplitVaporizationMass" }
                .Select(n => new Private<float>(typeof(VaporizationInfo), n)).ToArray();
        }

        public static void Patch(PatchSet patches)
        {
            patches.Needs(typeof(Its));
            patches.Add(typeof(HierarchyProcessor), "OnRequestHierarchySplit", before: "BeforeRequest");
            patches.Add(typeof(HierarchyProcessor), "TryProcessQueuedSplit", after: "AfterPart");
            patches.Add(typeof(HierarchyProcessor), "HandleQueuedSplits", after: "AfterAll");
            patches.Add(typeof(ShatterableComponent), "Split", before: "BeforeSplit");
            patches.Add(typeof(HierarchySplitCompleteEvent), "GetEvent", after: "AfterSplit");
        }

        // ---- Names

        public static void Forget() { sGone.Clear(); sSorted = null; sParts.Clear(); sNames.Clear(); sBatch.Clear(); sMaking.Clear(); sOld.Clear(); sRequested.Clear(); sLater.Clear(); sNow = null; sNowPart = null; Array.Clear(sWhose, 0, sWhose.Length); }

        public static void Name(StructurePart part, ulong name)
        {
            if (sParts.ContainsKey(name)) { Problem("Two parts would get the name " + name.ToString("x")); return; }
            sParts[name] = part; sNames[part] = name; sSorted = null;
        }

        public static StructurePart Find(ulong name)
        {
            StructurePart part;
            return sParts.TryGetValue(name, out part) && part != null ? part : null;
        }

        public static void Lose(ulong name)
        {
            StructurePart part;
            if (!sParts.TryGetValue(name, out part)) return;
            sParts.Remove(name); sSorted = null;
            if (!ReferenceEquals(part, null)) { sNames.Remove(part); sGone[part] = name; }
        }

        // Named parts that are no longer there, other than by being cut.
        public static ulong[] TakeLost()
        {
            var lost = sParts.Where(p => p.Value == null || !EntityBlueprintComponent.IsValid(p.Value.EntityBlueprintComponent) || p.Value.EntityManager.HasComponent<PendingDestruction>(p.Value.Entity)).Select(p => p.Key).ToArray();
            foreach (var name in lost) Lose(name);
            return lost;
        }

        public static ulong NameOf(StructurePart part) { ulong name; return part != null && sNames.TryGetValue(part, out name) ? name : 0; }

        // Also for a part that has just been lost.
        static readonly Dictionary<StructurePart, ulong> sGone = new Dictionary<StructurePart, ulong>();
        public static ulong NameEver(StructurePart part) { ulong name; return ReferenceEquals(part, null) ? 0 : sNames.TryGetValue(part, out name) || sGone.TryGetValue(part, out name) ? name : 0; }

        static KeyValuePair<ulong, StructurePart>[] sSorted;   // by name, until a part comes or goes
        public static IEnumerable<KeyValuePair<ulong, StructurePart>> All() { return Sorted().Where(p => p.Value != null); }
        public static KeyValuePair<ulong, StructurePart>[] Sorted()
        {
            if (sSorted != null) return sSorted;
            sSorted = sParts.ToArray();
            Array.Sort(sSorted, (a, b) => a.Key.CompareTo(b.Key));
            return sSorted;
        }

        // ---- Reading the game's cuts

        static bool BeforeRequest(RequestHierarchySplitEvent __0)
        {
            if (!OnlyOurs)
            {
                var own = sPosting ? 0 : NameOf(__0.Part);
                if (own == 0) return true;
                try { if (Making_(own)) { var mine = Read(__0.Part.transform, __0.SplitInfo); mine.Part = own; mine.When = Coop.Moment; sLater.Add(mine); return false; } }
                catch (Exception e) { Problem("Couldn't put off a cut: " + e); }
                if (ByPlayer != null) ByPlayer(own);
                sRequested[own] = Time.frameCount;
                return true;
            }
            try
            {
                var name = NameOf(__0.Part);
                if (name == 0) return true;   // not part of the shared ship
                if (!Asking || AskHost == null) return false;
                var split = Read(__0.Part.transform, __0.SplitInfo);
                split.Part = name;
                AskHost(split);
                CutPreview.Show(__0.Part, __0.SplitInfo);
            }
            catch (Exception e) { Problem("Couldn't ask for a cut: " + e); }
            return false;
        }

        // Host: a cut another player asks for. The game may still refuse it.
        public static bool Ask(Split split)
        {
            var part = Find(split.Part);
            if (part == null) return AskPieces(split);
            if (Busy(split.Part)) { sLater.Add(split); return true; }
            sMaking[split.Part] = new Making { Split = split, Frame = Time.frameCount };
            sPosting = true;
            var info = Info(split, part.transform);
            Is(info.Planes, split.When);
            try { Main.EventSystem.Post(RequestHierarchySplitEvent.GetEvent(part, info)); }
            finally { sPosting = false; }
            return true;
        }

        static bool Making_(ulong name) { Making making; return sMaking.TryGetValue(name, out making) && Time.frameCount - making.Frame < 20; }
        static bool Busy(ulong name) { int frame; return Making_(name) || (sRequested.TryGetValue(name, out frame) && Time.frameCount - frame < 20); }

        // Every frame: cuts that had to wait for another one through the same part.
        public static void RunLater()
        {
            if (sLater.Count == 0) return;
            var ready = sLater.Where(s => Find(s.Part) == null || !Busy(s.Part)).ToArray();
            foreach (var split in ready) { sLater.Remove(split); Ask(split); }
        }

        static bool AskPieces(Split split)
        {
            Old old;
            if (!sOld.TryGetValue(split.Part, out old) || Time.time - old.At > 2) return false;
            var any = false;
            for (var i = 0; i < old.Names.Length; i++)
            {
                var m = old.Moved[i]; var q = old.Turned[i];
                var moved = new Split { Part = old.Names[i], When = split.When, Gap = split.Gap, Point = V(m.MultiplyPoint3x4(V(split.Point))), ImpactDirection = V(q * V(split.ImpactDirection)), Push = split.Push, Impact = split.Impact, Tangents = split.Tangents, Vaporize = split.Vaporize,
                    Slices = split.Slices.Select(s => new Slice { Point = V(m.MultiplyPoint3x4(V(s.Point))), Normal = V(q * V(s.Normal)), Tangent = V(q * V(s.Tangent)) }).ToArray() };
                if (moved.Slices.Any(s => Crosses(s, old.Pieces[i])) && Ask(moved)) any = true;
            }
            if (any) Late++;
            return any;
        }

        static bool Crosses(Slice slice, Piece piece)
        {
            var n = V(slice.Normal); var half = V(piece.Size) * 0.5f;
            var reach = Mathf.Abs(n.x) * half.x + Mathf.Abs(n.y) * half.y + Mathf.Abs(n.z) * half.z;
            return Mathf.Abs(Vector3.Dot(n, V(piece.Center) - V(slice.Point))) < reach;
        }

        // Copied here and not when the cut is asked for: the cutter reuses one list of planes for all its
        // queued cuts, and the part may have moved since.
        static void BeforeSplit(ShatterableComponent __instance, ref SplitInfo __0, bool __1)
        {
            CutPreview.Real(__instance);
            if (__1) return;   // something attached to the part being cut
            sNow = null; sNowPart = null;
            try
            {
                var part = __instance.GetComponent<StructurePart>();
                var name = NameOf(part);
                sNowPart = part;
                Making ours; var when = OnlyOurs ? new Happened() : Of(__0.Planes);
                if (sMaking.TryGetValue(name, out ours)) { sMaking.Remove(name); if (Time.frameCount - ours.Frame < 20) { __0 = Info(ours.Split, __instance.transform); Is(__0.Planes, when); } }   // the part has moved since Make
                if (name == 0) return;   // often a part that was split a moment ago and is asked for twice, which the game ignores
                sNow = Read(__instance.transform, __0);
                sNow.Part = name; sNow.When = when;
            }
            catch (Exception e) { Problem("Couldn't read a cut: " + e); sNow = null; }
        }

        static void AfterSplit(StructurePart __0, StructurePart[] __1)
        {
            try
            {
                if (__0 != sNowPart || __1 == null || __1.Length == 0) return;
                if (sNow == null) { if (sParts.Count > 0) Problem("A part without a name was cut: " + __0.name); return; }
                var split = sNow;
                sNow = null;
                split.Pieces = __1.Select(Measure).ToArray();
                for (var i = 0; i < __1.Length; i++) if (__1[i] != null) Name(__1[i], PartNames.Piece(split.Part, i));
                var there = __1.Select((p, i) => i).Where(i => __1[i] != null).ToArray();
                var from = __0.transform;
                foreach (var name in sOld.Where(o => Time.time - o.Value.At > 2).Select(o => o.Key).ToArray()) sOld.Remove(name);
                sRequested.Remove(split.Part);
                sOld[split.Part] = new Old { At = Time.time, Names = there.Select(i => PartNames.Piece(split.Part, i)).ToArray(), Pieces = there.Select(i => split.Pieces[i]).ToArray(),
                    Moved = there.Select(i => __1[i].transform.worldToLocalMatrix * from.localToWorldMatrix).ToArray(), Turned = there.Select(i => Quaternion.Inverse(__1[i].transform.rotation) * from.rotation).ToArray() };
                sParts.Remove(split.Part); sSorted = null;
                sNames.Remove(__0);
                sBatch.Add(split);
            }
            catch (Exception e) { Problem("Couldn't read what came out of a cut: " + e); }
        }

        // The host's list already holds everything its cuts carried on into.
        static void AfterPart(HierarchyProcessor __instance) { if (OnlyOurs) Its.CarriesOn.Of(__instance).Clear(); }

        // Cuts are told to the others together, at the end of the frame's cutting. Anything that names the new pieces has to come after them.
        public static void TellNow() { AfterAll(); }

        static void AfterAll()
        {
            if (sBatch.Count == 0) return;
            var batch = sBatch.ToArray();
            sBatch.Clear();
            try { if (Done != null) Done(batch); }
            catch (Exception e) { Problem("Couldn't pass on a cut: " + e); }
        }

        static Vec V(Vector3 v) { return new Vec(v.x, v.y, v.z); }
        static Vector3 V(Vec v) { return new Vector3(v.X, v.Y, v.Z); }

        static Split Read(Transform part, SplitInfo info)
        {
            var split = new Split
            {
                Gap = info.SplitGap, Point = V(part.InverseTransformPoint(info.SplitPoint)), ImpactDirection = V(part.InverseTransformDirection(info.ImpactDirection)),
                Push = new Force { Amount = info.SplitForce.Force, Mode = (byte)info.SplitForce.ForceMode }, Impact = new Force { Amount = info.ImpactForce.Force, Mode = (byte)info.ImpactForce.ForceMode },
                Tangents = info.Tangents != null && info.Tangents.Length >= info.Planes.Length,
                Vaporize = Its.Vaporize.Select(f => f.Of(info.VaporizationInfo)).ToArray()
            };
            split.Slices = info.Planes.Select((p, i) => new Slice
            {
                Point = V(part.InverseTransformPoint(p.ClosestPointOnPlane(part.position))), Normal = V(part.InverseTransformDirection(p.normal)),
                Tangent = split.Tangents ? V(part.InverseTransformDirection(info.Tangents[i])) : new Vec()
            }).ToArray();
            return split;
        }

        static Piece Measure(StructurePart part)
        {
            var mesh = part == null || part.Shatterable == null ? null : part.Shatterable.GetMesh();
            return mesh == null ? new Piece() : new Piece { Center = V(mesh.bounds.center), Size = V(mesh.bounds.size) };
        }

        // ---- Making cuts from another PC. The results arrive in Done, usually on the next frame.

        // Goes straight into the game's queue. Its usual checks are skipped: the host's game already made this cut.
        public static bool Make(Split split)
        {
            var part = Find(split.Part);
            if (part == null) return false;
            sMaking[split.Part] = new Making { Split = split, Frame = Time.frameCount };
            Its.Queue.Of(HierarchyProcessor.Instance).Add(sQueued.Invoke(new object[] { part, Info(split, part.transform) }));
            return true;
        }

        // Whether the game has gone through all the cuts that Make gave it. One that comes to nothing here ends without a word.
        public static bool AllMade { get { var game = HierarchyProcessor.Instance; return game == null || Its.Queue.Of(game).Count == 0; } }

        // The pieces are thrown apart by the host's game only. Elsewhere each goes on as the whole did (Movement.Found), until the host's
        // first word about it says how it was thrown. With a force here too it would be thrown twice.
        static SplitInfo Info(Split split, Transform at)
        {
            var throws = OnlyOurs ? 0 : 1;
            object vaporize = new VaporizationInfo();
            for (var i = 0; i < Its.Vaporize.Length; i++) Its.Vaporize[i].Set(vaporize, split.Vaporize[i]);
            return new SplitInfo(split.Slices.Select(s => new Plane(at.TransformDirection(V(s.Normal)), at.TransformPoint(V(s.Point)))).ToArray(), split.Gap, at.TransformPoint(V(split.Point)),
                new ForceInfo(split.Push.Amount * throws, (ForceMode)split.Push.Mode), new ForceInfo(split.Impact.Amount * throws, (ForceMode)split.Impact.Mode), at.TransformDirection(V(split.ImpactDirection)), (VaporizationInfo)vaporize,
                split.Slices.Select(s => split.Tangents ? at.TransformDirection(V(s.Tangent)) : Vector3.Cross(at.TransformDirection(V(s.Normal)), Mathf.Abs(s.Normal.Y) < 0.9f ? at.up : at.right).normalized).ToArray());   // the game needs these
        }
    }
}
