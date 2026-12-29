// Which parts move together, as one body, and what a joining PC does when that is not the same there as on the host's.
using System;
using System.Collections.Generic;
using System.Linq;
using BBI.Unity.Game;
using Unity.Entities;
using UnityEngine;
using static ShipCoop.Vectors;

namespace ShipCoop
{
    public sealed partial class Sharing
    {
        const float GroupsEvery = 0.5f;

        // One set of parts that move together.
        public sealed class Group
        {
            public Rigidbody Body;
            public ulong Name;                             // its part with the lowest name
            public StructurePart Anchor;
            public readonly List<ulong> Parts = new List<ulong>();
            public Movement.Path Goal;                     // where another PC has it, or null
            internal Movement.Path Path; internal float Reach;   // Movement's own: what it goes along here; metres from its middle to its furthest corner
            public int Shape; public double Since;         // hosting: the last change to the ship by when it had these parts, and when that was
        }

        readonly Dictionary<Rigidbody, Group> mGroups = new Dictionary<Rigidbody, Group>();
        Dictionary<ulong, Group> mGroupOf = new Dictionary<ulong, Group>(), mGroupWas = new Dictionary<ulong, Group>();   // now, and before they were last looked for
        readonly Shapes mShapes = new Shapes();            // hosting
        readonly Unsettled<Rigidbody> mShaken = new Unsettled<Rigidbody>();   // hosting: groups that may be coming apart
        float mNextGroups;

        readonly Dictionary<ulong, float> mApart = new Dictionary<ulong, float>();       // joining: parts in a group here but alone on the host's PC, and since when
        // Parts that are loose on a joining PC but still joined to something on the host's. The host only names one part of
        // each group, so the joining PC has to ask where the others are, or they would drift off.
        readonly HashSet<ulong> mStray = new HashSet<ulong>();                           // joining: what we ask about
        readonly Dictionary<ulong, float> mStraySince = new Dictionary<ulong, float>();
        int mStrays;
        const int MostStrays = 150;                        // in one question
        // The other way around: groups that are apart on the host's PC but joined here, by the part the host names them by.
        sealed class Doubt { public float Next; public int Asked; public bool Waiting; }
        readonly Dictionary<ulong, Doubt> mJoined = new Dictionary<ulong, Doubt>();
        const int MaxDoubts = 10, MaxAsks = 5;             // per half second, and per group
        int mSeparated;
        float mNextAsk;
        public int Loosened;                               // for the log

        void FindGroups()
        {
            mNextGroups = Time.realtimeSinceStartup + GroupsEvery;
            var was = mGroupOf; mGroupOf = mGroupWas; mGroupWas = was;
            mGroups.Clear(); mGroupOf.Clear();
            foreach (var part in Cutting.All())   // in order of name
            {
                var body = part.Value.GetComponentInParent<Rigidbody>();
                if (body == null) continue;
                Group group;
                if (!mGroups.TryGetValue(body, out group)) mGroups[body] = group = new Group { Body = body, Name = part.Key, Anchor = part.Value };
                group.Parts.Add(part.Key);
                mGroupOf[part.Key] = group;
            }
            if (!Follows) foreach (var group in mGroups.Values) group.Shape = mShapes.See(group.Name, group.Parts, Log.Steps, Time.realtimeSinceStartup, out group.Since);
            Hold.Count();                                  // under their new names
            Moving.Regrouped(mGroupWas);
            if (Follows) Separate();
        }

        Group GroupOf(ulong part) { Group group; return mGroupOf.TryGetValue(part, out group) && group.Body != null ? group : null; }

        // Hosting: this part's group is changing. The game takes it apart a moment later.
        void Shake(ulong part)
        {
            Group group;
            if (mGroupOf.TryGetValue(part, out group) && group.Body != null) mShaken.Add(group.Body, Time.frameCount);
        }

        // Something always waits for its moment while somebody melts something, so this looks for what takes groups apart.
        static readonly Predicate<Frame> sTakesApart = frame => frame.Type == Msg.Cuts || frame.Type == Msg.Joints || frame.Type == Msg.Gone;

        bool Shaking(Group group) { return mShaken.Has(group.Body); }

        void Calm() { if (mShaken.Look(Time.frameCount)) mNextGroups = 0; }

