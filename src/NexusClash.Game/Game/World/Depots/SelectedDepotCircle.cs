using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Depots;

/// <summary>Draws the circle of the player's own HQ or Depot that is selected.</summary>
public sealed partial class SelectedDepotCircle : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private HumanPlayerInput? _playerInput;
    [Export] private DepotCircle _circle = null!;

    private EntityId _drawn;
    private int _buildings;

    /// <summary>What is drawn now.</summary>
    public DepotCircle Circle => _circle;

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }

        if (_playerInput != null)
        {
            _playerInput.Selection.SelectionChanged += DrawLastView;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }

        if (_playerInput != null)
        {
            _playerInput.Selection.SelectionChanged -= DrawLastView;
        }
    }

    private void DrawLastView()
    {
        if (_matchController?.LastView is MatchView view)
        {
            Draw(view);
        }
    }

    private void Draw(MatchView view)
    {
        EntityId depot = DepotOfSelection(view);
        if (depot.IsNone || _matchController!.StoreRules is not { } rules)
        {
            _drawn = EntityId.None;
            _circle.Visible = false;
            return;
        }

        // The lines change only when a building comes, goes or is finished.
        int buildings = view.Buildings.Count;
        foreach (BuildingView building in view.Buildings)
        {
            buildings = HashCode.Combine(buildings, building.Id, building.IsUnderConstruction);
        }

        if (depot == _drawn && buildings == _buildings)
        {
            return;
        }

        (_drawn, _buildings) = (depot, buildings);
        view.TryGetBuilding(depot, out BuildingView at);
        DepotForecast forecast = new(view, at.Side, rules.DepotReach);
        _circle.Show(at.Position.ToGodot(), rules.DepotReach, [.. forecast.ServedBy(depot).Select(each => each.Position.ToGodot())], _matchController.Map?.Terrain);
    }

    private EntityId DepotOfSelection(MatchView view) =>
        _playerInput?.Selection is { HasBuildingSelection: true } selection && view.TryGetBuilding(selection.SelectedBuildingId, out BuildingView building)
            && building.Side == _matchController?.ControlledSide && building.Detail?.Haulers != null
            ? building.Id
            : EntityId.None;
}
