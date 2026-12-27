using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades.Ruins;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Depots;

/// <summary>Draws the circle of the player's own HQ or Depot that is selected, or how far a selected Charging Station, Field Laboratory or Ruin reaches, that one whoever has it.</summary>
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
        if (Selected(view) is BuildingView ruin && RuinReachOf(ruin) is float circle)
        {
            DrawReach(ruin, circle);
            return;
        }

        if (SelectedOwn(view) is { Detail: { Charging: not null, Haulers: null } } station && _matchController!.Definitions is MatchDefinitions definitions)
        {
            float reach = definitions.ChargeReachOf(_matchController.Config.PlayedFactionOf(station.Side), definitions.ModeOrDefault(_matchController.Config.Mode));
            DrawReach(station, reach);
            return;
        }

        if (SelectedOwn(view) is BuildingView laboratory && _matchController!.Config.Buildings.Find(laboratory.Definition)?.Expedition is { } expedition)
        {
            DrawReach(laboratory, expedition.Reach + (Mathf.Min(laboratory.Footprint.X, laboratory.Footprint.Y) * 0.5f));
            return;
        }

        EntityId depot = SelectedOwn(view) is { Detail: not null } selected && selected.StoreFor(StoreRole.Depot) != null ? selected.Id : EntityId.None;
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
        DepotForecast forecast = new(view, at.Side, rules.DepotReach, _matchController.Definitions!.SharesWithin);
        float shares = _matchController.Definitions!.SharesWithin(at.Definition);
        _circle.Show(at.Position.ToGodot(), shares > 0f ? shares : rules.DepotReach, [.. forecast.ServedBy(depot).Select(each => each.Position.ToGodot())], _matchController.Map?.Terrain);
    }

    private void DrawReach(BuildingView building, float reach)
    {
        _drawn = EntityId.None;
        if (!_circle.Visible || !_circle.IsRingAt(building.Position.ToGodot(), reach))
        {
            _circle.Show(building.Position.ToGodot(), reach, [], _matchController!.Map?.Terrain);
        }
    }

    /// <summary>How far a Ruin turns Storms away or shares what lies in stores; null for any other building.</summary>
    private float? RuinReachOf(BuildingView building) => _matchController?.Definitions?.GetBuilding(building.Definition).Ruin switch
    {
        TurnStorms turns => turns.Cells * BuildGrid.CellSize,
        ShareGoods shares => (shares.Cells * BuildGrid.CellSize) + (Mathf.Min(building.Footprint.X, building.Footprint.Y) * 0.5f),
        _ => null,
    };

    private BuildingView? SelectedOwn(MatchView view) => Selected(view) is BuildingView building && building.Side == _matchController?.ControlledSide ? building : null;

    private BuildingView? Selected(MatchView view) =>
        _playerInput?.Selection is { HasBuildingSelection: true } selection && view.TryGetBuilding(selection.SelectedBuildingId, out BuildingView building) ? building : null;
}
