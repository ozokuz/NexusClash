using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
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
    [Export] private Label _status = null!;

    private MatchController? _boundMatch;

    public Control Root => this;
    public bool IsOpen => Visible;

    /// <summary>Instantiates the authored debug menu scene.</summary>
    public static MatchDebugMenu Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<MatchDebugMenu>();
    }

    public void Open(MatchController? match)
    {
        _boundMatch = match;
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

    /// <summary>Connected to SpawnWorkerButton in match_debug_menu.tscn.</summary>
    public void OnSpawnWorkerPressed() => SpawnRobot(RobotType.Worker);

    /// <summary>Connected to SpawnCombatRobotButton in match_debug_menu.tscn.</summary>
    public void OnSpawnCombatRobotPressed() => SpawnRobot(RobotType.CombatRobot);

    /// <summary>Connected to CloseButton in match_debug_menu.tscn.</summary>
    public void OnClosePressed() => EmitSignal(SignalName.CloseRequested);

    private void UpdateFullMapVisibilityButton()
    {
        bool reveal = _boundMatch?.FogOfWar != null && _boundMatch.FogOfWar.IsFullMapRevealEnabled;
        _fullMapVisibilityButton.Text = reveal ? "Full map visibility: On" : "Full map visibility: Off";
        _fullMapVisibilityButton.ThemeTypeVariation = reveal ? UiStyles.AccentButton : UiStyles.Button;
    }

    private void SpawnRobot(RobotType type)
    {
        if (_boundMatch == null)
        {
            return;
        }

        Building? hq = _boundMatch.LocalHq;
        OrderOutcome? outcome = hq == null || !hq.IsAlive
            ? null
            : _boundMatch.GiveDebugOrder(MatchOrder.DebugSpawnRobot(_boundMatch.LocalSide, hq.Id, DefinitionIds.Of(type)));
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
