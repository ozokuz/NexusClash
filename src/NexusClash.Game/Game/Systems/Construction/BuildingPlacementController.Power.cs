using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.World;
using NexusClash.World.Power;

namespace NexusClash.Systems.Construction;

/// <summary>
/// The placement preview's wires, in a Match mode with power: a new Pylon shows what it would hang on and feed, and any other building that has
/// a part in a network the Pylon that would feed it. Sites count as if they stood, so that a row of Pylons can be planned at once.
/// </summary>
public sealed partial class BuildingPlacementController
{
    private PowerReachView? _powerReach;
    private (MatchView View, Vector3 At, System.Numerics.Vector2 Footprint)? _drawnPower;

    /// <summary>What the preview shows of the network; null while it never showed any.</summary>
    public PowerReachView? PowerReach => _powerReach;

    /// <summary>For the placing hint: what a new Pylon would reach, or that no Pylon reaches the building.</summary>
    public string PowerHint { get; private set; } = string.Empty;

    private void ShowPower(MatchController? match, SideId side)
    {
        if (_previewState == PlacementPreviewState.Invalid || _previewObject == null
            || match is not { LastView: MatchView view, Definitions: MatchDefinitions definitions } || definitions.ModeOrDefault(match.Config.Mode).Power == null)
        {
            ClearPower();
            return;
        }

        Vector3 at = _lastValidation.PlacementPosition;
        BuildingRecord record = definitions.GetBuilding(_activeBuildingType);
        System.Numerics.Vector2 footprint = BuildGrid.FootprintOf(record, _rotation);
        if (_drawnPower is { } drawn && ReferenceEquals(drawn.View, view) && drawn.At == at && drawn.Footprint == footprint)
        {
            return;
        }

        _drawnPower = (view, at, footprint);
        PowerForecast forecast = new(view, side, match.Config.PlayedFactionOf(side), definitions, definitions.ModeOrDefault(match.Config.Mode).Glades, withSites: true);
        if (record.Power is { HasWires: true } pylon)
        {
            PylonReach reach = forecast.ReachFrom(at.ToNumerics(), footprint, pylon);
            PowerHint = PowerText.Reaches(reach);
            View().Show(at, footprint.ToGodot(), pylon, reach, match.Map?.Terrain);
        }
        else if (!forecast.MayUsePower(_activeBuildingType))
        {
            ClearPower();
        }
        else if (forecast.PylonFor(at.ToNumerics(), footprint) is BuildingView feeder)
        {
            PowerHint = string.Empty;
            View().ShowFeeder(feeder.Position.ToGodot(), at, match.Map?.Terrain);
        }
        else
        {
            PowerHint = PowerText.OutOfReach;
            _powerReach?.Clear();
        }

        PowerReachView View() => _powerReach ??= PowerReachView.Create(_previewObject);
    }

    private void ClearPower()
    {
        _drawnPower = null;
        PowerHint = string.Empty;
        if (_previewObject == null)
        {
            // It hung on the ghost and goes with it.
            _powerReach = null;
        }
        else
        {
            _powerReach?.Clear();
        }
    }
}
