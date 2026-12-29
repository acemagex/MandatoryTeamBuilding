// Reads the untouched downloads. Each is compared with its SHA-256 first: the numbers in Cuts.cs are only right for these files.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ShipCoop
{
    sealed class Original { public double[] X; public int Rate; }

    sealed class Originals
    {
        // The numbers of docs\design\sound-and-ui-sounds.md.
        static readonly Dictionary<int, string[]> sFiles = new Dictionary<int, string[]>
        {
            { 1, new[] { @"01-bone-breaks\wet_breaks.zip", "56c1690b3f6dc231c5e5ea6f651182ecb8f0a43a087f3c864d6f8dc9ec5280cd" } },
            { 2, new[] { "02-body-crushed.wav", "615d0c4c30c4dd284c6dd8b6faeabca2aec3805f8e4f7d861c0e532af88c5e1f" } },
            { 3, new[] { "03-flesh-cut.wav", "31417232ecb1a0a687819c82643fa9c110c3dd10eaf43a0b8d728e4ae0fdaf92" } },
            { 4, new[] { @"04-limb-torn-off\rippingintomeat_0.mp3", "709f1e5be9774d2d4cb141a09b8bffc5995af7c36474e1883899a7e94f7f0fa1" } },
            { 5, new[] { "05-flesh-burns.wav", "cfd402c937872f0d248d888f4cf2fb0cd76da51cd20f6a7d5da8b626ab85ce7e" } },
            { 6, new[] { "06-blood-spurts.wav", "2ae0ad7492560376ba59ed660f569e2a3183ca7956bd32084c4f2cbb40c221fe" } },
            { 7, new[] { @"07-blood-lands\25-CC0-mud-sfx.zip", "3f3dccc202c0a010053e1775ec257d0038b69291fc10fc49e8488a9355d4cfdf" } },
            { 8, new[] { "08-body-hits-wall.wav", "9077053d768c8197e597025f341088ae3f61463df53acd37eb113b89ade7a7d1" } },
            { 9, new[] { "09-blood-boils.wav", "7e2396fc05141b51080fa4fff828da92a502e728622c662f99da62855739d93f" } },
            { 10, new[] { "10-suit-tears.wav", "7427de6e911d52a966c8a1106c160358f8703e71689637b7e86add909a8ff91e" } },
            { 11, new[] { "11-hook-on-suit.wav", "0e50253fdf24b2d5964fdc78c94e836280c9ea836b2880b80abf6bcdf8635060" } },
            { 12, new[] { "12-heart.wav", "2ac30b170e6d34460b740f057f1a4e2ad35ca287550e0ecb38f5faa790691cac" } }
        };

        readonly string mFolder, mDecoded;
        readonly Dictionary<int, byte[]> mFiles = new Dictionary<int, byte[]>();
        readonly Dictionary<string, Original> mRead = new Dictionary<string, Original>();

        // decoded: what decode.py has made of 4 and 7
        public Originals(string folder, string decoded) { mFolder = folder; mDecoded = decoded; }

        byte[] File(int sound)
        {
            if (mFiles.TryGetValue(sound, out var bytes)) return bytes;
            bytes = System.IO.File.ReadAllBytes(Path.Combine(mFolder, sFiles[sound][0]));
            using (var sha = SHA256.Create())
                if (string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2"))) != sFiles[sound][1]) throw new InvalidDataException(sFiles[sound][0] + " isn't the file that the cuts were chosen for");
            return mFiles[sound] = bytes;
        }

        // part: for the sounds that come as several files
        public Original Get(int sound, int part = 0)
        {
            var key = sound + "/" + part;
            if (mRead.TryGetValue(key, out var x)) return x;
            var file = File(sound);
            if (sound == 1)
                using (var zip = new ZipArchive(new MemoryStream(file)))
                using (var from = zip.Entries.Single(e => e.Name.EndsWith("Break " + part + ".wav")).Open())
                using (var to = new MemoryStream()) { from.CopyTo(to); file = to.ToArray(); }
            else if (sound == 4 || sound == 7) file = System.IO.File.ReadAllBytes(Path.Combine(mDecoded, sound == 4 ? "04.wav" : "07-" + part.ToString("00") + ".wav"));
            return mRead[key] = Read(file);
        }

        // WAV of 16 or 24 bits, or 32-bit floating point. Two channels become one: in all of ours they are the same.
        static Original Read(byte[] b)
        {
            int kind = 0, channels = 0, bits = 0, rate = 0;
            for (var at = 12; at + 8 <= b.Length;)
            {
                var name = Encoding.ASCII.GetString(b, at, 4);
                var size = (int)Math.Min(BitConverter.ToUInt32(b, at + 4), (uint)(b.Length - at - 8));
                at += 8;
                if (name == "fmt ")
                {
                    kind = BitConverter.ToUInt16(b, at); channels = BitConverter.ToUInt16(b, at + 2); rate = BitConverter.ToInt32(b, at + 4); bits = BitConverter.ToUInt16(b, at + 14);
                    if (kind == 0xFFFE) kind = BitConverter.ToUInt16(b, at + 24);
                }
                if (name == "data")
                {
                    if (!(kind == 1 && (bits == 16 || bits == 24) || kind == 3 && bits == 32)) throw new InvalidDataException("a WAV file of kind " + kind + " with " + bits + " bits");
                    int each = bits / 8, frame = each * channels;
                    var x = new double[size / frame];
                    for (var i = 0; i < x.Length; i++)
                        for (var c = 0; c < channels; c++)
                        {
                            var o = at + i * frame + c * each;
                            x[i] += (kind == 3 ? BitConverter.ToSingle(b, o) : bits == 16 ? BitConverter.ToInt16(b, o) / 32768.0 : ((sbyte)b[o + 2] << 16 | b[o + 1] << 8 | b[o]) / 8388608.0) / channels;
                        }
                    return new Original { X = x, Rate = rate };
                }
                at += size + (size & 1);
            }
            throw new InvalidDataException("a WAV file without samples");
        }
    }
}
