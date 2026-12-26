using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Depots;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The placement preview's circles, in a Match mode without a Stockpile: a new Depot shows its own with a line to each building it would
/// serve, and any other building the circle it would stand in. Read from the view, so a LAN Guest sees the same.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private DepotCircle? _depotCircle;
    private (MatchView View, Vector3 At)? _drawnCircle;

    /// <summary>The circle the preview shows; null or hidden while it shows none.</summary>
    public DepotCircle? DepotCircle => _depotCircle;

    /// <summary>For the placing hint: how many buildings a new Depot would serve, or that nobody would haul for the building.</summary>
    public string HaulingText { get; private set; } = string.Empty;

    private void ShowDepotCircle(MatchController? match, SideId side)
    {
        if (_previewState == PlacementPreviewState.Invalid || _previewObject == null
            || match is not { LastView: MatchView view, Definitions: MatchDefinitions definitions, StoreRules: LocalStoresRecord rules })
        {
            ClearDepotCircle();
            return;
        }

        Vector3 at = _lastValidation.PlacementPosition;
        if (_drawnCircle is { } drawn && ReferenceEquals(drawn.View, view) && drawn.At == at)
        {
            return;
        }

        _drawnCircle = (view, at);
        DepotForecast forecast = new(view, side, rules.DepotReach, definitions.SharesWithin);
        float shares = definitions.SharesWithin(_activeBuildingType);
        if (definitions.GetBuilding(_activeBuildingType).Shelf is ShelfRecord shelf)
        {
            IReadOnlyList<BuildingView> supplied = forecast.SuppliedFrom(at.ToNumerics(), shelf);
            HaulingText = forecast.WouldFill(at.ToNumerics(), shelf) ? Ui.Hud.SelectionPanel.HaulingText.Serves(supplied.Count) : Ui.Hud.SelectionPanel.HaulingText.TooFarForShelf;
            DrawCircle(at, shelf.Reach, [.. supplied.Select(building => building.Position.ToGodot())]);
        }
        else if (definitions.GetBuilding(_activeBuildingType).DepotRoom > 0)
        {
            IReadOnlyList<BuildingView> served = forecast.ServedFrom(at.ToNumerics(), shares);
            HaulingText = Ui.Hud.SelectionPanel.HaulingText.Serves(served.Count);
            DrawCircle(at, shares > 0f ? shares : rules.DepotReach, [.. served.Select(building => building.Position.ToGodot())]);
        }
        else if (forecast.Serving(at.ToNumerics()) is BuildingView depot)
        {
            HaulingText = string.Empty;
            DrawCircle(depot.Position.ToGodot(), definitions.SharesWithin(depot.Definition) is > 0f and float reach ? reach : rules.DepotReach, [at]);
        }
        else
        {
            HaulingText = Ui.Hud.SelectionPanel.HaulingText.InNoCircle;
            if (_depotCircle != null)
            {
                _depotCircle.Visible = false;
            }
        }

        void DrawCircle(Vector3 middle, float reach, IReadOnlyList<Vector3> ends)
        {
            _depotCircle ??= World.Depots.DepotCircle.Create(_previewObject);
            _depotCircle.Show(middle, reach, ends, match.Map?.Terrain);
        }
    }

    private void ClearDepotCircle()
    {
        _drawnCircle = null;
        HaulingText = string.Empty;
        if (_previewObject == null)
        {
            // It hung on the ghost and goes with it.
            _depotCircle = null;
        }
        else if (_depotCircle != null)
        {
            _depotCircle.Visible = false;
        }
    }
}
