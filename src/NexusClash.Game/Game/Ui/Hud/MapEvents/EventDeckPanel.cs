using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.Ui.MapEvents;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The deck of the match, authored in event_deck_panel.tscn: every Map event that can come or already did, but never which is next.</summary>
public sealed partial class EventDeckPanel : PanelContainer
{
    [Export] private Label _note = null!;
    [Export] private Container _list = null!;

    private MatchController? _match;
    private int _shownPlayed = -1;

    public bool IsOpen => Visible;

    public IEnumerable<DeckCardRow> Cards => _list.GetChildren().OfType<DeckCardRow>();

    /// <summary>True in a match with Map events.</summary>
    public bool HasDeck => _match != null && IsInstanceValid(_match) && _match.LastView?.Events != null;

    public void Bind(MatchController? match)
    {
        _match = match;
        _shownPlayed = -1;
        Visible = false;
    }

    public void Toggle()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        Visible = !Visible && HasDeck;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (Visible)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (!Visible || _match?.LastView?.Events is not MapEventsView events || events.Played.Count == _shownPlayed)
        {
            return;
        }

        _shownPlayed = events.Played.Count;
        int left = events.Deck.Count - events.Played.Count;
        UiKit.SetText(_note, left == 0 ? "Every card was played. No more events come." : left == 1 ? "One card is still to come." : $"{left} of {events.Deck.Count} still to come, in an order nobody knows.");
        DeckCardRow.List(_list, events.Deck.Select(MatchConfig.FindMapEvent).OfType<MapEventDefinition>(), each => events.Played.Contains(new DefinitionId(each.Id)));
    }

    private void OnClosePressed() => Toggle();
}
