using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.MapEvents;
using NexusClash.Ui.Hud.Panels;
using NexusClash.World;

namespace NexusClash.Ui.Hud;

/// <summary>Map events in the HUD: their panel with the card and the deck, and what is heard and marked on the Minimap at the Rumour, the Call and the Close.</summary>
public sealed partial class ArenaHudController
{
    [Export] private EventCard _eventCard = null!;
    [Export] private EventDeck _eventDeck = null!;

    /// <summary>What the frame of a panel takes of its height, with the gap to the card in it.</summary>
    private const float FrameHeight = 46f;

    private MatchController? _eventsOf;

    public EventCard EventCard => _eventCard;
    public EventDeck EventDeck => _eventDeck;

    private void MakeRoomForMapEvents()
    {
        _eventCard.RumourHeard += HearRumour;
        _eventCard.LookAsked += LookAt;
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

    /// <summary>The panel is there where Map events can come. Its card has as much room as a panel at the top has above the bars at the bottom, and the deck what the card leaves.</summary>
    private void RefreshMapEvents()
    {
        _panels[HudPanelTable.Events].IsAvailable = _eventDeck.HasDeck;
        _eventCard.Room = CardRoom();
        _eventDeck.IsSecond = _eventCard.Visible;
        _eventDeck.Room = _eventCard.Room - (_eventCard.Visible ? _eventCard.GetCombinedMinimumSize().Y + PanelGap : 0f);
    }

    /// <summary>How tall a card in a panel below the top strip can be without reaching over the bars at the bottom.</summary>
    private float CardRoom()
    {
        float bottom = new Control[] { Ticker.Panel, _buildBar.Panel }.Where(bar => bar.IsVisibleInTree()).Select(bar => bar.GetGlobalRect().Position.Y).Append(_hudRoot.Size.Y).Min();
        float top = _stockpileBar.Panel.Visible ? Mathf.Max(HqAlertTop, _stockpileBar.Panel.GetGlobalRect().End.Y + PanelGap) : HqAlertTop;
        return bottom - PanelGap - top - FrameHeight;
    }

    private void HearRumour(MapEventView rumour)
    {
        NexusClashAudio.PlayCue(this, AudioCue.Rumour);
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
