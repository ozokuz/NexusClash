using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;
using NexusClash.World.Land;

namespace NexusClash.World;

/// <summary>Draws ground that opens and closes (<see cref="TimedGroundDefinition"/>) as flat patches: what lies on it, and over that what covers it while it is closed.</summary>
public sealed partial class TimedGroundView : Node3D
{
    private const float OpenLift = 0.02f;
    private const float ClosedLift = 0.12f;
    private const int Seed = 113;

    [Export] private MatchController? _matchController;

    private readonly Dictionary<int, MeshInstance3D> _covers = [];
    private readonly Dictionary<int, Node3D> _gates = [];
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

    /// <summary>Whether ground with <paramref name="mark"/> is drawn as closed.</summary>
    public bool IsCovered(int mark) => _covers.TryGetValue(mark, out MeshInstance3D? cover) && cover.Visible;

    private void Draw(Simulation.Views.MatchView view)
    {
        MapTerrain? terrain = _matchController!.Map?.Terrain;
        if (!ReferenceEquals(terrain, _drawn))
        {
            _drawn = terrain;
            Lay(terrain, _matchController.Config.PlayedGround);
        }

        int closed = view.Ground?.Closed ?? 0;
        foreach ((int mark, MeshInstance3D cover) in _covers)
        {
            cover.Visible = (closed & (1 << (mark - 1))) != 0;
        }

        foreach (Simulation.Views.GroundGateView gate in view.Ground?.Gates ?? [])
        {
            if (!_gates.TryGetValue(gate.Mark, out Node3D? post) && _matchController.Config.PlayedGround?.GateScene?.Instantiate<Node3D>() is Node3D stands)
            {
                AddChild(stands);
                stands.Position = new Vector3(gate.Place.X, gate.Place.Y, gate.Place.Z);
                _gates[gate.Mark] = post = stands;
            }

            if (post?.GetNodeOrNull<Node3D>("Shut") is Node3D door)
            {
                door.Visible = gate.IsShut;
            }
        }
    }

    private void Lay(MapTerrain? terrain, TimedGroundDefinition? ground)
    {
        foreach (Node old in GetChildren())
        {
            old.QueueFree();
        }

        _covers.Clear();
        _gates.Clear();
        if (terrain is not { HasTimedGround: true } || ground == null)
        {
            return;
        }

        // Small islands look like the rest of the land as long as they are up.
        IslandsRecord? islands = ground.Land?.ToRecord().Islands;
        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            int own = mark;
            if (islands?.IsOuter(mark) != true)
            {
                AddPatch(GroundPatch.Of(terrain, cell => terrain.MarkAt(cell) == own, OpenLift, Seed), ground.OpenLook);
            }

            if (AddPatch(GroundPatch.Of(terrain, cell => terrain.MarkAt(cell) == own, ClosedLift, Seed), ground.ClosedLook) is MeshInstance3D cover)
            {
                _covers[mark] = cover;
            }
        }
    }

    private MeshInstance3D? AddPatch(ArrayMesh? mesh, Material? look)
    {
        if (mesh == null || look == null)
        {
            return null;
        }

        MeshInstance3D patch = new() { Mesh = mesh, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(patch);
        return patch;
    }
}
