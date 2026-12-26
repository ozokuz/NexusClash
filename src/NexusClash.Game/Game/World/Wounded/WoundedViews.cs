using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Wounded;

/// <summary>Draws the wounded the local viewer's <see cref="MatchView"/> holds: where they fell, or on the stretcher behind whoever carries them.</summary>
public sealed partial class WoundedViews : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _woundedScene = null!;

    private readonly Dictionary<EntityId, WoundedVisual> _shown = [];
    private readonly HashSet<EntityId> _gone = [];

    /// <summary>Those that are drawn now.</summary>
    public IReadOnlyDictionary<EntityId, WoundedVisual> Shown => _shown;

    public static WoundedViews? FindFor(MatchController? match) => match?.GetNodeOrNull<WoundedViews>("%Wounded");

    public override void _Process(double delta) => Refresh();

    /// <summary>Draws them as they are now. Every frame, as those who carry them walk on between two views.</summary>
    public void Refresh()
    {
        if (_matchController is not { LastView: MatchView view } match || (view.Wounded.Count == 0 && _shown.Count == 0))
        {
            return;
        }

        _gone.Clear();
        _gone.UnionWith(_shown.Keys);
        foreach (WoundedView wounded in view.Wounded)
        {
            if (!_gone.Remove(wounded.Id))
            {
                WoundedVisual made = _woundedScene.Instantiate<WoundedVisual>();
                AddChild(made);
                _shown.Add(wounded.Id, made);
            }

            Unit? carrier = match.TryGetUnit(wounded.Carrier, out Unit? found) && found is { IsAlive: true, Visible: true } ? found : null;
            bool isFriend = match.IsSpectating || MatchController.AreAllied(match, wounded.Side, match.LocalSide);
            _shown[wounded.Id].ShowView(wounded, carrier, isFriend, match.Config.Units);
        }

        foreach (EntityId id in _gone)
        {
            _shown.Remove(id, out WoundedVisual? up);
            up!.QueueFree();
        }
    }
}
