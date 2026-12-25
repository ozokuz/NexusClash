namespace NexusClash.Simulation.Definitions;

/// <summary>
/// What partners on a Team can do for each other in a Match mode with an economy: send Goods for free and Credits for a fee, and give Orders to one Side
/// together once the other was bought out.
/// </summary>
public sealed record PartnersRecord
{
    /// <summary>What is lost of Credits that go to a partner, also as the price of a building, in thousandths.</summary>
    public int SendFeePerMille { get; init; }
}
