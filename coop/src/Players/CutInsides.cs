// The true inside of a cut takes longer to make than the cut itself (Section.cs). So an end shows a plain picture at once, and its bones as soon as they are ready: the same part of the same figure has another mesh from then on.
// Cuts come first. While one is at work or waits, nothing goes on here but what the second thread has begun.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    public sealed class CutInsides
    {
        readonly BodyKit mKit; readonly Journal mLog;
        readonly Queue<BodyLook> mWaiting = new Queue<BodyLook>(); Steps mNow;

        public CutInsides(BodyKit kit, Journal log) { mKit = kit; mLog = log; }

        // The same for everybody. It takes about 40 ms, so whoever needs it first makes it, on a second thread.
        static Anatomy sBody; static readonly object sOne = new object();
        public static Anatomy Body(Skeleton body) { lock (sOne) return sBody ?? (sBody = new Anatomy(body)); }

        public bool Busy => mNow != null || mWaiting.Count > 0;   // for tests. A cut is done without it

        // Looks that a figure has just put on. One that stands in for a cut that failed has no end of its own.
        public void Add(IEnumerable<BodyLook> looks) { foreach (var l in looks) if (l != null && !l.StandsIn && l.Shape.Parts.Any(p => p.Plane != null)) mWaiting.Enqueue(l); }

        // Once in each frame in which no cut is at work.
        public void Update()
        {
            if (mNow == null) { if (mWaiting.Count == 0) return; mNow = new Steps(Make(mWaiting.Dequeue())); }
            try { if (!mNow.Run()) mNow = null; } catch (Exception e) { mNow = null; mLog.LogWarning("The end of a cut keeps its plain picture: " + e); }
        }

        IEnumerator Make(BodyLook look)
        {
            var was = look.Shape; var open = was.Parts.Select(p => p.Plane != null).ToArray(); if (!look.Whole.Any(p => open[p.Part] && p.Mesh != null)) yield break;   // that figure is gone
            BodyShape made = null; ReadyMesh[] whole = null, seen = null; var own = look.Seen.Count > 0;
            yield return BodyMeshes.Aside("the inside of a cut", () =>
            {
                made = Section.Fill(was, Body(mKit.Body)); var rest = open.Select(o => !o).ToArray(); whole = BodyMeshes.Ready(made.Whole(rest)); if (!own) return;
                OwnView.Take(made, mKit.EyesInSuit, out var s, out _, rest); seen = BodyMeshes.Ready(s);   // its shadow stays, as the outline does
            });
            foreach (var (meshes, into) in new[] { (whole, look.Whole), (seen, look.Seen) }) foreach (var m in meshes ?? new ReadyMesh[0])
            {
                var fresh = m.Make(mKit.Binds); var old = into.FirstOrDefault(p => p.Part == fresh.Part); if (old == null || old.Mesh == null) fresh.Destroy(); else old.Take(fresh.Mesh);
                yield return null;   // one mesh in a frame
            }
            look.Shape = made;   // to be cut again
        }
    }
}
