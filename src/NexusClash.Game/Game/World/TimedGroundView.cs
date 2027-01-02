using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World.Environments;
using NexusClash.World.Land;

namespace NexusClash.World;

/// <summary>Draws ground that opens and closes (<see cref="TimedGroundDefinition"/>) as flat patches: what lies on it, and over that what covers it while it is closed. Where that runs in from one end (<see cref="ChannelFlow"/>) both know how near it is.</summary>
public sealed partial class TimedGroundView : Node3D
{
    private const float OpenLift = 0.02f;
    private const float ClosedLift = 0.12f;
    private const int Seed = 113;

    [Export] private MatchController? _matchController;

    private static readonly StringName _flow = "flow";
    private static readonly StringName _soon = "soon";
    private static readonly StringName _metres = "metres";

    private readonly Dictionary<int, MeshInstance3D> _covers = [];
    private readonly Dictionary<int, MeshInstance3D> _floors = [];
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

        if (_matchController.Config.PlayedGround is { Burns: true } burning)
        {
            ShowFlows(view.Ground, burning);
        }

        foreach (Simulation.Views.GroundGateView gate in view.Ground?.Gates ?? [])
        {
            if (!_gates.TryGetValue(gate.Mark, out Node3D? post) && _matchController.Config.PlayedGround?.GateScene?.Instantiate<Node3D>() is Node3D stands)
            {
                AddChild(stands);
                stands.Position = new Vector3(gate.Place.X, gate.Place.Y, gate.Place.Z);
                _gates[gate.Mark] = post = stands;
            }

            if (post?.GetNodeOrNull<Node3D>("%Shut") is Node3D door)
            {
                door.Visible = gate.IsShut;
            }
        }
    }

    /// <summary>How near the lava is, for the floors and the lava itself.</summary>
    private void ShowFlows(Simulation.Views.GroundView? ground, TimedGroundDefinition burning)
    {
        float nears = ground?.SecondsToClosing is float seconds ? Mathf.Clamp(1f - (seconds / Mathf.Max(1, burning.WarnSeconds)), 0f, 1f) : 0f;
        foreach ((int mark, MeshInstance3D floor) in _floors)
        {
            bool isNext = ((ground?.NextClosed ?? 0) & (1 << (mark - 1))) != 0;
            floor.SetInstanceShaderParameter(_soon, IsCovered(mark) ? 1f : isNext ? nears : 0f);
            _covers[mark].SetInstanceShaderParameter(_flow, 1f);
        }

        foreach (Simulation.Views.GroundFlowView flow in ground?.Flows ?? [])
        {
            _covers[flow.Mark].SetInstanceShaderParameter(_flow, flow.Share);
        }
    }

    private void Lay(MapTerrain? terrain, TimedGroundDefinition? ground)
    {
        foreach (Node old in GetChildren())
        {
            old.QueueFree();
        }

        _covers.Clear();
        _floors.Clear();
        _gates.Clear();
        if (terrain is not { HasTimedGround: true } || ground == null)
        {
            return;
        }

        // Small islands look like the rest of the land as long as they are up.
        IslandsRecord? islands = ground.Land?.ToRecord().Islands;
        ChannelFlow? flow = ground.Burns ? new ChannelFlow(terrain) : null;
        for (int mark = 1; mark <= MapTerrain.MostMarks; mark++)
        {
            int own = mark;
            MeshInstance3D? floor = islands?.IsOuter(mark) == true ? null : AddPatch(PatchOf(OpenLift), ground.OpenLook);
            if (AddPatch(PatchOf(ClosedLift), ground.ClosedLook) is not MeshInstance3D cover)
            {
                continue;
            }

            _covers[mark] = cover;
            if (flow != null && floor != null)
            {
                _floors[mark] = floor;
                floor.SetInstanceShaderParameter(_metres, flow.LengthOf(mark));
                cover.SetInstanceShaderParameter(_metres, flow.LengthOf(mark));
            }

            ArrayMesh? PatchOf(float lift) => GroundPatch.Of(terrain, cell => terrain.MarkAt(cell) == own, lift, Seed, blueOf: flow == null ? null : flow.ShareAt);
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
