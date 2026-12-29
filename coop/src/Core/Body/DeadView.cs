// Where the dead look. A limp head looks straight ahead, past its own body, and they are to see that: their legs, or their other half as it drifts off.
using System;
using System.Collections.Generic;

namespace ShipCoop
{
    public static class DeadView
    {
        // head: how it lies there. at: what is to be seen, and what is nearer counts for more. most: degrees away from where the head looks, as far as a neck and eyes go.
        public static Q4 Toward(Q4 head, P3 eyes, List<P3> at, float most)
        {
            var sum = new P3(); foreach (var p in at) { var to = p - eyes; sum += to.Unit * (1 / Math.Max(0.5f, to.Length)); }
            return sum.Length < 1e-3f ? head : (head * Q4.Between(P3.Ahead, head.Back * sum.Unit).AtMost(most)).Unit;
        }

        // How far the view leans out of the head, ahead of the face. From the eyes themselves it would look down the neck, into a suit with nobody in it (run 132). The living
        // have their body behind the view for the same reason. Nothing at first, so that nothing jumps when they die, and all of it from 30 degrees on.
        public static float Out(Q4 head, Q4 view, float most) => most * Math.Min(1, Q4.Apart(head, view) / 30);
    }
}