        // Groups only ever fall apart, so a part the host has on its own should be on its own here too.
        void Separate()
        {
            if (mWaiting.Any(sTakesApart) || mExpected.Count > 0) return;
            FindJoined();
            var apart = new List<ulong>();
            foreach (var group in mGroups.Values)
            {
                if (group.Parts.Count < 2) continue;
                foreach (var name in group.Parts)
                {
                    var target = Moving.About(name);
                    if (target != null && target.Move.Parts == 1) apart.Add(name);
                }
            }
            foreach (var name in mApart.Keys.Except(apart).ToArray()) mApart.Remove(name);
            foreach (var name in apart)
            {
                float since;
                if (!mApart.TryGetValue(name, out since)) { mApart[name] = Time.time; continue; }
                if (Time.time - since < 2) continue;
                mApart.Remove(name);
                Loosened++;
                Break(new JointsBroken { Visit = Log.Visit, Part = name, All = true });
            }
        }

        // The host names one part of each of its groups. If a group here has two of those, then it is in pieces on the host's PC.
        void FindJoined()
        {
            var joined = new HashSet<ulong>();
            foreach (var group in mGroups.Values)
            {
                if (group.Parts.Count < 3) continue;   // of two parts one is alone, and Separate sees to that
                var named = new List<Movement.Path>();
                foreach (var name in group.Parts) { var target = Moving.About(name); if (target != null) named.Add(target); }
                if (named.Count < 2) continue;
                foreach (var target in named.OrderByDescending(t => t.Move.Parts).Skip(1)) if (target.Move.Parts > 1) joined.Add(target.Move.Part);
            }
            foreach (var name in mJoined.Keys.Where(n => !joined.Contains(n)).ToArray()) mJoined.Remove(name);
            var asking = 0;
            foreach (var name in joined)
            {
                Doubt doubt;
                if (!mJoined.TryGetValue(name, out doubt)) { mJoined[name] = new Doubt { Next = Time.time + 2 }; continue; }   // it may only be a moment behind
                if (Time.time < doubt.Next || asking++ >= MaxDoubts) continue;
                doubt.Next = Time.time + (doubt.Asked + 1 >= MaxAsks ? 30 : 5);
                doubt.Waiting = true;
                if (++doubt.Asked == MaxAsks && ++Stuck > 0) mLog.LogWarning("Sharing: " + name.ToString("x") + " still won't come apart here, asking less often");
                mSend(Msg.Together, new Together { Visit = Log.Visit, Part = name }.ToBytes());
            }
        }

        // Takes the host's group loose from everything else here.
        bool Separate(Together hosts)
        {
            var group = GroupOf(hosts.Part);
            if (group == null) return false;
            var loosen = Together.Loosen(group.Parts.ToArray(), hosts.Parts);
            if (loosen.Length == 0) return false;
            foreach (var name in loosen) Break(new JointsBroken { Visit = Log.Visit, Part = name, Keep = loosen });
            mSeparated++;
            if (mSeparated <= 40) mLog.LogInfo("Sharing: the host has " + hosts.Part.ToString("x") + " apart with " + hosts.Parts.Length + " parts, but here it was in a group of " + group.Parts.Count + ". Took " + loosen.Length + " parts loose together");
            return true;
        }

        // ---- The other way around: loose here, but still joined on the host's PC.

        readonly Dictionary<ulong, Doubt> mMending = new Dictionary<ulong, Doubt>();
        public int Rejoined, Stuck;

        // Whether it is where the host has it, which hardly moves there. Loose parts that overlap push each other a little. What it goes beside has to be
        // there: PlaceBy takes that as it lies here for the truth, and on something long a few degrees are metres at the far end.
        const float CloseBy = 0.08f, TurnedBy = 5;         // metres and degrees
        bool InPlace(Group group) { return Near(group, CloseBy, TurnedBy); }

        // The loose group itself only has to be as near as it gets, turned by any angle: what it touches here can hold it back. It isn't let through that
        // for so little, and it would never be joined again, although PlaceBy puts it right. It is asked about only when it was steered there for seconds.
        const float NextTo = (float)Follower.Held + 0.22f;   // metres from there to the nearest part that it can be joined to
        bool Arrived(Group group) { return Near(group, (float)Follower.Held, 180); }

