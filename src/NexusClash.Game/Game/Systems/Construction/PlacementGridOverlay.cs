using System.Collections.Generic;
using Godot;
using NexusClash.Entities.Buildings;

namespace NexusClash.Systems.Construction;

/// <summary>One Build grid cell the placement overlay draws: where it is, whether the footprint covers it, and whether it is free to build on.</summary>
public readonly record struct PlacementOverlayCell(Vector3 Center, bool IsFootprint, bool IsFree);

/// <summary>
/// The local Build grid drawn under a placement ghost (ADR 0014): one flat tile per cell of the
/// footprint and a ring of cells round it, tinted by whether each cell is free. Tiles are made as
/// needed and reused while placing.
/// </summary>
public sealed class PlacementGridOverlay
{
    private const float TileSize = 0.92f;
    private const float TileLift = 0.03f;

    private readonly List<MeshInstance3D> _tiles = new();
    private readonly List<PlacementOverlayCell> _shown = new();

    public PlacementGridOverlay()
    {
        Root = new Node3D { Name = "PlacementGridOverlay", TopLevel = true };
    }

    /// <summary>The node holding the tiles; add it to the scene beside the ghost.</summary>
    public Node3D Root { get; }

    /// <summary>The cells drawn by the last <see cref="Show"/>. For verifiers.</summary>
    public IReadOnlyList<PlacementOverlayCell> ShownCells => _shown;

    /// <summary>Draws <paramref name="cells"/>, hiding any tiles left over from a larger footprint.</summary>
    public void Show(IReadOnlyList<PlacementOverlayCell> cells)
    {
        _shown.Clear();
        _shown.AddRange(cells);
        while (_tiles.Count < cells.Count)
        {
            MeshInstance3D tile = new()
            {
                Name = $"Cell_{_tiles.Count}",
                Mesh = new BoxMesh { Size = new Vector3(TileSize, 0.02f, TileSize) },
            };
            Root.AddChild(tile);
            _tiles.Add(tile);
        }

        for (int i = 0; i < _tiles.Count; i++)
        {
            MeshInstance3D tile = _tiles[i];
            if (i >= cells.Count)
            {
                tile.Visible = false;
                continue;
            }

            PlacementOverlayCell cell = cells[i];
            tile.Visible = true;
            tile.Position = cell.Center + new Vector3(0f, TileLift, 0f);
            tile.MaterialOverride = BuildingPlacementPreview.GetCellMaterial(cell.IsFootprint, cell.IsFree);
        }

        Root.Visible = cells.Count > 0;
    }

    /// <summary>Hides every tile.</summary>
    public void Hide()
    {
        _shown.Clear();
        Root.Visible = false;
    }
}
