using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Roads;
using NexusClash.Simulation.Views;

namespace NexusClash.World.Growth;

/// <summary>
/// The stumps of felled trees that come back in time, authored in tree_stumps.tscn (rock and snow leave none): where the viewer knows of one, and nothing was built or laid over it. One MultiMesh draws them all, and
/// another the shoots beside those that come back soon. They are worked out anew only when a stump, a building or a road changed.
/// </summary>
public sealed partial class TreeStumps : MultiMeshInstance3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _stump = null!;
    [Export] private float _size = 1.5f;
    [Export] private MultiMeshInstance3D _shoots = null!;
    [Export] private PackedScene _shoot = null!;
    [Export] private float _shootSize = 2f;

    /// <summary>How far from the middle of its stump a shoot stands.</summary>
    [Export] private float _shootDistance = 0.75f;

    private readonly List<Vector3> _shown = [];
    private readonly List<Vector3> _shownShoots = [];
    private readonly List<DepositView> _stumps = [];
    private int _seen;
    private RoadsView? _roadsSeen;

    /// <summary>Where the stumps stand.</summary>
    public IReadOnlyList<Vector3> Shown => _shown;

    /// <summary>Where the stumps with a shoot stand.</summary>
    public IReadOnlyList<Vector3> ShownShoots => _shownShoots;

    public override void _EnterTree()
    {
        Multimesh = MultiMeshOf(_stump);
        _shoots.Multimesh = MultiMeshOf(_shoot);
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

    private static MultiMesh MultiMeshOf(PackedScene scene)
    {
        Node model = scene.Instantiate();
        var all = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = model.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>().First().Mesh,
        };
        model.Free();
        return all;
    }

    private void Draw(MatchView view)
    {
        if (_matchController?.Definitions is not { } definitions || !TakeIn(view, definitions))
        {
            return;
        }

        _shown.Clear();
        _shownShoots.Clear();
        var grid = BuildGrid.For(_matchController.StartSettings());
        foreach (DepositView stump in _stumps)
        {
            if (!IsCoveredUp(view, grid, stump))
            {
                _shown.Add(stump.Position.ToGodot());
                if (stump.Youth == DepositYouth.Shoot)
                {
                    _shownShoots.Add(stump.Position.ToGodot());
                }
            }
        }

        Place(Multimesh, _shown, _size, 0f);
        Place(_shoots.Multimesh, _shownShoots, _shootSize, _shootDistance);
    }

    /// <summary>Finds the stumps of <paramref name="view"/>; false when they, the buildings and the roads are as they were.</summary>
    private bool TakeIn(MatchView view, MatchDefinitions definitions)
    {
        _stumps.Clear();
        HashCode seen = default;
        foreach (DepositView deposit in view.Deposits)
        {
            if (deposit is { WillReturn: true, IsDepleted: true } && (deposit.Fill is DefinitionId fill ? _matchController!.Config.FindFill(fill)?.IsMass != true : definitions.GetGood(deposit.Good).GrowsUp))
            {
                _stumps.Add(deposit);
                seen.Add(deposit.Id);
                seen.Add(deposit.Youth);
            }
        }

        if (_stumps.Count > 0)
        {
            foreach (BuildingView building in view.Buildings)
            {
                seen.Add(building.Id);
            }
        }

        int now = seen.ToHashCode();
        if (now == _seen && Equals(_roadsSeen, view.Roads))
        {
            return false;
        }

        (_seen, _roadsSeen) = (now, view.Roads);
        return true;
    }

    private static void Place(MultiMesh meshes, List<Vector3> places, float size, float aside)
    {
        meshes.InstanceCount = places.Count;
        for (int i = 0; i < places.Count; i++)
        {
            // No two next to each other are turned the same.
            float turn = (places[i].X * 1.7f) + (places[i].Z * 2.9f);
            meshes.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, turn).Scaled(Vector3.One * size), places[i] + (Vector3.Right.Rotated(Vector3.Up, turn) * aside)));
        }
    }

    private static bool IsCoveredUp(MatchView view, BuildGrid grid, DepositView deposit)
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
        return new[] { -0.4f, 0.4f }.SelectMany(x => new[] { -0.4f, 0.4f }.Select(z => deposit.Position + new System.Numerics.Vector3(x, 0f, z)))
            .Any(place => grid.TryCellAt(place, out int x, out int z) && roads.At(x, z).Kind != RoadKind.None);
    }
}
