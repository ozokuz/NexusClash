using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Tests.Buildings;

/// <summary>Stands in for the game's sight: blind Sides, hidden targets and hidden Deposits; it records High-ground reveals.</summary>
internal sealed class BuildingTestQueries : IInterimNodeQueries
{
    public HashSet<SideId> BlindSides { get; } = new();
    public HashSet<EntityId> Hidden { get; } = new();

    public bool IsFootprintVisible(SideId side, Vector3 center, float halfX, float halfZ) => !BlindSides.Contains(side);

    public bool CanTarget(SideId side, EntityId target) => !BlindSides.Contains(side) && !Hidden.Contains(target);

    public bool IsDepositVisible(EntityId deposit) => !Hidden.Contains(deposit);

    public bool IsVisibleTo(SideId side, EntityId entity) => !BlindSides.Contains(side) && !Hidden.Contains(entity);

    /// <summary>Every reveal asked for: who was shown, to which Side, for how long.</summary>
    public List<(SideId Side, EntityId Entity, float Seconds)> Reveals { get; } = new();

    public void Reveal(SideId side, EntityId entity, float seconds) => Reveals.Add((side, entity, seconds));
}
