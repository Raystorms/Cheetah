// A tile class in a namespace: the function that finds its row is written outside every one, and names it in full.

using UnityEngine;
using UnityEngine.Tilemaps;

namespace Caves
{
    [CreateAssetMenu]
    public class Ore : Tile
    {
        public int hardness = 3;
    }
}
