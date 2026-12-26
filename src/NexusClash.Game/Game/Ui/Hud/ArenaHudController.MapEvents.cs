using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.MapEvents;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>Map events in the HUD: the card below the deals and the effects, the button and the panel of the deck, and what is heard and marked on the Minimap at the Rumour, the Call and the Close.</summary>
public sealed partial class ArenaHudController
{
    [Export] private EventCard _eventCard = null!;
    [Export] private EventDeckPanel _eventDeck = null!;
    [Export] private UiButton _eventsButton = null!;

    /// <summary>What the bars at the bottom of the screen take, in pixels.</summary>
    private const float BottomBars = 138f;

    private MatchController? _eventsOf;

    public EventCard EventCard => _eventCard;
    public EventDeckPanel EventDeck => _eventDeck;
    public UiButton EventsButton => _eventsButton;

    private void MakeRoomForMapEvents()
    {
        _eventsButton.Pressed += _eventDeck.Toggle;
        _eventCard.RumourHeard += HearRumour;
        _eventCard.LookAsked += LookAt;
        UiKit.AddTooltip(_eventsButton, new TooltipContent
        {
            Title = "Map events",
            Body = "What can happen on the Map in this match, and what already did.",
        });
        foreach (Control panel in new[] { _deals.Panel, _effects.Panel, _market.GoodPanel.Panel, _stockpileBar.Panel, _market.Panel, _spectatorPanel.Panel, _rivals.Panel, _matchTimer })
        {
            panel.ItemRectChanged += PlaceEventCard;
            panel.VisibilityChanged += PlaceEventCard;
        }

        PlaceEventCard();
    }

    private void BindMapEvents(MatchController? match)
    {
        if (_eventsOf != null && IsInstanceValid(_eventsOf))
        {
            _eventsOf.MapEventNews -= HearMapEvent;
        }

        _eventsOf = match;
        _eventDeck.Bind(match, _boundInput);
        _eventCard.Bind(match, _boundInput);
        if (match != null)
        {
            match.MapEventNews += HearMapEvent;
        }
    }

    private void RefreshMapEvents() => UiKit.SetActive(_eventsButton, _eventDeck.HasDeck);

    /// <summary>In a match without a Market at the right edge, where it leaves the middle of the screen to the Map and to offers. Beside a Market's list below what the deals and the effects take, and with less to read while a Good's panel or the card of a Glade is open under it.</summary>
    private void PlaceEventCard()
    {
        _eventCard.HasRoom = !_market.GoodPanel.Panel.Visible && !_gladeCard.Visible;
        bool isAtSide = !_market.Panel.Visible && !_spectatorPanel.Panel.Visible;
        Vector2 screen = _eventCard.GetViewportRect().Size;
        _eventCard.Lowest = isAtSide ? screen.Y - BottomBars : screen.Y - EffectsGap;
        if (isAtSide)
        {
            float top = _rivals.Panel.Visible ? _rivals.Panel.GetGlobalRect().End.Y + EffectsGap : _matchTimer.GetGlobalRect().End.Y + EffectsGap;
            MoveTo(_eventCard, BelowStockpileBar(new Vector2(screen.X - _eventCard.Size.X - MarketGap, top), _eventCard));
            return;
        }

        Vector2 corner = _deals.Panel.GetGlobalRect().Position;
        MoveTo(_eventCard, BelowStockpileBar(DealsArea() is Rect2 area ? new Vector2(corner.X, area.End.Y + EffectsGap) : corner, _eventCard));
    }

    /// <summary><paramref name="corner"/>, or lower where a tall Stockpile bar would lie over <paramref name="card"/>: with many Goods it takes several rows.</summary>
    private Vector2 BelowStockpileBar(Vector2 corner, Control card)
    {
        Rect2 bar = _stockpileBar.Panel.GetGlobalRect();
        return _stockpileBar.Panel.Visible && bar.Position.X < corner.X + card.Size.X ? corner with { Y = Mathf.Max(corner.Y, bar.End.Y + EffectsGap) } : corner;
    }

    private void HearRumour(MapEventView rumour)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Forecast);
        ShowNotice($"Rumour: {MatchConfig.GetMapEventDisplayName(rumour.Event)}");
        if (rumour.Grounds.Count > 0)
        {
            _minimapView.Ping(_eventsOf!.LastView!.Events!.Grounds[rumour.Grounds[0]].Position.ToGodot());
        }
    }

    private void HearMapEvent(TickEvent news)
    {
        if (news is not MapEventTurned turned)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, turned.IsOver ? AudioCue.EventOver : AudioCue.EventCall);
        if (!turned.IsOver)
        {
            ShowNotice($"{MatchConfig.GetMapEventDisplayName(turned.Event)} has begun");
            _minimapView.Ping(turned.Position.ToGodot());
        }
    }

    private void LookAt(Vector3 place)
    {
        if (GetViewport()?.GetCamera3D() is RtsCameraController camera)
        {
            camera.CenterOn(place);
        }
    }
}
