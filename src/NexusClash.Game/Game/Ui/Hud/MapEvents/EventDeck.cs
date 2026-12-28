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

/// <summary>
/// The deck of the match below the card in the panel "Events", authored in event_deck.tscn: every Map event that can come or already did, but never which is next. It is folded to its head while
/// the card has something to say, unless the player opens it. The Claims an event left for sale stand above it.
/// </summary>
public sealed partial class EventDeck : VBoxContainer
{
    private const float LeastList = 80f;
    private const float MostList = 300f;

    [Export] private Button _head = null!;
    [Export] private Label _headText = null!;
    [Export] private Label _note = null!;
    [Export] private ScrollContainer _scroll = null!;
    [Export] private Container _list = null!;
    /// <summary>The Claims an event left for sale, while there are any.</summary>
    [Export] private EventRow _claims = null!;

    private MatchController? _match;
    private HumanPlayerInput? _input;
    private (int Played, int Deck) _shown = (-1, -1);

    /// <summary>What the player chose with the head; null while they didn't.</summary>
    private bool? _isUnfolded;

    /// <summary>How tall it may get, in pixels.</summary>
    public float Room { get; set; } = float.MaxValue;

    /// <summary>Whether something above it is to be read first.</summary>
    public bool IsSecond { get; set; }

    /// <summary>Whether its list is open.</summary>
    public bool IsOpen => _isUnfolded ?? !IsSecond;

    public IEnumerable<DeckCardRow> Cards => _list.GetChildren().OfType<DeckCardRow>();

    /// <summary>True in a match with Map events.</summary>
    public bool HasDeck => _match != null && IsInstanceValid(_match) && _match.LastView?.Events != null;

    public EventRow Claims => _claims;

    public void Bind(MatchController? match, HumanPlayerInput? input)
    {
        (_match, _input) = (match, input);
        (_shown, _isUnfolded) = ((-1, -1), null);
    }

    /// <summary>Connected to the head: opens the list, or folds it.</summary>
    public void Toggle()
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _isUnfolded = !IsOpen;
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            Refresh();
        }
    }

    /// <summary>Redraws everything from the newest view now.</summary>
    public void Refresh()
    {
        if (!HasDeck || _match!.LastView!.Events is not MapEventsView events)
        {
            return;
        }

        ShowClaims(_match, events);
        UiKit.SetText(_headText, $"What can come in this match {(IsOpen ? "-" : "+")}");
        UiKit.SetActive(_note, IsOpen);
        UiKit.SetActive(_scroll, IsOpen);
        int left = events.Deck.Count(card => !events.Played.Contains(card));
        string note = left == 0 ? events.Open != null ? "Every card was played. One that nobody answered may still come again." : "Every card was played. No more events come." : left == 1 ? "One card can still come." : $"{left} of {events.Deck.Count} can still come, in an order nobody knows.";
        UiKit.SetText(_note, $"{note} {MapEventText.Renown(events)}".Trim());
        if ((events.Played.Count, events.Deck.Count) != _shown)
        {
            _shown = (events.Played.Count, events.Deck.Count);
            DeckCardRow.List(_list, events.Deck.Select(MatchConfig.FindMapEvent).OfType<MapEventDefinition>(), _match.Config.PrizePerMille, each => events.Played.Contains(new DefinitionId(each.Id)));
        }

        float rest = GetCombinedMinimumSize().Y - (_scroll.Visible ? _scroll.GetCombinedMinimumSize().Y : 0f);
        _scroll.CustomMinimumSize = new Vector2(0f, Mathf.Min(_list.GetCombinedMinimumSize().Y, Mathf.Clamp(Room - rest, LeastList, MostList)));
    }

    private void ShowClaims(MatchController match, MapEventsView events)
    {
        UiKit.SetActive(_claims, events.SpareClaims > 0);
        if (events.SpareClaims > 0)
        {
            string price = $"{CreditsText.Whole(events.SpareClaimPrice)} Credits";
            HumanPlayerInput? input = match.ControlledSeat == null ? null : _input;
            _claims.Show(new EventRowText("For sale", events.SpareClaims == 1 ? "A Claim that nobody held" : $"{events.SpareClaims} Claims that nobody held", $"{price} each", IsStrong: true,
                Button: input == null ? null : new EventRowButton("Buy one", $"You get a Claim for {price}. Whoever pays first has it.", input.BuySpareClaim)));
        }
    }
}
