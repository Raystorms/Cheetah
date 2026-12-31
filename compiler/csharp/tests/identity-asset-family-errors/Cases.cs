using PurrNet.Cheetah;
using UnityEngine;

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

public abstract class Card : ScriptableObject
{
    public int cost;
}
public sealed class Spark : Card
{
    public int damage;
}

public class Cases : SimulatedIdentity
{
    public Concrete concrete;
    public Open open;
    public Abstract action;
    public Shadow shadow;
    public BadTag tagConflict;
    public Kind kind;
    public Card card;
    public int score;

    [Simulate]
    void Play()
    {
        score += action.Score();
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
