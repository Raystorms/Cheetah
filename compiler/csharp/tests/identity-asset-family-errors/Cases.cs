using System.Linq;
using PurrNet.Cheetah;
using UnityEngine;
using UnityEngine.Serialization;

public struct Main : IScene { }

public class Concrete : ScriptableObject { } // expect: PCS0565
public sealed class Child : Concrete { }

public abstract class Open : ScriptableObject { } // expect: PCS0565
public class Unsealed : Open { }

public abstract class Abstract : ScriptableObject // expect: PCS0565
{
    public abstract int Score();
}
public sealed class Override : Abstract
{
    public override int Score() => 10;
}

public abstract class Shadow : ScriptableObject // expect: PCS0565
{
    public int power;
}
public sealed class Hidden : Shadow
{
    public new int power;
}

public abstract class BadTag : ScriptableObject { } // expect: PCS0565
public sealed class Tagged : BadTag
{
    public int purrClass;
}

public abstract class Kind : ScriptableObject { } // expect: PCS0565
public sealed class Generic<T> : Kind { }

public abstract class ValueCard : ScriptableObject // expect: PCS0565
{
    public int cost;
    public static bool operator ==(ValueCard a, ValueCard b) => a.cost == b.cost;
    public static bool operator !=(ValueCard a, ValueCard b) => a.cost != b.cost;
}
public sealed class ValueSpark : ValueCard { }

public abstract class Card : ScriptableObject
{
    public Card[] choices;
    public Card Pick => choices[Random.Range(0, 2)];
    public int cost;
}
public sealed class Spark : Card
{
    public int damage;
}

public class Cases : SimulatedIdentity
{
    public Renamed renamed;
    public Prior prior;
    public Concrete concrete;
    public Open open;
    public Abstract action;
    public Shadow shadow;
    public BadTag tagConflict;
    public Kind kind;
    public ValueCard sameCost;
    public Card[] cards;
    public Card card;
    public int score;

    [Simulate]
    void Play()
    {
        score += action.Score();
        foreach (Spark item in cards.ToList()) // expect: PCS0565
            score += item.damage;
        foreach (Spark item in cards) // expect: PCS0565
            score += item.damage;
        if (card is Spark { Pick.cost: 6 }) // expect: PCS0565
            score++;
        if (card is Spark { Pick: { cost: 6 } }) // expect: PCS0565
            score++;
        card = new Spark(); // expect: PCS0560
        card = card as Spark; // expect: PCS0565
        score += ((Spark)card).damage; // expect: PCS0565
        if (card is Spark spark)
        {
            spark.cost++; // expect: PCS0564
            spark.damage++; // expect: PCS0564
        }
    }
}

public abstract class Renamed : ScriptableObject // expect: PCS0565
{
    public int cost;
}
public sealed class Duplicate : Renamed
{
    [FormerlySerializedAs("cost")] public int damage;
}

public abstract class Prior : ScriptableObject // expect: PCS0565
{
    [FormerlySerializedAs("previous")] public int cost;
}
public sealed class AlsoPrior : Prior
{
    [FormerlySerializedAs("previous")] public int damage;
}

[Dev] public abstract class DebugCard : ScriptableObject { } // expect: PCS0565
[Dev] public sealed class DebugSpark : DebugCard { }
