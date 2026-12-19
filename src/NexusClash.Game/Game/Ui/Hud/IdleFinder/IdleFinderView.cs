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
    [Export] private Control root = null!;
    [Export] private UiButton workerButton = null!;
    [Export] private UiButton combatButton = null!;
    [Export] private Label workerCount = null!;
    [Export] private Label combatCount = null!;

    /// <summary>How often the counts are recomputed while the match runs.</summary>
    [Export] private float refreshSeconds = 0.25f;

    private readonly Dictionary<RobotType, int> counts = new() { [RobotType.Worker] = 0, [RobotType.CombatRobot] = 0 };
    private MatchController? match;
    private HumanPlayerInput? input;
    private float untilRefresh;

    public bool IsShown => root.Visible;

    public override void _Ready()
    {
        root.Visible = false;
        string hotkey = ControlBindings.KeyLabel(ControlBindings.FindIdleRobots);
        UiKit.AddTooltip(workerButton, new TooltipContent
        {
            Title = "Idle Workers",
            Hotkey = hotkey,
            Body = $"Click to select them. {hotkey} jumps to the next Idle Robot; Shift+{hotkey} selects all."
        });
        UiKit.AddTooltip(combatButton, new TooltipContent
        {
            Title = "Idle Combat robots",
            Hotkey = hotkey,
            Body = $"Click to select them. {hotkey} jumps to the next Idle Robot; Shift+{hotkey} selects all."
        });
    }

    /// <summary>Counts the Idle Robots of <paramref name="boundMatch"/>'s local Side; clicks select through <paramref name="playerInput"/>.</summary>
    public void Bind(MatchController? boundMatch, HumanPlayerInput? playerInput)
    {
        match = boundMatch;
        input = playerInput;
        Refresh();
    }

    public int IdleCount(RobotType type) => counts[type];

    public string CountText(RobotType type) => CountLabel(type).Text;

    public UiButton Button(RobotType type) => type == RobotType.Worker ? workerButton : combatButton;

    public override void _Process(double delta)
    {
        untilRefresh -= (float)delta;
        if (untilRefresh > 0f)
        {
            return;
        }

        Refresh();
    }

    /// <summary>Recounts the Idle Robots now.</summary>
    public void Refresh()
    {
        untilRefresh = refreshSeconds;
        bool shown = match != null && input != null && match.IsInitialized && !match.IsSpectating && !match.HasMatchEnded;
        UiKit.SetActive(root, shown);
        if (!shown)
        {
            return;
        }

        SetCount(RobotType.Worker, IdleRobots.Count(match!, match!.LocalSide, RobotType.Worker));
        SetCount(RobotType.CombatRobot, IdleRobots.Count(match, match.LocalSide, RobotType.CombatRobot));
    }

    /// <summary>Connected to the Idle Worker count in idle_finder.tscn.</summary>
    public void OnWorkerPressed() => SelectIdle(RobotType.Worker);

    /// <summary>Connected to the Idle Combat robot count in idle_finder.tscn.</summary>
    public void OnCombatPressed() => SelectIdle(RobotType.CombatRobot);

    private void SelectIdle(RobotType type)
    {
        input?.SelectIdleRobots(type, match);
    }

    private void SetCount(RobotType type, int count)
    {
        counts[type] = count;
        UiKit.SetText(CountLabel(type), count.ToString());
        Button(type).Disabled = count == 0;
    }

    private Label CountLabel(RobotType type) => type == RobotType.Worker ? workerCount : combatCount;
}
