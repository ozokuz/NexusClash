using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>What one Side has in the economy besides its Goods. Private: only the Side itself and Spectators see it.</summary>
public sealed class SideBooks
{
    private long _hundredths;

    internal SideBooks(SideId side, Credits opening)
    {
        Side = side;
        _hundredths = opening.Hundredths;
    }

    public SideId Side { get; }

    /// <summary>Its Credits, below zero when it is in Debt.</summary>
    public Credits Credits => new(_hundredths);

    /// <summary>How far its Credits are below zero.</summary>
    public Credits Debt => new(SimMath.Max(0, -_hundredths));

    /// <summary>What it was worth at the last update; all zero in a mode without Worth.</summary>
    public WorthBreakdown Worth { get; internal set; }

    internal void Receive(Credits amount) => _hundredths += amount.Hundredths;

    /// <summary>Pays <paramref name="amount"/> whether or not the Side has it.</summary>
    internal void Owe(Credits amount) => _hundredths -= amount.Hundredths;

    /// <summary>Pays <paramref name="amount"/> when the Side has all of it; false and no change otherwise.</summary>
    internal bool TryPay(Credits amount)
    {
        if (Credits < amount)
        {
            return false;
        }

        Owe(amount);
        return true;
    }

    internal void Walk(IStateWalker walker)
    {
        walker.Walk(ref _hundredths);
        Worth = WorthBreakdown.Walk(walker, Worth);
    }
}
