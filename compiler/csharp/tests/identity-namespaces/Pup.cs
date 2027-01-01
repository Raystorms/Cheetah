using System.Collections.Generic;
using PurrNet.Cheetah;

// A namespace whose name starts as a local's does: what is worked out once still names its types
namespace pups
{
    public enum Mood { Calm, Angry }

    public class Pup : SimulatedIdentity
    {
        public Dictionary<int, Mood> moods = new Dictionary<int, Mood>();
        public int ticks;

        [Simulate]
        void Play()
        {
            ticks++;
            if (ticks > 2 && moods.GetValueOrDefault(Next(), Mood.Angry) == Mood.Angry) ticks = 2;
        }

        int Next() { ticks++; return ticks; }
    }
}
