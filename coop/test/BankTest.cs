// Plays our sounds with the sound engine of the installed game, without the game and without a speaker, and records what comes
// out. So this proves what the game would do: that the bank loads, that our sounds follow the player's volume settings, fade with
// the distance, and go silent without air where they should. A program of its own, as it loads the game's AkSoundEngine.dll.
//
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll>
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll> <folder> <event> [without-air]    also keeps the recording there
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll> <folder> cries                    keeps what players who are hurt utter, to listen to: each of the four voices, to oneself and over the radio
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll> <folder> each <voice> <own|0|1|2|3> keeps every recording by itself, to oneself or through that filter of the radio, named by the game's number
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll> <folder> compare                 how loud they are beside the game's own grunts
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll> <folder> cuts                    finds the single cries in every recording and prints the table for CryCuts.Single. About 7 minutes
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll> <folder> singles [<cries>]        keeps every scream as it is played, to oneself and over the radio, and says how loud it is. After it, if you like: others, as "1050645407 22-105 118-215;"
//   BankTest.exe <Shipbreaker_Data> <ShipCoop.dll> <folder> radio                   keeps the same scream through each filter of the radio, and what is heard when the splitsaw cuts somebody in two. After it, if you like: the number of the scream
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ShipCoop
{
    static class BankTest
    {
        const string Dll = "AkSoundEngine";
        const ulong Ear = 1, Body = 2, Wire = 3, End = 4;   // Wire: the line of a cry. End: where a body was cut
        struct V { public float X, Y, Z; public V(float x, float y, float z) { X = x; Y = y; Z = z; } }

        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool SetDllDirectory(string path);
        [DllImport(Dll)] static extern IntPtr CSharp_new_AkInitializationSettings();
        [DllImport(Dll)] static extern IntPtr CSharp_AkInitializationSettings_initSettings_get(IntPtr s);
        [DllImport(Dll)] static extern IntPtr CSharp_AkInitSettings_settingsMainOutput_get(IntPtr s);
        [DllImport(Dll)] static extern void CSharp_AkOutputSettings_audioDeviceShareset_set(IntPtr s, uint device);
        [DllImport(Dll)] static extern int CSharp_Init(IntPtr s);
        [DllImport(Dll)] static extern void CSharp_Term();
        [DllImport(Dll)] static extern int CSharp_RegisterGameObjInternal(ulong o);
        [DllImport(Dll)] static extern int CSharp_SetBasePath([MarshalAs(UnmanagedType.LPWStr)] string p);
        [DllImport(Dll)] static extern int CSharp_SetDefaultListeners(ulong[] l, uint n);
        [DllImport(Dll)] static extern int CSharp_SetObjectPosition(ulong o, V at, V forward, V up);
        [DllImport(Dll)] static extern int CSharp_SetScalingFactor(ulong o, float by);
        [DllImport(Dll)] static extern uint CSharp_GetBufferTick();
        [DllImport(Dll)] static extern int CSharp_SetGameObjectOutputBusVolume(ulong o, ulong listener, float volume);
        [DllImport(Dll)] static extern int CSharp_LoadBankMemoryCopy__SWIG_0(IntPtr p, uint size, out uint id);
        [DllImport(Dll)] static extern uint CSharp_PostEvent__SWIG_3(uint e, ulong o);
        [DllImport(Dll)] static extern void CSharp_StopPlayingID__SWIG_1(uint id, int milliseconds);
        [DllImport(Dll)] static extern int CSharp_GetPlayingIDsFromGameObject(ulong o, ref uint count, [Out] uint[] ids);
        [DllImport(Dll)] static extern int CSharp_SetRTPCValue__SWIG_4(uint id, float v);
        [DllImport(Dll)] static extern int CSharp_SetRTPCValue__SWIG_3(uint id, float v, ulong o);
        [DllImport(Dll)] static extern int CSharp_SetState__SWIG_0(uint group, uint state);
        [DllImport(Dll)] static extern int CSharp_SeekOnEvent__SWIG_11(uint e, ulong o, float part);
        [DllImport(Dll)] static extern int CSharp_RenderAudio__SWIG_1();
        [DllImport(Dll)] static extern int CSharp_StartOutputCapture([MarshalAs(UnmanagedType.LPWStr)] string f);
        [DllImport(Dll)] static extern int CSharp_StopOutputCapture();

        static int sWrong, sRight;
        static string mInto;
        static readonly HashSet<uint> sTheirs = new HashSet<uint>();   // the numbers in all of the game's banks

        static void Check(string what, bool good, string seen = "") { if (good) { sRight++; return; } sWrong++; Console.WriteLine("  FAIL " + what + (seen == "" ? "" : ": " + seen)); }

        // A recording with something in one channel only, for each kind of speakers: is it measured on the right side?
        static void Speakers()
        {
            foreach (var kind in new[] { "B", "LR", "LRB", "LRLR", "LRB-LR", "LRB-LRLR" })   // B: both, -: neither
                for (var c = 0; c < kind.Length; c++)
                {
                    var b = new byte[44 + 4800 * kind.Length * 2];
                    Encoding.ASCII.GetBytes("RIFF    WAVEfmt ").CopyTo(b, 0); b[16] = 16; b[20] = 1; b[22] = (byte)kind.Length; b[34] = 16;
                    Encoding.ASCII.GetBytes("data").CopyTo(b, 36); BitConverter.GetBytes(b.Length - 44).CopyTo(b, 40);
                    for (var i = 0; i < 4800; i++) b[44 + (i * kind.Length + c) * 2 + 1] = 0x40;   // half as loud as it can be
                    var heard = Loudness.Of(b); bool left = heard[0] > -7, right = heard[1] > -7;
                    Check("channel " + (c + 1) + " of " + kind.Length, left == (kind[c] == 'L' || kind[c] == 'B') && right == (kind[c] == 'R' || kind[c] == 'B'), heard[0].ToString("F1") + " and " + heard[1].ToString("F1") + " dB");
                }
        }

        static int Main(string[] a)
        {
            var started = false;
            mInto = a.Length > 2 ? Path.GetFullPath(a[2]) : Path.Combine(Path.GetTempPath(), "shipcoop-bank-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(mInto);
            try
            {
                Speakers();
                var takes = SoundList.Read(Assembly.ReflectionOnlyLoad(File.ReadAllBytes(a[1])));
                Whole(takes);
                var bank = SoundBank.Make("ShipCoop", takes, SoundList.Voices(takes.Keys));
                Numbers(a[0], takes.Keys);
                started = Start(a[0], bank);
                if (a.Length > 3 && a[3] == "cries") { TheirBanks(a[0]); Listen(a[0]); }
                else if (a.Length > 5 && a[3] == "each") { TheirBanks(a[0]); Each(a[0], int.Parse(a[4]) - 1, a[5]); }
                else if (a.Length > 3 && a[3] == "radio") { TheirBanks(a[0]); Samples(a[0], a.Length > 4 ? uint.Parse(a[4]) : 0); }
                else if (a.Length > 3 && a[3] == "compare") { TheirBanks(a[0]); Compare(a[0]); }
                else if (a.Length > 3 && a[3] == "levels") { TheirBanks(a[0]); Levels(a[0], a.Length > 4 ? int.Parse(a[4]) : RadioFilter.Usual); }
                else if (a.Length > 3 && a[3] == "cuts") { TheirBanks(a[0]); Cuts(a[0]); }
                else if (a.Length > 3 && a[3] == "singles") { TheirBanks(a[0]); Singles(a[0], a.Length > 4 ? CryCuts.Read(a[4]) : new CryCut[0]); }
                else if (a.Length > 3) { if (a.Contains("without-air")) Air(false); File.Delete(Path.Combine(mInto, a[3] + ".wav")); Play(a[3], keep: a[3] + ".wav"); Console.WriteLine("Kept " + a[3] + ".wav"); }
                else if (started) { Plays(takes); TheirBanks(a[0]); Hiss(); Cries(a[0]); Line(); }
            }
            catch (Exception e) { sWrong++; Console.WriteLine("  FAIL " + e); }
            finally
            {
                if (started) CSharp_Term();
                if (a.Length <= 2) Directory.Delete(mInto, true); else File.Delete(Path.Combine(mInto, LineHiss));
            }
            Console.WriteLine("Our sounds in the game's sound engine: " + (sWrong == 0 ? sRight + " checks passed" : sWrong + " of " + (sRight + sWrong) + " checks FAILED"));
            return sWrong == 0 && sRight > 0 ? 0 : 1;
        }

        // ---- The takes that are in the finished mod

        static void Whole(Dictionary<string, Wave> takes)
        {
            var count = SoundList.Count(takes.Keys);
            foreach (var kind in SoundList.All)
            {
                foreach (var dull in new[] { false, true })   // two kinds may have one file: Sizzle has Burning's
                {
                    var many = count(kind.Is, dull);
                    Check(kind.Is + (dull ? ", dull" : "") + " has takes", many > 0 == (!dull || kind.HasDull && SoundList.Of(kind.Dull).File == kind.File), many + " of them");
                    for (var n = 1; n <= many; n++) Check(SoundList.Take(kind.Is, dull, n), takes.ContainsKey(SoundList.Take(kind.Is, dull, n)), "missing");
                }
            }
            foreach (var t in takes)
            {
                var x = new short[t.Value.Pcm.Length / 2];
                Buffer.BlockCopy(t.Value.Pcm, 0, x, 0, t.Value.Pcm.Length);
                var h = Math.Min(x.Length, t.Value.Rate / 20);
                var most = 0.0;
                for (var i = 0; i + h <= x.Length; i += h / 5) { var sum = 0.0; for (var k = i; k < i + h; k++) sum += (double)x[k] * x[k]; most = Math.Max(most, sum / h); }
                var loudest = Loudness.Db(Math.Sqrt(most) / 32768);
                Check(t.Key + " is as loud as the others", loudest > -31 && loudest < -23.5, loudest.ToString("F1") + " dB");
                Check(t.Key + " has its rate", t.Value.Rate == (SoundList.IsDull(t.Key) ? 24000 : 48000), t.Value.Rate + " Hz");
            }
        }

        // Wwise goes by numbers made from names. One that the game has too would play the wrong thing, or stop one of the game's.
        static void Numbers(string data, IEnumerable<string> takes)
        {
            foreach (var file in Directory.GetFiles(Path.Combine(data, @"StreamingAssets\Audio\GeneratedSoundBanks\Windows"), "*.bnk", SearchOption.AllDirectories))
                foreach (var id in Ids(File.ReadAllBytes(file))) sTheirs.Add(id);
            Check("the game's own banks could be read", sTheirs.Count > 5000, sTheirs.Count + " numbers");
            Ours(Ids(SoundBank.Make("ShipCoop", takes.Select(t => new KeyValuePair<string, Wave>(t, new Wave { Rate = 48000, Pcm = new byte[2] })), SoundList.Voices(takes))));
        }

        static void Ours(IEnumerable<uint> numbers)
        {
            var ours = numbers.ToArray();
            Check("every number of ours is there once", ours.Distinct().Count() == ours.Length);
            Check("none of our numbers is the game's", !ours.Any(sTheirs.Contains), string.Join(", ", ours.Where(sTheirs.Contains)));
        }

        static IEnumerable<uint> Ids(byte[] b)
        {
            for (var at = 0; at + 8 <= b.Length;)
            {
                var name = Encoding.ASCII.GetString(b, at, 4);
                var size = BitConverter.ToInt32(b, at + 4);
                at += 8;
                if (name == "DIDX") for (var o = at; o < at + size; o += 12) yield return BitConverter.ToUInt32(b, o);
                if (name == "HIRC") for (int o = at + 4, n = BitConverter.ToInt32(b, at); n > 0; n--) { yield return BitConverter.ToUInt32(b, o + 5); o += 5 + BitConverter.ToInt32(b, o + 1); }
                at += size;
            }
        }

        // ---- The engine

        static int Load(byte[] bank)
        {
            var p = Marshal.AllocHGlobal(bank.Length);
            Marshal.Copy(bank, 0, p, bank.Length);
            var said = CSharp_LoadBankMemoryCopy__SWIG_0(p, (uint)bank.Length, out _);
            Marshal.FreeHGlobal(p);
            return said;
        }

        static bool Start(string data, byte[] bank)
        {
            SetDllDirectory(Path.Combine(data, @"Plugins\x86_64"));
            var s = CSharp_new_AkInitializationSettings();
            CSharp_AkOutputSettings_audioDeviceShareset_set(CSharp_AkInitSettings_settingsMainOutput_get(CSharp_AkInitializationSettings_initSettings_get(s)), SoundBank.Hash("No_Output"));
            var said = CSharp_Init(s);
            Check("the game's sound engine starts", said == 1, "it says " + said);
            if (said != 1) return false;
            CSharp_SetBasePath(mInto + "\\");
            Check("the game's first bank loads", (said = Load(File.ReadAllBytes(Path.Combine(data, @"StreamingAssets\Audio\GeneratedSoundBanks\Windows\Init.bnk")))) == 1, "it says " + said);
            foreach (var one in new[] { Ear, Body, Wire, End }) CSharp_RegisterGameObjInternal(one);
            CSharp_SetDefaultListeners(new[] { Ear }, 1);
            CSharp_SetObjectPosition(Ear, new V(0, 0, 0), new V(0, 0, 1), new V(0, 1, 0));
            Check("our bank of " + bank.Length + " bytes loads", (said = Load(bank)) == 1, "it says " + said);
            Set("settings_vol_master", 1); Set("settings_vol_sfx", 1);
            // As the game has it from its main menu on. While it isn't said that the helmet is whole, every voice over the radio also goes through what the game has for a broken one: a flanger, a reverb and an echo. The flanger never
            // stands still, so the same cry was up to 4 dB louder or softer each time, and all of them too loud.
            CSharp_SetState__SWIG_0(SoundBank.Hash("Player_Helmet_Smashed_Unpressurized"), SoundBank.Hash("Smashed_Unpressurized_false")); Set("Player_Health", 100); Air(true);
            Place(0, 0, 0.5f);
            return true;
        }

        static void Set(string setting, float value) => CSharp_SetRTPCValue__SWIG_4(SoundBank.Hash(setting), value);
        static void Air(bool there) { CSharp_SetState__SWIG_0(SoundBank.Hash("In_Pressurised_Area"), SoundBank.Hash(there ? "true" : "false")); Go(2500); }   // the game takes 2 s for the change
        static void Place(float x, float y, float z) => CSharp_SetObjectPosition(Body, new V(x, y, z), new V(0, 0, 1), new V(0, 1, 0));
        static int Playing() { uint n = 16; return CSharp_GetPlayingIDsFromGameObject(Body, ref n, new uint[16]) == 1 ? (int)n : 0; }

        static void Go(int milliseconds) { for (var until = Environment.TickCount + milliseconds; Environment.TickCount - until < 0;) { CSharp_RenderAudio__SWIG_1(); Thread.Sleep(5); } }
        // The same by the sound itself, for what is listened to: without a speaker the engine makes about twice as much of it as time goes by. It counts what it has made, 1024 samples at a time.
        static float Made => CSharp_GetBufferTick() * 1024f / 48000;
        static void Make(int milliseconds) { for (var until = Made + milliseconds / 1000f; Made < until;) { CSharp_RenderAudio__SWIG_1(); Thread.Sleep(5); } }
        static bool Ends(int seconds) { for (var until = Environment.TickCount + seconds * 1000; Playing() > 0;) { if (Environment.TickCount - until > 0) return false; Go(10); } return true; }

        // How loud it was on the left and on the right (dB). The whole sound is waited for, however busy the PC is.
        static double[] Play(string name, string keep = null, int stopAfter = 0)
        {
            Go(60);   // for what was just set
            var file = keep ?? "heard.wav";
            var path = Path.Combine(mInto, file);
            if (keep == null) File.Delete(path);
            CSharp_StartOutputCapture(file); Go(30);
            var id = CSharp_PostEvent__SWIG_3(SoundBank.Hash(name), Body);
            Check(name + " can be played", id != 0);
            Go(60);
            if (stopAfter > 0) { Go(stopAfter); CSharp_StopPlayingID__SWIG_1(id, 50); }
            Check(name + " comes to an end", Ends(20));
            Go(60); CSharp_StopOutputCapture(); Go(60);
            byte[] b = null;
            for (var tries = 0; b == null; tries++) try { b = File.ReadAllBytes(path); } catch (IOException) { if (tries > 50) throw; Go(50); }   // it is written on another thread
            sCut = Loudness.Cut(b); sTones = Tones(b); return Loudness.Of(b);
        }
        static double sCut; static double[] sTones;   // of what was played last

        // How much of it is below 300 Hz, in the band of a radio, and above 4000 Hz: each in dB, next to the whole.
        static double[] Tones(byte[] b)
        {
            int channels = 0, bits = 0; const int many = 2048;
            for (var at = 12; at + 8 <= b.Length;)
            {
                var name = Encoding.ASCII.GetString(b, at, 4); var size = BitConverter.ToInt32(b, at + 4); at += 8;
                if (name == "fmt ") { channels = BitConverter.ToUInt16(b, at + 2); bits = BitConverter.ToUInt16(b, at + 14); }
                if (name != "data") { at += size; continue; }
                int frame = channels * bits / 8, frames = (b.Length - at) / frame; var sums = new double[3];
                for (var from = 0; from + many <= frames; from += many)
                {
                    double[] x = new double[many], y = new double[many];
                    for (var i = 0; i < many; i++) { var o = at + (from + i) * frame; x[i] = (bits == 32 ? BitConverter.ToSingle(b, o) : BitConverter.ToInt16(b, o) / 32768.0) * (0.5 - 0.5 * Math.Cos(2 * Math.PI * i / many)); }
                    Waves(x, y); for (var i = 1; i < many / 2; i++) { var hz = i * 48000.0 / many; sums[hz < 300 ? 0 : hz <= 4000 ? 1 : 2] += x[i] * x[i] + y[i] * y[i]; }
                }
                var all = Math.Max(1e-12, sums.Sum()); return sums.Select(s => 10 * Math.Log10(Math.Max(1e-9, s / all))).ToArray();
            }
            throw new InvalidDataException("the recording is empty");
        }

        // The usual way to take a sound apart into its tones.
        static void Waves(double[] x, double[] y)
        {
            for (int i = 1, j = 0; i < x.Length; i++) { var bit = x.Length >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { var was = x[i]; x[i] = x[j]; x[j] = was; } }   // y is still empty
            for (var size = 2; size <= x.Length; size *= 2)
                for (var k = 0; k < size / 2; k++)
                {
                    double c = Math.Cos(2 * Math.PI * k / size), d = -Math.Sin(2 * Math.PI * k / size);
                    for (int a = k, b = k + size / 2; a < x.Length; a += size, b += size) { double u = c * x[b] - d * y[b], v = c * y[b] + d * x[b]; x[b] = x[a] - u; y[b] = y[a] - v; x[a] += u; y[a] += v; }
                }
        }

        static void Near(string what, double is_, double should, double by) => Check(what, Math.Abs(is_ - should) <= by, is_.ToString("F1") + " dB instead of " + should.ToString("F1"));
        static void Silent(string what, double[] heard) => Check(what, heard.Max() < -80, heard.Max().ToString("F1") + " dB");

        static string Banks(string data) => Path.Combine(data, @"StreamingAssets\Audio\GeneratedSoundBanks\Windows");

        static void TheirBanks(string data)
        {
            foreach (var bank in new[] { "SFX_MUS_EventsAndStructures", "SFX_Media_Player", "SFX_Media_Default", "Speech" })
            {
                var said = Load(File.ReadAllBytes(Path.Combine(Banks(data), bank + ".bnk")));
                Check("the game's " + bank + " loads", said == 1, "it says " + said);
            }
            File.Copy(Path.Combine(Banks(data), LineHiss), Path.Combine(mInto, LineHiss), true);
        }

        // ---- Cries of pain: the game's own recordings, which our bank only points at

        static VoiceTakes CryBank(string data, CryCut[] single = null)
        {
            Dictionary<uint, GameTake> found; using (var list = new StreamReader(Path.Combine(Banks(data), GameTakes.List))) found = VoiceTakes.Named(list);
            foreach (var one in GameTakes.Banks) using (var file = File.OpenRead(Path.Combine(Banks(data), one))) GameTakes.Measure(file, found);
            Check("the game's list has cries", found.Count > 300 && found.Values.All(t => t.Seconds > 0.1f && t.Seconds < 10), found.Count + " of them, " + found.Values.Count(t => t.Seconds <= 0) + " in no bank");
            var voices = new VoiceTakes(found.Values, null, null, single); var lost = VoiceTakes.Never.Where(n => !found.ContainsKey(n)).ToArray(); Check("every recording that is never used is one of these", lost.Length == 0, string.Join(", ", lost));
            var gone = CryCuts.Screams.Concat(CryCuts.Single).Where(c => !found.TryGetValue(c.Id, out var take) || VoiceTakes.Never.Contains(c.Id) || take.Only(c) == null).ToArray(); Check("every single cry is in one of the game's recordings", gone.Length == 0, string.Join(", ", gone.Select(c => c.Id + " " + c)));
            Check("no cry has a recording of the game's processor", voices.Voices().All(v => v.Theirs.Kind != "death_processor"));
            Console.WriteLine("     the screams of each voice, in seconds: " + string.Join(" | ", Enumerable.Range(0, 4).Select(v => string.Join(" ", voices.Of(v, Uttered.Scream, 0).Select(t => t.Seconds.ToString("F1"))))));
            // Two at least: the same one never comes twice in a row.
            foreach (var what in Utter.All) for (var voice = 0; voice < 4; voice++) for (var half = 0; half < (what == Uttered.Choke ? 2 : 1); half++) Check(what + " of voice " + (voice + 1) + " has enough recordings", voices.Of(voice, what, half).Length >= 2, voices.Of(voice, what, half).Length + " of them");
            var bank = SoundBank.Make(VoiceTakes.Bank, new KeyValuePair<string, Wave>[0], voices.Voices()); Ours(Ids(bank)); var said = Load(bank);
            Check("the bank of cries, " + bank.Length + " bytes, loads", said == 1, "it says " + said); return voices;
        }

        static void Cries(string data)
        {
            var voices = CryBank(data); Place(0, 0, 0.5f); Air(false); var loud = new List<string>(); var radios = new Dictionary<Uttered, double>();
            foreach (var what in Utter.All)
            {
                double own = -120, radio = -120;
                for (var voice = 0; voice < 4; voice++)
                {
                    var take = voices.Of(voice, what, 0).OrderBy(t => t.Seconds).First();   // the shortest, to wait less
                    double here = Play(VoiceTakes.Event(take, true)).Max(), cutHere = sCut, there = Play(VoiceTakes.Event(take, false)).Max(); own = Math.Max(own, here); radio = Math.Max(radio, there);
                    Check(what + " of voice " + (voice + 1) + " is heard in one's own helmet", here > -60, here.ToString("F1") + " dB, take " + take.Id); Check("and over the radio", there > -60, there.ToString("F1") + " dB, take " + take.Id);
                    Check(what + " of voice " + (voice + 1) + " isn't cut off flat", cutHere < 0.05 && sCut < 0.05, cutHere.ToString("F2") + "% of it, and over the radio " + sCut.ToString("F2") + "%, take " + take.Id);
                }
                loud.Add(what + " " + own.ToString("F0") + "/" + radio.ToString("F0")); radios[what] = radio;
            }
            foreach (var soft in new[] { Uttered.Moan, Uttered.Faint }) Check(soft + " is softer over the radio than a scream", radios[soft] < radios[Uttered.Scream] - 1, radios[soft].ToString("F1") + " dB, and a scream " + radios[Uttered.Scream].ToString("F1"));
            // Only the stretch is heard: it is as long as it should be, and what comes before and after it in the recording isn't there
            foreach (var take in Enumerable.Range(0, 4).SelectMany(v => new[] { voices.Of(v, Uttered.Scream, 0).First(), voices.Of(v, Uttered.Struck, 0).First(t => t.Cut != null) }))
            {
                var heard = Exact(VoiceTakes.Event(take, true)); var last = Array.FindLastIndex(heard, x => Math.Abs(x) > 0.0005f) / 48000f; Check("only " + take.Seconds.ToString("F2") + " s are heard of the cry " + VoiceTakes.Name(take), last < take.Seconds + 0.06f && last > take.Seconds - 0.2f, last.ToString("F2") + " s");
            }
            Filters(voices); Air(true); Console.WriteLine("     cries, the loudest of the four voices in dB, own/radio: " + string.Join(", ", loud));
        }

        // The filter of the radio has to arrive: the same cry through each of them loses its lows and highs, the more the stronger it is. Always with the same two screams, which have some to lose: 552960375 has hardly any to begin with.
        static void Filters(VoiceTakes voices)
        {
            foreach (var name in new[] { "231044546_6-67", "1050645407_249-326" })
            {
                var take = Enumerable.Range(0, 4).SelectMany(v => voices.Of(v, Uttered.Scream, 0)).FirstOrDefault(t => VoiceTakes.Name(t) == name); Check("the scream " + name + ", by which the filters are judged, is one of ours", take != null); if (take == null) continue; var voice = take.Voice; var said = new List<string>(); var tones = new double[RadioFilter.Many][]; var loud = new double[RadioFilter.Many];
                for (var strong = 0; strong < RadioFilter.Many; strong++) { loud[strong] = Play(VoiceTakes.Event(take, false, strong)).Max(); tones[strong] = sTones; said.Add(strong + ": " + loud[strong].ToString("F1") + " dB, lows " + sTones[0].ToString("F0") + ", band " + sTones[1].ToString("F1") + ", highs " + sTones[2].ToString("F0")); }
                Console.WriteLine("     the scream of voice " + (voice + 1) + " through each filter: " + string.Join("; ", said));
                Check("the crew's filter arrives, voice " + (voice + 1), tones[1][0] < tones[0][0] - 2 || tones[1][2] < tones[0][2] - 2, string.Join("; ", said));
                foreach (var strong in new[] { RadioFilter.Helmet, RadioFilter.Bad }) Check("filter " + strong + " leaves the band of a radio, voice " + (voice + 1), tones[strong][0] < -14 && tones[strong][2] < -14 && tones[strong][0] < tones[0][0] && tones[strong][2] < tones[0][2] - 6, string.Join("; ", said));
            }
            // And it stays about as loud. Not with the screams: each has a loudness of its own for the usual filter and another for one's own helmet, which the clear way has too, so between those two they differ by what the owner's screams differ.
            // Burns have none. A filter lifts one recording by 5 dB and lowers another by 3, so it goes by the middle of eight.
            var burns = Enumerable.Range(0, 4).SelectMany(v => { var some = voices.Of(v, Uttered.Burnt, 0).OrderBy(t => t.Seconds).ToArray(); return new[] { some[0], some[some.Length - 1] }; }).ToArray(); var each = new double[RadioFilter.Many][];
            for (var strong = 0; strong < RadioFilter.Many; strong++) { each[strong] = burns.Select(t => Play(VoiceTakes.Event(t, false, strong)).Max()).ToArray(); Console.WriteLine("     eight burns through filter " + strong + ": " + each[strong].Average().ToString("F1") + " dB, " + string.Join(" ", each[strong].Select(d => d.ToString("F0")))); }
            for (var strong = 1; strong < RadioFilter.Many; strong++) Near("filter " + strong + " leaves burns about as loud", each[strong].Average(), each[0].Average(), 3);
            // The screams are all as loud through the usual one, in a ship, which is how their numbers were measured (docs\dying.md).
            InShip(); Air(false); var screams = new List<string>();
            for (var voice = 0; voice < 4; voice++) { var take = voices.Of(voice, Uttered.Scream, 0).OrderBy(t => t.Seconds).First(); double db = Play(VoiceTakes.Event(take, false)).Max(), again = Play(VoiceTakes.Event(take, false)).Max(); screams.Add(db.ToString("F1")); Near("the scream " + VoiceTakes.Name(take) + " is as loud over the radio as the others", db, -21, 1.5); Near("and as loud the next time", again, db, 0.5); }
            Console.WriteLine("     a scream of each voice over the radio, in a ship: " + string.Join(", ", screams) + " dB");
        }

        // The game's own click and hiss of an open line: they are heard in a ship, and end with the other click.
        const string LineHiss = "303043706.wem";   // of the open line: the game reads it from a file of its own while it plays, and the engine looks for it where our recordings go
        const string LineOpens = "speFX_weaver_startTalking", LineCloses = "speFX_weaver_stopTalking", LineDead = "speFX_callDisconnect";   // as in Cries.cs
        static void InShip() => CSharp_SetState__SWIG_0(SoundBank.Hash("Main_Flow"), SoundBank.Hash("Level"));

        static void Line()
        {
            InShip(); Air(false); var opens = Play(LineOpens, stopAfter: 100).Max(); var hiss = Play(LineOpens, stopAfter: 1500).Max();
            Check("the line can be heard as it opens", opens > -70, opens.ToString("F1") + " dB");
            CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineOpens), Body); Go(3000); Check("its hiss goes on", Playing() == 1);
            CSharp_StartOutputCapture("hiss.wav"); Go(700); CSharp_StopOutputCapture(); CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineCloses), Body); Check("until the line closes", Ends(3));
            var closes = Play(LineCloses).Max(); Check("which is heard as well", closes > -70, closes.ToString("F1") + " dB"); var dead = Play(LineDead).Max(); Check("and a line that goes dead", dead > -70, dead.ToString("F1") + " dB");
            Console.WriteLine("     the line: it opens with " + opens.ToString("F1") + " dB, hisses with " + hiss.ToString("F1") + " and later with " + Loudness.Of(File.ReadAllBytes(Path.Combine(mInto, "hiss.wav"))).Max().ToString("F1") + ", closes with " + closes.ToString("F1") + " and goes dead with " + dead.ToString("F1"));
        }

        // For the owner's ear, one file for each filter: a scream and a groan. The last one: somebody two metres away is cut in two, with air around, and their scream is cut off after a second.
        static void Samples(string data, uint number)
        {
            var voices = CryBank(data); InShip(); Air(true); Place(1, 0, 2); CSharp_SetObjectPosition(End, new V(1, 0, 2), new V(0, 0, 1), new V(0, 1, 0));
            GameTake scream = (number == 0 ? voices.Of(0, Uttered.Scream, 0).OrderBy(t => t.Seconds).Last() : Utter.All.SelectMany(w => Enumerable.Range(0, 4).SelectMany(v => voices.Of(v, w, 0))).First(t => t.Id == number)), groan = voices.Of(scream.Voice, Uttered.Groan, 0).OrderBy(t => t.Seconds).ElementAt(1);
            void open(int strong) { if (strong == RadioFilter.Clear) return; CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineOpens), Wire); Make(120); }
            for (var strong = 0; strong < RadioFilter.Many; strong++)
            {
                var file = "radio-" + strong + ".wav"; File.Delete(Path.Combine(mInto, file)); CSharp_StartOutputCapture(file); Make(150);
                foreach (var take in new[] { scream, groan })
                {
                    open(strong); CSharp_PostEvent__SWIG_3(SoundBank.Hash(VoiceTakes.Event(take, false, strong)), Body); Check(file + " goes on", Ends(20));
                    if (strong != RadioFilter.Clear) CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineCloses), Wire); Make(700);
                }
                CSharp_StopOutputCapture(); Make(200); Console.WriteLine("Kept " + file);
            }
            File.Delete(Path.Combine(mInto, "saw.wav")); CSharp_StartOutputCapture("saw.wav"); Make(150);
            foreach (var what in new[] { Heard.Cut, Heard.Burst, Heard.Break, Heard.Tear }) CSharp_PostEvent__SWIG_3(SoundBank.Hash(SoundList.Event(SoundList.Take(what, false, 1), false)), Body);
            var sizzle = CSharp_PostEvent__SWIG_3(SoundBank.Hash(SoundList.Event(SoundList.Take(Heard.Sizzle, false, 1), false)), End); open(RadioFilter.Usual);
            var screaming = CSharp_PostEvent__SWIG_3(SoundBank.Hash(VoiceTakes.Event(scream, false)), Body); var began = Made; var screams = true;
            for (float gone = 0; gone < 10; gone = Made - began)
            {
                CSharp_SetGameObjectOutputBusVolume(End, ulong.MaxValue, Glow(gone) * Sizzles); Make(20);
                if (screams && gone > Utter.CutAt(0, true, 0, scream.Seconds, 1)) { screams = false; CSharp_StopPlayingID__SWIG_1(screaming, 20); CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineCloses), Wire); CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineDead), Wire); }
            }
            CSharp_StopPlayingID__SWIG_1(sizzle, 200); Make(500); CSharp_StopOutputCapture(); Make(200); Console.WriteLine("Kept saw.wav");
        }

        // The game's own beside ours: how loud each is in dB, and how much of it is cut off flat. The longest of each voice.
        static void Compare(string data)
        {
            var voices = CryBank(data); Air(false);
            foreach (var name in new[] { "grunt_flame_major", "grunt_gen_major", "grunt_electric_major", "grunt_cryo_major", "grunt_gen_medium", "grunt_gen_minor", "exertion_breath_panic_os" }) Row("the game's " + name, n => "vo_player_" + name);
            foreach (var what in Utter.All) foreach (var own in new[] { true, false }) Row("ours, " + what + (own ? ", own" : ", radio"), v => VoiceTakes.Event(voices.Of(v, what, 0).OrderBy(t => t.Seconds).Last(), own));
        }

        // Three recordings of each cry in all four voices, clear and through one filter of the radio, in dB.
        static void Levels(string data, int way)
        {
            var voices = CryBank(data); Place(0, 0, 0.5f); Air(false);
            foreach (var what in Utter.All)
            {
                var all = new[] { new List<double>(), new List<double>() }; var said = new List<string>();
                for (var voice = 0; voice < 4; voice++)
                {
                    var some = voices.Of(voice, what, 0).OrderBy(t => t.Seconds).ToArray(); var takes = new[] { 0, some.Length / 2, some.Length - 1 }.Distinct().Select(i => some[i]).ToArray(); var here = new string[2];
                    for (var i = 0; i < 2; i++) { var dbs = takes.Select(t => Play(VoiceTakes.Event(t, false, i == 0 ? RadioFilter.Clear : way)).Max()).ToArray(); all[i].AddRange(dbs); here[i] = string.Join(" ", dbs.Select(d => d.ToString("F0"))); }
                    said.Add(here[0] + " / " + here[1]);
                }
                Console.WriteLine("  " + what + ", clear / filter " + way + ": loudest " + all[0].Max().ToString("F0") + " / " + all[1].Max().ToString("F0") + ", middle " + all[0].OrderBy(d => d).ElementAt(all[0].Count / 2).ToString("F0") + " / " + all[1].OrderBy(d => d).ElementAt(all[1].Count / 2).ToString("F0") + ". By voice: " + string.Join("; ", said));
            }
        }

        static void Row(string what, Func<int, string> name) => Console.WriteLine("  " + what + ": " + string.Join(", ", Enumerable.Range(0, 4).Select(n => { var db = Play(name(n)).Max(); return db.ToString("F0") + " (" + sCut.ToString("F1") + "%)"; })));

        // One file for each voice, and each way of hearing it: two takes of everything, in the order of the list.
        static void Listen(string data)
        {
            var voices = CryBank(data);
            foreach (var own in new[] { true, false })
                for (var voice = 0; voice < 4; voice++)
                {
                    var file = "voice-" + (voice + 1) + (own ? "-own" : "-radio") + ".wav"; File.Delete(Path.Combine(mInto, file)); var said = new List<string>(); CSharp_StartOutputCapture(file); Make(100);
                    foreach (var what in Utter.All)
                    {
                        var many = what == Uttered.Choke ? Utter.Breaths : 2;
                        for (var n = 0; n < many; n++)
                        {
                            var some = voices.Of(voice, what, n).OrderBy(t => t.Seconds).ToArray(); var take = what == Uttered.Choke ? some[n % some.Length] : some[n == 0 ? some.Length / 2 : some.Length - 1];
                            CSharp_PostEvent__SWIG_3(SoundBank.Hash(VoiceTakes.Event(take, own)), Body); said.Add(what + " " + take.Seconds.ToString("F1") + " s"); Check(file + " goes on", Ends(20)); if (what != Uttered.Choke) Make(500);
                        }
                    }
                    CSharp_StopOutputCapture(); Make(200); Console.WriteLine("Kept " + file + ": " + string.Join(", ", said));
                }
        }

        // ---- The single cries in the recordings (CryCuts.cs)

        // One event as it leaves the engine, from its very first sample on: a mark that can hardly be heard begins with it.
        static bool sMark;
        static float[] Exact(string name)
        {
            if (!sMark) { sMark = true; var mark = new byte[960]; mark[0] = 200; var said = Load(SoundBank.Make("ShipCoopMark", new[] { new KeyValuePair<string, Wave>("mark", new Wave { Rate = 48000, Pcm = mark }) }, new[] { new BankVoice { Event = "shipcoop_mark", Of = "mark", Bus = SoundBank.PlayerBus } })); Check("the mark loads", said == 1, "it says " + said); }
            var path = Path.Combine(mInto, "exact.wav"); File.Delete(path); CSharp_StartOutputCapture("exact.wav"); Go(30);
            CSharp_PostEvent__SWIG_3(SoundBank.Hash("shipcoop_mark"), Body); Check(name + " can be played", CSharp_PostEvent__SWIG_3(SoundBank.Hash(name), Body) != 0);   // both are begun by the next RenderAudio
            Check(name + " comes to an end", Ends(20)); Go(60); CSharp_StopOutputCapture(); Go(60);
            byte[] b = null; for (var tries = 0; b == null; tries++) try { b = File.ReadAllBytes(path); } catch (IOException) { if (tries > 50) throw; Go(50); }
            var x = Left(b); var from = Array.FindIndex(x, v => v != 0); return from < 0 ? new float[0] : x.Skip(from).ToArray();
        }

        static float[] Left(byte[] b)
        {
            int channels = 0, bits = 0;
            for (var at = 12; at + 8 <= b.Length;)
            {
                var name = Encoding.ASCII.GetString(b, at, 4); var size = BitConverter.ToInt32(b, at + 4); at += 8;
                if (name == "fmt ") { channels = BitConverter.ToUInt16(b, at + 2); bits = BitConverter.ToUInt16(b, at + 14); }
                if (name != "data") { at += size; continue; }
                var x = new float[(b.Length - at) / (channels * bits / 8)]; for (var i = 0; i < x.Length; i++) { var o = at + i * channels * bits / 8; x[i] = bits == 32 ? BitConverter.ToSingle(b, o) : BitConverter.ToInt16(b, o) / 32768f; }
                return x;
            }
            return new float[0];
        }

        struct Cry { public int From, To, Most; public double Db; }   // in hundredths of a second

        // Two peaks are two cries when it gets 12 dB softer between them. A breath between two is louder than one would think, so a fixed limit leaves some of them together.
        static List<Cry> CriesIn(float[] x)
        {
            const double dip = 12, soft = 15, edge = 26;   // dB: how much softer than the loudest a cry may be, and where one begins and ends, below its own peak
            const int step = 480; var many = x.Length / step; var power = new double[many]; var db = new double[many];
            for (var i = 0; i < many; i++) { int from = Math.Max(0, i * step - step / 2), to = Math.Min(x.Length, i * step + step * 3 / 2); for (var k = from; k < to; k++) power[i] += x[k] * x[k]; power[i] /= to - from; }
            for (var i = 0; i < many; i++) { double sum = 0; var n = 0; for (var k = Math.Max(0, i - 1); k <= Math.Min(many - 1, i + 1); k++) { sum += power[k]; n++; } db[i] = 10 * Math.Log10(sum / n + 1e-10); }
            var found = new List<Cry>();
            for (var i = 0; i < many;)
            {
                var top = i; while (top + 1 < many && db[top + 1] >= db[top]) top++; var end = top; while (end + 1 < many && db[end + 1] < db[end]) end++;
                found.Add(new Cry { From = i, To = end, Most = top, Db = db[top] }); if (end + 1 >= many) break; i = end == i ? end + 1 : end;
            }
            while (found.Count > 1)
            {
                var least = Enumerable.Range(0, found.Count - 1).Select(i => (I: i, Db: Math.Min(found[i].Db, found[i + 1].Db) - db[found[i].To])).OrderBy(d => d.Db).First(); if (least.Db >= dip) break;
                Cry a = found[least.I], b = found[least.I + 1], louder = a.Db >= b.Db ? a : b; found[least.I] = new Cry { From = a.From, To = b.To, Most = louder.Most, Db = louder.Db }; found.RemoveAt(least.I + 1);
            }
            var loudest = found.Count == 0 ? 0 : found.Max(c => c.Db);
            return found.Where(c => c.Db > loudest - soft).Select(c =>
            {
                int from = c.Most, to = c.Most; while (from > c.From && db[from - 1] >= c.Db - edge) from--; while (to < c.To && db[to + 1] >= c.Db - edge) to++;
                return new Cry { From = Math.Max(0, from - 1), To = Math.Min(many, to + 2), Most = c.Most, Db = c.Db };
            }).ToList();
        }

        static void Cuts(string data)
        {
            const int enough = 30, most = 3; const double quiet = 10;   // hundredths of a second; of one recording; dB below the loudest in it
            var voices = CryBank(data, new CryCut[0]); Place(0, 0, 0.5f); Air(false); var rows = new SortedDictionary<uint, string>(); int all = 0, cries = 0;
            foreach (var take in Utter.All.Where(w => w != Uttered.Scream && Utter.Single(w)).SelectMany(w => Enumerable.Range(0, 4).SelectMany(v => voices.Of(v, w, 0))).GroupBy(t => t.Id).Select(g => g.First()))
            {
                all++; var some = CriesIn(Exact(VoiceTakes.Event(take, true))); if (some.Count < 2) continue;
                var loud = some.Where(c => c.Db >= some.Max(o => o.Db) - quiet).ToArray(); var good = loud.Where(c => c.To - c.From >= enough).ToArray(); if (good.Length == 0) good = loud.OrderByDescending(c => c.To - c.From).Take(1).ToArray();
                good = good.OrderByDescending(c => c.To - c.From).Take(most).OrderBy(c => c.From).ToArray(); cries += good.Length; rows[take.Id] = take.Id + " " + string.Join(" ", good.Select(c => c.From + "-" + c.To)) + ";";
            }
            var line = ""; foreach (var row in rows.Values) { if (line.Length + row.Length > 210) { Console.WriteLine("            " + line); line = ""; } line += (line == "" ? "" : " ") + row; } Console.WriteLine("            " + line);
            Console.WriteLine(rows.Count + " of " + all + " recordings have more than one cry: " + cries + " single ones");
            // The screams are from any kind, and a person has looked at each: here is what there is in them
            foreach (var one in CryCuts.Screams.GroupBy(c => c.Id)) Console.WriteLine("  scream " + one.Key + ": has " + string.Join(" ", one) + ", and in it are " + string.Join(" ", CriesIn(Exact("shipcoop_cry_" + one.Key + "_own")).Select(c => c.From + "-" + c.To + " (" + c.Db.ToString("F0") + " dB)")));
        }

        static void Singles(string data, CryCut[] others)
        {
            var voices = CryBank(data, others.Length > 0 ? others : null); InShip(); Air(false);
            var takes = Enumerable.Range(0, 4).SelectMany(v => voices.Of(v, Uttered.Scream, 0)).Concat(Utter.All.Where(Utter.Single).SelectMany(w => Enumerable.Range(0, 4).SelectMany(v => voices.Of(v, w, 0))).Where(t => t.Cut != null && others.Contains(t.Cut))).GroupBy(VoiceTakes.Name).Select(g => g.First()).ToArray();
            foreach (var take in takes)
            {
                Make(1500);   // the game turns one's own sounds down by 4 dB while somebody speaks, and for a second after that
                double own = Play(VoiceTakes.Event(take, true), keep: "cry-" + VoiceTakes.Name(take) + "-own.wav").Max(), clear = Play(VoiceTakes.Event(take, false, RadioFilter.Clear)).Max(), radio = Play(VoiceTakes.Event(take, false)).Max(), cut = sCut;
                var file = "cry-" + VoiceTakes.Name(take) + "-radio.wav"; File.Delete(Path.Combine(mInto, file)); CSharp_StartOutputCapture(file); Make(60);   // with the click and the hiss of the line, as the others hear it
                CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineOpens), Wire); Make(120); CSharp_PostEvent__SWIG_3(SoundBank.Hash(VoiceTakes.Event(take, false)), Body); Check(file + " ends", Ends(20)); CSharp_PostEvent__SWIG_3(SoundBank.Hash(LineCloses), Wire); Make(500); CSharp_StopOutputCapture(); Make(200);
                Console.WriteLine("  voice " + (take.Voice + 1) + ", " + take.Kind + " " + VoiceTakes.Name(take) + ", " + take.Seconds.ToString("F2") + " s: own " + own.ToString("F1") + ", radio without a filter " + clear.ToString("F1") + ", with it " + radio.ToString("F1") + " dB, " + cut.ToString("F2") + "% cut off flat");
            }
        }

        // How hot a cut still is, about as the game has it for its own (ScorchGlowAsset): seconds, and from 0 to 1.
        const float Sizzles = 0.5f;   // as the usual one of the dial
        static readonly float[] sWhen = { 0, 0.5f, 2, 5, 10 }, sHot = { 0.8f, 1, 0.98f, 0.55f, 0 };
        static float Glow(float gone) { for (var i = 1; i < sWhen.Length; i++) if (gone < sWhen[i]) return sHot[i - 1] + (sHot[i] - sHot[i - 1]) * (gone - sWhen[i - 1]) / (sWhen[i] - sWhen[i - 1]); return 0; }

        // To choose which are never used (VoiceTakes.Never).
        static void Each(string data, int voice, string way)
        {
            var voices = CryBank(data, new CryCut[0]); InShip(); Air(false); var done = new HashSet<string>();   // whole recordings, except for the screams
            foreach (var what in Utter.All)
                for (var half = 0; half < (what == Uttered.Choke ? 2 : 1); half++)
                    foreach (var take in voices.Of(voice, what, half))
                    {
                        if (!done.Add(VoiceTakes.Name(take))) continue;
                        var file = what + "~" + take.Kind + "~v" + (voice + 1) + "~" + VoiceTakes.Name(take) + "~" + way + ".wav"; File.Delete(Path.Combine(mInto, file)); CSharp_StartOutputCapture(file); Go(30);
                        CSharp_PostEvent__SWIG_3(SoundBank.Hash(way == "own" ? VoiceTakes.Event(take, true) : VoiceTakes.Event(take, false, int.Parse(way))), Body); Check(file + " ends", Ends(20)); Go(way == "own" ? 60 : 350); CSharp_StopOutputCapture(); Go(30);
                    }
            Console.WriteLine("voice " + (voice + 1) + ", " + way + ": " + done.Count + " recordings");
        }

        // The game's own hiss of a suit, from its own banks. It picks one of several takes each time, up to 4 dB apart: so how loud it is here is the mean of a few.
        static void Hiss()
        {
            Func<double> loud = () => 10 * Math.Log10(Enumerable.Range(0, 8).Average(i => Math.Pow(10, Play(SoundList.Hiss, stopAfter: 500).Max() / 10)));
            Air(false); Place(0, 0, 0.5f);
            Silent("the hiss hangs on a value of the game's", Play(SoundList.Hiss, stopAfter: 500));
            CSharp_SetRTPCValue__SWIG_3(SoundBank.Hash(SoundList.HissValue), 1, Body);
            var near = loud(); Check("with that it is heard, without air as well", near > -50, near.ToString("F1") + " dB");
            Place(0, 0, 5); var away = loud(); Check("softer at 5 m", away < near - 3 && away > -80, away.ToString("F1") + " after " + near.ToString("F1") + " dB");
            Place(0, 0, 11); Silent("gone at 11 m", Play(SoundList.Hiss, stopAfter: 500));
            Console.WriteLine("     the hiss: " + near.ToString("F1") + " dB at half a metre, " + away.ToString("F1") + " dB at 5 m");
        }

        static void Plays(Dictionary<string, Wave> takes)
        {
            string own = SoundList.Event("crack-03", true), far = SoundList.Event("crack-03", false), dull = SoundList.Event("crack-dull-03", false), dullOwn = SoundList.Event("crack-dull-03", true);

            var full = Play(own);
            Check("one's own body can be heard", full[0] > -40, full[0].ToString("F1") + " dB");
            Near("and from both sides alike", full[0], full[1], 0.5);
            Set("settings_vol_sfx", 0.5f); Near("half as loud at half the effects volume", Play(own)[0], full[0] - 6, 0.3);
            Set("settings_vol_sfx", 0); Silent("silent at effects volume 0", Play(own)); Silent("somebody else's too", Play(far)); Set("settings_vol_sfx", 1);
            Set("settings_vol_master", 0); Silent("silent at master volume 0", Play(own)); Set("settings_vol_master", 1);

            // In the world
            Place(-3, 0, 0); var left = Play(far); Check("from the left", left[0] > left[1] + 3, left[0].ToString("F1") + " and " + left[1].ToString("F1") + " dB");
            Place(3, 0, 0); var right = Play(far); Check("from the right", right[1] > right[0] + 3, right[0].ToString("F1") + " and " + right[1].ToString("F1") + " dB");
            Place(0, 0, 0.5f); var near = Play(far); Place(0, 0, 14); var third = Play(far);
            Near("8 dB softer at a third of the way", third[0], near[0] - 8, 1.5);
            Place(0, 0, SoundList.BodyReach + 1); Silent("gone beyond its reach", Play(far));
            CSharp_SetScalingFactor(Body, 2); var stretched = Play(far); Check("a reach can be stretched for one source", stretched[0] > -60, stretched[0].ToString("F1") + " dB"); CSharp_SetScalingFactor(Body, 1);
            Place(0, 0, 0.5f); CSharp_SetGameObjectOutputBusVolume(Body, ulong.MaxValue, 0.5f); Near("the player's own setting for others halves it", Play(far)[0], near[0] - 6, 0.6); CSharp_SetGameObjectOutputBusVolume(Body, ulong.MaxValue, 1);

            // Without air
            var dullAir = Play(dull);
            Air(false);
            Silent("somebody else's body is silent without air", Play(far));
            Near("the dull copy isn't", Play(dull)[0], dullAir[0], 0.6);
            Near("and is as much quieter as decided", dullAir[0], near[0] - SoundList.DullQuieter, 2.5);
            Near("one's own is heard without air as well", Play(own)[0], full[0], 0.6);
            Near("its dull copy too", Play(dullOwn)[0], full[0] - SoundList.DullQuieter, 2.5);
            Place(0, 0, SoundList.DullReach + 1); Silent("the dull copy ends sooner", Play(dull));
            Place(0, 0, 0.5f); Air(true);
            Near("and with air again all is as before", Play(far)[0], near[0], 0.6);

            // Those that go on until they are stopped
            foreach (var kind in SoundList.All.Where(k => k.Again))
            {
                var take = SoundList.Take(kind.Is, false, 1);
                var id = CSharp_PostEvent__SWIG_3(SoundBank.Hash(SoundList.Event(take, true)), Body);
                Go(50); CSharp_SeekOnEvent__SWIG_11(SoundBank.Hash(SoundList.Event(take, true)), Body, 0.95f);   // close to its end, to wait less
                Go((int)(takes[take].Seconds * 50) + 500);
                Check(kind.Is + " goes on after its " + takes[take].Seconds.ToString("F1") + " s", Playing() == 1);
                CSharp_StopPlayingID__SWIG_1(id, 50);
                Check(kind.Is + " can be stopped", Ends(10));
            }

            // And every other one: it starts, and it ends
            var said = new List<string>();
            foreach (var voice in SoundList.Voices(takes.Keys)) { var id = CSharp_PostEvent__SWIG_3(SoundBank.Hash(voice.Event), Body); if (id == 0) said.Add(voice.Event); else CSharp_StopPlayingID__SWIG_1(id, 0); Go(1); }
            Check("every event can be played", said.Count == 0, string.Join(", ", said));
            Check("and stopped", Ends(20));
        }
    }
}
