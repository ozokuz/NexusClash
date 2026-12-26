using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.World;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    private BiggerVisuals? _biggerVisuals;
    private (System.Numerics.Vector3 Position, float Yaw)? _shownAt;

    /// <summary>What shows that it was made Bigger or is folded; null on one that wasn't.</summary>
    public BiggerVisuals? BiggerVisuals => _biggerVisuals;

    /// <summary>The Goods that lie here; null where Goods lie in a Stockpile.</summary>
    public GoodsPallets? GoodsPallets { get; private set; }

    /// <summary>Applies the owning side's material to all authored side material slots and the construction core.</summary>
    public void ApplySideMaterials(SideId ownerSide)
    {
        StandardMaterial3D? mat = (_sidePalette ?? SidePaletteResource.Default).Of(ownerSide).BuildingMaterial;
        if (mat == null)
        {
            return;
        }

        for (int i = 0; i < _sideMaterialSlots.Length; i++)
        {
            MeshInstance3D? mesh = _sideMaterialSlots[i];
            if (mesh != null && GodotObject.IsInstanceValid(mesh))
            {
                mesh.MaterialOverride = mat;
            }
        }

        _constructionVisuals?.ApplySideMaterial(mat);
    }

    /// <summary>Shows what stands around the building at <paramref name="level"/> of its Side's Rule state; nothing at 0.</summary>
    public void ShowLevel(int level)
    {
        for (int i = 0; i < _levelVisuals.Length; i++)
        {
            _levelVisuals[i].Visible = i < level;
        }
    }

    /// <summary>Puts what lies in the building on pallets in front of it; a Match mode with a Stockpile never has any.</summary>
    private void ShowGoods(ValueList<StoreView> stores)
    {
        if (stores.Count > 0 || GoodsPallets != null)
        {
            GoodsPallets ??= GoodsPallets.Create(this);
            GoodsPallets.Show(stores, _footprintSize, MatchController.FindFor(this)?.Config?.Goods ?? MatchGoods.Shipped);
        }
    }

    /// <summary>Stands the building where <paramref name="view"/> has it, once that is somewhere else than before: it was folded and opened there.</summary>
    private void ShowPlace(BuildingView view)
    {
        if (_shownAt is { } before && before != (view.Position, view.Yaw))
        {
            Position = view.Position.ToGodot();
            Rotation = new Vector3(0f, view.Yaw, 0f);
        }

        _shownAt = (view.Position, view.Yaw);
    }

    private void ShowChanges(BiggerView? bigger, bool isFolded)
    {
        if (bigger != null || isFolded)
        {
            _biggerVisuals ??= BiggerVisuals.Create(this, _footprintSize);
            _biggerVisuals.Show(bigger, isFolded, _operationalVisuals);
        }
        else if (_biggerVisuals != null)
        {
            // It was folded and has opened, or a Replay went back to before it was made Bigger.
            _biggerVisuals.QueueFree();
            _biggerVisuals = null;
            if (_operationalVisuals != null)
            {
                _operationalVisuals.Scale = Vector3.One;
            }
        }
    }

    /// <summary>Shows only the operational meshes for <paramref name="ownerSide"/> (used by build-bar preview rendering).</summary>
    public void ShowOperationalPreview(SideId ownerSide)
    {
        ApplySideMaterials(ownerSide);
        if (_operationalVisuals != null && GodotObject.IsInstanceValid(_operationalVisuals))
        {
            _operationalVisuals.Visible = true;
        }

        Node3D? conVis = ConstructionVisuals;
        if (conVis != null && GodotObject.IsInstanceValid(conVis))
        {
            conVis.Visible = false;
        }

        if (_selectionOutline != null && GodotObject.IsInstanceValid(_selectionOutline))
        {
            _selectionOutline.Visible = false;
        }
    }

    private void ApplyVisualState()
    {
        Node3D? opVis = OperationalVisuals;
        if (opVis != null && GodotObject.IsInstanceValid(opVis))
        {
            opVis.Visible = !_isUnderConstruction;
        }

        Node3D? conVis = ConstructionVisuals;
        if (conVis != null && GodotObject.IsInstanceValid(conVis))
        {
            conVis.Visible = _isUnderConstruction;
        }

        ReapplyPlayerVisibility();
    }

    private void ApplyFootprintGeometry(Vector2 footprint)
    {
        if (footprint.X <= 0.01f || footprint.Y <= 0.01f)
        {
            return;
        }

        CollisionShape3D? shapeNode = _hitShape;
        if (shapeNode == null && _hitBody != null && GodotObject.IsInstanceValid(_hitBody))
        {
            int childCount = _hitBody.GetChildCount();
            for (int i = 0; i < childCount; i++)
            {
                if (_hitBody.GetChild(i) is CollisionShape3D childShape)
                {
                    shapeNode = childShape;
                    break;
                }
            }
        }

        if (shapeNode != null && GodotObject.IsInstanceValid(shapeNode) && shapeNode.Shape is BoxShape3D existingBox
            && (!Mathf.IsEqualApprox(existingBox.Size.X, footprint.X) || !Mathf.IsEqualApprox(existingBox.Size.Z, footprint.Y)))
        {
            shapeNode.Shape = new BoxShape3D { Size = new Vector3(footprint.X, existingBox.Size.Y, footprint.Y) };
        }
    }

    private void UpdateConstructionVisualProgress()
    {
        if (_constructionVisuals != null && GodotObject.IsInstanceValid(_constructionVisuals))
        {
            _constructionVisuals.SetProgress(ConstructionProgress);
        }
    }
}
