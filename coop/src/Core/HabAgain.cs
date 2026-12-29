// The host has skipped a part of their story in the Hab, or it plays now. Either way their Hab loads once more, as the game goes through its lists of
// scenes only while a Hab loads. Whoever is in it with the host goes along: else that evening would only come on the host's PC.
//
// With a ship in the bay this needs nothing more, as everybody gets that ship again, together with its Hab. With an empty bay there is no ship to
// follow, so a guest's PC loads its own Hab once more (HabReload.cs).
// No game code here, so it can be tested on its own. The time comes from outside, in seconds.
using System.IO;

namespace ShipCoop
{
    public sealed class HabAgain
    {
        public bool Plays;   // the next part plays now. Otherwise it was skipped

        public byte[] ToBytes() => Wire.Write(w => w.Write((byte)(Plays ? 1 : 0)));

        public static HabAgain From(byte[] body)
        {
            var plays = Wire.Parse(body, r => r.ReadByte());
            if (plays > 1) throw new InvalidDataException("Neither skipped nor played");
            return new HabAgain { Plays = plays == 1 };
        }
    }

    // On a guest's PC: from the host's word until the Hab loads here too, or until it is clear that it doesn't have to.
    public sealed class HabWait
    {
        public const double Reads = 5;      // so long the message is there to be read before the screen goes away
        public const double Longest = 60;   // it waits for nothing longer than that: the host's evening would be over, or something went wrong there

        double mSince = -1;

        public bool On => mSince >= 0;
        public void Begin(double now) { if (!On) mSince = now; }
        public void End() { mSince = -1; }

        // Asked again and again. here: still in the host's Hab. hosts: the ship that the host is in, or 0. ours: the one that this PC is in.
        // loads: the game loads something. scene: one of the evening still goes on here. True, once: load the Hab now.
        public bool Now(bool here, int hosts, int ours, bool loads, bool scene, double now)
        {
            if (!On) return false;
            if (!here || (hosts != 0 && hosts != ours)) { End(); return false; }   // the second: that ship brings its Hab along
            var waited = now - mSince;
            if (hosts != 0 || loads) { if (waited > Longest) End(); return false; }   // the first: the host's PC says within seconds what is in the bay now
            if (waited < Reads || (scene && waited < Longest)) return false;
            End();
            return true;
        }
    }
}
