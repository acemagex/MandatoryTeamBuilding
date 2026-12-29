// DRAFT for N6, all of it passes (2026-12-24). Written against cbe5249 of claude/refactor-frame-1-3e24cb.
// Limp bodies over the network. Uses Refuses of AgendaTests.cs, Equal of PathTests.cs, Within, Anyhow and Told's way of listening of PackingTests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("limp")]
        static void Limps()
        {
            Test("names and pieces", LimpPieces);
            Test("how a limb is turned, in four bytes", LimpTurns);
            Test("a piece stays where it was in the whole", LimpPlaces);
            Test("its middle flies straight through a cut", LimpCut);
            Test("bends, late and with losses", LimpLoss);
            Test("it changes hands, and nothing gets lost", LimpHands);
            Test("calming down, and lying still", LimpCalm);
            Test("eight bodies in one packet", LimpPacket);
            Test("the messages about a body", LimpMessages);
            Test("a steered limb gets there", LimpSteer);
            Test("a swinging body, seen a moment later, and cut", LimpSwings);
            Test("it starts elsewhere, and nothing is flung", LimpStarts);
            Test("it doesn't sleep through what is still to come", LimpWakes);
            Test("late news and another delay move nothing at once", LimpLate);
            Test("too far away, or new: it is put there", LimpPut);
        }

        // About as large as a person. The numbers of the real one come from the figure.
        static Build Dummy()
        {
            var b = new Build(); Action<int, Vec, Vec> limb = (i, joint, middle) => { b.Joint[i] = joint; b.Middle[i] = middle; };
            limb(Limbs.Pelvis, new Vec(), new Vec(0, 0.05f, 0)); limb(Limbs.Chest, new Vec(0, 0.2f, 0), new Vec(0, 0.2f, -0.1f)); limb(Limbs.Head, new Vec(0, 0.45f, 0), new Vec(0, 0.12f, 0));
            limb(Limbs.LeftArm, new Vec(-0.2f, 0.38f, 0), new Vec(-0.14f, 0, 0)); limb(Limbs.LeftForearm, new Vec(-0.28f, 0, 0), new Vec(-0.17f, 0, 0)); limb(Limbs.RightArm, new Vec(0.2f, 0.38f, 0), new Vec(0.14f, 0, 0)); limb(Limbs.RightForearm, new Vec(0.28f, 0, 0), new Vec(0.17f, 0, 0));
            limb(Limbs.LeftThigh, new Vec(-0.1f, -0.05f, 0), new Vec(0, -0.2f, 0)); limb(Limbs.LeftShin, new Vec(0, -0.42f, 0), new Vec(0, -0.25f, 0.03f)); limb(Limbs.RightThigh, new Vec(0.1f, -0.05f, 0), new Vec(0, -0.2f, 0)); limb(Limbs.RightShin, new Vec(0, -0.42f, 0), new Vec(0, -0.25f, 0.03f));
            return b;
        }

        static Rot[] Folded(Random r) { return Enumerable.Range(0, Limbs.Count).Select(i => Rot.By(Within(r, 1), 1)).ToArray(); }
        static uint[] Four(Rot[] bends) { return bends.Select(Limbs.Pack).ToArray(); }

        static void LimpPieces()
        {
            for (var i = 0; i < Limbs.Count; i++) { var name = Limbs.Name(4095, i); Check(Limbs.Is(name) && Limbs.Body(name) == 4095 && Limbs.Limb(name) == i && (i == 0 || Limbs.Up[i] < i), "limb " + i); }
            Check(Limbs.Name(1, 0) != Limbs.Name(2, 0) && !Limbs.Is(0) && !Limbs.Is(Limbs.Name(1, 0) | 15) && !Limbs.Is(123456789012345), "names of other things");
            var r = new Random(1); var eight = new byte[8]; for (var i = 0; i < 100000; i++) { r.NextBytes(eight); Check(!Limbs.Is(BitConverter.ToUInt64(eight, 0)), "a part has the name of a limb"); }
            Func<int, int, string> with = (limb, cut) => { var all = Limbs.With(limb, Limbs.All & ~cut); return string.Join(" ", Enumerable.Range(0, Limbs.Count).Where(i => Limbs.Has(all, i)).Select(i => i.ToString()).ToArray()); };
            Check(with(4, 0) == "0 1 2 3 4 5 6 7 8 9 10", "whole: " + with(4, 0));
            var waist = 1 << Limbs.Chest; Check(with(0, waist) == "0 7 8 9 10" && with(6, waist) == "1 2 3 4 5 6", "cut at the waist: " + with(0, waist) + ", " + with(6, waist));
            var more = waist | 1 << Limbs.LeftForearm | 1 << Limbs.RightThigh; Check(with(4, more) == "4" && with(10, more) == "9 10" && with(1, more) == "1 2 3 5 6" && with(7, more) == "0 7 8", "and more");
            // Somebody loses a forearm and lives on. Two bodies: the forearm at once, and all but that when they die. Neither has the other's limbs.
            int arm = 1 << Limbs.LeftForearm, rest = Limbs.All & ~arm; Check(Limbs.With(Limbs.LeftForearm, Limbs.Joints(arm)) == arm && Limbs.With(0, Limbs.Joints(rest)) == rest, "a lost forearm");
            arm |= 1 << Limbs.LeftArm; rest = Limbs.All & ~arm; Check(Limbs.With(Limbs.LeftArm, Limbs.Joints(arm)) == arm && Limbs.With(Limbs.LeftForearm, Limbs.Joints(arm)) == arm && Limbs.With(0, Limbs.Joints(rest)) == rest && Limbs.Joints(Limbs.All) == (Limbs.All & ~1), "a lost arm");
            Check(Limbs.First(Limbs.With(6, Limbs.All & ~waist)) == Limbs.Chest && Limbs.First(0) == -1 && Limbs.HowMany(Limbs.All) == 11, "the uppermost");
        }

        static void LimpTurns()
        {
            var r = new Random(2); var worst = 0.0;
            for (var i = 0; i < 5000; i++) { var turn = Anyhow(r); worst = Math.Max(worst, turn.To(Limbs.Unpack(Limbs.Pack(turn))).Size()); }
            Check(worst < 0.0055, "off by " + worst); Equal(Sums.Straight.To(Limbs.Unpack(Limbs.Pack(Sums.Straight))).Size(), 0, 1e-6, "straight");
            for (var i = 0; i < 5000; i++) { var turn = Limbs.Unpack((uint)r.Next() * 2u + 1u); Equal(turn.X * turn.X + turn.Y * turn.Y + turn.Z * turn.Z + turn.W * turn.W, 1, 1e-6, "anything is a turn"); }
        }

        static void LimpPlaces()
        {
            var b = Dummy(); var r = new Random(3); Limp whole = new Limp(), piece = new Limp();
            for (var i = 0; i < 200; i++)
            {
                var bends = Folded(r); whole.Bend(b, Limbs.All, bends); var cut = r.Next(1, Limbs.Count); var limbs = Limbs.With(cut, Limbs.All & ~(1 << cut)); var first = Limbs.First(limbs);
                Check(first == cut, "limb " + cut + " leads what hangs on it"); piece.Bend(b, limbs, bends);
                for (var limb = first; limb < Limbs.Count; limb++) if (Limbs.Has(limbs, limb)) { Equal(whole.At[first].Add(whole.Turn[first].Of(piece.At[limb])).Minus(whole.At[limb]).Size(), 0, 1e-4, "limb " + limb + " of the piece from " + first); Equal((whole.Turn[first] * piece.Turn[limb]).To(whole.Turn[limb]).Size(), 0, 1e-4, "its turn"); }
                // The middles of the two pieces, by what they weigh, make the middle of the whole.
                var rest = Limbs.All & ~limbs; double m = Weighs(b, limbs), n = Weighs(b, rest); var one = whole.At[first].Add(whole.Turn[first].Of(piece.Middle(b, limbs)));
                Equal(one.Times(m).Add(whole.Middle(b, rest).Times(n)).Times(1 / (m + n)).Minus(whole.Middle(b, Limbs.All)).Size(), 0, 1e-4, "the middle");
            }
            Equal(Weighs(b, Limbs.All), 112, 1e-6, "kg");
        }

        static double Weighs(Build b, int limbs) { return Enumerable.Range(0, Limbs.Count).Where(i => Limbs.Has(limbs, i)).Sum(i => b.Mass[i]); }

        // A body drifts and turns, and loses its upper half. The path is about the middle of the whole, and then about that of the legs. What is seen of the pelvis must not jump.
        static void LimpCut()
        {
            var b = Dummy(); var bends = Folded(new Random(4)); var limp = new Limp(); limp.Bend(b, Limbs.All, bends); var legs = Limbs.With(0, Limbs.All & ~2); Vec all = limp.Middle(b, Limbs.All), low = limp.Middle(b, legs);
            Check(all.Minus(low).Size() > 0.1, "both middles are the same, so this tests nothing");
            var course = new Course(); var real = new Stance { Turn = Sums.Straight, Speed = new Vec(1, 0, 0), Spin = new Vec(0, 0.3f, 0), Middle = all, Coasts = true }; real.At = all; Stance state; var was = new Vec(); var worst = 0.0;
            for (var i = 1; i <= 100; i++)
            {
                real = real.Carried(0.04); real.Time = i * 0.04;
                if (i == 50) { real = real.Piece(real.Named, real.Turn, low); real.Shape = 1; }
                course.Add(real, real.Time);
                for (var step = 0; step < 2; step++)
                {
                    if (!course.At(real.Time - 0.1 + step * 0.02, real.Time, i >= 53 ? 1 : 0, out state)) continue;
                    var seen = state.Named.Add(course.Off); if (i > 10) worst = Math.Max(worst, seen.Minus(was).Size() / 0.02); was = seen; course.Fade(0.02);
                }
            }
            Check(worst < 1.3, "the pelvis goes " + worst + " m/s at 1");
        }

        static void LimpLoss()
        {
            var r = new Random(5); var sender = new Bending(); var sets = new Bends(); var late = new List<KeyValuePair<double, uint[]>>(); var said = 0; double worst = 0, slow = 0; var now = new uint[Limbs.Count];
            Func<int, double, Rot> real = (limb, t) => Rot.By(new Vec(0, 0, (float)(t < 6 ? 0.8 * Math.Sin(2.5 * t + limb) : t < 12 ? 0.8 * Math.Sin(15 + limb) + 0.2 * (t - 6) : 0.8 * Math.Sin(15 + limb) + 1.2)), 1);   // swinging, then slowly turning, then still
            for (var i = 0; i < 400; i++)
            {
                var t = i * 0.04; for (var limb = 0; limb < Limbs.Count; limb++) now[limb] = Limbs.Pack(real(limb, t));
                if (sender.Look(Limbs.All, now, t)) { sender.Tell(Limbs.All, now, t); said++; if (r.NextDouble() >= 0.05) late.Add(new KeyValuePair<double, uint[]>(t, (uint[])now.Clone())); }
                if (i == 325) said = 0;
                foreach (var set in late.Where(s => s.Key <= t - 0.05).ToArray()) { for (var limb = 1; limb < Limbs.Count; limb++) sets.Add(limb, set.Key, Limbs.Unpack(set.Value[limb])); late.Remove(set); }
                if (i < 10) continue;
                for (var limb = 1; limb < Limbs.Count; limb++) { var off = sets.At(limb, t - 0.1).To(real(limb, t - 0.1)).Size(); if (t < 6) worst = Math.Max(worst, off); else if (t > 6.5 && t < 12) slow = Math.Max(slow, off); if (t > 13) Check(off < 0.045, "still, and off by " + off); }
            }
            Check(worst < 0.25, "swinging: off by " + worst); Check(slow < 0.1, "turning slowly: off by " + slow); Check(said <= 2, "told " + said + " times in three seconds about what doesn't move");
        }

        // The next one's first word is often here before this PC lets go. It must not be thrown away then: a body that is held still doesn't say it again.
        static void LimpHands()
        {
            var sets = new Bends(); Func<double, Rot> turn = a => Rot.By(new Vec((float)a, 0, 0), 1); Func<double, double> at = t => Sums.Straight.To(sets.At(3, t)).X;
            sets.Add(3, 4, turn(0.9)); sets.Here(3, 9, turn(0.2), true); Equal(at(4), 0.2, 1e-6, "what the others said is over"); sets.Add(3, 10, turn(0.5)); sets.Here(3, 9.9, turn(0.1), false);
            Equal(at(9.9), 0.1, 1e-6, "as it was here"); Equal(at(9.96), 0.3, 1e-6, "on the way"); Equal(at(10), 0.5, 1e-6, "as they said"); Equal(at(20), 0.5, 1e-6, "and later");
            sets.Here(3, 10.2, turn(0.7), false); Equal(at(20), 0.5, 1e-6, "they have said how it is by now");
            sets.Again(3, 5); sets.Add(3, 5, turn(0.6)); Equal(at(5), 0.6, 1e-6, "their clock was put back"); Equal(at(4.9), 0.5, 1e-6, "and before that"); Equal(sets.Newest(3), 5, 1e-9, "the newest"); sets.Again(3, 12); sets.Add(3, 10, turn(0.5));
            for (var i = 1; i < 20; i++) sets.Add(3, 10 + i, turn(0.5)); sets.Before(3, 0, turn(0.7)); Equal(at(0), 0.5, 1e-6, "no room, and not needed");
            var course = new Course(); Stance state; course.Clear(); course.Add(new Stance { Time = 10, At = new Vec(2, 0, 0), Turn = Sums.Straight, By = 1 }, 10); Check(course.Before(new Stance { Time = 9.9, At = new Vec(1, 0, 0), Turn = Sums.Straight, Coasts = true }), "its own past");
            Check(course.At(9.9, 10, 0, out state), "known"); Equal(state.At.X, 1, 1e-6, "where it was here"); for (var i = 1; i <= 60; i++) { Check(course.At(9.9 + i * Step, 10, 0, out state), "known, later"); course.Fade(Step); }
            Equal(state.At.X, 2, 1e-6, "where they have it"); Equal(course.Off.Size(), 0, 1e-3, "and what was between has faded");
        }

        static void LimpCalm()
        {
            var c = new Calming(); var speed = new Vec(1, 0, 0); Action<double, double, bool> until = (from, to, held) => { for (var t = from; t < to; t += 0.04) c.Look(t, speed, speed.Size(), speed.Size() > 0 ? 0.3 : 0, held); };
            until(0, 4.9, false); Check(!c.Calm && !c.Rests, "too early"); until(4.9, 5.2, false); Check(c.Calm, "nothing has touched it for five seconds");
            speed = new Vec(0, 0.5f, 0); until(5.2, 9, false); Check(!c.Calm, "a knock"); until(9, 10.6, false); Check(c.Calm, "calm again");
            until(10.6, 11, true); Check(!c.Calm, "in somebody's hands"); speed = new Vec(); until(11, 14, true); Check(!c.Rests, "held still isn't at rest");
            until(14, 14.1, false); Check(!c.Rests, "just let go"); until(14.1, 14.4, false); Check(c.Rests, "it lies still");
            // It drifts at 5 m/s, and nothing touches it. The higher drag must not count as a touch: then it would go up and down, and the body would never stop.
            var free = new Calming(); double fast = 5, at = 0, calm = 0; for (; at < 20 && !free.Rests; at += 0.04) { free.Look(at, new Vec((float)fast, 0, 0), fast, 0, false); if (free.Calm) { if (calm == 0) calm = at; } else Check(calm == 0, "the drag went down again"); fast *= Math.Pow(1 - (free.Calm ? 1 : 0.1) * Step, 2); }
            Check(calm > 5 && calm < 5.1 && at > 9 && at < 11.5, "calm after " + calm + " s, at rest after " + at);
            c.Look(14.4, new Vec(), 0.05, 0, false); Check(!c.Rests, "a boot moves"); c.Again(); c.Look(20, new Vec(), 0, 0, false); Check(!c.Rests && !c.Calm, "another PC's until now");
        }

        // Eight bodies that all swing, and 300 parts. Everything they get told must fit, and nobody may be forgotten.
        static void LimpPacket()
        {
            var r = new Random(6); var s = new Speaker(); var known = new Known(); var before = new List<KeyValuePair<double, Brief>>(); var packet = new byte[Motion.Room]; var many = new int[8]; var bends = Enumerable.Range(0, 8).Select(i => new uint[Limbs.Count]).ToArray();
            var parts = Enumerable.Range(0, 300).Select(i => Thing5(r, 20, 3)).ToArray(); double now = 0; var got = new uint[Limbs.Count];
            for (var look = 0; look < 250; look++)
            {
                now += 0.04;
                for (var i = 0; i < parts.Length; i++) { parts[i] = parts[i].Carried(0.04); parts[i].Time = now; if (r.NextDouble() < 0.05) parts[i].Speed = Within(r, 3); s.Look((ulong)i + 1, parts[i], 1, 0, 1, false, 10); }
                for (var i = 0; i < 8; i++)
                {
                    for (var limb = 0; limb < Limbs.Count; limb++) bends[i][limb] = Limbs.Pack(Rot.By(new Vec((float)Math.Sin(3 * now + limb + i), 0, 0), 1));
                    s.Look(Limbs.Name(i + 1, 0), new Stance { Time = now, At = new Vec(i, 0, (float)now), Speed = new Vec(0, 0, 1), Turn = Sums.Straight, Spin = Within(r, 0.5) }, Limbs.All, 0, 1, false, 5, 0, bends[i]);
                }
                Tags sure; while ((sure = s.Certain(1, now, 0)) != null) foreach (var tag in Tags.From(sure.ToBytes()).Groups) known.Is(0, tag, before);
                var length = s.Fill(packet, 0, 1, now, 0); Check(length <= Motion.Room, length + " bytes");
                var one = new byte[length]; Array.Copy(packet, one, length); int records; Motion.Read(one, out records); var at = Motion.Header + one[8]; Check(one[9] <= 4, "bodies in one packet: " + one[9]);
                for (var i = 0; i < one[9]; i++)
                {
                    Tag tag; Check(known.Find(0, Motion.Number(one, at), out tag) && Limbs.Is(tag.Group), "a number that nobody knows"); Check(Motion.Bend(one, ref at, tag.Parts, got), "limbs");
                    var body = Limbs.Body(tag.Group) - 1; many[body]++; for (var limb = 1; limb < Limbs.Count; limb++) Check(got[limb] == bends[body][limb], "bent differently");
                }
                Check(at == records, "the groups begin at " + records + ", and not at " + at);
            }
            Check(many.Min() > 110 && many.Max() < 140, "told between " + many.Min() + " and " + many.Max() + " times in ten seconds");
        }

        static void LimpMessages()
        {
            var r = new Random(7); var bends = Four(Folded(r)); var s = new Speaker(); var name = Limbs.Name(3, Limbs.Chest); var limbs = Limbs.With(Limbs.Chest, Limbs.All & ~2); var now = new Stance { At = new Vec(1, 2, 3), Turn = Sums.Straight, Speed = new Vec(1, 0, 0) };
            s.Look(name, now, limbs, 0, 1, false, 0, 0, bends); var said = s.Certain(1, 0, 0); var bytes = said.ToBytes(); var tag = Tags.From(bytes).Groups[0];
            Check(bytes.Length == 14 + Tag.Size + 5 * 4, bytes.Length + " bytes"); Check(tag.Group == name && tag.Parts == limbs && tag.Flags == Tag.Bent && Enumerable.Range(2, 5).All(i => tag.Bends[i] == bends[i]), "a tag of a body");
            Equal(tag.Now.Stance(tag, 0, 0).Drag, Stance.PartDrag, 1e-6, "drag"); now.Time = 1; s.Look(name, now, limbs, 0, 1, false, 0, Tag.Calm, bends); var calm = Tags.From(s.Certain(1, 1, 0).ToBytes()).Groups[0];
            Check(calm.Number != tag.Number && calm.Flags == (Tag.Bent | Tag.Calm), "it calms down"); Equal(calm.Now.Stance(calm, 0, 0).Drag, Limbs.LateDrag, 1e-6, "drag, later");
            var arm = Limbs.Name(3, Limbs.LeftForearm); now.Time = 2; s.Look(arm, now, 1 << Limbs.LeftForearm, 0, 1, false, 0); var single = s.Certain(1, 2, 0); Check(single.ToBytes().Length == 14 + Tag.Size && Tags.From(single.ToBytes()).Groups[0].Flags == 0, "a single limb has nothing to bend");
            Action<Func<Tag, Tag>, string> refused = (change, what) => { var bad = change(tag); Refuses(() => Tags.From(new Tags { Groups = new[] { bad } }.ToBytes()), what); };
            refused(t => { t.Group = 77; return t; }, "bends of a part"); refused(t => { t.Group = Limbs.Name(3, 0); return t; }, "another limb leads it"); refused(t => { t.Parts = 0; return t; }, "no limbs"); refused(t => { t.Parts |= 1 << 11; return t; }, "a twelfth limb");
            var packet = new byte[Motion.Header + 23]; Motion.Begin(packet, new Motion.Head()); var end = Motion.Bend(packet, Motion.Header, 5, limbs, bends); int records; Motion.Read(packet, out records); Check(end == packet.Length && records == end, "bends in a packet");
            var got = new uint[Limbs.Count]; var at = Motion.Header; Check(!Motion.Bend(packet, ref at, Limbs.All, got) && at == end, "of another piece: left out, and what is behind it can still be read");
            packet[Motion.Header + 2] = 6; Refuses(() => { int x; Motion.Read(packet, out x); }, "longer than the packet"); packet[Motion.Header + 2] = 11; Refuses(() => { int x; Motion.Read(packet, out x); }, "too many limbs");
        }

        // It starts elsewhere, and is hit on the way.
        static void LimpSteer()
        {
            Vec at = new Vec(0.2f, 0, 0), speed, spin; var turn = Rot.By(new Vec(0, 0.5f, 0), 1); Func<int, Vec> place = i => new Vec(0, 0, i * 0.04f); Func<int, Rot> turned = i => Rot.By(new Vec(0, 0, 0.02f * i), 1);
            for (var i = 0; i < 60; i++) { if (i == 10) at.Y += 0.1f; Limp.Steer(place(i), turned(i), place(i + 1), turned(i + 1), at, turn, out speed, out spin); at = at.Add(speed.Times(Step)); turn = Rot.By(spin, Step) * turn; }
            Equal(at.Minus(place(60)).Size(), 0, 1e-3, "place"); Equal(turn.To(turned(60)).Size(), 0, 5e-3, "turn");
            Equal(Limp.Blown(new Vec(1, 0, 0), new Vec(), 4, 4).Minus(new Vec(3, 0, 0)).Size(), 0, 1e-6, "a blast, a metre away"); Equal(Limp.Blown(new Vec(0, 5, 0), new Vec(), 4, 4).Size(), 0, 1e-9, "too far away"); Equal(Limp.Blown(new Vec(), new Vec(), 4, 4).Size(), 4, 1e-6, "right on it");
        }

        // ---- LimpFollower. Physics here is only: each limb goes with the speed it is given

        static LimpFollower.Limb[] Lying(Build b, Vec root, Rot turn, Rot[] bends, int which = Limbs.All)
        {
            var limp = new Limp(); limp.Bend(b, which, bends);
            return Enumerable.Range(0, Limbs.Count).Select(i => Limbs.Has(which, i) ? new LimpFollower.Limb { At = root.Add(turn.Of(limp.At[i])), Turn = (turn * limp.Turn[i]).Unit() } : new LimpFollower.Limb()).ToArray();
        }

        static void LimpMoves(Build b, LimpFollower f, LimpFollower.Limb[] limbs, int which, Follower.What what)
        {
            for (var i = 0; i < Limbs.Count; i++)
            {
                if (!Limbs.Has(which, i)) continue;
                var limb = limbs[i]; var given = f.Given[i];
                if (what == Follower.What.Rest) { limb.Speed = limb.Spin = new Vec(); limbs[i] = limb; continue; }
                if (what == Follower.What.Put) { limb.At = given.At; limb.Turn = given.Turn; }
                var middle = limb.At.Add(limb.Turn.Of(b.Middle[i])).Add(given.Speed.Times(Step)); limb.Turn = (Rot.By(given.Spin, Step) * limb.Turn).Unit(); limb.At = middle.Minus(limb.Turn.Of(b.Middle[i]));
                limb.Speed = given.Speed; limb.Spin = given.Spin; limbs[i] = limb;
            }
        }

        static double Open(Build b, LimpFollower.Limb[] limbs, int which = Limbs.All) { return Enumerable.Range(1, Limbs.Count - 1).Where(i => Limbs.Has(which, i) && Limbs.Has(which, Limbs.Up[i])).Max(i => { var up = limbs[Limbs.Up[i]]; return up.At.Add(up.Turn.Of(b.Joint[i])).Minus(limbs[i].At).Size(); }); }

        // A body as it really flies: its middle goes straight at 5 m/s, it turns, and its limbs swing.
        sealed class Swinger
        {
            public readonly Build Build = Dummy(); readonly Limp mLimp = new Limp();
            public Rot[] Bends(double t) { return Enumerable.Range(0, Limbs.Count).Select(i => Rot.By(new Vec((float)(0.6 * Math.Sin(2 * t + i)), 0, 0), 1)).ToArray(); }
            public Rot Turn(double t) { return Rot.By(new Vec(0, 0.3f, 0), t); }
            public Vec Root(double t) { mLimp.Bend(Build, Limbs.All, Bends(t)); return new Vec((float)(5 * t), 0, 0).Minus(Turn(t).Of(mLimp.Middle(Build, Limbs.All))); }
            Vec Middle(double t, int limbs) { var root = Root(t); mLimp.Bend(Build, limbs, Bends(t)); return root.Add(Turn(t).Of(mLimp.Middle(Build, limbs))); }
            public Stance Told(double t, int limbs, int shape, int by) { return new Stance { Time = t, At = Middle(t, limbs), Speed = Middle(t + 0.01, limbs).Minus(Middle(t - 0.01, limbs)).Times(50), Turn = Turn(t), Spin = new Vec(0, 0.3f, 0), Shape = shape, By = (byte)by, Coasts = true }; }
        }

        // Nobody says where the pelvis is: it comes out of the middle and the bends. Also when the middle is suddenly that of the legs only, and when another player has it.
        static void LimpSwings()
        {
            var s = new Swinger(); var bends = new Bends(); var joined = new List<int> { Limbs.All }; var f = new LimpFollower(s.Build, bends, joined, 0); var legs = Limbs.With(0, Limbs.All & ~2); var limbs = Lying(s.Build, s.Root(0), s.Turn(0), s.Bends(0)); var worst = 0.0;
            for (var i = 0; i < 200; i++)
            {
                var t = i * Step; var which = i >= 105 ? legs : Limbs.All;
                if (i % 2 == 0) { var now = s.Bends(t); for (var limb = 1; limb < Limbs.Count; limb++) bends.Add(limb, t, Limbs.Unpack(Limbs.Pack(now[limb]))); f.Bent(); f.Course.Add(s.Told(t, i >= 100 ? legs : Limbs.All, i >= 100 ? 1 : 0, i >= 150 ? 2 : 0), t); }
                if (i == 105) joined.Add(Limbs.All & ~2);
                if (i < 5) continue;
                var what = f.Step(which, limbs, t - 0.1, t, t, false); Check(what == Follower.What.Steer, "step " + i + ": " + what); if (i == 5) Equal(f.Given[0].Speed.X, 5, 0.6, "it doesn't stop to begin with");
                LimpMoves(s.Build, f, limbs, which, what); var real = Lying(s.Build, s.Root(t - 0.1 + Step), s.Turn(t - 0.1 + Step), s.Bends(t - 0.1 + Step));
                for (var limb = 0; limb < Limbs.Count; limb++) if (Limbs.Has(which, limb)) worst = Math.Max(worst, limbs[limb].At.Minus(real[limb].At).Size());
            }
            Check(worst < 0.02, "a limb was " + worst + " m from where it really was"); Check(f.Puts == 0 && f.Ghosts == 0, "put, or stuck");
        }

        static LimpFollower Still(Build b, Bends bends) { var f = new LimpFollower(b, bends, new List<int> { Limbs.All }, 0); var limp = new Limp(); limp.Bend(b, Limbs.All, AllStraight()); for (var i = 1; i < Limbs.Count; i++) bends.Add(i, -1, Sums.Straight); f.Course.Add(new Stance { Time = -1, At = limp.Middle(b, Limbs.All), Turn = Sums.Straight }, -1); return f; }
        static Rot[] AllStraight() { return Enumerable.Repeat(Sums.Straight, Limbs.Count).ToArray(); }

        // On the PC of the one who died, the body has swung by itself for a round trip. It lies 30 cm off, with an arm 1 rad off.
        static void LimpStarts()
        {
            var b = Dummy(); var bends = new Bends(); var f = Still(b, bends); var other = AllStraight(); other[Limbs.LeftArm] = Rot.By(new Vec(0, 0, 1), 1); var limbs = Lying(b, new Vec(0.3f, 0, 0), Sums.Straight, other); double spin = 0, speed = 0, open = 0; var what = Follower.What.Free;
            for (var i = 0; i < 150 && what != Follower.What.Rest; i++) { what = f.Step(Limbs.All, limbs, i * Step, 1e9, i * Step, false); LimpMoves(b, f, limbs, Limbs.All, what); spin = Math.Max(spin, limbs.Max(l => l.Spin.Size())); speed = Math.Max(speed, limbs.Max(l => l.Speed.Size())); open = Math.Max(open, Open(b, limbs)); }
            Check(spin < 10.1 && speed < 8, "flung: " + spin + " rad/s, " + speed + " m/s"); Check(open < 0.003, "a joint was open by " + open); Check(what == Follower.What.Rest, "it never lay still");
            Equal(limbs[0].At.Size(), 0, 0.004, "place"); Equal(limbs[Limbs.LeftArm].Turn.To(Sums.Straight).Size(), 0, 0.007, "the arm");
            // Seconds later something pushes it aside, and nobody says a word, as it lies still where it belongs.
            for (var i = 0; i < Limbs.Count; i++) limbs[i].At.Y += 0.3f;
            for (var i = 0; i < 100; i++) { what = f.Step(Limbs.All, limbs, 5 + i * Step, 1e9, 5 + i * Step, false); LimpMoves(b, f, limbs, Limbs.All, what); }
            Check(what == Follower.What.Rest, "it doesn't lie still again"); Equal(limbs[0].At.Size(), 0, 0.004, "back in its place");
        }

        // What comes in is for a little later than what is shown. Whoever sleeps until then mustn't miss it.
        static void LimpWakes()
        {
            var b = Dummy(); var bends = new Bends(); var f = Still(b, bends); var limbs = Lying(b, new Vec(), Sums.Straight, AllStraight()); var now = 0.0; var asleep = false;
            Action<int> run = steps => { for (; steps > 0; steps--) { now += Step; if (asleep) continue; var what = f.Step(Limbs.All, limbs, now - 0.2, now, now, false); LimpMoves(b, f, limbs, Limbs.All, what); asleep = what == Follower.What.Rest; } };
            run(20); Check(asleep, "it sleeps"); bends.Add(Limbs.LeftForearm, now, Rot.By(new Vec(0, 0, 0.1f), 1)); f.Bent(); asleep = false; run(60); Check(asleep, "it sleeps again"); Equal(Sums.Straight.To(limbs[Limbs.LeftForearm].Turn).Z, 0.1, 0.005, "the last bend");
            // The forearm has moved, so the middle that is told moves with it, by its own weight. Then a knock: three packets, and a second of silence.
            var limp = new Limp(); var bent = AllStraight(); bent[Limbs.LeftForearm] = Rot.By(new Vec(0, 0, 0.1f), 1); limp.Bend(b, Limbs.All, bent); var middle = limbs[0].At.Add(limp.Middle(b, Limbs.All)); var from = now; var was = limbs[0].At.X;
            for (var i = 0; i < 3; i++) { f.Course.Add(new Stance { Time = now, At = middle.Add(new Vec((float)(now - from), 0, 0)), Turn = Sums.Straight, Speed = new Vec(1, 0, 0), Coasts = true }, now - 0.04); asleep = false; run(2); }
            run(30); Equal(limbs[0].At.X - was, now - 0.2 + Step - from, 0.01, "how far it has gone since the knock");
        }

        // The upper half of a body that was cut, turned and bent, so that the order of turning shows. Whatever changes in what is known, every limb is at first where it was.
        static void LimpLate()
        {
            var b = Dummy(); var bends = new Bends(); var joined = Limbs.All & ~(1 << Limbs.Chest); var upper = Limbs.With(Limbs.Chest, joined); var f = new LimpFollower(b, bends, new List<int> { joined }, Limbs.Chest);
            var lies = AllStraight(); lies[Limbs.LeftArm] = Rot.By(new Vec(0.8f, 0, 0), 1); lies[Limbs.LeftForearm] = Rot.By(new Vec(0, 0.3f, 0), 1); for (var i = 1; i < Limbs.Count; i++) bends.Add(i, -1, lies[i]);
            var turn = Rot.By(new Vec(0, 0.7f, 0), 1); f.Course.Add(new Stance { Time = -1, At = new Vec(1, 2, 3), Turn = turn }, -1);
            var other = (Rot[])lies.Clone(); other[Limbs.LeftArm] = Rot.By(new Vec(0, 0, 1), 1) * lies[Limbs.LeftArm]; other[Limbs.LeftForearm] = Rot.By(new Vec(-0.4f, 0, 0), 1) * lies[Limbs.LeftForearm];
            var limbs = Lying(b, new Vec(1.2f, 2, 3), Rot.By(new Vec(0.5f, 0, 0), 1) * turn, other, upper); double now = 0, later = 0; var what = Follower.What.Free;
            Action<string> step = name => { what = f.Step(upper, limbs, now - later, 1e9, now, false); if (name != null) Check(f.Missing < 0.001, name + ": it was moved by " + f.Missing); LimpMoves(b, f, limbs, upper, what); now += Step; };
            step("at the start"); for (var i = 0; i < 4; i++) step(null);
            lies[Limbs.LeftArm] = Rot.By(new Vec(0, 0, 0.5f), 1) * lies[Limbs.LeftArm]; bends.Add(Limbs.LeftArm, now - 0.03, lies[Limbs.LeftArm]); f.Bent(); step("news about a moment that has been shown");
            for (var i = 0; i < 20; i++) step(null);
            later = now - 0.03; step("somebody with a longer delay");   // the arm is halfway there again
            for (var i = 0; i < 150 && what != Follower.What.Rest; i++) step(null);
            Check(what == Follower.What.Rest, "it never lay still"); Check(Open(b, limbs, upper) < 0.003, "a joint is open"); var limp = new Limp(); limp.Bend(b, upper, lies);
            Equal(limbs[Limbs.Chest].At.Minus(new Vec(1, 2, 3).Minus(turn.Of(limp.Middle(b, upper)))).Size(), 0, 0.004, "place"); Equal(limbs[Limbs.LeftArm].Turn.To((turn * lies[Limbs.LeftArm]).Unit()).Size(), 0, 0.0105, "the arm");
        }

        static void LimpPut()
        {
            var b = Dummy(); var bends = new Bends(); var f = Still(b, bends); var limbs = Lying(b, new Vec(8, 0, 0), Sums.Straight, AllStraight()); var what = f.Step(Limbs.All, limbs, 0, 1e9, 0, false); Check(what == Follower.What.Put, "eight metres away: " + what); LimpMoves(b, f, limbs, Limbs.All, what); Check(limbs.Max(l => l.Speed.Size()) < 0.01 && Open(b, limbs) < 0.001, "it lies there"); Equal(limbs[0].At.Size(), 0, 0.001, "where");
            f = Still(b, new Bends()); f.Fresh = true; limbs = Lying(b, new Vec(1, 0, 0), Sums.Straight, AllStraight()); what = f.Step(Limbs.All, limbs, 0, 1e9, 0, false); Check(what == Follower.What.Put && !f.Fresh, "for somebody who joins: " + what); LimpMoves(b, f, limbs, Limbs.All, what); Equal(limbs[0].At.Size(), 0, 0.001, "where"); what = f.Step(Limbs.All, limbs, Step, 1e9, Step, false); Check(what == Follower.What.Rest, "and then it lies still: " + what);
        }
    }
}
