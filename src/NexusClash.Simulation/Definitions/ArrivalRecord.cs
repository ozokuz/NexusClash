using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Definitions;

/// <summary>The people a building brings: one new <paramref name="Unit"/> next to it for free every <paramref name="Seconds"/>, while its Side is below its Unit cap.</summary>
public sealed record ArrivalRecord(DefinitionId Unit, float Seconds)
{
    /// <summary>What its Side can pay to have the next one sooner; null when it takes nothing.</summary>
    public ArrivalPriceRecord? Price { get; init; }
}

/// <summary>
/// A paid arrival: once in each countdown the building takes <paramref name="Cost"/> of its Side's Goods and
/// <paramref name="TimeCut"/> of the time left goes. It does so by itself, unless its player turned that off.
/// </summary>
/// <param name="TimeCut">The share of the time left that goes, above 0 and at most 1.</param>
/// <param name="LeastTimeLeft">It takes nothing once less than this share of the whole countdown is left, as that would save next to no time; from 0 to below 1.</param>
public sealed record ArrivalPriceRecord(GoodAmount Cost, float TimeCut, float LeastTimeLeft);
