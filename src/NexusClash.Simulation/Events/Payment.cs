using System.Collections.Generic;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;

namespace NexusClash.Simulation.Events;

/// <summary>What somebody pays or gets in a contest that is held in every mode: <paramref name="Credits"/> where there are any, and <paramref name="Goods"/> where there are none.</summary>
public sealed record Payment(int Credits, GoodAmount? Goods = null)
{
    /// <summary>How much of whatever it is, for what everybody reads.</summary>
    internal int Amount => Goods?.Amount ?? Credits;

    internal Payment WithAmount(int amount) => Goods is GoodAmount goods ? this with { Goods = goods with { Amount = amount } } : this with { Credits = amount };

    internal bool CanBeMet(IReadOnlySet<DefinitionId> goods) => Goods is not GoodAmount asked || goods.Contains(asked.Good);

    /// <summary>True when <paramref name="mode"/> has what it is in.</summary>
    internal bool IsSaneIn(MatchModeRecord mode) => Amount >= 1 && (mode.Economy != null) == (Goods == null);
}
