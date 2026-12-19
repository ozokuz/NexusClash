using System.Collections.Generic;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.IdleFinder;

/// <summary>
/// The Idle finder on the HUD, authored in idle_finder.tscn: how many Workers and Combat robots of the
/// local Side are Idle. Clicking a count selects those Robots. Local UI only; hidden for Spectators.
/// </summary>
public sealed partial class IdleFinderView : Node
{
    [Export] private Control _root = null!;
    [Export] private UiButton _workerButton = null!;
    [Export] private UiButton _combatButton = null!;
    [Export] private Label _workerCount = null!;
    [Export] private Label _combatCount = null!;

    /// <summary>How often the counts are recomputed while the match runs.</summary>
    [Export] private float _refreshSeconds = 0.25f;

    private readonly Dictionary<RobotType, int> _counts = new() { [RobotType.Worker] = 0, [RobotType.CombatRobot] = 0 };
    private MatchController? _match;
    private HumanPlayerInput? _input;
    private float _untilRefresh;

    public bool IsShown => _root.Visible;

    public override void _Ready()
    {
        _root.Visible = false;
        string hotkey = ControlBindings.KeyLabel(ControlBindings.FindIdleRobots);
        UiKit.AddTooltip(_workerButton, new TooltipContent
        {
            Title = "Idle Workers",
            Hotkey = hotkey,
            Body = $"Click to select them. {hotkey} jumps to the next Idle Robot; Shift+{hotkey} selects all."
        });
        UiKit.AddTooltip(_combatButton, new TooltipContent
        {
            Title = "Idle Combat robots",
            Hotkey = hotkey,
            Body = $"Click to select them. {hotkey} jumps to the next Idle Robot; Shift+{hotkey} selects all."
        });
    }

    /// <summary>Counts the Idle Robots of <paramref name="boundMatch"/>'s local Side; clicks select through <paramref name="playerInput"/>.</summary>
    public void Bind(MatchController? boundMatch, HumanPlayerInput? playerInput)
    {
        _match = boundMatch;
        _input = playerInput;
        Refresh();
    }

    public int IdleCount(RobotType type) => _counts[type];

    public string CountText(RobotType type) => CountLabel(type).Text;

    public UiButton Button(RobotType type) => type == RobotType.Worker ? _workerButton : _combatButton;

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

        SetCount(RobotType.Worker, IdleRobots.Count(_match!, _match!.LocalSide, RobotType.Worker));
        SetCount(RobotType.CombatRobot, IdleRobots.Count(_match, _match.LocalSide, RobotType.CombatRobot));
    }

    /// <summary>Connected to the Idle Worker count in idle_finder.tscn.</summary>
    public void OnWorkerPressed() => SelectIdle(RobotType.Worker);

    /// <summary>Connected to the Idle Combat robot count in idle_finder.tscn.</summary>
    public void OnCombatPressed() => SelectIdle(RobotType.CombatRobot);

    private void SelectIdle(RobotType type)
    {
        _input?.SelectIdleRobots(type, _match);
    }

    private void SetCount(RobotType type, int count)
    {
        _counts[type] = count;
        UiKit.SetText(CountLabel(type), count.ToString());
        Button(type).Disabled = count == 0;
    }

    private Label CountLabel(RobotType type) => type == RobotType.Worker ? _workerCount : _combatCount;
}
