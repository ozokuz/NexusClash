using Godot;
using NexusClash.App;

namespace NexusClash.Entities.Buildings.ConstructionSite;

/// <summary>
/// A Construction site, authored in construction_site.tscn for any footprint: a floor of slabs, scaffolding round it, and walls that rise out of
/// the ground from 0% to 100% progress with an edge in the Side's colour.
/// </summary>
public sealed partial class ConstructionSiteVisuals : Node3D
{
    private const float CoreMinHeight = 0.3f;
    private const float CoreMaxHeight = 1.35f;
    private const float FloorTop = 0.24f;

    /// <summary>How much narrower than the footprint the floor and the edge on the walls are.</summary>
    private const float FloorMargin = 0.15f;
    private const float CoreMargin = 0.85f;

    /// <summary>The edge of a small site is at least this share of it.</summary>
    private const float LeastCore = 0.6f;

    [Export] private MultiMeshInstance3D _foundation = null!;
    [Export] private FootprintRing _walls = null!;
    [Export] private FootprintRing _scaffold = null!;

    /// <summary>The cloths on the scaffolding, in the Side's colour.</summary>
    [Export] private FootprintRing _cloths = null!;

    /// <summary>The edge in the Side's colour. It is a frame of one metre, which stretches to the footprint.</summary>
    [Export] private MeshInstance3D _core = null!;
    [Export] private PackedScene _slab = null!;
    [Export] private PackedScene _frame = null!;

    private Vector2 _footprint;
    private bool _isLaid;

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged)
        {
            LayOnceVisible();
        }
    }

    /// <summary>Fits the site to <paramref name="footprint"/>. Nothing is laid before it is visible, as most buildings never show it.</summary>
    public void ApplyFootprint(Vector2 footprint)
    {
        _isLaid &= _footprint == footprint;
        _footprint = footprint;
        _core.Scale = new Vector3(Mathf.Max(footprint.X - CoreMargin, footprint.X * LeastCore), _core.Scale.Y, Mathf.Max(footprint.Y - CoreMargin, footprint.Y * LeastCore));
        LayOnceVisible();
    }

    /// <summary>Applies the owning side's side material to the edge on the walls and the cloths.</summary>
    public void ApplySideMaterial(StandardMaterial3D? sideMaterial)
    {
        if (sideMaterial != null)
        {
            _core.MaterialOverride = sideMaterial;
            _cloths.MaterialOverride = sideMaterial;
        }
    }

    /// <summary>Raises the walls and their edge to <paramref name="progress"/> in [0, 1].</summary>
    public void SetProgress(float progress)
    {
        float height = Mathf.Lerp(CoreMinHeight, CoreMaxHeight, Mathf.Clamp(progress, 0f, 1f));
        _core.Scale = _core.Scale with { Y = height };
        _core.Position = new Vector3(0f, FloorTop + (height * 0.5f), 0f);
        // What isn't built yet is still in the ground.
        _walls.Position = new Vector3(0f, FloorTop + height - CoreMaxHeight, 0f);
        LayOnceVisible();
    }

    private void LayOnceVisible()
    {
        if (_isLaid || !Visible || _footprint == Vector2.Zero)
        {
            return;
        }

        _isLaid = true;
        _core.Mesh = ModelMeshes.Of(_frame, "SideColor");
        _walls.Lay(_footprint);
        _scaffold.Lay(_footprint);
        _cloths.Lay(_footprint);
        int columns = Mathf.Max(1, Mathf.RoundToInt(_footprint.X));
        int rows = Mathf.Max(1, Mathf.RoundToInt(_footprint.Y));
        var slab = new Vector2((_footprint.X - FloorMargin) / columns, (_footprint.Y - FloorMargin) / rows);
        _foundation.Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = ModelMeshes.Of(_slab),
            InstanceCount = columns * rows,
        };
        for (int i = 0; i < columns * rows; i++)
        {
            int column = i % columns;
            int row = i / columns;
            // Turned by quarters, so that no pattern shows.
            Basis turned = Basis.FromScale(new Vector3(slab.X, 1f, slab.Y)) * new Basis(Vector3.Up, ((column * 3) + (row * 5) + (column * row)) % 4 * Mathf.Pi / 2f);
            _foundation.Multimesh.SetInstanceTransform(i, new Transform3D(turned, new Vector3((column + 0.5f - (columns * 0.5f)) * slab.X, 0f, (row + 0.5f - (rows * 0.5f)) * slab.Y)));
        }
    }
}