        bool Near(Group group, float off, float turned)
        {
            if (group.Body == null || Hold.Mine(group.Name)) return false;
            if (group.Goal == null) return group.Body.isKinematic;
            var part = Cutting.Find(group.Goal.Name); var goal = group.Goal.Move;
            if (part == null) return false;
            if (group.Body.isKinematic) return true;
            Vector3 at; Quaternion turn;
            Movement.Now(group.Goal, out at, out turn);
            return V(goal.Speed).magnitude < 1 && V(goal.Spin).magnitude < 0.3f && Vector3.Distance(at, part.transform.position) < off && Quaternion.Angle(turn, part.transform.rotation) <= turned;
        }

        // Exactly where it belongs next to the other group, as once joined it stays the way it is. Next to something fixed that the host said nothing
        // about, that is where the host has it.
        void PlaceBy(Group group, Group other)
        {
            var part = Cutting.Find(group.Goal.Name).transform;
            Vector3 goal; Quaternion goalTurn;
            Movement.Now(group.Goal, out goal, out goalTurn);
            var turn = Quaternion.identity; var want = goal;
            if (other.Goal != null)
            {
                var mark = Cutting.Find(other.Goal.Name).transform; Vector3 theirs; Quaternion theirTurn;
                Movement.Now(other.Goal, out theirs, out theirTurn);
                turn = mark.rotation * Quaternion.Inverse(theirTurn);
                want = mark.position + turn * (goal - theirs);
            }
            var rest = turn * goalTurn * Quaternion.Inverse(part.rotation);
            var at = part.position; var body = group.Body.transform;
            var place = want + rest * (body.position - at); var turned = rest * body.rotation;
            body.SetPositionAndRotation(place, turned);
            group.Body.position = place; group.Body.rotation = turned;   // both, as in Movement.Put: a physics step before the game joins them would still steer from the old place
            group.Body.velocity = other.Body.velocity; group.Body.angularVelocity = other.Body.angularVelocity;
        }

        // Metres from where another PC has it now.
        static float Off(Movement.Path goal, Vector3 at) { Vector3 should; Quaternion turn; Movement.Now(goal, out should, out turn); return Vector3.Distance(should, at); }

        // For the log: how far it is from where another PC has it.
        static string OffBy(Group group)
        {
            var part = Cutting.Find(group.Goal.Name).transform; Vector3 at; Quaternion turn;
            Movement.Now(group.Goal, out at, out turn);
            return Vector3.Distance(at, part.position).ToString("F3") + " m off and turned by " + Quaternion.Angle(turn, part.rotation).ToString("F1");
        }

        string Where(Group g)
        {
            var part = g.Goal == null ? null : Cutting.Find(g.Goal.Name);
            return g.Name.ToString("x") + " with " + g.Parts.Count + (g.Body.isKinematic ? ", fixed" : "") + (Hold.Mine(g.Name) ? ", in our hands" : "") + (part == null ? ", no goal" : ", " + Off(g.Goal, part.transform.position).ToString("F3") + " m off, goal speed " + V(g.Goal.Move.Speed).magnitude.ToString("F3") + " spin " + V(g.Goal.Move.Spin).magnitude.ToString("F3") + ", " + (Movement.Moment - g.Goal.At).ToString("F1") + " s old");
        }

        bool CantJoin(Together hosts, string why) { if (++mCantJoin <= 20) mLog.LogInfo("Sharing: couldn't join " + hosts.Part.ToString("x") + " again: " + why); return false; }
        int mCantJoin;
        float mJoinedAt = -1;

        void Mend()
        {
            foreach (var name in mMending.Keys.Where(n => !mStray.Contains(n)).ToArray()) mMending.Remove(name);
            if (mWaiting.Any(sTakesApart) || mExpected.Count > 0) return;
            var asking = 0;
            foreach (var name in mStray)
            {
                Doubt doubt;
                var group = GroupOf(name);
                if (!mMending.TryGetValue(name, out doubt)) { mMending[name] = new Doubt { Next = Time.time + 2 }; continue; }   // the host may be about to say so
                if (Time.time < doubt.Next || group == null || group.Goal == null || group.Goal.Move.Parts <= group.Parts.Count || !Arrived(group) || asking++ >= MaxDoubts) continue;
                doubt.Next = Time.time + (++doubt.Asked >= MaxAsks ? 30 : 4);
                doubt.Waiting = true;
                mSend(Msg.Together, new Together { Visit = Log.Visit, Part = name }.ToBytes());
            }
        }

