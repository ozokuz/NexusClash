using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation.Matches;
using NexusClash.World;

namespace NexusClash.Systems.Combat;

/// <summary>Shows and sounds each explosion the local viewer saw, and shows each shot that burst and what Heroes blow up, as wide as it hurt.</summary>
public sealed partial class Explosions : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _explosionScene = null!;
    [Export] private PackedScene _shotBurstScene = null!;
    [Export] private PackedScene _accumulatorBurstScene = null!;
    /// <summary>How far an explosion is drawn when the viewer no longer has the building, in metres.</summary>
    [Export] private float _unknownReach = 4f;

    /// <summary>How far off the ground a Hero's rockets start, in metres.</summary>
    [Export] private float _shoulderHeight = 1.2f;
    /// <summary>From what radius on a Hero's blast looks like an explosion instead of a burst, in metres.</summary>
    [Export] private float _explosionRadius = 2.5f;

    /// <summary>How far the explosion that takes a rock away is drawn, in metres.</summary>
    [Export] private float _rockBlastReach = 4f;

    /// <summary>The explosions still showing.</summary>
    public IReadOnlyList<ExplosionVisual> Running => [.. GetChildren().OfType<ExplosionVisual>().Where(visual => !visual.IsQueuedForDeletion())];

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ExplosionSeen += Show;
            _matchController.ShotBurstSeen += ShowShotBurst;
            _matchController.AbilityBlastSeen += ShowBlast;
            _matchController.AccumulatorBurstSeen += ShowAccumulatorBurst;
            _matchController.BurningSeen += ShowBurning;
            _matchController.RockBlastSeen += ShowRockBlast;
            _matchController.EffectsCleared += Clear;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ExplosionSeen -= Show;
            _matchController.ShotBurstSeen -= ShowShotBurst;
            _matchController.AbilityBlastSeen -= ShowBlast;
            _matchController.AccumulatorBurstSeen -= ShowAccumulatorBurst;
            _matchController.BurningSeen -= ShowBurning;
            _matchController.RockBlastSeen -= ShowRockBlast;
            _matchController.EffectsCleared -= Clear;
        }
    }

    private void Show(BuildingExploded exploded)
    {
        float reach = _matchController!.TryGetBuilding(exploded.Building, out Building? building) && building.Definition?.Crank is CrankDefinition crank
            ? crank.BlastRadius + (Mathf.Min(building.FootprintSize.X, building.FootprintSize.Y) * 0.5f)
            : _unknownReach;
        Begin(_explosionScene, exploded.Position.ToGodot(), reach);
        NexusClashAudio.PlayCue(this, AudioCue.Hit);
    }

    /// <summary>What was stored in it goes off at once.</summary>
    private void ShowAccumulatorBurst(AccumulatorBurst burst)
    {
        Begin(_accumulatorBurstScene, burst.Position.ToGodot(), burst.Radius + EdgeOf(burst.Building));
        NexusClashAudio.PlayCue(this, AudioCue.Hit);
    }

    /// <summary>A heap of Sawdust or a tray of blasting powder goes up.</summary>
    private void ShowBurning(BuildingBurned burned)
    {
        Begin(_explosionScene, burned.Position.ToGodot(), burned.Radius + EdgeOf(burned.Building));
        NexusClashAudio.PlayCue(this, AudioCue.Hit);
    }

    /// <summary>A rock is gone from the Map.</summary>
    private void ShowRockBlast(RockBlownUp blast)
    {
        Begin(_explosionScene, blast.Position.ToGodot(), _rockBlastReach);
        NexusClashAudio.PlayCue(this, AudioCue.Hit);
    }

    /// <summary>How far the edge of a building is from its middle, about.</summary>
    private float EdgeOf(EntityId id) => _matchController!.TryGetBuilding(id, out Building? building) ? Mathf.Min(building.FootprintSize.X, building.FootprintSize.Y) * 0.5f : 1f;

    /// <summary>What the shot hits sounds by itself, so the burst stays silent.</summary>
    private void ShowShotBurst(Vector3 at, float radius) => Begin(_shotBurstScene, at, radius);

    /// <summary>What came flying draws a streak from the Hero and bursts; what blew up where it stood explodes.</summary>
    private void ShowBlast(AbilityBlast blast)
    {
        Vector3 at = blast.Position.ToGodot();
        bool flew = blast.From != blast.Position;
        if (flew)
        {
            CombatTracer.Spawn(blast.From.ToGodot() + (Vector3.Up * _shoulderHeight), at, blast.Side, this);
        }

        // A rocket the viewer didn't see coming still bursts small: only a body goes up in a full explosion.
        Begin(flew || blast.Radius < _explosionRadius ? _shotBurstScene : _explosionScene, at, blast.Radius);
        NexusClashAudio.PlayCue(this, AudioCue.Hit);
    }

    private void Begin(PackedScene scene, Vector3 at, float reach)
    {
        ExplosionVisual visual = scene.Instantiate<ExplosionVisual>();
        visual.Position = at;
        AddChild(visual);
        visual.Begin(reach);
    }

    private void Clear()
    {
        foreach (ExplosionVisual visual in Running)
        {
            visual.QueueFree();
        }
    }
}
