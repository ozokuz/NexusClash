using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.MapEvents;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;
using NexusClash.Ui.MapEvents;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// What a Host chooses about the Map events of a match, over Match setup, authored in map_events_dialog.tscn: how often, how large the prizes, which kinds, whether there are Rumours and the Event seed, above the cards that
/// can come. A Guest reads all but the Event seed: only the Host's machine may know that, so it goes to <see cref="SceneRoutes.EventSeed"/> and never into the Match settings.
/// </summary>
public sealed partial class MapEventsDialog : Panel
{
    /// <summary>The choices in the order they are shown: from none to many.</summary>
    private static readonly EventPace[] _paces = [EventPace.Off, EventPace.Rare, EventPace.Normal, EventPace.Restless];

    private static readonly EventPrizes[] _prizes = [EventPrizes.Small, EventPrizes.Normal, EventPrizes.Large];

    /// <summary>The kinds in the order of their buttons. Peoples have a row of their own.</summary>
    private static readonly MapEventKind[] _kinds = [MapEventKind.Race, MapEventKind.Goods, MapEventKind.Force, MapEventKind.Shared, MapEventKind.World, MapEventKind.Chain];

    [Export] private MatchDropdownRow _paceRow = null!;
    [Export] private MatchDropdownRow _prizesRow = null!;
    [Export] private MatchDropdownRow _warningRow = null!;

    /// <summary>Only for a mode with neutral peoples.</summary>
    [Export] private MatchDropdownRow _peoplesRow = null!;
    [Export] private Control _kindsRow = null!;

    /// <summary>One for each of the kinds, lit while events of it come.</summary>
    [Export] private UiButton[] _kindButtons = [];
    [Export] private Control _seedRow = null!;
    [Export] private LineEdit _seedEdit = null!;
    [Export] private Label _seedProblem = null!;
    [Export] private Label _deckNote = null!;
    [Export] private Container _deck = null!;
    [Export] private UiButton _closeButton = null!;

    private MapEventSettings _settings = new();
    private MapEventDefinition[] _shownDeck = [];
    private int _shownPrize;

    /// <summary>Raised with the settings as the Host changed them.</summary>
    public event Action<MapEventSettings>? SettingsChosen;

    public event Action? CloseRequested;

    public bool IsOpen => Visible;
    public MatchDropdownRow PaceRow => _paceRow;
    public MatchDropdownRow PrizesRow => _prizesRow;
    public MatchDropdownRow WarningRow => _warningRow;
    public MatchDropdownRow PeoplesRow => _peoplesRow;
    public IReadOnlyList<UiButton> KindButtons => _kindButtons;
    public Control SeedRow => _seedRow;
    public LineEdit SeedEdit => _seedEdit;
    public UiButton CloseButton => _closeButton;

    /// <summary>The cards it lists.</summary>
    public IEnumerable<DeckCardRow> Deck => _deck.GetChildren().OfType<DeckCardRow>();

    public override void _Ready()
    {
        _paceRow.SetItems([.. _paces.Select(MapEventText.PaceName)]);
        _paceRow.SetDescriptions(index => MatchSettingsDescriptions.EventPace(_paces[index]));
        _prizesRow.SetItems([.. _prizes.Select(MapEventText.PrizesName)]);
        _prizesRow.SetDescriptions(index => MatchSettingsDescriptions.EventPrizes(_prizes[index]));
        _warningRow.SetItems(["Rumour and Call", "Call only"]);
        _warningRow.SetDescriptions(index => MatchSettingsDescriptions.EventWarning(isCallOnly: index == 1));
        _peoplesRow.SetItems(["Renown can win", "Live here", "None"]);
        _peoplesRow.SetDescriptions(index => MatchSettingsDescriptions.Peoples((PeoplesChoice)index));
        UiKit.AddTooltip(_seedEdit, MatchSettingsDescriptions.EventSeed);
    }

    public void Open()
    {
        _seedEdit.Text = SceneRoutes.EventSeed?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _seedProblem.Visible = false;
        Visible = true;
        _closeButton.GrabFocus();
    }

