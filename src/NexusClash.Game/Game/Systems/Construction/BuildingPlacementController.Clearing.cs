using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.World.Clearing;

namespace NexusClash.Systems.Construction;

/// <summary>What Workers have to clear away before the building or road in hand can stand there, with the way they cut to a building. Read from the view, so it counts only what the Team knows of, on a LAN Guest as well.</summary>
public sealed partial class BuildingPlacementController
{
    private (BuildPlacement Placement, DefinitionId Type, long Tick)? _clearedFor;

    /// <summary>The known pieces of a fill in the way; null when nothing is in hand or the building can't be placed on them.</summary>
    public ClearingPreview? Clearing { get; private set; }

    /// <summary>"Clears 4 trees first, 1:36 for 1 Worker"; empty on free ground.</summary>
    public string ClearingHint => ActiveMatch is MatchController match ? ClearingText.OfSite(Clearing, match.Config) : string.Empty;

    private void ShowClearing(MatchController? match)
    {
        if (IsMoving || _previewState == Entities.Buildings.PlacementPreviewState.Invalid || match is not { LastView: MatchView view, Definitions: MatchDefinitions definitions })
        {
            ForgetClearing();
            return;
        }

        (BuildPlacement Placement, DefinitionId _activeBuildingType, long Tick) spot = (_lastValidation.Placement, _activeBuildingType, view.Tick);
        if (_clearedFor != spot)
        {
            _clearedFor = spot;
            Clearing = ClearingPreview.ForBuilding(view, definitions, match.StartSettings(), match.LocalSide, _activeBuildingType, _lastValidation.Placement, match.SiteWays);
        }
    }

    private void ForgetClearing()
    {
        _clearedFor = null;
        Clearing = null;
    }
}
