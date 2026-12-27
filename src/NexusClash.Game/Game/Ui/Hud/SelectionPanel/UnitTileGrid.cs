using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The tiles of the multi-Unit Info card, authored in unit_tile_grid.tscn: one
/// <see cref="UnitTile"/> per selected Unit, in the order of the match's Unit catalogue, each
/// Unit definition in its own grid. At most <see cref="MaxTiles"/> tiles are shown; the rest are counted as "+N".
/// Tiles are pooled, so refreshing every frame only rebinds them.
/// </summary>
public sealed partial class UnitTileGrid : VBoxContainer
{
    public const int MaxTiles = 24;

    [Export] private PackedScene _tileScene = null!;
    [Export] private PackedScene _gridScene = null!;
    [Export] private VBoxContainer _grids = null!;
    [Export] private Label _moreText = null!;

    private readonly Dictionary<DefinitionId, (GridContainer Grid, List<UnitTile> Pool)> _byType = [];
    private UnitCatalog? _shownUnits;
    private readonly List<UnitTile> _shown = new();

    /// <summary>Raised with the clicked tile's Unit id and whether <see cref="Player.GameActions.AddModifier"/> was held.</summary>
    public event Action<EntityId, bool>? TileClicked;

    public int TileCount => _shown.Count;
    public UnitTile Tile(int index) => _shown[index];
    public bool IsMoreShown => _moreText.Visible;
    public string MoreText => _moreText.Text;

    /// <summary>Shows a tile for each Unit of <paramref name="units"/> (taken from a view), grouped by definition in <paramref name="catalog"/> order.</summary>
    public void ShowUnits(IReadOnlyList<UnitView> units, UnitCatalog catalog)
    {
        ShowGridsOf(catalog);
        _shown.Clear();
        foreach (UnitDefinition definition in catalog.All)
        {
            (GridContainer grid, List<UnitTile> pool) = _byType[definition.DefinitionId];
            int used = 0;
            foreach (UnitView unit in units)
            {
                if (unit.Definition != definition.DefinitionId || _shown.Count >= MaxTiles)
                {
                    continue;
                }

                UnitTile tile = TileAt(pool, grid, used++);
                tile.Bind(unit, definition);
                _shown.Add(tile);
            }

            HideUnused(pool, used);
            UiKit.SetActive(grid, used > 0);
        }

        int hidden = units.Count - _shown.Count;
        UiKit.SetActive(_moreText, hidden > 0);
        UiKit.SetText(_moreText, hidden > 0 ? $"+{hidden}" : string.Empty);
    }

    private void ShowGridsOf(UnitCatalog catalog)
    {
        if (ReferenceEquals(_shownUnits, catalog))
        {
            return;
        }

        _shownUnits = catalog;
        foreach ((GridContainer old, _) in _byType.Values)
        {
            _grids.RemoveChild(old);
            old.QueueFree();
        }

        _byType.Clear();
        foreach (UnitDefinition definition in catalog.All)
        {
            GridContainer grid = _gridScene.Instantiate<GridContainer>();
            grid.Name = $"Tiles_{definition.Id}";
            _grids.AddChild(grid);
            _byType[definition.DefinitionId] = (grid, []);
        }
    }

    private UnitTile TileAt(List<UnitTile> pool, GridContainer parent, int index)
    {
        while (pool.Count <= index)
        {
            UnitTile tile = _tileScene.Instantiate<UnitTile>();
            tile.Clicked += OnTileClicked;
            parent.AddChild(tile);
            pool.Add(tile);
        }

        UnitTile result = pool[index];
        UiKit.SetActive(result, true);
        return result;
    }

    private static void HideUnused(List<UnitTile> pool, int used)
    {
        for (int i = used; i < pool.Count; i++)
        {
            pool[i].Unbind();
            UiKit.SetActive(pool[i], false);
        }
    }

    private void OnTileClicked(UnitTile tile, bool addHeld)
    {
        if (!tile.UnitId.IsNone)
        {
            TileClicked?.Invoke(tile.UnitId, addHeld);
        }
    }
}
