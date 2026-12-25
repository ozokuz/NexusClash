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

    /// <summary>Its Credits. Only Upkeep and Freight take them below zero.</summary>
    public Credits Credits => new(_hundredths);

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

    internal void Walk(IStateWalker walker) => walker.Walk(ref _hundredths);
}
