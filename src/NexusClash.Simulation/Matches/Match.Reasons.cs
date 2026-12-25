using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Reasons;

namespace NexusClash.Simulation.Matches;

/// <summary>Why a building stands still, in a Match mode where Goods lie in stores. It is worked out from the state whenever somebody asks and kept nowhere.</summary>
public sealed partial class Match
{
    /// <summary>The chain of reasons why <paramref name="building"/> does nothing, as its own Side may know it; null while it works, has nothing to do or is neutral.</summary>
    internal Standstill? WhyStopped(BuildingState building, System.Collections.Generic.IReadOnlyList<ReasonRule>? rules = null) =>
        _stores == null || !building.IsAlive || building.Side == SideId.Neutral ? null : new ReasonSearch(this, building.Side, rules ?? ReasonRules.All).Follow(building.Id);
}
