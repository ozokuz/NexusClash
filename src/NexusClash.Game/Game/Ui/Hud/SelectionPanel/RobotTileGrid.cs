using System;
using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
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

    [Export] private PackedScene _tileScene = null!;
    [Export] private GridContainer _workerTiles = null!;
    [Export] private GridContainer _combatTiles = null!;
    [Export] private Label _moreText = null!;

    private readonly List<RobotTile> _workerPool = new();
    private readonly List<RobotTile> _combatPool = new();
    private readonly List<RobotTile> _shown = new();

    /// <summary>Raised with the clicked tile's Robot id and whether Shift was held.</summary>
    public event Action<EntityId, bool>? TileClicked;

    public int TileCount => _shown.Count;
    public RobotTile Tile(int index) => _shown[index];
    public bool IsMoreShown => _moreText.Visible;
    public string MoreText => _moreText.Text;

    /// <summary>Shows a tile for each alive Robot node of <paramref name="robots"/>, grouped by type (a LAN Guest, which has no view).</summary>
    public void ShowRobots(IReadOnlyList<Robot> robots)
    {
        _shown.Clear();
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
                if (_shown.Count >= MaxTiles)
                {
                    continue;
                }

                bool isWorker = pass == 0;
                RobotTile tile = TileAt(isWorker ? _workerPool : _combatPool, isWorker ? _workerTiles : _combatTiles, isWorker ? workers++ : combat++);
                tile.Bind(r);
                _shown.Add(tile);
            }
        }

        FinishShowing(alive, workers, combat);
    }

    /// <summary>Shows a tile for each Robot of <paramref name="robots"/> (taken from a view), grouped by type.</summary>
    public void ShowRobots(IReadOnlyList<RobotView> robots, int carryCapacity)
    {
        _shown.Clear();
        int workers = 0;
        int combat = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            bool isWorker = pass == 0;
            foreach (RobotView robot in robots)
            {
                if (robot.IsWorker != isWorker || _shown.Count >= MaxTiles)
                {
                    continue;
                }

                RobotTile tile = TileAt(isWorker ? _workerPool : _combatPool, isWorker ? _workerTiles : _combatTiles, isWorker ? workers++ : combat++);
                tile.Bind(robot, carryCapacity);
                _shown.Add(tile);
            }
        }

        FinishShowing(robots.Count, workers, combat);
    }

    private void FinishShowing(int alive, int workers, int combat)
    {
        HideUnused(_workerPool, workers);
        HideUnused(_combatPool, combat);
        UiKit.SetActive(_workerTiles, workers > 0);
        UiKit.SetActive(_combatTiles, combat > 0);

        int hidden = alive - _shown.Count;
        UiKit.SetActive(_moreText, hidden > 0);
        UiKit.SetText(_moreText, hidden > 0 ? $"+{hidden}" : string.Empty);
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
