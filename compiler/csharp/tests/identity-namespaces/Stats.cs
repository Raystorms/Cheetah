// A name written for one namespace isn't the one another needs. The wolf asks for its asset's fields first, from the
// namespace their type is in, and the asset is written in its own. A field named as its enum (`Mood Mood`) hides the
// enum in Purr, where C# still tells them apart.

using PurrNet.Cheetah;
using UnityEngine;
using Wolves;
using static PurrNet.Cheetah.Match;

[assembly: Settings(title = "Names across namespaces", tickRate = 10, maxPlayers = 1)]

public struct Main : IScene { }

public static class Pack
{
    [On<Events.EarlySpawned>, With<Main>]
    static void Setup(Events.EarlySpawned spawned)
    {
        Spawn(new Wolf());
        Spawn(new Den());
        Spawn(new pups.Pup());
    }
}

namespace Tuning
{
    public enum Hour { Dawn, Dusk }

    public class Stats : ScriptableObject
    {
        public Bite[] bites;
        public Bite last;
        public Mood start;
    }
}
