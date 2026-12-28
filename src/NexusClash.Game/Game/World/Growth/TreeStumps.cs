using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Growth;

/// <summary>
/// The stumps of felled trees that come back in time, authored in tree_stumps.tscn: where the viewer knows of one, and nothing was built or laid over it. One MultiMesh draws them all.
/// </summary>
public sealed partial class TreeStumps : MultiMeshInstance3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _stump = null!;
    [Export] private float _size = 1.5f;

    private readonly List<Vector3> _shown = [];

    /// <summary>Where the stumps stand.</summary>
    public IReadOnlyList<Vector3> Shown => _shown;

    public override void _EnterTree()
    {
        Node model = _stump.Instantiate();
        Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = model.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().First().Mesh,
        };
        model.Free();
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
        if (_matchController?.Definitions is not { } definitions)
        {
            return;
        }

        Vector3[] stumps = [.. view.Deposits
            .Where(deposit => deposit is { WillReturn: true, IsDepleted: true } && (deposit.Fill != null || definitions.GetGood(deposit.Good).GrowsUp) && !IsCoveredUp(view, deposit))
            .Select(deposit => deposit.Position.ToGodot())];
        if (stumps.SequenceEqual(_shown))
        {
            return;
        }

        _shown.Clear();
        _shown.AddRange(stumps);
        Multimesh.InstanceCount = stumps.Length;
        for (int i = 0; i < stumps.Length; i++)
        {
            // No two next to each other are turned the same.
            Basis turn = new Basis(Vector3.Up, (stumps[i].X * 1.7f) + (stumps[i].Z * 2.9f)).Scaled(Vector3.One * _size);
            Multimesh.SetInstanceTransform(i, new Transform3D(turn, stumps[i]));
        }
    }

    private bool IsCoveredUp(MatchView view, DepositView deposit)
    {
        foreach (BuildingView building in view.Buildings)
        {
            if (Mathf.Abs(building.Position.X - deposit.Position.X) < (building.Footprint.X * 0.5f) + 0.3f && Mathf.Abs(building.Position.Z - deposit.Position.Z) < (building.Footprint.Y * 0.5f) + 0.3f)
            {
                return true;
            }
        }

        if (view.Roads is not RoadsView roads)
        {
            return false;
        }

        // A stump is small, so only the cells round the middle count: four that meet there, or the one it lies in.
        var grid = BuildGrid.For(_matchController!.StartSettings());
        return new[] { -0.4f, 0.4f }.SelectMany(x => new[] { -0.4f, 0.4f }.Select(z => deposit.Position + new System.Numerics.Vector3(x, 0f, z)))
            .Any(place => grid.TryCellAt(place, out int x, out int z) && roads.At(x, z).Kind != RoadKind.None);
    }
}
