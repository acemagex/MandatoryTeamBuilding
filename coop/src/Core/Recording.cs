// For measuring afterwards: where players and moving groups were on this PC, and when, in session time. Whatever this PC
// decides about is marked as true, the rest as shown. Test\Score.cs puts the recordings of two PCs side by side. No game code here.
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace ShipCoop
{
    public sealed class Recording : IDisposable
    {
        public const string First = "Ship co-op recording 1";
        public const double Every = 0.02, Longest = 1200;  // seconds between two looks, and in all: about 100 MB with 20 groups moving

        readonly StreamWriter mOut;
        readonly StringBuilder mLine = new StringBuilder(200);
        double mNext, mBegan = double.NaN;
        public readonly string Path;
        public bool Full { get; private set; }

        public Recording(string file, int player, string version)
        {
            Path = file;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
            mOut = new StreamWriter(file, false, new UTF8Encoding(false), 1 << 16);
            mOut.WriteLine(First + ", player " + player + ", version " + version);
            mOut.WriteLine("time,what,true,x,y,z,qx,qy,qz,qw");
        }

        // Whether it is time to look again.
        public bool Due(double time)
        {
            if (double.IsNaN(mBegan)) mBegan = time;
            if (Full || time < mNext) return false;
            if (time - mBegan > Longest) { Full = true; mOut.Flush(); return false; }
            mNext = time + Every;
            return true;
        }

        public static string Player(int player) { return "P" + player; }
        public static string Group(ulong part) { return "G" + part.ToString("x"); }

        public void Add(double time, string what, bool own, Vec at, double qx, double qy, double qz, double qw)
        {
            mLine.Length = 0;
            Put(time, "F4"); mLine.Append(what).Append(own ? ",1," : ",0,");
            Put(at.X, "F4"); Put(at.Y, "F4"); Put(at.Z, "F4"); Put(qx, "F5"); Put(qy, "F5"); Put(qz, "F5"); Put(qw, "F5");
            mLine.Length--;
            mOut.WriteLine(mLine);
        }

        // What isn't as usual from here on, or nothing. Three columns: whoever reads the places leaves such a line out.
        public void Values(double time, string changed) { mOut.WriteLine(time.ToString("F4", CultureInfo.InvariantCulture) + ",values," + changed); }

        void Put(double value, string how) { mLine.Append(value.ToString(how, CultureInfo.InvariantCulture)).Append(','); }

        public void Dispose() { mOut.Dispose(); }
    }
}
