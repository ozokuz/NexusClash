using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Orders;

namespace NexusClash.Systems.Construction;

/// <summary>
/// Placing a building that needs a Claim: a click on free ground sends a Worker to set a stake, who starts the building at once when the
/// Side can pay. Over the Side's own stake the building is placed as in any other match.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private readonly FreightPreview _freight = new();

    /// <summary>Whose selected Units go to set a stake first; null when nobody selects any.</summary>
    public SelectionManager? Selection { get; set; }

    /// <summary>True while a click where the ghost stands would set a stake.</summary>
    public bool SetsStake { get; private set; }

    /// <summary>What bringing in Goods from where the ghost stands would cost; empty where nothing does.</summary>
    public string FreightText => _isPlacing && _hasGroundPoint && ActiveMatch is MatchController match
        ? _freight.TextAt(match, match.LocalSide, _activeBuildingType, _lastValidation.Placement)
        : string.Empty;

    /// <summary>Why <paramref name="side"/> can't place a building of <paramref name="type"/> anywhere; null when it can.</summary>
    private static string? RefusalFor(MatchController match, SideId side, DefinitionId type)
    {
        if (match.OwnerOf(side) != side)
        {
            return "A Branch builds nothing new";
        }

        return BuildingPlacementService.IsAtBuildingLimit(match, side, type, out string limitMessage) ? limitMessage : null;
    }

    private bool TryConfirmStake(MatchController match, Vector2 screenPos, bool keepPlacing)
    {
        if (!_lastValidation.IsValid)
        {
            PlacementRefusedAtCursor?.Invoke(_lastValidation.Message, screenPos);
            return false;
        }

        SideId side = match.LocalSide;
        IReadOnlyList<EntityId> setters = StakePlacement.SettersOf(match, side, Selection?.SelectedUnitIds ?? []);
        if (setters.Count == 0)
        {
            PlacementRefusedAtCursor?.Invoke(OrderRejectionText.CannotBuild, screenPos);
            return false;
        }

        _pendingPlacementScreenPos = screenPos;
        DefinitionId type = _activeBuildingType;
        PlacementValidationResult asked = _lastValidation;
        match.Submit(
            MatchOrder.SetStake(side, [.. setters], type, asked.Placement),
            outcome => ApplyPlacementOutcome(BuildingPlacementService.ResultOf(match, side, type, outcome, asked.PlacementPosition, asked.Placement), keepPlacing));
        return true;
    }
}
