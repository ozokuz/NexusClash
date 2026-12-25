using System;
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
/// the map, add one Good or all of them and spawn Units for the local player, or start a new match with the
/// same Match settings in any Match mode and Environment, also a mode that Match setup doesn't offer. Every tool that changes the match is a
/// debug order (<see cref="MatchController.GiveDebugOrder"/>), so a Solo Replay records it.
/// </summary>
public sealed partial class MatchDebugMenu : Control
{
    public const string ScenePath = "res://Game/Ui/Screens/match_debug_menu.tscn";
    public const float CardWidth = 300f;

    /// <summary>How much of a Good the Add Goods button gives.</summary>
    private const int DebugGoodsAmount = 50;

    /// <summary>The height of a little over three spawn buttons: longer lists scroll, so that the menu fits the smallest screen.</summary>
    private const float MaxSpawnListHeight = 170f;

    /// <summary>Emitted when the Close button is pressed.</summary>
    [Signal]
    public delegate void CloseRequestedEventHandler();

    [Export] private UiButton _fullMapVisibilityButton = null!;
    [Export] private ScrollContainer _spawnList = null!;
    [Export] private Control _spawnButtons = null!;
    [Export] private PackedScene _spawnButtonScene = null!;
    [Export] private OptionButton _goodChoice = null!;
    [Export] private Control _newMatch = null!;
    [Export] private OptionButton _modeChoice = null!;
    [Export] private OptionButton _environmentChoice = null!;
    [Export] private Label _status = null!;

    private MatchController? _boundMatch;
    private IReadOnlyList<UnitDefinition> _shownUnits = [];
    private DefinitionId[] _shownGoods = [];

    public Control Root => this;
    public bool IsOpen => Visible;

    /// <summary>The Units with a spawn button, in order.</summary>
    public IReadOnlyList<UnitDefinition> ShownUnits => _shownUnits;

    /// <summary>The button that spawns Unit <paramref name="type"/>, once the menu has opened on a match with it.</summary>
    public UiButton SpawnButton(DefinitionId type) => _spawnButtons.GetNode<UiButton>($"Spawn_{type}");

    /// <summary>The Good the Add Goods button adds: every Good first, then those of the match by name.</summary>
    public OptionButton GoodChoice => _goodChoice;

    /// <summary>The Match mode the Start button plays, those of <see cref="MatchConfig.AvailableModes"/> in order.</summary>
    public OptionButton ModeChoice => _modeChoice;

    /// <summary>The Environment the Start button plays in, those of <see cref="MatchConfig.AvailableEnvironments"/> in order.</summary>
    public OptionButton EnvironmentChoice => _environmentChoice;

    /// <summary>Instantiates the authored debug menu scene.</summary>
    public static MatchDebugMenu Instantiate()
    {
        return ResourceCache.Load<PackedScene>(ScenePath).Instantiate<MatchDebugMenu>();
    }

    public void Open(MatchController? match)
    {
        _boundMatch = match;
        ShowSpawnButtons(match?.Config?.UnitsOf(match.LocalSide) ?? UnitCatalog.Default.All);
        ShowGoodChoice();
        ShowNewMatchChoices();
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

        OrderOutcome? outcome = _boundMatch.GiveDebugOrder(MatchOrder.DebugAddGoods(_boundMatch.LocalSide, DebugGoodsAmount, PickedGood));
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

        _spawnList.CustomMinimumSize = new Vector2(0f, Mathf.Min(_spawnButtons.GetCombinedMinimumSize().Y, MaxSpawnListHeight));
    }

    /// <summary>The Good picked in <see cref="GoodChoice"/>; null for every Good.</summary>
    private DefinitionId? PickedGood => _goodChoice.Selected > 0 ? _shownGoods[_goodChoice.Selected - 1] : null;

    /// <summary>Lists the Goods of the match; the one picked before stays picked.</summary>
    private void ShowGoodChoice()
    {
        if (_boundMatch is not { Simulation: { } simulation, Config: { } config })
        {
            return;
        }

        DefinitionId? picked = PickedGood;
        _shownGoods = [.. simulation.Definitions.Goods.Select(good => good.Id).OrderBy(config.Goods.GetDisplayName, StringComparer.Ordinal)];
        Fill(_goodChoice, ["Every Good", .. _shownGoods.Select(config.Goods.GetDisplayName)], picked == null ? 0 : Array.IndexOf(_shownGoods, picked.Value) + 1);
    }

    /// <summary>Lists every Match mode and Environment, with those of this match picked; hidden while a Replay plays.</summary>
    private void ShowNewMatchChoices()
    {
        _newMatch.Visible = SceneRoutes.CurrentReplay == null;
        MatchSettings settings = SceneRoutes.CurrentMatchSettings;
        Fill(_modeChoice, MatchConfig.AvailableModes.Select(mode => mode.DisplayName), MatchConfig.AvailableModes.ToList().FindIndex(mode => mode.Id == settings.Mode.Value));
        Fill(
            _environmentChoice,
            MatchConfig.AvailableEnvironments.Select(environment => environment.DisplayName),
            MatchConfig.AvailableEnvironments.ToList().FindIndex(environment => environment.Id == settings.Environment.Value));
    }

    private static void Fill(OptionButton choice, IEnumerable<string> names, int selected)
    {
        choice.Clear();
        foreach (string name in names)
        {
            choice.AddItem(name);
        }

        choice.GetPopup().ThemeTypeVariation = UiStyles.SettingsDropdownPopup;
        choice.Select(selected);
    }

    /// <summary>Connected to StartMatchButton in match_debug_menu.tscn: a new match with the same settings in the picked Match mode and Environment.</summary>
    public void OnStartMatchPressed()
    {
        PresetLibrary presets = GameSettings.From(this)?.Presets ?? PresetLibrary.BuiltIn;
        MatchSettings settings = presets.ApplyEnvironment(SceneRoutes.CurrentMatchSettings, new DefinitionId(MatchConfig.AvailableEnvironments[_environmentChoice.Selected].Id));
        SceneRoutes.LoadMatchScene(presets.ApplyMode(settings, new DefinitionId(MatchConfig.AvailableModes[_modeChoice.Selected].Id)));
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
