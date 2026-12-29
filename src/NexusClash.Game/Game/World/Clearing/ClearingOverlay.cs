using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Construction;

namespace NexusClash.World.Clearing;

/// <summary>
/// Shows what Workers would clear, authored in clearing_overlay.tscn: a frame round the area the player drags or a ring round the brush, and a tint on the pieces in it, on the one under the
/// cursor, or on those that the building or road in hand would stand on. Another tint stays on whatever the player's Team is about to clear, as long as the Clear Order, the
/// Construction site, the stake or the planned road stands (<see cref="GroundToClear"/>). Only pieces the player knows of are marked. A tint is part of how <see cref="DepositBatches"/> draws a piece, so many cost no more nodes.
/// </summary>
public sealed partial class ClearingOverlay : Node3D
{
    /// <summary>The frame follows the ground in steps of so many metres.</summary>
    private const float Step = 1f;

    /// <summary>How many corners the ring round the brush has.</summary>
    private const int RingCorners = 40;

    [Export] private MatchController? _matchController;
    [Export] private BuildingPlacementController? _placement;
    [Export] private HumanPlayerInput? _playerInput;
    [Export] private MeshInstance3D _frame = null!;
    [Export] private Material _mark = null!;
    [Export] private Material _orderedMark = null!;
    [Export] private float _frameWidth = 0.3f;
    [Export] private float _lift = 0.15f;

    private readonly HashSet<EntityId> _marked = [];
    private readonly HashSet<EntityId> _ordered = [];

    /// <summary>The standing pieces that were looked at for <see cref="_ground"/>: a piece never moves, so once is enough.</summary>
    private readonly HashSet<EntityId> _asked = [];
    private GroundToClear? _ground;
    private MatchView? _view;
    private ClearingPreview? _shown;
    private ClearArea? _framed;

    /// <summary>The known pieces the Team is about to clear, by an Order or for what it builds.</summary>
    public IReadOnlySet<EntityId> Ordered => _ordered;

    /// <summary>The pieces that are marked for what the player has in hand now.</summary>
    public IReadOnlySet<EntityId> Marked => _marked;

    /// <summary>The area with a frame round it; null for none.</summary>
    public ClearArea? Framed => _framed;

    public override void _Process(double delta) => Draw();

    public override void _ExitTree()
    {
        Mark(null);
        MarkOrders(null, []);
    }

    /// <summary>Draws what the player has in hand now, as the game does every frame.</summary>
    public void Draw()
    {
        if (_matchController?.LastView is MatchView view && !ReferenceEquals(view, _view))
        {
            _view = view;
            MarkOrders(_matchController is { Definitions: MatchDefinitions definitions } ? GroundToClear.Of(view, definitions, _matchController.StartSettings()) : null, view.Deposits);
        }

        ClearDraft? draft = _playerInput?.ClearDraft;
        Mark(draft?.Preview ?? _placement?.Clearing);
        Frame(draft?.Area);
    }

    private void Mark(ClearingPreview? clearing)
    {
        if (ReferenceEquals(_shown, clearing))
        {
            return;
        }

        _shown = clearing;
        HashSet<EntityId> wanted = [.. clearing?.Pieces.Select(piece => piece.Id) ?? []];
        foreach (EntityId gone in _marked.Where(id => !wanted.Contains(id)).ToArray())
        {
            _marked.Remove(gone);
            ShowMark(gone);
        }

        foreach (EntityId piece in wanted.Where(_marked.Add))
        {
            ShowMark(piece);
        }
    }

