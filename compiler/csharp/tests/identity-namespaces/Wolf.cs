using PurrNet.Cheetah;
using Tuning;

namespace Wolves
{
    public enum Mood { Calm, Angry }

    [System.Serializable]
    public struct Bite
    {
        public float damage;
        public Mood at;
    }

    public class Wolf : SimulatedIdentity
    {
        public Stats stats;
        public Mood Mood;
        public float hunger;

        [Simulate]
        void Feel()
        {
            if (Mood == Mood.Calm && hunger > 1f) Mood = Mood.Angry;
            foreach (Bite bite in stats.bites)
                if (bite.at == Mood) hunger -= bite.damage;
            if (hunger <= 0f) Mood = Next(Mood);
        }

        static Mood Next(Mood Mood) => Mood == Mood.Angry ? Mood.Calm : Mood.Angry;
    }
}
