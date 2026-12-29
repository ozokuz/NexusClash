using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Entities.Buildings;

/// <summary>How a placement ghost is tinted.</summary>
public enum PlacementPreviewState
{
    Valid = 0,
    /// <summary>The spot is fine but the Stockpile does not cover the cost yet (amber).</summary>
    WaitingForGoods = 1,
    Invalid = 2
}

/// <summary>
/// Builds and tints building placement ghosts (footprint box, base plate, and optional range ring)
/// using cached transparent materials. The box, the plate and the grid tiles show through the Deposits
/// in front of them, as rock and trees would hide them (#318); the player sees only Deposits the Team knows.
/// </summary>
public static class BuildingPlacementPreview
{
    private static readonly Dictionary<string, StandardMaterial3D> _materialCache = new();

    private static readonly Color _previewValidColor = new(0.22f, 0.86f, 0.56f, 0.48f);
    private static readonly Color _previewInvalidColor = new(0.92f, 0.28f, 0.25f, 0.52f);
    /// <summary>Amber (UiTheme.Amber): the spot is fine, the Stockpile does not cover the cost yet.</summary>
    private static readonly Color _previewWaitingColor = new(0.95f, 0.70f, 0.24f, 0.52f);
    private static readonly Color _rangeRingColor = new(0.36f, 0.86f, 0.79f, 0.35f);
    private static readonly Color _cellFreeColor = new(0.22f, 0.86f, 0.56f, 0.38f);
    private static readonly Color _cellBlockedColor = new(0.92f, 0.28f, 0.25f, 0.45f);
    private static readonly Color _ringFreeColor = new(0.85f, 0.9f, 0.95f, 0.12f);
    private static readonly Color _ringBlockedColor = new(0.92f, 0.28f, 0.25f, 0.2f);

    /// <summary>What deposit.gdshader and rock_mass.gdshader write to the stencil where a Deposit is drawn.</summary>
    private const int DepositStencil = 1;

    /// <summary>Drawn after the marks on what is to be cleared (clearing_overlay.tscn).</summary>
    private const int ThroughDepositsPriority = 4;

    public static Node3D CreatePlacementPreview(DefinitionId type, Vector2 footprint, float previewRange, out MeshInstance3D[] tintRenderers)
    {
        Node3D root = new() { Name = $"PlacementPreview_{type}" };
        StandardMaterial3D validMat = GetTransparentMaterial("PreviewValid", _previewValidColor);

        MeshInstance3D footprintBox = CreateBox(
            root,
            "FootprintBox",
            new Vector3(0f, 0.65f, 0f),
            new Vector3(footprint.X, 1.3f, footprint.Y),
            Vector3.Zero,
            validMat);

        MeshInstance3D baseOutline = CreateBox(
            root,
            "BasePlate",
            new Vector3(0f, 0.04f, 0f),
            new Vector3(footprint.X + 0.16f, 0.06f, footprint.Y + 0.16f),
            Vector3.Zero,
            validMat);

        tintRenderers = new[] { footprintBox, baseOutline };

        if (previewRange > 0.5f)
        {
            StandardMaterial3D ringMat = GetTransparentMaterial("StationRangeRing", _rangeRingColor, showsThroughDeposits: false);
            CreateRangeRing(root, previewRange, ringMat);
        }

        return root;
    }

    public static void SetPreviewValidity(MeshInstance3D[]? renderers, bool isValid)
    {
        SetPreviewState(renderers, isValid ? PlacementPreviewState.Valid : PlacementPreviewState.Invalid);
    }

    /// <summary>Tints a placement ghost: green valid, amber waiting for goods, red invalid spot.</summary>
    public static void SetPreviewState(MeshInstance3D[]? renderers, PlacementPreviewState state)
    {
        if (renderers == null)
        {
            return;
        }

        StandardMaterial3D mat = GetPreviewMaterial(state);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && GodotObject.IsInstanceValid(renderers[i]))
            {
                renderers[i].MaterialOverride = mat;
            }
        }
    }

    /// <summary>The shared ghost material for <paramref name="state"/>.</summary>
    public static StandardMaterial3D GetPreviewMaterial(PlacementPreviewState state)
    {
        return state switch
        {
            PlacementPreviewState.Valid => GetTransparentMaterial("PreviewValid", _previewValidColor),
            PlacementPreviewState.WaitingForGoods => GetTransparentMaterial("PreviewWaiting", _previewWaitingColor),
            _ => GetTransparentMaterial("PreviewInvalid", _previewInvalidColor)
        };
    }

    /// <summary>
    /// The shared material of a Build grid overlay tile: strong for a cell under the footprint
    /// (green free, red blocked), faint for the ring of cells round it.
    /// </summary>
    public static StandardMaterial3D GetCellMaterial(bool isFootprint, bool isFree) => (isFootprint, isFree) switch
    {
        (true, true) => GetTransparentMaterial("GridCellFree", _cellFreeColor),
        (true, false) => GetTransparentMaterial("GridCellBlocked", _cellBlockedColor),
        (false, true) => GetTransparentMaterial("GridRingFree", _ringFreeColor),
        _ => GetTransparentMaterial("GridRingBlocked", _ringBlockedColor),
    };

    private static void CreateRangeRing(Node3D parent, float radius, StandardMaterial3D mat)
    {
        const int segments = 32;
        Node3D ringRoot = new() { Name = "GatherRangeRing" };
        parent.AddChild(ringRoot);

        float segmentLength = (2f * Mathf.Pi * radius) / segments;
        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.Pi * 2f;
            Vector3 pos = new(Mathf.Cos(angle) * radius, 0.05f, Mathf.Sin(angle) * radius);
            Vector3 rot = new(0f, -Mathf.RadToDeg(angle), 0f);
            CreateBox(ringRoot, $"Seg_{i}", pos, new Vector3(0.18f, 0.04f, segmentLength * 0.92f), rot, mat);
        }
    }

    private static MeshInstance3D CreateBox(
        Node3D parent,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Vector3 localRotDegrees,
        StandardMaterial3D mat)
    {
        MeshInstance3D instance = new()
        {
            Name = name,
            Mesh = new BoxMesh { Size = Vector3.One },
            Position = localPos,
            RotationDegrees = localRotDegrees,
            Scale = localScale,
            MaterialOverride = mat
        };
        parent.AddChild(instance);
        return instance;
    }

    private static StandardMaterial3D GetTransparentMaterial(string key, Color color, bool showsThroughDeposits = true)
    {
        if (_materialCache.TryGetValue(key, out StandardMaterial3D? cached) && cached != null)
        {
            return cached;
        }

        StandardMaterial3D mat = new()
        {
            ResourceName = key,
            AlbedoColor = color,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled
        };
        if (showsThroughDeposits)
        {
            // Again where it lies behind something, and only where that is a Deposit.
            var behind = (StandardMaterial3D)mat.Duplicate();
            behind.ResourceName = $"{key}ThroughDeposits";
            behind.RenderPriority = ThroughDepositsPriority;
            behind.DepthTest = BaseMaterial3D.DepthTestEnum.Inverted;
            behind.StencilMode = BaseMaterial3D.StencilModeEnum.Custom;
            behind.StencilFlags = (int)BaseMaterial3D.StencilFlagsEnum.Read;
            behind.StencilCompare = BaseMaterial3D.StencilCompareEnum.Equal;
            behind.StencilReference = DepositStencil;
            mat.NextPass = behind;
        }

        _materialCache[key] = mat;
        return mat;
    }
}
