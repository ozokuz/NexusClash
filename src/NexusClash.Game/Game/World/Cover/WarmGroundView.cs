using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Views;
using NexusClash.World.Environments;
using NexusClash.World.Land;

namespace NexusClash.World.Cover;

/// <summary>Draws the ground that fires and hot springs keep warm as thawed earth, as far as the local viewer knows it. It shrinks with a fire that burns low and goes with one that is out.</summary>
public sealed partial class WarmGroundView : MeshInstance3D
{
    private const int Seed = 57;

    [Export] private MatchController? _matchController;

    /// <summary>How far over the ground it lies, in metres: under the ice of a pond.</summary>
    [Export] private float _lift = 0.02f;

    private KnownCover? _drawn;
    private int _drawnVersion = -1;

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
        MatchController match = _matchController!;
        EnvironmentDefinition world = match.Config.PlayedEnvironment;
        Material? look = world.Modes.FirstOrDefault(mode => mode.Mode == match.Config.PlayedMode.Value)?.Warmth?.Ground;
        KnownCover? warm = look == null ? null : match.WarmGround;
        if (ReferenceEquals(warm, _drawn) && (warm?.Version ?? 0) == _drawnVersion)
        {
            return;
        }

        (_drawn, _drawnVersion) = (warm, warm?.Version ?? 0);
        MaterialOverride = look;
        Mesh = warm != null && match.Map?.Terrain is MapTerrain terrain ? GroundPatch.Of(terrain, cell => warm.ShareAt(cell) >= CoverMap.Full, _lift, Seed, reach: 3) : null;
    }
}
