using PurrNet.Cheetah;

[Dev] public class DebugDeck : SimulatedIdentity
{
    public DebugCard card;
    public bool set;
    [Simulate] void Check() { set = card != null; }
}
