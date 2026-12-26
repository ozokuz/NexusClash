using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Which buildings an economy asks for many times a tick. Only what never changes about a building decides whether it is in here: its definition
/// and its place. Whether it works or still stands is asked of the building each time, so this goes stale only when a building comes or
/// goes. It is worked out again from the buildings, and so is no part of the state.
/// </summary>
public sealed partial class Match
{
    private List<BuildingState>? _dropOffs;
    private List<BuildingState>? _chimneys;
    private readonly Dictionary<EntityId, List<BuildingState>> _overDeposits = [];

    /// <summary>The buildings that hold Goods once finished.</summary>
    private List<BuildingState> DropOffs => _dropOffs ??= _buildings.FindAll(building => Definitions.GetBuilding(building.Definition).IsStore);

    /// <summary>The buildings with a chimney.</summary>
    private List<BuildingState> Chimneys => _chimneys ??= _buildings.FindAll(building => Definitions.GetBuilding(building.Definition).HasChimney);

    /// <summary>The buildings whose ground covers part of <paramref name="deposit"/>.</summary>
    private List<BuildingState> BuildingsOver(DepositState deposit)
    {
        if (!_overDeposits.TryGetValue(deposit.Id, out List<BuildingState>? over))
        {
            System.Numerics.Vector2 half = Settings.DepositFootprint * 0.5f;
            over = _buildings.FindAll(building => building.IsSolid && PlacementPreview.FootprintsOverlap(deposit.Position, half.X, half.Y, building.Position, building.Footprint));
            _overDeposits.Add(deposit.Id, over);
        }

        return over;
    }

    /// <summary>To be called whenever a building comes or goes.</summary>
    private void ForgetBuildingIndex(bool isChanged = true)
    {
        if (isChanged)
        {
            _dropOffs = null;
            _chimneys = null;
            _overDeposits.Clear();
            _powerNetworks.Clear();
        }
    }
}
