using PurrNet.Cheetah;
using UnityEngine;
using UnityEngine.Tilemaps;
using static PurrNet.Cheetah.Match;

[assembly: Settings(title = "Tiles across namespaces", tickRate = 10, maxPlayers = 1)]

public struct Main : IScene { }

public static class Rules
{
    [On<Events.EarlySpawned>, With<Main>]
    static void Setup(Events.EarlySpawned spawned) => Spawn(new Caves.Miner());
}

namespace Caves
{
    public class Miner : SimulatedIdentity
    {
        public Ore ore;
        public int count;

        [Simulate]
        void Mine()
        {
            if (ore != null) count += ore.hardness;
        }
    }
}
