// Offline tests of cries of pain and of the screen of somebody who is dying: when what is uttered, by whom it is heard, what the bank of cries is made of, and how the look grows and ends.
// That the game's sound engine plays them is proved by BankTest.cs, with the installed game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("cries")]
        static void CriesGroup()
        {
            Test("a lost limb screams, and nothing weaker cuts in", CryTests.Limb);
            Test("a hole cries, then groans, and stops groaning some time after it is closed", CryTests.Hole);
            Test("each kind of hurt has a cry of its own, and small ones none", CryTests.Causes);
            Test("over the radio at most every 4 s, but for wounds and deaths", CryTests.Radio);
            Test("towards the end the groans are weaker and rarer", CryTests.Weaker);
            Test("without air they choke, and with air again it ends at once", CryTests.Chokes);
            Test("a death ends it at once, once, and a sudden one in the middle of a cry", CryTests.Death);
            Test("a deadly cut of the splitsaw screams once, for about a second", CryTests.Sawed);
            Test("the filter of the radio has the settings that the sound engine reads", CryTests.Filter);
            Test("the game's own cry gives way to a scream only", CryTests.Theirs);
            Test("the next life begins in silence", CryTests.NextLife);
            Test("the game's list and banks are read, and nothing is taken for another voice", CryTests.Takes);
            Test("a voice that lacks something is refused", CryTests.Lacks);
            Test("a recording that is never to be used isn't", CryTests.Never);
            Test("a scream has the recordings that were chosen, of any kind, and without any the long ones of a burn", CryTests.Screams);
            Test("one hit is one cry of several in a recording, and only a fire has them all", CryTests.Single);
            Test("the table of single cries is in order", CryTests.Table);
            Test("an event for a single cry plays it, goes to its beginning and ends it", CryTests.Stretch);
            Test("no recording comes twice in a row, also when it is both a scream and a burn", CryTests.TwiceInARow);
            Test("a recording under two numbers counts once, and one of them is enough to rule it out", CryTests.Doubles);
            Test("the bank of cries points at the game's recordings and has none itself", CryTests.Bank);
            Test("the dying screen is there at once, grows, and is gone in the frame in which they are saved", CryTests.Look);
            Test("from no air to bleeding it changes over, and never stops in between", CryTests.Turns);
            Test("the heart gets slower and weaker, and never beats faster than 1.5 times a second", CryTests.Heart);
            Test("the time that is left is never said too short", CryTests.Clock);
            Test("the middle of the view stays clear, and the trace ends where it begins", CryTests.Paint);
        }
    }

    static class CryTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static readonly Dying Well = Dying.Well;
        static Dying Of(DyingOf of, float near, float breathless = 0) => new Dying { Of = of, Near = near, Left = 10, Breathless = breathless };

        // Frame by frame, as the game has them: what was uttered, and when.
        static List<KeyValuePair<double, Utterance>> Run(Throat t, double from, double seconds, Func<double, Dying> how, bool limb = false, bool hole = false, bool breathes = true)
        {
            var all = new List<KeyValuePair<double, Utterance>>();
            for (var now = from; now < from + seconds; now += 0.02) { var said = t.Step(now, 0.02f, how(now), limb, hole, breathes); if (said.Any) all.Add(new KeyValuePair<double, Utterance>(now, said)); }
            return all;
        }
        static string Said(List<KeyValuePair<double, Utterance>> all) => string.Join(", ", all.Select(a => a.Key.ToString("F1") + " " + a.Value.What + (a.Value.Radio ? "" : " (own)")));

        public static void Limb()
        {
            var t = new Throat(1); var cry = t.Wounded(100, true); Check(cry.What == Uttered.Scream && cry.Own && cry.Radio && cry.Loud == 1, "a limb: " + cry.What); t.Lasts(100, 3.5);
            Check(!t.Wounded(101, false).Any, "a hole cut off the scream"); Check(!t.Hurt(101, HurtCause.Impact, 0.5f, false).Any, "a blow cut off the scream");
            var after = Run(t, 100, 20, n => Of(DyingOf.Blood, (float)(n - 100) / 40), limb: true);
            Check(after.Count >= 2 && after[0].Key > 104 && after[0].Key < 108 && after[0].Value.What == Uttered.Groan, "after the scream: " + Said(after));
            Check(t.Wounded(121, true).What == Uttered.Scream, "the second limb");
        }

        public static void Hole()
        {
            var t = new Throat(2); Check(t.Wounded(10, false).What == Uttered.Burnt, "a hole"); t.Lasts(10, 1);
            var open = Run(t, 10, 60, n => Well, hole: true); Check(open.Count > 5 && open.Any(o => o.Value.What == Uttered.Moan) && t.Pain > 0.3f, "while it is open: " + Said(open));
            Run(t, 70, 12, n => Well); var closed = Run(t, 82, 60, n => Well); Check(closed.Count == 0 && t.Pain == 0, "12 s after it was closed: " + Said(closed));
            t = new Throat(2); t.Wounded(0, true); Run(t, 0, 60, n => Well, limb: true); var bleeds = t.Pain; var treated = Run(t, 60, 60, n => Well, hole: true);
            Check(bleeds > 0.55f && t.Pain < 0.4f && t.Pain > 0.3f && treated.Last().Value.What == Uttered.Moan, "a stump that bleeds: " + bleeds + ", and after a med kit: " + t.Pain + ", " + Said(treated));
        }

        public static void Causes()
        {
            var cries = new[] { HurtCause.Fire, HurtCause.Current, HurtCause.Cold, HurtCause.Impact, HurtCause.Crushed }.Select(c => new Throat(3).Hurt(50, c, 0.3f, false)).ToArray();
            Check(cries.Select(c => c.What).Distinct().Count() == cries.Length && cries.All(c => Utter.Heard(c.What)), string.Join(", ", cries.Select(c => c.What)));
            Check(cries.All(c => c.Radio && !c.Own), "the game cries itself for these");
            foreach (HurtCause cause in Enum.GetValues(typeof(HurtCause))) Check(!new Throat(3).Hurt(50, cause, 0.05f, false).Any, "a small " + cause);
            Check(new Throat(3).Hurt(50, HurtCause.Impact, 0.1f, false).Loud < new Throat(3).Hurt(50, HurtCause.Impact, 0.4f, false).Loud, "a harder blow is louder");
        }

        public static void Radio()
        {
            var t = new Throat(4); var sent = new List<double>();
            for (var now = 0.0; now < 60; now += 0.5) if (t.Hurt(now, HurtCause.Fire, 0.1f, false).Radio) sent.Add(now);
            Check(sent.Count > 5 && sent.Zip(sent.Skip(1), (a, b) => b - a).All(d => d >= 4), string.Join(" ", sent));
            t = new Throat(4); t.Hurt(0, HurtCause.Fire, 0.1f, false); Check(t.Wounded(2, true).Radio, "a wound waits for nothing");
            t = new Throat(4); var all = Run(t, 0, 200, n => Of(DyingOf.Blood, 0.1f), limb: true).Where(a => a.Value.Radio).Select(a => a.Key).ToArray();
            Check(all.Length > 10 && all.Zip(all.Skip(1), (a, b) => b - a).All(d => d >= 4), "groans: " + string.Join(" ", all.Select(a => a.ToString("F1"))));
        }

        public static void Weaker()
        {
            var early = Run(new Throat(5), 0, 300, n => Of(DyingOf.Blood, 0.1f), limb: true); var late = Run(new Throat(5), 0, 300, n => Of(DyingOf.Blood, 0.95f), limb: true);
            Check(early.All(e => e.Value.What == Uttered.Groan) && late.All(e => e.Value.What == Uttered.Faint), "early " + early[0].Value.What + ", late " + late[0].Value.What);
            Check(late.Count < early.Count && late.Max(e => e.Value.Loud) < 0.6f * early.Min(e => e.Value.Loud), late.Count + " after " + early.Count);
        }

        public static void Chokes()
        {
            var t = new Throat(6); var none = Run(t, 0, 20, n => Of(DyingOf.Air, 0.3f, 1));
            Check(none.Count >= 3 && none.All(n => n.Value.What == Uttered.Choke && n.Value.Radio && !n.Value.Own), "the game breathes itself: " + Said(none));
            t = new Throat(6); var free = Run(t, 0, 20, n => Of(DyingOf.Nothing, 0, 1), hole: true, breathes: false); Check(free.Count >= 3 && free.All(n => n.Value.What == Uttered.Choke && n.Value.Own), "in Free Play it doesn't: " + Said(free));
            var last = free.Last().Key; var air = t.Step(last + 1, 0.02f, Well, false, false, false); Check(air.What == Uttered.Quiet && air.Radio && air.Own, "air again: " + air.What);
            Check(!t.Step(last + 1.02, 0.02f, Well, false, false, false).Any, "said twice");
        }

        public static void Death()
        {
            var dead = Of(DyingOf.Blood, 1); dead.Dead = true;
            var t = new Throat(7); t.Wounded(0, true); var end = t.Step(1, 0.02f, dead, true, false, true); Check(end.What == Uttered.Gone && end.Own && end.Radio, "bled out: " + end.What);
            Check(Run(t, 1.02, 30, n => dead, limb: true).Count == 0 && !t.Wounded(5, true).Any && !t.Hurt(5, HurtCause.Fire, 1, false).Any, "the dead are silent");
            t = new Throat(7); Check(!t.Hurt(3, HurtCause.Impact, 9, true).Any, "the deadly blow itself"); end = t.Step(3.02, 0.02f, dead, false, false, true); Check(end.What == Uttered.Cut, "by a blow: " + end.What);
            foreach (var by in new[] { HurtCause.Splitsaw, HurtCause.StingerHead, HurtCause.Furnace, HurtCause.Processor, HurtCause.LimbOff, HurtCause.Stinger, HurtCause.NoAir, HurtCause.Helmet, HurtCause.Radiation, HurtCause.Bounds })
            {
                t = new Throat(7); Check(!t.Hurt(3, by, 9, true).Any || by == HurtCause.Splitsaw, by + " itself"); end = t.Step(3.02, 0.02f, dead, false, false, true); Check(end.What == (by is HurtCause.Splitsaw or HurtCause.StingerHead or HurtCause.Furnace or HurtCause.Processor ? Uttered.Cut : Uttered.Gone), by + ": " + end.What);
            }
        }

        public static void Sawed()
        {
            var dead = Of(DyingOf.Health, 1); dead.Dead = true;
            var t = new Throat(7); var cry = t.Hurt(3, HurtCause.Splitsaw, 9, true); Check(cry.What == Uttered.Scream && cry.Radio && !cry.Own && cry.Loud == 1, "at the cut: " + cry.What);
            Check(!t.Hurt(3.02, HurtCause.Splitsaw, 9, true).Any, "the second beam screams as well"); Check(t.Step(3.03, 0.02f, dead, false, false, true).What == Uttered.Cut, "the line isn't cut");
            Check(!t.Hurt(4, HurtCause.Splitsaw, 9, true).Any && !t.Wounded(9, true).Any, "the dead scream");
            t = new Throat(7); t.Wounded(3, true); Check(!t.Hurt(3.02, HurtCause.Splitsaw, 9, true).Any, "an arm and the trunk in one cut are two screams"); Check(t.Step(3.04, 0.02f, dead, true, false, true).What == Uttered.Cut, "nor is it cut then");
            t = new Throat(7); t.Wounded(3, true); Check(t.Hurt(6, HurtCause.Splitsaw, 9, true).What == Uttered.Scream, "a cut some seconds after the arm");
            Check(Utter.CutAt(10.05, true, 10, 13, 1) == 11 && Utter.CutAt(12, true, 10, 13, 1) == 12 && Utter.CutAt(10.05, false, 10, 13, 1) == 10.05, "when their line goes dead");
            Check(Utter.CutAt(10.05, true, 10, 10.8, 1) < 10.75 && Utter.CutAt(10.05, true, 10, 10.8, 1) > 10.6 && Utter.CutAt(10.05, true, 10, 11.5, 3) < 11.45 && Utter.CutAt(10.05, true, 10, 10.12, 1) == 10.05, "a short scream has faded out before the line goes dead");
        }

        // The sizes are those of the game's own (read in its banks): with another one the sound engine would read past the end.
        public static void Filter()
        {
            Check(RadioFilter.Many == 4 && RadioFilter.Effects(RadioFilter.Clear).Length == 0, "without a filter there is one");
            for (var strong = 1; strong < RadioFilter.Many; strong++)
            {
                var all = RadioFilter.Effects(strong); Check(all.Length > 0 && all.Length <= 4, strong + " has " + all.Length + " effects");
                foreach (var e in all) Check(e.Settings.Length == (e.Kind == 0x00690003 ? 56 : e.Kind == 0x006C0003 ? 22 : e.Kind == 0x007E0003 ? 126 : -1), e.Name + " has " + e.Settings.Length + " bytes");
            }
            var names = Enumerable.Range(0, RadioFilter.Many).SelectMany(RadioFilter.Effects).Select(e => e.Name).ToArray(); Check(names.Distinct().Count() == names.Length, "two effects have one name");
            var bank = SoundBank.Make(VoiceTakes.Bank, new KeyValuePair<string, Wave>[0], new VoiceTakes(All()).Voices()); var at = 0; while (Encoding.ASCII.GetString(bank, at, 4) != "HIRC") at += 8 + BitConverter.ToInt32(bank, at + 4);
            var effects = 0; var ids = new HashSet<uint>(); at += 12;
            for (var left = BitConverter.ToInt32(bank, at - 4); left > 0; left--) { if (bank[at] == 16) effects++; Check(ids.Add(BitConverter.ToUInt32(bank, at + 5)), "a number comes twice"); at += 5 + BitConverter.ToInt32(bank, at + 1); }
            Check(at == bank.Length && effects == names.Length, "the bank has " + effects + " effects instead of " + names.Length + ", each once for all cries");
        }

        public static void Theirs()
        {
            var t = new Throat(8); Check(t.Yields(0), "nothing of ours is heard"); t = new Throat(8); t.Wounded(0, false); Check(!t.Yields(0.02), "the grunt at the wound"); Check(t.Yields(20), "much later");
            t = new Throat(8); var groan = Run(t, 0, 6, n => Of(DyingOf.Blood, 0.1f), limb: true).Last(); Check(t.Yields(groan.Key + 0.1), "a groan gives way"); Check(Run(t, groan.Key + 0.12, 1.5, n => Of(DyingOf.Blood, 0.1f), limb: true).Count == 0, "and waits until the game's is over");
            t = new Throat(8); t.Hurt(0, HurtCause.Fire, 0.5f, false); Check(t.Yields(0.02), "only the others hear ours of a fire");
        }

        public static void NextLife()
        {
            var dead = Of(DyingOf.Blood, 1); dead.Dead = true; var t = new Throat(9); t.Wounded(0, true); t.Step(1, 0.02f, dead, true, false, true);
            Check(Run(t, 5, 30, n => Well).Count == 0 && t.Pain == 0, "there is pain left"); Check(t.Wounded(40, false).Any, "and they can cry again");
        }

        // ---- The recordings

        static byte[] Packed(int rate, uint samples)
        {
            var b = new MemoryStream(); var w = new BinaryWriter(b);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(200); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(66); w.Write((ushort)0xFFFF); w.Write((ushort)1); w.Write(rate); w.Write(new byte[0x10]); w.Write(samples); w.Write(new byte[66 - 0x1C]); w.Write(new byte[90]);
            return b.ToArray();
        }

        static byte[] ABank(params KeyValuePair<uint, byte[]>[] all)
        {
            var data = new MemoryStream(); var index = new MemoryStream(); var x = new BinaryWriter(index); foreach (var one in all) { x.Write(one.Key); x.Write((uint)data.Length); x.Write((uint)one.Value.Length); data.Write(one.Value, 0, one.Value.Length); }
            var file = new MemoryStream(); var f = new BinaryWriter(file); Action<string, byte[]> chunk = (name, body) => { f.Write(Encoding.ASCII.GetBytes(name)); f.Write(body.Length); f.Write(body); };
            chunk("BKHD", new byte[20]); chunk("DIDX", index.ToArray()); chunk("DATA", data.ToArray()); return file.ToArray();
        }

        static string Listed(uint id, string name) => "\t<File Id=\"" + id + "\" Language=\"SFX\">\r\n\t\t<ShortName>Player\\" + name + ".wav</ShortName>\r\n\t\t<Path>SFX\\" + name + "_DCB8F0FB.wem</Path>\r\n\t</File>\r\n";

        public static void Takes()
        {
            var list = "<Files>\r\n" + Listed(11, "sfx_player_voice02_grunt_gen_major_03") + Listed(12, "sfx_player_voice04_exertion_major_long_01") + Listed(13, "sfx_thruster_01") + Listed(14, "sfx_player_voice01_grunt_gen_major_01") + Listed(11, "sfx_player_voice02_grunt_gen_major_03") + "</Files>";
            var found = GameTakes.Named(new StringReader(list), new[] { "grunt_gen_major", "exertion_major_long" });
            Check(found.Count == 3 && found[11].Voice == 1 && found[11].Kind == "grunt_gen_major" && found[12].Voice == 3 && found[14].Voice == 0, string.Join(", ", found.Values.Select(v => v.Id + " " + v.Voice + " " + v.Kind)));
            Check(GameTakes.Named(new StringReader(list), new[] { "grunt_gen" }).Count == 0, "half a name");
            GameTakes.Measure(new MemoryStream(ABank(new KeyValuePair<uint, byte[]>(99, Packed(48000, 1)), new KeyValuePair<uint, byte[]>(11, Packed(48000, 72000)), new KeyValuePair<uint, byte[]>(12, Packed(24000, 72000)))), found);
            Check(found[11].Seconds == 1.5f && found[12].Seconds == 3 && found[14].Seconds == 0 && found[11].Size == Packed(1, 1).Length, found[11].Seconds + " and " + found[12].Seconds + " s, " + found[11].Size + " bytes");
            var cut = ABank(new KeyValuePair<uint, byte[]>(11, Packed(48000, 1))); try { GameTakes.Measure(new MemoryStream(cut.Take(cut.Length - 9).ToArray()), found); } catch (InvalidDataException) { return; }
            throw new Exception("half a bank was read");
        }

        // As the game has them, three of each.
        static List<GameTake> All() { var id = 1000u; return Enumerable.Range(0, 4).SelectMany(voice => Utter.Kinds().SelectMany(kind => Enumerable.Range(0, 3).Select(n => new GameTake { Id = id++, Size = 500 + id, Voice = voice, Kind = kind, Seconds = 2 }))).ToList(); }

        public static void Lacks()
        {
            var some = All(); new VoiceTakes(some); foreach (var take in some.Where(t => t.Voice == 2 && t.Kind == "breath_panic_out")) take.Seconds = 0;   // not in any bank
            try { new VoiceTakes(some); } catch (InvalidDataException e) { Check(e.Message.Contains("voice 3") && e.Message.Contains("breath_panic_out"), e.Message); return; }
            throw new Exception("nobody noticed");
        }

        public static void Never()
        {
            var some = All(); var first = some.Where(t => t.Voice == 1 && t.Kind == "grunt_flame_major").Select(t => t.Id).ToArray(); var voices = new VoiceTakes(some, new[] { first[0] });
            Check(voices.Of(1, Uttered.Scream, 0).Select(t => t.Id).SequenceEqual(first.Skip(1)) && voices.Of(0, Uttered.Scream, 0).Length == first.Length, "it is still used, or another voice lost one");
            Check(voices.Voices().All(v => v.Theirs.Id != first[0]), "it is still in the bank");
            try { new VoiceTakes(some, first); } catch (InvalidDataException e) { Check(e.Message.Contains("voice 2"), e.Message); return; }
            throw new Exception("a voice without a scream was taken");
        }

        public static void Screams()
        {
            var some = All(); GameTake of(int voice, string kind, int n) => some.Where(t => t.Voice == voice && t.Kind == kind).ElementAt(n);
            var burns = some.Where(t => t.Voice == 1 && t.Kind == "grunt_flame_major").ToArray(); burns[0].Seconds = 0.5f; var none = new CryCut[0]; var voices = new VoiceTakes(some, null, none, none);
            Check(voices.Of(1, Uttered.Scream, 0).SequenceEqual(burns.Skip(1)) && voices.Of(1, Uttered.Burnt, 0).Length == 3, "a grunt of half a second is a scream");
            foreach (var burn in burns) burn.Seconds = 0.5f; Check(new VoiceTakes(some, null, none, none).Of(1, Uttered.Scream, 0).Length == 2, "a voice with short ones only has no scream");
            Check(some.All(t => t.Kind != "death_processor"), "a recording of the processor is asked for");
            var other = new GameTake { Id = 7, Size = 900, Voice = 1, Kind = "death", Seconds = 1.1f }; some.Add(other); var shock = of(1, "grunt_elec_major", 2);
            var two = CryCuts.Read(shock.Id + " 10-90 110-195; 7 0-100;"); voices = new VoiceTakes(some, null, two, none); string said(IEnumerable<GameTake> takes) => string.Join(" ", takes.Select(VoiceTakes.Name)); var chosen = said(voices.Of(1, Uttered.Scream, 0));
            Check(chosen == shock.Id + "_10-90 " + shock.Id + "_110-195 7_0-100", "not the ones that were chosen: " + chosen);
            Check(voices.Of(1, Uttered.Shocked, 0).Contains(shock) && voices.Of(0, Uttered.Scream, 0).All(t => t.Kind == "grunt_flame_major" && t.Voice == 0), "it is gone from its own kind, or another voice has lost its screams");
            var events = voices.Voices().Select(v => v.Event).ToArray(); Check(events.Distinct().Count() == events.Length && events.Contains("shipcoop_cry_7_0-100_own") && events.Contains(VoiceTakes.Event(shock, true)), "a recording that serves two is in the bank twice, or one is missing");
            Check(new VoiceTakes(some, new[] { 7u }, two, none).Of(1, Uttered.Scream, 0).All(t => t.Id == shock.Id), "one that is never used was chosen");
            var list = "<File Id=\"7\" Language=\"SFX\">\n<ShortName>Voice\\sfx_player_voice02_death_01.wav</ShortName>\n<File Id=\"8\" Language=\"SFX\">\n<ShortName>Voice\\sfx_player_voice02_death_02.wav</ShortName>\n";
            var found = GameTakes.Named(new StringReader(list), Utter.Kinds(), new[] { 7u }); Check(found.Count == 1 && found[7].Voice == 1 && found[7].Kind == "death", "one of another kind isn't found by its number");
        }

        // One hit is one cry of the several in a recording. Only somebody who goes on burning has them all.
        public static void Single()
        {
            var some = All(); var burns = some.Where(t => t.Voice == 1 && t.Kind == "grunt_flame_major").ToArray(); var none = new CryCut[0]; string said(IEnumerable<GameTake> takes) => string.Join(" ", takes.Select(VoiceTakes.Name));
            var voices = new VoiceTakes(some, null, none, CryCuts.Read(burns[0].Id + " 10-60 80-130/12/-5;\n " + burns[1].Id + " 20-70; " + burns[2].Id + " 150-240; 5 0-50")); var three = voices.Of(1, Uttered.Burnt, 0);
            Check(said(three) == burns[0].Id + "_10-60 " + burns[0].Id + "_80-130 " + burns[1].Id + "_20-70 " + burns[2].Id, "one that ends after its recording does isn't of it, so that is played whole: " + said(three));
            Check(Math.Abs(three[1].Seconds - 0.5) < 0.001 && three[1].Voice == 1 && three[1].Kind == burns[0].Kind && burns[0].Seconds == 2 && burns[0].Cut == null, "it is " + three[1].Seconds + " s long");
            Check(said(voices.Of(1, Uttered.Burnt, 0, true)) == burns[0].Id + " " + burns[1].Id && voices.Of(0, Uttered.Burnt, 0, true).Length == 3, "who goes on burning has whole recordings, those with several cries: " + said(voices.Of(1, Uttered.Burnt, 0, true)));
            Check(voices.Of(1, Uttered.Groan, 0, true).SequenceEqual(voices.Of(1, Uttered.Groan, 0)), "a groan doesn't go on");
            BankVoice of(string name) => voices.Voices().Single(v => v.Event == "shipcoop_cry_" + burns[0].Id + name); BankVoice own = of("_80-130_own"), plain = of("_own"), radio = of("_80-130_radio3");
            Check(Math.Abs(own.From - 0.8) < 0.001 && Math.Abs(own.Long - 0.5) < 0.001 && plain.Long == 0 && own.Louder == plain.Louder + 12 && radio.Louder == of("_radio3").Louder - 5, "how it is played: " + own.From + ", " + own.Long + ", " + own.Louder);
            Check(Utter.GoesOn(Uttered.Burnt, Uttered.Burnt, 4, 0.7f) && !Utter.GoesOn(Uttered.Burnt, Uttered.Nothing, 4, 0.7f) && !Utter.GoesOn(Uttered.Burnt, Uttered.Burnt, 20, 0.7f) && !Utter.GoesOn(Uttered.Struck, Uttered.Struck, 4, 0.7f), "who goes on burning");
            Check(!Utter.GoesOn(Uttered.Burnt, Uttered.Burnt, 4, 1), "a second hole is one more cry, and no fire");
            foreach (var wrong in new[] { "5 80-70;", "5 10;", "5 10-60/3;", "x 10-60;" }) { try { CryCuts.Read(wrong); } catch (FormatException) { continue; } throw new Exception("it was read all the same: " + wrong); }
        }

        // The table in the source. BankTest.cs looks whether the game has these recordings.
        public static void Table()
        {
            foreach (var all in new[] { CryCuts.Screams, CryCuts.Single }) foreach (var same in all.GroupBy(c => c.Id)) { var last = -1f; foreach (var c in same) { Check(c.From > last && c.To - c.From > 0.1 && c.To - c.From < 5, "not in order, or of no use: " + c.Id + " " + c); last = c.From; } }
            // Two are shorter, one half each of a double cry: the first voice has only two others, and the owner wanted more for it (2026-12-28).
            var halves = new[] { "231044546 147-199", "897146781 4-53" }; var yelps = CryCuts.Screams.Where(c => c.To - c.From < VoiceTakes.LongEnough).Select(c => c.Id + " " + c).ToArray();
            Check(CryCuts.Screams.Length >= 8 && yelps.All(halves.Contains) && CryCuts.Screams.All(c => c.To - c.From > 0.45), "a scream that is a yelp: " + string.Join(", ", yelps)); Check(CryCuts.Single.Length > 200 && CryCuts.Single.GroupBy(c => c.Id).All(g => g.Count() <= 3), CryCuts.Single.Length + " single cries");
        }

        public static void TwiceInARow()
        {
            var some = All(); var a = some[0]; var b = some[1]; var c = some[2]; var chooser = new TakeChooser(3); uint last = 0; var heard = new HashSet<uint>();
            for (var n = 0; n < 400; n++)
            {
                var scream = n % 3 == 0; var take = VoiceTakes.Choose(scream ? new[] { a, b } : new[] { a, b, c }, last, many => chooser.Next(scream ? "scream" : "burn", many));
                Check(take.Id != last, "twice in a row, the " + n + "th"); last = take.Id; heard.Add(last);
            }
            Check(heard.Count == 3, "one of them never came"); Check(VoiceTakes.Choose(new[] { a }, a.Id, many => 1) == a, "the only one there is");
        }

        // The game has 90 recordings twice, under a number each: the same sound, and one file has another part in front of it.
        public static void Doubles()
        {
            var again = Packed(48000, 72000); var other = Packed(48000, 72000); other[70] = 7; var found = new Dictionary<uint, GameTake>(); for (var id = 21u; id < 24; id++) found[id] = new GameTake { Id = id, Kind = "grunt_flame_major" };
            GameTakes.Measure(new MemoryStream(ABank(new KeyValuePair<uint, byte[]>(21, again), new KeyValuePair<uint, byte[]>(22, other), new KeyValuePair<uint, byte[]>(23, again))), found);
            Check(string.Join(" ", GameTakes.Recordings(found.Values).Select(same => string.Join("+", same.Select(t => t.Id)))) == "21+23 22", "the two of one recording weren't found");
            var some = All(); var two = some.Where(t => t.Voice == 1 && t.Kind == "grunt_flame_major").ToArray(); two[0].Sound = two[2].Sound = "one"; two[1].Sound = "another";
            Check(new VoiceTakes(some, new uint[0]).Of(1, Uttered.Scream, 0).Select(t => t.Id).SequenceEqual(new[] { two[0].Id, two[1].Id }), "the same recording is there twice");
            foreach (var number in new[] { two[0].Id, two[2].Id }) Check(new VoiceTakes(some, new[] { number }).Of(1, Uttered.Scream, 0).Single().Id == two[1].Id, "it is still used under its other number");
        }

        public static void Bank()
        {
            var some = All(); var voices = new VoiceTakes(some);
            foreach (var what in Utter.All) for (var voice = 0; voice < 4; voice++) { var takes = voices.Of(voice, what, 0); Check(takes.Length >= 3 && takes.All(t => t.Voice == voice && Utter.Kinds(what).Contains(t.Kind)), what + " of voice " + voice); }
            Check(voices.Of(0, Uttered.Choke, 0)[0].Kind == "breath_panic_in" && voices.Of(0, Uttered.Choke, 1)[0].Kind == "breath_panic_out", "in and out take turns");
            var bank = SoundBank.Make(VoiceTakes.Bank, new KeyValuePair<string, Wave>[0], voices.Voices()); var text = Encoding.ASCII.GetString(bank); Check(!text.Contains("DIDX") && !text.Contains("DATA") && text.Contains("HIRC"), "it has recordings of its own");
            Check(bank.Length < 200 * some.Count * (1 + RadioFilter.Many), bank.Length + " bytes for " + some.Count + " takes");
            for (var n = 0; n < some.Count; n += 37)
            {
                var sound = new byte[] { 1, 0, 4, 0, 0 }.Concat(BitConverter.GetBytes(some[n].Id)).Concat(BitConverter.GetBytes(some[n].Size)).ToArray(); var times = 0;
                for (var at = 0; at + sound.Length <= bank.Length; at++) { var i = 0; while (i < sound.Length && bank[at + i] == sound[i]) i++; if (i == sound.Length) times++; }
                Check(times == 1 + RadioFilter.Many, "take " + some[n].Id + " is there " + times + " times instead of once for oneself and once for each filter of the radio");
            }
        }

        // What an event of the bank does, read back: it plays the sound, goes to where the cry begins, and ends it.
        public static void Stretch()
        {
            var voices = new[] { new BankVoice { Event = "whole", Theirs = new GameTake { Id = 5, Size = 9 }, Bus = 1 }, new BankVoice { Event = "part", Theirs = new GameTake { Id = 6, Size = 9 }, Bus = 1, From = 0.75f, Long = 0.6f } };
            var bank = SoundBank.Make("test", new KeyValuePair<string, Wave>[0], voices); var at = 0; while (Encoding.ASCII.GetString(bank, at, 4) != "HIRC") at += 8 + BitConverter.ToInt32(bank, at + 4);
            var all = new Dictionary<uint, byte[]>(); at += 12; for (var left = BitConverter.ToInt32(bank, at - 4); left > 0; left--) { var size = BitConverter.ToInt32(bank, at + 1); all.Add(BitConverter.ToUInt32(bank, at + 5), bank.Skip(at + 9).Take(size - 4).ToArray()); at += 5 + size; }
            Check(at == bank.Length, "it says how many things there are"); uint sound = SoundBank.Hash("part/sound"); byte[] whole = all[SoundBank.Hash("whole")], part = all[SoundBank.Hash("part")];
            Check(whole[0] == 1 && whole.Length == 5 && part[0] == 3 && part.Length == 13, "the events do " + whole[0] + " and " + part[0]); var does = Enumerable.Range(0, 3).Select(i => all[BitConverter.ToUInt32(part, 1 + 4 * i)]).ToArray();
            Check(does.All(d => BitConverter.ToUInt32(d, 2) == sound) && string.Join(" ", does.Select(d => BitConverter.ToUInt16(d, 0).ToString("X4"))) == "0403 1E03 0103", "what it does, and to which sound");
            Check(does[1].Length == 24 && does[1][9] == 0 && BitConverter.ToSingle(does[1], 10) == 750, "where it goes to: " + BitConverter.ToSingle(does[1], 10));   // as long as the game's own
            Check(does[2].Length == 22 && does[2][8] == 15 && does[2][9] == 16 && BitConverter.ToInt32(does[2], 10) == 550 && BitConverter.ToInt32(does[2], 14) == 50, "when it ends: " + BitConverter.ToInt32(does[2], 10));
        }

        // ---- The screen

        public static void Look()
        {
            var look = new DyingLook(); look.Step(Well, 0.02f); Check(!look.Shows, "it shows to somebody who is well"); look.Step(Of(DyingOf.Health, 0.5f), 0.02f); Check(!look.Shows, "nothing takes their life");
            var was = 0f; for (var n = 0; n < 500; n++) { look.Step(Of(DyingOf.Blood, n / 500f), 0.02f); Check(look.Shows && look.Blood >= was && look.Air == 0, "at " + n + ": " + look.Blood + " after " + was); was = look.Blood; if (n == 40) Check(was > 0.15f, "it can hardly be seen after 0.8 s: " + was); }
            Check(was > 0.95f && look.Word == "BLOOD LOSS", was + " at the end"); look.Step(Of(DyingOf.Health, 0.95f), 0.02f); Check(!look.Shows && look.Blood == 0 && look.Air == 0 && look.Heart == 0, "saved, and it still shows");
            look.Step(Of(DyingOf.Air, 0.9f), 0.02f); Check(look.Air > 0 && look.Blood == 0 && look.Word == "NO AIR", "without air"); var dead = Of(DyingOf.Air, 1); dead.Dead = true; look.Step(dead, 0.02f); Check(!look.Shows, "the dead see their body");
        }

        public static void Turns()
        {
            var look = new DyingLook(); for (var n = 0; n < 100; n++) look.Step(Of(DyingOf.Air, 0.6f), 0.02f); var both = look.Air + look.Blood;
            for (var n = 0; n < 50; n++) { look.Step(Of(DyingOf.Blood, 0.6f), 0.02f); Check(Math.Abs(look.Air + look.Blood - both) < 0.001f, "together " + (look.Air + look.Blood) + " instead of " + both); if (n == 5) Check(look.Air > 0 && look.Blood > 0, "all at once"); }
            Check(look.Air == 0 && look.Blood > 0, "it hasn't changed over");
        }

        public static void Heart()
        {
            Func<float, int> beats = near => { var look = new DyingLook(); var many = 0; for (var n = 0; n < 1000; n++) { look.Step(Of(DyingOf.Blood, near), 0.02f); if (look.Beat) many++; Check(look.Pulse >= 0 && look.Pulse <= 1, "pulse " + look.Pulse); } return many; };
            int early = beats(0.1f), late = beats(0.99f); Check(early >= 29 && early <= 31 && late >= 13 && late <= 16, early + " and " + late + " beats in 20 s");
            var one = new DyingLook(); one.Step(Of(DyingOf.Blood, 0.3f), 0.02f); Check(one.Heart == 0 && one.High == 1, "it is heard early"); one.Step(Of(DyingOf.Blood, 0.99f), 0.02f); Check(one.Heart == 1 && one.High < 0.4f, "and not at the end");
        }

        public static void Clock()
        {
            foreach (var it in new Dictionary<float, string> { { 12.2f, "0:13" }, { 60, "1:00" }, { 0.1f, "0:01" }, { 0, "0:00" }, { float.PositiveInfinity, "-:--" }, { float.NaN, "-:--" }, { 125, "2:05" } })
                Check(DyingLook.Clock(DyingLook.Whole(it.Key)) == it.Value, it.Key + " s is " + DyingLook.Clock(DyingLook.Whole(it.Key)));
        }

        public static void Paint()
        {
            byte[] edge = DyingPaint.Edge(), ice = DyingPaint.Ice(), trace = DyingPaint.Trace();
            Func<byte[], int, int, double, double, int> at = (all, wide, high, x, y) => all[(int)(y * (high - 1)) * wide + (int)(x * (wide - 1))];
            for (var x = 0.3; x <= 0.7; x += 0.02) for (var y = 0.3; y <= 0.7; y += 0.02) Check(at(edge, DyingPaint.EdgeWide, DyingPaint.EdgeHigh, x, y) == 0 && at(ice, DyingPaint.IceWide, DyingPaint.IceHigh, x, y) == 0, "something is in the way at " + x.ToString("F2") + ", " + y.ToString("F2"));
            Check(at(edge, DyingPaint.EdgeWide, DyingPaint.EdgeHigh, 0, 0) > 240 && at(edge, DyingPaint.EdgeWide, DyingPaint.EdgeHigh, 1, 0.5) > 120, "the edges are too light");
            Check(ice.Count(b => b > 100) > ice.Length / 50 && ice.Count(b => b > 100) < ice.Length / 3, ice.Count(b => b > 100) * 100 / ice.Length + "% of the view is clear ice");
            Func<int, double> middle = x => { double sum = 0, all = 0; for (var y = 0; y < DyingPaint.TraceHigh; y++) { var b = trace[y * DyingPaint.TraceWide + x]; sum += b * y; all += b; } Check(all > 0, "there is a gap at " + x); return sum / all; };
            var line = Enumerable.Range(0, DyingPaint.TraceWide).Select(middle).ToArray(); Check(Math.Abs(line[0] - line[line.Length - 1]) < 1, "the ends don't meet"); var top = Array.IndexOf(line, line.Max()); Check(Math.Abs(top / (float)DyingPaint.TraceWide - DyingPaint.Spike) < 0.03f, "the spike is at " + top);
        }
    }
}
