using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Match;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens;

/// <summary>
/// The F3 debug menu at the right edge, authored in match_debug_menu.tscn: explore or reveal
/// the map, add Goods and spawn Robots for the local player.
/// </summary>
public sealed partial class MatchDebugMenu : Control
{
    public const string ScenePath = "res://Game/Ui/Screens/match_debug_menu.tscn";
    public const float CardWidth = 300f;

    /// <summary>Emitted when the Close button is pressed.</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    [Export] private UiButton fullMapVisibilityButton = null!;
    [Export] private Label status = null!;

    private MatchController? boundMatch;

    public Control Root => this;
    public bool IsOpen => Visible;

    /// <summary>Instantiates the authored debug menu scene.</summary>
    public static MatchDebugMenu Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<MatchDebugMenu>();
    }

    public void Open(MatchController? match)
    {
        boundMatch = match;
        UpdateFullMapVisibilityButton();
        status.Visible = false;
        Visible = true;
    }

    public void Close()
    {
        Visible = false;
    }

    /// <summary>Connected to ExploreMapButton in match_debug_menu.tscn.</summary>
    public void OnExploreMapPressed()
    {
        boundMatch?.FogOfWar?.ExploreWholeMap();
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    /// <summary>Connected to FullMapVisibilityButton in match_debug_menu.tscn.</summary>
    public void OnToggleFullMapVisibilityPressed()
    {
        boundMatch?.FogOfWar?.ToggleFullMapReveal();
        UpdateFullMapVisibilityButton();
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    /// <summary>Connected to AddGoodsButton in match_debug_menu.tscn.</summary>
    public void OnAddGoodsPressed()
    {
        if (boundMatch == null)
        {
            return;
        }

        Stockpile stockpile = boundMatch.GetStockpile(SideId.Cyan);
        foreach (GoodType good in GoodCatalog.All)
        {
            stockpile.Add(good, 50);
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    /// <summary>Connected to SpawnWorkerButton in match_debug_menu.tscn.</summary>
    public void OnSpawnWorkerPressed() => SpawnRobot(RobotType.Worker);

    /// <summary>Connected to SpawnCombatRobotButton in match_debug_menu.tscn.</summary>
    public void OnSpawnCombatRobotPressed() => SpawnRobot(RobotType.CombatRobot);

    /// <summary>Connected to CloseButton in match_debug_menu.tscn.</summary>
    public void OnClosePressed() => EmitSignal(SignalName.CloseRequested);

    private void UpdateFullMapVisibilityButton()
    {
        bool reveal = boundMatch?.FogOfWar != null && boundMatch.FogOfWar.IsFullMapRevealEnabled;
        fullMapVisibilityButton.Text = reveal ? "Full map visibility: On" : "Full map visibility: Off";
        fullMapVisibilityButton.ThemeTypeVariation = reveal ? UiStyles.AccentButton : UiStyles.Button;
    }

    private void SpawnRobot(RobotType type)
    {
        if (boundMatch == null)
        {
            return;
        }

        Building? hq = boundMatch.PlayerHq;
        if (hq == null || !hq.IsAlive || !RobotFactory.TryFindHqSpawnPoint(boundMatch, hq, out Vector3 position, out float yRotation))
        {
            status.Visible = true;
            NexusClashAudio.PlayCue(this, AudioCue.Error);
            return;
        }

        boundMatch.SpawnRobot(SideId.Cyan, type, position, yRotation);
        status.Visible = false;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }
}
