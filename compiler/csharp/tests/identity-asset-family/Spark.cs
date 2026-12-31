using UnityEngine;

public sealed class Spark : Card
{
    public int damage;
    public int Score() => damage + Price;
}
