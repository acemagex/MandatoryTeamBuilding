// Offline tests of our own sounds: which one plays for whom, and what the bank for the game's sound engine is made of. That the
// engine takes the bank and plays it as we want is proved by BankTest.cs, with the engine of the installed game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace ShipCoop
{
    static partial class Tests
    {
        [Group("sounds")]
        static void SoundsGroup()
        {
            Test("nothing of a body or its blood is heard at Off", SoundTests.Off);
            Test("at Reduced there are no bones, no flesh and no blood", SoundTests.Reduced);
            Test("what belongs together is heard once", SoundTests.Together);
            Test("others are dull without air, or silent, and one's own suit stays clear", SoundTests.WithoutAir);
            Test("every take has the events that the mod asks for", SoundTests.Events);
            Test("a take never comes twice in a row", SoundTests.Takes);
            Test("many at once: blood gives way, and the rest cuts off what ends first", SoundTests.Many);
            Test("a take can be written and read again, and a broken one is refused", SoundTests.Files);
            Test("a recording is in the bank once, however many events play it", SoundTests.Bank);
        }
    }

    static class SoundTests
    {
        static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }
        static readonly Heard[] sAll = Enum.GetValues(typeof(Heard)).Cast<Heard>().ToArray();
        static readonly Heard[] sSuit = { Heard.Tear, Heard.LongTear, Heard.Hook, Heard.Heart, Heard.Sizzle };

        public static void Off()
        {
            foreach (var what in sAll) Check(SoundList.At(Gore.Off, what) == (sSuit.Contains(what) ? what : (Heard?)null), what + " plays " + SoundList.At(Gore.Off, what));
            foreach (var what in sAll) Check(SoundList.At(Gore.Full, what) == what, what + " at Full");
        }

        public static void Reduced()
        {
            var may = sSuit.Concat(new[] { Heard.DryCrack, Heard.Burning, Heard.Burst, Heard.Hit }).ToArray();
            foreach (var what in sAll) { var plays = SoundList.At(Gore.Reduced, what); Check(plays == null || may.Contains(plays.Value), what + " plays " + plays); }
            foreach (var what in new[] { Heard.Spurt, Heard.WeakSpurt, Heard.Drop, Heard.Boiling }) Check(SoundList.At(Gore.Reduced, what) == null, what + " is blood");
        }

        public static void Together()
        {
            Check(SoundList.At(Gore.Full, Heard.Cut, Heard.Tear, Heard.Spurt).SequenceEqual(new[] { Heard.Cut, Heard.Tear, Heard.Spurt }), "all of it at Full");
            Check(SoundList.At(Gore.Reduced, Heard.Cut, Heard.Tear, Heard.Spurt).SequenceEqual(new[] { Heard.Tear }), "one tear at Reduced");
            Check(SoundList.At(Gore.Off, Heard.Break, Heard.Spurt).Length == 0, "nothing at Off");
        }

        public static void WithoutAir()
        {
            foreach (var what in sAll)
            {
                var kind = SoundList.Of(what);
                Check(SoundList.Source(what, true, true, out var of, out var dull) && of == what && !dull, what + ", one's own with air");
                Check(SoundList.Source(what, false, true, out of, out dull) == (kind.Group != HeardGroup.Own) && !dull, what + ", somebody else's with air");
                var heard = SoundList.Source(what, false, false, out of, out dull);
                Check(!heard || dull, what + ", somebody else's without air, is clear");
                Check(!heard || SoundList.Of(of).HasDull && SoundList.Of(of).Dull == of, what + " has no dull takes of its own to play");
            }
            foreach (var what in sSuit.Concat(new[] { Heard.Boiling })) Check(SoundList.Source(what, true, false, out _, out var dull) && !dull, what + " of one's own isn't clear without air");
            Check(SoundList.Source(Heard.Break, true, false, out _, out var bone) && bone, "one's own bone without air");
            Check(!SoundList.Source(Heard.Heart, false, true, out _, out _), "somebody else's heart can be heard");
        }

        // Tests.csproj puts them in, under the same names as in the mod.
        static Dictionary<string, Wave> InTheMod() => SoundList.Read(Assembly.GetExecutingAssembly());

        public static void Events()
        {
            var files = InTheMod().Keys.ToArray();
            Check(files.Length > 100, files.Length + " takes");
            var count = SoundList.Count(files);
            var events = SoundList.Voices(files).ToDictionary(v => v.Event);   // throws when two have the same name
            Check(events.Keys.Select(SoundBank.Hash).Distinct().Count() == events.Count, "two events have the same number");
            foreach (var what in sAll)
                foreach (var own in new[] { true, false })
                    foreach (var air in new[] { true, false })
                    {
                        if (!SoundList.Source(what, own, air, out var of, out var dull)) continue;
                        var many = count(of, dull);
                        Check(many > 0, "no takes for " + of + (dull ? ", dull" : ""));
                        for (var n = 1; n <= many; n++)
                        {
                            var take = SoundList.Take(of, dull, n);
                            Check(events.TryGetValue(SoundList.Event(take, own), out var voice), "no event for " + take);
                            Check(own ? voice.Reach == 0 : voice.Reach > 0 && voice.Reach == SoundList.Reach(take), take + " reaches " + voice.Reach);
                            // Silent without air by itself: right for a clear one of somebody else's, and wrong for all others
                            Check((voice.Bus == SoundBank.WorldBus) == (!own && !dull), take + " is on the wrong bus");
                        }
                    }
        }

        public static void Takes()
        {
            var choose = new TakeChooser(7);
            var seen = new HashSet<int>();
            var last = 0;
            for (var i = 0; i < 500; i++) { var n = choose.Next("a", 5); Check(n != last && n >= 1 && n <= 5, n + " after " + last); seen.Add(last = n); }
            Check(seen.Count == 5, "only " + seen.Count + " of 5 come");
            for (var i = 0; i < 5; i++) Check(choose.Next("one", 1) == 1, "the only one there is");
        }

        public static void Many()
        {
            var places = new SoundPlaces(3);
            Check(places.Take(0, 2, false) == 0 && places.Take(0, 9, true) == 1 && places.Take(0, 1, false) == 2, "three free places");
            Check(places.Take(0.5, 1, true) == -1, "blood cuts something off");
            Check(places.Take(0.5, 5, false) == 1, "blood gives way first");
            Check(places.Take(0.6, 5, false) == 2, "then the one that ends first");
            Check(places.Take(2.1, 5, true) == 0, "a place is free again after its sound");
            places.Clear();
            Check(places.Take(2.2, 1, true) == 0, "all are free after the end");
        }

        public static void Files()
        {
            var wave = new Wave { Rate = 24000, Pcm = new byte[] { 1, 0, 2, 0, 255, 127 } };
            var file = wave.ToFile();
            var again = Wave.Read(file);
            Check(again.Rate == 24000 && again.Pcm.SequenceEqual(wave.Pcm) && Math.Abs(again.Seconds - 3 / 24000f) < 1e-9, "it comes back as it was");
            Refused(file.Take(file.Length - 2).ToArray(), "cut short");
            Refused(file.Take(20).ToArray(), "hardly anything");
            var stereo = (byte[])file.Clone(); stereo[22] = 2; Refused(stereo, "two channels");
            var other = (byte[])file.Clone(); other[0] = (byte)'X'; Refused(other, "something else");
            foreach (var take in InTheMod()) Check(take.Value.Seconds > 0.02f && take.Value.Rate >= 24000, take.Key + " is too short");
        }

        static void Refused(byte[] file, string what)
        {
            try { Wave.Read(file); } catch (InvalidDataException) { return; }
            throw new Exception(what + " is read all the same");
        }

        public static void Bank()
        {
            var recordings = new Dictionary<string, Wave> { { "a-01", new Wave { Rate = 48000, Pcm = new byte[1000] } }, { "a-dull-01", new Wave { Rate = 24000, Pcm = new byte[602] } } };
            var voices = new[]
            {
                new BankVoice { Event = "one", Of = "a-01", Bus = SoundBank.PlayerBus }, new BankVoice { Event = "two", Of = "a-01", Bus = SoundBank.WorldBus, Reach = 40 },
                new BankVoice { Event = "three", Of = "a-dull-01", Bus = SoundBank.PlayerBus, Reach = 15, Louder = -10, Again = true }, new BankVoice { Event = "four", Of = "a-dull-01", Bus = SoundBank.PlayerBus, Reach = 15 }
            };
            var bank = SoundBank.Make("test", recordings, voices);
            var parts = new Dictionary<string, int>();
            var at = 0;
            while (at < bank.Length) { parts.Add(Encoding.ASCII.GetString(bank, at, 4), at + 8); at += 8 + BitConverter.ToInt32(bank, at + 4); }
            Check(at == bank.Length && string.Join(" ", parts.Keys) == "BKHD DIDX DATA HIRC", "its parts: " + string.Join(" ", parts.Keys));
            Check(BitConverter.ToUInt32(bank, parts["BKHD"]) == 135, "the version of the game's sound engine");
            Check(BitConverter.ToInt32(bank, parts["DIDX"] - 4) == 2 * 12, "each recording once");
            for (var i = 0; i < 2; i++) Check((parts["DATA"] + BitConverter.ToInt32(bank, parts["DIDX"] + i * 12 + 4)) % 16 == 0, "recording " + i + " doesn't start at a multiple of 16");

            var kinds = new List<byte>(); var ids = new HashSet<uint>();
            at = parts["HIRC"] + 4;
            for (var n = BitConverter.ToInt32(bank, parts["HIRC"]); n > 0; n--) { kinds.Add(bank[at]); Check(ids.Add(BitConverter.ToUInt32(bank, at + 5)), "a number comes twice"); at += 5 + BitConverter.ToInt32(bank, at + 1); }
            Check(at == bank.Length, "it says how many things there are");
            Check(kinds.Count(k => k == 14) == 2 && kinds.Count(k => k == 2) == 4 && kinds.Count(k => k == 3) == 4 && kinds.Count(k => k == 4) == 4, "a fading for each reach, and a sound, an action and an event for each voice: " + string.Join(" ", kinds));
            Check(new[] { "one", "two", "three", "four" }.All(e => ids.Contains(SoundBank.Hash(e))), "the events are there by their names");
            Check(SoundBank.Hash("SFX") == 393239870, "numbers are made as Wwise does");
            Check(SoundBank.Make("test", recordings, voices).SequenceEqual(bank), "the same every time");
        }
    }
}
