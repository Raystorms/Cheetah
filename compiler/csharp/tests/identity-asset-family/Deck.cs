using System.Collections.Generic;
using PurrNet.Cheetah;

[assembly: Settings(title = "Deck", tickRate = 30, maxPlayers = 2)]

public struct Main : IScene { }

public partial class Deck : SimulatedIdentity
{
    public Card first;
    public Card[] cards;
    public List<Card> hand;
    public int score;

    public event System.Action<Spark> Played;

    [Command, WithOwnership]
    void Pick(Card card)
    {
        first = card;
        if (first != null && first.effect != null)
            Instantiate(first.effect);
    }

    [Simulate]
    void Play()
    {
        score = 0;
        if (first == null) return;
        foreach (Card card in cards)
        {
            if (card is Spark spark)
            {
                score += spark.Score();
                Played?.Invoke(spark); // expect: PCS0920
            }
            if (card is Guard guard)
                score += guard.armor + card.Price;
            if (card == first)
                score += 100;
        }
        if (first.next is Guard && first.choices[0] == hand[0])
            score += 1000;
        if (Draw() is Spark _ or Guard _)
            score += 2000;
        if (first.next is Guard { next.cost: 0 })
            score = -1;
        if (first is Spark { next.cost: 6 })
            score += 3000;
    }

    Card Draw()
    {
        score += 10000;
        return first.next;
    }
}
