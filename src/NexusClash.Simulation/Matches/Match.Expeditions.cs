using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>Where a Field Laboratory looks for samples: nowhere yet.</summary>
public sealed partial class Match
{
    private bool LooksAtPlace(BuildingState building) => false;

    private void TickExpedition(BuildingState building, ExpeditionRecord expedition)
    {
    }

    private OrderRejection MoveLaboratory(BuildingState building, MatchOrder order) => OrderRejection.NotALaboratory;
}
