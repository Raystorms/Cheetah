// What is written outside every namespace names a type of one in full: the functions of an enum's names, what a lambda
// takes with it, what the Inspector hands a listener, a component added or looked up inside a line, what an engine's member
// is given worked out once, and the types the scenes' values are saved as.

using System;
using System.Collections.Generic;
using PurrNet.Cheetah;
using Tuning;
using UnityEngine.Events;

namespace Wolves
{
    public partial class Den : SimulatedIdentity
    {
        public event Action<int> Howled;
        public UnityEvent onWake;
        public Dictionary<Mood, Bite> answers = new Dictionary<Mood, Bite>();
        public Mood mood;
        public string said = "Angry";
        public Hour? since;
        public Den other;
        public Scar scar;
        public int ticks;

        [On<Events.Spawned>]
        void OnSpawned(Events.Spawned spawned)
        {
            Mood before = mood;
            Bite bite = new Bite { damage = 2f, at = Mood.Angry };
            Howled += loud => { if (loud > 1) mood = before; };
            Howled += loud => answers[before] = bite;
        }

        [Simulate]
        void Wake()
        {
            ticks++;
            Howled?.Invoke(ticks); // expect: PCS0923 PCS0936
            if (Enum.TryParse(said, out Mood told)) mood = told;
            said = Enum.GetName(typeof(Mood), mood);
            if (!Enum.IsDefined(typeof(Mood), said)) said = Enum.GetNames(typeof(Mood))[0];
            if (ticks > 2 && answers.GetValueOrDefault(Next(), new Bite()).damage > 1f) ticks = 2;
            if (ticks > 1) return;
            since = Hour.Dusk;
            onWake.Invoke(); // expect: PCS0920 PCS0936
            scar = Nearest().GetComponent<Scar>();
            Mark(gameObject.AddComponent<Scar>()); // expect: PCS0906
        }

        public void Meet(Den den) => other = den;

        Den Nearest() { ticks++; return other; }

        Mood Next() { ticks++; return mood; }

        static void Mark(Scar scar) => scar.depth = 3;
    }
}
