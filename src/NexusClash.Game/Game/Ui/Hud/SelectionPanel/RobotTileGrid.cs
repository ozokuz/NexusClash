using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// The tiles of the multi-Robot Info card, authored in robot_tile_grid.tscn: one
/// <see cref="RobotTile"/> per selected Robot, Workers first and then Combat robots, each type in
/// its own grid. At most <see cref="MaxTiles"/> tiles are shown; the rest are counted as "+N".
/// Tiles are pooled, so refreshing every frame only rebinds them.
/// </summary>
public sealed partial class RobotTileGrid : VBoxContainer
{
    public const int MaxTiles = 24;

    [Export] private PackedScene tileScene = null!;
    [Export] private GridContainer workerTiles = null!;
    [Export] private GridContainer combatTiles = null!;
    [Export] private Label moreText = null!;

    private readonly List<RobotTile> workerPool = new();
    private readonly List<RobotTile> combatPool = new();
    private readonly List<RobotTile> shown = new();

    /// <summary>Raised with the clicked tile's Robot and whether Shift was held.</summary>
    public event Action<Robot, bool>? TileClicked;

    public int TileCount => shown.Count;
    public RobotTile Tile(int index) => shown[index];
    public bool IsMoreShown => moreText.Visible;
    public string MoreText => moreText.Text;

    /// <summary>Shows a tile for each alive Robot of <paramref name="robots"/>, grouped by type.</summary>
    public void ShowRobots(IReadOnlyList<Robot> robots)
    {
        shown.Clear();
        int alive = 0;
        int workers = 0;
        int combat = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            RobotType type = pass == 0 ? RobotType.Worker : RobotType.CombatRobot;
            for (int i = 0; i < robots.Count; i++)
            {
                Robot r = robots[i];
                if (r == null || !GodotObject.IsInstanceValid(r) || !r.IsAlive || (r.Type == RobotType.CombatRobot) != (type == RobotType.CombatRobot))
                {
                    continue;
                }

                alive++;
                if (shown.Count >= MaxTiles)
                {
                    continue;
                }

                bool isWorker = pass == 0;
                RobotTile tile = TileAt(isWorker ? workerPool : combatPool, isWorker ? workerTiles : combatTiles, isWorker ? workers++ : combat++);
                tile.Bind(r);
                shown.Add(tile);
            }
        }

        HideUnused(workerPool, workers);
        HideUnused(combatPool, combat);
        UiKit.SetActive(workerTiles, workers > 0);
        UiKit.SetActive(combatTiles, combat > 0);

        int hidden = alive - shown.Count;
        UiKit.SetActive(moreText, hidden > 0);
        UiKit.SetText(moreText, hidden > 0 ? $"+{hidden}" : string.Empty);
    }

    private RobotTile TileAt(List<RobotTile> pool, GridContainer parent, int index)
    {
        while (pool.Count <= index)
        {
            RobotTile tile = tileScene.Instantiate<RobotTile>();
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
        if (tile.Robot != null)
        {
            TileClicked?.Invoke(tile.Robot, shiftHeld);
        }
    }
}
