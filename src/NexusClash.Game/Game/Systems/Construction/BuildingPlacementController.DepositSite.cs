using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>The placement preview's Deposit: the recipe a building standing on one would run. Read from the view, so a LAN Guest sees the same.</summary>
public sealed partial class BuildingPlacementController
{
    /// <summary>The recipe the new building gets from the Deposit under it; null when it would stand on none, or can't stand there.</summary>
    public FactoryRecipeRecord? SiteRecipe { get; private set; }

    private FactoryRecipeRecord? SiteRecipeOf(MatchController? match) =>
        _previewState != PlacementPreviewState.Invalid && match is { LastView: MatchView view, Definitions: { } definitions }
        && DepositSites.RecipeAt(
            view, definitions, match.StartSettings(), _activeBuildingType, _lastValidation.PlacementPosition.ToNumerics(), _lastValidation.Placement) is { OnDeposit: not null } recipe
            ? recipe
            : null;
}
