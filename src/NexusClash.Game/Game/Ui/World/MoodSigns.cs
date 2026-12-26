using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.People;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.World;

/// <summary>
/// How people feel, over the heads of some of them, authored in mood_signs.tscn: a star while they are at the best step and a rain cloud while they are at a low one. Nobody wears one at
/// the normal step, and who walked out stands at the HQ anyway. A Side's mood is its own, so rivals see nothing.
/// </summary>
public sealed partial class MoodSigns : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private Texture2D _best = null!;
    [Export] private Texture2D _low = null!;
    [Export] private PackedScene _signScene = null!;

    /// <summary>One in this many wears it, which is enough to see it and leaves the picture free.</summary>
    [Export] private int _oneIn = 4;

    [Export] private float _height = 2.1f;

    private readonly Dictionary<EntityId, Sprite3D> _signs = [];
    private readonly List<EntityId> _gone = [];

    public int CountShown(bool isBest)
    {
        int count = 0;
        foreach (Sprite3D sign in _signs.Values)
        {
            count += sign.Texture == (isBest ? _best : _low) ? 1 : 0;
        }

        return count;
    }

    public override void _Process(double delta) => Refresh();

    /// <summary>Puts a sign over each who should wear one, where it stands now.</summary>
    public void Refresh()
    {
        MatchView? view = _matchController != null && IsInstanceValid(_matchController) ? _matchController.LastView : null;
        _gone.Clear();
        _gone.AddRange(_signs.Keys);
        foreach (UnitView unit in view?.Units ?? [])
        {
            if (unit.Id.Value % _oneIn != 0 || TextureFor(view!, unit) is not Texture2D texture
                || !_matchController!.TryGetUnit(unit.Id, out Unit? node) || !node.IsAlive)
            {
                continue;
            }

            if (!_signs.TryGetValue(unit.Id, out Sprite3D? sign))
            {
                sign = _signScene.Instantiate<Sprite3D>();
                AddChild(sign);
                _signs[unit.Id] = sign;
            }

            sign.Texture = texture;
            sign.GlobalPosition = node.GlobalPosition + (Vector3.Up * _height);
            _gone.Remove(unit.Id);
        }

        foreach (EntityId id in _gone)
        {
            _signs[id].QueueFree();
            _signs.Remove(id);
        }
    }

    private Texture2D? TextureFor(MatchView view, UnitView unit) =>
        view.SideOf(unit.Side)?.Mood is not MoodView mood || _matchController!.Definitions!.GetUnit(unit.Definition).Gathering == null ? null : mood.Step switch
        {
            MoodStep.Best => _best,
            MoodStep.Low => _low,
            _ => null,
        };
}
