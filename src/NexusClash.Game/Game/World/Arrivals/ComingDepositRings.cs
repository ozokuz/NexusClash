using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Combat;

namespace NexusClash.World.Arrivals;

/// <summary>Draws a ring where each Deposit will come down that everybody was told of, through any fog.</summary>
public sealed partial class ComingDepositRings : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _ringScene = null!;

    /// <summary>What is seen where one hits the ground.</summary>
    [Export] private PackedScene _landingScene = null!;

    /// <summary>How far from where the camera looks one is heard, in metres.</summary>
    [Export] private float _heardWithin = 45f;

    private readonly Dictionary<EntityId, ComingDepositRing> _rings = [];

    /// <summary>The rings drawn now, by id.</summary>
    public IReadOnlyDictionary<EntityId, ComingDepositRing> Rings => _rings;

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
        if (view.ComingDeposits.Count == 0 && _rings.Count == 0)
        {
            return;
        }

        foreach (EntityId gone in _rings.Keys.Where(id => view.ComingDeposits.All(coming => coming.Id != id)).ToArray())
        {
            if (_rings[gone].IsAboutToLand)
            {
                Land(_rings[gone]);
            }

            _rings[gone].QueueFree();
            _rings.Remove(gone);
        }

        foreach (ComingDepositView coming in view.ComingDeposits)
        {
            Environments.FillDefinition? fill = _matchController!.Config.FindFill(coming.Fill);
            if (!_rings.TryGetValue(coming.Id, out ComingDepositRing? ring))
            {
                ring = _ringScene.Instantiate<ComingDepositRing>();
                AddChild(ring);
                ring.Begin(coming, fill, _matchController);
                _rings.Add(coming.Id, ring);
            }

            bool wasFalling = ring.IsFalling;
            ring.ShowView(coming, fill);
            if (ring.IsFalling && !wasFalling)
            {
                Sound(AudioCue.WreckFalls, ring);
            }
        }
    }

    private void Land(ComingDepositRing ring)
    {
        ExplosionVisual landing = _landingScene.Instantiate<ExplosionVisual>();
        AddChild(landing);
        landing.Position = ring.Position;
        landing.Begin(ring.Reach * 1.3f);
        Sound(AudioCue.WreckLands, ring);
    }

    private void Sound(AudioCue cue, ComingDepositRing ring)
    {
        if (GetViewport().GetCamera3D() is not RtsCameraController camera || camera.FocusPoint.DistanceTo(ring.GlobalPosition) < _heardWithin)
        {
            NexusClashAudio.PlayCue(this, cue);
        }
    }
}
