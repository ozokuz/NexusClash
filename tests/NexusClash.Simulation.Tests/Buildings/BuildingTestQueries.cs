using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Stands in for the game's sight: blind Sides, hidden targets and hidden Deposits.</summary>
internal sealed class BuildingTestQueries : IInterimNodeQueries
{
    public HashSet<SideId> BlindSides { get; } = new();
    public HashSet<EntityId> Hidden { get; } = new();

    public bool IsFootprintVisible(SideId side, Vector3 center, float halfX, float halfZ) => !BlindSides.Contains(side);

    public bool CanTarget(SideId side, EntityId target) => !BlindSides.Contains(side) && !Hidden.Contains(target);

    public bool IsDepositVisible(EntityId deposit) => !Hidden.Contains(deposit);
}
