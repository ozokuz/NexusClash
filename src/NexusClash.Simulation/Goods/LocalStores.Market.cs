using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>What lies on and behind the counter of a Market Post. Which of it is whose is up to the deals of the match.</summary>
public sealed partial class LocalStores
{
    /// <summary><paramref name="amount"/> of <paramref name="good"/> changes hands at <paramref name="building"/>: from one of its stores into another.</summary>
    internal void HandOver(EntityId building, StoreRole from, StoreRole to, DefinitionId good, int amount)
    {
        if (amount > 0)
        {
            BuildingStores at = At(building)!;
            Change(at, at[from]!, IndexOf(good), held: -amount);
            Change(at, at[to]!, IndexOf(good), held: amount);
        }
    }

    /// <summary>True for a Good the match has.</summary>
    internal bool Has(DefinitionId good) => System.Array.IndexOf(_goods, good) >= 0;

    /// <summary>How much of <paramref name="good"/> lies in the <paramref name="role"/> store of <paramref name="building"/>, whoever it is promised to.</summary>
    internal int HeldAt(EntityId building, StoreRole role, DefinitionId good) => At(building)?[role]?.Held(IndexOf(good)) ?? 0;
}
