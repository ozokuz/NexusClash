using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
    private BiggerVisuals? _biggerVisuals;

    /// <summary>What shows that it was made Bigger; null on one that wasn't.</summary>
    public BiggerVisuals? BiggerVisuals => _biggerVisuals;

    /// <summary>The Goods that lie here; null where Goods lie in a Stockpile.</summary>
    public GoodsPallets? GoodsPallets { get; private set; }

    /// <summary>Its lamps, its smoke and its shade; null where it has no part in a network.</summary>
    public BuildingPowerVisuals? PowerVisuals { get; private set; }

    /// <summary>Where wires reach it.</summary>
    public Vector3 WirePoint => PowerVisuals?.WirePoint ?? GlobalPosition;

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

    /// <summary>Shows lamps, fire and jars once it has a part in a network; a Match mode without power never makes any.</summary>
    private void ShowPower(BuildingPowerView? power)
    {
        if (power == null || _operationalVisuals == null)
        {
            // While it is made anew after a Replay went back, its meshes are hidden and the lamps with them.
            return;
        }

        PowerVisuals ??= BuildingPowerVisuals.Create(_operationalVisuals, _footprintSize, _powerLamp, _wirePoint, _smokePoint);
        BuildingPowerDefinition? own = Definition?.Power;
        bool standsStill = own != null || power.Detail?.NeedsPower == true || (power.Detail == null && Config?.FactionOf(Side).Power?.StandsStillWithout == true);
        PowerVisuals.Show(power, own is { Stores: > 0 }, standsStill, isWired: standsStill || power.Look != PowerLook.Dark || power.Detail?.Island != null);
    }

    private void ShowBigger(BiggerView? bigger)
    {
        if (bigger != null)
        {
            _biggerVisuals ??= BiggerVisuals.Create(this, _footprintSize);
            _biggerVisuals.Show(bigger, _operationalVisuals);
        }
        else if (_biggerVisuals != null)
        {
            // A Replay went back to before it was made Bigger.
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
