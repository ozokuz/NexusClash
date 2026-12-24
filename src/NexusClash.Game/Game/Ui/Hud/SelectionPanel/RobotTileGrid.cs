using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The tiles of the multi-Robot Info card, authored in robot_tile_grid.tscn: one
/// <see cref="RobotTile"/> per selected Robot, in the order of the match's Robot catalogue, each
/// Robot definition in its own grid. At most <see cref="MaxTiles"/> tiles are shown; the rest are counted as "+N".
/// Tiles are pooled, so refreshing every frame only rebinds them.
/// </summary>
public sealed partial class RobotTileGrid : VBoxContainer
{
    public const int MaxTiles = 24;

    [Export] private PackedScene _tileScene = null!;
    [Export] private PackedScene _gridScene = null!;
    [Export] private VBoxContainer _grids = null!;
    [Export] private Label _moreText = null!;

    private readonly Dictionary<DefinitionId, (GridContainer Grid, List<RobotTile> Pool)> _byType = [];
    private RobotCatalog? _shownRobots;
    private readonly List<RobotTile> _shown = new();

    /// <summary>Raised with the clicked tile's Robot id and whether Shift was held.</summary>
    public event Action<EntityId, bool>? TileClicked;

    public int TileCount => _shown.Count;
    public RobotTile Tile(int index) => _shown[index];
    public bool IsMoreShown => _moreText.Visible;
    public string MoreText => _moreText.Text;

    /// <summary>Shows a tile for each Robot of <paramref name="robots"/> (taken from a view), grouped by definition in <paramref name="catalog"/> order.</summary>
    public void ShowRobots(IReadOnlyList<RobotView> robots, RobotCatalog catalog)
    {
        ShowGridsOf(catalog);
        _shown.Clear();
        foreach (RobotDefinition definition in catalog.All)
        {
            (GridContainer grid, List<RobotTile> pool) = _byType[definition.DefinitionId];
            int used = 0;
            foreach (RobotView robot in robots)
            {
                if (robot.Definition != definition.DefinitionId || _shown.Count >= MaxTiles)
                {
                    continue;
                }

                RobotTile tile = TileAt(pool, grid, used++);
                tile.Bind(robot, definition);
                _shown.Add(tile);
            }

            HideUnused(pool, used);
            UiKit.SetActive(grid, used > 0);
        }

        int hidden = robots.Count - _shown.Count;
        UiKit.SetActive(_moreText, hidden > 0);
        UiKit.SetText(_moreText, hidden > 0 ? $"+{hidden}" : string.Empty);
    }

    private void ShowGridsOf(RobotCatalog catalog)
    {
        if (ReferenceEquals(_shownRobots, catalog))
        {
            return;
        }

        _shownRobots = catalog;
        foreach ((GridContainer old, _) in _byType.Values)
        {
            _grids.RemoveChild(old);
            old.QueueFree();
        }

        _byType.Clear();
        foreach (RobotDefinition definition in catalog.All)
        {
            GridContainer grid = _gridScene.Instantiate<GridContainer>();
            grid.Name = $"Tiles_{definition.Id}";
            _grids.AddChild(grid);
            _byType[definition.DefinitionId] = (grid, []);
        }
    }

    private RobotTile TileAt(List<RobotTile> pool, GridContainer parent, int index)
    {
        while (pool.Count <= index)
        {
            RobotTile tile = _tileScene.Instantiate<RobotTile>();
            tile.Clicked += OnTileClicked;
            parent.AddChild(tile);
            pool.Add(tile);
        }

        RobotTile result = pool[index];
        UiKit.SetActive(result, true);
        return result;
    }

    private static void HideUnused(List<RobotTile> pool, int used)
    {
        for (int i = used; i < pool.Count; i++)
        {
            pool[i].Unbind();
            UiKit.SetActive(pool[i], false);
        }
    }

    private void OnTileClicked(RobotTile tile, bool shiftHeld)
    {
        if (!tile.RobotId.IsNone)
        {
            TileClicked?.Invoke(tile.RobotId, shiftHeld);
        }
    }
}
