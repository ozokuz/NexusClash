using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.IdleFinder;

/// <summary>
/// The Idle finder on the HUD, authored in idle_finder.tscn: how many of each Robot of the
/// local Side are Idle. Clicking a count selects those Robots. Local UI only; hidden for Spectators.
/// </summary>
public sealed partial class IdleFinderView : Node
{
    [Export] private Control _root = null!;
    [Export] private Control _countRow = null!;
    [Export] private PackedScene _countScene = null!;

    /// <summary>How often the counts are recomputed while the match runs.</summary>
    [Export] private float _refreshSeconds = 0.25f;

    private readonly Dictionary<DefinitionId, (RobotCountTile Tile, int Count)> _counts = [];
    private RobotCatalog? _shownRobots;
    private MatchController? _match;
    private HumanPlayerInput? _input;
    private float _untilRefresh;

    public bool IsShown => _root.Visible;

    public override void _Ready()
    {
        _root.Visible = false;
        ShowRobots(RobotCatalog.Default);
    }

    /// <summary>Gives each Robot of <paramref name="robots"/> its count, in catalogue order.</summary>
    private void ShowRobots(RobotCatalog robots)
    {
        if (ReferenceEquals(_shownRobots, robots))
        {
            return;
        }

        _shownRobots = robots;
        foreach ((RobotCountTile old, _) in _counts.Values)
        {
            _countRow.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _counts.Clear();
        string hotkey = ControlBindings.KeyLabel(ControlBindings.FindIdleRobots);
        foreach (RobotDefinition robot in robots.All)
        {
            var tile = RobotCountTile.Create(_countScene, _countRow, "Idle", robot);
            UiKit.AddTooltip(tile.Button, new TooltipContent
            {
                Title = $"Idle {robot.DisplayName}s",
                Hotkey = hotkey,
                Body = $"Click to select them. {hotkey} jumps to the next Idle Robot; Shift+{hotkey} selects all."
            });
            tile.Picked += OnTilePicked;
            _counts[robot.DefinitionId] = (tile, 0);
        }
    }

    /// <summary>Counts the Idle Robots of <paramref name="boundMatch"/>'s local Side; clicks select through <paramref name="playerInput"/>.</summary>
    public void Bind(MatchController? boundMatch, HumanPlayerInput? playerInput)
    {
        _match = boundMatch;
        _input = playerInput;
        Refresh();
    }

    public int IdleCount(DefinitionId type) => _counts[type].Count;

    public string CountText(DefinitionId type) => _counts[type].Tile.CountText;

    public UiButton Button(DefinitionId type) => _counts[type].Tile.Button;

    public override void _Process(double delta)
    {
        _untilRefresh -= (float)delta;
        if (_untilRefresh > 0f)
        {
            return;
        }

        Refresh();
    }

    /// <summary>Recounts the Idle Robots now.</summary>
    public void Refresh()
    {
        _untilRefresh = _refreshSeconds;
        bool shown = _match != null && _input != null && _match.IsInitialized && !_match.IsSpectating && !_match.HasMatchEnded;
        UiKit.SetActive(_root, shown);
        if (!shown)
        {
            return;
        }

        ShowRobots(_match!.Config.Robots);
        foreach (RobotDefinition robot in _shownRobots!.All)
        {
            DefinitionId type = robot.DefinitionId;
            SetCount(type, IdleRobots.Count(_match, _match.LocalSide, type));
        }
    }

    private void OnTilePicked(string robotId) => _input?.SelectIdleRobots(new DefinitionId(robotId), _match);

    private void SetCount(DefinitionId type, int count)
    {
        RobotCountTile tile = _counts[type].Tile;
        _counts[type] = (tile, count);
        tile.SetCount(count.ToString());
        tile.Button.Disabled = count == 0;
    }
}
