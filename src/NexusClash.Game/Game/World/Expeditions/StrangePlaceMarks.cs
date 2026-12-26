using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;
using NexusClash.World.Environments;

namespace NexusClash.World.Expeditions;

/// <summary>
/// Marks the strange places that the viewer knows of and where, as far as they know, nobody has been. Their names show only to who places, moves or has selected a Field Laboratory.
/// </summary>
public sealed partial class StrangePlaceMarks : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private HumanPlayerInput? _playerInput;
    [Export] private BuildingPlacementController? _placement;
    [Export] private PackedScene _markScene = null!;

    private readonly Dictionary<int, StrangePlaceMark> _marks = [];
    private readonly HashSet<int> _gone = [];

    /// <summary>The marks by the number of their place.</summary>
    public IReadOnlyDictionary<int, StrangePlaceMark> Marks => _marks;

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    private void Draw(MatchView view)
    {
        if (view.StrangePlaces.Count == 0 && _marks.Count == 0)
        {
            return;
        }

        bool areNamed = LooksForOne(view);
        _gone.Clear();
        _gone.UnionWith(_marks.Keys);
        foreach (StrangePlaceView place in view.StrangePlaces)
        {
            if (place.IsTaken)
            {
                continue;
            }

            _gone.Remove(place.Number);
            if (!_marks.TryGetValue(place.Number, out StrangePlaceMark? mark))
            {
                mark = _markScene.Instantiate<StrangePlaceMark>();
                AddChild(mark);
                mark.Position = place.Position.ToGodot();
                _marks[place.Number] = mark;
            }

            StrangePlaceDefinition? kind = _matchController!.Config.PlayedEnvironment.StrangePlaces.FirstOrDefault(each => each.Kind == place.Kind);
            mark.Show(kind == null ? string.Empty : $"{kind.DisplayName}\n{kind.Samples} samples", areNamed);
        }

        foreach (int number in _gone)
        {
            _marks[number].QueueFree();
            _marks.Remove(number);
        }
    }

    private bool LooksForOne(MatchView view)
    {
        MatchConfig config = _matchController!.Config;
        if (_placement is { IsPlacing: true } && config.Buildings.Find(_placement.ActiveBuildingType)?.Expedition != null)
        {
            return true;
        }

        return _playerInput?.Selection is { HasBuildingSelection: true } selection && view.TryGetBuilding(selection.SelectedBuildingId, out BuildingView building)
            && config.Buildings.Find(building.Definition)?.Expedition != null;
    }
}
