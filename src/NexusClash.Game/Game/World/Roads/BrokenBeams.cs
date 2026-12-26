using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Roads;

/// <summary>Draws the beams that broken Road Gates left on the ground, where the viewer sees them: no road is there until somebody lays it again.</summary>
public sealed partial class BrokenBeams : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _beamScene = null!;

    private readonly List<Node3D> _beams = [];

    /// <summary>How many lie there now.</summary>
    public int Count => _beams.Count;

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
        while (_beams.Count < view.BrokenBeams.Count)
        {
            Node3D made = _beamScene.Instantiate<Node3D>();
            AddChild(made);
            _beams.Add(made);
        }

        for (int i = _beams.Count - 1; i >= view.BrokenBeams.Count; i--)
        {
            _beams[i].QueueFree();
            _beams.RemoveAt(i);
        }

        for (int i = 0; i < _beams.Count; i++)
        {
            BrokenBeamView beam = view.BrokenBeams[i];
            _beams[i].Position = beam.Position.ToGodot();
            _beams[i].Rotation = new Vector3(0f, beam.IsRoadAlongX ? Mathf.Pi / 2f : 0f, 0f);
        }
    }
}
