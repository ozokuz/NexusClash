using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;
using NexusClash.Ui.MapEvents;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>The deck of the match, authored in event_deck_panel.tscn: every Map event that can come or already did, but never which is next.</summary>
public sealed partial class EventDeckPanel : PanelContainer
{
    [Export] private Label _note = null!;
    [Export] private Container _list = null!;
    /// <summary>The Claims an event left for sale, while there are any.</summary>
    [Export] private EventRow _claims = null!;

    private MatchController? _match;
    private HumanPlayerInput? _input;
    private (int Played, int Deck) _shown = (-1, -1);

    public bool IsOpen => Visible;

    public IEnumerable<DeckCardRow> Cards => _list.GetChildren().OfType<DeckCardRow>();

    /// <summary>True in a match with Map events.</summary>
    public bool HasDeck => _match != null && IsInstanceValid(_match) && _match.LastView?.Events != null;

    public EventRow Claims => _claims;

    public void Bind(MatchController? match, HumanPlayerInput? input)
    {
        (_match, _input) = (match, input);
        _shown = (-1, -1);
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
        if (!Visible || _match?.LastView?.Events is not MapEventsView events)
        {
            return;
        }

        UiKit.SetActive(_claims, events.SpareClaims > 0);
        if (events.SpareClaims > 0)
        {
            string price = $"{CreditsText.Whole(events.SpareClaimPrice)} Credits";
            HumanPlayerInput? input = _match.ControlledSeat == null ? null : _input;
            _claims.Show(new EventRowText("For sale", events.SpareClaims == 1 ? "A Claim that nobody held" : $"{events.SpareClaims} Claims that nobody held", $"{price} each", IsStrong: true,
                Button: input == null ? null : new EventRowButton("Buy one", $"You get a Claim for {price}. Whoever pays first has it.", input.BuySpareClaim)));
        }

        int left = events.Deck.Count(card => !events.Played.Contains(card));
        string note = left == 0 ? events.Open != null ? "Every card was played. One that nobody answered may still come again." : "Every card was played. No more events come." : left == 1 ? "One card can still come." : $"{left} of {events.Deck.Count} can still come, in an order nobody knows.";
        UiKit.SetText(_note, $"{note} {MapEventText.Renown(events)}".Trim());
        if ((events.Played.Count, events.Deck.Count) == _shown)
        {
            return;
        }

        _shown = (events.Played.Count, events.Deck.Count);
        DeckCardRow.List(_list, events.Deck.Select(MatchConfig.FindMapEvent).OfType<MapEventDefinition>(), _match.Config.PrizePerMille, each => events.Played.Contains(new DefinitionId(each.Id)));
    }

    private void OnClosePressed() => Toggle();
}
