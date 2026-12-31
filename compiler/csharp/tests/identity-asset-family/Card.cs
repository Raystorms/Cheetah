using System.Collections.Generic;
using UnityEngine;

public abstract class Card : ScriptableObject
{
    public int cost = 3;
    [SerializeField] private int bonus = 1;
    public GameObject effect;
    public Card next;
    public List<Card> choices;

    public int Price => cost + bonus;
}
