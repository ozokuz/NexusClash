using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Heroes.Visuals;

/// <summary>
/// Draws the storms, portal mouths, bombs, swarms, barrels, traps and burning ground the local viewer's <see cref="MatchView"/> holds: a visual for each, made with the first
/// view that has it and taken away with the first that doesn't. A bomb or a swarm stays on its Unit, and a barrel glides from view to view.
/// </summary>
public sealed partial class AbilityAreas : Node3D
{
    /// <summary>The longest a barrel takes from one view to the next, in seconds, so it doesn't crawl after a pause.</summary>
    private const float MaxGlideSeconds = 0.25f;

    [Export] private MatchController? _matchController;

    private readonly Dictionary<EntityId, AbilityAreaVisual> _visuals = [];
    private readonly Dictionary<EntityId, EntityId> _carriers = [];
    private float _sinceView;
    private float _glideSeconds;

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

    public override void _Process(double delta)
    {
        _sinceView += (float)delta;
        foreach ((EntityId area, EntityId carrier) in _carriers)
        {
            if (_matchController != null && _matchController.TryGetUnit(carrier, out Unit? unit))
            {
                _visuals[area].PutAt(unit.Position);
            }
        }
    }

    private void Draw(MatchView view)
    {
        if (_sinceView > 0f) // Several views may come in one frame.
        {
            _glideSeconds = Mathf.Min(_sinceView, MaxGlideSeconds);
            _sinceView = 0f;
        }

        _carriers.Clear();
        HashSet<EntityId> gone = [.. _visuals.Keys];
        foreach (AbilityAreaView area in view.Areas)
        {
            if (gone.Remove(area.Id))
            {
                _visuals[area.Id].MoveTo(area.Position.ToGodot(), _glideSeconds);
                _visuals[area.Id].ShowReady(area.SecondsUntilReady <= 0f);
                NoteCarrier(area);
                continue;
            }

            if (_matchController?.Config?.Units.FindAbility(area.Ability) is not { AreaScene: PackedScene scene } ability)
            {
                continue;
            }

            AbilityAreaVisual visual = scene.Instantiate<AbilityAreaVisual>();
            visual.Position = area.Position.ToGodot();
            AddChild(visual);
            visual.Fit(ability.Effect?.Reach ?? 0f);
            visual.ShowReady(area.SecondsUntilReady <= 0f);
            if (area.Length > 0f)
            {
                visual.LieAlong(area.Yaw, area.Length);
            }

            _visuals.Add(area.Id, visual);
            NoteCarrier(area);
        }

        foreach (EntityId id in gone)
        {
            _visuals[id].QueueFree();
            _visuals.Remove(id);
        }
    }

    private void NoteCarrier(AbilityAreaView area)
    {
        if (!area.Carrier.IsNone)
        {
            _carriers.Add(area.Id, area.Carrier);
        }
    }
}
