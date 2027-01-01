using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;
using NexusClash.World.Land;

namespace NexusClash.World;

/// <summary>Draws the frozen water of the match's Map as flat patches of ice just over the ground. They are there from the start, as the ground is.</summary>
public sealed partial class FrozenWaterView : MeshInstance3D
{
    [Export] private MatchController? _matchController;

    /// <summary>How far over the ground it lies, in metres.</summary>
    [Export] private float _lift = 0.03f;

    /// <summary>What luck the shores of its ponds have.</summary>
    private const int Seed = 91;

    private MapTerrain? _drawn;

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

    private void Draw(Simulation.Views.MatchView view)
    {
        MapTerrain? terrain = _matchController!.Map?.Terrain;
        if (ReferenceEquals(terrain, _drawn))
        {
            return;
        }

        _drawn = terrain;
        FrozenWaterDefinition? water = _matchController.Config.PlayedEnvironment.Water;
        MaterialOverride = water?.Look;
        Mesh = water != null && terrain is { HasWater: true } ? GroundPatch.Of(terrain, terrain.IsWater, _lift, Seed) : null;
    }
}
