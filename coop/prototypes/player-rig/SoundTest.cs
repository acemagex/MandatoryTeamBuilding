// Spike, not shipped: loads the installed game's sound engine without the game and without any speaker, and records what our bank plays.
// SoundTest <Shipbreaker_Data> <folder to write in>
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ShipCoop
{
    static class SoundTest
    {
        const string Dll = "AkSoundEngine"; const ulong Ear = 1, Body = 2; struct V { public float X, Y, Z; public V(float x, float y, float z) { X = x; Y = y; Z = z; } }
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
        [DllImport(Dll)] static extern int CSharp_LoadBankMemoryCopy__SWIG_0(IntPtr p, uint size, out uint id);
        [DllImport(Dll)] static extern uint CSharp_PostEvent__SWIG_3(uint e, ulong o);
        [DllImport(Dll)] static extern int CSharp_SetRTPCValue__SWIG_9([MarshalAs(UnmanagedType.LPWStr)] string n, float v);
        [DllImport(Dll)] static extern int CSharp_RenderAudio__SWIG_1();
        [DllImport(Dll)] static extern int CSharp_StartOutputCapture([MarshalAs(UnmanagedType.LPWStr)] string f);
        [DllImport(Dll)] static extern int CSharp_StopOutputCapture();
        [DllImport(Dll)] static extern uint CSharp_GetMajorMinorVersion();

        static string mOut;
        static int Load(byte[] bank) { var p = Marshal.AllocHGlobal(bank.Length); Marshal.Copy(bank, 0, p, bank.Length); uint id; var r = CSharp_LoadBankMemoryCopy__SWIG_0(p, (uint)bank.Length, out id); Marshal.FreeHGlobal(p); return r; }

        static void Heard(string what, uint e)
        {
            var file = "heard.wav"; var path = Path.Combine(mOut, file); if (File.Exists(path)) File.Delete(path);
            CSharp_StartOutputCapture(file); CSharp_RenderAudio__SWIG_1(); Thread.Sleep(60);
            var playing = CSharp_PostEvent__SWIG_3(e, Body); for (var i = 0; i < 40; i++) { CSharp_RenderAudio__SWIG_1(); Thread.Sleep(10); }
            CSharp_StopOutputCapture(); CSharp_RenderAudio__SWIG_1(); Thread.Sleep(80);
            var b = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0]; double left = 0, right = 0; var data = 0; int channels = 0, bits = 0, tag = 0;
            for (var o = 12; o + 8 < b.Length;) { var name = System.Text.Encoding.ASCII.GetString(b, o, 4); var size = BitConverter.ToInt32(b, o + 4); if (name == "fmt ") { tag = BitConverter.ToUInt16(b, o + 8); channels = BitConverter.ToUInt16(b, o + 10); bits = BitConverter.ToUInt16(b, o + 22); } if (name == "data") { data = o + 8; break; } o += 8 + size; }
            if (data > 0) for (var o = data; o + channels * bits / 8 <= b.Length; o += channels * bits / 8) { Func<int, double> at = c => bits == 32 ? BitConverter.ToSingle(b, o + c * 4) : BitConverter.ToInt16(b, o + c * 2) / 32768.0; left = Math.Max(left, Math.Abs(at(0))); if (channels > 1) right = Math.Max(right, Math.Abs(at(1))); }
            Console.WriteLine(what + ": playing id " + playing + ", " + b.Length + " bytes, " + channels + " channels, peak left " + left.ToString("F4") + " right " + right.ToString("F4"));
        }

        static int Main(string[] args)
        {
            var data = args[0]; mOut = Path.GetFullPath(args[1]); Directory.CreateDirectory(mOut); SetDllDirectory(Path.Combine(data, "Plugins\\x86_64"));
            Console.WriteLine("engine " + (CSharp_GetMajorMinorVersion() >> 16) + "." + (CSharp_GetMajorMinorVersion() & 0xFFFF));
            var s = CSharp_new_AkInitializationSettings(); CSharp_AkOutputSettings_audioDeviceShareset_set(CSharp_AkInitSettings_settingsMainOutput_get(CSharp_AkInitializationSettings_initSettings_get(s)), OurBank.Hash("No_Output"));
            Console.WriteLine("start " + CSharp_Init(s)); CSharp_SetBasePath(mOut + "\\");
            Console.WriteLine("the game's Init bank " + Load(File.ReadAllBytes(Path.Combine(data, "StreamingAssets\\Audio\\GeneratedSoundBanks\\Windows\\Init.bnk"))));
            CSharp_RegisterGameObjInternal(Ear); CSharp_RegisterGameObjInternal(Body); CSharp_SetDefaultListeners(new[] { Ear }, 1); CSharp_SetObjectPosition(Ear, new V(0, 0, 0), new V(0, 0, 1), new V(0, 1, 0));
            var pcm = new short[14400]; for (var i = 0; i < pcm.Length; i++) pcm[i] = (short)(16000 * Math.Sin(i * 2 * Math.PI * 440 / 48000) * Math.Min(1, (pcm.Length - i) / 4800.0));
            var bank = OurBank.Make("ShipCoopTest", new[] { new OurSound { Name = "shipcoop_test_near", Pcm = pcm }, new OurSound { Name = "shipcoop_test_placed", Pcm = pcm, Reach = 40 } }, OurBank.PlayerBus);
            Console.WriteLine("our bank, " + bank.Length + " bytes: " + Load(bank) + " (1 is success)");
            foreach (var v in new[] { 100f, 1f, 0.5f, 0.25f, 0.1f, 0f }) { CSharp_SetRTPCValue__SWIG_9("settings_vol_sfx", v); CSharp_SetRTPCValue__SWIG_9("settings_vol_master", 100); Heard("not placed, effects volume " + v, OurBank.Hash("shipcoop_test_near")); }
            CSharp_SetRTPCValue__SWIG_9("settings_vol_sfx", 100);
            foreach (var at in new[] { new V(-2, 0, 0), new V(2, 0, 0), new V(0, 0, 15), new V(0, 0, 39), new V(0, 0, 60) }) { CSharp_SetObjectPosition(Body, at, new V(0, 0, 1), new V(0, 1, 0)); Heard("placed at x " + at.X + " z " + at.Z, OurBank.Hash("shipcoop_test_placed")); }
            CSharp_SetRTPCValue__SWIG_9("settings_vol_master", 0); CSharp_SetObjectPosition(Body, new V(0, 0, 2), new V(0, 0, 1), new V(0, 1, 0)); Heard("master volume 0", OurBank.Hash("shipcoop_test_placed"));
            CSharp_Term(); return 0;
        }
    }
}
