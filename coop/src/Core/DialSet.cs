// The host's values on their way to the others, as the body of Msg.Rules. No game code here.
using System.IO;

namespace ShipCoop
{
    // Always all that isn't as usual, and never only what has changed: so nobody can miss a step.
    public sealed class DialSet
    {
        public int[] Places = new int[0];                       // in DialList.All, from the first to the last
        public float[] Values = new float[0];

        public byte[] ToBytes(DialList list) => Wire.Write(w =>
        {
            w.Write(list.Print);
            w.Write((ushort)Places.Length);
            for (var i = 0; i < Places.Length; i++) { w.Write((ushort)Places[i]); w.Write(Values[i]); }
        });

        // Refused as a whole, before anything here has changed.
        public static DialSet From(byte[] body, DialList list) => Wire.Parse(body, r =>
        {
            // Two players always have the same list, as the login compares the builds. The stand-in player says which build it is told to.
            if (r.ReadUInt32() != list.Print) throw new InvalidDataException("Values of another list than ours. Build the tests again");
            var many = r.ReadUInt16();
            if (many > list.All.Length) throw new InvalidDataException("More values than there are");
            var set = new DialSet { Places = new int[many], Values = new float[many] };
            for (var i = 0; i < many; i++)
            {
                var place = r.ReadUInt16(); var value = r.ReadSingle();
                if (place >= list.All.Length || (i > 0 && place <= set.Places[i - 1])) throw new InvalidDataException("A value out of its place");
                if (!list.All[place].Fits(value)) throw new InvalidDataException(list.All[place].Key + " can't be " + Dial.Text(value));
                set.Places[i] = place; set.Values[i] = value;
            }
            return set;
        });
    }

    // When the host's values go to everyone: at most ten times a second while somebody turns a wheel, and the last one always.
    public sealed class DialTeller
    {
        public const double Every = 0.1;
        int mTold;
        double mAt = double.MinValue;

        public DialTeller(int number) { mTold = number; }

        public bool Due(int number, double now)
        {
            if (number == mTold || now - mAt < Every) return false;
            mTold = number; mAt = now;
            return true;
        }
    }
}
