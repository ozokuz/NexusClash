using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.World;
using NexusClash.World;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The placement preview's neighbours: over the ghost what the new building would get from those it touches, and over
/// each of them whether the two fit and what it would gain. Read from the view, so a LAN Guest sees the same.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private const float GhostLabelHeight = 3.4f;
    private const float NeighbourLabelHeight = 2.6f;

    private readonly List<NeighbourLabel> _neighbourLabels = new();

    /// <summary>The forecast the preview shows; null while it shows none.</summary>
    public NeighbourForecast? Neighbours { get; private set; }

    /// <summary>The labels shown now: the ghost's first, then one over each neighbour.</summary>
    public IEnumerable<NeighbourLabel> NeighbourLabels => _neighbourLabels.Where(label => GodotObject.IsInstanceValid(label) && label.Visible);

    private void ShowNeighbours(MatchController? match, SideId side)
    {
        ClearNeighbours();
        if (_previewState == PlacementPreviewState.Invalid || match is not { LastView: MatchView view, Definitions: { } definitions }
            || NeighbourForecast.Of(view, definitions, side, _activeBuildingType, _lastValidation.PlacementPosition.ToNumerics(), _rotation) is not { Neighbours.Count: > 0 } forecast)
        {
            return;
        }

        Neighbours = forecast;
        ShowLabel(0, _lastValidation.PlacementPosition + (Vector3.Up * GhostLabelHeight), NeighbourText.Bonus(forecast.Bonus), forecast.Bonus.Fitting > 0);
        for (int i = 0; i < forecast.Neighbours.Count; i++)
        {
            NeighbourGain gain = forecast.Neighbours[i];
            if (view.TryGetBuilding(gain.Building, out BuildingView building))
            {
                ShowLabel(i + 1, building.Position.ToGodot() + (Vector3.Up * NeighbourLabelHeight), NeighbourText.Gain(gain), gain.Fits);
            }
        }
    }

    private void ShowLabel(int index, Vector3 position, string text, bool fits)
    {
        if (_previewObject == null || !GodotObject.IsInstanceValid(_previewObject))
        {
            return;
        }

        // The labels of an earlier ghost went with it.
        _neighbourLabels.RemoveAll(label => !GodotObject.IsInstanceValid(label) || label.GetParent() != _previewObject);
        while (_neighbourLabels.Count <= index)
        {
            _neighbourLabels.Add(NeighbourLabel.Create(_previewObject));
        }

        _neighbourLabels[index].ShowAt(position, text, fits);
    }

    private void ClearNeighbours()
    {
        Neighbours = null;
        foreach (NeighbourLabel label in _neighbourLabels)
        {
            if (GodotObject.IsInstanceValid(label))
            {
                label.Visible = false;
            }
        }
    }

    /// <summary>Takes every mark the preview put on the match's Units and buildings off again.</summary>
    private void ClearMarks()
    {
        ClearUnitsToMove();
        ClearNeighbours();
    }
}
