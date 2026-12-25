using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The placement preview's "will move" highlight (#54): the Team's Idle Units the checked
/// placement would send off its footprint show a ring until the preview moves on or ends.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private readonly List<Unit> _markedToMove = new();

    /// <summary>The Units the preview shows as stepping off the footprint now.</summary>
    public IReadOnlyList<Unit> UnitsMarkedToMove => _markedToMove;

    /// <summary>Gives the Units <paramref name="ids"/> names the "will move" ring and takes it off the rest.</summary>
    private void MarkUnitsToMove(MatchController? match, IReadOnlyList<EntityId> ids)
    {
        ClearUnitsToMove();
        if (match == null)
        {
            return;
        }

        foreach (EntityId id in ids)
        {
            if (match.TryGetUnit(id, out Unit? unit))
            {
                unit.SetMarkedToMove(true);
                _markedToMove.Add(unit);
            }
        }
    }

    private void ClearUnitsToMove()
    {
        foreach (Unit unit in _markedToMove)
        {
            if (GodotObject.IsInstanceValid(unit))
            {
                unit.SetMarkedToMove(false);
            }
        }

        _markedToMove.Clear();
    }
}
