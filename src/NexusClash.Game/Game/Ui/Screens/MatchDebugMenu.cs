using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Robots;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens;

/// <summary>
/// The F3 debug menu at the right edge, authored in match_debug_menu.tscn: explore or reveal
/// the map, add Goods and spawn Robots for the local player. Every tool that changes the match is a
/// debug order (<see cref="MatchController.GiveDebugOrder"/>), so a Solo Replay records it.
/// </summary>
public sealed partial class MatchDebugMenu : Control
{
    public const string ScenePath = "res://Game/Ui/Screens/match_debug_menu.tscn";
    public const float CardWidth = 300f;

    /// <summary>How much of every Good the Add Goods button gives.</summary>
    private const int DebugGoodsAmount = 50;

    /// <summary>Emitted when the Close button is pressed.</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    [Export] private UiButton _fullMapVisibilityButton = null!;
    [Export] private Control _spawnButtons = null!;
    [Export] private PackedScene _spawnButtonScene = null!;
    [Export] private Label _status = null!;

    private MatchController? _boundMatch;
    private RobotCatalog? _shownRobots;

    public Control Root => this;
    public bool IsOpen => Visible;

    /// <summary>The button that spawns Robot <paramref name="type"/>, once the menu has opened on a match with it.</summary>
    public UiButton SpawnButton(DefinitionId type) => _spawnButtons.GetNode<UiButton>($"Spawn_{type}");

    /// <summary>Instantiates the authored debug menu scene.</summary>
    public static MatchDebugMenu Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<MatchDebugMenu>();
    }

    public void Open(MatchController? match)
    {
        _boundMatch = match;
        ShowSpawnButtons(match?.Config?.Robots ?? RobotCatalog.Default);
        UpdateFullMapVisibilityButton();
        _status.Visible = false;
        Visible = true;
    }

    public void Close()
    {
        Visible = false;
    }

    /// <summary>Connected to ExploreMapButton in match_debug_menu.tscn.</summary>
    public void OnExploreMapPressed()
    {
        _boundMatch?.FogOfWar?.ExploreWholeMap();
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    /// <summary>Connected to FullMapVisibilityButton in match_debug_menu.tscn.</summary>
    public void OnToggleFullMapVisibilityPressed()
    {
        _boundMatch?.FogOfWar?.ToggleFullMapReveal();
        UpdateFullMapVisibilityButton();
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    /// <summary>Connected to AddGoodsButton in match_debug_menu.tscn.</summary>
    public void OnAddGoodsPressed()
    {
        if (_boundMatch == null)
        {
            return;
        }

        OrderOutcome? outcome = _boundMatch.GiveDebugOrder(MatchOrder.DebugAddGoods(_boundMatch.LocalSide, DebugGoodsAmount));
        NexusClashAudio.PlayCue(this, outcome is { Applied: true } ? AudioCue.UiClick : AudioCue.Error);
    }

    /// <summary>Connected to CloseButton in match_debug_menu.tscn.</summary>
    public void OnClosePressed() => EmitSignal(SignalName.CloseRequested);

    /// <summary>One button per Robot of <paramref name="robots"/>, in catalogue order.</summary>
    private void ShowSpawnButtons(RobotCatalog robots)
    {
        if (ReferenceEquals(_shownRobots, robots))
        {
            return;
        }

        _shownRobots = robots;
        foreach (Node old in _spawnButtons.GetChildren())
        {
            _spawnButtons.RemoveChild(old);
            old.QueueFree();
        }

        foreach (RobotDefinition robot in robots.All)
        {
            DefinitionId id = robot.DefinitionId;
            UiButton button = _spawnButtonScene.Instantiate<UiButton>();
            button.Name = $"Spawn_{id}";
            _spawnButtons.AddChild(button);
            button.Text = $"Spawn {robot.DisplayName}";
            button.Pressed += () => SpawnRobot(id);
        }
    }

    private void UpdateFullMapVisibilityButton()
    {
        bool reveal = _boundMatch?.FogOfWar != null && _boundMatch.FogOfWar.IsFullMapRevealEnabled;
        _fullMapVisibilityButton.Text = reveal ? "Full map visibility: On" : "Full map visibility: Off";
        _fullMapVisibilityButton.ThemeTypeVariation = reveal ? UiStyles.AccentButton : UiStyles.Button;
    }

    /// <summary>Spawns a Robot <paramref name="type"/> for the local player beside their HQ, or shows why it cannot.</summary>
    public void SpawnRobot(DefinitionId type)
    {
        if (_boundMatch == null)
        {
            return;
        }

        Building? hq = _boundMatch.LocalHq;
        OrderOutcome? outcome = hq == null || !hq.IsAlive
            ? null
            : _boundMatch.GiveDebugOrder(MatchOrder.DebugSpawnRobot(_boundMatch.LocalSide, hq.Id, type));
        if (outcome is not { Applied: true })
        {
            _status.Visible = true;
            NexusClashAudio.PlayCue(this, AudioCue.Error);
            return;
        }

        _status.Visible = false;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }
}
