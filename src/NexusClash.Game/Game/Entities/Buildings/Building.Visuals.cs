using Godot;
using NexusClash.Match;
using NexusClash.Simulation;

namespace NexusClash.Entities.Buildings;

public sealed partial class Building
{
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

        if (_navObstacle != null && GodotObject.IsInstanceValid(_navObstacle))
        {
            float hx = footprint.X * 0.5f;
            float hz = footprint.Y * 0.5f;
            Vector3[] current = _navObstacle.Vertices;
            if (current.Length != 4
                || !Mathf.IsEqualApprox(current[0].X, -hx)
                || !Mathf.IsEqualApprox(current[0].Z, -hz)
                || !Mathf.IsEqualApprox(current[2].X, hx)
                || !Mathf.IsEqualApprox(current[2].Z, hz))
            {
                _navObstacle.Vertices = new[]
                {
                    new Vector3(-hx, 0f, -hz),
                    new Vector3(hx, 0f, -hz),
                    new Vector3(hx, 0f, hz),
                    new Vector3(-hx, 0f, hz)
                };
            }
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
