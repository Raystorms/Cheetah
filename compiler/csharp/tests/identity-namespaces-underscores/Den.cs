// `Wolves.Mood` and `Wolves_Mood` are two types, and what is written for one isn't the other's. purrc refuses the pair, as
// C would have one name for both, and says nothing else: a function given the other type would be an error beside it.

using System;
using PurrNet.Cheetah;
using static PurrNet.Cheetah.Match;

[assembly: Settings(title = "Underscores", tickRate = 10, maxPlayers = 1)]

public struct Main : IScene { }

public enum Wolves_Mood { Glad, Sad }

public static class Pack
{
    [On<Events.EarlySpawned>, With<Main>]
    static void Setup(Events.EarlySpawned spawned) => Spawn(new Den());
}

public class Den : SimulatedIdentity
{
    public Wolves_Mood wide;
    public Wolves.Mood deep;
    public string first, second;
    public Wolves_Scar wideScar;
    public Wolves.Scar deepScar;
    public Den other;
    public int ticks;

    [Simulate]
    void Wake()
    {
        first = Enum.GetName(typeof(Wolves_Mood), wide);
        second = Enum.GetName(typeof(Wolves.Mood), deep);
        if (ticks++ > 0) return;
        wideScar = Nearest().GetComponent<Wolves_Scar>();
        deepScar = Nearest().GetComponent<Wolves.Scar>();
        Widen(gameObject.AddComponent<Wolves_Scar>()); // expect: PCS0906
        Deepen(gameObject.AddComponent<Wolves.Scar>()); // expect: PCS0906
    }

    Den Nearest() { ticks++; return other; }

    static void Widen(Wolves_Scar scar) => scar.width = 3;
    static void Deepen(Wolves.Scar scar) => scar.depth = 3;
}
