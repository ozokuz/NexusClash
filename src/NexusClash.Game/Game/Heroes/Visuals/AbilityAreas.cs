using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Heroes.Visuals;

/// <summary>Draws the storms and portal mouths the local viewer's <see cref="MatchView"/> holds: a visual for each, made with the first view that has it and taken away with the first that doesn't.</summary>
public sealed partial class AbilityAreas : Node3D
{
    [Export] private MatchController? _matchController;

    private readonly Dictionary<EntityId, AbilityAreaVisual> _visuals = [];

    /// <summary>What is drawn now, by the area's id.</summary>
    public IReadOnlyDictionary<EntityId, AbilityAreaVisual> Visuals => _visuals;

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
        HashSet<EntityId> gone = [.. _visuals.Keys];
        foreach (AbilityAreaView area in view.Areas)
        {
            if (gone.Remove(area.Id) || _matchController?.Config?.Units.FindAbility(area.Ability) is not { AreaScene: PackedScene scene } ability)
            {
                continue;
            }

            AbilityAreaVisual visual = scene.Instantiate<AbilityAreaVisual>();
            visual.Position = area.Position.ToGodot();
            AddChild(visual);
            visual.Fit(ability.Effect?.Reach ?? 0f);
            _visuals.Add(area.Id, visual);
        }

        foreach (EntityId id in gone)
        {
            _visuals[id].QueueFree();
            _visuals.Remove(id);
        }
    }
}
