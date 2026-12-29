// Test only. How loud a recording of the game's sound engine is: also for BankTest.exe, which has no game.
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace ShipCoop
{
    static class Loudness
    {
        public static double Db(double x) => 20 * Math.Log10(Math.Max(x, 1e-6));

        // Whether a channel is on the left, on the right, in the middle (both) or the one for the deepest tones (neither). The game records what goes to the PC's speakers, and with 7.1 what is beside the
        // player is in the 7th and 8th channel only. The order is that of every WAV file.
        static bool Is(int channel, int channels, int side) => channels == 1 || (channels == 3 || channels > 4) && channel == 2 || !(channels > 4 && channel == 3) && channel % 2 == side;

        // How much of what can be heard is as loud as a sample can be, in %: that is where the top is cut off flat, and it sounds broken. For 16 bits.
        public static double Cut(byte[] b)
        {
            for (var at = 12; at + 8 <= b.Length;)
            {
                var size = BitConverter.ToInt32(b, at + 4); var data = Encoding.ASCII.GetString(b, at, 4) == "data"; at += 8; if (!data) { at += size; continue; }
                int cut = 0, heard = 0; for (; at + 2 <= b.Length; at += 2) { var x = Math.Abs((int)BitConverter.ToInt16(b, at)); if (x > 300) heard++; if (x > 32765) cut++; }
                return 100.0 * cut / Math.Max(1, heard);
            }
            return 0;
        }

        // The loudest moment on the left and on the right, in dB: that of the loudest speaker there. 0 is as loud as it can be, and -120 is silence.
        public static double[] Of(byte[] b)
        {
            int channels = 0, bits = 0;
            for (var at = 12; at + 8 <= b.Length;)
            {
                var name = Encoding.ASCII.GetString(b, at, 4);
                var size = BitConverter.ToInt32(b, at + 4);
                at += 8;
                if (name == "fmt ") { channels = BitConverter.ToUInt16(b, at + 2); bits = BitConverter.ToUInt16(b, at + 14); }
                if (name == "data")
                {
                    int frame = channels * bits / 8, many = (b.Length - at) / frame, h = 2400;   // 50 ms
                    var loud = new double[2];
                    for (var c = 0; c < channels; c++)
                        for (var i = 0; i + h <= many; i += h / 4)
                        {
                            var sum = 0.0;
                            for (var k = i; k < i + h; k++) { var o = at + k * frame + c * bits / 8; double v = bits == 32 ? BitConverter.ToSingle(b, o) : BitConverter.ToInt16(b, o) / 32768.0; sum += v * v; }
                            for (var side = 0; side < 2; side++) if (Is(c, channels, side)) loud[side] = Math.Max(loud[side], Math.Sqrt(sum / h));
                        }
                    return loud.Select(Db).ToArray();
                }
                at += size;
            }
            throw new InvalidDataException("the recording is empty");
        }
    }
}
