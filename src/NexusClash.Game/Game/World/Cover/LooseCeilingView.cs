using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Cover;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Views;
using NexusClash.World.Land;

namespace NexusClash.World.Cover;

/// <summary>Marks the open ground over which nothing holds the ceiling, as far as the local viewer knows it, all the time: a Quake brings some of it down.</summary>
public sealed partial class LooseCeilingView : MeshInstance3D
{
    private const int Seed = 91;

    [Export] private MatchController? _matchController;

    /// <summary>How far over the ground it lies, in metres.</summary>
    [Export] private float _lift = 0.03f;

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
        Material? look = match.Config.PlayedEnvironment.Modes.FirstOrDefault(mode => mode.Mode == match.Config.PlayedMode.Value)?.ComingDeposits?.Ceiling?.Ground;
        KnownCover? held = look == null ? null : match.HeldCeiling;
        if (ReferenceEquals(held, _drawn) && (held?.Version ?? 0) == _drawnVersion)
        {
            return;
        }

        (_drawn, _drawnVersion) = (held, held?.Version ?? 0);
        MaterialOverride = look;
        Mesh = held != null && match.Map?.Terrain is MapTerrain terrain ? GroundPatch.Of(terrain, cell => held.ShareAt(cell) < CoverMap.Full && held.IsOpen(cell), _lift, Seed, reach: 3) : null;
    }
}
