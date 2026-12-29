// A step of the host's story is over. Every guest who is in the crew at that moment can skip it in a career of their own (Story.cs).
// No game code here, so it can be tested on its own.
using System.IO;

namespace ShipCoop
{
    public sealed class StepOver
    {
        public byte Step;     // its place in StoryBook.Steps. Both PCs have the same build, so they have the same table
        public byte Failed;   // the goals that failed, only for Industrial Action

        public StoryStep Which => StoryBook.Steps[Step];

        public byte[] ToBytes() => Wire.Write(w => { w.Write(Step); w.Write(Failed); });

        public static StepOver From(byte[] body)
        {
            var over = Wire.Parse(body, r => new StepOver { Step = r.ReadByte(), Failed = r.ReadByte() });
            if (over.Step >= StoryBook.Steps.Length || !over.Which.CanSkip) throw new InvalidDataException("No step that can be over");
            if (over.Failed > (over.Which.Marks == StoryBook.Goals ? StoryBook.Goals : 0)) throw new InvalidDataException("Bad goals");
            return over;
        }
    }
}