        // Puts a joint back between our loose group and the nearest part that the host has it together with.
        bool Join(Together hosts)
        {
            Doubt doubt;
            if (Time.time - mJoinedAt < 0.5f) { if (mMending.TryGetValue(hosts.Part, out doubt)) { doubt.Asked--; doubt.Next = Time.time + 1; } return false; }   // the game is still working out the groups
            var group = GroupOf(hosts.Part);
            if (group == null || group.Goal == null || !Arrived(group)) return CantJoin(hosts, "it moved");
            var theirs = new HashSet<ulong>(hosts.Parts);
            if (!group.Parts.All(theirs.Contains)) return CantJoin(hosts, "it has parts that aren't in the host's group");   // they first have to come apart
            StructurePart one = null, other = null; var best = float.MaxValue;
            var around = hosts.Parts.Select(n => new { Group = GroupOf(n), Part = Cutting.Find(n) }).Where(x => x.Part != null && x.Group != null && x.Group != group && (x.Group.Goal != null || x.Group.Body.isKinematic) && InPlace(x.Group)).Select(x => new { x.Part, Box = Box(x.Part) }).Where(x => x.Box != null).ToArray();
            foreach (var mine in group.Parts.Select(Cutting.Find).Where(p => p != null))
            {
                var box = Box(mine);
                if (box == null) continue;
                foreach (var x in around)
                {
                    Vector3 a, b; Nearest(box.Value, x.Box.Value, out a, out b);
                    var far = Vector3.Distance(a, b) + 0.001f * Vector3.Distance(box.Value.center, x.Box.Value.center);
                    if (far < best) { best = far; one = mine; other = x.Part; }
                }
            }
            if (one == null || best > NextTo || !EntityBlueprintComponent.IsValid(one.EntityBlueprintComponent) || !EntityBlueprintComponent.IsValid(other.EntityBlueprintComponent)) return CantJoin(hosts, "none of the host's " + hosts.Parts.Length + " parts is in place next to it. Nearest " + best.ToString("F2") + " m, " + string.Join("; ", hosts.Parts.Select(GroupOf).Where(g => g != null && g != group).Distinct().OrderByDescending(g => g.Parts.Count).Take(3).Select(Where).ToArray()));
            var held = OffBy(group);
            PlaceBy(group, GroupOf(Cutting.NameOf(other)));
            Vector3 from, to; Nearest(Box(one).Value, Box(other).Value, out from, out to);   // now that it lies where it belongs. The game goes by this place when one of the two is cut
            var at = (from + to) / 2; var way = other.transform.position - one.transform.position;
            way = way.sqrMagnitude < 1e-6f ? Vector3.up : way.normalized;
            var side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var up = Vector3.Cross(way, side);
            const float half = 0.1f;
            var points = new List<Unity.Mathematics.float2> { new Unity.Mathematics.float2(-half, -half), new Unity.Mathematics.float2(half, -half), new Unity.Mathematics.float2(half, half), new Unity.Mathematics.float2(-half, half) };
            var joint = new HierarchyJointData(1, points, Place(one, at, way, side, up), Place(other, at, way, side, up), false);
            World.DefaultGameObjectInjectionWorld.GetExistingSystem<StructureGraphSystem>().QueueEdgeToBeAdded(one.Entity, other.Entity, StructureGraphJointDataComponent.FromHierarchyJointData(joint), points);
            Rejoined++; mJoinedAt = Time.time;
            mNextGroups = 0;
            if (Rejoined <= 40) mLog.LogInfo("Sharing: " + hosts.Part.ToString("x") + " was loose here only, " + group.Parts.Count + " parts, " + held + ". Joined " + one.name + " to " + other.name + " again");
            return true;
        }

        // About the nearest point of each to the other.
        static void Nearest(Bounds one, Bounds other, out Vector3 from, out Vector3 to) { to = other.ClosestPoint(one.ClosestPoint(other.center)); from = one.ClosestPoint(to); }