    /// <summary>Shows <paramref name="settings"/>, and the cards of <paramref name="events"/> that fit the chosen world and Format.</summary>
    public void Refresh(MapEventsDefinition events, MapEventSettings settings, DefinitionId environment, Simulation.MatchFormat format)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _paceRow.Select(Array.IndexOf(_paces, settings.Pace));
        _prizesRow.Select(Array.IndexOf(_prizes, settings.Prizes));
        _warningRow.Select(settings.IsCallOnly ? 1 : 0);
        _peoplesRow.Visible = events.Peoples != null;
        _peoplesRow.Select((int)(settings.Pace == EventPace.Off ? PeoplesChoice.None : settings.Peoples));
        MapEventsRecord rules = events.ToRecord();
        ShowKinds(rules, settings, environment, format);

        // What a chain leads to is for the players to find out: only its first event is in the list.
        MapEventsRecord kept = rules.Without(settings.LeavesOut);
        DefinitionId[] later = [.. kept.Stories.SelectMany(story => story.Later)];
        DefinitionId[] listed = [.. kept.Catalogue.Where(each => each.Fits(environment, format) && !later.Contains(each.Id)).Select(each => each.Id)];
        MapEventDefinition[] cards = [.. events.Catalogue.Where(each => listed.Contains(new DefinitionId(each.Id)))];
        _deckNote.Text = settings.Pace == EventPace.Off ? "Map events are off." : MapEventText.DeckNote(cards.Length, events.DeckSize);
        int prize = rules.PerMilleOf(settings.Prizes);
        if (!_shownDeck.SequenceEqual(cards) || prize != _shownPrize)
        {
            (_shownDeck, _shownPrize) = (cards, prize);
            DeckCardRow.List(_deck, cards, prize, _ => false);
        }
    }

    /// <summary>Lights the button of each kind that comes, and hides those that no event of the mode in this world and Format has.</summary>
    private void ShowKinds(MapEventsRecord rules, MapEventSettings settings, DefinitionId environment, Simulation.MatchFormat format)
    {
        _kindsRow.Visible = settings.Pace != EventPace.Off;
        for (int i = 0; i < _kinds.Length; i++)
        {
            MapEventKind kind = _kinds[i];
            bool comes = !settings.LeavesOut(kind);
            _kindButtons[i].Visible = rules.Catalogue.Any(each => each.Kind == kind && each.Fits(environment, format));
            _kindButtons[i].Text = MapEventText.KindName(kind);
            _kindButtons[i].ThemeTypeVariation = comes ? UiStyles.SegmentSelectedButton : UiStyles.SegmentButton;
            UiKit.AddTooltip(_kindButtons[i], MatchSettingsDescriptions.EventKind(kind, comes));
        }
    }

    /// <summary>The Guest's view: it can be read, but not changed, and has no Event seed.</summary>
    public void SetReadOnly(bool readOnly)
    {
        _paceRow.SetReadOnly(readOnly);
        _prizesRow.SetReadOnly(readOnly);
        _warningRow.SetReadOnly(readOnly);
        _peoplesRow.SetReadOnly(readOnly);
        foreach (UiButton button in _kindButtons)
        {
            button.Interactable = !readOnly;
        }

        _seedRow.Visible = !readOnly;
    }

    private void OnPaceChosen(int index) => SettingsChosen?.Invoke(_settings with { Pace = _paces[index] });

    private void OnPrizesChosen(int index) => SettingsChosen?.Invoke(_settings with { Prizes = _prizes[index] });

    private void OnWarningChosen(int index) => SettingsChosen?.Invoke(_settings with { IsCallOnly = index == 1 });

    private void OnPeoplesChosen(int index) => SettingsChosen?.Invoke(_settings with { Peoples = (PeoplesChoice)index });

    private void OnKindPressed(int index) => SettingsChosen?.Invoke(_settings.WithKind(_kinds[index], _settings.LeavesOut(_kinds[index])));

    private void OnSeedChanged(string text)
    {
        bool isSeed = int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int seed);
        SceneRoutes.EventSeed = isSeed ? seed : null;
        _seedProblem.Visible = !isSeed && text.Trim().Length > 0;
    }

    private void OnClosePressed() => CloseRequested?.Invoke();
}
