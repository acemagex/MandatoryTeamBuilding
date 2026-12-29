// DRAFT for N6, never compiled: pieces, not a file. Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// How the drafts of N2 to N5 take in bodies. A limb has a name like a part, and a piece of a body is a group. So most of it is one
// question in one place: Limbs.Is(name).

// ---- Ship\Follow.cs (with N5's Short.cs)

        readonly LimpBodies mLimp; readonly uint[] mBends = new uint[Limbs.Count];

    // Heard, for a packet that may get lost, before its groups:
            var set = Motion.Header + packet[8];           // behind the player. at, as Motion.Read gave it, is behind these sets
            for (var i = 0; i < packet[9]; i++)
            {
                Tag body; var known = mKnown.Find(by, Motion.Number(packet, set), out body) && Limbs.Is(body.Group);
                if (Motion.Bend(packet, ref set, known ? body.Parts : 0, mBends) && Accepted(by, body, head.Time)) mLimp.Bent(body, head.Time, mBends);
            }
    // One without its tag is dropped: the tag has how the body is bent itself.
    // Accepted: the first line of Moved, as a question.

    // Moved, after Accepted:           if (Limbs.Is(tag.Group)) { mLimp.Heard(by, tag, now, time, known, !loose); return; }     With the bends, if the tag has any
    // Again(by, time):                 mLimp.Again(by, time);
    // FixedUpdate, at its end:         mLimp.FixedUpdate(player, inShip);
    // Update, after its own groups and before the speakers' Certain:   mLimp.Look(stamp, mSpeakers, eyes);
    // For who joins, Known.All(guest): if (Limbs.Is(tag.Group)) mLimp.Fill(ref tag, stamp);

// ---- Ship\Holding.cs (N4). Its IShip answers for both:

    // GroupOf(ulong part)      Limbs.Is(part) ? Bodies.GroupOf(part) : as before
    // GroupOf(Rigidbody body)  Bodies.GroupOf(Bodies.NameOf(body)), and when that is 0 as before
    // BodyOf(ulong name)       Limbs.Is(name) ? Bodies.Limb(name) : as before.        For a piece that is its uppermost limb: enough for "how fast is it" (Fast)
    // new: ulong NameOf(Rigidbody body)   the limb, or else the group.                new: Transform Where(ulong name)   the limb's or the part's own. Takes the place of Part(name).transform

        void Has(HandGrab hand) { if (hand != null && hand.GrabbedRigidbody != null && !hand.GrabbedRigidbody.isKinematic) Has(hand.GrabbedRigidbody, hand.GrabbedStructurePart, Grasp.Hands); }
        void Has(Rigidbody body, StructurePart part, Grasp how) { var name = part != null ? mShip.NameOf(part) : mShip.NameOf(body); if (name != 0) mGrips.Has(name, how); }   // a limb has no StructurePart
    // The same for the grapple: Has(mHook.GrappledRigidbody, mHook.GrappledStructurePart, Grasp.Rope).

    // Two who pull at one body mostly have different limbs of it. Each limb is a body of its own for physics, and the joints share out
    // the rest. So the sum is made for each rigid body, and not for each group:
        ulong Rigid(ulong part) { return Limbs.Is(part) ? part : mShip.GroupOf(part); }
        void Add(ulong part) { var group = mShip.GroupOf(part); var rigid = Rigid(part); if (group != 0 && Shared(group) && !mBodies.Contains(rigid)) mBodies.Add(rigid); }
        // Work(ulong rigid):   var group = mShip.GroupOf(rigid); var body = mShip.BodyOf(rigid);   mJudge.Pulls(player, group) as before, and   Rigid(pull.Part) == rigid   in the place of   GroupOf(pull.Part) == group

    // Add(Rigidbody body, Pull pull, double age):   var where = mShip.Where(pull.Part);   in the place of   mShip.Part(pull.Part).transform

    // AfterHand and AfterRope give up without a StructurePart. Instead:
        //   var name = part != null ? mShip.NameOf(part) : mShip.NameOf(body); var where = name == 0 ? null : mShip.Where(name); if (where == null) return;
        // and where.position and where.rotation in the place of part.transform's. AfterRope: a part's rope is named after its group, as before; a body's after the limb that it holds.
        // MassRatio takes the limb's own weight, as the game does today. A hand that has a forearm feels 4 kg, and the joints bring the rest after it.

    // Throw: Part = mShip.NameOf(body), seen from mShip.Where(that).
    // Make:  if (shove.Blast && Limbs.Is(shove.Part)) { Bodies.Push(mShip.GroupOf(shove.Part), V(shove.At), shove.Force, shove.Reach); return; }   Force is a speed here (LimpBodies.Blast)
    //        otherwise body = mShip.BodyOf(Rigid(shove.Part)), place from mShip.Where(shove.Part).

    // After LimpBodies.Make, Cut and Gone, as after every cut of the ship:   mHolding.Count();   and hosting, before it, the judge's Look. Right there and not in the
    // next frame: physics steps may come first, and a new piece would count as the host's in them.

// ---- Ship\Impacts.cs (N4): nothing changes

    // Before(one, collision): one is a part's body, as limbs have no HierarchyCollisionListener. collision.rigidbody may be a limb: GroupOf gives its piece.
    // So a body that this player threw takes along the parts it hits, and a beam that they swing takes along the body. HandleCollision itself returns
    // for something without a listener: a body never damages a part. (read)
    // Felt: this player floats into a body, and it is theirs. Shown bodies touch the player (layer 26), so that works for both layers.

// ---- Explosions. The host makes one, and tells it (N3: Blast). Right there:   Bodies.Blast(at, demolition ? 10 : 4, 2 * radius);   (damage-and-death.md, D10)

// ---- Somebody who is knocked out, but alive (Players\ShownPlayer, Core\Shown.cs)

    // Posed.Limp is on: the figure goes limp here (PlayerBody.GoLimp), with its colliders on LimpBodies.Shown, its joints' drives left on, and a drag of 1 on
    // all limbs. Before every physics step only the pelvis is steered: Limp.Steer towards where it hangs under the player's place, as shown one step later. The
    // rest swings by itself, a little differently on every PC. Their own PC moves the player as it always does; their own limbs hang on that in the same way.
    // Off again: the figure's own way back to its clips (B9). The grapple holds players as today (Catching), not limbs: NameOf gives 0 for them.

// ---- Somebody dies

    // Killed (damage-and-death.md, section 8) has a number for the body, a moment, the joints that hold, the pose as 11 numbers of Limbs.Pack (the first one is not used),
    // and place, turn, speed and spin of its middle (Brief, 24 bytes).
    // The victim's PC: limp at once, as above but with nothing steered. When Killed comes back with a number: Make(number, ..., fresh: false).
    // Everybody else, the host too: Make in the moment that Killed names (Agenda, N3). There the figure is where it was when they died, so nothing jumps.
    // The host moves the body from then on. It is behind the victim by what is shown late, as with every part that a guest gives back (N4).
    // A Killed that the host makes itself (cut in two, shot in the head): the same, and the victim's own PC also waits for its moment.
    // Whoever had the victim on their grapple (Catching): the hook goes to the limb that is nearest to it (damage-and-death.md, section 7). In that same
    // frame Holding finds the limb by its Rigidbody, says so, and by N4's rule the body is theirs.

// ---- Somebody joins

    // Bodies (host to them, before their first tags): for each body   Make(number, joined, figure, new Stance(), null, fresh: true), then Cut for each change. Nothing is drawn yet.
    // The host's speaker for them is new, so it tells them every piece with its bends, for certain (Tags). With that each piece is put in its place, and drawn.
