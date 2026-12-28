using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.MapGeneration;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Systems.Construction;

namespace NexusClash.World.Clearing;

/// <summary>
/// Shows what Workers would clear, authored in clearing_overlay.tscn: a frame round the area the player drags, and a tint on the pieces in it, on the one under the cursor, or on those that
/// the building or road in hand would stand on. Only pieces the player knows of are marked.
/// </summary>
public sealed partial class ClearingOverlay : Node3D
{
    /// <summary>The frame follows the ground in steps of so many metres.</summary>
    private const float Step = 1f;

    [Export] private MatchController? _matchController;
    [Export] private BuildingPlacementController? _placement;
    [Export] private HumanPlayerInput? _playerInput;
    [Export] private MeshInstance3D _frame = null!;
    [Export] private Material _mark = null!;
    [Export] private float _frameWidth = 0.3f;
    [Export] private float _lift = 0.15f;

    private readonly HashSet<EntityId> _marked = [];
    private ClearingPreview? _shown;
    private ClearArea? _framed;

    /// <summary>The pieces that are marked now.</summary>
    public IReadOnlySet<EntityId> Marked => _marked;

    /// <summary>The area with a frame round it; null for none.</summary>
    public ClearArea? Framed => _framed;

    public override void _Process(double delta) => Draw();

    public override void _ExitTree() => Mark(null);

    /// <summary>Draws what the player has in hand now, as the game does every frame.</summary>
    public void Draw()
    {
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
            SetMark(gone, null);
        }

        foreach (EntityId piece in wanted.Where(_marked.Add))
        {
            SetMark(piece, _mark);
        }
    }

    private void SetMark(EntityId id, Material? mark)
    {
        if (_matchController != null && IsInstanceValid(_matchController) && _matchController.TryGetDeposit(id, out Deposit? deposit))
        {
            deposit.Mark = mark;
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

    /// <summary>A band along the edges of <paramref name="area"/>, on the ground.</summary>
    private ArrayMesh FrameRound(ClearArea area, MapTerrain? terrain)
    {
        Vector3 center = area.Center.ToGodot() with { Y = 0f };
        Vector3 along = area.Along.ToGodot();
        Vector3 across = new(-along.Z, 0f, along.X);
        Vector3 x = along * area.HalfWidth;
        Vector3 z = across * area.HalfDepth;
        Vector3[] corners = [center - x - z, center + x - z, center + x + z, center - x + z];
        Vector3[] inwards = [across, -along, -across, along];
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
                points.Add(at + (inwards[side] * _frameWidth) + up);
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
