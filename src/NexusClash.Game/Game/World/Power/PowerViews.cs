using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Power;

/// <summary>
/// The wires between the buildings a viewer sees, the smoke they see over the Fog, and what the player's own selected Pylon reaches. It draws
/// nothing in a Match mode without power.
/// </summary>
public sealed partial class PowerViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private HumanPlayerInput? _playerInput;
    [Export] private PowerWireLayer _wires = null!;
    [Export] private PowerReachView _reach = null!;
    [Export] private PackedScene _smokeScene = null!;

    private readonly List<GpuParticles3D> _smokes = [];
    private ValueList<System.Numerics.Vector3> _shownSmokes = [];
    private int _shownWires;
    private (EntityId Pylon, int Wires) _shownReach;

    public PowerWireLayer Wires => _wires;
    public PowerReachView Reach => _reach;

    /// <summary>Where smoke rises over the Fog.</summary>
    public IReadOnlyList<Vector3> Smokes => [.. _smokes.Select(smoke => smoke.Position)];

    /// <summary>The power views of <paramref name="match"/>, if it has a scene.</summary>
    public static PowerViews? FindFor(MatchController? match) => match?.GetNodeOrNull<PowerViews>("%Power");

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }

        if (_playerInput != null)
        {
            _playerInput.Selection.SelectionChanged += DrawLastReach;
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
            _playerInput.Selection.SelectionChanged -= DrawLastReach;
        }
    }

    private void Draw(MatchView view)
    {
        if (_matchController is not MatchController { Definitions: MatchDefinitions definitions } match || definitions.ModeOrDefault(match.Config.Mode).Power == null)
        {
            return;
        }

        // Wires change only when a building comes, goes, is finished or gets or loses power.
        HashCode code = new();
        foreach (BuildingView building in view.Buildings)
        {
            if (building.Power is BuildingPowerView power)
            {
                code.Add(building.Id);
                code.Add(power.Look != PowerLook.Dark);
                code.Add(PowerForecast.Carries(building));
            }
        }

        int wires = code.ToHashCode();
        if (wires != _shownWires)
        {
            _shownWires = wires;
            DrawWires(view, match, definitions);
        }

        if (!view.Smokes.Equals(_shownSmokes))
        {
            _shownSmokes = view.Smokes;
            DrawSmokes(view.Smokes, match);
        }

        DrawReach(view);
    }

    private void DrawWires(MatchView view, MatchController match, MatchDefinitions definitions)
    {
        List<PowerWire> wires = [];
        foreach (SideId side in view.Buildings.Where(building => building.Power != null).Select(building => building.Side).Distinct())
        {
            PowerForecast forecast = new(view, side, match.Config.PlayedFactionOf(side), definitions, withSites: false);
            foreach ((BuildingView from, BuildingView to) in forecast.Wires())
            {
                if (match.TryGetBuilding(from.Id, out Building? start) && match.TryGetBuilding(to.Id, out Building? end))
                {
                    wires.Add(new PowerWire(start.WirePoint, end.WirePoint, from.Power!.Look != PowerLook.Dark));
                }
            }
        }

        _wires.Draw(wires);
    }

    private void DrawSmokes(ValueList<System.Numerics.Vector3> smokes, MatchController match)
    {
        while (_smokes.Count > smokes.Count)
        {
            _smokes[^1].QueueFree();
            _smokes.RemoveAt(_smokes.Count - 1);
        }

        for (int i = 0; i < smokes.Count; i++)
        {
            if (i == _smokes.Count)
            {
                GpuParticles3D smoke = _smokeScene.Instantiate<GpuParticles3D>();
                AddChild(smoke);
                _smokes.Add(smoke);
            }

            _smokes[i].Position = (match.Map?.Terrain.OnGround(smokes[i]) ?? smokes[i]).ToGodot();
            _smokes[i].Emitting = true;
        }
    }

    private void DrawLastReach()
    {
        if (_matchController?.LastView is MatchView view)
        {
            DrawReach(view);
        }
    }

    private void DrawReach(MatchView view)
    {
        if (_matchController is not MatchController { Definitions: MatchDefinitions definitions } match || SelectedPylon(view, match) is not BuildingView pylon
            || definitions.GetBuilding(pylon.Definition).Power is not { HasWires: true } power)
        {
            _shownReach = default;
            _reach.Clear();
            return;
        }

        if (_shownReach == (pylon.Id, _shownWires))
        {
            return;
        }

        _shownReach = (pylon.Id, _shownWires);
        PowerForecast forecast = new(view, pylon.Side, match.Config.PlayedFactionOf(pylon.Side), definitions, withSites: false);
        _reach.Show(pylon.Position.ToGodot(), pylon.Footprint.ToGodot(), power, forecast.ReachOf(pylon.Id), match.Map?.Terrain);
    }

    /// <summary>The player's own building that is selected, if it has any part in a network.</summary>
    private BuildingView? SelectedPylon(MatchView view, MatchController match) =>
        _playerInput?.Selection is { HasBuildingSelection: true } selection && view.TryGetBuilding(selection.SelectedBuildingId, out BuildingView building)
            && building.Side == match.ControlledSide && building.Power != null
            ? building
            : null;
}
