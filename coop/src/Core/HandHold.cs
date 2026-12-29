// One player holds another by hand, with Z or X: what is said of it, and how the two pull at each other. Grasping.cs has the game's hands. No game code here.
//
// Each PC moves only its own player, so each works the pull out for itself and takes half of it. If the two results differ, what is left over moves both of them for ever. So both reckon with the same
// four things: where the two pairs of eyes are and which way they look, as every PC gets them, and two points that the holder says once. Nothing here goes by how a body is drawn: that differs.
using System;
using System.IO;

namespace ShipCoop
{
    // From the holder to all: at the start, when a hand joins in or lets go, and again every two seconds, for whoever comes in later.
    public sealed class HandHold
    {
        public const byte Left = 1, Right = 2, NoBone = 255;
        public const float Far = 4;    // metres: no spot is further from anybody's eyes

        public int Visit;
        public byte Victim, Hands;     // Hands: which of the holder's. None: they let go, and the rest means nothing
        public byte Bone = NoBone;     // where they hold them, so that the others see the hand there. NoBone: only Spot says it, as that suit doesn't bend on the holder's PC
        public Vec At;                 // the place on the suit, as that bone sees it (UnderAim.Place)
        public Vec Spot, Wanted;       // the same place as the eyes of the one held see it, and where the hand wants it, as the holder's eyes see that

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Visit); w.Write(Victim); w.Write(Hands); w.Write(Bone); At.Write(w); Spot.Write(w); Wanted.Write(w); });
        public static HandHold From(byte[] body)
        {
            var h = Wire.Parse(body, r => new HandHold { Visit = r.ReadInt32(), Victim = r.ReadByte(), Hands = r.ReadByte(), Bone = r.ReadByte(), At = Vec.Read(r), Spot = Vec.Read(r), Wanted = Vec.Read(r) });
            if (h.Victim >= Session.MaxPlayers || h.Hands > (Left | Right) || (h.Bone >= Bones.All && h.Bone != NoBone) || !HitRules.Near(h.At) || h.Spot.Size() > Far || h.Wanted.Size() > Far) throw new InvalidDataException("Bad hold");
            return h;
        }
    }

    // Where somebody is right now, as this PC has it: their eyes, which way they look, and how fast they go.
    public struct Afloat
    {
        public Vec Eyes, Speed; public Rot Look;
        public Vec Sees(Vec at) => Eyes.Add(Look.Of(at));            // from what they see to the world
        public Vec AsSeen(Vec place) => Look.Back.Of(place.Minus(Eyes));
        // Somebody is shown as they were a moment ago. A line may pull at that, a hand can't: at 5 m/s they are a metre behind after 0.2 s, and the two would brake each other.
        public Afloat By(double late) => new Afloat { Eyes = Eyes.Add(Speed.Times(Math.Max(0, Math.Min(HandPull.Late, late)))), Speed = Speed, Look = Look };
    }

    public static class HandPull
    {
        public const double Late = 0.4;    // seconds that somebody is carried on by their speed, at most

        // How far the spot is from where the hand wants it.
        public static Vec Off(Afloat holder, Vec wanted, Afloat held, Vec spot) => holder.Sees(wanted).Minus(held.Sees(spot));

        // What the held one feels of it, in m/s2, and the holder the other way round. Whoever thrusts takes the other one along, but each hears of the other's new speed late, and that brakes both a little: with a delay of
        // 0.1 s they reach 4 m/s where 6 would be right, and with 0.3 s 2.4. Drifting costs nothing (test\HandHoldTests.cs). off: as above. apart: how fast the holder goes, less how fast the held one does. holds: how many hold on between these two, as
        // both may hold the other: they share, or two arms would be twice as stiff. A spring that doesn't swing, with some play, so that small differences between the PCs pull at nobody.
        public static Vec On(Vec off, Vec apart, int holds)
        {
            var far = off.Size(); double play = Dials.Hands.Play / 100, stiff = Dials.Hands.Stiff;
            var pull = far > play ? off.Times((far - play) / far * stiff) : new Vec();
            return pull.Add(apart.Times(2 * Math.Sqrt(stiff))).Times(0.5 / Math.Max(1, holds)).AtMost(Dials.Hands.Pull);
        }

        // Where the hand wants the spot: where the game rests a hand that holds something, but never nearer than an arm, or the two would bump into each other.
        public static Vec Wanted(Vec rest)
        {
            var far = rest.Size(); if (far < 0.05) return new Vec(0, -0.2f, Dials.Hands.Arm);
            return far < Dials.Hands.Arm ? rest.Times(Dials.Hands.Arm / far) : rest.AtMost(HandHold.Far / 2);
        }

        // Whether the hand goes for the player, and not for the part that the game has found. far: metres from the eyes. aside: from the middle of the view, as the game reckons it.
        public static bool Nearer(bool any, double partFar, double partAside, double far, double aside) => !any || partAside > aside + 0.002 || (partAside > aside - 0.002 && partFar > far - 0.02);
    }

    // How fast somebody goes off who was pushed or thrown by hand. The game pushes for a quarter of a second after its hand has let go, step by step, and throws in one. They hear of it once, when it is over.
    public sealed class HandShove
    {
        public const double Waits = 0.15, Longest = 0.6;   // seconds for the first push to come, and for all of it
        const double Least = 0.02;         // m/s in one step: less than this is no push
        double mFor, mQuiet; bool mAny;

        public Vec Speed { get; private set; }
        public bool Any => Speed.Size() >= 0.3;            // what is slower than this nobody would notice

        // gained: in this step of the physics. True: it is over.
        public bool Step(Vec gained, double seconds)
        {
            mFor += seconds; if (gained.Size() >= Least) { Speed = Speed.Add(gained); mAny = true; mQuiet = 0; } else mQuiet += seconds;
            return mFor >= Longest || mQuiet >= (mAny ? 0.05 : Waits);
        }
    }
}