        internal static Bounds? Box(StructurePart part) { var looks = part.GetComponent<Renderer>(); if (looks != null) return looks.bounds; var shape = part.GetComponentInChildren<Collider>(); return shape == null ? (Bounds?)null : shape.bounds; }

        static JointHelper.JointTransform Place(StructurePart part, Vector3 at, Vector3 way, Vector3 side, Vector3 up)
        {
            var back = Quaternion.Inverse(part.transform.rotation);
            return new JointHelper.JointTransform(back * (at - part.transform.position), back * way, back * side, back * up);
        }

        // to do: two cases stay loose for good. The part that comes loose carries the name of something fixed: it has a goal, so nobody asks about it, nor
        // about the rest, as that is fixed. And when both the loose group and all that it could go beside are held back (InPlace).
        void AskWhere()
        {
            if (!Asks || Time.time < mNextAsk) return;
            mNextAsk = Time.time + 1;
            // New ones only once this PC has caught up. Asking goes on meanwhile, or the host would forget about them.
            if (!mWaiting.Any(sTakesApart) && mExpected.Count == 0) foreach (var group in mGroups.Values)
            {
                if (group.Goal != null || group.Body == null || group.Body.isKinematic) { mStraySince.Remove(group.Name); continue; }
                float since;
                if (!mStraySince.TryGetValue(group.Name, out since)) mStraySince[group.Name] = Time.time;
                else if (Time.time - since > 0.9f && mStray.Add(group.Name)) mStrays++;
            }
            mStray.RemoveWhere(n =>                        // gone, joined again, or apart on the host's PC too. An old answer would pull a whole group to where this part was once
            {
                var g = GroupOf(n);
                if (g != null && g.Name == n && Moving.About(n) == null) return false;
                Moving.Answered(n);
                return true;
            });
            Mend();
            if (mStray.Count == 0) return;
            mSend(Msg.Where, new PartsGone { Visit = Log.Visit, Parts = mStray.Take(MostStrays).ToArray() }.ToBytes());
        }

        // For tests: a part loose on this PC only, and whether we ask the host where such parts belong.
        public bool Asks = true;
        public bool LoosenHere(ulong part) { return Break(new JointsBroken { Visit = Log.Visit, Part = part, All = true }); }
        public ulong[] PartsWith(ulong part) { var group = GroupOf(part); return group == null ? new ulong[0] : group.Parts.ToArray(); }
        public bool Told(ulong part) { return Moving.About(part) != null; }
        public string GoalOf(ulong part, Vector3 belongs)
        {
            var group = GroupOf(part);
            return (group == null || group.Goal == null || Cutting.Find(group.Goal.Name) == null ? "no goal" : "goal " + group.Goal.Name.ToString("x") + " " + Off(group.Goal, belongs).ToString("F3") + " m from there, " + OffBy(group) + ", " + (Movement.Moment - group.Goal.At).ToString("F2") + " s old") + ", " + mWaiting.Count + " waiting, " + mExpected.Count + " cuts under way";
        }
        public bool HasGoal(ulong part) { var group = GroupOf(part); return group != null && group.Goal != null; }
        public int GroupSize(ulong part) { var group = GroupOf(part); return group == null ? 0 : group.Parts.Count; }

        // For tests: stops everything that drifts, so that two PCs can be compared.
        public void Freeze() { foreach (var group in mGroups.Values) if (group.Body != null && !group.Body.isKinematic) { group.Body.velocity = Vector3.zero; group.Body.angularVelocity = Vector3.zero; } }

        // For tests: every part, which group it is in, and where it is.
        public string[] Snapshot()
        {
            FindGroups();
            return mGroups.Values.SelectMany(g => g.Parts.Select(n => { var p = Cutting.Find(n).transform.position; return n.ToString("x") + " " + g.Name.ToString("x") + " " + p.x.ToString("R") + " " + p.y.ToString("R") + " " + p.z.ToString("R") + " " + Cutting.Find(n).name.Replace(' ', '_') + (g.Body.isKinematic ? "|fixed" : "") + "|" + g.Body.mass.ToString("F1") + "kg" + Turned(Cutting.Find(n).transform.rotation); })).ToArray();
        }

        static string Turned(Quaternion q) { return " " + q.x.ToString("R") + " " + q.y.ToString("R") + " " + q.z.ToString("R") + " " + q.w.ToString("R"); }
    }
}
