// The name that each player goes by in a session. No game code here, so it can be tested on its own.
//
// Names can be equal: on a home network everybody starts as "Cutter", and Steam allows it too. But a shift's pay, who comes back to it and
// what a guest keeps of it all go by the name. So the host gives each player one that is only theirs: the second Cutter is "Cutter 2". They
// have it for as long as the host's game runs, also after leaving and joining again. Who comes back is known by the key that their PC sends.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ShipCoop
{
    public sealed class PlayerNames
    {
        sealed class One { public byte[] Key; public string Asked, Name; }
        readonly List<One> mAll = new List<One>();

        // Someone who asks for another name than before gets that one, and nobody else gets the one from before: their pay is under it.
        public string Give(byte[] key, string asked)
        {
            asked = KeptPay.Clean(asked);   // as it comes out of a message
            lock (mAll)
            {
                var one = mAll.FirstOrDefault(o => o.Asked == asked && Login.Same(o.Key, key));
                if (one != null) return one.Name;
                var name = asked;
                for (var n = 2; mAll.Any(o => o.Name == name); n++)
                {
                    var end = " " + n;
                    name = KeptPay.Clean(asked.Substring(0, Math.Min(asked.Length, Wire.MaxName - end.Length)) + end);
                }
                mAll.Add(new One { Key = key, Asked = asked, Name = name });
                return name;
            }
        }

        // What hosts know this PC by. kept: a number drawn by lot, from the settings file. Somebody may copy that file to another PC, with the
        // game or the mod, and two with the same key would throw each other out. So the PC's own name goes into it, and can't be read from it.
        public static byte[] Key(string kept)
        {
            using (var sha = SHA256.Create()) return sha.ComputeHash(Encoding.UTF8.GetBytes(kept + "\n" + Environment.MachineName)).Take(16).ToArray();
        }
    }
}
