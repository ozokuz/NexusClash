using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Screens;

/// <summary>
/// The F3 debug menu at the right edge, authored in match_debug_menu.tscn: explore or reveal
/// the map, add Goods and spawn Units for the local player, or start a new match with the same Match
/// settings in a Match mode that Match setup doesn't offer. Every tool that changes the match is a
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
    [Export] private Control _modeButtons = null!;
    [Export] private Label _status = null!;

    private MatchController? _boundMatch;
    private IReadOnlyList<UnitDefinition> _shownUnits = [];

    public Control Root => this;
    public bool IsOpen => Visible;

    /// <summary>The Units with a spawn button, in order.</summary>
    public IReadOnlyList<UnitDefinition> ShownUnits => _shownUnits;

    /// <summary>The button that spawns Unit <paramref name="type"/>, once the menu has opened on a match with it.</summary>
    public UiButton SpawnButton(DefinitionId type) => _spawnButtons.GetNode<UiButton>($"Spawn_{type}");

    /// <summary>The button that starts a match in <paramref name="mode"/>, once the menu has opened on a match that is no Replay.</summary>
    public UiButton ModeButton(DefinitionId mode) => _modeButtons.GetNode<UiButton>($"Play_{mode}");

    /// <summary>Instantiates the authored debug menu scene.</summary>
    public static MatchDebugMenu Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<MatchDebugMenu>();
    }

    public void Open(MatchController? match)
    {
        _boundMatch = match;
        ShowSpawnButtons(match?.Config?.UnitsOf(match.LocalSide) ?? UnitCatalog.Default.All);
        ShowModeButtons();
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

    /// <summary>One button per Unit of <paramref name="units"/>, in that order.</summary>
    private void ShowSpawnButtons(IReadOnlyList<UnitDefinition> units)
    {
        if (_shownUnits.SequenceEqual(units))
        {
            return;
        }

        _shownUnits = units;
        foreach (Node old in _spawnButtons.GetChildren())
        {
            _spawnButtons.RemoveChild(old);
            old.QueueFree();
        }

        foreach (UnitDefinition unit in units)
        {
            DefinitionId id = unit.DefinitionId;
            UiButton button = _spawnButtonScene.Instantiate<UiButton>();
            button.Name = $"Spawn_{id}";
            _spawnButtons.AddChild(button);
            button.Text = $"Spawn {unit.DisplayName}";
            button.Pressed += () => SpawnUnit(id);
        }
    }

    /// <summary>One button per Match mode that Match setup doesn't offer; none while a Replay plays.</summary>
    private void ShowModeButtons()
    {
        _modeButtons.Visible = SceneRoutes.CurrentReplay == null;
        if (_modeButtons.GetChildCount() > 0)
        {
            return;
        }

        foreach (MatchModeDefinition mode in MatchConfig.AvailableModes)
        {
            if (mode.Offered)
            {
                continue;
            }

            DefinitionId id = new(mode.Id);
            UiButton button = _spawnButtonScene.Instantiate<UiButton>();
            button.Name = $"Play_{id}";
            _modeButtons.AddChild(button);
            button.Text = $"Play {mode.DisplayName}";
            button.Pressed += () => SceneRoutes.LoadMatchScene(PresetLibrary.BuiltIn.ApplyMode(SceneRoutes.CurrentMatchSettings, id));
        }
    }

    private void UpdateFullMapVisibilityButton()
    {
        bool reveal = _boundMatch?.FogOfWar != null && _boundMatch.FogOfWar.IsFullMapRevealEnabled;
        _fullMapVisibilityButton.Text = reveal ? "Full map visibility: On" : "Full map visibility: Off";
        _fullMapVisibilityButton.ThemeTypeVariation = reveal ? UiStyles.AccentButton : UiStyles.Button;
    }

    /// <summary>Spawns a Unit <paramref name="type"/> for the local player beside their HQ, or shows why it cannot.</summary>
    public void SpawnUnit(DefinitionId type)
    {
        if (_boundMatch == null)
        {
            return;
        }

        Building? hq = _boundMatch.LocalHq;
        OrderOutcome? outcome = hq == null || !hq.IsAlive
            ? null
            : _boundMatch.GiveDebugOrder(MatchOrder.DebugSpawnUnit(_boundMatch.LocalSide, hq.Id, type));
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