    /// <summary>Marks what the Team is to clear. While there is anything, a new view costs a look at each Deposit the Team knows, and more only when the ground is another.</summary>
    private void MarkOrders(GroundToClear? ground, ValueList<DepositView> deposits)
    {
        if (ground is { IsEmpty: true })
        {
            ground = null;
        }

        if (!ReferenceEquals(ground, _ground) && ground?.IsSameAs(_ground) != true)
        {
            _ground = ground;
            _asked.Clear();
            HashSet<EntityId> meant = [.. deposits.Where(IsOrdered).Select(piece => piece.Id)];
            foreach (EntityId gone in _ordered.Where(id => !meant.Contains(id)).ToArray())
            {
                _ordered.Remove(gone);
                ShowMark(gone);
            }
        }

        if (_ground == null)
        {
            return;
        }

        foreach (DepositView piece in deposits)
        {
            if (piece.Fill == null)
            {
                continue;
            }

            if (piece.IsDepleted)
            {
                _asked.Remove(piece.Id);
                if (_ordered.Remove(piece.Id))
                {
                    ShowMark(piece.Id);
                }
            }
            else if (_asked.Add(piece.Id) && IsOrdered(piece) && _ordered.Add(piece.Id))
            {
                ShowMark(piece.Id);
            }
        }
    }

    private bool IsOrdered(DepositView piece) => !piece.IsDepleted && _ground?.Holds(piece) == true;

    private void ShowMark(EntityId id)
    {
        if (_matchController != null && IsInstanceValid(_matchController) && _matchController.TryGetDeposit(id, out Deposit? deposit))
        {
            deposit.Mark = _marked.Contains(id) ? _mark : _ordered.Contains(id) ? _orderedMark : null;
        }
    }

    private void Frame(ClearArea? area)
    {
        if (_framed == area)
        {
            return;
        }

        _framed = area;
        _frame.Visible = area != null;
        _frame.Mesh = area is ClearArea shown ? FrameRound(shown, _matchController?.Map?.Terrain) : null;
    }

    /// <summary>A band along the edges of <paramref name="area"/>, or round the brush where it is now, on the ground.</summary>
    private ArrayMesh FrameRound(ClearArea area, MapTerrain? terrain)
    {
        if (area.Stroke is ClearStroke { Corners.Count: > 0 } stroke)
        {
            float radius = (float)stroke.Radius / ClearStroke.StepsPerMetre;
            Vector3 brush = stroke.Corners[^1].Place.ToGodot();
            Vector3[] outwards = [.. Enumerable.Range(0, RingCorners).Select(i => Vector3.Right.Rotated(Vector3.Up, -i * Mathf.Tau / RingCorners))];
            return Band([.. outwards.Select(way => brush + (way * radius))], [.. outwards.Select(way => -way)], [.. outwards.Select((_, i) => -outwards[(i + 1) % RingCorners])], terrain);
        }

        Vector3 center = area.Center.ToGodot() with { Y = 0f };
        Vector3 along = area.Along.ToGodot();
        Vector3 across = new(-along.Z, 0f, along.X);
        Vector3 x = along * area.HalfWidth;
        Vector3 z = across * area.HalfDepth;
        Vector3[] corners = [center - x - z, center + x - z, center + x + z, center - x + z];
        Vector3[] inwards = [across, -along, -across, along];
        return Band(corners, inwards, inwards, terrain);
    }

    /// <summary>A band from each of <paramref name="corners"/> to the next, as wide as the frame towards <paramref name="inwards"/> where the side begins and <paramref name="inwardsAtEnd"/> where it ends.</summary>
    private ArrayMesh Band(Vector3[] corners, Vector3[] inwards, Vector3[] inwardsAtEnd, MapTerrain? terrain)
    {
        List<Vector3> points = [];
        List<int> triangles = [];
        for (int side = 0; side < corners.Length; side++)
        {
            Vector3 from = corners[side];
            Vector3 to = corners[(side + 1) % corners.Length];
            int steps = Mathf.Max(1, Mathf.CeilToInt(from.DistanceTo(to) / Step));
            for (int i = 0; i <= steps; i++)
            {
                Vector3 at = from.Lerp(to, (float)i / steps);
                Vector3 up = Vector3.Up * ((terrain?.HeightAt(at.ToNumerics()) ?? 0f) + _lift);
                points.Add(at + up);
                points.Add(at + (inwards[side].Lerp(inwardsAtEnd[side], (float)i / steps) * _frameWidth) + up);
                if (i > 0)
                {
                    int last = points.Count - 4;
                    triangles.AddRange([last, last + 1, last + 2, last + 1, last + 3, last + 2]);
                }
            }
        }

        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = triangles.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
