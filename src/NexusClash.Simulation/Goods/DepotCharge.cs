using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Goods;

/// <summary>What one HQ or Depot paid towards something, so that it can come back there.</summary>
/// <param name="Depot">The HQ or Depot it was taken from.</param>
/// <param name="Place">Where that stood: its Goods lie there when it is gone.</param>
/// <param name="Good">What was taken.</param>
/// <param name="Amount">How much of it hasn't come back.</param>
internal readonly record struct DepotCharge(EntityId Depot, Vector3 Place, DefinitionId Good, int Amount)
{
    internal static DepotCharge Walk(IStateWalker walker, DepotCharge charge)
    {
        int depot = charge.Depot.Value;
        Vector3 place = charge.Place;
        DefinitionId good = charge.Good;
        int amount = charge.Amount;
        walker.Walk(ref depot);
        walker.Walk(ref place);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        return new DepotCharge(new EntityId(depot), place, good, amount);
    }
}
